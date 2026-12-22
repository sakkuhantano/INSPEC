/*
    INSPEC - Chief Outstanding Inspection performance index
    --------------------------------------------------------
    Supports the date-scoped read of PIP_T_Inspection used by
    GetChiefOutstandingInspections.

    The existing tenant-duplicate index starts with:
      CompanyID, LocationID, SectionID, InspectionDate
    The Chief grid may query all authorized sections at once, so this
    additional index puts InspectionDate immediately after CompanyID/LocationID.

    SQL Server 2008 compatible; additive and safe to re-run.
*/
SET NOCOUNT ON;
GO

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID('dbo.PIP_T_Inspection')
      AND name = 'IX_PIP_T_Inspection_ChiefOutstandingDate'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_PIP_T_Inspection_ChiefOutstandingDate
        ON dbo.PIP_T_Inspection
        (
            CompanyID,
            LocationID,
            InspectionDate
        )
        INCLUDE
        (
            SectionID,
            InspectionTypeCode,
            InspectionTypeDetailCode,
            ScheduledTime,
            Status,
            IsActive,
            IsSubmitted,
            IsApproved
        );
END;
GO
