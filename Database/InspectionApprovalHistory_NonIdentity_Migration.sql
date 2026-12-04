/*
    INSPEC ApprovalEventID non-IDENTITY migration.
    SQL Server 2008 compatible.

    Purpose:
      - Preserve every ApprovalEventID and all existing history rows.
      - Replace the IDENTITY column with an ordinary BIGINT primary key.
      - Keep the EmailOutbox foreign key intact.
      - Allocate new IDs from one serialized sequence row, including multi-row inserts.

    IMPORTANT:
      1. Put INSPEC approval/sync operations into maintenance mode before running.
      2. Deploy the updated workflow procedure scripts immediately after this migration.
      3. The migration fails safely if an unknown table has an FK to ApprovalHistory.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory','U') IS NULL
BEGIN
    RAISERROR('dbo.PIP_T_InspectionApprovalHistory does not exist. Run InspectionEmailApproval_Schema.sql first.',16,1);
    RETURN;
END;
GO

IF COL_LENGTH('dbo.PIP_T_InspectionApprovalHistory','ApprovalEventID') IS NULL
BEGIN
    RAISERROR('ApprovalEventID column is missing from PIP_T_InspectionApprovalHistory.',16,1);
    RETURN;
END;
GO

DECLARE @IsIdentity INT;
SELECT @IsIdentity=COLUMNPROPERTY(OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory'),'ApprovalEventID','IsIdentity');

IF ISNULL(@IsIdentity,0)=1
BEGIN
    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @SourceCount BIGINT,@TargetCount BIGINT,@MaxApprovalEventID BIGINT;
        DECLARE @OutboxObjectID INT,@HistoryObjectID INT,@FKName SYSNAME,@SQL NVARCHAR(2000);

        SET @HistoryObjectID=OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory');
        SET @OutboxObjectID=OBJECT_ID('dbo.PIP_T_InspectionEmailOutbox');

        /* Keep the replacement limited to the known EmailOutbox relationship.
           Stop rather than silently discard an unexpected dependent FK. */
        IF EXISTS
        (
            SELECT 1
            FROM sys.foreign_keys
            WHERE referenced_object_id=@HistoryObjectID
              AND (@OutboxObjectID IS NULL OR parent_object_id<>@OutboxObjectID)
        )
            RAISERROR('Unexpected foreign key references PIP_T_InspectionApprovalHistory. Review dependencies before migrating.',16,1);

        IF EXISTS
        (
            SELECT 1 FROM sys.triggers
            WHERE parent_id=@HistoryObjectID AND is_ms_shipped=0
        )
            RAISERROR('PIP_T_InspectionApprovalHistory has a custom trigger. Review it before migrating.',16,1);

        /* Do not silently discard an index that is not part of the supported INSPEC schema. */
        IF EXISTS
        (
            SELECT 1
            FROM sys.indexes
            WHERE object_id=@HistoryObjectID
              AND index_id>0
              AND is_hypothetical=0
              AND name NOT IN
              (
                  'PK_PIP_T_InspectionApprovalHistory',
                  'IX_PIP_T_InspectionApprovalHistory_Entity',
                  'IX_PIP_T_InspectionApprovalHistory_QueueHistory'
              )
        )
            RAISERROR('PIP_T_InspectionApprovalHistory has a custom index. Review and preserve it before migrating.',16,1);

        /* Exclusive table lock prevents a history insert during the copy/swap. */
        SELECT @SourceCount=COUNT_BIG(*),
               @MaxApprovalEventID=ISNULL(MAX(ApprovalEventID),0)
        FROM dbo.PIP_T_InspectionApprovalHistory WITH (TABLOCKX,HOLDLOCK);

        IF OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory_NonIdentity','U') IS NOT NULL
            RAISERROR('Staging table PIP_T_InspectionApprovalHistory_NonIdentity already exists. Inspect it before rerunning.',16,1);

        CREATE TABLE dbo.PIP_T_InspectionApprovalHistory_NonIdentity
        (
            ApprovalEventID BIGINT NOT NULL,
            EntityType VARCHAR(20) NOT NULL,
            EntityID BIGINT NOT NULL,
            CompanyID VARCHAR(10) NOT NULL,
            LocationID VARCHAR(3) NOT NULL,
            SectionID VARCHAR(10) NULL,
            StageCode VARCHAR(20) NOT NULL,
            ActionCode VARCHAR(20) NOT NULL,
            ActorEmployeeID VARCHAR(50) NOT NULL,
            ActionDate DATETIME NOT NULL
                CONSTRAINT DF_PIP_T_InspectionApprovalHistory_ActionDate_Rebuild DEFAULT (GETDATE()),
            Remark NVARCHAR(1000) NULL,
            CONSTRAINT PK_PIP_T_InspectionApprovalHistory_Rebuild
                PRIMARY KEY CLUSTERED (ApprovalEventID),
            CONSTRAINT CK_PIP_T_InspectionApprovalHistory_EntityType_Rebuild
                CHECK (EntityType IN ('INSPECTION','LIGHTNING')),
            CONSTRAINT CK_PIP_T_InspectionApprovalHistory_Stage_Rebuild
                CHECK (StageCode IN ('TECHNICIAN','SPV','CHIEF_ENG','CHIEF_SEC','CHIEF_HK')),
            CONSTRAINT CK_PIP_T_InspectionApprovalHistory_Action_Rebuild
                CHECK (ActionCode IN ('SUBMITTED','APPROVED','VOIDED','RESUBMITTED','SKIPPED'))
        );

        INSERT dbo.PIP_T_InspectionApprovalHistory_NonIdentity
        (
            ApprovalEventID,EntityType,EntityID,CompanyID,LocationID,SectionID,
            StageCode,ActionCode,ActorEmployeeID,ActionDate,Remark
        )
        SELECT
            ApprovalEventID,EntityType,EntityID,CompanyID,LocationID,SectionID,
            StageCode,ActionCode,ActorEmployeeID,ActionDate,Remark
        FROM dbo.PIP_T_InspectionApprovalHistory;

        SELECT @TargetCount=COUNT_BIG(*)
        FROM dbo.PIP_T_InspectionApprovalHistory_NonIdentity;

        IF @TargetCount<>@SourceCount
            RAISERROR('Approval history copy count does not match. Original table was not replaced.',16,1);

        /* Drop every known FK from the outbox, then restore the canonical FK below. */
        IF @OutboxObjectID IS NOT NULL
        BEGIN
            DECLARE ApprovalHistoryFKCursor CURSOR LOCAL FAST_FORWARD FOR
                SELECT name
                FROM sys.foreign_keys
                WHERE parent_object_id=@OutboxObjectID
                  AND referenced_object_id=@HistoryObjectID;

            OPEN ApprovalHistoryFKCursor;
            FETCH NEXT FROM ApprovalHistoryFKCursor INTO @FKName;
            WHILE @@FETCH_STATUS=0
            BEGIN
                SET @SQL=N'ALTER TABLE dbo.PIP_T_InspectionEmailOutbox DROP CONSTRAINT '+QUOTENAME(@FKName)+N';';
                EXEC sp_executesql @SQL;
                FETCH NEXT FROM ApprovalHistoryFKCursor INTO @FKName;
            END;
            CLOSE ApprovalHistoryFKCursor;
            DEALLOCATE ApprovalHistoryFKCursor;
        END;

        DROP TABLE dbo.PIP_T_InspectionApprovalHistory;
        EXEC sp_rename
            'dbo.PIP_T_InspectionApprovalHistory_NonIdentity',
            'PIP_T_InspectionApprovalHistory';

        /* Restore stable production constraint names on the replacement table. */
        ALTER TABLE dbo.PIP_T_InspectionApprovalHistory
            DROP CONSTRAINT PK_PIP_T_InspectionApprovalHistory_Rebuild;
        ALTER TABLE dbo.PIP_T_InspectionApprovalHistory
            DROP CONSTRAINT CK_PIP_T_InspectionApprovalHistory_EntityType_Rebuild;
        ALTER TABLE dbo.PIP_T_InspectionApprovalHistory
            DROP CONSTRAINT CK_PIP_T_InspectionApprovalHistory_Stage_Rebuild;
        ALTER TABLE dbo.PIP_T_InspectionApprovalHistory
            DROP CONSTRAINT CK_PIP_T_InspectionApprovalHistory_Action_Rebuild;
        ALTER TABLE dbo.PIP_T_InspectionApprovalHistory
            DROP CONSTRAINT DF_PIP_T_InspectionApprovalHistory_ActionDate_Rebuild;

        ALTER TABLE dbo.PIP_T_InspectionApprovalHistory
            ADD CONSTRAINT PK_PIP_T_InspectionApprovalHistory
                PRIMARY KEY CLUSTERED (ApprovalEventID);
        ALTER TABLE dbo.PIP_T_InspectionApprovalHistory WITH CHECK
            ADD CONSTRAINT CK_PIP_T_InspectionApprovalHistory_EntityType
                CHECK (EntityType IN ('INSPECTION','LIGHTNING'));
        ALTER TABLE dbo.PIP_T_InspectionApprovalHistory WITH CHECK
            ADD CONSTRAINT CK_PIP_T_InspectionApprovalHistory_Stage
                CHECK (StageCode IN ('TECHNICIAN','SPV','CHIEF_ENG','CHIEF_SEC','CHIEF_HK'));
        ALTER TABLE dbo.PIP_T_InspectionApprovalHistory WITH CHECK
            ADD CONSTRAINT CK_PIP_T_InspectionApprovalHistory_Action
                CHECK (ActionCode IN ('SUBMITTED','APPROVED','VOIDED','RESUBMITTED','SKIPPED'));
        ALTER TABLE dbo.PIP_T_InspectionApprovalHistory
            ADD CONSTRAINT DF_PIP_T_InspectionApprovalHistory_ActionDate DEFAULT (GETDATE()) FOR ActionDate;

        IF NOT EXISTS
        (
            SELECT 1 FROM sys.indexes
            WHERE object_id=OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory')
              AND name='IX_PIP_T_InspectionApprovalHistory_Entity'
        )
            CREATE NONCLUSTERED INDEX IX_PIP_T_InspectionApprovalHistory_Entity
                ON dbo.PIP_T_InspectionApprovalHistory(EntityType,EntityID,ApprovalEventID);

        IF NOT EXISTS
        (
            SELECT 1 FROM sys.indexes
            WHERE object_id=OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory')
              AND name='IX_PIP_T_InspectionApprovalHistory_QueueHistory'
        )
            CREATE NONCLUSTERED INDEX IX_PIP_T_InspectionApprovalHistory_QueueHistory
                ON dbo.PIP_T_InspectionApprovalHistory
                   (EntityType,EntityID,StageCode,ActionCode,ActionDate)
                INCLUDE (ApprovalEventID);

        IF @OutboxObjectID IS NOT NULL
           AND COL_LENGTH('dbo.PIP_T_InspectionEmailOutbox','ApprovalEventID') IS NOT NULL
           AND NOT EXISTS
           (
               SELECT 1 FROM sys.foreign_keys
               WHERE parent_object_id=@OutboxObjectID
                 AND referenced_object_id=OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory')
           )
        BEGIN
            ALTER TABLE dbo.PIP_T_InspectionEmailOutbox WITH CHECK
                ADD CONSTRAINT FK_PIP_T_InspectionEmailOutbox_ApprovalHistory
                    FOREIGN KEY (ApprovalEventID)
                    REFERENCES dbo.PIP_T_InspectionApprovalHistory(ApprovalEventID);
        END;

        IF OBJECT_ID('dbo.PIP_T_InspectionApprovalHistorySequence','U') IS NULL
        BEGIN
            CREATE TABLE dbo.PIP_T_InspectionApprovalHistorySequence
            (
                SequenceID TINYINT NOT NULL,
                LastApprovalEventID BIGINT NOT NULL,
                CONSTRAINT PK_PIP_T_InspectionApprovalHistorySequence PRIMARY KEY CLUSTERED (SequenceID),
                CONSTRAINT CK_PIP_T_InspectionApprovalHistorySequence_SequenceID CHECK (SequenceID=1),
                CONSTRAINT CK_PIP_T_InspectionApprovalHistorySequence_LastID CHECK (LastApprovalEventID>=0)
            );
        END;

        IF NOT EXISTS
        (
            SELECT 1 FROM dbo.PIP_T_InspectionApprovalHistorySequence WITH (UPDLOCK,HOLDLOCK)
            WHERE SequenceID=1
        )
            INSERT dbo.PIP_T_InspectionApprovalHistorySequence(SequenceID,LastApprovalEventID)
            VALUES(1,@MaxApprovalEventID);
        ELSE
            UPDATE dbo.PIP_T_InspectionApprovalHistorySequence
            SET LastApprovalEventID=CASE WHEN LastApprovalEventID<@MaxApprovalEventID
                                         THEN @MaxApprovalEventID ELSE LastApprovalEventID END
            WHERE SequenceID=1;

        IF ISNULL(COLUMNPROPERTY(OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory'),'ApprovalEventID','IsIdentity'),-1)<>0
            RAISERROR('ApprovalEventID is still marked as IDENTITY after replacement.',16,1);

        COMMIT TRANSACTION;
        PRINT 'PIP_T_InspectionApprovalHistory.ApprovalEventID is now a non-IDENTITY BIGINT. Existing IDs and rows were preserved.';
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        DECLARE @MigrationError NVARCHAR(4000),@MigrationSeverity INT,@MigrationState INT;
        SELECT @MigrationError=ERROR_MESSAGE(),
               @MigrationSeverity=ERROR_SEVERITY(),
               @MigrationState=ERROR_STATE();
        RAISERROR(@MigrationError,@MigrationSeverity,@MigrationState);
        RETURN;
    END CATCH;
END
ELSE
BEGIN
    PRINT 'ApprovalEventID is already non-IDENTITY. Table rebuild skipped.';
END;
GO

/* Ensure the allocator exists and is synchronized even when the table was already non-IDENTITY. */
IF OBJECT_ID('dbo.PIP_T_InspectionApprovalHistorySequence','U') IS NULL
BEGIN
    CREATE TABLE dbo.PIP_T_InspectionApprovalHistorySequence
    (
        SequenceID TINYINT NOT NULL,
        LastApprovalEventID BIGINT NOT NULL,
        CONSTRAINT PK_PIP_T_InspectionApprovalHistorySequence PRIMARY KEY CLUSTERED (SequenceID),
        CONSTRAINT CK_PIP_T_InspectionApprovalHistorySequence_SequenceID CHECK (SequenceID=1),
        CONSTRAINT CK_PIP_T_InspectionApprovalHistorySequence_LastID CHECK (LastApprovalEventID>=0)
    );
END;
GO

DECLARE @ApprovalHistoryMaxID BIGINT;
SELECT @ApprovalHistoryMaxID=ISNULL(MAX(ApprovalEventID),0)
FROM dbo.PIP_T_InspectionApprovalHistory;

IF NOT EXISTS (SELECT 1 FROM dbo.PIP_T_InspectionApprovalHistorySequence WHERE SequenceID=1)
    INSERT dbo.PIP_T_InspectionApprovalHistorySequence(SequenceID,LastApprovalEventID)
    VALUES(1,@ApprovalHistoryMaxID);
ELSE
    UPDATE dbo.PIP_T_InspectionApprovalHistorySequence
    SET LastApprovalEventID=CASE WHEN LastApprovalEventID<@ApprovalHistoryMaxID
                                 THEN @ApprovalHistoryMaxID ELSE LastApprovalEventID END
    WHERE SequenceID=1;
GO

IF OBJECT_ID('dbo.spUTL_PIP_T_InspectionApprovalHistory_AllocateRange','P') IS NULL
    EXEC('CREATE PROCEDURE dbo.spUTL_PIP_T_InspectionApprovalHistory_AllocateRange AS RETURN 0;');
GO
ALTER PROCEDURE dbo.spUTL_PIP_T_InspectionApprovalHistory_AllocateRange
    @p_Count INT,
    @p_FirstApprovalEventID BIGINT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @p_Count IS NULL OR @p_Count<1
    BEGIN
        RAISERROR('Approval history ID allocation count must be greater than zero.',16,1);
        RETURN;
    END;

    DECLARE @Allocated TABLE (FirstApprovalEventID BIGINT NOT NULL);

    UPDATE dbo.PIP_T_InspectionApprovalHistorySequence WITH (UPDLOCK,HOLDLOCK)
    SET LastApprovalEventID=LastApprovalEventID+CONVERT(BIGINT,@p_Count)
    OUTPUT deleted.LastApprovalEventID+CONVERT(BIGINT,1)
        INTO @Allocated(FirstApprovalEventID)
    WHERE SequenceID=1;

    IF @@ROWCOUNT<>1
    BEGIN
        RAISERROR('Approval history ID sequence row is missing. Run InspectionEmailApproval_Schema.sql.',16,1);
        RETURN;
    END;

    SELECT @p_FirstApprovalEventID=FirstApprovalEventID
    FROM @Allocated;
END;
GO

IF ISNULL(COLUMNPROPERTY(OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory'),'ApprovalEventID','IsIdentity'),-1)<>0
    RAISERROR('Verification failed: ApprovalEventID must not be IDENTITY.',16,1);
GO
