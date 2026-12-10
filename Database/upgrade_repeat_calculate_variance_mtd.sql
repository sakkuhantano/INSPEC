/*
    INSPEC REPEAT calculation-mode database upgrade
    SQL Server 2008 compatible and safe to run more than once.

    Adds the persisted Calculate Variance & MTD flag and permits TIME child
    fields. Existing rows retain IsCalculateVarMtd=0.
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID('dbo.PIP_M_CheckListWOPM_ItemRepeat','U') IS NULL
BEGIN
    RAISERROR('PIP_M_CheckListWOPM_ItemRepeat does not exist. Run the REPEAT schema migration first.',16,1);
    RETURN;
END;

IF COL_LENGTH('dbo.PIP_M_CheckListWOPM_ItemRepeat','IsCalculateVarMtd') IS NULL
BEGIN
    ALTER TABLE dbo.PIP_M_CheckListWOPM_ItemRepeat
        ADD IsCalculateVarMtd BIT NOT NULL
            CONSTRAINT DF_PIP_M_ItemRepeat_IsCalculateVarMtd DEFAULT (0);
END;
GO

IF OBJECT_ID('dbo.PIP_M_CheckListWOPM_ItemRepeatField','U') IS NULL
BEGIN
    RAISERROR('PIP_M_CheckListWOPM_ItemRepeatField does not exist. Run the REPEAT schema migration first.',16,1);
    RETURN;
END;

IF EXISTS
(
    SELECT 1 FROM sys.check_constraints
    WHERE parent_object_id=OBJECT_ID('dbo.PIP_M_CheckListWOPM_ItemRepeatField')
      AND name='CK_PIP_M_ItemRepeatField_Type'
)
BEGIN
    ALTER TABLE dbo.PIP_M_CheckListWOPM_ItemRepeatField
        DROP CONSTRAINT CK_PIP_M_ItemRepeatField_Type;
END;

ALTER TABLE dbo.PIP_M_CheckListWOPM_ItemRepeatField
    ADD CONSTRAINT CK_PIP_M_ItemRepeatField_Type
    CHECK (FieldType IN ('NUMBER','RANGE','OPTION','TEXT','TIME'));
GO

/* Verification */
SELECT
    IsCalculateVarMtdColumnPresent =
        CASE WHEN COL_LENGTH('dbo.PIP_M_CheckListWOPM_ItemRepeat','IsCalculateVarMtd') IS NULL THEN 0 ELSE 1 END,
    AllowsTimeFieldType =
        CASE WHEN EXISTS
        (
            SELECT 1
            FROM sys.check_constraints
            WHERE parent_object_id=OBJECT_ID('dbo.PIP_M_CheckListWOPM_ItemRepeatField')
              AND name='CK_PIP_M_ItemRepeatField_Type'
              AND definition LIKE '%TIME%'
        ) THEN 1 ELSE 0 END;
GO
