/*
  INSPEC: expand inspection result Value to 1000 characters.
  Run once on the INSPEC database before deploying the application patch.
  Preserve the existing VARCHAR/NVARCHAR family and nullability.
*/
IF COL_LENGTH(N'dbo.PIP_T_InspectionResult', N'Value') IS NOT NULL
BEGIN
    DECLARE @TypeName sysname, @Nullable bit, @Sql nvarchar(1000), @TargetType nvarchar(30);
    SELECT @TypeName = T.name, @Nullable = C.is_nullable
    FROM sys.columns C
    JOIN sys.types T ON T.user_type_id = C.user_type_id
    WHERE C.object_id = OBJECT_ID(N'dbo.PIP_T_InspectionResult')
      AND C.name = N'Value';

    IF @TypeName IN (N'varchar', N'nvarchar')
    BEGIN
        IF (@TypeName = N'varchar' AND COL_LENGTH(N'dbo.PIP_T_InspectionResult', N'Value') < 1000)
           OR (@TypeName = N'nvarchar' AND COL_LENGTH(N'dbo.PIP_T_InspectionResult', N'Value') < 2000)
        BEGIN
            SET @TargetType = @TypeName + N'(1000)';
            SET @Sql = N'ALTER TABLE dbo.PIP_T_InspectionResult ALTER COLUMN Value ' +
                       @TargetType + CASE WHEN @Nullable = 1 THEN N' NULL' ELSE N' NOT NULL' END + N';';
            EXEC sp_executesql @Sql;
        END
    END
    ELSE
        RAISERROR('PIP_T_InspectionResult.Value is not VARCHAR/NVARCHAR. Review its type before altering.', 16, 1);
END
ELSE
    RAISERROR('dbo.PIP_T_InspectionResult.Value was not found.', 16, 1);
GO
