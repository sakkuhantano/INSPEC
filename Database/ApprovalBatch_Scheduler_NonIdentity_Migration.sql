/*
  INSPEC - Convert active ApprovalBatchID and SchedulerSectionLog.ID columns
  from IDENTITY to explicit MAX(ID)+1 keys.

  Prerequisites:
    1. Database/StandardInspection_ApprovalBatch.sql
    2. Database/StandardInspection_ApprovalBatch_Void.sql
    3. Database/InspectionScheduledChiefBatch.sql

  SQL Server 2008 compatible. Existing row IDs and all table data are copied.
  The PIP_T_Inspection -> ApprovalBatch FK is dropped and recreated around
  the ApprovalBatch table swap. Unknown FK dependencies cause a safe abort.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @BatchObjectID INT,
            @SchedulerObjectID INT,
            @BatchIsIdentity BIT,
            @SchedulerIsIdentity BIT,
            @OldRowCount BIGINT,
            @NewRowCount BIGINT,
            @FKName SYSNAME,
            @FKParentObjectID INT,
            @FKParentSchema SYSNAME,
            @FKParentTable SYSNAME,
            @SQL NVARCHAR(4000);

    SET @BatchObjectID=OBJECT_ID('dbo.PIP_T_Inspection_ApprovalBatch','U');
    SET @SchedulerObjectID=OBJECT_ID('dbo.INSPEC_SchedulerSectionLog','U');

    IF @BatchObjectID IS NOT NULL
    BEGIN
        SELECT @BatchIsIdentity=is_identity
        FROM sys.columns
        WHERE object_id=@BatchObjectID AND name='ApprovalBatchID';

        IF ISNULL(@BatchIsIdentity,0)=1
        BEGIN
            IF OBJECT_ID('dbo.PIP_T_Inspection_ApprovalBatch_NoIdentity','U') IS NOT NULL
               OR OBJECT_ID('dbo.PIP_T_Inspection_ApprovalBatch_IdentityBackup','U') IS NOT NULL
                RAISERROR('ApprovalBatch migration shadow/backup table already exists. Inspect the previous migration before retrying.',16,1);

            IF COL_LENGTH('dbo.PIP_T_Inspection_ApprovalBatch','VoidedBy') IS NULL
               OR COL_LENGTH('dbo.PIP_T_Inspection_ApprovalBatch','VoidedDate') IS NULL
               OR COL_LENGTH('dbo.PIP_T_Inspection_ApprovalBatch','VoidRemark') IS NULL
                RAISERROR('Run StandardInspection_ApprovalBatch_Void.sql before the non-identity migration.',16,1);

            /* Only the two known child tables may reference ApprovalBatch.
               Both incoming FKs are dropped before the table swap and recreated
               against the replacement table. Unknown dependencies still abort. */
            IF EXISTS
            (
                SELECT 1
                FROM sys.foreign_keys
                WHERE referenced_object_id=@BatchObjectID
                  AND parent_object_id NOT IN
                  (
                      OBJECT_ID('dbo.PIP_T_Inspection'),
                      OBJECT_ID('dbo.PIP_T_Inspection_ApprovalBatchApproverToken')
                  )
            )
            OR EXISTS
            (
                SELECT 1 FROM sys.foreign_keys
                WHERE parent_object_id=@BatchObjectID
            )
                RAISERROR('ApprovalBatch has an unexpected foreign-key dependency. Migration stopped without changing the table.',16,1);

            CREATE TABLE dbo.PIP_T_Inspection_ApprovalBatch_NoIdentity
            (
                ApprovalBatchID BIGINT NOT NULL,
                BatchNo VARCHAR(10) NOT NULL,
                CompanyID VARCHAR(10) NOT NULL,
                LocationID VARCHAR(3) NOT NULL,
                SectionID VARCHAR(10) NOT NULL,
                InspectionDate DATETIME NOT NULL,
                ProfitCenterNo VARCHAR(20) NOT NULL,
                WorkflowKey VARCHAR(30) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_WorkflowKey_NoIdentity DEFAULT ('STANDARD'),
                CreatedBy VARCHAR(50) NOT NULL,
                CreatedDate DATETIME NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_CreatedDate_NoIdentity DEFAULT (GETDATE()),
                SentDate DATETIME NULL,
                BatchStatus VARCHAR(20) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_BatchStatus_NoIdentity DEFAULT ('PENDING'),
                ApprovedBy VARCHAR(50) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_ApprovedBy_NoIdentity DEFAULT (''),
                ApprovedDate DATETIME NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_ApprovedDate_NoIdentity DEFAULT ('19000101'),
                EmailStatus VARCHAR(20) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_EmailStatus_NoIdentity DEFAULT ('NOT_REQUIRED'),
                ChiefRecipients VARCHAR(4000) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_ChiefRecipients_NoIdentity DEFAULT (''),
                EmailTo VARCHAR(4000) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_EmailTo_NoIdentity DEFAULT (''),
                ReportSnapshotFolder NVARCHAR(1000) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_ReportSnapshotFolder_NoIdentity DEFAULT (N''),
                EmailError NVARCHAR(2000) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_EmailError_NoIdentity DEFAULT (N''),
                EmailAttemptCount INT NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_EmailAttemptCount_NoIdentity DEFAULT (0),
                LastEmailAttemptDate DATETIME NULL,
                FailureNoticeSentDate DATETIME NULL,
                VoidedBy VARCHAR(50) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_VoidedBy_NoIdentity DEFAULT (''),
                VoidedDate DATETIME NULL,
                VoidRemark NVARCHAR(500) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_VoidRemark_NoIdentity DEFAULT (N''),
                CONSTRAINT PK_PIP_T_Inspection_ApprovalBatch_NoIdentity PRIMARY KEY CLUSTERED (ApprovalBatchID),
                CONSTRAINT CK_PIP_T_Inspection_ApprovalBatch_BatchStatus_NoIdentity
                    CHECK (BatchStatus IN ('PENDING','APPROVED','VOID')),
                CONSTRAINT CK_PIP_T_Inspection_ApprovalBatch_EmailStatus_NoIdentity
                    CHECK (EmailStatus IN ('NOT_REQUIRED','PENDING','SENT','FAILED'))
            );

            INSERT dbo.PIP_T_Inspection_ApprovalBatch_NoIdentity
            (
                ApprovalBatchID,BatchNo,CompanyID,LocationID,SectionID,InspectionDate,ProfitCenterNo,
                WorkflowKey,CreatedBy,CreatedDate,SentDate,BatchStatus,ApprovedBy,ApprovedDate,
                EmailStatus,ChiefRecipients,EmailTo,ReportSnapshotFolder,EmailError,EmailAttemptCount,
                LastEmailAttemptDate,FailureNoticeSentDate,VoidedBy,VoidedDate,VoidRemark
            )
            SELECT
                ApprovalBatchID,BatchNo,CompanyID,LocationID,SectionID,InspectionDate,ProfitCenterNo,
                WorkflowKey,CreatedBy,CreatedDate,SentDate,BatchStatus,ApprovedBy,ApprovedDate,
                EmailStatus,ChiefRecipients,EmailTo,ReportSnapshotFolder,EmailError,EmailAttemptCount,
                LastEmailAttemptDate,FailureNoticeSentDate,VoidedBy,VoidedDate,VoidRemark
            FROM dbo.PIP_T_Inspection_ApprovalBatch;

            SELECT @OldRowCount=COUNT_BIG(*) FROM dbo.PIP_T_Inspection_ApprovalBatch;
            SELECT @NewRowCount=COUNT_BIG(*) FROM dbo.PIP_T_Inspection_ApprovalBatch_NoIdentity;
            IF @OldRowCount<>@NewRowCount
                RAISERROR('ApprovalBatch row count validation failed. Migration rolled back.',16,1);

            DECLARE ApprovalBatchFKCursor CURSOR LOCAL FAST_FORWARD FOR
                SELECT FK.name,FK.parent_object_id,
                       OBJECT_SCHEMA_NAME(FK.parent_object_id),
                       OBJECT_NAME(FK.parent_object_id)
                FROM sys.foreign_keys FK
                WHERE FK.referenced_object_id=@BatchObjectID
                  AND FK.parent_object_id IN
                  (
                      OBJECT_ID('dbo.PIP_T_Inspection'),
                      OBJECT_ID('dbo.PIP_T_Inspection_ApprovalBatchApproverToken')
                  );
            OPEN ApprovalBatchFKCursor;
            FETCH NEXT FROM ApprovalBatchFKCursor
                INTO @FKName,@FKParentObjectID,@FKParentSchema,@FKParentTable;
            WHILE @@FETCH_STATUS=0
            BEGIN
                SET @SQL=N'ALTER TABLE '+QUOTENAME(@FKParentSchema)+N'.'+QUOTENAME(@FKParentTable)
                       +N' DROP CONSTRAINT '+QUOTENAME(@FKName)+N';';
                EXEC sp_executesql @SQL;
                FETCH NEXT FROM ApprovalBatchFKCursor
                    INTO @FKName,@FKParentObjectID,@FKParentSchema,@FKParentTable;
            END;
            CLOSE ApprovalBatchFKCursor;
            DEALLOCATE ApprovalBatchFKCursor;

            EXEC sys.sp_rename
                @objname=N'dbo.PIP_T_Inspection_ApprovalBatch',
                @newname=N'PIP_T_Inspection_ApprovalBatch_IdentityBackup',
                @objtype=N'OBJECT';
            EXEC sys.sp_rename
                @objname=N'dbo.PIP_T_Inspection_ApprovalBatch_NoIdentity',
                @newname=N'PIP_T_Inspection_ApprovalBatch',
                @objtype=N'OBJECT';

            IF OBJECT_ID('dbo.PIP_T_Inspection','U') IS NOT NULL
               AND COL_LENGTH('dbo.PIP_T_Inspection','ApprovalBatchID') IS NOT NULL
               AND NOT EXISTS
                   (SELECT 1 FROM sys.foreign_keys WHERE name='FK_PIP_T_Inspection_ApprovalBatch')
            BEGIN
                ALTER TABLE dbo.PIP_T_Inspection WITH CHECK
                    ADD CONSTRAINT FK_PIP_T_Inspection_ApprovalBatch
                    FOREIGN KEY (ApprovalBatchID)
                    REFERENCES dbo.PIP_T_Inspection_ApprovalBatch(ApprovalBatchID);
            END;

            IF OBJECT_ID('dbo.PIP_T_Inspection_ApprovalBatchApproverToken','U') IS NOT NULL
               AND COL_LENGTH('dbo.PIP_T_Inspection_ApprovalBatchApproverToken','ApprovalBatchID') IS NOT NULL
               AND NOT EXISTS
                   (SELECT 1 FROM sys.foreign_keys
                    WHERE name='FK_PIP_T_Inspection_ApprovalBatchApproverToken_Batch')
            BEGIN
                ALTER TABLE dbo.PIP_T_Inspection_ApprovalBatchApproverToken WITH CHECK
                    ADD CONSTRAINT FK_PIP_T_Inspection_ApprovalBatchApproverToken_Batch
                    FOREIGN KEY (ApprovalBatchID)
                    REFERENCES dbo.PIP_T_Inspection_ApprovalBatch(ApprovalBatchID);
            END;

            CREATE UNIQUE NONCLUSTERED INDEX UX_PIP_T_Inspection_ApprovalBatch_BatchNo
                ON dbo.PIP_T_Inspection_ApprovalBatch(BatchNo);
            CREATE NONCLUSTERED INDEX IX_PIP_T_Inspection_ApprovalBatch_Queue
                ON dbo.PIP_T_Inspection_ApprovalBatch(CompanyID,LocationID,BatchStatus,InspectionDate,SectionID);

            DROP TABLE dbo.PIP_T_Inspection_ApprovalBatch_IdentityBackup;
        END;
    END;

    IF @SchedulerObjectID IS NOT NULL
    BEGIN
        SELECT @SchedulerIsIdentity=is_identity
        FROM sys.columns
        WHERE object_id=@SchedulerObjectID AND name='ID';

        IF ISNULL(@SchedulerIsIdentity,0)=1
        BEGIN
            IF OBJECT_ID('dbo.INSPEC_SchedulerSectionLog_NoIdentity','U') IS NOT NULL
               OR OBJECT_ID('dbo.INSPEC_SchedulerSectionLog_IdentityBackup','U') IS NOT NULL
                RAISERROR('SchedulerSectionLog migration shadow/backup table already exists. Inspect the previous migration before retrying.',16,1);

            IF EXISTS
            (
                SELECT 1 FROM sys.foreign_keys
                WHERE referenced_object_id=@SchedulerObjectID
                   OR parent_object_id=@SchedulerObjectID
            )
                RAISERROR('SchedulerSectionLog has an unexpected foreign-key dependency. Migration stopped without changing the table.',16,1);

            CREATE TABLE dbo.INSPEC_SchedulerSectionLog_NoIdentity
            (
                ID BIGINT NOT NULL,
                JobRunID UNIQUEIDENTIFIER NOT NULL,
                CompanyID VARCHAR(10) NOT NULL,
                LocationID VARCHAR(3) NOT NULL,
                SectionID VARCHAR(10) NOT NULL,
                InspectionDate DATETIME NOT NULL,
                WorkflowKey VARCHAR(30) NOT NULL CONSTRAINT DF_INSPEC_SchedulerSectionLog_WorkflowKey_NoIdentity DEFAULT ('STANDARD'),
                RunStatus VARCHAR(20) NOT NULL,
                BatchesCreated INT NOT NULL,
                InspectionsBatched INT NOT NULL,
                EmailsSent INT NOT NULL,
                EmailsFailed INT NOT NULL,
                ErrorMessage NVARCHAR(4000) NOT NULL CONSTRAINT DF_INSPEC_SchedulerSectionLog_ErrorMessage_NoIdentity DEFAULT (N''),
                LoggedDate DATETIME NOT NULL CONSTRAINT DF_INSPEC_SchedulerSectionLog_LoggedDate_NoIdentity DEFAULT (GETDATE()),
                CONSTRAINT PK_INSPEC_SchedulerSectionLog_NoIdentity PRIMARY KEY CLUSTERED (ID)
            );

            INSERT dbo.INSPEC_SchedulerSectionLog_NoIdentity
            (
                ID,JobRunID,CompanyID,LocationID,SectionID,InspectionDate,WorkflowKey,RunStatus,
                BatchesCreated,InspectionsBatched,EmailsSent,EmailsFailed,ErrorMessage,LoggedDate
            )
            SELECT
                ID,JobRunID,CompanyID,LocationID,SectionID,InspectionDate,WorkflowKey,RunStatus,
                BatchesCreated,InspectionsBatched,EmailsSent,EmailsFailed,ErrorMessage,LoggedDate
            FROM dbo.INSPEC_SchedulerSectionLog;

            SELECT @OldRowCount=COUNT_BIG(*) FROM dbo.INSPEC_SchedulerSectionLog;
            SELECT @NewRowCount=COUNT_BIG(*) FROM dbo.INSPEC_SchedulerSectionLog_NoIdentity;
            IF @OldRowCount<>@NewRowCount
                RAISERROR('SchedulerSectionLog row count validation failed. Migration rolled back.',16,1);

            EXEC sys.sp_rename
                @objname=N'dbo.INSPEC_SchedulerSectionLog',
                @newname=N'INSPEC_SchedulerSectionLog_IdentityBackup',
                @objtype=N'OBJECT';
            EXEC sys.sp_rename
                @objname=N'dbo.INSPEC_SchedulerSectionLog_NoIdentity',
                @newname=N'INSPEC_SchedulerSectionLog',
                @objtype=N'OBJECT';

            CREATE NONCLUSTERED INDEX IX_INSPEC_SchedulerSectionLog_JobRunID
                ON dbo.INSPEC_SchedulerSectionLog(JobRunID,CompanyID,LocationID,SectionID,InspectionDate);
            CREATE NONCLUSTERED INDEX IX_INSPEC_SchedulerSectionLog_Workflow
                ON dbo.INSPEC_SchedulerSectionLog(JobRunID,CompanyID,LocationID,SectionID,InspectionDate,WorkflowKey);

            DROP TABLE dbo.INSPEC_SchedulerSectionLog_IdentityBackup;
        END;
    END;

    COMMIT TRANSACTION;

    /* Force dependent approval procedures to compile against the replacement table object. */
    IF OBJECT_ID('dbo.spUTL_PIP_T_Inspection_ApprovalBatch_Create','P') IS NOT NULL
        EXEC sp_recompile N'dbo.spUTL_PIP_T_Inspection_ApprovalBatch_Create';
    IF OBJECT_ID('dbo.spUTL_PIP_T_Inspection_ApprovalBatch_CreateScheduledProfitCenter','P') IS NOT NULL
        EXEC sp_recompile N'dbo.spUTL_PIP_T_Inspection_ApprovalBatch_CreateScheduledProfitCenter';
    IF OBJECT_ID('dbo.spUTL_PIP_T_Inspection_ApprovalBatch_Approve','P') IS NOT NULL
        EXEC sp_recompile N'dbo.spUTL_PIP_T_Inspection_ApprovalBatch_Approve';
    IF OBJECT_ID('dbo.spUTL_PIP_T_Inspection_ApprovalBatch_ApproveByEmailLink','P') IS NOT NULL
        EXEC sp_recompile N'dbo.spUTL_PIP_T_Inspection_ApprovalBatch_ApproveByEmailLink';
    IF OBJECT_ID('dbo.spUTL_PIP_T_Inspection_ApprovalBatch_Void','P') IS NOT NULL
        EXEC sp_recompile N'dbo.spUTL_PIP_T_Inspection_ApprovalBatch_Void';

    SELECT
        DB_NAME() AS DatabaseName,
        CASE WHEN EXISTS
             (SELECT 1 FROM sys.columns
              WHERE object_id=OBJECT_ID('dbo.PIP_T_Inspection_ApprovalBatch')
                AND name='ApprovalBatchID' AND is_identity=1)
             THEN 'IDENTITY' ELSE 'NON-IDENTITY' END AS ApprovalBatchIDStatus,
        CASE WHEN EXISTS
             (SELECT 1 FROM sys.columns
              WHERE object_id=OBJECT_ID('dbo.INSPEC_SchedulerSectionLog')
                AND name='ID' AND is_identity=1)
             THEN 'IDENTITY' ELSE 'NON-IDENTITY' END AS SchedulerSectionLogIDStatus;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    DECLARE @ErrorMessage NVARCHAR(4000),@ErrorSeverity INT,@ErrorState INT;
    SELECT @ErrorMessage=ERROR_MESSAGE(),@ErrorSeverity=ERROR_SEVERITY(),@ErrorState=ERROR_STATE();
    RAISERROR(@ErrorMessage,@ErrorSeverity,@ErrorState);
END CATCH;
