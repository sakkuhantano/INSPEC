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
