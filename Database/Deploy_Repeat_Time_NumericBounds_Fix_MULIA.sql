-- INSPEC REPEAT TIME numeric-bound validation hotfix
-- Target database: MULIA
-- SQL Server 2008 compatible.
-- Run this complete script in SQL Server Management Studio against MULIA.
-- It alters existing procedures only; it does not modify inspection transaction data.

SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spUTL_PIP_T_Inspection_Sync]
(
    @p_ClientInspectionID VARCHAR(36),
    @p_CompanyID VARCHAR(10),
    @p_LocationID VARCHAR(3),
    @p_SectionID VARCHAR(10),
    @p_InspectionTypeCode VARCHAR(10),
    @p_InspectionTypeDetailCode VARCHAR(20),
    @p_ScheduledTime VARCHAR(5),
    @p_IDTemplate INT,
    @p_IDVersion INT,
    @p_TemplateNo VARCHAR(50),
    @p_TemplateVersion VARCHAR(10),
    @p_InspectionDate DATETIME,
    @p_StartDateTime DATETIME = NULL,
    @p_EndDateTime DATETIME = NULL,
    @p_Status VARCHAR(10),
    @p_Summary VARCHAR(500),
    @p_FollowUp VARCHAR(30),
    @p_FollowUpSection VARCHAR(10),
    @p_FollowUpRemark VARCHAR(300),
    @p_UpdateUser VARCHAR(50),
    @p_GPSLatitude DECIMAL(10,7) = NULL,
    @p_GPSLongitude DECIMAL(10,7) = NULL,
    @p_GPSAccuracy DECIMAL(10,2) = NULL,
    @p_GPSCapturedAt DATETIME = NULL,
    @p_TenantID VARCHAR(10) = '',
    @p_SuiteNo VARCHAR(10) = '',
    @p_InspectionMode VARCHAR(10) = 'STANDARD',
    @p_ApprovalUrl NVARCHAR(1000) = NULL,
    @p_InspectionNo VARCHAR(10),
    @p_Photos dbo.Type_N_Tbl_C5 READONLY,
    @p_Items dbo.Type_N_Tbl_C13 READONLY,
    @p_ItemValues dbo.Type_N_Tbl_C5 READONLY
)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF ISNULL(dbo.fnINSPEC_InspectionWritesEnabled(),0)<>1
    BEGIN
        RAISERROR('INSPEC is in maintenance. Set COMVAL INSPECTION_SYNC_UPLOAD_ENABLED to TRUE before resuming inspection writes.',16,1);
        RETURN;
    END;


    SET @p_InspectionMode=UPPER(LTRIM(RTRIM(ISNULL(NULLIF(@p_InspectionMode,''),'STANDARD'))));
    IF @p_InspectionMode NOT IN ('STANDARD','BATCH','LIGHTNING')
    BEGIN RAISERROR('Invalid InspectionMode for canonical inspection sync.',16,1); RETURN; END;

    IF NOT EXISTS
    (
        SELECT 1
        FROM dbo.PIP_M_InspectionType IT
        WHERE IT.InspectionTypeCode=@p_InspectionTypeCode
          AND IT.SectionID=@p_SectionID
          AND IT.IsActive=1
          AND ISNULL(IT.InspectionMode,'STANDARD')=@p_InspectionMode
    )
    BEGIN
        DECLARE @V_DiagnosticMessage VARCHAR(2047);
        SET @V_DiagnosticMessage =
            'Inspection Type is not configured for the requested InspectionMode.'
            + ' [DB=' + ISNULL(DB_NAME(), '<NULL>')
            + '; ClientInspectionID=' + ISNULL(@p_ClientInspectionID, '<NULL>')
            + '; CompanyID=' + ISNULL(@p_CompanyID, '<NULL>')
            + '; LocationID=' + ISNULL(@p_LocationID, '<NULL>')
            + '; SectionID=' + ISNULL(@p_SectionID, '<NULL>')
            + '; InspectionTypeCode=' + ISNULL(@p_InspectionTypeCode, '<NULL>')
            + '; InspectionTypeDetailCode=' + ISNULL(@p_InspectionTypeDetailCode, '<NULL>')
            + '; InspectionMode=' + ISNULL(@p_InspectionMode, '<NULL>')
            + '; IDTemplate=' + ISNULL(CONVERT(VARCHAR(20), @p_IDTemplate), '<NULL>')
            + '; IDVersion=' + ISNULL(CONVERT(VARCHAR(20), @p_IDVersion), '<NULL>')
            + '; TemplateNo=' + ISNULL(@p_TemplateNo, '<NULL>')
            + '; TemplateVersion=' + ISNULL(@p_TemplateVersion, '<NULL>')
            + '; UpdateUser=' + ISNULL(@p_UpdateUser, '<NULL>') + ']';
        RAISERROR('%s', 16, 1, @V_DiagnosticMessage);
        RETURN;
    END;

    SET @p_ScheduledTime = ISNULL(@p_ScheduledTime, '');
    SET @p_StartDateTime = ISNULL(@p_StartDateTime, CONVERT(DATETIME,'19000101',112));
    SET @p_EndDateTime = ISNULL(@p_EndDateTime, CONVERT(DATETIME,'19000101',112));
    SET @p_Summary = ISNULL(@p_Summary, '');
    SET @p_FollowUp = ISNULL(NULLIF(LTRIM(RTRIM(@p_FollowUp)), ''), 'No Follow Up');
    SET @p_FollowUpSection = ISNULL(@p_FollowUpSection, '');
    SET @p_FollowUpRemark = ISNULL(@p_FollowUpRemark, '');

    /* Map shared generic TVPs to the inspection-specific row shape. */
    DECLARE @tbl_Items TABLE
    (
        IDItem INT NOT NULL,
        ItemLabel VARCHAR(500) NOT NULL,
        ItemType VARCHAR(20) NOT NULL,
        Value VARCHAR(50) NULL,
        Remark1 VARCHAR(500) NULL,
        Remark2 VARCHAR(500) NULL,
        IsAnomali BIT NOT NULL,
        DisplayOrder INT NOT NULL
    );
    INSERT INTO @tbl_Items (IDItem, ItemLabel, ItemType, Value, Remark1, IsAnomali, DisplayOrder, Remark2)
    SELECT CAST(C1 AS INT), ISNULL(C2,''), ISNULL(C3,''), ISNULL(C4,''), ISNULL(C5,''),
           CAST(ISNULL(NULLIF(C6, ''), '0') AS BIT),
           CAST(ISNULL(NULLIF(C7, ''), '0') AS INT), ISNULL(C8,'')
    FROM @p_Items;

    DECLARE @tbl_ItemValues TABLE
    (
        IDItem INT NOT NULL,
        ObjectIndex INT NOT NULL,
        FieldName VARCHAR(100) NOT NULL,
        Value NVARCHAR(500) NULL
    );
    INSERT INTO @tbl_ItemValues (IDItem, ObjectIndex, FieldName, Value)
    SELECT CAST(C1 AS INT), CAST(ISNULL(NULLIF(C4,''),'0') AS INT), ISNULL(C2,''), ISNULL(C3,'')
    FROM @p_ItemValues;

    IF EXISTS
    (
        SELECT 1
        FROM @tbl_Items I
        CROSS APPLY (SELECT LTRIM(RTRIM(ISNULL(I.Value,''))) TimeValue) V
        WHERE I.ItemType='TIME'
          AND V.TimeValue<>''
          AND
          (
              LEN(V.TimeValue)<>5
              OR V.TimeValue NOT LIKE '[0-2][0-9]:[0-5][0-9]'
              OR LEFT(V.TimeValue,2) NOT BETWEEN '00' AND '23'
          )
    )
    BEGIN RAISERROR('An Inspection TIME value must use HH:mm (00:00-23:59).',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @tbl_ItemValues V
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F
          ON F.IDItem=V.IDItem
         AND CONVERT(VARCHAR(11),F.IDRepeat)=V.FieldName
         AND F.FieldType='TIME'
        CROSS APPLY (SELECT LTRIM(RTRIM(ISNULL(V.Value,''))) TimeValue) T
        WHERE T.TimeValue<>''
          AND
          (
              LEN(T.TimeValue)<>5
              OR T.TimeValue NOT LIKE '[0-2][0-9]:[0-5][0-9]'
              OR LEFT(T.TimeValue,2) NOT BETWEEN '00' AND '23'
          )
    )
    BEGIN RAISERROR('An Inspection REPEAT TIME value must use HH:mm (00:00-23:59).',16,1); RETURN; END;

    /* Server-side REPEAT validation for STANDARD sync. BATCH validates each point in its
       canonical C# validation path and persists the same ObjectIndex shape below. */
    DECLARE
        @V_BadRepeatID INT,
        @V_BadRepeatLabel VARCHAR(500),
        @V_BadRepeatReason VARCHAR(100),
        @V_BadMasterType VARCHAR(20),
        @V_BadMasterExists INT,
        @V_BadParentExists INT,
        @V_BadFieldCount INT,
        @V_RepeatDiagnostic VARCHAR(2047);

    SELECT TOP 1
        @V_BadRepeatID=I.IDItem,
        @V_BadRepeatLabel=I.ItemLabel,
        @V_BadRepeatReason=CASE
            WHEN NOT EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_ItemRepeat R WHERE R.IDItem=I.IDItem)
                THEN 'MISSING_PARENT_CONFIG'
            ELSE 'MISSING_CHILD_FIELDS'
        END,
        @V_BadMasterType=(SELECT TOP 1 M.ItemType FROM dbo.PIP_M_CheckListWOPM_Item M WHERE M.IDItem=I.IDItem),
        @V_BadMasterExists=CASE WHEN EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_Item M WHERE M.IDItem=I.IDItem) THEN 1 ELSE 0 END,
        @V_BadParentExists=CASE WHEN EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_ItemRepeat R WHERE R.IDItem=I.IDItem) THEN 1 ELSE 0 END,
        @V_BadFieldCount=(SELECT COUNT(1) FROM dbo.PIP_M_CheckListWOPM_ItemRepeatField F WHERE F.IDItem=I.IDItem)
    FROM @tbl_Items I
    WHERE I.ItemType='REPEAT'
      AND
      (
          NOT EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_ItemRepeat R WHERE R.IDItem=I.IDItem)
          OR NOT EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_ItemRepeatField F WHERE F.IDItem=I.IDItem)
      );

    IF @V_BadRepeatID IS NOT NULL
    BEGIN
        SET @V_RepeatDiagnostic =
            'REPEAT checklist item has no valid master configuration.'
            + ' [IDItem=' + CONVERT(VARCHAR(20),@V_BadRepeatID)
            + '; ItemLabel=' + ISNULL(@V_BadRepeatLabel,'')
            + '; Reason=' + ISNULL(@V_BadRepeatReason,'')
            + '; MasterItemExists=' + ISNULL(CONVERT(VARCHAR(1),@V_BadMasterExists),'0')
            + '; MasterItemType=' + ISNULL(@V_BadMasterType,'<NULL>')
            + '; HasParentConfig=' + ISNULL(CONVERT(VARCHAR(1),@V_BadParentExists),'0')
            + '; ChildFieldCount=' + ISNULL(CONVERT(VARCHAR(10),@V_BadFieldCount),'0') + ']';

        RAISERROR('%s',16,1,@V_RepeatDiagnostic);
        RETURN;
    END;

    IF EXISTS
    (
        SELECT 1
        FROM @tbl_ItemValues V
        JOIN @tbl_Items I ON I.IDItem=V.IDItem AND I.ItemType='REPEAT'
        WHERE NOT EXISTS
        (
            SELECT 1 FROM dbo.PIP_M_CheckListWOPM_ItemRepeatField F
            WHERE F.IDItem=V.IDItem AND CONVERT(VARCHAR(11),F.IDRepeat)=V.FieldName
        )
    )
    BEGIN RAISERROR('Unknown REPEAT child IDRepeat submitted.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @tbl_Items I
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeat R ON R.IDItem=I.IDItem
        WHERE I.ItemType='REPEAT'
          AND R.RepeatMode='FIELDS'
          AND
          (
              (SELECT COUNT(DISTINCT V.ObjectIndex) FROM @tbl_ItemValues V WHERE V.IDItem=I.IDItem)<>1
              OR EXISTS (SELECT 1 FROM @tbl_ItemValues V WHERE V.IDItem=I.IDItem AND V.ObjectIndex<>0)
          )
    )
    BEGIN RAISERROR('REPEAT FIELDS must contain exactly ObjectIndex 0.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @tbl_Items I
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeat R ON R.IDItem=I.IDItem
        WHERE I.ItemType='REPEAT' AND R.RepeatMode='OBJECTS'
          AND
          (
              (R.CountMode='FIXED' AND (SELECT COUNT(DISTINCT V.ObjectIndex) FROM @tbl_ItemValues V WHERE V.IDItem=I.IDItem)<>R.FixedCount)
              OR (R.CountMode='FLEX' AND R.MinCount IS NOT NULL AND (SELECT COUNT(DISTINCT V.ObjectIndex) FROM @tbl_ItemValues V WHERE V.IDItem=I.IDItem)<R.MinCount)
              OR (R.CountMode='FLEX' AND R.MaxCount IS NOT NULL AND (SELECT COUNT(DISTINCT V.ObjectIndex) FROM @tbl_ItemValues V WHERE V.IDItem=I.IDItem)>R.MaxCount)
          )
    )
    BEGIN RAISERROR('REPEAT OBJECTS count does not match its master configuration.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @tbl_ItemValues V
        JOIN @tbl_Items I ON I.IDItem=V.IDItem AND I.ItemType='REPEAT'
        WHERE V.ObjectIndex<0
    )
    BEGIN RAISERROR('REPEAT ObjectIndex cannot be negative.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @tbl_Items I
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeat R ON R.IDItem=I.IDItem
        JOIN @tbl_ItemValues V ON V.IDItem=I.IDItem
        WHERE I.ItemType='REPEAT' AND R.RepeatMode='OBJECTS'
        GROUP BY I.IDItem
        HAVING MIN(V.ObjectIndex)<>0 OR MAX(V.ObjectIndex)<>COUNT(DISTINCT V.ObjectIndex)-1
    )
    BEGIN RAISERROR('REPEAT OBJECTS ObjectIndex values must be sequential from zero.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @tbl_Items I
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F ON F.IDItem=I.IDItem AND F.IsRequired=1
        JOIN (SELECT DISTINCT IDItem,ObjectIndex FROM @tbl_ItemValues) O ON O.IDItem=I.IDItem
        LEFT JOIN @tbl_ItemValues V ON V.IDItem=O.IDItem AND V.ObjectIndex=O.ObjectIndex AND V.FieldName=CONVERT(VARCHAR(11),F.IDRepeat)
        WHERE I.ItemType='REPEAT' AND ISNULL(LTRIM(RTRIM(V.Value)),'')=''
    )
    BEGIN RAISERROR('A required REPEAT child field is missing.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @tbl_ItemValues V
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F
          ON F.IDItem=V.IDItem AND CONVERT(VARCHAR(11),F.IDRepeat)=V.FieldName AND F.FieldType='OPTION'
        WHERE ISNULL(LTRIM(RTRIM(V.Value)),'')<>''
          AND NOT EXISTS
          (
              SELECT 1 FROM dbo.SplitStringConvertToTable(F.OptionList,';') O
              WHERE UPPER(LTRIM(RTRIM(O.val)))=UPPER(LTRIM(RTRIM(V.Value)))
          )
    )
    BEGIN RAISERROR('A REPEAT OPTION value is not in the configured option list.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @p_Items V
        JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=CAST(V.C1 AS INT)
        WHERE I.ItemType='OPTION' AND ISNULL(I.IsValueRequired,0)=1
          AND ISNULL(LTRIM(RTRIM(V.C4)),'')=''
    )
    BEGIN RAISERROR('A required OPTION checklist item must be selected before Inspection sync.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @p_Items V
        JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=CAST(V.C1 AS INT) AND I.ItemType='OPTION'
        WHERE ISNULL(LTRIM(RTRIM(V.C4)),'')<>''
          AND ISNULL(I.OptionList,'')<>''
          AND NOT EXISTS
          (
              SELECT 1 FROM dbo.SplitStringConvertToTable(I.OptionList,';') O
              WHERE UPPER(LTRIM(RTRIM(O.val)))=UPPER(LTRIM(RTRIM(V.C4)))
          )
    )
    BEGIN RAISERROR('An Inspection OPTION value is not in the configured option list.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.PIP_M_CheckListWOPM_ItemRepeat R
        JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=R.IDItem AND I.ItemType='REPEAT'
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F ON F.IDItem=R.IDItem
        WHERE R.IsCalculateVarMtd=1
        GROUP BY R.IDItem
        HAVING COUNT(*)<>2 OR COUNT(DISTINCT F.FieldType)<>1
            OR COUNT(DISTINCT F.DisplayOrder)<>2
            OR SUM(CASE WHEN F.FieldType NOT IN ('NUMBER','TIME') THEN 1 ELSE 0 END)>0
    )
    BEGIN RAISERROR('REPEAT calculation master must contain exactly two matching NUMBER or TIME child fields.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1 FROM @tbl_ItemValues V
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F ON F.IDItem=V.IDItem AND CONVERT(VARCHAR(11),F.IDRepeat)=V.FieldName
        WHERE F.FieldType IN ('NUMBER','RANGE') AND ISNULL(LTRIM(RTRIM(V.Value)),'')<>'' AND ISNUMERIC(V.Value)=0
    )
    BEGIN RAISERROR('A REPEAT numeric value must be a valid number.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @tbl_ItemValues V
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F
          ON F.IDItem=V.IDItem AND CONVERT(VARCHAR(11),F.IDRepeat)=V.FieldName
        CROSS APPLY
        (
            SELECT CASE
                     WHEN F.FieldType IN ('NUMBER','RANGE') AND ISNUMERIC(V.Value)=1
                     THEN CONVERT(FLOAT,V.Value)
                     ELSE NULL
                   END AS NumericValue
        ) N
        WHERE F.FieldType IN ('NUMBER','RANGE')
          AND F.MinValue IS NOT NULL
          AND ISNULL(LTRIM(RTRIM(V.Value)),'')<>''
          AND (N.NumericValue<F.MinValue OR (F.MinInclusive=0 AND N.NumericValue=F.MinValue))
    )
    BEGIN RAISERROR('A REPEAT numeric value is below its minimum.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @tbl_ItemValues V
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F
          ON F.IDItem=V.IDItem AND CONVERT(VARCHAR(11),F.IDRepeat)=V.FieldName
        CROSS APPLY
        (
            SELECT CASE
                     WHEN F.FieldType IN ('NUMBER','RANGE') AND ISNUMERIC(V.Value)=1
                     THEN CONVERT(FLOAT,V.Value)
                     ELSE NULL
                   END AS NumericValue
        ) N
        WHERE F.FieldType IN ('NUMBER','RANGE')
          AND F.MaxValue IS NOT NULL
          AND ISNULL(LTRIM(RTRIM(V.Value)),'')<>''
          AND (N.NumericValue>F.MaxValue OR (F.MaxInclusive=0 AND N.NumericValue=F.MaxValue))
    )
    BEGIN RAISERROR('A REPEAT numeric value exceeds its maximum.',16,1); RETURN; END;

    /* Drafts are device-local only. SQL may persist completed inspections only. */
    IF ISNULL(@p_Status, '') <> 'DONE'
    BEGIN
        RAISERROR('Only completed inspections (DONE) can be saved to SQL Server.', 16, 1);
        RETURN;
    END;

    SET @p_FollowUp = LTRIM(RTRIM(ISNULL(@p_FollowUp, 'No Follow Up')));
    SET @p_FollowUpSection = LTRIM(RTRIM(ISNULL(@p_FollowUpSection, '')));
    SET @p_FollowUpRemark = LTRIM(RTRIM(ISNULL(@p_FollowUpRemark, '')));

    /* Follow Up is controlled by the selected checklist Version for both STANDARD and BATCH.
       BATCH delegates its header to this canonical procedure, so one rule covers both modes. */
    DECLARE @V_IsFollowUpRequired BIT;
    SELECT @V_IsFollowUpRequired=ISNULL(V.IsFollowUpRequired,1)
    FROM dbo.PIP_M_CheckListWOPM_Version V
    WHERE V.IDVersion=@p_IDVersion AND V.IDTemplate=@p_IDTemplate;
    IF ISNULL(@V_IsFollowUpRequired,1)=0
    BEGIN
        SET @p_FollowUp='No Follow Up';
        SET @p_FollowUpSection='';
        SET @p_FollowUpRemark='';
    END;

    IF @p_FollowUp NOT IN ('No Follow Up', 'Recommend Follow Up')
    BEGIN
        RAISERROR('Invalid Inspection Follow Up selection.', 16, 1);
        RETURN;
    END;

    IF @p_FollowUp = 'Recommend Follow Up'
    BEGIN
        IF @p_Status = 'DONE'
        BEGIN
            IF @p_FollowUpSection NOT IN ('ACON','COMM','MECH','ELEC','CIVIL','PFIT','PHKP','PSEC')
            BEGIN
                RAISERROR('A valid Responsible Section is required for Follow Up.', 16, 1);
                RETURN;
            END;
            IF @p_FollowUpRemark = ''
            BEGIN
                RAISERROR('Follow Up Work Order Description is required.', 16, 1);
                RETURN;
            END;
        END;
    END
    ELSE
    BEGIN
        SET @p_FollowUpSection = '';
        SET @p_FollowUpRemark = '';
    END;

    /* Match the current INSPEC authorization model used by inspection.aspx:
       SysWebUser + menu 20021 + Company/Location + the same section resolution
       priority as GFC.GetEmployeeSection(). */
    DECLARE @V_SectionList VARCHAR(8000);
    SET @V_SectionList='';

    IF EXISTS
    (
        SELECT 1
        FROM dbo.SysWebUserUserGroup
        WHERE UserID=@p_UpdateUser
          AND UserGroupID='administrator'
    )
    BEGIN
        SELECT @V_SectionList=ISNULL(STUFF((
            SELECT ';'+S.SectionID
            FROM dbo.PIP_M_Section S
            WHERE S.ProfitCenterNo IN ('peng','phkp','psec')
            FOR XML PATH(''), TYPE).value('.','varchar(8000)'),1,1,''),'');
    END;

    IF ISNULL(@V_SectionList,'')=''
    BEGIN
        SELECT TOP 1 @V_SectionList=ISNULL(I.SectionList,'')
        FROM dbo.INSPEC_User I
        WHERE I.UserID=@p_UpdateUser
          AND ISNULL(I.IsActive,0)=1;
    END;

    IF ISNULL(@V_SectionList,'')=''
    BEGIN
        IF EXISTS
        (
            SELECT 1
            FROM dbo.SysWebUserProfit P
            WHERE P.AppID='inspec'
              AND P.UserID=@p_UpdateUser
              AND P.ProfitCenterNo='*ALL'
        )
        BEGIN
            SELECT @V_SectionList=ISNULL(STUFF((
                SELECT ';'+S.SectionID
                FROM dbo.PIP_M_Section S
                WHERE S.ProfitCenterNo IN ('peng','phkp','psec')
                FOR XML PATH(''), TYPE).value('.','varchar(8000)'),1,1,''),'');
        END
        ELSE
        BEGIN
            SELECT @V_SectionList=ISNULL(STUFF((
                SELECT DISTINCT ';'+S.SectionID
                FROM dbo.SysWebUserProfit P
                INNER JOIN dbo.PIP_M_Section S ON S.ProfitCenterNo=P.ProfitCenterNo
                WHERE P.AppID='inspec'
                  AND P.UserID=@p_UpdateUser
                  AND ISNULL(P.ProfitCenterNo,'')<>''
                FOR XML PATH(''), TYPE).value('.','varchar(8000)'),1,1,''),'');
        END;
    END;

    IF ISNULL(@V_SectionList,'')=''
    BEGIN
        SELECT TOP 1 @V_SectionList=ISNULL(E.SectionID,'')
        FROM dbo.M_HRD_Employee E
        WHERE E.EmployeeID=@p_UpdateUser;
    END;

    IF NOT EXISTS
    (
        SELECT 1
        FROM dbo.SysWebUser SU
        WHERE SU.EmployeeID=@p_UpdateUser
          AND SU.IsActive=1
          AND EXISTS
          (
              SELECT 1
              FROM dbo.F_SelectALLMenuAuthorization('inspecfo',SU.EmployeeID,'') AM
              WHERE AM.MenuID='20021'
          )
          AND
          (
              EXISTS
              (
                  SELECT 1 FROM dbo.SysWebUserCompanyLocation C
                  WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                    AND C.CompanyID=@p_CompanyID AND C.LocationID=@p_LocationID
              )
              OR EXISTS
              (
                  SELECT 1 FROM dbo.F_SelectOneLogin('pip',SU.EmployeeID,'') L
                  WHERE L.CompanyID=@p_CompanyID AND L.LocationID=@p_LocationID
              )
          )
    )
    BEGIN
        RAISERROR('Employee is not authorized for INSPEC access or this company/location.', 16, 1);
        RETURN;
    END;

    IF NOT EXISTS
    (
        SELECT 1
        FROM dbo.SysWebUser SU
        WHERE SU.EmployeeID=@p_UpdateUser
          AND SU.IsActive=1
          AND EXISTS
          (
              SELECT 1
              FROM dbo.F_SelectALLMenuAuthorization('inspecfo',SU.EmployeeID,'') AM
              WHERE AM.MenuID='20021'
          )
          AND EXISTS
          (
              SELECT 1
              FROM dbo.SplitStringConvertToTable(@V_SectionList,';') S
              WHERE S.val=@p_SectionID
          )
    )
    BEGIN
        RAISERROR('Employee is not authorized for this inspection section.', 16, 1);
        RETURN;
    END;

    IF NOT EXISTS
    (
        SELECT 1
        FROM dbo.PIP_M_InspectionType T
        JOIN dbo.PIP_M_InspectionTypeDetail D
          ON D.InspectionTypeCode=T.InspectionTypeCode
        WHERE T.InspectionTypeCode=@p_InspectionTypeCode
          AND D.InspectionTypeDetailCode=@p_InspectionTypeDetailCode
          AND D.CompanyID=@p_CompanyID
          AND D.LocationID=@p_LocationID
          AND T.SectionID=@p_SectionID
          AND T.IsActive=1 AND D.IsActive=1
    )
    BEGIN
        RAISERROR('Inspection Type or detail is inactive, missing, or belongs to another section.', 16, 1);
        RETURN;
    END;

    DECLARE @V_IsTenantInspection BIT;
    SELECT @V_IsTenantInspection=ISNULL(D.IsTenantInspection,0)
    FROM dbo.PIP_M_InspectionTypeDetail D
    WHERE D.InspectionTypeCode=@p_InspectionTypeCode
      AND D.InspectionTypeDetailCode=@p_InspectionTypeDetailCode
      AND D.CompanyID=@p_CompanyID
      AND D.LocationID=@p_LocationID;

    SET @p_TenantID=LTRIM(RTRIM(ISNULL(@p_TenantID,'')));
    SET @p_SuiteNo=LTRIM(RTRIM(ISNULL(@p_SuiteNo,'')));

    IF ISNULL(@V_IsTenantInspection,0)=1
    BEGIN
        IF @p_TenantID='' OR @p_SuiteNo=''
        BEGIN
            RAISERROR('Tenant ID and Suite No are required for this Inspection Detail.',16,1);
            RETURN;
        END;

        IF NOT EXISTS
        (
            SELECT 1
            FROM dbo.THD_M_GeneralInformation G
            JOIN dbo.THD_M_AgreementInformation A
              ON A.CompanyID=G.CompanyID
             AND A.LocationID=G.LocationID
             AND A.TenantID=G.TenantID
            WHERE G.CompanyID=@p_CompanyID
              AND G.LocationID=@p_LocationID
              AND G.TenantID=@p_TenantID
              AND (G.IsStoreClosed=0 OR G.DateClosed>GETDATE())
              AND A.SuiteNo=@p_SuiteNo
              AND A.LeaseTermDate>=GETDATE()
        )
        BEGIN
            RAISERROR('Selected Tenant ID / Suite No is not an active tenant lease for this company/location.',16,1);
            RETURN;
        END;
    END
    ELSE
    BEGIN
        SET @p_TenantID='';
        SET @p_SuiteNo='';
    END;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.PIP_M_InspectionTypeDetail D
        WHERE D.InspectionTypeCode=@p_InspectionTypeCode
          AND D.InspectionTypeDetailCode=@p_InspectionTypeDetailCode
          AND D.CompanyID=@p_CompanyID
          AND D.LocationID=@p_LocationID
          AND LEN(LTRIM(RTRIM(ISNULL(D.ScheduleTime,'')))) > 0
    )
       AND ISNULL(@p_ScheduledTime, '') = ''
    BEGIN
        RAISERROR('Scheduled time is required for this inspection detail.', 16, 1);
        RETURN;
    END;

    IF ISNULL(@p_ScheduledTime, '') <> ''
       AND NOT EXISTS
       (
           SELECT 1
           FROM dbo.PIP_M_InspectionTypeDetail D
           WHERE D.InspectionTypeCode=@p_InspectionTypeCode
             AND D.InspectionTypeDetailCode=@p_InspectionTypeDetailCode
             AND D.CompanyID=@p_CompanyID
             AND D.LocationID=@p_LocationID
             AND CHARINDEX(';' + @p_ScheduledTime + ';', ';' + REPLACE(D.ScheduleTime, ' ', '') + ';') > 0
       )
    BEGIN
        RAISERROR('Scheduled time is not configured for this inspection detail.', 16, 1);
        RETURN;
    END;

    /* A returned, unapproved inspection may change parameters/template.
       The same ClientInspectionID is updated and its checklist/photo snapshot is replaced atomically. */

    IF NOT EXISTS
    (
        SELECT 1
        FROM dbo.PIP_M_CheckListWOPM T
        JOIN dbo.PIP_M_CheckListWOPM_Version V ON V.IDVersion=@p_IDVersion AND V.IDTemplate=T.IDTemplate
        WHERE T.IDTemplate=@p_IDTemplate
          AND T.TemplateNo=@p_TemplateNo
          AND T.SectionID=@p_SectionID
          AND T.TemplateType='I'
          AND T.InspectionTypeCode=@p_InspectionTypeCode
          AND T.IsActive=1
          AND V.Version=@p_TemplateVersion
          AND (V.Status='Active' OR
          (V.Status='Archieved' AND EXISTS
             (SELECT 1 FROM dbo.PIP_T_Inspection Existing
              WHERE Existing.ClientInspectionID=@p_ClientInspectionID
                AND Existing.IDTemplate=T.IDTemplate AND Existing.IDVersion=V.IDVersion
                AND Existing.OwnerEmployeeID=@p_UpdateUser AND ISNULL(Existing.IsApproved,0)=0)))
          AND
          (
              ISNULL(T.EmployeeList,'')='' OR (';' + ISNULL(T.EmployeeList,'') + ';' LIKE '%;' + @p_UpdateUser + ';%')
          )
          AND
          (
              ISNULL(T.CompanyScope,'S')='A'
              OR (';' + ISNULL(T.CompanyLocationList, '') + ';' LIKE '%;' + @p_CompanyID + @p_LocationID + ';%')
          )
    )
    BEGIN
        RAISERROR('Inspection template is inactive, missing, or unavailable for this company/location.', 16, 1);
        RETURN;
    END;

    BEGIN TRY
        -- Transaction lifecycle is owned by BRC.PIP_T_WO.SyncInspection().

        /* One scheduled inspection per company/location, section, date, type, detail, time, and template.
           For tenant-based details, TenantID and SuiteNo are also part of the duplicate key.
           ClientInspectionID is excluded so syncing an existing offline record remains an update. */
        IF @p_InspectionMode <> 'BATCH' AND EXISTS
        (
            SELECT 1
            FROM dbo.PIP_T_Inspection WITH (UPDLOCK, HOLDLOCK)
            WHERE ClientInspectionID <> @p_ClientInspectionID
              AND ISNULL(IsActive,1)=1
              AND CompanyID = @p_CompanyID
              AND LocationID = @p_LocationID
              AND SectionID = @p_SectionID
              AND InspectionTypeCode = @p_InspectionTypeCode
              AND InspectionTypeDetailCode = @p_InspectionTypeDetailCode
              AND ISNULL(ScheduledTime, '') = ISNULL(@p_ScheduledTime, '')
              AND IDTemplate = @p_IDTemplate
              AND ISNULL(TenantID,'') = CASE WHEN ISNULL(@V_IsTenantInspection,0)=1 THEN @p_TenantID ELSE '' END
              AND ISNULL(SuiteNo,'') = CASE WHEN ISNULL(@V_IsTenantInspection,0)=1 THEN @p_SuiteNo ELSE '' END
              AND InspectionDate >= CONVERT(DATETIME, CONVERT(VARCHAR(10), @p_InspectionDate, 120), 120)
              AND InspectionDate < DATEADD(DAY, 1, CONVERT(DATETIME, CONVERT(VARCHAR(10), @p_InspectionDate, 120), 120))
        )
        BEGIN
            IF ISNULL(@V_IsTenantInspection,0)=1
                RAISERROR('An inspection already exists for this date, company/location, section, type, detail, tenant, suite, schedule, and template.', 16, 1);
            ELSE
                RAISERROR('An inspection already exists for this date, company/location, section, type, detail, schedule, and template.', 16, 1);
        END;

        DECLARE @V_InspectionID BIGINT;
        DECLARE @V_InspectionTypeName VARCHAR(100);
        DECLARE @V_InspectionTypeDetailName VARCHAR(100);
        DECLARE @V_TemplateName VARCHAR(200);

        SELECT @V_InspectionTypeName=T.InspectionTypeName,
               @V_InspectionTypeDetailName=D.InspectionTypeDetailName
        FROM dbo.PIP_M_InspectionType T
        JOIN dbo.PIP_M_InspectionTypeDetail D ON D.InspectionTypeCode=T.InspectionTypeCode
        WHERE T.InspectionTypeCode=@p_InspectionTypeCode
          AND D.InspectionTypeDetailCode=@p_InspectionTypeDetailCode
          AND D.CompanyID=@p_CompanyID
          AND D.LocationID=@p_LocationID;

        SELECT @V_TemplateName=TemplateName
        FROM dbo.PIP_M_CheckListWOPM
        WHERE IDTemplate=@p_IDTemplate;

        SELECT @V_InspectionID=InspectionID
        FROM dbo.PIP_T_Inspection WITH (UPDLOCK, HOLDLOCK)
        WHERE ClientInspectionID=@p_ClientInspectionID;

        IF @V_InspectionID IS NOT NULL
        BEGIN
            IF NOT EXISTS
            (
                SELECT 1 FROM dbo.PIP_T_Inspection
                WHERE InspectionID=@V_InspectionID AND OwnerEmployeeID=@p_UpdateUser
            )
            BEGIN
                RAISERROR('This offline inspection belongs to another employee.', 16, 1);
            END;

            IF EXISTS
            (
                SELECT 1 FROM dbo.PIP_T_Inspection
                WHERE InspectionID=@V_InspectionID AND ISNULL(IsActive,1)=0
            )
            BEGIN
                RAISERROR('Inactive inspections cannot be changed or resubmitted.', 16, 1);
            END;

            IF EXISTS
            (
                SELECT 1 FROM dbo.PIP_T_Inspection
                WHERE InspectionID=@V_InspectionID AND (ISNULL(IsSubmitted,0)=1 OR ISNULL(IsApproved,0)=1)
            )
            BEGIN
                RAISERROR('Submitted inspections are locked until an approver returns them to the technician.', 16, 1);
            END;

            UPDATE dbo.PIP_T_Inspection
            SET InspectionNo=CASE WHEN ISNULL(@p_InspectionNo,'')<>'' THEN @p_InspectionNo ELSE InspectionNo END,
                CompanyID=@p_CompanyID, LocationID=@p_LocationID, SectionID=@p_SectionID,
                InspectionTypeCode=@p_InspectionTypeCode, InspectionMode=@p_InspectionMode, InspectionTypeName=@V_InspectionTypeName,
                InspectionTypeDetailCode=@p_InspectionTypeDetailCode,
                InspectionTypeDetailName=@V_InspectionTypeDetailName, ScheduledTime=@p_ScheduledTime,
                IDTemplate=@p_IDTemplate, IDVersion=@p_IDVersion, TemplateNo=@p_TemplateNo,
                TemplateName=@V_TemplateName, TemplateVersion=@p_TemplateVersion,
                InspectionDate=@p_InspectionDate, StartDateTime=@p_StartDateTime,
                EndDateTime=@p_EndDateTime, Status=@p_Status, Summary=@p_Summary,
                FollowUp=@p_FollowUp, FollowUpSection=ISNULL(@p_FollowUpSection,''), FollowUpRemark=ISNULL(@p_FollowUpRemark,''),
                TenantID=@p_TenantID, SuiteNo=@p_SuiteNo,
                IsApproved=0, ApprovedBy='', ApprovedDate=CONVERT(DATETIME,'19000101',112),
                IsApproved1=0, Approved1By='', Approved1Date=CONVERT(DATETIME,'19000101',112),
                IsApproved2=0, Approved2By='', Approved2Date=CONVERT(DATETIME,'19000101',112),
                ApprovalRemark='', ReasonVoid='', ReasonVoid1='', ReasonVoid2='',
                GPSLatitude=@p_GPSLatitude, GPSLongitude=@p_GPSLongitude, GPSAccuracy=@p_GPSAccuracy, GPSCapturedAt=@p_GPSCapturedAt,
                UpdateUser=@p_UpdateUser, UpdateDate=GETDATE(), SyncDate=GETDATE()
            WHERE InspectionID=@V_InspectionID;
        END
        ELSE
        BEGIN
            DECLARE @V_InspectionNo VARCHAR(10);
            DECLARE @V_AutoNum VARCHAR(30);
            DECLARE @V_AutoNumResult TABLE (ID VARCHAR(10), SeqNo INT);

            SET @V_InspectionNo = NULLIF(LTRIM(RTRIM(@p_InspectionNo)), '');
            IF @V_InspectionNo IS NULL
            BEGIN
                SET @V_AutoNum = 'PIPINS' + @p_CompanyID + @p_LocationID;
                INSERT INTO @V_AutoNumResult
                EXECUTE dbo.sp_GetGenerateAutoNumID 'pip', @V_AutoNum, 1;
                SELECT @V_InspectionNo = ID FROM @V_AutoNumResult;
            END;

            IF ISNULL(@V_InspectionNo, '') = ''
            BEGIN
                RAISERROR('Failed to generate InspectionNo.', 16, 1);
            END;

            SELECT @V_InspectionID=ISNULL(MAX(InspectionID),0)+1
            FROM dbo.PIP_T_Inspection WITH (UPDLOCK, HOLDLOCK);

            INSERT dbo.PIP_T_Inspection
            (
                InspectionID, ClientInspectionID, InspectionNo, CompanyID, LocationID, SectionID,
                InspectionTypeCode, InspectionMode, InspectionTypeName, InspectionTypeDetailCode,
                InspectionTypeDetailName, ScheduledTime, IDTemplate, IDVersion,
                TemplateNo, TemplateName, TemplateVersion, InspectionDate,
                StartDateTime, EndDateTime, Status, Summary, FollowUp, FollowUpSection, FollowUpRemark, TenantID, SuiteNo, OwnerEmployeeID,
                GPSLatitude, GPSLongitude, GPSAccuracy, GPSCapturedAt,
                EntryUser, EntryDate, UpdateUser, UpdateDate, SyncDate, IsActive
            )
            VALUES
            (
                @V_InspectionID, @p_ClientInspectionID, @V_InspectionNo, @p_CompanyID, @p_LocationID, @p_SectionID,
                @p_InspectionTypeCode, @p_InspectionMode, @V_InspectionTypeName, @p_InspectionTypeDetailCode,
                @V_InspectionTypeDetailName, @p_ScheduledTime, @p_IDTemplate, @p_IDVersion,
                @p_TemplateNo, @V_TemplateName, @p_TemplateVersion, @p_InspectionDate,
                @p_StartDateTime, @p_EndDateTime, @p_Status, @p_Summary, @p_FollowUp,
                ISNULL(@p_FollowUpSection,''), ISNULL(@p_FollowUpRemark,''), @p_TenantID, @p_SuiteNo, @p_UpdateUser,
                @p_GPSLatitude, @p_GPSLongitude, @p_GPSAccuracy, @p_GPSCapturedAt,
                @p_UpdateUser, GETDATE(), @p_UpdateUser, GETDATE(), GETDATE(), 1
            );
        END;

        DELETE FROM dbo.PIP_T_InspectionResultValue
        WHERE InspectionID=@V_InspectionID;

        DELETE FROM dbo.PIP_T_InspectionResult WHERE InspectionID=@V_InspectionID;

        DECLARE @V_ResultMap TABLE
        (
            IDItem INT NOT NULL PRIMARY KEY,
            SeqNo INT NOT NULL
        );

        ;WITH NumberedItems AS
        (
            SELECT I.*,
                   ROW_NUMBER() OVER (ORDER BY I.DisplayOrder,I.IDItem) AS NewSeqNo
            FROM @tbl_Items I
        )
        INSERT dbo.PIP_T_InspectionResult
        (
            InspectionID,SeqNo,InspectionPointSeqNo,IDItem,ItemLabel,ItemType,Value,Remark1,Remark2,IsAnomali,
            DisplayOrder,EntryUser,EntryDate,UpdateUser,UpdateDate
        )
        OUTPUT inserted.IDItem,inserted.SeqNo
            INTO @V_ResultMap (IDItem,SeqNo)
        SELECT @V_InspectionID,CONVERT(INT,I.NewSeqNo),NULL,I.IDItem,I.ItemLabel,I.ItemType,
               I.Value,I.Remark1,I.Remark2,I.IsAnomali,I.DisplayOrder,
               @p_UpdateUser,GETDATE(),@p_UpdateUser,GETDATE()
        FROM NumberedItems I;

        INSERT dbo.PIP_T_InspectionResultValue
        (
            InspectionID,InspectionResultSeqNo,ObjectIndex,FieldName,Value,EntryUser,EntryDate,UpdateUser,UpdateDate
        )
        SELECT @V_InspectionID,M.SeqNo,V.ObjectIndex,V.FieldName,V.Value,
               @p_UpdateUser,GETDATE(),@p_UpdateUser,GETDATE()
        FROM @tbl_ItemValues V
        JOIN @V_ResultMap M ON M.IDItem=V.IDItem;

        /* Header, checklist, and photo metadata commit or roll back together. */
        DELETE FROM dbo.PIP_T_InspectionPhoto WHERE InspectionID=@V_InspectionID;

        ;WITH PhotoRows AS
        (
            SELECT P.C1,P.C2,P.C3,
                   ROW_NUMBER() OVER
                       (ORDER BY CAST(ISNULL(NULLIF(P.C4,''),'0') AS INT),P.C2) AS NewSeqNo
            FROM @p_Photos P
        )
        INSERT dbo.PIP_T_InspectionPhoto
            (InspectionID,InspectionPointSeqNo,SeqNo,PhotoType,FileName,FileType,EntryUser,EntryDate)
        SELECT @V_InspectionID,NULL,CONVERT(INT,P.NewSeqNo),
               ISNULL(P.C1,''),ISNULL(P.C2,''),ISNULL(P.C3,''),@p_UpdateUser,GETDATE()
        FROM PhotoRows P;

        IF @p_Status='DONE' AND @p_InspectionMode='STANDARD'
        BEGIN
            EXEC dbo.spUTL_PIP_T_Inspection_SubmitWorkflow
                @p_InspectionID=@V_InspectionID,
                @p_ActorEmployeeID=@p_UpdateUser,
                @p_ApprovalUrl=@p_ApprovalUrl;
        END;

        SELECT @V_InspectionID AS InspectionID,
               @p_ClientInspectionID AS ClientInspectionID,
               InspectionNo
        FROM dbo.PIP_T_Inspection
        WHERE InspectionID=@V_InspectionID;
    END TRY
    BEGIN CATCH
        DECLARE @V_ErrorMessage NVARCHAR(4000);
        DECLARE @V_ErrorSeverity INT;
        DECLARE @V_ErrorState INT;
        SELECT @V_ErrorMessage=ERROR_MESSAGE(), @V_ErrorSeverity=ERROR_SEVERITY(), @V_ErrorState=ERROR_STATE();
        RAISERROR(@V_ErrorMessage, @V_ErrorSeverity, @V_ErrorState);
    END CATCH;
END;
GO
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spUTL_PIP_T_Inspection_Batch_Sync]
    @p_ClientInspectionID VARCHAR(36),
    @p_CompanyID VARCHAR(10),
    @p_LocationID VARCHAR(3),
    @p_SectionID VARCHAR(10),
    @p_InspectionTypeCode VARCHAR(10),
    @p_InspectionTypeDetailCode VARCHAR(20),
    @p_ScheduledTime VARCHAR(5),
    @p_IDTemplate INT,
    @p_IDVersion INT,
    @p_TemplateNo VARCHAR(50),
    @p_TemplateVersion VARCHAR(10),
    @p_InspectionDate DATETIME,
    @p_StartDateTime DATETIME = NULL,
    @p_EndDateTime DATETIME = NULL,
    @p_Status VARCHAR(10),
    @p_Summary VARCHAR(500),
    @p_FollowUp VARCHAR(30),
    @p_FollowUpSection VARCHAR(10),
    @p_FollowUpRemark VARCHAR(300),
    @p_UpdateUser VARCHAR(50),
    @p_GPSLatitude DECIMAL(10,7) = NULL,
    @p_GPSLongitude DECIMAL(10,7) = NULL,
    @p_GPSAccuracy DECIMAL(10,2) = NULL,
    @p_GPSCapturedAt DATETIME = NULL,
    @p_TenantID VARCHAR(10) = '',
    @p_SuiteNo VARCHAR(10) = '',
    @p_ApprovalUrl NVARCHAR(1000) = NULL,
    @p_InspectionNo VARCHAR(10),
    @p_Points dbo.Type_N_Tbl_C13 READONLY,
    @p_Photos dbo.Type_N_Tbl_C5 READONLY,
    @p_Items dbo.Type_N_Tbl_C13 READONLY,
    @p_ItemValues dbo.Type_N_Tbl_C5 READONLY
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF ISNULL(dbo.fnINSPEC_InspectionWritesEnabled(),0)<>1
    BEGIN
        RAISERROR('INSPEC is in maintenance. Set COMVAL INSPECTION_SYNC_UPLOAD_ENABLED to TRUE before resuming inspection writes.',16,1);
        RETURN;
    END;


    IF ISNULL(@p_Status,'') <> 'DONE'
    BEGIN
        RAISERROR('Only submitted BATCH inspections can be synchronized.',16,1);
        RETURN;
    END;

    IF NOT EXISTS
    (
        SELECT 1
        FROM dbo.PIP_M_InspectionType IT
        WHERE IT.InspectionTypeCode=@p_InspectionTypeCode
          AND IT.SectionID=@p_SectionID
          AND IT.IsActive=1
          AND ISNULL(IT.InspectionMode,'STANDARD')='BATCH'
    )
    BEGIN
        DECLARE @V_DiagnosticMessage VARCHAR(2047);
        SET @V_DiagnosticMessage =
            'Inspection Type is not configured for BATCH mode.'
            + ' [DB=' + ISNULL(DB_NAME(), '<NULL>')
            + '; ClientInspectionID=' + ISNULL(@p_ClientInspectionID, '<NULL>')
            + '; CompanyID=' + ISNULL(@p_CompanyID, '<NULL>')
            + '; LocationID=' + ISNULL(@p_LocationID, '<NULL>')
            + '; SectionID=' + ISNULL(@p_SectionID, '<NULL>')
            + '; InspectionTypeCode=' + ISNULL(@p_InspectionTypeCode, '<NULL>')
            + '; InspectionTypeDetailCode=' + ISNULL(@p_InspectionTypeDetailCode, '<NULL>')
            + '; InspectionMode=BATCH'
            + '; IDTemplate=' + ISNULL(CONVERT(VARCHAR(20), @p_IDTemplate), '<NULL>')
            + '; IDVersion=' + ISNULL(CONVERT(VARCHAR(20), @p_IDVersion), '<NULL>')
            + '; TemplateNo=' + ISNULL(@p_TemplateNo, '<NULL>')
            + '; TemplateVersion=' + ISNULL(@p_TemplateVersion, '<NULL>')
            + '; UpdateUser=' + ISNULL(@p_UpdateUser, '<NULL>') + ']';
        RAISERROR('%s', 16, 1, @V_DiagnosticMessage);
        RETURN;
    END;

    IF NOT EXISTS (SELECT 1 FROM @p_Points)
    BEGIN
        RAISERROR('A BATCH inspection must contain at least one inspected point.',16,1);
        RETURN;
    END;

    IF EXISTS
    (
        SELECT C1 FROM @p_Points
        GROUP BY C1 HAVING COUNT(1)>1
    )
    BEGIN
        RAISERROR('Duplicate ClientPointID in BATCH inspection.',16,1);
        RETURN;
    END;

    DECLARE @V_InspectionPointMode VARCHAR(10), @V_IsDynamic BIT;
    /* InspectionPointMode is the sole mode setting: MAP points retain a master
       InspectionPointID; DYNAMIC points are identified by a NULL InspectionPointID. */
    SELECT @V_InspectionPointMode=UPPER(LTRIM(RTRIM(ISNULL(InspectionPointMode,''))))
    FROM dbo.PIP_M_InspectionType
    WHERE InspectionTypeCode=@p_InspectionTypeCode AND SectionID=@p_SectionID;

    IF ISNULL(@V_InspectionPointMode,'') NOT IN ('MAP','DYNAMIC')
    BEGIN
        RAISERROR('Inspection Type InspectionPointMode configuration is invalid. Use MAP or DYNAMIC.',16,1);
        RETURN;
    END;

    SET @V_IsDynamic=CASE WHEN @V_InspectionPointMode='DYNAMIC' THEN 1 ELSE 0 END;

    /* Canonical STANDARD duplicate protection is intentionally bypassed for BATCH.
       Car Park inspections are map-scoped (B1/B2/B3 independent), while Motor
       remains one dynamic batch per date/type/detail/template. Lightning is a
       single daily batch containing all configured maps, so any map overlap
       correctly blocks a second daily transaction. */
    IF @V_IsDynamic=1 AND EXISTS
    (
        SELECT 1
        FROM dbo.PIP_T_Inspection I WITH (UPDLOCK,HOLDLOCK)
        WHERE I.ClientInspectionID<>@p_ClientInspectionID
          AND ISNULL(I.IsActive,1)=1
          AND I.CompanyID=@p_CompanyID
          AND I.LocationID=@p_LocationID
          AND I.SectionID=@p_SectionID
          AND I.InspectionTypeCode=@p_InspectionTypeCode
          AND I.InspectionTypeDetailCode=@p_InspectionTypeDetailCode
          AND ISNULL(I.ScheduledTime,'')=ISNULL(@p_ScheduledTime,'')
          AND I.IDTemplate=@p_IDTemplate
          AND I.InspectionDate>=CONVERT(DATETIME,CONVERT(VARCHAR(10),@p_InspectionDate,120),120)
          AND I.InspectionDate<DATEADD(DAY,1,CONVERT(DATETIME,CONVERT(VARCHAR(10),@p_InspectionDate,120),120))
    )
    BEGIN
        RAISERROR('A Motor inspection already exists for this date, company/location, section, type, detail, schedule, and template.',16,1);
        RETURN;
    END;

    IF @V_IsDynamic=0 AND EXISTS
    (
        SELECT 1
        FROM dbo.PIP_T_Inspection I WITH (UPDLOCK,HOLDLOCK)
        INNER JOIN dbo.PIP_T_InspectionPoint TP ON TP.InspectionID=I.InspectionID
        INNER JOIN dbo.PIP_M_InspectionPoint ExistingPoint
            ON ExistingPoint.InspectionPointID=TP.InspectionPointID
        INNER JOIN dbo.PIP_M_InspectionMap ExistingMap
            ON ExistingMap.MapID=ExistingPoint.MapID
        INNER JOIN @p_Points P
            ON ISNUMERIC(P.C2)=1
           AND CAST(P.C2 AS BIGINT)=ExistingPoint.InspectionPointID
        WHERE I.ClientInspectionID<>@p_ClientInspectionID
          AND ISNULL(I.IsActive,1)=1
          AND I.CompanyID=@p_CompanyID
          AND I.LocationID=@p_LocationID
          AND I.SectionID=@p_SectionID
          AND I.InspectionTypeCode=@p_InspectionTypeCode
          AND I.InspectionTypeDetailCode=@p_InspectionTypeDetailCode
          AND ISNULL(I.ScheduledTime,'')=ISNULL(@p_ScheduledTime,'')
          AND I.IDTemplate=@p_IDTemplate
          AND I.InspectionDate>=CONVERT(DATETIME,CONVERT(VARCHAR(10),@p_InspectionDate,120),120)
          AND I.InspectionDate<DATEADD(DAY,1,CONVERT(DATETIME,CONVERT(VARCHAR(10),@p_InspectionDate,120),120))
          AND ExistingMap.CompanyID=@p_CompanyID
          AND ExistingMap.LocationID=@p_LocationID
    )
    BEGIN
        RAISERROR('An inspection already exists for the submitted Inspection Map / floor on this date, company/location, section, type, detail, schedule, and template.',16,1);
        RETURN;
    END;

    IF EXISTS
    (
        SELECT 1 FROM @p_Points P
        WHERE ISNULL(P.C1,'')=''
           OR ISNULL(LTRIM(RTRIM(P.C9)),'')=''
           OR ISNULL(LTRIM(RTRIM(P.C10)),'')=''
           OR (@V_IsDynamic=0 AND
               (ISNUMERIC(P.C2)=0 OR NOT EXISTS
                 (SELECT 1 FROM dbo.PIP_M_InspectionPoint M
                  INNER JOIN dbo.PIP_M_InspectionMap MAP ON MAP.MapID=M.MapID
                  WHERE M.InspectionPointID=CAST(P.C2 AS BIGINT)
                    AND MAP.CompanyID=@p_CompanyID AND MAP.LocationID=@p_LocationID
                    AND MAP.InspectionTypeCode=@p_InspectionTypeCode
                    AND MAP.InspectionTypeDetailCode=@p_InspectionTypeDetailCode
                    AND M.IsActive=1)))
           OR (@V_IsDynamic=1 AND
               (ISNULL(P.C2,'')<>'' OR LEN(P.C9)>100 OR LEN(P.C10)>200))
    )
    BEGIN
        RAISERROR('One or more Inspection Point records are invalid for the configured InspectionPointMode.',16,1);
        RETURN;
    END;

    IF EXISTS (SELECT C7,C9 FROM @p_Points GROUP BY C7,C9 HAVING COUNT(1)>1)
    BEGIN
        RAISERROR('Duplicate PointCode in inspection point list.',16,1);
        RETURN;
    END;

    IF @V_IsDynamic=1 AND EXISTS
    (
        SELECT UPPER(LTRIM(RTRIM(C10)))
        FROM @p_Points
        GROUP BY UPPER(LTRIM(RTRIM(C10)))
        HAVING COUNT(1)>1
    )
    BEGIN
        RAISERROR('Duplicate Nopol in Motor inspection point list.',16,1);
        RETURN;
    END;

    IF @V_IsDynamic=0
    BEGIN
        /* BATCH map coverage is scoped to the map(s) actually submitted.
           This is critical for Car Park: B1, B2, B3 are independent inspection
           instances and must not lock one another. Lightning deliberately submits
           all configured maps, so its existing 61-point daily coverage remains intact. */
        DECLARE @V_SelectedMapIDs TABLE (MapID BIGINT NOT NULL PRIMARY KEY);

        INSERT INTO @V_SelectedMapIDs(MapID)
        SELECT DISTINCT M.MapID
        FROM @p_Points P
        INNER JOIN dbo.PIP_M_InspectionPoint M
            ON M.InspectionPointID=CAST(P.C2 AS BIGINT)
        WHERE ISNUMERIC(P.C2)=1
          AND M.MapID IS NOT NULL;

        IF NOT EXISTS (SELECT 1 FROM @V_SelectedMapIDs)
        BEGIN
            RAISERROR('BATCH master inspection must contain at least one valid Inspection Map.',16,1);
            RETURN;
        END;

        IF EXISTS
        (
            SELECT 1
            FROM dbo.PIP_M_InspectionPoint M
            INNER JOIN dbo.PIP_M_InspectionMap MAP ON MAP.MapID=M.MapID
            INNER JOIN @V_SelectedMapIDs SM ON SM.MapID=M.MapID
            WHERE MAP.CompanyID=@p_CompanyID AND MAP.LocationID=@p_LocationID
              AND MAP.InspectionTypeCode=@p_InspectionTypeCode
              AND MAP.InspectionTypeDetailCode=@p_InspectionTypeDetailCode
              AND M.IsActive=1
              AND NOT EXISTS
              (
                  SELECT 1 FROM @p_Points P
                  WHERE ISNUMERIC(P.C2)=1 AND CAST(P.C2 AS BIGINT)=M.InspectionPointID
              )
        )
        BEGIN
            RAISERROR('Every active Inspection Point for the submitted Inspection Map must be submitted.',16,1);
            RETURN;
        END;
    END;

    IF @V_IsDynamic=0 AND EXISTS
    (
        SELECT 1
        FROM @p_Points P
        INNER JOIN dbo.PIP_M_InspectionPoint M ON M.InspectionPointID=CAST(P.C2 AS BIGINT)
        WHERE ISNULL(M.IsNormalAbnormalRequired,0)=1
          AND ISNULL(P.C6,'') NOT IN ('NORMAL','ABNORMAL')
    )
    BEGIN
        RAISERROR('Normal/Abnormal must be selected for every required Inspection Point.',16,1);
        RETURN;
    END;

    IF EXISTS
    (
        SELECT 1 FROM @p_Points
        WHERE UPPER(ISNULL(C6,''))='ABNORMAL'
          AND ISNULL(LTRIM(RTRIM(C5)),'')=''
    )
    BEGIN
        RAISERROR('Abnormal Remark is required when an Inspection Point is ABNORMAL.',16,1);
        RETURN;
    END;

    IF EXISTS
    (
        SELECT 1 FROM @p_Points
        WHERE UPPER(ISNULL(C6,''))='NORMAL'
          AND ISNULL(LTRIM(RTRIM(C5)),'')<>''
    )
    BEGIN
        RAISERROR('Abnormal Remark must be empty when an Inspection Point is NORMAL.',16,1);
        RETURN;
    END;

    IF EXISTS
    (
        SELECT 1 FROM @p_Points
        WHERE ISNULL(C4,'') NOT IN ('DONE','ABNORMAL')
    )
    BEGIN
        RAISERROR('All selected Inspection Points must be DONE or ABNORMAL before batch submission.',16,1);
        RETURN;
    END;

    IF EXISTS
    (
        SELECT 1
        FROM @p_Items V
        JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=CAST(V.C2 AS INT) AND I.ItemType='OPTION'
        WHERE ISNULL(I.IsValueRequired,0)=1 AND ISNULL(LTRIM(RTRIM(V.C5)),'')=''
    )
    BEGIN RAISERROR('A required OPTION item must be selected in every BATCH Inspection Point.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @p_Items V
        JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=CAST(V.C2 AS INT) AND I.ItemType='OPTION'
        WHERE ISNULL(LTRIM(RTRIM(V.C5)),'')<>''
          AND ISNULL(I.OptionList,'')<>''
          AND NOT EXISTS
          (
              SELECT 1 FROM dbo.SplitStringConvertToTable(I.OptionList,';') O
              WHERE UPPER(LTRIM(RTRIM(O.val)))=UPPER(LTRIM(RTRIM(V.C5)))
          )
    )
    BEGIN RAISERROR('A BATCH Inspection OPTION value is not in the configured option list.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @p_Items V
        JOIN dbo.PIP_M_CheckListWOPM_Item I
          ON I.IDItem=CAST(V.C2 AS INT) AND I.ItemType='TIME'
        CROSS APPLY (SELECT LTRIM(RTRIM(ISNULL(V.C5,''))) TimeValue) T
        WHERE T.TimeValue<>''
          AND
          (
              LEN(T.TimeValue)<>5
              OR T.TimeValue NOT LIKE '[0-2][0-9]:[0-5][0-9]'
              OR LEFT(T.TimeValue,2) NOT BETWEEN '00' AND '23'
          )
    )
    BEGIN RAISERROR('A BATCH Inspection TIME value must use HH:mm (00:00-23:59).',16,1); RETURN; END;

    /* Validate native REPEAT values per submitted inspection point. */
    IF EXISTS
    (
        SELECT 1
        FROM @p_Items I
        WHERE UPPER(ISNULL(I.C4,''))='REPEAT'
          AND (NOT EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_ItemRepeat R WHERE R.IDItem=CAST(I.C2 AS INT))
               OR NOT EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_ItemRepeatField F WHERE F.IDItem=CAST(I.C2 AS INT)))
    )
    BEGIN RAISERROR('A BATCH REPEAT item has no master field configuration.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1 FROM @p_ItemValues V
        JOIN @p_Items I ON I.C1=V.C1 AND I.C2=V.C2 AND UPPER(ISNULL(I.C4,''))='REPEAT'
        WHERE NOT EXISTS
        (
            SELECT 1 FROM dbo.PIP_M_CheckListWOPM_ItemRepeatField F
            WHERE F.IDItem=CAST(V.C2 AS INT) AND CONVERT(VARCHAR(11),F.IDRepeat)=V.C3
        )
    )
    BEGIN RAISERROR('Unknown REPEAT child IDRepeat submitted for BATCH inspection.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @p_Items I
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeat R ON R.IDItem=CAST(I.C2 AS INT)
        WHERE UPPER(ISNULL(I.C4,''))='REPEAT'
          AND
          (
              (R.RepeatMode='FIELDS' AND
                ((SELECT COUNT(DISTINCT CAST(V.C5 AS INT)) FROM @p_ItemValues V WHERE V.C1=I.C1 AND V.C2=I.C2)<>1
                 OR EXISTS (SELECT 1 FROM @p_ItemValues V WHERE V.C1=I.C1 AND V.C2=I.C2 AND CAST(V.C5 AS INT)<>0)))
              OR (R.RepeatMode='OBJECTS' AND R.CountMode='FIXED' AND
                (SELECT COUNT(DISTINCT CAST(V.C5 AS INT)) FROM @p_ItemValues V WHERE V.C1=I.C1 AND V.C2=I.C2)<>R.FixedCount)
              OR (R.RepeatMode='OBJECTS' AND R.CountMode='FLEX' AND R.MinCount IS NOT NULL AND
                (SELECT COUNT(DISTINCT CAST(V.C5 AS INT)) FROM @p_ItemValues V WHERE V.C1=I.C1 AND V.C2=I.C2)<R.MinCount)
              OR (R.RepeatMode='OBJECTS' AND R.CountMode='FLEX' AND R.MaxCount IS NOT NULL AND
                (SELECT COUNT(DISTINCT CAST(V.C5 AS INT)) FROM @p_ItemValues V WHERE V.C1=I.C1 AND V.C2=I.C2)>R.MaxCount)
          )
    )
    BEGIN RAISERROR('REPEAT object count does not match BATCH template configuration.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @p_ItemValues V
        JOIN @p_Items I ON I.C1=V.C1 AND I.C2=V.C2 AND UPPER(ISNULL(I.C4,''))='REPEAT'
        WHERE CAST(ISNULL(NULLIF(V.C5,''),'0') AS INT)<0
    )
    BEGIN RAISERROR('BATCH REPEAT ObjectIndex cannot be negative.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT V.C1,V.C2
        FROM @p_ItemValues V
        JOIN @p_Items I ON I.C1=V.C1 AND I.C2=V.C2 AND UPPER(ISNULL(I.C4,''))='REPEAT'
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeat R ON R.IDItem=CAST(I.C2 AS INT) AND R.RepeatMode='OBJECTS'
        GROUP BY V.C1,V.C2
        HAVING MIN(CAST(ISNULL(NULLIF(V.C5,''),'0') AS INT))<>0
            OR MAX(CAST(ISNULL(NULLIF(V.C5,''),'0') AS INT))<>COUNT(DISTINCT CAST(ISNULL(NULLIF(V.C5,''),'0') AS INT))-1
    )
    BEGIN RAISERROR('BATCH REPEAT ObjectIndex values must be sequential from zero.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @p_Items I
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F ON F.IDItem=CAST(I.C2 AS INT) AND F.IsRequired=1
        JOIN (SELECT DISTINCT C1,C2,C5 FROM @p_ItemValues) O ON O.C1=I.C1 AND O.C2=I.C2
        LEFT JOIN @p_ItemValues V ON V.C1=O.C1 AND V.C2=O.C2 AND V.C5=O.C5 AND V.C3=CONVERT(VARCHAR(11),F.IDRepeat)
        WHERE UPPER(ISNULL(I.C4,''))='REPEAT' AND ISNULL(LTRIM(RTRIM(V.C4)),'')=''
    )
    BEGIN RAISERROR('A required REPEAT child field is missing in BATCH inspection.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @p_ItemValues V
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F
          ON F.IDItem=CAST(V.C2 AS INT) AND CONVERT(VARCHAR(11),F.IDRepeat)=V.C3 AND F.FieldType='OPTION'
        WHERE ISNULL(LTRIM(RTRIM(V.C4)),'')<>''
          AND NOT EXISTS
          (
              SELECT 1 FROM dbo.SplitStringConvertToTable(F.OptionList,';') O
              WHERE UPPER(LTRIM(RTRIM(O.val)))=UPPER(LTRIM(RTRIM(V.C4)))
          )
    )
    BEGIN RAISERROR('A BATCH REPEAT OPTION value is not in the configured option list.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @p_ItemValues V
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F
          ON F.IDItem=CAST(V.C2 AS INT)
         AND CONVERT(VARCHAR(11),F.IDRepeat)=V.C3
         AND F.FieldType='TIME'
        CROSS APPLY (SELECT LTRIM(RTRIM(ISNULL(V.C4,''))) TimeValue) T
        WHERE T.TimeValue<>''
          AND
          (
              LEN(T.TimeValue)<>5
              OR T.TimeValue NOT LIKE '[0-2][0-9]:[0-5][0-9]'
              OR LEFT(T.TimeValue,2) NOT BETWEEN '00' AND '23'
          )
    )
    BEGIN RAISERROR('A BATCH REPEAT TIME value must use HH:mm (00:00-23:59).',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.PIP_M_CheckListWOPM_ItemRepeat R
        JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=R.IDItem AND I.ItemType='REPEAT'
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F ON F.IDItem=R.IDItem
        WHERE R.IsCalculateVarMtd=1
        GROUP BY R.IDItem
        HAVING COUNT(*)<>2 OR COUNT(DISTINCT F.FieldType)<>1
            OR COUNT(DISTINCT F.DisplayOrder)<>2
            OR SUM(CASE WHEN F.FieldType NOT IN ('NUMBER','TIME') THEN 1 ELSE 0 END)>0
    )
    BEGIN RAISERROR('BATCH REPEAT calculation master must contain exactly two matching NUMBER or TIME child fields.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1 FROM @p_ItemValues V
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F ON F.IDItem=CAST(V.C2 AS INT) AND CONVERT(VARCHAR(11),F.IDRepeat)=V.C3
        WHERE F.FieldType IN ('NUMBER','RANGE') AND ISNULL(LTRIM(RTRIM(V.C4)),'')<>'' AND ISNUMERIC(V.C4)=0
    )
    BEGIN RAISERROR('A BATCH REPEAT numeric value must be a valid number.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @p_ItemValues V
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F
          ON F.IDItem=CAST(V.C2 AS INT) AND CONVERT(VARCHAR(11),F.IDRepeat)=V.C3
        CROSS APPLY
        (
            SELECT CASE
                     WHEN F.FieldType IN ('NUMBER','RANGE') AND ISNUMERIC(V.C4)=1
                     THEN CONVERT(FLOAT,V.C4)
                     ELSE NULL
                   END AS NumericValue
        ) N
        WHERE F.FieldType IN ('NUMBER','RANGE')
          AND F.MinValue IS NOT NULL
          AND ISNULL(LTRIM(RTRIM(V.C4)),'')<>''
          AND (N.NumericValue<F.MinValue OR (F.MinInclusive=0 AND N.NumericValue=F.MinValue))
    )
    BEGIN RAISERROR('A BATCH REPEAT numeric value is below its minimum.',16,1); RETURN; END;

    IF EXISTS
    (
        SELECT 1
        FROM @p_ItemValues V
        JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F
          ON F.IDItem=CAST(V.C2 AS INT) AND CONVERT(VARCHAR(11),F.IDRepeat)=V.C3
        CROSS APPLY
        (
            SELECT CASE
                     WHEN F.FieldType IN ('NUMBER','RANGE') AND ISNUMERIC(V.C4)=1
                     THEN CONVERT(FLOAT,V.C4)
                     ELSE NULL
                   END AS NumericValue
        ) N
        WHERE F.FieldType IN ('NUMBER','RANGE')
          AND F.MaxValue IS NOT NULL
          AND ISNULL(LTRIM(RTRIM(V.C4)),'')<>''
          AND (N.NumericValue>F.MaxValue OR (F.MaxInclusive=0 AND N.NumericValue=F.MaxValue))
    )
    BEGIN RAISERROR('A BATCH REPEAT numeric value exceeds its maximum.',16,1); RETURN; END;

    BEGIN TRY
        -- Transaction lifecycle is owned by BRC.PIP_T_WO.SyncInspection().

        DECLARE @V_InspectionNo VARCHAR(10);
        SET @V_InspectionNo=NULLIF(LTRIM(RTRIM(ISNULL(@p_InspectionNo,''))), '');

        /* The canonical Inspection sync generates InspectionNo when this parameter is empty.
           Batch inspections use the same InspectionNo mechanism; no separate batch sequence is required. */

        /* Reuse the current canonical header sync procedure. Empty checklist/photo
           TVPs ensure no batch-level results are written; all child data is saved below. */
        DECLARE @V_EmptyPhotos dbo.Type_N_Tbl_C5;
        DECLARE @V_EmptyItems dbo.Type_N_Tbl_C13;
        DECLARE @V_EmptyValues dbo.Type_N_Tbl_C5;

        EXEC dbo.spUTL_PIP_T_Inspection_Sync
            @p_ClientInspectionID=@p_ClientInspectionID,
            @p_CompanyID=@p_CompanyID,
            @p_LocationID=@p_LocationID,
            @p_SectionID=@p_SectionID,
            @p_InspectionTypeCode=@p_InspectionTypeCode,
            @p_InspectionTypeDetailCode=@p_InspectionTypeDetailCode,
            @p_ScheduledTime=@p_ScheduledTime,
            @p_IDTemplate=@p_IDTemplate,
            @p_IDVersion=@p_IDVersion,
            @p_TemplateNo=@p_TemplateNo,
            @p_TemplateVersion=@p_TemplateVersion,
            @p_InspectionDate=@p_InspectionDate,
            @p_StartDateTime=@p_StartDateTime,
            @p_EndDateTime=@p_EndDateTime,
            @p_Status=@p_Status,
            @p_Summary=@p_Summary,
            @p_FollowUp=@p_FollowUp,
            @p_FollowUpSection=@p_FollowUpSection,
            @p_FollowUpRemark=@p_FollowUpRemark,
            @p_UpdateUser=@p_UpdateUser,
            @p_GPSLatitude=@p_GPSLatitude,
            @p_GPSLongitude=@p_GPSLongitude,
            @p_GPSAccuracy=@p_GPSAccuracy,
            @p_GPSCapturedAt=@p_GPSCapturedAt,
            @p_TenantID=@p_TenantID,
            @p_SuiteNo=@p_SuiteNo,
            @p_InspectionMode='BATCH',
            @p_InspectionNo=@V_InspectionNo,
            @p_Photos=@V_EmptyPhotos,
            @p_Items=@V_EmptyItems,
            @p_ItemValues=@V_EmptyValues;

        DECLARE @V_InspectionID BIGINT;
        SELECT @V_InspectionID=InspectionID
        FROM dbo.PIP_T_Inspection WITH (UPDLOCK,HOLDLOCK)
        WHERE ClientInspectionID=@p_ClientInspectionID;

        IF @V_InspectionID IS NULL
            RAISERROR('BATCH header was not saved by the canonical Inspection sync procedure.',16,1);

        /* Remove old child results/photos before rebuilding the submitted local snapshot. */
        DELETE FROM dbo.PIP_T_InspectionResultValue
        WHERE InspectionID=@V_InspectionID;

        DELETE FROM dbo.PIP_T_InspectionResult WHERE InspectionID=@V_InspectionID;
        DELETE FROM dbo.PIP_T_InspectionPhoto WHERE InspectionID=@V_InspectionID;

        DECLARE @V_PointMap TABLE
        (
            ClientPointID VARCHAR(36) NOT NULL PRIMARY KEY,
            InspectionPointSeqNo INT NOT NULL
        );

        DELETE T
        FROM dbo.PIP_T_InspectionPoint T
        WHERE T.InspectionID=@V_InspectionID
          AND NOT EXISTS (SELECT 1 FROM @p_Points P WHERE P.C1=T.ClientPointID);

        UPDATE T
        SET T.InspectionPointID=CASE WHEN @V_IsDynamic=0 THEN CAST(P.C2 AS BIGINT) ELSE NULL END,
            T.PointCode=P.C9,
            T.PointName=P.C10,
            T.InspectionDateTime=ISNULL(CONVERT(DATETIME,NULLIF(P.C3,''),126),GETDATE()),
            T.Status=P.C4,
            T.AbnormalRemark=NULLIF(LTRIM(RTRIM(ISNULL(P.C5,''))),''),
            T.UpdateUser=@p_UpdateUser,
            T.UpdateDate=GETDATE()
        FROM dbo.PIP_T_InspectionPoint T
        JOIN @p_Points P ON P.C1=T.ClientPointID
        WHERE T.InspectionID=@V_InspectionID;

        DECLARE @V_NextPointSeqNo INT;
        SELECT @V_NextPointSeqNo=ISNULL(MAX(SeqNo),0)
        FROM dbo.PIP_T_InspectionPoint WITH (UPDLOCK,HOLDLOCK)
        WHERE InspectionID=@V_InspectionID;

        ;WITH NewPoints AS
        (
            SELECT P.C1 ClientPointID,
                   CASE WHEN @V_IsDynamic=0 THEN CAST(P.C2 AS BIGINT) ELSE NULL END InspectionPointID,
                   P.C9 PointCode,
                   P.C10 PointName,
                   ISNULL(CONVERT(DATETIME,NULLIF(P.C3,''),126),GETDATE()) InspectionDateTime,
                   P.C4 Status,
                   NULLIF(LTRIM(RTRIM(ISNULL(P.C5,''))),'') AbnormalRemark,
                   CAST(NULL AS VARCHAR(20)) ScheduleTime,
                   @V_NextPointSeqNo+ROW_NUMBER() OVER (ORDER BY P.C1) NewSeqNo
            FROM @p_Points P
            WHERE NOT EXISTS
            (
                SELECT 1 FROM dbo.PIP_T_InspectionPoint T
                WHERE T.InspectionID=@V_InspectionID AND T.ClientPointID=P.C1
            )
        )
        INSERT dbo.PIP_T_InspectionPoint
        (
            InspectionID,SeqNo,ClientPointID,InspectionPointID,
            PointCode,PointName,InspectionDateTime,Status,AbnormalRemark,
            EntryUser,EntryDate,UpdateUser,UpdateDate
        )
        OUTPUT inserted.ClientPointID,inserted.SeqNo
            INTO @V_PointMap(ClientPointID,InspectionPointSeqNo)
        SELECT @V_InspectionID,CONVERT(INT,N.NewSeqNo),N.ClientPointID,N.InspectionPointID,
               N.PointCode,N.PointName,N.InspectionDateTime,N.Status,N.AbnormalRemark,
               @p_UpdateUser,GETDATE(),@p_UpdateUser,GETDATE()
        FROM NewPoints N;

        INSERT @V_PointMap(ClientPointID,InspectionPointSeqNo)
        SELECT T.ClientPointID,T.SeqNo
        FROM dbo.PIP_T_InspectionPoint T
        JOIN @p_Points P ON P.C1=T.ClientPointID
        WHERE T.InspectionID=@V_InspectionID
          AND NOT EXISTS (SELECT 1 FROM @V_PointMap M WHERE M.ClientPointID=T.ClientPointID);

        DECLARE @V_ResultMap TABLE
        (
            InspectionPointSeqNo INT NOT NULL,
            IDItem INT NOT NULL,
            InspectionResultSeqNo INT NOT NULL,
            PRIMARY KEY(InspectionPointSeqNo,IDItem)
        );

        ;WITH ResultRows AS
        (
            SELECT I.C1 ClientPointID,CAST(I.C2 AS INT) IDItem,
                   I.C3 ItemLabel,I.C4 ItemType,ISNULL(I.C5,'') Value,
                   ISNULL(I.C6,'') Remark1,
                   CASE WHEN ISNULL(I.C7,'0') IN ('1','True','true') THEN 1 ELSE 0 END IsAnomali,
                   ISNULL(CAST(NULLIF(I.C8,'') AS INT),0) DisplayOrder,
                   ISNULL(I.C9,'') Remark2
            FROM @p_Items I
        ),
        ResolvedResultRows AS
        (
            SELECT R.*,PM.InspectionPointSeqNo
            FROM ResultRows R
            JOIN @V_PointMap PM ON PM.ClientPointID=R.ClientPointID
        ),
        NumberedResultRows AS
        (
            SELECT R.*,
                   ROW_NUMBER() OVER
                       (ORDER BY R.InspectionPointSeqNo,R.DisplayOrder,R.IDItem) AS NewSeqNo
            FROM ResolvedResultRows R
        )
        INSERT dbo.PIP_T_InspectionResult
        (
            InspectionID,SeqNo,InspectionPointSeqNo,IDItem,ItemLabel,ItemType,
            Value,Remark1,Remark2,IsAnomali,DisplayOrder,EntryUser,EntryDate,UpdateUser,UpdateDate
        )
        OUTPUT inserted.InspectionPointSeqNo,inserted.IDItem,inserted.SeqNo
            INTO @V_ResultMap(InspectionPointSeqNo,IDItem,InspectionResultSeqNo)
        SELECT @V_InspectionID,CONVERT(INT,R.NewSeqNo),R.InspectionPointSeqNo,R.IDItem,R.ItemLabel,R.ItemType,
               R.Value,R.Remark1,R.Remark2,R.IsAnomali,R.DisplayOrder,
               @p_UpdateUser,GETDATE(),@p_UpdateUser,GETDATE()
        FROM NumberedResultRows R;

        INSERT dbo.PIP_T_InspectionResultValue
        (
            InspectionID,InspectionResultSeqNo,ObjectIndex,FieldName,Value,EntryUser,EntryDate,UpdateUser,UpdateDate
        )
        SELECT @V_InspectionID,RM.InspectionResultSeqNo,CAST(ISNULL(NULLIF(V.C5,''),'0') AS INT),
               V.C3,ISNULL(V.C4,''),@p_UpdateUser,GETDATE(),@p_UpdateUser,GETDATE()
        FROM @p_ItemValues V
        JOIN @V_PointMap PM ON PM.ClientPointID=V.C1
        JOIN @V_ResultMap RM ON RM.InspectionPointSeqNo=PM.InspectionPointSeqNo
                            AND RM.IDItem=CAST(V.C2 AS INT);

        ;WITH PhotoRows AS
        (
            SELECT PM.InspectionPointSeqNo,P.C2 PhotoType,P.C3 FileName,P.C4 FileType,
                   ROW_NUMBER() OVER
                   (
                       ORDER BY PM.InspectionPointSeqNo,
                                CAST(ISNULL(NULLIF(P.C5,''),'0') AS INT),P.C3
                   ) AS NewSeqNo
            FROM @p_Photos P
            JOIN @V_PointMap PM ON PM.ClientPointID=P.C1
        )
        INSERT dbo.PIP_T_InspectionPhoto
        (
            InspectionID,InspectionPointSeqNo,SeqNo,PhotoType,FileName,FileType,EntryUser,EntryDate
        )
        SELECT @V_InspectionID,P.InspectionPointSeqNo,CONVERT(INT,P.NewSeqNo),
               P.PhotoType,P.FileName,P.FileType,@p_UpdateUser,GETDATE()
        FROM PhotoRows P;

        EXEC dbo.spUTL_PIP_T_Inspection_SubmitWorkflow
            @p_InspectionID=@V_InspectionID,
            @p_ActorEmployeeID=@p_UpdateUser,
            @p_ApprovalUrl=@p_ApprovalUrl;

        SELECT @V_InspectionID InspectionID,@p_ClientInspectionID ClientInspectionID,
               InspectionNo
        FROM dbo.PIP_T_Inspection
        WHERE InspectionID=@V_InspectionID;
    END TRY
    BEGIN CATCH
        DECLARE @V_ErrorMessage NVARCHAR(4000);
        DECLARE @V_ErrorSeverity INT;
        DECLARE @V_ErrorState INT;
        SELECT @V_ErrorMessage=ERROR_MESSAGE(),@V_ErrorSeverity=ERROR_SEVERITY(),@V_ErrorState=ERROR_STATE();
        RAISERROR(@V_ErrorMessage,@V_ErrorSeverity,@V_ErrorState);
    END CATCH;
END;
GO
-- Verify procedure definitions after deployment:
SELECT
    OBJECT_SCHEMA_NAME(object_id) AS SchemaName,
    OBJECT_NAME(object_id) AS ProcedureName,
    modify_date
FROM sys.procedures
WHERE object_id IN
    (OBJECT_ID(N'dbo.spUTL_PIP_T_Inspection_Sync'),
     OBJECT_ID(N'dbo.spUTL_PIP_T_Inspection_Batch_Sync'));
GO