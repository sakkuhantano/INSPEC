/* 
   Deployment: allow partial manual Send to CHIEF batches.
   Purpose: support correction of a single SPV-approved inspection by routing
   only the selected inspection to CHIEF, where CHIEF can Void that inspection.
   SQL Server 2008 compatible. Run this script in the target INSPEC database.
*/
SET NOCOUNT ON;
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

    DECLARE @C VARCHAR(10),@L VARCHAR(3),@S VARCHAR(10),@InspectionDate DATETIME,
            @ProfitCenterNo VARCHAR(20),@ChiefRole VARCHAR(20),@Chief VARCHAR(4000),
            @EmailEnabled BIT,@BatchID BIGINT,@SelectedCount INT,@WorkflowKey VARCHAR(30),
            @HasStandard BIT,@HasBatchParam BIT,@BatchParamCount INT,
            @TransactionStarted BIT,@SavepointCreated BIT,
            @WorkflowComValID VARCHAR(60),@WorkflowError NVARCHAR(4000),
            @BatchNo VARCHAR(10),@BatchMonth CHAR(6),@BatchSequence INT,@SectionCount INT,@ApprovedDate DATETIME;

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
            WHERE I.CompanyID<>@C OR I.LocationID<>@L OR ISNULL(LTRIM(RTRIM(I.SectionID)),'')='' OR I.InspectionDate IS NULL
               OR I.ApprovedDate IS NULL
               OR CONVERT(VARCHAR(10),I.ApprovedDate,120)<>CONVERT(VARCHAR(10),@ApprovedDate,120)
        )
        BEGIN
            RAISERROR('All inspections in one batch must belong to the same Company, Location, Section, and Approved Date.',16,1);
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
                 AND I.ApprovedDate>=@ApprovedDate AND I.ApprovedDate<DATEADD(DAY,1,@ApprovedDate)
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
