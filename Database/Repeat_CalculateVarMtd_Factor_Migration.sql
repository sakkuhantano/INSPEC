/* Adds explicit calculation flag to native REPEAT configuration.
   Existing REPEAT items remain recording-only (0). SQL Server 2008 compatible. */
IF COL_LENGTH('dbo.PIP_M_CheckListWOPM_ItemRepeat','IsCalculateVarMtd') IS NULL
BEGIN
    ALTER TABLE dbo.PIP_M_CheckListWOPM_ItemRepeat
        ADD IsCalculateVarMtd BIT NOT NULL
            CONSTRAINT DF_PIP_M_CheckListWOPM_ItemRepeat_IsCalculateVarMtd DEFAULT (0) WITH VALUES;
END;
GO

/* All configured REPEAT child fields are mandatory; Unit remains optional. */
UPDATE dbo.PIP_M_CheckListWOPM_ItemRepeatField
SET IsRequired=1
WHERE IsRequired=0;
GO

GO
/* Per-REPEAT multiplier for numeric Calculate Variance & MTD.
   Existing records default to 1 (no behavior change). TIME calculations always use 1. */
IF COL_LENGTH('dbo.PIP_M_CheckListWOPM_ItemRepeat','VarianceFactor') IS NULL
BEGIN
    ALTER TABLE dbo.PIP_M_CheckListWOPM_ItemRepeat
        ADD VarianceFactor DECIMAL(18,6) NOT NULL
            CONSTRAINT DF_PIP_M_CheckListWOPM_ItemRepeat_VarianceFactor DEFAULT (1) WITH VALUES;
END;
GO

IF EXISTS
(
    SELECT 1 FROM dbo.PIP_M_CheckListWOPM_ItemRepeat
    WHERE VarianceFactor IS NULL OR VarianceFactor<=0
)
BEGIN
    UPDATE dbo.PIP_M_CheckListWOPM_ItemRepeat
    SET VarianceFactor=1
    WHERE VarianceFactor IS NULL OR VarianceFactor<=0;
END;
GO

IF NOT EXISTS
(
    SELECT 1 FROM sys.check_constraints
    WHERE name='CK_PIP_M_CheckListWOPM_ItemRepeat_VarianceFactor'
      AND parent_object_id=OBJECT_ID('dbo.PIP_M_CheckListWOPM_ItemRepeat')
)
BEGIN
    ALTER TABLE dbo.PIP_M_CheckListWOPM_ItemRepeat
        ADD CONSTRAINT CK_PIP_M_CheckListWOPM_ItemRepeat_VarianceFactor
        CHECK (VarianceFactor>0);
END;
GO

SELECT IDItem,IsCalculateVarMtd,VarianceFactor
FROM dbo.PIP_M_CheckListWOPM_ItemRepeat
ORDER BY IDItem;
