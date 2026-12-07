/*
  Seed Motor inspection areas as four MapCode-only maps shared by all shifts.
  Each active CompanyID + LocationID with SEC.MTR details gets these four maps.
  Map rows use InspectionTypeDetailCode='ALL'; inspection transactions retain
  their actual shift detail code (for example MTR.1).
  No floor-plan image and no InspectionPoint rows are created.
  Idempotent and SQL Server 2008 compatible.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

DECLARE @Seed TABLE
(
    SeedNo INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CompanyID VARCHAR(10) NOT NULL,
    LocationID VARCHAR(3) NOT NULL,
    MapCode VARCHAR(50) NOT NULL,
    MapName VARCHAR(200) NOT NULL
);

INSERT INTO @Seed(CompanyID,LocationID,MapCode,MapName)
SELECT DISTINCT D.CompanyID,D.LocationID,A.MapCode,A.MapName
FROM dbo.PIP_M_InspectionTypeDetail D
CROSS JOIN
(
    SELECT 'MOTOR_EXXON' MapCode,'Area Parkir Exxon' MapName
    UNION ALL SELECT 'MOTOR_TAMU','Tamu'
    UNION ALL SELECT 'MOTOR_STAFF','Staff Karyawan'
    UNION ALL SELECT 'MOTOR_TENANT','Tenant'
) A
WHERE D.InspectionTypeCode='SEC.MTR'
  AND D.IsActive=1
  AND ISNULL(LTRIM(RTRIM(D.InspectionTypeDetailCode)),'')<>''
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.PIP_M_InspectionMap M
      WHERE M.CompanyID=D.CompanyID
        AND M.LocationID=D.LocationID
        AND M.InspectionTypeCode='SEC.MTR'
        AND M.InspectionTypeDetailCode='ALL'
        AND M.MapCode=A.MapCode
  );

IF EXISTS (SELECT 1 FROM @Seed)
BEGIN
    BEGIN TRANSACTION;

    IF COLUMNPROPERTY(OBJECT_ID('dbo.PIP_M_InspectionMap'),'MapID','IsIdentity')=1
    BEGIN
        INSERT dbo.PIP_M_InspectionMap
        (
            CompanyID,LocationID,MapCode,MapName,ImagePath,
            ViewBoxX,ViewBoxY,ViewBoxWidth,ViewBoxHeight,MapVersion,
            InspectionTypeCode,InspectionTypeDetailCode,RequireAllPoints,
            IsCurrentVersion,IsActive,Description,EntryUser,UpdateUser
        )
        SELECT CompanyID,LocationID,MapCode,MapName,'',
               0,0,100,100,1,
               'SEC.MTR','ALL',0,
               1,1,'Motor inspection area shared by all active shifts; MapCode only.',
               'INSPEC-MIGRATION','INSPEC-MIGRATION'
        FROM @Seed;
    END
    ELSE
    BEGIN
        DECLARE @NextMapID BIGINT;
        SELECT @NextMapID=ISNULL(MAX(MapID),0)
        FROM dbo.PIP_M_InspectionMap WITH (UPDLOCK,HOLDLOCK);

        INSERT dbo.PIP_M_InspectionMap
        (
            MapID,CompanyID,LocationID,MapCode,MapName,ImagePath,
            ViewBoxX,ViewBoxY,ViewBoxWidth,ViewBoxHeight,MapVersion,
            InspectionTypeCode,InspectionTypeDetailCode,RequireAllPoints,
            IsCurrentVersion,IsActive,Description,EntryUser,UpdateUser
        )
        SELECT @NextMapID+SeedNo,CompanyID,LocationID,MapCode,MapName,'',
               0,0,100,100,1,
               'SEC.MTR','ALL',0,
               1,1,'Motor inspection area shared by all active shifts; MapCode only.',
               'INSPEC-MIGRATION','INSPEC-MIGRATION'
        FROM @Seed;
    END;

    COMMIT TRANSACTION;
END;
GO

SELECT M.CompanyID,M.LocationID,M.InspectionTypeCode,M.InspectionTypeDetailCode,
       M.MapID,M.MapCode,M.MapName,M.ImagePath,
       M.IsCurrentVersion,M.IsActive
FROM dbo.PIP_M_InspectionMap M
WHERE M.InspectionTypeCode='SEC.MTR'
  AND M.InspectionTypeDetailCode='ALL'
  AND M.MapCode IN ('MOTOR_EXXON','MOTOR_TAMU','MOTOR_STAFF','MOTOR_TENANT')
ORDER BY M.CompanyID,M.LocationID,M.MapCode;
GO
