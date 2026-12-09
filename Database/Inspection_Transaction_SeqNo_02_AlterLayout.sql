/*
    INSPEC transaction key conversion - phase 2: physical layout change.
    SQL Server 2008 compatible.

    Execute only after Inspection_Transaction_SeqNo_01_DataConversion.sql returns
    DATA_CONVERSION_OK and after the new stored procedures/application package has
    been prepared for the target layout. Keep INSPEC traffic stopped.

    The script preserves all business columns, replaces only the listed legacy keys,
    rebuilds the relational keys, and aborts on unexpected foreign-key dependencies.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID('dbo.PIP_T_Inspection','U') IS NULL
   OR OBJECT_ID('dbo.PIP_T_InspectionPoint','U') IS NULL
   OR OBJECT_ID('dbo.PIP_T_InspectionResult','U') IS NULL
   OR OBJECT_ID('dbo.PIP_T_InspectionResultValue','U') IS NULL
   OR OBJECT_ID('dbo.PIP_T_InspectionPhoto','U') IS NULL
   OR OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory','U') IS NULL
   OR OBJECT_ID('dbo.PIP_T_InspectionEmailOutbox','U') IS NULL
BEGIN
    RAISERROR('One or more required INSPEC transaction tables are missing.',16,1);
    RETURN;
END;

IF COL_LENGTH('dbo.PIP_T_InspectionPoint','SeqNo_New') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionResult','SeqNo_New') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionResult','InspectionPointSeqNo_New') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionResultValue','InspectionID_New') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionResultValue','InspectionResultSeqNo_New') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionPhoto','SeqNo_New') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionPhoto','InspectionPointSeqNo_New') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionApprovalHistory','InspectionID_New') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionApprovalHistory','SeqNo_New') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionEmailOutbox','ApprovalSeqNo_New') IS NULL
BEGIN
    RAISERROR('Phase 1 staging columns are missing. Run the data-conversion script first.',16,1);
    RETURN;
END;

IF EXISTS (SELECT 1 FROM dbo.PIP_T_InspectionPoint WHERE SeqNo_New IS NULL)
   OR EXISTS (SELECT 1 FROM dbo.PIP_T_InspectionResult WHERE SeqNo_New IS NULL)
   OR EXISTS
      (SELECT 1 FROM dbo.PIP_T_InspectionResult
       WHERE InspectionPointTransactionID IS NOT NULL AND InspectionPointSeqNo_New IS NULL)
   OR EXISTS
      (SELECT 1 FROM dbo.PIP_T_InspectionResultValue
       WHERE InspectionID_New IS NULL OR InspectionResultSeqNo_New IS NULL)
   OR EXISTS
      (SELECT 1 FROM dbo.PIP_T_InspectionPhoto
       WHERE SeqNo_New IS NULL
          OR (InspectionPointTransactionID IS NOT NULL AND InspectionPointSeqNo_New IS NULL))
   OR EXISTS
      (SELECT 1 FROM dbo.PIP_T_InspectionApprovalHistory
       WHERE InspectionID_New IS NULL OR SeqNo_New IS NULL)
   OR EXISTS
      (SELECT 1 FROM dbo.PIP_T_InspectionEmailOutbox
       WHERE ApprovalEventID IS NOT NULL AND ApprovalSeqNo_New IS NULL)
BEGIN
    RAISERROR('Staging data contains NULL/unmapped key values. Re-run phase 1 or inspect the conversion before altering the layout.',16,1);
    RETURN;
END;

/* The only supported legacy FKs to the removed surrogate keys are these four.
   Stop instead of silently breaking an external dependency. */
IF EXISTS
(
    SELECT 1
    FROM sys.foreign_key_columns FKC
    JOIN sys.foreign_keys FK ON FK.object_id=FKC.constraint_object_id
    JOIN sys.columns PC ON PC.object_id=FKC.parent_object_id AND PC.column_id=FKC.parent_column_id
    JOIN sys.columns RC ON RC.object_id=FKC.referenced_object_id AND RC.column_id=FKC.referenced_column_id
    WHERE
       (
          (FKC.referenced_object_id=OBJECT_ID('dbo.PIP_T_InspectionPoint') AND RC.name='InspectionPointTransactionID')
          OR (FKC.referenced_object_id=OBJECT_ID('dbo.PIP_T_InspectionResult') AND RC.name='InspectionResultID')
          OR (FKC.referenced_object_id=OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory') AND RC.name='ApprovalEventID')
       )
       AND NOT
       (
          (FKC.parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionResult')
             AND PC.name='InspectionPointTransactionID'
             AND FKC.referenced_object_id=OBJECT_ID('dbo.PIP_T_InspectionPoint')
             AND RC.name='InspectionPointTransactionID')
          OR
          (FKC.parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionPhoto')
             AND PC.name='InspectionPointTransactionID'
             AND FKC.referenced_object_id=OBJECT_ID('dbo.PIP_T_InspectionPoint')
             AND RC.name='InspectionPointTransactionID')
          OR
          (FKC.parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionResultValue')
             AND PC.name='InspectionResultID'
             AND FKC.referenced_object_id=OBJECT_ID('dbo.PIP_T_InspectionResult')
             AND RC.name='InspectionResultID')
          OR
          (FKC.parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionEmailOutbox')
             AND PC.name='ApprovalEventID'
             AND FKC.referenced_object_id=OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory')
             AND RC.name='ApprovalEventID')
       )
)
BEGIN
    RAISERROR('An unexpected foreign key references a legacy transaction ID. Review sys.foreign_key_columns before continuing.',16,1);
    RETURN;
END;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @SQL NVARCHAR(MAX);
    DECLARE @OrphanApprovalHistoryRows BIGINT;
    DECLARE @CurrentStep NVARCHAR(200);

    /* Capture this count before InspectionID_New is renamed to InspectionID.
       SQL Server may compile the final reporting query against the old layout. */
    SELECT @OrphanApprovalHistoryRows=COUNT_BIG(*)
    FROM dbo.PIP_T_InspectionApprovalHistory H
    LEFT JOIN dbo.PIP_T_Inspection I
      ON I.InspectionID=H.InspectionID_New
    WHERE I.InspectionID IS NULL;

    /* Explicitly drop the two legacy point FKs observed in MULIATEST6.
       Keep these guards: the script is also used against databases where they
       may already have been removed by an earlier/manual attempt. */
    IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_PIP_T_InspectionPhoto_Point'
               AND parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionPhoto'))
    BEGIN
        SET @SQL=N'ALTER TABLE dbo.PIP_T_InspectionPhoto DROP CONSTRAINT FK_PIP_T_InspectionPhoto_Point;';
        EXEC sp_executesql @SQL;
    END;

    IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_PIP_T_InspectionResult_Point'
               AND parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionResult'))
    BEGIN
        SET @SQL=N'ALTER TABLE dbo.PIP_T_InspectionResult DROP CONSTRAINT FK_PIP_T_InspectionResult_Point;';
        EXEC sp_executesql @SQL;
    END;

    /* Drop any other FKs that target legacy surrogate keys. */
    SET @SQL=N'';
    SELECT @SQL=@SQL
        + N'ALTER TABLE '+QUOTENAME(OBJECT_SCHEMA_NAME(FK.parent_object_id))+N'.'+QUOTENAME(OBJECT_NAME(FK.parent_object_id))
        + N' DROP CONSTRAINT '+QUOTENAME(FK.name)+N';'
    FROM sys.foreign_keys FK
    WHERE FK.object_id IN
    (
        SELECT DISTINCT FKC.constraint_object_id
        FROM sys.foreign_key_columns FKC
        JOIN sys.columns RC
          ON RC.object_id=FKC.referenced_object_id
         AND RC.column_id=FKC.referenced_column_id
        WHERE
            (FKC.referenced_object_id=OBJECT_ID('dbo.PIP_T_InspectionPoint') AND RC.name='InspectionPointTransactionID')
            OR (FKC.referenced_object_id=OBJECT_ID('dbo.PIP_T_InspectionResult') AND RC.name='InspectionResultID')
            OR (FKC.referenced_object_id=OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory') AND RC.name='ApprovalEventID')
    );
    IF @SQL<>N'' EXEC sp_executesql @SQL;

    /* Drop primary keys on the five tables whose key layout changes. */
    SET @SQL=N'';
    SELECT @SQL=@SQL
        + N'ALTER TABLE dbo.'+QUOTENAME(OBJECT_NAME(KC.parent_object_id))
        + N' DROP CONSTRAINT '+QUOTENAME(KC.name)+N';'
    FROM sys.key_constraints KC
    WHERE KC.type='PK'
      AND KC.parent_object_id IN
      (
        OBJECT_ID('dbo.PIP_T_InspectionPoint'),
        OBJECT_ID('dbo.PIP_T_InspectionResult'),
        OBJECT_ID('dbo.PIP_T_InspectionResultValue'),
        OBJECT_ID('dbo.PIP_T_InspectionPhoto'),
        OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory')
      );
    IF @SQL<>N'' EXEC sp_executesql @SQL;

    /* Drop unique constraints only when they contain a column that is being removed. */
    SET @SQL=N'';
    SELECT @SQL=@SQL
        + N'ALTER TABLE dbo.'+QUOTENAME(OBJECT_NAME(KC.parent_object_id))
        + N' DROP CONSTRAINT '+QUOTENAME(KC.name)+N';'
    FROM sys.key_constraints KC
    WHERE KC.type='UQ'
      AND KC.parent_object_id IN
      (
        OBJECT_ID('dbo.PIP_T_InspectionPoint'),
        OBJECT_ID('dbo.PIP_T_InspectionResult'),
        OBJECT_ID('dbo.PIP_T_InspectionResultValue'),
        OBJECT_ID('dbo.PIP_T_InspectionPhoto'),
        OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory'),
        OBJECT_ID('dbo.PIP_T_InspectionEmailOutbox')
      )
      AND EXISTS
      (
          SELECT 1
          FROM sys.index_columns IC
          JOIN sys.columns C
            ON C.object_id=IC.object_id AND C.column_id=IC.column_id
          WHERE IC.object_id=KC.parent_object_id
            AND IC.index_id=KC.unique_index_id
            AND C.name IN
            (
              'InspectionPointTransactionID','InspectionResultID','InspectionPhotoID',
              'ApprovalEventID','EntityID','SeqNo'
            )
      );
    IF @SQL<>N'' EXEC sp_executesql @SQL;

    /* Drop non-constraint indexes that include legacy key columns or the old photo SeqNo. */
    SET @SQL=N'';
    SELECT @SQL=@SQL
        + N'DROP INDEX '+QUOTENAME(I.name)+N' ON '
        + QUOTENAME(OBJECT_SCHEMA_NAME(I.object_id))+N'.'+QUOTENAME(OBJECT_NAME(I.object_id))+N';'
    FROM sys.indexes I
    WHERE I.index_id>0
      AND I.is_primary_key=0
      AND I.is_unique_constraint=0
      AND I.is_hypothetical=0
      AND I.object_id IN
      (
        OBJECT_ID('dbo.PIP_T_InspectionPoint'),
        OBJECT_ID('dbo.PIP_T_InspectionResult'),
        OBJECT_ID('dbo.PIP_T_InspectionResultValue'),
        OBJECT_ID('dbo.PIP_T_InspectionPhoto'),
        OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory'),
        OBJECT_ID('dbo.PIP_T_InspectionEmailOutbox')
      )
      AND
      (
        EXISTS
        (
            SELECT 1
            FROM sys.index_columns IC
            JOIN sys.columns C
              ON C.object_id=IC.object_id AND C.column_id=IC.column_id
            WHERE IC.object_id=I.object_id
              AND IC.index_id=I.index_id
              AND C.name IN
              (
                'InspectionPointTransactionID','InspectionResultID','InspectionPhotoID',
                'ApprovalEventID','EntityID','SeqNo'
              )
        )
        OR I.filter_definition LIKE '%InspectionPointTransactionID%'
        OR I.filter_definition LIKE '%InspectionResultID%'
        OR I.filter_definition LIKE '%InspectionPhotoID%'
        OR I.filter_definition LIKE '%ApprovalEventID%'
        OR I.filter_definition LIKE '%EntityID%'
        OR I.filter_definition LIKE '%SeqNo%'
      );
    IF @SQL<>N'' EXEC sp_executesql @SQL;

    /* Remove defaults bound to legacy key columns, if any. */
    SET @SQL=N'';
    SELECT @SQL=@SQL
        + N'ALTER TABLE dbo.'+QUOTENAME(OBJECT_NAME(DC.parent_object_id))
        + N' DROP CONSTRAINT '+QUOTENAME(DC.name)+N';'
    FROM sys.default_constraints DC
    JOIN sys.columns C ON C.object_id=DC.parent_object_id AND C.column_id=DC.parent_column_id
    WHERE DC.parent_object_id IN
      (
        OBJECT_ID('dbo.PIP_T_InspectionPoint'),
        OBJECT_ID('dbo.PIP_T_InspectionResult'),
        OBJECT_ID('dbo.PIP_T_InspectionResultValue'),
        OBJECT_ID('dbo.PIP_T_InspectionPhoto'),
        OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory'),
        OBJECT_ID('dbo.PIP_T_InspectionEmailOutbox')
      )
      AND C.name IN
      (
        'InspectionPointTransactionID','InspectionResultID','InspectionPhotoID',
        'ApprovalEventID','EntityID','SeqNo'
      );
    IF @SQL<>N'' EXEC sp_executesql @SQL;

    /* Remove check constraints only when their definition references a removed key column. */
    SET @SQL=N'';
    SELECT @SQL=@SQL
        + N'ALTER TABLE dbo.'+QUOTENAME(OBJECT_NAME(CC.parent_object_id))
        + N' DROP CONSTRAINT '+QUOTENAME(CC.name)+N';'
    FROM sys.check_constraints CC
    WHERE CC.parent_object_id IN
      (
        OBJECT_ID('dbo.PIP_T_InspectionPoint'),
        OBJECT_ID('dbo.PIP_T_InspectionResult'),
        OBJECT_ID('dbo.PIP_T_InspectionResultValue'),
        OBJECT_ID('dbo.PIP_T_InspectionPhoto'),
        OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory'),
        OBJECT_ID('dbo.PIP_T_InspectionEmailOutbox')
      )
      AND
      (
        CC.definition LIKE '%InspectionPointTransactionID%'
        OR CC.definition LIKE '%InspectionResultID%'
        OR CC.definition LIKE '%InspectionPhotoID%'
        OR CC.definition LIKE '%ApprovalEventID%'
        OR CC.definition LIKE '%EntityID%'
        OR (CC.parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionPhoto')
            AND CC.definition LIKE '%SeqNo%')
      );
    IF @SQL<>N'' EXEC sp_executesql @SQL;

    /* Drop standalone statistics that either use a legacy key as a
       statistics column OR reference one in their filter predicate. */
    SET @SQL=N'';
    SELECT @SQL=@SQL
        + N'DROP STATISTICS '
        + QUOTENAME(OBJECT_SCHEMA_NAME(S.object_id))+N'.'
        + QUOTENAME(OBJECT_NAME(S.object_id))+N'.'
        + QUOTENAME(S.name)+N';'
    FROM sys.stats S
    WHERE S.object_id IN
      (
        OBJECT_ID('dbo.PIP_T_InspectionPoint'),
        OBJECT_ID('dbo.PIP_T_InspectionResult'),
        OBJECT_ID('dbo.PIP_T_InspectionResultValue'),
        OBJECT_ID('dbo.PIP_T_InspectionPhoto'),
        OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory'),
        OBJECT_ID('dbo.PIP_T_InspectionEmailOutbox')
      )
      AND
      (
        EXISTS
        (
          SELECT 1
          FROM sys.stats_columns SC
          JOIN sys.columns C
            ON C.object_id=SC.object_id
           AND C.column_id=SC.column_id
          WHERE SC.object_id=S.object_id
            AND SC.stats_id=S.stats_id
            AND C.name IN
            (
              'InspectionPointTransactionID','InspectionResultID','InspectionPhotoID',
              'ApprovalEventID','EntityID','SeqNo'
            )
        )
        OR S.filter_definition LIKE '%InspectionPointTransactionID%'
        OR S.filter_definition LIKE '%InspectionResultID%'
        OR S.filter_definition LIKE '%InspectionPhotoID%'
        OR S.filter_definition LIKE '%ApprovalEventID%'
        OR S.filter_definition LIKE '%EntityID%'
        OR S.filter_definition LIKE '%SeqNo%'
      )
      AND NOT EXISTS
      (
        SELECT 1
        FROM sys.indexes IX
        WHERE IX.object_id=S.object_id
          AND IX.index_id=S.stats_id
      );
    IF @SQL<>N'' EXEC sp_executesql @SQL;

    /* Refuse to remove a column that is still used by a schema-bound SQL object
       or a computed column. These dependencies need a deliberate application-
       specific change; silently dropping them would be unsafe. */
    IF EXISTS
    (
        SELECT 1
        FROM sys.sql_expression_dependencies D
        JOIN sys.columns C
          ON C.object_id=D.referenced_id
         AND C.column_id=D.referenced_minor_id
        WHERE D.referencing_id<>D.referenced_id
          AND D.referenced_id IN
        (
          OBJECT_ID('dbo.PIP_T_InspectionPoint'),
          OBJECT_ID('dbo.PIP_T_InspectionResult'),
          OBJECT_ID('dbo.PIP_T_InspectionResultValue'),
          OBJECT_ID('dbo.PIP_T_InspectionPhoto'),
          OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory')
        )
          AND D.is_schema_bound_reference=1
          AND C.name IN
          (
            'InspectionPointTransactionID','InspectionResultID','InspectionPhotoID',
            'ApprovalEventID','EntityID','SeqNo'
          )
    )
        RAISERROR('A schema-bound SQL object still references a legacy key column. Inspect sys.sql_expression_dependencies before retrying phase 2.',16,1);

    IF EXISTS
    (
        SELECT 1
        FROM sys.computed_columns CC
        WHERE CC.object_id IN
        (
          OBJECT_ID('dbo.PIP_T_InspectionPoint'),
          OBJECT_ID('dbo.PIP_T_InspectionResult'),
          OBJECT_ID('dbo.PIP_T_InspectionResultValue'),
          OBJECT_ID('dbo.PIP_T_InspectionPhoto'),
          OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory'),
          OBJECT_ID('dbo.PIP_T_InspectionEmailOutbox')
        )
          AND
          (
            CC.definition LIKE '%InspectionPointTransactionID%'
            OR CC.definition LIKE '%InspectionResultID%'
            OR CC.definition LIKE '%InspectionPhotoID%'
            OR CC.definition LIKE '%ApprovalEventID%'
            OR CC.definition LIKE '%EntityID%'
            OR (CC.object_id=OBJECT_ID('dbo.PIP_T_InspectionPhoto') AND CC.definition LIKE '%SeqNo%')
          )
    )
        RAISERROR('A computed column still references a legacy key column. Inspect sys.computed_columns before retrying phase 2.',16,1);

    /* Fail safely if an unrelated clustered index would prevent the new clustered keys. */
    IF EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE object_id IN
        (
          OBJECT_ID('dbo.PIP_T_InspectionPoint'),
          OBJECT_ID('dbo.PIP_T_InspectionResult'),
          OBJECT_ID('dbo.PIP_T_InspectionResultValue'),
          OBJECT_ID('dbo.PIP_T_InspectionPhoto'),
          OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory')
        )
          AND index_id>0 AND type=1
    )
        RAISERROR('An unexpected clustered index remains on an affected table. Inspect it before replacing the primary keys.',16,1);

    /* Verify that the old point FKs were actually removed before dropping columns. */
    IF EXISTS
    (
        SELECT 1
        FROM sys.foreign_key_columns FKC
        JOIN sys.columns RC
          ON RC.object_id=FKC.referenced_object_id
         AND RC.column_id=FKC.referenced_column_id
        WHERE FKC.referenced_object_id=OBJECT_ID('dbo.PIP_T_InspectionPoint')
          AND RC.name='InspectionPointTransactionID'
    )
        RAISERROR('A foreign key still references PIP_T_InspectionPoint.InspectionPointTransactionID after FK cleanup.',16,1);

    /* Drop each legacy column in its own dynamic batch. The step label is
       included in CATCH so the exact table/column is known if SQL Server finds
       a remaining dependency. */
    SET @CurrentStep=N'DROP dbo.PIP_T_InspectionPoint.InspectionPointTransactionID';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionPoint DROP COLUMN InspectionPointTransactionID;';

    SET @CurrentStep=N'DROP dbo.PIP_T_InspectionResult.InspectionResultID';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionResult DROP COLUMN InspectionResultID;';

    SET @CurrentStep=N'DROP dbo.PIP_T_InspectionResult.InspectionPointTransactionID';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionResult DROP COLUMN InspectionPointTransactionID;';

    SET @CurrentStep=N'DROP dbo.PIP_T_InspectionResultValue.InspectionResultID';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionResultValue DROP COLUMN InspectionResultID;';

    SET @CurrentStep=N'DROP dbo.PIP_T_InspectionPhoto.InspectionPhotoID';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionPhoto DROP COLUMN InspectionPhotoID;';

    SET @CurrentStep=N'DROP dbo.PIP_T_InspectionPhoto.InspectionPointTransactionID';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionPhoto DROP COLUMN InspectionPointTransactionID;';

    SET @CurrentStep=N'DROP dbo.PIP_T_InspectionPhoto.SeqNo';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionPhoto DROP COLUMN SeqNo;';

    SET @CurrentStep=N'DROP dbo.PIP_T_InspectionApprovalHistory.ApprovalEventID,EntityID';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionApprovalHistory DROP COLUMN ApprovalEventID,EntityID;';

    SET @CurrentStep=N'DROP dbo.PIP_T_InspectionEmailOutbox.ApprovalEventID';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionEmailOutbox DROP COLUMN ApprovalEventID;';

    SET @CurrentStep=NULL;

    EXEC sp_rename 'dbo.PIP_T_InspectionEmailOutbox.EntityID','InspectionID','COLUMN';

    /* Promote the already-converted values to the production column names. */
    EXEC sp_rename 'dbo.PIP_T_InspectionPoint.SeqNo_New','SeqNo','COLUMN';
    EXEC sp_rename 'dbo.PIP_T_InspectionResult.SeqNo_New','SeqNo','COLUMN';
    EXEC sp_rename 'dbo.PIP_T_InspectionResult.InspectionPointSeqNo_New','InspectionPointSeqNo','COLUMN';
    EXEC sp_rename 'dbo.PIP_T_InspectionResultValue.InspectionID_New','InspectionID','COLUMN';
    EXEC sp_rename 'dbo.PIP_T_InspectionResultValue.InspectionResultSeqNo_New','InspectionResultSeqNo','COLUMN';
    EXEC sp_rename 'dbo.PIP_T_InspectionPhoto.SeqNo_New','SeqNo','COLUMN';
    EXEC sp_rename 'dbo.PIP_T_InspectionPhoto.InspectionPointSeqNo_New','InspectionPointSeqNo','COLUMN';
    EXEC sp_rename 'dbo.PIP_T_InspectionApprovalHistory.InspectionID_New','InspectionID','COLUMN';
    EXEC sp_rename 'dbo.PIP_T_InspectionApprovalHistory.SeqNo_New','SeqNo','COLUMN';
    EXEC sp_rename 'dbo.PIP_T_InspectionEmailOutbox.ApprovalSeqNo_New','ApprovalSeqNo','COLUMN';

    /* Promote the renamed columns using individually labelled dynamic batches.
       This reports the exact ALTER/constraint that fails instead of masking it
       behind a generic multi-statement "Could not create constraint" error. */

    SET @CurrentStep=N'ALTER PIP_T_InspectionPoint.SeqNo NOT NULL';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionPoint ALTER COLUMN SeqNo INT NOT NULL;';

    SET @CurrentStep=N'ALTER PIP_T_InspectionResult.SeqNo NOT NULL';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionResult ALTER COLUMN SeqNo INT NOT NULL;';

    SET @CurrentStep=N'ALTER PIP_T_InspectionResultValue.InspectionID NOT NULL';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionResultValue ALTER COLUMN InspectionID BIGINT NOT NULL;';

    SET @CurrentStep=N'ALTER PIP_T_InspectionResultValue.InspectionResultSeqNo NOT NULL';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionResultValue ALTER COLUMN InspectionResultSeqNo INT NOT NULL;';

    SET @CurrentStep=N'ALTER PIP_T_InspectionPhoto.SeqNo NOT NULL';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionPhoto ALTER COLUMN SeqNo INT NOT NULL;';

    SET @CurrentStep=N'ALTER PIP_T_InspectionApprovalHistory.InspectionID NOT NULL';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionApprovalHistory ALTER COLUMN InspectionID BIGINT NOT NULL;';

    SET @CurrentStep=N'ALTER PIP_T_InspectionApprovalHistory.SeqNo NOT NULL';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionApprovalHistory ALTER COLUMN SeqNo INT NOT NULL;';

    SET @CurrentStep=N'ALTER PIP_T_InspectionEmailOutbox.ApprovalSeqNo NULL';
    EXEC sp_executesql N'ALTER TABLE dbo.PIP_T_InspectionEmailOutbox ALTER COLUMN ApprovalSeqNo INT NULL;';

    SET @CurrentStep=N'CREATE PK_PIP_T_InspectionPoint';
    EXEC sp_executesql N'
        ALTER TABLE dbo.PIP_T_InspectionPoint
        ADD CONSTRAINT PK_PIP_T_InspectionPoint
        PRIMARY KEY CLUSTERED (InspectionID,SeqNo);';

    SET @CurrentStep=N'CREATE PK_PIP_T_InspectionResult';
    EXEC sp_executesql N'
        ALTER TABLE dbo.PIP_T_InspectionResult
        ADD CONSTRAINT PK_PIP_T_InspectionResult
        PRIMARY KEY CLUSTERED (InspectionID,SeqNo);';

    SET @CurrentStep=N'CREATE PK_PIP_T_InspectionResultValue';
    EXEC sp_executesql N'
        ALTER TABLE dbo.PIP_T_InspectionResultValue
        ADD CONSTRAINT PK_PIP_T_InspectionResultValue
        PRIMARY KEY CLUSTERED (InspectionID,InspectionResultSeqNo,ObjectIndex,FieldName);';

    SET @CurrentStep=N'CREATE PK_PIP_T_InspectionPhoto';
    EXEC sp_executesql N'
        ALTER TABLE dbo.PIP_T_InspectionPhoto
        ADD CONSTRAINT PK_PIP_T_InspectionPhoto
        PRIMARY KEY CLUSTERED (InspectionID,SeqNo);';

    SET @CurrentStep=N'CREATE PK_PIP_T_InspectionApprovalHistory';
    EXEC sp_executesql N'
        ALTER TABLE dbo.PIP_T_InspectionApprovalHistory
        ADD CONSTRAINT PK_PIP_T_InspectionApprovalHistory
        PRIMARY KEY CLUSTERED (InspectionID,SeqNo);';

    SET @CurrentStep=N'CREATE FK_PIP_T_InspectionResult_Point';
    EXEC sp_executesql N'
        ALTER TABLE dbo.PIP_T_InspectionResult WITH CHECK
        ADD CONSTRAINT FK_PIP_T_InspectionResult_Point
        FOREIGN KEY (InspectionID,InspectionPointSeqNo)
        REFERENCES dbo.PIP_T_InspectionPoint (InspectionID,SeqNo);';

    SET @CurrentStep=N'CREATE FK_PIP_T_InspectionResultValue_Result';
    EXEC sp_executesql N'
        ALTER TABLE dbo.PIP_T_InspectionResultValue WITH CHECK
        ADD CONSTRAINT FK_PIP_T_InspectionResultValue_Result
        FOREIGN KEY (InspectionID,InspectionResultSeqNo)
        REFERENCES dbo.PIP_T_InspectionResult (InspectionID,SeqNo);';

    SET @CurrentStep=N'CREATE FK_PIP_T_InspectionPhoto_Point';
    EXEC sp_executesql N'
        ALTER TABLE dbo.PIP_T_InspectionPhoto WITH CHECK
        ADD CONSTRAINT FK_PIP_T_InspectionPhoto_Point
        FOREIGN KEY (InspectionID,InspectionPointSeqNo)
        REFERENCES dbo.PIP_T_InspectionPoint (InspectionID,SeqNo);';

    SET @CurrentStep=N'CREATE FK_PIP_T_InspectionEmailOutbox_ApprovalHistory';
    EXEC sp_executesql N'
        ALTER TABLE dbo.PIP_T_InspectionEmailOutbox WITH CHECK
        ADD CONSTRAINT FK_PIP_T_InspectionEmailOutbox_ApprovalHistory
        FOREIGN KEY (InspectionID,ApprovalSeqNo)
        REFERENCES dbo.PIP_T_InspectionApprovalHistory (InspectionID,SeqNo);';

    SET @CurrentStep=N'CREATE IX_PIP_T_InspectionPoint_Inspection_ClientPoint';
    EXEC sp_executesql N'
        CREATE NONCLUSTERED INDEX IX_PIP_T_InspectionPoint_Inspection_ClientPoint
        ON dbo.PIP_T_InspectionPoint (InspectionID,ClientPointID)
        INCLUDE (SeqNo);';

    SET @CurrentStep=N'CREATE IX_PIP_T_InspectionResult_Point';
    EXEC sp_executesql N'
        CREATE NONCLUSTERED INDEX IX_PIP_T_InspectionResult_Point
        ON dbo.PIP_T_InspectionResult (InspectionID,InspectionPointSeqNo,DisplayOrder)
        INCLUDE (SeqNo,IDItem);';

    SET @CurrentStep=N'VALIDATE inspection-level result uniqueness';
    EXEC sp_executesql N'
        IF EXISTS
        (
            SELECT 1
            FROM dbo.PIP_T_InspectionResult
            WHERE InspectionPointSeqNo IS NULL
            GROUP BY InspectionID,IDItem
            HAVING COUNT(*)>1
        )
            RAISERROR(''Duplicate inspection-level result keys exist for (InspectionID,IDItem).'',
                      16,1);';

    SET @CurrentStep=N'VALIDATE point-level result uniqueness';
    EXEC sp_executesql N'
        IF EXISTS
        (
            SELECT 1
            FROM dbo.PIP_T_InspectionResult
            WHERE InspectionPointSeqNo IS NOT NULL
            GROUP BY InspectionID,InspectionPointSeqNo,IDItem
            HAVING COUNT(*)>1
        )
            RAISERROR(''Duplicate point-level result keys exist for (InspectionID,InspectionPointSeqNo,IDItem).'',
                      16,1);';

    SET @CurrentStep=N'CREATE UX_PIP_T_InspectionResult_Legacy';
    EXEC sp_executesql N'
        CREATE UNIQUE NONCLUSTERED INDEX UX_PIP_T_InspectionResult_Legacy
        ON dbo.PIP_T_InspectionResult (InspectionID,IDItem)
        WHERE InspectionPointSeqNo IS NULL;';

    SET @CurrentStep=N'CREATE UX_PIP_T_InspectionResult_PointItem';
    EXEC sp_executesql N'
        CREATE UNIQUE NONCLUSTERED INDEX UX_PIP_T_InspectionResult_PointItem
        ON dbo.PIP_T_InspectionResult (InspectionID,InspectionPointSeqNo,IDItem)
        WHERE InspectionPointSeqNo IS NOT NULL;';

    SET @CurrentStep=N'CREATE IX_PIP_T_InspectionResultValue_Parent';
    EXEC sp_executesql N'
        CREATE NONCLUSTERED INDEX IX_PIP_T_InspectionResultValue_Parent
        ON dbo.PIP_T_InspectionResultValue (InspectionID,InspectionResultSeqNo,ObjectIndex);';

    SET @CurrentStep=N'CREATE IX_PIP_T_InspectionPhoto_Point';
    EXEC sp_executesql N'
        CREATE NONCLUSTERED INDEX IX_PIP_T_InspectionPhoto_Point
        ON dbo.PIP_T_InspectionPhoto (InspectionID,InspectionPointSeqNo,SeqNo)
        INCLUDE (PhotoType);';

    SET @CurrentStep=N'CREATE IX_PIP_T_InspectionApprovalHistory_Entity';
    EXEC sp_executesql N'
        CREATE NONCLUSTERED INDEX IX_PIP_T_InspectionApprovalHistory_Entity
        ON dbo.PIP_T_InspectionApprovalHistory (EntityType,InspectionID,SeqNo);';

    SET @CurrentStep=N'CREATE IX_PIP_T_InspectionApprovalHistory_QueueHistory';
    EXEC sp_executesql N'
        CREATE NONCLUSTERED INDEX IX_PIP_T_InspectionApprovalHistory_QueueHistory
        ON dbo.PIP_T_InspectionApprovalHistory
           (EntityType,InspectionID,StageCode,ActionCode,ActionDate)
        INCLUDE (SeqNo);';

    SET @CurrentStep=N'CREATE IX_PIP_T_InspectionEmailOutbox_ApprovalKey';
    EXEC sp_executesql N'
        CREATE NONCLUSTERED INDEX IX_PIP_T_InspectionEmailOutbox_ApprovalKey
        ON dbo.PIP_T_InspectionEmailOutbox (InspectionID,ApprovalSeqNo);';

    SET @CurrentStep=NULL;

    COMMIT TRANSACTION;

    SELECT 'LAYOUT_ALTERED' AS MigrationStatus,
           (SELECT COUNT_BIG(*) FROM dbo.PIP_T_InspectionPoint) AS PointRows,
           (SELECT COUNT_BIG(*) FROM dbo.PIP_T_InspectionResult) AS ResultRows,
           (SELECT COUNT_BIG(*) FROM dbo.PIP_T_InspectionResultValue) AS ResultValueRows,
           (SELECT COUNT_BIG(*) FROM dbo.PIP_T_InspectionPhoto) AS PhotoRows,
           (SELECT COUNT_BIG(*) FROM dbo.PIP_T_InspectionApprovalHistory) AS ApprovalHistoryRows,
           @OrphanApprovalHistoryRows AS OrphanApprovalHistoryRows,
           (SELECT COUNT_BIG(*) FROM dbo.PIP_T_InspectionEmailOutbox) AS EmailOutboxRows;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    DECLARE @Err NVARCHAR(4000),@Sev INT,@State INT;
    SELECT @Err=ERROR_MESSAGE(),@Sev=ERROR_SEVERITY(),@State=ERROR_STATE();
    IF @CurrentStep IS NOT NULL
        RAISERROR(N'Phase 2 failed at step "%s". SQL Server error: %s',
                  @Sev,@State,@CurrentStep,@Err);
    ELSE
        RAISERROR(@Err,@Sev,@State);
    RETURN;
END CATCH;
