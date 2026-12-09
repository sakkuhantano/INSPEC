/*
    INSPEC global inspection write-maintenance guard.
    SQL Server 2008 compatible.

    Run this script BEFORE deploying/running the guarded INSPEC stored-procedure scripts.
    The function fails closed: missing, deleted, duplicate, blank, or FALSE COMVAL blocks writes.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID('dbo.fnINSPEC_InspectionWritesEnabled','FN') IS NULL
    EXEC('CREATE FUNCTION dbo.fnINSPEC_InspectionWritesEnabled() RETURNS BIT AS BEGIN RETURN 0; END;');
GO

ALTER FUNCTION dbo.fnINSPEC_InspectionWritesEnabled()
RETURNS BIT
AS
BEGIN
    DECLARE @Enabled BIT;
    DECLARE @RowCount INT;
    DECLARE @Description VARCHAR(100);

    SET @Enabled=0;
    SET @RowCount=0;
    SET @Description='';

    SELECT @RowCount=COUNT(1)
    FROM dbo.SysWebCommonValue
    WHERE AppID='INSPEC'
      AND CommonGroup='Scheduler'
      AND ID='INSPECTION_SYNC_UPLOAD_ENABLED'
      AND IsDelete=0;

    IF @RowCount=1
    BEGIN
        SELECT @Description=LTRIM(RTRIM(ISNULL(Description,'')))
        FROM dbo.SysWebCommonValue
        WHERE AppID='INSPEC'
          AND CommonGroup='Scheduler'
          AND ID='INSPECTION_SYNC_UPLOAD_ENABLED'
          AND IsDelete=0;

        IF UPPER(ISNULL(@Description,''))='TRUE'
            SET @Enabled=1;
    END;

    RETURN @Enabled;
END;
GO
