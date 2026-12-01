/*
  INSPEC: replace the surrogate InspectionResultID key with (InspectionID, SeqNo).
  SQL Server 2008 compatible.
  Run after the current inspection transaction / repeatable-inspection schema scripts
  and before deploying the updated inspection sync procedures and application code.

  Existing result rows are preserved. Child REPEAT/OBJECT values are remapped before
  the old InspectionResultID columns are removed.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID('dbo.PIP_T_InspectionResult','U') IS NULL
       OR OBJECT_ID('dbo.PIP_T_InspectionResultValue','U') IS NULL
        RAISERROR('Inspection result tables are missing. Deploy the inspection transaction schema first.',16,1);

    IF COL_LENGTH('dbo.PIP_T_InspectionResult','InspectionPointTransactionID') IS NULL
        ALTER TABLE dbo.PIP_T_InspectionResult ADD InspectionPointTransactionID BIGINT NULL;

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.foreign_keys
        WHERE name='FK_PIP_T_InspectionResult_Point'
          AND parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionResult')
    )
        ALTER TABLE dbo.PIP_T_InspectionResult WITH CHECK
            ADD CONSTRAINT FK_PIP_T_InspectionResult_Point
            FOREIGN KEY (InspectionPointTransactionID)
            REFERENCES dbo.PIP_T_InspectionPoint(InspectionPointTransactionID);

    IF COL_LENGTH('dbo.PIP_T_InspectionResult','SeqNo') IS NULL
        ALTER TABLE dbo.PIP_T_InspectionResult ADD SeqNo INT NULL;

    IF COL_LENGTH('dbo.PIP_T_InspectionResultValue','InspectionID') IS NULL
        ALTER TABLE dbo.PIP_T_InspectionResultValue ADD InspectionID BIGINT NULL;

    IF COL_LENGTH('dbo.PIP_T_InspectionResultValue','SeqNo') IS NULL
        ALTER TABLE dbo.PIP_T_InspectionResultValue ADD SeqNo INT NULL;

    /* Assign one stable, contiguous sequence per inspection. The legacy key is
       included as the final tie-breaker while it still exists. */
    IF EXISTS (SELECT 1 FROM dbo.PIP_T_InspectionResult WHERE SeqNo IS NULL)
    BEGIN
        IF COL_LENGTH('dbo.PIP_T_InspectionResult','InspectionResultID') IS NOT NULL
            EXEC sp_executesql N'
                ;WITH Numbered AS
                (
                    SELECT InspectionResultID,
                           ROW_NUMBER() OVER
                           (
                               PARTITION BY InspectionID
                               ORDER BY CASE WHEN InspectionPointTransactionID IS NULL THEN 0 ELSE 1 END,
                                        InspectionPointTransactionID,DisplayOrder,IDItem,InspectionResultID
                           ) AS NewSeqNo
                    FROM dbo.PIP_T_InspectionResult
                )
                UPDATE R SET SeqNo=CONVERT(INT,N.NewSeqNo)
                FROM dbo.PIP_T_InspectionResult R
                JOIN Numbered N ON N.InspectionResultID=R.InspectionResultID;';
        ELSE
            EXEC sp_executesql N'
                ;WITH Numbered AS
                (
                    SELECT InspectionID,SeqNo,
                           ROW_NUMBER() OVER
                           (
                               PARTITION BY InspectionID
                               ORDER BY CASE WHEN InspectionPointTransactionID IS NULL THEN 0 ELSE 1 END,
                                        InspectionPointTransactionID,DisplayOrder,IDItem
                           ) AS NewSeqNo
                    FROM dbo.PIP_T_InspectionResult
                )
                UPDATE R SET SeqNo=CONVERT(INT,N.NewSeqNo)
                FROM dbo.PIP_T_InspectionResult R
                JOIN Numbered N ON N.InspectionID=R.InspectionID AND N.SeqNo=R.SeqNo;';
    END;

    /* Preserve the old relationship while both legacy IDs are still available. */
    IF COL_LENGTH('dbo.PIP_T_InspectionResult','InspectionResultID') IS NOT NULL
       AND COL_LENGTH('dbo.PIP_T_InspectionResultValue','InspectionResultID') IS NOT NULL
        EXEC sp_executesql N'
            UPDATE V
               SET V.InspectionID=R.InspectionID,
                   V.SeqNo=R.SeqNo
            FROM dbo.PIP_T_InspectionResultValue V
            JOIN dbo.PIP_T_InspectionResult R
              ON R.InspectionResultID=V.InspectionResultID;';
    ELSE
        EXEC sp_executesql N'
            UPDATE V
               SET V.InspectionID=R.InspectionID,
                   V.SeqNo=R.SeqNo
            FROM dbo.PIP_T_InspectionResultValue V
            JOIN dbo.PIP_T_InspectionResult R
              ON R.InspectionID=V.InspectionID AND R.SeqNo=V.SeqNo
            WHERE V.InspectionID IS NULL OR V.SeqNo IS NULL;';

    IF EXISTS (SELECT 1 FROM dbo.PIP_T_InspectionResult WHERE InspectionID IS NULL OR SeqNo IS NULL)
        RAISERROR('Some inspection result rows could not be assigned InspectionID/SeqNo.',16,1);

    IF EXISTS
    (
        SELECT 1 FROM dbo.PIP_T_InspectionResult
        GROUP BY InspectionID,SeqNo HAVING COUNT(*)>1
    )
        RAISERROR('Duplicate (InspectionID, SeqNo) result keys were detected.',16,1);

    IF EXISTS
    (
        SELECT 1
        FROM dbo.PIP_T_InspectionResultValue V
        LEFT JOIN dbo.PIP_T_InspectionResult R
          ON R.InspectionID=V.InspectionID AND R.SeqNo=V.SeqNo
        WHERE V.InspectionID IS NULL OR V.SeqNo IS NULL OR R.InspectionID IS NULL
    )
        RAISERROR('Some inspection result values have no matching parent result. Migration stopped to protect data.',16,1);

    /* Any other table referencing the legacy surrogate key must be migrated
       explicitly; do not silently break an unknown dependency. */
    IF EXISTS
    (
        SELECT 1
        FROM sys.foreign_keys FK
        WHERE FK.referenced_object_id=OBJECT_ID('dbo.PIP_T_InspectionResult')
          AND FK.parent_object_id<>OBJECT_ID('dbo.PIP_T_InspectionResultValue')
    )
        RAISERROR('Another table references InspectionResultID. Audit that dependency before removing the legacy key.',16,1);

    /* Drop all FKs from the value table to the result table, including any
       differently named legacy FK. */
    DECLARE @FKName SYSNAME,@SQL NVARCHAR(2000);
    DECLARE FKCursor CURSOR LOCAL FAST_FORWARD FOR
        SELECT name
        FROM sys.foreign_keys
        WHERE parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionResultValue')
          AND referenced_object_id=OBJECT_ID('dbo.PIP_T_InspectionResult');
    OPEN FKCursor;
    FETCH NEXT FROM FKCursor INTO @FKName;
    WHILE @@FETCH_STATUS=0
    BEGIN
        SET @SQL=N'ALTER TABLE dbo.PIP_T_InspectionResultValue DROP CONSTRAINT '+QUOTENAME(@FKName)+N';';
        EXEC sp_executesql @SQL;
        FETCH NEXT FROM FKCursor INTO @FKName;
    END;
    CLOSE FKCursor;
    DEALLOCATE FKCursor;

    /* Remove old primary/unique keys before dropping the surrogate columns. */
    IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionResult') AND type='PK')
    BEGIN
        SELECT @FKName=name FROM sys.key_constraints
        WHERE parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionResult') AND type='PK';
        SET @SQL=N'ALTER TABLE dbo.PIP_T_InspectionResult DROP CONSTRAINT '+QUOTENAME(@FKName)+N';';
        EXEC sp_executesql @SQL;
    END;

    IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionResultValue') AND type='PK')
    BEGIN
        SELECT @FKName=name FROM sys.key_constraints
        WHERE parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionResultValue') AND type='PK';
        SET @SQL=N'ALTER TABLE dbo.PIP_T_InspectionResultValue DROP CONSTRAINT '+QUOTENAME(@FKName)+N';';
        EXEC sp_executesql @SQL;
    END;

    IF EXISTS (SELECT 1 FROM sys.key_constraints
               WHERE parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionResult')
                 AND name='UQ_PIP_T_InspectionResult_Inspection_Item')
        ALTER TABLE dbo.PIP_T_InspectionResult
            DROP CONSTRAINT UQ_PIP_T_InspectionResult_Inspection_Item;

    IF EXISTS
    (
        SELECT 1 FROM dbo.PIP_T_InspectionResult
        GROUP BY InspectionID,InspectionPointTransactionID,IDItem
        HAVING COUNT(*)>1
    )
        RAISERROR('Duplicate (InspectionID, InspectionPointTransactionID, IDItem) rows were detected.',16,1);

    IF EXISTS (SELECT 1 FROM sys.key_constraints
               WHERE parent_object_id=OBJECT_ID('dbo.PIP_T_InspectionResult')
                 AND name='UQ_PIP_T_InspectionResult_Point_Item')
        ALTER TABLE dbo.PIP_T_InspectionResult
            DROP CONSTRAINT UQ_PIP_T_InspectionResult_Point_Item;

    ALTER TABLE dbo.PIP_T_InspectionResult
        ADD CONSTRAINT UQ_PIP_T_InspectionResult_Point_Item
        UNIQUE (InspectionID,InspectionPointTransactionID,IDItem);

    /* Drop any remaining non-constraint indexes that depend on the old IDs. */
    DECLARE @IndexName SYSNAME,@TableName SYSNAME;
    DECLARE IndexCursor CURSOR LOCAL FAST_FORWARD FOR
        SELECT T.TableName,I.name
        FROM
        (
            SELECT OBJECT_ID('dbo.PIP_T_InspectionResult') ObjectID,'PIP_T_InspectionResult' TableName,'InspectionResultID' ColumnName
            UNION ALL
            SELECT OBJECT_ID('dbo.PIP_T_InspectionResultValue'),'PIP_T_InspectionResultValue','InspectionResultID'
        ) T
        JOIN sys.index_columns IC ON IC.object_id=T.ObjectID
        JOIN sys.columns C ON C.object_id=IC.object_id AND C.column_id=IC.column_id AND C.name=T.ColumnName
        JOIN sys.indexes I ON I.object_id=IC.object_id AND I.index_id=IC.index_id
        WHERE I.is_primary_key=0 AND I.is_unique_constraint=0 AND I.type>0;
    OPEN IndexCursor;
    FETCH NEXT FROM IndexCursor INTO @TableName,@IndexName;
    WHILE @@FETCH_STATUS=0
    BEGIN
        SET @SQL=N'DROP INDEX '+QUOTENAME(@IndexName)+N' ON dbo.'+QUOTENAME(@TableName)+N';';
        EXEC sp_executesql @SQL;
        FETCH NEXT FROM IndexCursor INTO @TableName,@IndexName;
    END;
    CLOSE IndexCursor;
    DEALLOCATE IndexCursor;

    IF COL_LENGTH('dbo.PIP_T_InspectionResultValue','InspectionResultID') IS NOT NULL
        ALTER TABLE dbo.PIP_T_InspectionResultValue DROP COLUMN InspectionResultID;

    IF COL_LENGTH('dbo.PIP_T_InspectionResult','InspectionResultID') IS NOT NULL
        ALTER TABLE dbo.PIP_T_InspectionResult DROP COLUMN InspectionResultID;

    ALTER TABLE dbo.PIP_T_InspectionResult ALTER COLUMN SeqNo INT NOT NULL;
    ALTER TABLE dbo.PIP_T_InspectionResultValue ALTER COLUMN InspectionID BIGINT NOT NULL;
    ALTER TABLE dbo.PIP_T_InspectionResultValue ALTER COLUMN SeqNo INT NOT NULL;

    ALTER TABLE dbo.PIP_T_InspectionResult
        ADD CONSTRAINT PK_PIP_T_InspectionResult
        PRIMARY KEY CLUSTERED (InspectionID,SeqNo);

    ALTER TABLE dbo.PIP_T_InspectionResultValue
        ADD CONSTRAINT PK_PIP_T_InspectionResultValue
        PRIMARY KEY CLUSTERED (InspectionID,SeqNo,ObjectIndex,FieldName);

    ALTER TABLE dbo.PIP_T_InspectionResultValue WITH CHECK
        ADD CONSTRAINT FK_PIP_T_InspectionResultValue_Result
        FOREIGN KEY (InspectionID,SeqNo)
        REFERENCES dbo.PIP_T_InspectionResult(InspectionID,SeqNo);

    ALTER TABLE dbo.PIP_T_InspectionResultValue CHECK CONSTRAINT FK_PIP_T_InspectionResultValue_Result;

    COMMIT TRANSACTION;
    PRINT 'PIP_T_InspectionResult composite key migration completed successfully.';
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    DECLARE @ErrorMessage NVARCHAR(4000),@ErrorSeverity INT,@ErrorState INT;
    SELECT @ErrorMessage=ERROR_MESSAGE(),@ErrorSeverity=ERROR_SEVERITY(),@ErrorState=ERROR_STATE();
    RAISERROR(@ErrorMessage,@ErrorSeverity,@ErrorState);
END CATCH;
