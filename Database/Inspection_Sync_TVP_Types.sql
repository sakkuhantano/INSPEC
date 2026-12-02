/* TVP types required by the current INSPEC sync procedures.
   Existing types are left untouched; no transaction-table schema is changed. */
IF TYPE_ID(N'dbo.Type_N_Tbl_C5') IS NULL
    EXEC(N'CREATE TYPE [dbo].[Type_N_Tbl_C5] AS TABLE
    (
        [C1] NVARCHAR(MAX) NULL,
        [C2] NVARCHAR(MAX) NULL,
        [C3] NVARCHAR(MAX) NULL,
        [C4] NVARCHAR(MAX) NULL,
        [C5] NVARCHAR(MAX) NULL
    )');
GO

IF TYPE_ID(N'dbo.Type_N_Tbl_C13') IS NULL
    EXEC(N'CREATE TYPE [dbo].[Type_N_Tbl_C13] AS TABLE
    (
        [C1] NVARCHAR(MAX) NULL,
        [C2] NVARCHAR(MAX) NULL,
        [C3] NVARCHAR(MAX) NULL,
        [C4] NVARCHAR(MAX) NULL,
        [C5] NVARCHAR(MAX) NULL,
        [C6] NVARCHAR(MAX) NULL,
        [C7] NVARCHAR(MAX) NULL,
        [C8] NVARCHAR(MAX) NULL,
        [C9] NVARCHAR(MAX) NULL,
        [C10] NVARCHAR(MAX) NULL,
        [C11] NVARCHAR(MAX) NULL,
        [C12] NVARCHAR(MAX) NULL,
        [C13] NVARCHAR(MAX) NULL
    )');
GO
