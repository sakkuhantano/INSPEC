/* Add a multiplier and optional label for a separate numeric REPEAT derived value.
   VAR and MTD remain the unmultiplied Start/Stop difference and monthly sum.
   Existing REPEAT items retain factor 1 and an empty optional label. SQL Server 2008 compatible. */
IF COL_LENGTH('dbo.PIP_M_CheckListWOPM_ItemRepeat','VarianceFactor') IS NULL
BEGIN
    ALTER TABLE dbo.PIP_M_CheckListWOPM_ItemRepeat
        ADD VarianceFactor DECIMAL(18,6) NOT NULL
            CONSTRAINT DF_PIP_M_CheckListWOPM_ItemRepeat_VarianceFactor DEFAULT (1) WITH VALUES;
END;
GO

IF COL_LENGTH('dbo.PIP_M_CheckListWOPM_ItemRepeat','VarianceFactorLabel') IS NULL
BEGIN
    ALTER TABLE dbo.PIP_M_CheckListWOPM_ItemRepeat
        ADD VarianceFactorLabel NVARCHAR(100) NULL;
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

SELECT IDItem,IsCalculateVarMtd,VarianceFactor,VarianceFactorLabel
FROM dbo.PIP_M_CheckListWOPM_ItemRepeat
ORDER BY IDItem;
