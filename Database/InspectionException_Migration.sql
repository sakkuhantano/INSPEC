/*
    INSPEC - Inspection Exception metadata migration
    SQL Server 2008 compatible.

    Run this migration once before deploying:
      - Database/spUTL_PIP_T_Inspection_Sync.sql
      - Database/spUTL_PIP_T_Inspection_Batch_Sync.sql
      - Database/LightningInspection_Sync_Procedure.sql

    Existing inspections default to AVAILABLE. Exception availability and reason
    are stored on the inspection header; the explanation is stored in Summary.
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

IF COL_LENGTH('dbo.PIP_T_Inspection','InspectionExceptionRemark') IS NOT NULL
BEGIN
    DECLARE @InspectionExceptionRemarkDefault sysname;
    DECLARE @DropInspectionExceptionRemarkDefaultSql NVARCHAR(1000);

    SELECT @InspectionExceptionRemarkDefault = DC.name
    FROM sys.default_constraints DC
    INNER JOIN sys.columns C
        ON C.object_id = DC.parent_object_id
       AND C.column_id = DC.parent_column_id
    WHERE DC.parent_object_id = OBJECT_ID('dbo.PIP_T_Inspection')
      AND C.name = 'InspectionExceptionRemark';

    IF @InspectionExceptionRemarkDefault IS NOT NULL
    BEGIN
        SET @DropInspectionExceptionRemarkDefaultSql =
            N'ALTER TABLE dbo.PIP_T_Inspection DROP CONSTRAINT '
            + QUOTENAME(@InspectionExceptionRemarkDefault);
        EXEC sp_executesql @DropInspectionExceptionRemarkDefaultSql;
    END;

    ALTER TABLE dbo.PIP_T_Inspection DROP COLUMN InspectionExceptionRemark;
END;
GO
