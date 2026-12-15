/*
  STANDARD Inspection approval batch.
  SQL Server 2008 compatible; no detail table is used.
  PIP_T_Inspection.ApprovalBatchID links inspections directly to the header.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID('dbo.PIP_T_Inspection_ApprovalBatch','U') IS NULL
BEGIN
    CREATE TABLE dbo.PIP_T_Inspection_ApprovalBatch
    (
        ApprovalBatchID BIGINT NOT NULL,
        BatchNo VARCHAR(10) NOT NULL,
        CompanyID VARCHAR(10) NOT NULL,
        LocationID VARCHAR(3) NOT NULL,
        SectionID VARCHAR(10) NOT NULL,
        InspectionDate DATETIME NOT NULL,
        ProfitCenterNo VARCHAR(20) NOT NULL,
        WorkflowKey VARCHAR(30) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_WorkflowKey DEFAULT ('STANDARD'),
        CreatedBy VARCHAR(50) NOT NULL,
        CreatedDate DATETIME NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_CreatedDate DEFAULT (GETDATE()),
        SentDate DATETIME NULL,
        BatchStatus VARCHAR(20) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_BatchStatus DEFAULT ('PENDING'),
        ApprovedBy VARCHAR(50) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_ApprovedBy DEFAULT (''),
        ApprovedDate DATETIME NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_ApprovedDate DEFAULT ('19000101'),
        EmailStatus VARCHAR(20) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_EmailStatus DEFAULT ('NOT_REQUIRED'),
        ChiefRecipients VARCHAR(4000) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_ChiefRecipients DEFAULT (''),
        EmailTo VARCHAR(4000) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_EmailTo DEFAULT (''),
        ReportSnapshotFolder NVARCHAR(1000) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_ReportSnapshotFolder DEFAULT (N''),
        EmailError NVARCHAR(2000) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_EmailError DEFAULT (N''),
        EmailAttemptCount INT NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_EmailAttemptCount DEFAULT (0),
        LastEmailAttemptDate DATETIME NULL,
        FailureNoticeSentDate DATETIME NULL,
        CONSTRAINT PK_PIP_T_Inspection_ApprovalBatch PRIMARY KEY CLUSTERED (ApprovalBatchID),
        CONSTRAINT CK_PIP_T_Inspection_ApprovalBatch_BatchStatus
            CHECK (BatchStatus IN ('PENDING','APPROVED')),
        CONSTRAINT CK_PIP_T_Inspection_ApprovalBatch_EmailStatus
            CHECK (EmailStatus IN ('NOT_REQUIRED','PENDING','SENT','FAILED'))
    );
END;
GO

IF COL_LENGTH('dbo.PIP_T_Inspection_ApprovalBatch','BatchNo') IS NULL
    ALTER TABLE dbo.PIP_T_Inspection_ApprovalBatch ADD BatchNo VARCHAR(10) NULL;
GO

IF COL_LENGTH('dbo.PIP_T_Inspection_ApprovalBatch','FailureNoticeSentDate') IS NULL
    ALTER TABLE dbo.PIP_T_Inspection_ApprovalBatch ADD FailureNoticeSentDate DATETIME NULL;
GO

/* Backfill legacy headers once, preserving existing numbers and continuing
   each YYYYMM sequence after the highest number already assigned in that month. */
IF EXISTS (SELECT 1 FROM dbo.PIP_T_Inspection_ApprovalBatch WHERE BatchNo IS NULL)
BEGIN
    DECLARE @BatchNoBackfillMax INT;
    ;WITH ExistingBatchNo AS
    (
        SELECT LEFT(BatchNo,6) MonthKey,MAX(CAST(RIGHT(BatchNo,4) AS INT)) MaxSequence
        FROM dbo.PIP_T_Inspection_ApprovalBatch
        WHERE BatchNo IS NOT NULL
          AND LEN(BatchNo)=10
          AND BatchNo NOT LIKE '%[^0-9]%'
        GROUP BY LEFT(BatchNo,6)
    ),
    MissingBatchNo AS
    (
        SELECT B.ApprovalBatchID,CONVERT(CHAR(6),B.CreatedDate,112) MonthKey,
               ROW_NUMBER() OVER
                 (PARTITION BY CONVERT(CHAR(6),B.CreatedDate,112) ORDER BY B.CreatedDate,B.ApprovalBatchID) RowNo
        FROM dbo.PIP_T_Inspection_ApprovalBatch B
        WHERE B.BatchNo IS NULL
    )
    SELECT @BatchNoBackfillMax=MAX(ISNULL(E.MaxSequence,0)+M.RowNo)
    FROM MissingBatchNo M
    LEFT JOIN ExistingBatchNo E ON E.MonthKey=M.MonthKey;

    IF ISNULL(@BatchNoBackfillMax,0)>9999
    BEGIN
        RAISERROR('Approval BatchNo sequence exceeds 9999 for a month. Resolve the legacy batch numbering before deployment.',16,1);
        RETURN;
    END;

    ;WITH ExistingBatchNo AS
    (
        SELECT LEFT(BatchNo,6) MonthKey,MAX(CAST(RIGHT(BatchNo,4) AS INT)) MaxSequence
        FROM dbo.PIP_T_Inspection_ApprovalBatch
        WHERE BatchNo IS NOT NULL
          AND LEN(BatchNo)=10
          AND BatchNo NOT LIKE '%[^0-9]%'
        GROUP BY LEFT(BatchNo,6)
    ),
    MissingBatchNo AS
    (
        SELECT B.ApprovalBatchID,CONVERT(CHAR(6),B.CreatedDate,112) MonthKey,
               ROW_NUMBER() OVER
                 (PARTITION BY CONVERT(CHAR(6),B.CreatedDate,112) ORDER BY B.CreatedDate,B.ApprovalBatchID) RowNo
        FROM dbo.PIP_T_Inspection_ApprovalBatch B
        WHERE B.BatchNo IS NULL
    )
    UPDATE B
       SET B.BatchNo=M.MonthKey+
           RIGHT('0000'+CONVERT(VARCHAR(10),ISNULL(E.MaxSequence,0)+M.RowNo),4)
    FROM dbo.PIP_T_Inspection_ApprovalBatch B
    JOIN MissingBatchNo M ON M.ApprovalBatchID=B.ApprovalBatchID
    LEFT JOIN ExistingBatchNo E ON E.MonthKey=M.MonthKey;
END;
GO

IF EXISTS
(
    SELECT 1 FROM dbo.PIP_T_Inspection_ApprovalBatch
    WHERE BatchNo IS NULL OR LEN(BatchNo)<>10 OR BatchNo LIKE '%[^0-9]%'
)
BEGIN
    RAISERROR('Approval BatchNo contains invalid or missing values.',16,1);
    RETURN;
END;
GO

IF EXISTS
(
    SELECT BatchNo FROM dbo.PIP_T_Inspection_ApprovalBatch
    GROUP BY BatchNo HAVING COUNT(*)>1
)
BEGIN
    RAISERROR('Duplicate Approval BatchNo values exist. Resolve them before deployment.',16,1);
    RETURN;
END;
GO

IF EXISTS
(
    SELECT 1 FROM sys.columns
    WHERE object_id=OBJECT_ID('dbo.PIP_T_Inspection_ApprovalBatch')
      AND name='BatchNo' AND is_nullable=1
)
    ALTER TABLE dbo.PIP_T_Inspection_ApprovalBatch ALTER COLUMN BatchNo VARCHAR(10) NOT NULL;
GO

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id=OBJECT_ID('dbo.PIP_T_Inspection_ApprovalBatch')
      AND name='UX_PIP_T_Inspection_ApprovalBatch_BatchNo'
)
    CREATE UNIQUE NONCLUSTERED INDEX UX_PIP_T_Inspection_ApprovalBatch_BatchNo
        ON dbo.PIP_T_Inspection_ApprovalBatch(BatchNo);
GO

IF COL_LENGTH('dbo.PIP_T_Inspection_ApprovalBatch','WorkflowKey') IS NULL
    ALTER TABLE dbo.PIP_T_Inspection_ApprovalBatch ADD WorkflowKey VARCHAR(30) NOT NULL CONSTRAINT DF_PIP_T_Inspection_ApprovalBatch_WorkflowKey DEFAULT ('STANDARD');
GO

IF COL_LENGTH('dbo.PIP_T_Inspection','ApprovalBatchID') IS NULL
    ALTER TABLE dbo.PIP_T_Inspection ADD ApprovalBatchID BIGINT NULL;
GO

/* Human-readable batch number is also stored on each inspection row. */
IF COL_LENGTH('dbo.PIP_T_Inspection','BatchNo') IS NULL
    ALTER TABLE dbo.PIP_T_Inspection ADD BatchNo VARCHAR(10) NOT NULL
        CONSTRAINT DF_PIP_T_Inspection_BatchNo DEFAULT ('') WITH VALUES;
GO

/* Backfill inspection rows already linked to a batch before this column existed. */
UPDATE I
SET BatchNo=B.BatchNo
FROM dbo.PIP_T_Inspection I
JOIN dbo.PIP_T_Inspection_ApprovalBatch B ON B.ApprovalBatchID=I.ApprovalBatchID
WHERE ISNULL(I.BatchNo,'')<>B.BatchNo;
GO

IF NOT EXISTS
(
    SELECT 1 FROM sys.foreign_keys
    WHERE name='FK_PIP_T_Inspection_ApprovalBatch'
      AND parent_object_id=OBJECT_ID('dbo.PIP_T_Inspection')
)
BEGIN
    ALTER TABLE dbo.PIP_T_Inspection WITH CHECK
        ADD CONSTRAINT FK_PIP_T_Inspection_ApprovalBatch
        FOREIGN KEY (ApprovalBatchID)
        REFERENCES dbo.PIP_T_Inspection_ApprovalBatch(ApprovalBatchID);
END;
GO

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id=OBJECT_ID('dbo.PIP_T_Inspection')
      AND name='IX_PIP_T_Inspection_ApprovalBatchID'
)
    CREATE NONCLUSTERED INDEX IX_PIP_T_Inspection_ApprovalBatchID
        ON dbo.PIP_T_Inspection(ApprovalBatchID,InspectionID);
GO

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id=OBJECT_ID('dbo.PIP_T_Inspection_ApprovalBatch')
      AND name='IX_PIP_T_Inspection_ApprovalBatch_Queue'
)
    CREATE NONCLUSTERED INDEX IX_PIP_T_Inspection_ApprovalBatch_Queue
        ON dbo.PIP_T_Inspection_ApprovalBatch(CompanyID,LocationID,BatchStatus,InspectionDate,SectionID);
GO

IF OBJECT_ID('dbo.spUTL_PIP_T_Inspection_ApprovalBatch_Create','P') IS NULL
    EXEC('CREATE PROCEDURE dbo.spUTL_PIP_T_Inspection_ApprovalBatch_Create AS RETURN 0;');
GO
ALTER PROCEDURE dbo.spUTL_PIP_T_Inspection_ApprovalBatch_Create
    @p_InspectionIDs VARCHAR(MAX),
    @p_EmployeeID VARCHAR(50),
    @p_CompanyID VARCHAR(10),
    @p_LocationID VARCHAR(3),
    @p_IsScheduled BIT = 0
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF ISNULL(dbo.fnINSPEC_InspectionWritesEnabled(),0)<>1
    BEGIN
        RAISERROR('INSPEC is in maintenance. Set COMVAL INSPECTION_SYNC_UPLOAD_ENABLED to TRUE before resuming inspection writes.',16,1);
        RETURN;
    END;


    DECLARE @Ids TABLE (InspectionID BIGINT NOT NULL PRIMARY KEY);
    DECLARE @Raw TABLE (Value VARCHAR(50) NOT NULL);
    INSERT @Raw(Value)
    SELECT LTRIM(RTRIM(val))
    FROM dbo.SplitStringConvertToTable(ISNULL(@p_InspectionIDs,''),',')
    WHERE LTRIM(RTRIM(val))<>'';

    IF EXISTS (SELECT 1 FROM @Raw WHERE Value LIKE '%[^0-9]%')
        OR (SELECT COUNT(*) FROM @Raw)=0
    BEGIN
        RAISERROR('Selected InspectionID list is invalid.',16,1);
        RETURN;
    END;

    INSERT @Ids(InspectionID)
    SELECT DISTINCT CONVERT(BIGINT,Value) FROM @Raw;

    IF (SELECT COUNT(*) FROM @Ids)<>(SELECT COUNT(*) FROM @Raw)
    BEGIN
        RAISERROR('Duplicate InspectionID values are not allowed.',16,1);
        RETURN;
    END;

    DECLARE @C VARCHAR(10),@L VARCHAR(3),@S VARCHAR(10),@InspectionDate DATETIME,@ApprovedDate DATETIME,
            @ProfitCenterNo VARCHAR(20),@ChiefRole VARCHAR(20),@Chief VARCHAR(4000),
            @EmailEnabled BIT,@BatchID BIGINT,@SelectedCount INT,@WorkflowKey VARCHAR(30),
            @HasStandard BIT,@HasBatchParam BIT,@BatchParamCount INT,
            @TransactionStarted BIT,@SavepointCreated BIT,
            @WorkflowComValID VARCHAR(60),@WorkflowError NVARCHAR(4000),
            @BatchNo VARCHAR(10),@BatchMonth CHAR(6),@BatchSequence INT,@SectionCount INT;

    SELECT @SelectedCount=COUNT(*) FROM @Ids;
    IF ISNULL(@p_IsScheduled,0)=0
    BEGIN
        IF NOT EXISTS
        (
            SELECT 1 FROM dbo.SysWebUser SU
            WHERE SU.EmployeeID=@p_EmployeeID AND SU.IsActive=1
              AND (UPPER(LTRIM(RTRIM(ISNULL(@p_EmployeeID,''))))='SA' OR EXISTS
                  (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo',SU.EmployeeID,'') M WHERE M.MenuID='20022'))
              AND
              (
                  EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
                          WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                            AND C.CompanyID=@p_CompanyID AND C.LocationID=@p_LocationID)
                  OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip',SU.EmployeeID,'') L
                             WHERE L.CompanyID=@p_CompanyID AND L.LocationID=@p_LocationID)
              )
        )
        BEGIN
            RAISERROR('Employee is not authorized for Inspection approval in this Company/Location.',16,1);
            RETURN;
        END;
    END
    ELSE
    BEGIN
        IF UPPER(LTRIM(RTRIM(ISNULL(@p_EmployeeID,''))))<>'SA'
           OR NOT EXISTS
           (
               SELECT 1 FROM dbo.SysWebUser SU
               JOIN dbo.SysWebUserUserGroup UG ON UG.UserID=SU.UserID
               WHERE SU.EmployeeID=@p_EmployeeID AND SU.IsActive=1
                 AND UG.UserGroupID='administrator'
           )
        BEGIN
            RAISERROR('Scheduled batch requires the active INSPEC administrator identity sa.',16,1);
            RETURN;
        END;
    END;

    SET @TransactionStarted=0;
    SET @SavepointCreated=0;

    BEGIN TRY
        IF @@TRANCOUNT=0
        BEGIN
            BEGIN TRANSACTION;
            SET @TransactionStarted=1;
        END
        ELSE
        BEGIN
            SAVE TRANSACTION ApprovalBatchCreate;
            SET @SavepointCreated=1;
        END;

        IF (SELECT COUNT(*) FROM dbo.PIP_T_Inspection I WITH (UPDLOCK,HOLDLOCK)
            JOIN @Ids X ON X.InspectionID=I.InspectionID
            JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
            WHERE I.CompanyID=@p_CompanyID AND I.LocationID=@p_LocationID
              AND ISNULL(I.IsActive,1)=1 AND I.Status='DONE'
              AND ISNULL(I.IsSubmitted,0)=1 AND ISNULL(I.IsApproved,0)=1
              AND I.ApprovalBatchID IS NULL
              AND NOT (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')
              AND ((ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='STANDARD' AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD')
                   OR (ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH' AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
                       AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM' AND ISNULL(I.IsApproved1,0)=0))
              AND ISNULL(LTRIM(RTRIM(I.InspectionTypeCode)),'')<>''
        )<>@SelectedCount
        BEGIN
            RAISERROR('Every selected inspection must be active, submitted, SPV-approved STANDARD or BATCH/PARAM, and not assigned to another batch.',16,1);
        END;

        SELECT @C=MIN(I.CompanyID),@L=MIN(I.LocationID),@S=MIN(I.SectionID),
               @InspectionDate=MIN(CONVERT(DATETIME,CONVERT(VARCHAR(10),I.InspectionDate,120),120)),
               @ApprovedDate=MIN(CONVERT(DATETIME,CONVERT(VARCHAR(10),I.ApprovedDate,120),120))
        FROM dbo.PIP_T_Inspection I
        JOIN @Ids X ON X.InspectionID=I.InspectionID;
        SELECT @SectionCount=COUNT(DISTINCT I.SectionID) FROM dbo.PIP_T_Inspection I JOIN @Ids X ON X.InspectionID=I.InspectionID;

        IF EXISTS
        (
            SELECT 1 FROM dbo.PIP_T_Inspection I
            JOIN @Ids X ON X.InspectionID=I.InspectionID
            WHERE I.CompanyID<>@C OR I.LocationID<>@L
               OR ISNULL(LTRIM(RTRIM(I.SectionID)),'')=''
               OR I.InspectionDate IS NULL
               OR I.ApprovedDate IS NULL
               OR CONVERT(VARCHAR(10),I.ApprovedDate,120)<>CONVERT(VARCHAR(10),@ApprovedDate,120)
        )
        BEGIN
            RAISERROR('Manual batches require one Company, Location, Section, and SPV Approved Date. Scheduled batches require one Company, Location, Profit Center, and SPV Approved Date.',16,1);
        END;

        IF @C<>@p_CompanyID OR @L<>@p_LocationID
        BEGIN
            RAISERROR('Selected inspections are outside the logged-in Company/Location.',16,1);
        END;

        /* A single selected inspection is allowed as a targeted correction batch,
           so CHIEF can Void only that record. For normal multi-inspection manual batches,
           retain the original complete-group protection. */
        IF ISNULL(@p_IsScheduled,0)=0 AND @SelectedCount>1
           AND
           (
               SELECT COUNT(*)
               FROM dbo.PIP_T_Inspection I WITH (UPDLOCK,HOLDLOCK)
               JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
               WHERE I.CompanyID=@C AND I.LocationID=@L AND I.SectionID IN (SELECT DISTINCT SI.SectionID FROM dbo.PIP_T_Inspection SI JOIN @Ids SX ON SX.InspectionID=SI.InspectionID)
                 AND I.ApprovedDate>=@ApprovedDate
                 AND I.ApprovedDate<DATEADD(DAY,1,@ApprovedDate)
                 AND ISNULL(I.IsActive,1)=1 AND I.Status='DONE'
                 AND ISNULL(I.IsSubmitted,0)=1 AND ISNULL(I.IsApproved,0)=1
                 AND I.ApprovalBatchID IS NULL
                 AND NOT (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')
                 AND ((ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='STANDARD' AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD')
                      OR (ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH' AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
                          AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM' AND ISNULL(I.IsApproved1,0)=0))
                 AND ISNULL(LTRIM(RTRIM(I.InspectionTypeCode)),'')<>''
           )<>@SelectedCount
        BEGIN
            RAISERROR('Multi-inspection manual batches must include all eligible inspections for the selected Sections and SPV Approved Date. Use Select All or send one inspection for targeted correction.',16,1);
        END;

        SELECT @HasStandard=CASE WHEN EXISTS
               (SELECT 1 FROM dbo.PIP_T_Inspection I JOIN @Ids X ON X.InspectionID=I.InspectionID
                JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
                WHERE ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='STANDARD'
                  AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD') THEN 1 ELSE 0 END,
               @HasBatchParam=CASE WHEN EXISTS
               (SELECT 1 FROM dbo.PIP_T_Inspection I JOIN @Ids X ON X.InspectionID=I.InspectionID
                JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
                WHERE ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH'
                  AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
                  AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM') THEN 1 ELSE 0 END;
        IF EXISTS
        (
            SELECT 1 FROM dbo.PIP_T_Inspection I JOIN @Ids X ON X.InspectionID=I.InspectionID
            JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
            WHERE NOT ((ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='STANDARD'
                        AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD')
                    OR (ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH'
                        AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
                        AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM'))
        ) RAISERROR('One batch can contain only STANDARD and BATCH/PARAM inspections; BATCH/INSPECT is not supported.',16,1);

        SET @WorkflowKey=CASE WHEN @HasStandard=1 AND @HasBatchParam=1 THEN 'MIXED'
                              WHEN @HasBatchParam=1 THEN 'BATCH;PARAM' ELSE 'STANDARD' END;
        IF @HasStandard=1 AND NOT EXISTS
        (
            SELECT 1 FROM dbo.SysWebCommonValue C
            WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
              AND C.ID=@C+@L+';STANDARD'
              AND (CHARINDEX('[SPV][TRUE]',UPPER(ISNULL(C.Description,'')))>0 OR CHARINDEX('[SPV][FALSE]',UPPER(ISNULL(C.Description,'')))>0)
              AND (CHARINDEX('[CHIEF][TRUE]',UPPER(ISNULL(C.Description,'')))>0 OR CHARINDEX('[CHIEF][FALSE]',UPPER(ISNULL(C.Description,'')))>0)
        )
        BEGIN
            SET @WorkflowComValID=ISNULL(@C,'')+ISNULL(@L,'')+';STANDARD';
            SET @WorkflowError=N'Workflow COMVAL ['+ISNULL(@WorkflowComValID,'')+N'] is missing or invalid.';
            RAISERROR(@WorkflowError,16,1);
        END;
        IF @HasBatchParam=1 AND NOT EXISTS
        (
            SELECT 1 FROM dbo.SysWebCommonValue C
            WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
              AND C.ID=@C+@L+';BATCH;PARAM'
              AND (CHARINDEX('[SPV][TRUE]',UPPER(ISNULL(C.Description,'')))>0 OR CHARINDEX('[SPV][FALSE]',UPPER(ISNULL(C.Description,'')))>0)
              AND (CHARINDEX('[CHIEF][TRUE]',UPPER(ISNULL(C.Description,'')))>0 OR CHARINDEX('[CHIEF][FALSE]',UPPER(ISNULL(C.Description,'')))>0)
        )
        BEGIN
            SET @WorkflowComValID=ISNULL(@C,'')+ISNULL(@L,'')+';BATCH;PARAM';
            SET @WorkflowError=N'Workflow COMVAL ['+ISNULL(@WorkflowComValID,'')+N'] is missing or invalid.';
            RAISERROR(@WorkflowError,16,1);
        END;

        IF ISNULL(@p_IsScheduled,0)=0 AND EXISTS
        (
            SELECT 1 FROM (SELECT DISTINCT I.SectionID FROM dbo.PIP_T_Inspection I JOIN @Ids X ON X.InspectionID=I.InspectionID) SelectedSections
            WHERE NOT EXISTS
            (
                SELECT 1 FROM dbo.SysWebCommonValue C
                WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
                  AND C.ID=@C+@L+';SPV;'+SelectedSections.SectionID
                  AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(C.Description,';') X WHERE LTRIM(RTRIM(X.val))=@p_EmployeeID)
            )
        )
            RAISERROR('Employee is not configured as SPV for every selected Section.',16,1);

        SELECT @ProfitCenterNo=MIN(UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,'')))))
        FROM dbo.PIP_T_Inspection I JOIN @Ids X ON X.InspectionID=I.InspectionID JOIN dbo.PIP_M_Section S ON S.SectionID=I.SectionID;
        IF ISNULL(@ProfitCenterNo,'')='' OR EXISTS
        (
            SELECT 1 FROM dbo.PIP_T_Inspection I JOIN @Ids X ON X.InspectionID=I.InspectionID
            LEFT JOIN dbo.PIP_M_Section S ON S.SectionID=I.SectionID
            WHERE S.SectionID IS NULL OR UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,''))))<>@ProfitCenterNo
        )
            RAISERROR('All selected Sections must belong to the same Profit Center.',16,1);

        SET @ChiefRole=CASE @ProfitCenterNo WHEN 'PENG' THEN 'CHIEF_ENG' WHEN 'PSEC' THEN 'CHIEF_SEC' WHEN 'PHKP' THEN 'CHIEF_HK' ELSE '' END;
        IF ISNULL(@ChiefRole,'')=''
        BEGIN
            RAISERROR('No CHIEF role is mapped to the Section ProfitCenterNo.',16,1);
        END;

        SELECT @Chief=NULLIF(LTRIM(RTRIM(C.Description)),'')
        FROM dbo.SysWebCommonValue C
        WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
          AND C.ID=@C+@L+';'+@ChiefRole;

        IF ISNULL(@Chief,'')=''
        BEGIN
            RAISERROR('CHIEF approver configuration is missing for this Company/Location and ProfitCenterNo.',16,1);
        END;

        IF EXISTS
        (
            SELECT 1 FROM dbo.SplitStringConvertToTable(@Chief,';') X
            WHERE NOT EXISTS
            (
                SELECT 1 FROM dbo.M_HRD_Employee E
                WHERE E.EmployeeID=LTRIM(RTRIM(X.val)) AND E.CompanyID=@C
                  AND ISNULL(E.TerminationDate,'')=''
                  AND EXISTS (SELECT 1 FROM dbo.SysWebUser SU WHERE SU.EmployeeID=E.EmployeeID AND SU.IsActive=1
                    AND EXISTS (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo',SU.EmployeeID,'') M WHERE M.MenuID='20022'))
                  AND (EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation CL
                    WHERE CL.UserID=E.EmployeeID AND CL.AppID='pip' AND CL.CompanyID=@C AND CL.LocationID=@L)
                    OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip',E.EmployeeID,'') L WHERE L.CompanyID=@C AND L.LocationID=@L))
            )
        )
        BEGIN
            RAISERROR('One or more configured CHIEF approvers are inactive or lack approval access for this ProfitCenter.',16,1);
        END;

        SET @EmailEnabled=CASE WHEN
            (@HasStandard=1 AND dbo.fnINSPEC_ApprovalEmailEnabled(@C,@L,'STANDARD','CHIEF')=1)
            OR (@HasBatchParam=1 AND dbo.fnINSPEC_ApprovalEmailEnabled(@C,@L,'BATCH;PARAM','CHIEF')=1)
            THEN 1 ELSE 0 END;
        /* Email is notification only. Missing recipient addresses must not block batch
           creation; the sender records EmailStatus='FAILED' and CHIEF can still approve
           the batch in the application. */

        /* Human-readable BatchNo: YYYYMM + four-digit monthly sequence.
           UPDLOCK/HOLDLOCK on the unique BatchNo index serializes concurrent
           creators for the same month without using SysWebAutoNum. */
        SET @BatchMonth=CONVERT(CHAR(6),GETDATE(),112);
        SELECT @BatchSequence=ISNULL(MAX(CAST(RIGHT(B.BatchNo,4) AS INT)),0)+1
        FROM dbo.PIP_T_Inspection_ApprovalBatch B WITH
             (UPDLOCK,HOLDLOCK,INDEX(UX_PIP_T_Inspection_ApprovalBatch_BatchNo))
        WHERE B.BatchNo>=@BatchMonth+'0000'
          AND B.BatchNo<=@BatchMonth+'9999';

        IF ISNULL(@BatchSequence,0)>9999
            RAISERROR('Monthly Approval BatchNo sequence has reached 9999.',16,1);

        SET @BatchNo=@BatchMonth+RIGHT('0000'+CONVERT(VARCHAR(4),@BatchSequence),4);

        SELECT @BatchID=ISNULL(MAX(ApprovalBatchID),0)+1
        FROM dbo.PIP_T_Inspection_ApprovalBatch WITH (TABLOCKX,HOLDLOCK);

        INSERT dbo.PIP_T_Inspection_ApprovalBatch
        (
            ApprovalBatchID,BatchNo,CompanyID,LocationID,SectionID,InspectionDate,ProfitCenterNo,WorkflowKey,
            CreatedBy,CreatedDate,SentDate,BatchStatus,EmailStatus,ChiefRecipients
        )
        VALUES
        (
            @BatchID,@BatchNo,@C,@L,CASE WHEN @SectionCount>1 THEN '' ELSE @S END,@InspectionDate,@ProfitCenterNo,@WorkflowKey,
            @p_EmployeeID,GETDATE(),NULL,'PENDING',
            CASE WHEN ISNULL(@EmailEnabled,0)=1 THEN 'PENDING' ELSE 'NOT_REQUIRED' END,
            @Chief
        );


        UPDATE I
        SET ApprovalBatchID=@BatchID,BatchNo=@BatchNo,UpdateUser=@p_EmployeeID,UpdateDate=GETDATE()
        FROM dbo.PIP_T_Inspection I
        JOIN @Ids X ON X.InspectionID=I.InspectionID
        WHERE I.ApprovalBatchID IS NULL;

        IF @@ROWCOUNT<>@SelectedCount
            RAISERROR('Some inspections could not be assigned to the new approval batch.',16,1);

        IF @TransactionStarted=1 COMMIT TRANSACTION;

        SELECT @BatchID AS ApprovalBatchID,@BatchNo AS BatchNo,@C AS CompanyID,@L AS LocationID,
               ISNULL(STUFF((SELECT '; ' + X.SectionID FROM
            (SELECT DISTINCT LTRIM(RTRIM(I.SectionID)) SectionID FROM dbo.PIP_T_Inspection I JOIN @Ids X ON X.InspectionID=I.InspectionID
             WHERE ISNULL(LTRIM(RTRIM(I.SectionID)),'')<>'') X
            ORDER BY X.SectionID FOR XML PATH(''),TYPE).value('.','VARCHAR(500)'),1,2,''),'') AS SectionID,@InspectionDate AS InspectionDate,
               @ProfitCenterNo AS ProfitCenterNo,@WorkflowKey AS WorkflowKey,@ChiefRole AS ChiefRole,
               @Chief AS ChiefRecipients,@EmailEnabled AS EmailEnabled,
               @SelectedCount AS InspectionCount,
               (SELECT COUNT(DISTINCT I.InspectionTypeCode) FROM dbo.PIP_T_Inspection I WHERE I.ApprovalBatchID=@BatchID) AS ReportTypeCount;
    END TRY
    BEGIN CATCH
        IF @TransactionStarted=1 AND XACT_STATE()<>0
            ROLLBACK TRANSACTION;
        ELSE IF @SavepointCreated=1 AND XACT_STATE()=1
            ROLLBACK TRANSACTION ApprovalBatchCreate;
        /* An uncommittable caller-owned transaction (XACT_STATE=-1) is left
           untouched; the caller must roll it back. Never roll back its scope. */
        DECLARE @Err NVARCHAR(4000),@Sev INT,@State INT;
        SELECT @Err=ERROR_MESSAGE(),@Sev=ERROR_SEVERITY(),@State=ERROR_STATE();
        RAISERROR(@Err,@Sev,@State);
        RETURN;
    END CATCH;
END;
GO

IF OBJECT_ID('dbo.spUTL_PIP_T_Inspection_ApprovalBatch_Approve','P') IS NULL
    EXEC('CREATE PROCEDURE dbo.spUTL_PIP_T_Inspection_ApprovalBatch_Approve AS RETURN 0;');
GO
ALTER PROCEDURE dbo.spUTL_PIP_T_Inspection_ApprovalBatch_Approve
    @p_ApprovalBatchID BIGINT,
    @p_EmployeeID VARCHAR(50),
    @p_CompanyID VARCHAR(10),
    @p_LocationID VARCHAR(3)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF ISNULL(dbo.fnINSPEC_InspectionWritesEnabled(),0)<>1
    BEGIN
        RAISERROR('INSPEC is in maintenance. Set COMVAL INSPECTION_SYNC_UPLOAD_ENABLED to TRUE before resuming inspection writes.',16,1);
        RETURN;
    END;


    DECLARE @C VARCHAR(10),@L VARCHAR(3),@S VARCHAR(10),@ChiefRole VARCHAR(20),
            @Chief VARCHAR(4000),@BatchStatus VARCHAR(20),@InspectionCount INT,
            @ProfitCenterNo VARCHAR(20),@InspectionDate DATETIME,@WorkflowKey VARCHAR(30),
            @BatchParamCount INT,@TransactionStarted BIT,@SavepointCreated BIT;

    SET @TransactionStarted=0;
    SET @SavepointCreated=0;

    BEGIN TRY
        IF @@TRANCOUNT=0
        BEGIN
            BEGIN TRANSACTION;
            SET @TransactionStarted=1;
        END
        ELSE
        BEGIN
            SAVE TRANSACTION ApprovalBatchApprove;
            SET @SavepointCreated=1;
        END;

        SELECT @C=CompanyID,@L=LocationID,@S=SectionID,@BatchStatus=BatchStatus,
               @ProfitCenterNo=ProfitCenterNo,@InspectionDate=InspectionDate,@WorkflowKey=WorkflowKey
        FROM dbo.PIP_T_Inspection_ApprovalBatch WITH (UPDLOCK,HOLDLOCK)
        WHERE ApprovalBatchID=@p_ApprovalBatchID;

        IF @C IS NULL OR @BatchStatus<>'PENDING'
            RAISERROR('Approval batch is not available for approval.',16,1);

        IF @C<>@p_CompanyID OR @L<>@p_LocationID
            RAISERROR('Approval batch is outside the logged-in Company/Location.',16,1);

        SET @ChiefRole=CASE UPPER(LTRIM(RTRIM(ISNULL(@ProfitCenterNo,''))))
            WHEN 'PENG' THEN 'CHIEF_ENG' WHEN 'PSEC' THEN 'CHIEF_SEC' WHEN 'PHKP' THEN 'CHIEF_HK' ELSE '' END;
        SELECT @Chief=NULLIF(LTRIM(RTRIM(C.Description)),'')
        FROM dbo.SysWebCommonValue C
        WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
          AND C.ID=@C+@L+';'+@ChiefRole;

        IF ISNULL(@Chief,'')=''
            RAISERROR('Current CHIEF approver configuration is missing.',16,1);

        IF NOT EXISTS
        (
            SELECT 1 FROM dbo.SysWebUser SU
            WHERE SU.EmployeeID=@p_EmployeeID AND SU.IsActive=1
              AND (UPPER(LTRIM(RTRIM(ISNULL(@p_EmployeeID,''))))='SA' OR
                  (
                      EXISTS (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo',SU.EmployeeID,'') M WHERE M.MenuID='20022')
                      AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(@Chief,';') X
                                  WHERE LTRIM(RTRIM(X.val))=@p_EmployeeID)
                      AND EXISTS (SELECT 1 FROM dbo.M_HRD_Employee E
                                  WHERE E.EmployeeID=@p_EmployeeID AND E.CompanyID=@C
                                    AND ISNULL(E.TerminationDate,'')='')
                  ))
              AND
              (
                  EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
                          WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                            AND C.CompanyID=@C AND C.LocationID=@L)
                  OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip',SU.EmployeeID,'') L
                             WHERE L.CompanyID=@C AND L.LocationID=@L)
              )
        )
            RAISERROR('Employee is not an authorized CHIEF approver for this batch.',16,1);

        SELECT @InspectionCount=COUNT(*)
        FROM dbo.PIP_T_Inspection I
        JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
        WHERE I.ApprovalBatchID=@p_ApprovalBatchID
          AND I.CompanyID=@C AND I.LocationID=@L
          AND EXISTS (SELECT 1 FROM dbo.PIP_M_Section PS WHERE PS.SectionID=I.SectionID AND UPPER(LTRIM(RTRIM(ISNULL(PS.ProfitCenterNo,''))))=UPPER(LTRIM(RTRIM(ISNULL(@ProfitCenterNo,'')))))
          AND ISNULL(I.IsActive,1)=1 AND I.Status='DONE'
          AND ISNULL(I.IsSubmitted,0)=1 AND ISNULL(I.IsApproved,0)=1
          AND ((ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='STANDARD' AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD')
               OR (ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH' AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
                   AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM' AND ISNULL(I.IsApproved1,0)=0));

        IF ISNULL(@InspectionCount,0)=0
            RAISERROR('This batch contains no valid SPV-approved STANDARD or BATCH/PARAM inspections.',16,1);

        IF EXISTS
        (
            SELECT 1
            FROM dbo.PIP_T_Inspection I JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
            LEFT JOIN dbo.PIP_M_Section PS ON PS.SectionID=I.SectionID
            WHERE I.ApprovalBatchID=@p_ApprovalBatchID
              AND (I.CompanyID<>@C OR I.LocationID<>@L OR PS.SectionID IS NULL OR UPPER(LTRIM(RTRIM(ISNULL(PS.ProfitCenterNo,''))))<>UPPER(LTRIM(RTRIM(ISNULL(@ProfitCenterNo,''))))
                   OR ISNULL(I.IsActive,1)=0 OR I.Status<>'DONE'
                   OR ISNULL(I.IsSubmitted,0)=0 OR ISNULL(I.IsApproved,0)=0
                   OR NOT ((ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='STANDARD' AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD')
                       OR (ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH'
                           AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH' AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM'
                           AND ISNULL(I.IsApproved1,0)=0)))
        )
            RAISERROR('Batch membership or SPV approval state is inconsistent. No approval was recorded.',16,1);

        SELECT @BatchParamCount=COUNT(*) FROM dbo.PIP_T_Inspection I
        JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
        WHERE I.ApprovalBatchID=@p_ApprovalBatchID
          AND ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH'
          AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
          AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM'
          AND ISNULL(I.IsApproved1,0)=0;
        IF @BatchParamCount>0
        BEGIN
            /*
              Final Chief approval must create any recommended internal Follow Up WO.
              Use the same generator as the individual approval path, inside this
              batch transaction, so an error rolls back both WO creation and approval.
            */
            DECLARE @FollowUpInspectionID BIGINT;
            DECLARE ChiefFollowUpWOCursor CURSOR LOCAL FAST_FORWARD FOR
                SELECT I.InspectionID
                FROM dbo.PIP_T_Inspection I
                JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
                WHERE I.ApprovalBatchID=@p_ApprovalBatchID
                  AND ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH'
                  AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
                  AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM'
                  AND ISNULL(I.IsApproved1,0)=0
                  AND ISNULL(I.FollowUp,'No Follow Up')<>'No Follow Up'
                ORDER BY I.InspectionID;

            OPEN ChiefFollowUpWOCursor;
            FETCH NEXT FROM ChiefFollowUpWOCursor INTO @FollowUpInspectionID;
            WHILE @@FETCH_STATUS=0
            BEGIN
                EXEC dbo.spUTL_PIP_T_Inspection_GenerateFollowUpWO
                    @p_InspectionID=@FollowUpInspectionID,
                    @p_EmployeeID=@p_EmployeeID,
                    @p_CompanyID=@C,
                    @p_LocationID=@L;

                FETCH NEXT FROM ChiefFollowUpWOCursor INTO @FollowUpInspectionID;
            END;
            CLOSE ChiefFollowUpWOCursor;
            DEALLOCATE ChiefFollowUpWOCursor;

            ;WITH ApprovalHistoryRows AS
            (
                SELECT I.InspectionID,I.SectionID,
                       ISNULL
                       (
                           (SELECT MAX(Hist.SeqNo)
                            FROM dbo.PIP_T_InspectionApprovalHistory Hist WITH (UPDLOCK,HOLDLOCK)
                            WHERE Hist.InspectionID=I.InspectionID),
                           0
                       )+1 AS SeqNo
                FROM dbo.PIP_T_Inspection I
                JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
                WHERE I.ApprovalBatchID=@p_ApprovalBatchID
                  AND ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH'
                  AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
                  AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM'
                  AND ISNULL(I.IsApproved1,0)=0
            )
            INSERT dbo.PIP_T_InspectionApprovalHistory
                (SeqNo,EntityType,InspectionID,CompanyID,LocationID,SectionID,StageCode,ActionCode,ActorEmployeeID,ActionDate,Remark)
            SELECT H.SeqNo,
                   'INSPECTION',H.InspectionID,@C,@L,H.SectionID,@ChiefRole,'APPROVED',@p_EmployeeID,GETDATE(),N'Chief batch approval'
            FROM ApprovalHistoryRows H;

            UPDATE I
            SET IsApproved1=1,Approved1By=@p_EmployeeID,Approved1Date=GETDATE(),
                ApprovalRemark='Chief batch approval',ReasonVoid1='',
                UpdateUser=@p_EmployeeID,UpdateDate=GETDATE()
            FROM dbo.PIP_T_Inspection I
            JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
            WHERE I.ApprovalBatchID=@p_ApprovalBatchID
              AND ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH'
              AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
              AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM'
              AND ISNULL(I.IsApproved1,0)=0;
            IF @@ROWCOUNT<>@BatchParamCount
                RAISERROR('Not all BATCH/PARAM inspections could be approved. No batch approval was committed.',16,1);
        END;

        UPDATE dbo.PIP_T_Inspection_ApprovalBatch
        SET BatchStatus='APPROVED',ApprovedBy=@p_EmployeeID,ApprovedDate=GETDATE()
        WHERE ApprovalBatchID=@p_ApprovalBatchID AND BatchStatus='PENDING';

        IF @@ROWCOUNT<>1
            RAISERROR('Approval batch was changed by another request. Refresh the page and try again.',16,1);

        IF @TransactionStarted=1 COMMIT TRANSACTION;

        SELECT @p_ApprovalBatchID AS ApprovalBatchID,@p_EmployeeID AS ApprovedBy,
               GETDATE() AS ApprovedDate,@InspectionCount AS InspectionCount;
    END TRY
    BEGIN CATCH
        IF @TransactionStarted=1 AND XACT_STATE()<>0
            ROLLBACK TRANSACTION;
        ELSE IF @SavepointCreated=1 AND XACT_STATE()=1
            ROLLBACK TRANSACTION ApprovalBatchApprove;
        /* An uncommittable caller-owned transaction (XACT_STATE=-1) is left
           untouched; the caller must roll it back. Never roll back its scope. */
        DECLARE @Err NVARCHAR(4000),@Sev INT,@State INT;
        SELECT @Err=ERROR_MESSAGE(),@Sev=ERROR_SEVERITY(),@State=ERROR_STATE();
        RAISERROR(@Err,@Sev,@State);
        RETURN;
    END CATCH;
END;
GO
