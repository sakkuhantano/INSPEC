/*
    INSPEC - Inspection Exception metadata migration
    SQL Server 2008 compatible.

    Run this migration once before deploying:
      - Database/spUTL_PIP_T_Inspection_Sync.sql
      - Database/spUTL_PIP_T_Inspection_Batch_Sync.sql
      - Database/LightningInspection_Sync_Procedure.sql

    Existing inspections default to AVAILABLE. Exception metadata is stored
    on the inspection header so it survives sync, SPV approval, and Void-to-Draft.
*/
IF COL_LENGTH('dbo.PIP_T_Inspection','InspectionAvailability') IS NULL
BEGIN
    ALTER TABLE dbo.PIP_T_Inspection
        ADD InspectionAvailability VARCHAR(20) NOT NULL
            CONSTRAINT DF_PIP_T_Inspection_InspectionAvailability DEFAULT ('AVAILABLE');
END;
GO

IF COL_LENGTH('dbo.PIP_T_Inspection','InspectionExceptionReason') IS NULL
BEGIN
    ALTER TABLE dbo.PIP_T_Inspection
        ADD InspectionExceptionReason VARCHAR(30) NOT NULL
            CONSTRAINT DF_PIP_T_Inspection_InspectionExceptionReason DEFAULT ('');
END;
GO

IF COL_LENGTH('dbo.PIP_T_Inspection','InspectionExceptionRemark') IS NULL
BEGIN
    ALTER TABLE dbo.PIP_T_Inspection
        ADD InspectionExceptionRemark VARCHAR(500) NOT NULL
            CONSTRAINT DF_PIP_T_Inspection_InspectionExceptionRemark DEFAULT ('');
END;
GO
