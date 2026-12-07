/*
  SEC.MTR master setup:
    - Four InspectionTypeDetail rows represent the four Motor areas.
    - ScheduleTime on EACH area is shared: 06:00;14:00;22:00.
    - Four InspectionMap rows remain one-per-area (not one-per-shift).
    - MapCode and InspectionTypeDetailCode intentionally use the same code.
  SQL Server 2008 compatible and safe to rerun.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

DECLARE @Area TABLE
(
    SortOrder INT NOT NULL PRIMARY KEY,
    DetailCode VARCHAR(20) NOT NULL,
    DetailName VARCHAR(100) NOT NULL,
    MapName VARCHAR(200) NOT NULL
);
INSERT INTO @Area(SortOrder,DetailCode,DetailName,MapName) VALUES
(1,'MOTOR_TENANT','Area Tenant','Area Tenant'),
(2,'MOTOR_EXXON','Area Exxon','Area Exxon'),
(3,'MOTOR_TAMU','Area Tamu','Area Tamu'),
(4,'MOTOR_STAFF','Area Parkir Karyawan','Area Parkir Karyawan');

DECLARE @Locations TABLE
(
    CompanyID VARCHAR(10) NOT NULL,
    LocationID VARCHAR(3) NOT NULL,
    PRIMARY KEY(CompanyID,LocationID)
);

INSERT INTO @Locations(CompanyID,LocationID)
SELECT L.CompanyID,L.LocationID
FROM
(
    SELECT CompanyID,LocationID FROM dbo.PIP_M_InspectionTypeDetail WHERE InspectionTypeCode='SEC.MTR'
    UNION
    SELECT CompanyID,LocationID FROM dbo.PIP_M_InspectionMap WHERE InspectionTypeCode='SEC.MTR'
) L
WHERE ISNULL(L.CompanyID,'')<>'' AND ISNULL(L.LocationID,'')<>'';

IF NOT EXISTS (SELECT 1 FROM @Locations)
BEGIN
    RAISERROR('No company/location configuration was found for SEC.MTR. No Motor master rows were changed.',16,1);
    RETURN;
END;

BEGIN TRANSACTION;

UPDATE D
SET IsActive=0,UpdateUser='INSPEC-MIGRATION',UpdateDate=GETDATE()
FROM dbo.PIP_M_InspectionTypeDetail D
WHERE D.InspectionTypeCode='SEC.MTR'
  AND EXISTS (SELECT 1 FROM @Locations L WHERE L.CompanyID=D.CompanyID AND L.LocationID=D.LocationID)
  AND NOT EXISTS (SELECT 1 FROM @Area A WHERE A.DetailCode=D.InspectionTypeDetailCode);

UPDATE D
SET InspectionTypeDetailName=A.DetailName,
    ScheduleTime='06:00;14:00;22:00',
    IsTenantInspection=0,
    IsActive=1,
    UpdateUser='INSPEC-MIGRATION',
    UpdateDate=GETDATE()
FROM dbo.PIP_M_InspectionTypeDetail D
INNER JOIN @Area A ON A.DetailCode=D.InspectionTypeDetailCode
INNER JOIN @Locations L ON L.CompanyID=D.CompanyID AND L.LocationID=D.LocationID
WHERE D.InspectionTypeCode='SEC.MTR';

DECLARE @NextDetailID INT;
SELECT @NextDetailID=ISNULL(MAX(ID),0)
FROM dbo.PIP_M_InspectionTypeDetail WITH (TABLOCKX,HOLDLOCK);

;WITH MissingDetails AS
(
    SELECT L.CompanyID,L.LocationID,A.DetailCode,A.DetailName,
           ROW_NUMBER() OVER(ORDER BY L.CompanyID,L.LocationID,A.SortOrder) AS RowNo
    FROM @Locations L CROSS JOIN @Area A
    WHERE NOT EXISTS
    (
        SELECT 1 FROM dbo.PIP_M_InspectionTypeDetail D
        WHERE D.InspectionTypeCode='SEC.MTR'
          AND D.CompanyID=L.CompanyID AND D.LocationID=L.LocationID
          AND D.InspectionTypeDetailCode=A.DetailCode
    )
)
INSERT dbo.PIP_M_InspectionTypeDetail
(
    InspectionTypeCode,InspectionTypeDetailCode,InspectionTypeDetailName,
    ScheduleTime,IsTenantInspection,IsActive,EntryUser,EntryDate,
    UpdateUser,UpdateDate,CompanyID,LocationID,ID
)
SELECT 'SEC.MTR',DetailCode,DetailName,'06:00;14:00;22:00',0,1,
       'INSPEC-MIGRATION',GETDATE(),'INSPEC-MIGRATION',GETDATE(),
       CompanyID,LocationID,@NextDetailID+RowNo
FROM MissingDetails;

UPDATE M
SET InspectionTypeDetailCode=A.DetailCode,
    MapName=A.MapName,
    Description='Motor area map; MapCode and InspectionTypeDetailCode identify the same area.'
FROM dbo.PIP_M_InspectionMap M
INNER JOIN @Area A ON A.DetailCode=M.MapCode
INNER JOIN @Locations L ON L.CompanyID=M.CompanyID AND L.LocationID=M.LocationID
WHERE M.InspectionTypeCode='SEC.MTR';

DECLARE @MapSeed TABLE
(
    SeedNo INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CompanyID VARCHAR(10) NOT NULL,
    LocationID VARCHAR(3) NOT NULL,
    MapCode VARCHAR(50) NOT NULL,
    MapName VARCHAR(200) NOT NULL
);
INSERT INTO @MapSeed(CompanyID,LocationID,MapCode,MapName)
SELECT L.CompanyID,L.LocationID,A.DetailCode,A.MapName
FROM @Locations L CROSS JOIN @Area A
WHERE NOT EXISTS
(
    SELECT 1 FROM dbo.PIP_M_InspectionMap M
    WHERE M.CompanyID=L.CompanyID AND M.LocationID=L.LocationID
      AND M.InspectionTypeCode='SEC.MTR'
      AND M.InspectionTypeDetailCode=A.DetailCode
      AND M.MapCode=A.DetailCode
      AND M.IsCurrentVersion=1 AND M.IsActive=1
);

IF EXISTS (SELECT 1 FROM @MapSeed)
BEGIN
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
               0,0,100,100,1,'SEC.MTR',MapCode,0,1,1,
               'Motor area map; MapCode and InspectionTypeDetailCode identify the same area.',
               'INSPEC-MIGRATION','INSPEC-MIGRATION'
        FROM @MapSeed;
    END
    ELSE
    BEGIN
        DECLARE @NextMapID BIGINT;
        SELECT @NextMapID=ISNULL(MAX(MapID),0)
        FROM dbo.PIP_M_InspectionMap WITH (TABLOCKX,HOLDLOCK);
        INSERT dbo.PIP_M_InspectionMap
        (
            MapID,CompanyID,LocationID,MapCode,MapName,ImagePath,
            ViewBoxX,ViewBoxY,ViewBoxWidth,ViewBoxHeight,MapVersion,
            InspectionTypeCode,InspectionTypeDetailCode,RequireAllPoints,
            IsCurrentVersion,IsActive,Description,EntryUser,UpdateUser
        )
        SELECT @NextMapID+SeedNo,CompanyID,LocationID,MapCode,MapName,'',
               0,0,100,100,1,'SEC.MTR',MapCode,0,1,1,
               'Motor area map; MapCode and InspectionTypeDetailCode identify the same area.',
               'INSPEC-MIGRATION','INSPEC-MIGRATION'
        FROM @MapSeed;
    END;
END;

COMMIT TRANSACTION;
GO

SELECT D.CompanyID,D.LocationID,D.InspectionTypeCode,
       D.InspectionTypeDetailCode,D.InspectionTypeDetailName,D.ScheduleTime,
       D.IsTenantInspection,D.IsActive
FROM dbo.PIP_M_InspectionTypeDetail D
WHERE D.InspectionTypeCode='SEC.MTR'
  AND D.InspectionTypeDetailCode IN ('MOTOR_TENANT','MOTOR_EXXON','MOTOR_TAMU','MOTOR_STAFF')
ORDER BY D.CompanyID,D.LocationID,
         CASE D.InspectionTypeDetailCode
           WHEN 'MOTOR_TENANT' THEN 1 WHEN 'MOTOR_EXXON' THEN 2
           WHEN 'MOTOR_TAMU' THEN 3 WHEN 'MOTOR_STAFF' THEN 4 ELSE 99 END;

SELECT M.CompanyID,M.LocationID,M.InspectionTypeCode,
       M.InspectionTypeDetailCode,M.MapID,M.MapCode,M.MapName,
       M.IsCurrentVersion,M.IsActive
FROM dbo.PIP_M_InspectionMap M
WHERE M.InspectionTypeCode='SEC.MTR'
  AND M.InspectionTypeDetailCode IN ('MOTOR_TENANT','MOTOR_EXXON','MOTOR_TAMU','MOTOR_STAFF')
  AND M.MapCode IN ('MOTOR_TENANT','MOTOR_EXXON','MOTOR_TAMU','MOTOR_STAFF')
ORDER BY M.CompanyID,M.LocationID,
         CASE M.MapCode
           WHEN 'MOTOR_TENANT' THEN 1 WHEN 'MOTOR_EXXON' THEN 2
           WHEN 'MOTOR_TAMU' THEN 3 WHEN 'MOTOR_STAFF' THEN 4 ELSE 99 END;
GO
