/*
  Motor inspection area (MapCode without a floor-plan image).
  SQL Server 2008 compatible and additive.
  Configure the four Motor areas as active rows in PIP_M_InspectionMap
  for the Motor Inspection Type/Detail and each Company/Location.
  ImagePath may remain NULL/empty and no InspectionPoint rows are required.
*/
SET NOCOUNT ON;
GO
IF COL_LENGTH('dbo.PIP_T_Inspection','InspectionMapID') IS NULL
    ALTER TABLE dbo.PIP_T_Inspection ADD InspectionMapID BIGINT NULL;
GO
