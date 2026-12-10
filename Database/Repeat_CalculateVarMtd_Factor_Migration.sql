/* Add a multiplier for numeric REPEAT Variance / MTD calculations.
   Existing REPEAT items retain factor 1, so their results do not change.
   TIME calculations do not use this multiplier. SQL Server 2008 compatible. */
IF COL_LENGTH('dbo.PIP_M_CheckListWOPM_ItemRepeat','VarianceFactor') IS NULL
BEGIN
    ALTER TABLE dbo.PIP_M_CheckListWOPM_ItemRepeat
        ADD VarianceFactor DECIMAL(18,6) NOT NULL
            CONSTRAINT DF_PIP_M_CheckListWOPM_ItemRepeat_VarianceFactor DEFAULT (1) WITH VALUES;
END;
GO

UPDATE dbo.PIP_M_CheckListWOPM_ItemRepeat
SET VarianceFactor=1
WHERE VarianceFactor IS NULL OR VarianceFactor<=0;
GO

IF NOT EXISTS
(
    SELECT 1
    FROM sys.check_constraints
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
