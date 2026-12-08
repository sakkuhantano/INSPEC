/*
    Meter Reading photo metadata migration
    - Preserve existing physical file names by appending the legacy FileType extension.
    - Remove Alias and FileType; FileName will contain one or two complete file names.
    - New dual-photo names are generated server-side and fit in VARCHAR(100):
      BEFORE_<32-char-guid>.jpg;AFTER_<32-char-guid>.jpg (86 characters).
    Run after deploying the updated application and stored procedure.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Tables TABLE (TableName SYSNAME);
    INSERT INTO @Tables(TableName)
    VALUES ('UTL_T_ELC_Consumption'), ('UTL_T_WTR_Consumption'), ('UTL_T_GAS_Consumption');

    DECLARE @TableName SYSNAME, @ObjectId INT, @Sql NVARCHAR(MAX), @MaxLength SMALLINT, @TypeName SYSNAME;
    DECLARE table_cursor CURSOR LOCAL FAST_FORWARD FOR SELECT TableName FROM @Tables;
    OPEN table_cursor;
    FETCH NEXT FROM table_cursor INTO @TableName;

    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @ObjectId = OBJECT_ID('dbo.' + QUOTENAME(@TableName));
        IF @ObjectId IS NULL
        BEGIN
            RAISERROR('Required meter consumption table dbo.%s was not found.', 16, 1, @TableName);
        END;

        SELECT @MaxLength = c.max_length, @TypeName = TYPE_NAME(c.user_type_id)
        FROM sys.columns c
        WHERE c.object_id = @ObjectId AND c.name = 'FileName';

        IF @MaxLength IS NULL
        BEGIN
            RAISERROR('Column FileName is missing from dbo.%s.', 16, 1, @TableName);
        END;

        IF (@TypeName = 'varchar' AND @MaxLength <> -1 AND @MaxLength < 86)
           OR (@TypeName = 'nvarchar' AND @MaxLength <> -1 AND @MaxLength < 172)
        BEGIN
            RAISERROR('dbo.%s.FileName is too short for two complete photo names; widen it to at least VARCHAR(100).', 16, 1, @TableName);
        END;

        IF COL_LENGTH('dbo.' + @TableName, 'FileType') IS NOT NULL
        BEGIN
            SET @Sql = N'
                UPDATE dbo.' + QUOTENAME(@TableName) + N'
                SET [FileName] = RTRIM([FileName]) +
                    CASE WHEN LEFT(LTRIM(RTRIM(FileType)), 1) = ''.''
                         THEN LTRIM(RTRIM(FileType))
                         ELSE ''.'' + LTRIM(RTRIM(FileType)) END
                WHERE ISNULL(LTRIM(RTRIM([FileName])), '''') <> ''''
                  AND ISNULL(LTRIM(RTRIM(FileType)), '''') <> ''''
                  AND CHARINDEX(''.'', [FileName]) = 0;';
            EXEC sp_executesql @Sql;
        END;

        /* Stop if a persisted SQL module has a tracked direct dependency on either
           legacy column. Dynamic SQL and external applications must also be audited. */
        IF EXISTS
        (
            SELECT 1
            FROM sys.sql_expression_dependencies d
            INNER JOIN sys.columns c
                ON c.object_id = d.referenced_id
               AND c.column_id = d.referenced_minor_id
            WHERE d.referenced_id = @ObjectId
              AND c.name IN ('Alias', 'FileType')
        )
        BEGIN
            RAISERROR('SQL module dependency on Alias/FileType exists for dbo.%s. Review dependencies before dropping columns.', 16, 1, @TableName);
        END;

        IF COL_LENGTH('dbo.' + @TableName, 'Alias') IS NOT NULL
           AND COL_LENGTH('dbo.' + @TableName, 'FileType') IS NOT NULL
        BEGIN
            SET @Sql = N'ALTER TABLE dbo.' + QUOTENAME(@TableName) + N' DROP COLUMN Alias, FileType;';
            EXEC sp_executesql @Sql;
        END
        ELSE IF COL_LENGTH('dbo.' + @TableName, 'Alias') IS NOT NULL
        BEGIN
            SET @Sql = N'ALTER TABLE dbo.' + QUOTENAME(@TableName) + N' DROP COLUMN Alias;';
            EXEC sp_executesql @Sql;
        END
        ELSE IF COL_LENGTH('dbo.' + @TableName, 'FileType') IS NOT NULL
        BEGIN
            SET @Sql = N'ALTER TABLE dbo.' + QUOTENAME(@TableName) + N' DROP COLUMN FileType;';
            EXEC sp_executesql @Sql;
        END;

        FETCH NEXT FROM table_cursor INTO @TableName;
    END;

    CLOSE table_cursor;
    DEALLOCATE table_cursor;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF CURSOR_STATUS('local', 'table_cursor') >= 0
    BEGIN
        CLOSE table_cursor;
        DEALLOCATE table_cursor;
    END;
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    DECLARE @ErrorMessage NVARCHAR(4000), @ErrorSeverity INT, @ErrorState INT;
    SELECT @ErrorMessage = ERROR_MESSAGE(), @ErrorSeverity = ERROR_SEVERITY(), @ErrorState = ERROR_STATE();
    RAISERROR(@ErrorMessage, @ErrorSeverity, @ErrorState);
END CATCH;
