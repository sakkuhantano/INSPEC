/*
  Motor area MapCode configuration.
  Area identity is PIP_M_InspectionTypeDetail.InspectionTypeDetailCode.
  PIP_M_InspectionMap remains the master map/point source; the transaction
  header does not store a separate InspectionMapID.
  Remove the legacy transaction column introduced by an earlier version.
  SQL Server 2008 compatible.
*/
SET NOCOUNT ON;
GO

IF COL_LENGTH('dbo.PIP_T_Inspection','InspectionMapID') IS NOT NULL
    ALTER TABLE dbo.PIP_T_Inspection DROP COLUMN InspectionMapID;
GO
