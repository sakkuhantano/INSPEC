/*
  Scheduled Chief approval by ProfitCenter.
  One batch = one Company + Location + ProfitCenter + ApprovedDate.
  SectionID is intentionally stored as empty string because one batch may contain multiple Sections.
  SQL Server 2008 compatible.
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID('dbo.spUTL_PIP_T_Inspection_ApprovalBatch_CreateScheduledProfitCenter','P') IS NULL
    EXEC('CREATE PROCEDURE dbo.spUTL_PIP_T_Inspection_ApprovalBatch_CreateScheduledProfitCenter AS RETURN 0;');
GO

ALTER PROCEDURE dbo.spUTL_PIP_T_Inspection_ApprovalBatch_CreateScheduledProfitCenter
    @p_InspectionIDs VARCHAR(MAX),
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


    BEGIN TRY

    DECLARE @Ids TABLE (InspectionID BIGINT NOT NULL PRIMARY KEY);
    INSERT @Ids(InspectionID)
    SELECT DISTINCT CONVERT(BIGINT, LTRIM(RTRIM(val)))
    FROM dbo.SplitStringConvertToTable(ISNULL(@p_InspectionIDs,''),',')
    WHERE LTRIM(RTRIM(val))<>''
      AND LTRIM(RTRIM(val)) NOT LIKE '%[^0-9]%';

    IF (SELECT COUNT(*) FROM @Ids)=0
        RAISERROR('Scheduled ProfitCenter batch tidak memiliki InspectionID yang valid.',16,1);

    IF UPPER(LTRIM(RTRIM(ISNULL(@p_EmployeeID,''))))<>'SA'
       OR NOT EXISTS
       (
           SELECT 1 FROM dbo.SysWebUser SU
           JOIN dbo.SysWebUserUserGroup UG ON UG.UserID=SU.UserID
           WHERE SU.EmployeeID=@p_EmployeeID AND SU.IsActive=1
             AND UG.UserGroupID='administrator'
       )
        RAISERROR('Scheduled ProfitCenter batch requires the active INSPEC administrator identity sa.',16,1);

    DECLARE @C VARCHAR(10),@L VARCHAR(3),@InspectionDate DATETIME,
            @ProfitCenterNo VARCHAR(20),@ChiefRole VARCHAR(20),@Chief VARCHAR(4000),
            @WorkflowKey VARCHAR(30),@HasStandard BIT,@HasBatchParam BIT,
            @EmailEnabled BIT,@BatchID BIGINT,@SelectedCount INT,
            @BatchNo VARCHAR(10),@BatchMonth CHAR(6),@BatchSequence INT,
            @WorkflowComValID VARCHAR(60),@WorkflowError NVARCHAR(4000);

    SELECT @SelectedCount=COUNT(*) FROM @Ids;

    IF
    (
        SELECT COUNT(*)
        FROM dbo.PIP_T_Inspection I WITH (UPDLOCK,HOLDLOCK)
        JOIN @Ids X ON X.InspectionID=I.InspectionID
        JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
        JOIN dbo.PIP_M_Section S ON S.SectionID=I.SectionID
        WHERE I.CompanyID=@p_CompanyID AND I.LocationID=@p_LocationID
          AND ISNULL(I.IsActive,1)=1 AND I.Status='DONE'
          AND ISNULL(I.IsSubmitted,0)=1 AND ISNULL(I.IsApproved,0)=1
          AND I.ApprovalBatchID IS NULL
          AND I.ApprovedDate IS NOT NULL
          AND NOT (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')
          AND ((ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='STANDARD'
                AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD')
               OR
               (ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH'
                AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
                AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM'
                AND ISNULL(I.IsApproved1,0)=0))
          AND ISNULL(LTRIM(RTRIM(I.InspectionTypeCode)),'')<>''
          AND ISNULL(LTRIM(RTRIM(S.ProfitCenterNo)),'') IN ('PENG','PSEC','PHKP')
    )<>@SelectedCount
        RAISERROR('Scheduled ProfitCenter batch contains inspection yang tidak eligible, sudah dibatch, atau bukan PENG/PSEC/PHKP.',16,1);

    SELECT @C=MIN(I.CompanyID),@L=MIN(I.LocationID),
           @InspectionDate=MIN(CONVERT(DATETIME,CONVERT(VARCHAR(10),I.ApprovedDate,120),120)),
           @ProfitCenterNo=MIN(UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,'')))))
    FROM dbo.PIP_T_Inspection I
    JOIN @Ids X ON X.InspectionID=I.InspectionID
    JOIN dbo.PIP_M_Section S ON S.SectionID=I.SectionID;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.PIP_T_Inspection I
        JOIN @Ids X ON X.InspectionID=I.InspectionID
        JOIN dbo.PIP_M_Section S ON S.SectionID=I.SectionID
        WHERE I.CompanyID<>@C OR I.LocationID<>@L
           OR I.ApprovedDate IS NULL
           OR CONVERT(VARCHAR(10),I.ApprovedDate,120)<>CONVERT(VARCHAR(10),@InspectionDate,120)
           OR UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,''))))<>@ProfitCenterNo
    )
        RAISERROR('Scheduled batch harus memiliki Company, Location, ProfitCenter dan ApprovedDate yang sama.',16,1);

    IF @C<>@p_CompanyID OR @L<>@p_LocationID
        RAISERROR('Scheduled inspections berada di luar Company/Location yang diminta.',16,1);

    SET @ChiefRole=CASE @ProfitCenterNo
        WHEN 'PENG' THEN 'CHIEF_ENG'
        WHEN 'PSEC' THEN 'CHIEF_SEC'
        WHEN 'PHKP' THEN 'CHIEF_HK'
        ELSE '' END;

    IF @ChiefRole=''
        RAISERROR('ProfitCenter belum memiliki mapping CHIEF role.',16,1);

    SELECT @Chief=NULLIF(LTRIM(RTRIM(C.Description)),'')
    FROM dbo.SysWebCommonValue C
    WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
      AND C.ID=@C+@L+';'+@ChiefRole;

    IF ISNULL(@Chief,'')=''
        RAISERROR('CHIEF approver configuration is missing for Company/Location/ProfitCenter.',16,1);

    IF EXISTS
    (
        SELECT 1
        FROM dbo.SplitStringConvertToTable(@Chief,';') X
        WHERE NOT EXISTS
        (
            SELECT 1
            FROM dbo.M_HRD_Employee E
            WHERE E.EmployeeID=LTRIM(RTRIM(X.val))
              AND E.CompanyID=@C
              AND ISNULL(E.TerminationDate,'')=''
              AND EXISTS
              (
                  SELECT 1 FROM dbo.SysWebUser SU
                  WHERE SU.EmployeeID=E.EmployeeID AND SU.IsActive=1
                    AND EXISTS
                    (
                        SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo',SU.EmployeeID,'') M
                        WHERE M.MenuID='20022'
                    )
              )
              AND
              (
                  EXISTS
                  (
                      SELECT 1 FROM dbo.SysWebUserCompanyLocation CL
                      WHERE CL.UserID=E.EmployeeID AND CL.AppID='pip'
                        AND CL.CompanyID=@C AND CL.LocationID=@L
                  )
                  OR EXISTS
                  (
                      SELECT 1 FROM dbo.F_SelectOneLogin('pip',E.EmployeeID,'') L
                      WHERE L.CompanyID=@C AND L.LocationID=@L
                  )
              )
        )
    )
        RAISERROR('One or more configured CHIEF approvers are inactive or lack approval access for this ProfitCenter.',16,1);

    SELECT @HasStandard=CASE WHEN EXISTS
           (
               SELECT 1 FROM dbo.PIP_T_Inspection I
               JOIN @Ids X ON X.InspectionID=I.InspectionID
               JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
               WHERE ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='STANDARD'
                 AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD'
           ) THEN 1 ELSE 0 END,
           @HasBatchParam=CASE WHEN EXISTS
           (
               SELECT 1 FROM dbo.PIP_T_Inspection I
               JOIN @Ids X ON X.InspectionID=I.InspectionID
               JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
               WHERE ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH'
                 AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
                 AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM'
           ) THEN 1 ELSE 0 END;

    SET @WorkflowKey=CASE
        WHEN @HasStandard=1 AND @HasBatchParam=1 THEN 'MIXED'
        WHEN @HasBatchParam=1 THEN 'BATCH;PARAM'
        ELSE 'STANDARD' END;

    IF @HasStandard=1 AND NOT EXISTS
    (
        SELECT 1 FROM dbo.SysWebCommonValue C
        WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
          AND C.ID=@C+@L+';STANDARD'
          AND (CHARINDEX('[SPV][TRUE]',UPPER(ISNULL(C.Description,'')))>0 OR CHARINDEX('[SPV][FALSE]',UPPER(ISNULL(C.Description,'')))>0)
          AND (CHARINDEX('[CHIEF][TRUE]',UPPER(ISNULL(C.Description,'')))>0 OR CHARINDEX('[CHIEF][FALSE]',UPPER(ISNULL(C.Description,'')))>0)
    )
    BEGIN
        SET @WorkflowComValID=@C+@L+';STANDARD';
        SET @WorkflowError=N'Workflow COMVAL ['+@WorkflowComValID+N'] is missing or invalid.';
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
        SET @WorkflowComValID=@C+@L+';BATCH;PARAM';
        SET @WorkflowError=N'Workflow COMVAL ['+@WorkflowComValID+N'] is missing or invalid.';
        RAISERROR(@WorkflowError,16,1);
    END;

    SET @EmailEnabled=CASE WHEN
        (@HasStandard=1 AND dbo.fnINSPEC_ApprovalEmailEnabled(@C,@L,'STANDARD','CHIEF')=1)
        OR (@HasBatchParam=1 AND dbo.fnINSPEC_ApprovalEmailEnabled(@C,@L,'BATCH;PARAM','CHIEF')=1)
        THEN 1 ELSE 0 END;

        BEGIN TRANSACTION;

    SET @BatchMonth=CONVERT(CHAR(6),GETDATE(),112);
    SELECT @BatchSequence=ISNULL(MAX(CAST(RIGHT(B.BatchNo,4) AS INT)),0)+1
    FROM dbo.PIP_T_Inspection_ApprovalBatch B WITH
         (UPDLOCK,HOLDLOCK,INDEX(UX_PIP_T_Inspection_ApprovalBatch_BatchNo))
    WHERE B.BatchNo>=@BatchMonth+'0000' AND B.BatchNo<=@BatchMonth+'9999';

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
        @BatchID,@BatchNo,@C,@L,'',@InspectionDate,@ProfitCenterNo,@WorkflowKey,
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
        RAISERROR('Not all scheduled inspections could be assigned to the new ProfitCenter batch.',16,1);

    SELECT @BatchID AS ApprovalBatchID,@BatchNo AS BatchNo,
           @C AS CompanyID,@L AS LocationID,'' AS SectionID,
           @InspectionDate AS InspectionDate,@ProfitCenterNo AS ProfitCenterNo,
           @WorkflowKey AS WorkflowKey,@ChiefRole AS ChiefRole,@Chief AS ChiefRecipients,
           @EmailEnabled AS EmailEnabled,@SelectedCount AS InspectionCount,
           (SELECT COUNT(DISTINCT I.InspectionTypeCode)
            FROM dbo.PIP_T_Inspection I WHERE I.ApprovalBatchID=@BatchID) AS ReportTypeCount;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        DECLARE @ErrScheduled NVARCHAR(4000),@SevScheduled INT,@StateScheduled INT;
        SELECT @ErrScheduled=ERROR_MESSAGE(),@SevScheduled=ERROR_SEVERITY(),@StateScheduled=ERROR_STATE();
        RAISERROR(@ErrScheduled,@SevScheduled,@StateScheduled);
        RETURN;
    END CATCH;
END;
GO

/* One unique approval token per scheduled batch + configured Chief NIK.
   There is intentionally no identity key; the natural key is batch and employee. */
IF OBJECT_ID('dbo.PIP_T_Inspection_ApprovalBatchApproverToken','U') IS NULL
BEGIN
    CREATE TABLE dbo.PIP_T_Inspection_ApprovalBatchApproverToken
    (
        ApprovalBatchID BIGINT NOT NULL,
        EmployeeID VARCHAR(50) NOT NULL,
        ApprovalToken UNIQUEIDENTIFIER NOT NULL,
        CreatedDateUtc DATETIME NOT NULL,
        ExpiresDateUtc DATETIME NOT NULL,
        UsedDateUtc DATETIME NULL,
        RevokedDateUtc DATETIME NULL,
        CONSTRAINT PK_PIP_T_Inspection_ApprovalBatchApproverToken
            PRIMARY KEY CLUSTERED (ApprovalBatchID,EmployeeID),
        CONSTRAINT UQ_PIP_T_Inspection_ApprovalBatchApproverToken_Token
            UNIQUE NONCLUSTERED (ApprovalToken),
        CONSTRAINT FK_PIP_T_Inspection_ApprovalBatchApproverToken_Batch
            FOREIGN KEY (ApprovalBatchID)
            REFERENCES dbo.PIP_T_Inspection_ApprovalBatch(ApprovalBatchID)
    );
END;
GO

IF OBJECT_ID('dbo.spUTL_PIP_T_Inspection_ApprovalBatch_ApproveByEmailLink','P') IS NULL
    EXEC('CREATE PROCEDURE dbo.spUTL_PIP_T_Inspection_ApprovalBatch_ApproveByEmailLink AS RETURN 0;');
GO

ALTER PROCEDURE dbo.spUTL_PIP_T_Inspection_ApprovalBatch_ApproveByEmailLink
    @p_ApprovalToken UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF ISNULL(dbo.fnINSPEC_InspectionWritesEnabled(),0)<>1
    BEGIN
        RAISERROR('INSPEC is in maintenance. Set COMVAL INSPECTION_SYNC_UPLOAD_ENABLED to TRUE before resuming inspection writes.',16,1);
        RETURN;
    END;


    DECLARE @BatchID BIGINT,@C VARCHAR(10),@L VARCHAR(3),@ChiefRole VARCHAR(20),@Chief VARCHAR(4000),
            @ChiefEmployeeID VARCHAR(50),@BatchStatus VARCHAR(20),@InspectionCount INT,
            @ProfitCenterNo VARCHAR(20),@InspectionDate DATETIME,@WorkflowKey VARCHAR(30),
            @ApprovalDate DATETIME,@ApprovalDateUtc DATETIME;

    BEGIN TRY
        BEGIN TRANSACTION;

        /* Lock both the token and its batch. Different Chief links cannot approve the
           same batch concurrently: the second request sees the committed APPROVED state. */
        SELECT @BatchID=T.ApprovalBatchID,@ChiefEmployeeID=T.EmployeeID,
               @C=B.CompanyID,@L=B.LocationID,@BatchStatus=B.BatchStatus,
               @ProfitCenterNo=B.ProfitCenterNo,@InspectionDate=B.InspectionDate,@WorkflowKey=B.WorkflowKey
        FROM dbo.PIP_T_Inspection_ApprovalBatchApproverToken T WITH (UPDLOCK,HOLDLOCK)
        JOIN dbo.PIP_T_Inspection_ApprovalBatch B WITH (UPDLOCK,HOLDLOCK)
          ON B.ApprovalBatchID=T.ApprovalBatchID
        WHERE T.ApprovalToken=@p_ApprovalToken
          AND T.UsedDateUtc IS NULL
          AND T.RevokedDateUtc IS NULL
          AND T.ExpiresDateUtc>GETUTCDATE();

        IF @BatchID IS NULL
            RAISERROR('Approval token is invalid, expired, or already used.',16,1);

        IF @BatchStatus<>'PENDING'
            RAISERROR('Approval batch is not available for approval.',16,1);

        SET @ChiefRole=CASE UPPER(LTRIM(RTRIM(ISNULL(@ProfitCenterNo,''))))
            WHEN 'PENG' THEN 'CHIEF_ENG' WHEN 'PSEC' THEN 'CHIEF_SEC' WHEN 'PHKP' THEN 'CHIEF_HK' ELSE '' END;

        IF @ChiefRole=''
            RAISERROR('No Chief approval role is mapped to this ProfitCenter.',16,1);

        SELECT @Chief=NULLIF(LTRIM(RTRIM(C.Description)),'')
        FROM dbo.SysWebCommonValue C
        WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
          AND C.ID=@C+@L+';'+@ChiefRole;

        IF ISNULL(@Chief,'')=''
            RAISERROR('Current CHIEF approver configuration is missing.',16,1);

        /* The NIK encoded by this database token must still be one of the active
           configured Chiefs, with the required approval menu and Company/Location access. */
        IF NOT EXISTS
        (
            SELECT 1
            FROM dbo.SplitStringConvertToTable(@Chief,';') X
            JOIN dbo.M_HRD_Employee E
              ON E.EmployeeID=LTRIM(RTRIM(X.val))
             AND E.EmployeeID=@ChiefEmployeeID
             AND E.CompanyID=@C
             AND ISNULL(E.TerminationDate,'')=''
            WHERE EXISTS
            (
                SELECT 1 FROM dbo.SysWebUser SU
                WHERE SU.EmployeeID=E.EmployeeID AND SU.IsActive=1
                  AND EXISTS
                  (
                      SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo',SU.EmployeeID,'') M
                      WHERE M.MenuID='20022'
                  )
            )
            AND
            (
                EXISTS
                (
                    SELECT 1 FROM dbo.SysWebUserCompanyLocation CL
                    WHERE CL.UserID=E.EmployeeID AND CL.AppID='pip'
                      AND CL.CompanyID=@C AND CL.LocationID=@L
                )
                OR EXISTS
                (
                    SELECT 1 FROM dbo.F_SelectOneLogin('pip',E.EmployeeID,'') L
                    WHERE L.CompanyID=@C AND L.LocationID=@L
                )
            )
        )
            RAISERROR('The Chief NIK associated with this link is no longer configured, active, or authorized for this ProfitCenter.',16,1);

        SELECT @InspectionCount=COUNT(*)
        FROM dbo.PIP_T_Inspection I
        JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
        WHERE I.ApprovalBatchID=@BatchID
          AND I.CompanyID=@C AND I.LocationID=@L
          AND ISNULL(I.IsActive,1)=1 AND I.Status='DONE'
          AND ISNULL(I.IsSubmitted,0)=1 AND ISNULL(I.IsApproved,0)=1
          AND NOT (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')
          AND ((@WorkflowKey='STANDARD'
                AND ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='STANDARD'
                AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD')
               OR
               (@WorkflowKey IN ('BATCH;PARAM','MIXED')
                AND ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH'
                AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
                AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM'
                AND ISNULL(I.IsApproved1,0)=0)
               OR
               (@WorkflowKey='MIXED'
                AND ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='STANDARD'
                AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD'));

        IF ISNULL(@InspectionCount,0)=0
            RAISERROR('This ProfitCenter batch contains no valid SPV-approved inspections.',16,1);

        IF EXISTS
        (
            SELECT 1
            FROM dbo.PIP_T_Inspection I
            JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
            WHERE I.ApprovalBatchID=@BatchID
              AND (I.CompanyID<>@C OR I.LocationID<>@L
                   OR ISNULL(I.IsActive,1)=0 OR I.Status<>'DONE'
                   OR ISNULL(I.IsSubmitted,0)=0 OR ISNULL(I.IsApproved,0)=0
                   OR ISNULL(I.InspectionDate,'')=''
                   OR NOT (ISNULL(I.ReasonVoid,'')='' AND ISNULL(I.ReasonVoid1,'')='' AND ISNULL(I.ReasonVoid2,'')='')
                   OR NOT (
                       (@WorkflowKey='STANDARD'
                        AND ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='STANDARD'
                        AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD')
                       OR
                       (@WorkflowKey IN ('BATCH;PARAM','MIXED')
                        AND ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH'
                        AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
                        AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM'
                        AND ISNULL(I.IsApproved1,0)=0)
                       OR
                       (@WorkflowKey='MIXED'
                        AND ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='STANDARD'
                        AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD')
                   ))
        )
            RAISERROR('ProfitCenter batch membership or SPV approval state is inconsistent. No approval was recorded.',16,1);

        /*
          The email-link route bypasses the individual approval executor.
          Generate recommended internal Follow Up WOs here before stamping the
          Chief approval, using the same idempotent generator as other approval paths.
        */
        DECLARE @FollowUpInspectionID BIGINT;
        DECLARE EmailChiefFollowUpWOCursor CURSOR LOCAL FAST_FORWARD FOR
            SELECT I.InspectionID
            FROM dbo.PIP_T_Inspection I
            WHERE I.ApprovalBatchID=@BatchID
              AND ISNULL(I.IsApproved1,0)=0
              AND ISNULL(I.FollowUp,'No Follow Up')<>'No Follow Up'
            ORDER BY I.InspectionID;

        OPEN EmailChiefFollowUpWOCursor;
        FETCH NEXT FROM EmailChiefFollowUpWOCursor INTO @FollowUpInspectionID;
        WHILE @@FETCH_STATUS=0
        BEGIN
            EXEC dbo.spUTL_PIP_T_Inspection_GenerateFollowUpWO
                @p_InspectionID=@FollowUpInspectionID,
                @p_EmployeeID=@ChiefEmployeeID,
                @p_CompanyID=@C,
                @p_LocationID=@L;

            FETCH NEXT FROM EmailChiefFollowUpWOCursor INTO @FollowUpInspectionID;
        END;
        CLOSE EmailChiefFollowUpWOCursor;
        DEALLOCATE EmailChiefFollowUpWOCursor;

        SET @ApprovalDate=GETDATE();
        SET @ApprovalDateUtc=GETUTCDATE();

        /* Every inspection in a Chief-approved scheduled batch must receive
           the inspection-level Chief approval fields, including STANDARD. */
        DECLARE @HistoryCount INT;
        SELECT @HistoryCount=COUNT(*)
        FROM dbo.PIP_T_Inspection I
        WHERE I.ApprovalBatchID=@BatchID
          AND ISNULL(I.IsApproved1,0)=0;

        IF @HistoryCount>0
        BEGIN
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
                WHERE I.ApprovalBatchID=@BatchID
                  AND ISNULL(I.IsApproved1,0)=0
            )
            INSERT dbo.PIP_T_InspectionApprovalHistory
                (SeqNo,EntityType,InspectionID,CompanyID,LocationID,SectionID,StageCode,ActionCode,ActorEmployeeID,ActionDate,Remark)
            SELECT H.SeqNo,
                   'INSPECTION',H.InspectionID,@C,@L,H.SectionID,@ChiefRole,'APPROVED',@ChiefEmployeeID,
                   @ApprovalDate,N'Chief approval by email link'
            FROM ApprovalHistoryRows H;
        END;

        UPDATE I
        SET IsApproved1=1,Approved1By=@ChiefEmployeeID,Approved1Date=@ApprovalDate,
            ApprovalRemark='Chief approval by email link',ReasonVoid1='',
            UpdateUser=@ChiefEmployeeID,UpdateDate=@ApprovalDate
        FROM dbo.PIP_T_Inspection I
        WHERE I.ApprovalBatchID=@BatchID
          AND ISNULL(I.IsApproved1,0)=0;

        IF @@ROWCOUNT<>@InspectionCount
            RAISERROR('Not all scheduled inspections could be approved. No batch approval was committed.',16,1);

        UPDATE dbo.PIP_T_Inspection_ApprovalBatch
        SET BatchStatus='APPROVED',ApprovedBy=@ChiefEmployeeID,ApprovedDate=@ApprovalDate
        WHERE ApprovalBatchID=@BatchID AND BatchStatus='PENDING';

        IF @@ROWCOUNT<>1
            RAISERROR('Approval batch was changed by another request. Refresh and try again.',16,1);

        UPDATE dbo.PIP_T_Inspection_ApprovalBatchApproverToken
        SET UsedDateUtc=CASE WHEN ApprovalToken=@p_ApprovalToken THEN @ApprovalDateUtc ELSE UsedDateUtc END,
            RevokedDateUtc=CASE WHEN ApprovalToken=@p_ApprovalToken THEN RevokedDateUtc ELSE @ApprovalDateUtc END
        WHERE ApprovalBatchID=@BatchID
          AND (ApprovalToken=@p_ApprovalToken OR RevokedDateUtc IS NULL);

        COMMIT TRANSACTION;

        SELECT @BatchID AS ApprovalBatchID,
               @ProfitCenterNo AS ProfitCenterNo,
               @InspectionCount AS InspectionCount,
               @ChiefEmployeeID AS ApprovedBy,
               @ApprovalDate AS ApprovedDate;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        DECLARE @Err NVARCHAR(4000),@Sev INT,@State INT;
        SELECT @Err=ERROR_MESSAGE(),@Sev=ERROR_SEVERITY(),@State=ERROR_STATE();
        RAISERROR(@Err,@Sev,@State);
        RETURN;
    END CATCH;
END;
GO
