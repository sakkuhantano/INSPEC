/*
    Per-section Inspection Schedule master.
    SQL Server 2008 compatible.
    ScheduleTimes is a canonical semicolon-delimited HH:mm list.
    Historical rows are retained by EffectiveFrom/EffectiveTo.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID('dbo.PIP_M_InspectionSectionSchedule','U') IS NULL
BEGIN
    CREATE TABLE dbo.PIP_M_InspectionSectionSchedule
    (
        InspectionSectionScheduleID BIGINT IDENTITY(1,1) NOT NULL,
        CompanyID VARCHAR(10) NOT NULL,
        LocationID VARCHAR(3) NOT NULL,
        IDTemplate INT NOT NULL,
        IDVersion INT NOT NULL,
        TemplateVersion VARCHAR(10) NOT NULL,
        IDSection INT NOT NULL,
        ScheduleTimes VARCHAR(200) NOT NULL,
        EffectiveFrom DATETIME NOT NULL,
        EffectiveTo DATETIME NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_PIP_M_InspectionSectionSchedule_IsActive DEFAULT (1),
        EntryUser VARCHAR(50) NOT NULL,
        EntryDate DATETIME NOT NULL CONSTRAINT DF_PIP_M_InspectionSectionSchedule_EntryDate DEFAULT (GETDATE()),
        UpdateUser VARCHAR(50) NULL,
        UpdateDate DATETIME NULL,
        CONSTRAINT PK_PIP_M_InspectionSectionSchedule
            PRIMARY KEY CLUSTERED (InspectionSectionScheduleID),
        CONSTRAINT CK_PIP_M_InspectionSectionSchedule_EffectiveRange
            CHECK (EffectiveTo IS NULL OR EffectiveTo >= EffectiveFrom)
    );
END;

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id=OBJECT_ID('dbo.PIP_M_InspectionSectionSchedule')
      AND name='UX_PIP_M_InspectionSectionSchedule_Active'
)
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_PIP_M_InspectionSectionSchedule_Active
    ON dbo.PIP_M_InspectionSectionSchedule
       (CompanyID,LocationID,IDTemplate,IDVersion,IDSection)
    WHERE IsActive=1;
END;

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id=OBJECT_ID('dbo.PIP_M_InspectionSectionSchedule')
      AND name='IX_PIP_M_InspectionSectionSchedule_Lookup'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_PIP_M_InspectionSectionSchedule_Lookup
    ON dbo.PIP_M_InspectionSectionSchedule
       (CompanyID,LocationID,IDTemplate,IDVersion,IDSection,EffectiveFrom,EffectiveTo)
    INCLUDE (ScheduleTimes,IsActive,TemplateVersion);
END;
GO

-- Menu row is provisioned through SysWebMenu administration.
-- This maps the menu URL once MenuID 20023 is created under INSPECFO / Inspection.
UPDATE dbo.SysWebMenu
SET [Url]='M_InspectionSectionSchedule.aspx'
WHERE AppID='inspecfo' AND CONVERT(VARCHAR(50),MenuID)='20023';
GO
