/* ============================================================================
   INSPEC - REFRESH INSPECTION MASTER DATA FROM MULIA TO MULIATEST6
   SQL Server 2008+ compatible.

   PURPOSE
     1. Validate references and source/target schema compatibility.
     2. Delete existing inspection master data in MULIATEST6 only.
     3. Re-insert the corresponding master rows from MULIA, preserving source
        primary-key values (including explicit identity values where needed).

   PRESERVED
     - PIP_M_Section (organizational section master)
     - COMVAL / SysWebCommonValue
     - Company, Location, Employee, and other organizational masters
     - ALL PIP_T_* inspection transaction tables
     - MULIA is read-only in this script.

   IMPORTANT
     - Preview by default: set @Execute=1 only after reviewing the output.
     - A referencing FK is a blocker ONLY when actual target rows currently
       match rows in the selected master table. Empty child tables are ignored.
     - Target-only helper PIP_M_InspectionCopyMasterMap is cleared if present.
     - GroupEquipment + GroupEquipment_Model are optional. If their schema is
       incompatible (legacy target shape), both are cleared but skipped during
       source insertion, with a warning in the output.
     - Safe varchar/nvarchar or length differences are assessed using actual
       source values. Any truncation/loss or unsafe NULL conversion blocks the
       refresh before DELETE; target DEFAULTs are applied to source NULLs only
       when the target column is NOT NULL.
     - Deletion and insertion run in ONE transaction. Any failure rolls back
       both operations, so the target is not left half-refreshed.
   ============================================================================ */

USE [MULIATEST6];
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;

/* Allow safe reruns in the same SSMS session after a preview/abort. */
IF OBJECT_ID('tempdb..#MasterCandidates') IS NOT NULL DROP TABLE #MasterCandidates;
IF OBJECT_ID('tempdb..#ManagedMasters') IS NOT NULL DROP TABLE #ManagedMasters;
IF OBJECT_ID('tempdb..#PreflightErrors') IS NOT NULL DROP TABLE #PreflightErrors;
IF OBJECT_ID('tempdb..#ColumnIssues') IS NOT NULL DROP TABLE #ColumnIssues;
IF OBJECT_ID('tempdb..#FKBlockers') IS NOT NULL DROP TABLE #FKBlockers;
IF OBJECT_ID('tempdb..#ExternalFKProblems') IS NOT NULL DROP TABLE #ExternalFKProblems;
IF OBJECT_ID('tempdb..#DeletePlan') IS NOT NULL DROP TABLE #DeletePlan;
IF OBJECT_ID('tempdb..#InsertPlan') IS NOT NULL DROP TABLE #InsertPlan;
IF OBJECT_ID('tempdb..#MasterPreview') IS NOT NULL DROP TABLE #MasterPreview;

DECLARE @Execute BIT;
SET @Execute = 0; -- 0 = PREVIEW ONLY; 1 = DELETE + RE-INSERT FROM MULIA

IF DB_NAME() <> 'MULIATEST6'
BEGIN
    RAISERROR('This script must be executed in database MULIATEST6.',16,1);
    RETURN;
END;

IF DB_ID('MULIA') IS NULL OR DB_ID('MULIATEST6') IS NULL
BEGIN
    RAISERROR('MULIA or MULIATEST6 is not accessible on this SQL Server instance.',16,1);
    RETURN;
END;

IF OBJECT_ID('MULIA.dbo.PIP_T_Inspection','U') IS NULL
BEGIN
    RAISERROR('Source database MULIA does not contain dbo.PIP_T_Inspection. No action taken.',16,1);
    RETURN;
END;

CREATE TABLE #MasterCandidates
(
    SortOrder INT NOT NULL,
    TableName SYSNAME NOT NULL PRIMARY KEY,
    IsOptionalGroupEquipment BIT NOT NULL DEFAULT(0)
);
INSERT INTO #MasterCandidates(SortOrder,TableName,IsOptionalGroupEquipment) VALUES
(10,'PIP_M_CheckListWOPM_ItemRepeatField',0),
(20,'PIP_M_CheckListWOPM_ItemRepeat',0),
(30,'PIP_M_CheckListWOPM_ItemGroup',0),
(40,'PIP_M_CheckListWOPM_Item',0),
(50,'PIP_M_CheckListWOPM_SubSection',0),
(60,'PIP_M_CheckListWOPM_Section',0),
(70,'PIP_M_CheckListWOPM_Version',0),
(80,'PIP_M_CheckListWOPM',0),
(90,'PIP_M_GroupEquipment_Model',1),
(100,'PIP_M_GroupEquipment',1),
(110,'PIP_M_InspectionPoint',0),
(120,'PIP_M_InspectionMap',0),
(130,'PIP_M_InspectionMapGroup',0),
(140,'PIP_M_InspectionTypeDetail',0),
(150,'PIP_M_InspectionType',0);

/* Tables to clear, and the subset that can safely be copied from MULIA. */
CREATE TABLE #ManagedMasters
(
    SortOrder INT NOT NULL,
    TableName SYSNAME NOT NULL PRIMARY KEY,
    CopyFromSource BIT NOT NULL
);
CREATE TABLE #PreflightErrors
(
    TableName SYSNAME NULL,
    Problem NVARCHAR(300) NOT NULL,
    ColumnName SYSNAME NULL
);

DECLARE @T SYSNAME, @Sort INT, @Optional BIT;
DECLARE @SrcExists BIT, @TgtExists BIT;
DECLARE CandidateCursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT SortOrder,TableName,IsOptionalGroupEquipment
    FROM #MasterCandidates ORDER BY SortOrder;
OPEN CandidateCursor;
FETCH NEXT FROM CandidateCursor INTO @Sort,@T,@Optional;
WHILE @@FETCH_STATUS=0
BEGIN
    SET @SrcExists=CASE WHEN OBJECT_ID(N'MULIA.dbo.'+@T,N'U') IS NULL THEN 0 ELSE 1 END;
    SET @TgtExists=CASE WHEN OBJECT_ID(N'MULIATEST6.dbo.'+@T,N'U') IS NULL THEN 0 ELSE 1 END;

    IF @Optional=1
    BEGIN
        /* Optional lookup tables may differ between deployed schema versions. */
        IF @TgtExists=1
            INSERT INTO #ManagedMasters(SortOrder,TableName,CopyFromSource)
            VALUES(@Sort,@T,CASE WHEN @SrcExists=1 THEN 1 ELSE 0 END);
        IF @SrcExists<>@TgtExists
            INSERT INTO #PreflightErrors(TableName,Problem,ColumnName)
            VALUES(@T,N'OPTIONAL GROUP-EQUIPMENT TABLE EXISTS IN ONLY ONE DATABASE; TARGET WILL BE CLEARED IF PRESENT, SOURCE INSERT SKIPPED',NULL);
    END
    ELSE
    BEGIN
        IF @SrcExists=1 AND @TgtExists=1
            INSERT INTO #ManagedMasters(SortOrder,TableName,CopyFromSource)
            VALUES(@Sort,@T,1);
        ELSE IF @SrcExists=0 AND @TgtExists=0
            INSERT INTO #PreflightErrors(TableName,Problem,ColumnName)
            VALUES(@T,N'TABLE ABSENT IN BOTH DATABASES; SKIPPED',NULL);
        ELSE
            INSERT INTO #PreflightErrors(TableName,Problem,ColumnName)
            VALUES(@T,N'TABLE EXISTS IN ONLY ONE DATABASE; REFRESH CANNOT PROCEED SAFELY',NULL);
    END;

    FETCH NEXT FROM CandidateCursor INTO @Sort,@T,@Optional;
END;
CLOSE CandidateCursor;
DEALLOCATE CandidateCursor;

/* If either optional GroupEquipment table is absent on one side, treat the
   pair as one optional unit and do not copy only half of the relationship. */
IF EXISTS
(
    SELECT 1 FROM #PreflightErrors
    WHERE TableName IN ('PIP_M_GroupEquipment','PIP_M_GroupEquipment_Model')
      AND Problem LIKE 'OPTIONAL GROUP-EQUIPMENT%'
)
    UPDATE #ManagedMasters
       SET CopyFromSource=0
     WHERE TableName IN ('PIP_M_GroupEquipment','PIP_M_GroupEquipment_Model');

/* Clear the old V7/V8 source-to-target mapping helper, but never copy it. */
IF OBJECT_ID('dbo.PIP_M_InspectionCopyMasterMap','U') IS NOT NULL
    INSERT INTO #ManagedMasters(SortOrder,TableName,CopyFromSource)
    VALUES(0,'PIP_M_InspectionCopyMasterMap',0);

/* Find missing/incompatible columns before any target data is touched.
   String type/length differences are validated against ACTUAL source values,
   rather than rejected from metadata alone. Nullable source columns may feed
   NOT NULL target columns only when no NULL rows exist, or when the target
   has a DEFAULT that can be applied to NULL source values during INSERT. */
CREATE TABLE #ColumnIssues
(
    TableName SYSNAME NOT NULL,
    Problem NVARCHAR(300) NOT NULL,
    ColumnName SYSNAME NULL
);

/* Any source column that has no target counterpart is not silently discarded. */
INSERT INTO #ColumnIssues(TableName,Problem,ColumnName)
SELECT M.TableName,N'SOURCE COLUMN IS MISSING IN TARGET',SC.name
FROM #ManagedMasters M
INNER JOIN MULIA.sys.columns SC
    ON SC.object_id=OBJECT_ID(N'MULIA.dbo.'+M.TableName)
LEFT JOIN MULIATEST6.sys.columns TC
    ON TC.object_id=OBJECT_ID(N'MULIATEST6.dbo.'+M.TableName)
   AND TC.name=SC.name
WHERE M.CopyFromSource=1
  AND SC.is_computed=0 AND SC.system_type_id<>189
  AND TC.column_id IS NULL;

/* A required target-only column must have a DEFAULT (or be identity/computed). */
INSERT INTO #ColumnIssues(TableName,Problem,ColumnName)
SELECT M.TableName,N'TARGET REQUIRED COLUMN HAS NO SOURCE VALUE OR DEFAULT',TC.name
FROM #ManagedMasters M
INNER JOIN MULIATEST6.sys.columns TC
    ON TC.object_id=OBJECT_ID(N'MULIATEST6.dbo.'+M.TableName)
LEFT JOIN MULIA.sys.columns SC
    ON SC.object_id=OBJECT_ID(N'MULIA.dbo.'+M.TableName)
   AND SC.name=TC.name
WHERE M.CopyFromSource=1
  AND TC.is_computed=0 AND TC.system_type_id<>189
  AND TC.is_identity=0 AND TC.is_nullable=0
  AND SC.column_id IS NULL
  AND NOT EXISTS
      (SELECT 1 FROM MULIATEST6.sys.default_constraints DC
       WHERE DC.parent_object_id=TC.object_id
         AND DC.parent_column_id=TC.column_id);

INSERT INTO #ColumnIssues(TableName,Problem,ColumnName)
SELECT M.TableName,N'TARGET IDENTITY COLUMN IS MISSING IN SOURCE; PRESERVING SOURCE KEYS IS IMPOSSIBLE',TC.name
FROM #ManagedMasters M
INNER JOIN MULIATEST6.sys.columns TC
    ON TC.object_id=OBJECT_ID(N'MULIATEST6.dbo.'+M.TableName)
LEFT JOIN MULIA.sys.columns SC
    ON SC.object_id=OBJECT_ID(N'MULIA.dbo.'+M.TableName)
   AND SC.name=TC.name
WHERE M.CopyFromSource=1
  AND TC.is_identity=1 AND SC.column_id IS NULL;

/* Non-string type changes are not inferred or silently coerced. Character
   family conversions (varchar/nvarchar) are handled by the value checks below. */
INSERT INTO #ColumnIssues(TableName,Problem,ColumnName)
SELECT M.TableName,N'UNSUPPORTED SOURCE/TARGET DATA TYPE CONVERSION',SC.name
FROM #ManagedMasters M
INNER JOIN MULIA.sys.columns SC
    ON SC.object_id=OBJECT_ID(N'MULIA.dbo.'+M.TableName)
INNER JOIN MULIATEST6.sys.columns TC
    ON TC.object_id=OBJECT_ID(N'MULIATEST6.dbo.'+M.TableName)
   AND TC.name=SC.name
WHERE M.CopyFromSource=1
  AND SC.is_computed=0 AND SC.system_type_id<>189
  AND TC.is_computed=0 AND TC.system_type_id<>189
  AND SC.system_type_id<>TC.system_type_id
  AND NOT (SC.system_type_id IN (167,231) AND TC.system_type_id IN (167,231));

/* Decimal precision/scale narrowing is also checked from metadata. */
INSERT INTO #ColumnIssues(TableName,Problem,ColumnName)
SELECT M.TableName,N'SOURCE DECIMAL PRECISION/SCALE DOES NOT FIT TARGET',SC.name
FROM #ManagedMasters M
INNER JOIN MULIA.sys.columns SC
    ON SC.object_id=OBJECT_ID(N'MULIA.dbo.'+M.TableName)
INNER JOIN MULIATEST6.sys.columns TC
    ON TC.object_id=OBJECT_ID(N'MULIATEST6.dbo.'+M.TableName)
   AND TC.name=SC.name
WHERE M.CopyFromSource=1
  AND SC.system_type_id IN (106,108)
  AND TC.system_type_id IN (106,108)
  AND (SC.scale>TC.scale OR (SC.precision-SC.scale)>(TC.precision-TC.scale));

/* Check actual string values for truncation or lossy Unicode -> varchar
   conversion. This catches long VARCHAR(MAX) codes and non-codepage chars. */
DECLARE @CheckTable SYSNAME,@CheckColumn SYSNAME,@TargetTypeSQL NVARCHAR(128),@DynSQL NVARCHAR(MAX);
DECLARE @TargetCollation SYSNAME,@TargetConversionExpr NVARCHAR(1000);
DECLARE @BadValueRows BIGINT,@SourceTypeID INT,@TargetTypeID INT;
DECLARE @TargetMaxLength SMALLINT,@TargetTypeName SYSNAME;
DECLARE StringValueCursor CURSOR LOCAL FAST_FORWARD FOR
SELECT M.TableName,SC.name,SC.system_type_id,TC.system_type_id,
       TC.max_length,TYPE_NAME(TC.system_type_id),TC.collation_name
FROM #ManagedMasters M
INNER JOIN MULIA.sys.columns SC
    ON SC.object_id=OBJECT_ID(N'MULIA.dbo.'+M.TableName)
INNER JOIN MULIATEST6.sys.columns TC
    ON TC.object_id=OBJECT_ID(N'MULIATEST6.dbo.'+M.TableName)
   AND TC.name=SC.name
WHERE M.CopyFromSource=1
  AND SC.is_computed=0 AND TC.is_computed=0
  AND SC.system_type_id IN (167,231)
  AND TC.system_type_id IN (167,231)
  AND (SC.system_type_id<>TC.system_type_id OR SC.max_length<>TC.max_length);
OPEN StringValueCursor;
FETCH NEXT FROM StringValueCursor
 INTO @CheckTable,@CheckColumn,@SourceTypeID,@TargetTypeID,@TargetMaxLength,@TargetTypeName,@TargetCollation;
WHILE @@FETCH_STATUS=0
BEGIN
    SET @TargetTypeSQL=@TargetTypeName+N'('+CASE
        WHEN @TargetMaxLength=-1 THEN N'max'
        WHEN @TargetTypeID=231 THEN CONVERT(NVARCHAR(20),@TargetMaxLength/2)
        ELSE CONVERT(NVARCHAR(20),@TargetMaxLength) END+N')';
    IF @TargetTypeID=167
        SET @TargetConversionExpr=N'CONVERT('+@TargetTypeSQL+N',CONVERT(NVARCHAR(MAX),S.'
             +QUOTENAME(@CheckColumn)+N') COLLATE '+@TargetCollation+N')';
    ELSE
        SET @TargetConversionExpr=N'CONVERT('+@TargetTypeSQL+N',S.'+QUOTENAME(@CheckColumn)+N')';

    SET @DynSQL=N'SELECT @N=COUNT_BIG(*) FROM MULIA.dbo.'+QUOTENAME(@CheckTable)+N' AS S '
       +N'WHERE S.'+QUOTENAME(@CheckColumn)+N' IS NOT NULL '
       +N'AND CONVERT(VARBINARY(MAX),CONVERT(NVARCHAR(MAX),S.'+QUOTENAME(@CheckColumn)+N')) '
       +N'<> CONVERT(VARBINARY(MAX),CONVERT(NVARCHAR(MAX),'+@TargetConversionExpr+N'));';
    SET @BadValueRows=0;
    EXEC sp_executesql @DynSQL,N'@N BIGINT OUTPUT',@N=@BadValueRows OUTPUT;
    IF @BadValueRows>0
        INSERT INTO #ColumnIssues(TableName,Problem,ColumnName)
        VALUES(@CheckTable,
               N'STRING CONVERSION WOULD TRUNCATE OR LOSE CHARACTERS IN '+CONVERT(NVARCHAR(30),@BadValueRows)+N' SOURCE ROW(S)',
               @CheckColumn);
    FETCH NEXT FROM StringValueCursor
     INTO @CheckTable,@CheckColumn,@SourceTypeID,@TargetTypeID,@TargetMaxLength,@TargetTypeName,@TargetCollation;
END;
CLOSE StringValueCursor;
DEALLOCATE StringValueCursor;

/* A source NULL cannot be inserted into a NOT NULL target without a DEFAULT.
   Where a target DEFAULT exists, the INSERT phase will apply it per NULL row. */
DECLARE NullValueCursor CURSOR LOCAL FAST_FORWARD FOR
SELECT M.TableName,SC.name
FROM #ManagedMasters M
INNER JOIN MULIA.sys.columns SC
    ON SC.object_id=OBJECT_ID(N'MULIA.dbo.'+M.TableName)
INNER JOIN MULIATEST6.sys.columns TC
    ON TC.object_id=OBJECT_ID(N'MULIATEST6.dbo.'+M.TableName)
   AND TC.name=SC.name
WHERE M.CopyFromSource=1
  AND SC.is_computed=0 AND TC.is_computed=0
  AND TC.is_nullable=0 AND SC.is_nullable=1
  AND NOT EXISTS
      (SELECT 1 FROM MULIATEST6.sys.default_constraints DC
       WHERE DC.parent_object_id=TC.object_id
         AND DC.parent_column_id=TC.column_id);
OPEN NullValueCursor;
FETCH NEXT FROM NullValueCursor INTO @CheckTable,@CheckColumn;
WHILE @@FETCH_STATUS=0
BEGIN
    SET @DynSQL=N'SELECT @N=COUNT_BIG(*) FROM MULIA.dbo.'+QUOTENAME(@CheckTable)+N' AS S '
       +N'WHERE S.'+QUOTENAME(@CheckColumn)+N' IS NULL;';
    SET @BadValueRows=0;
    EXEC sp_executesql @DynSQL,N'@N BIGINT OUTPUT',@N=@BadValueRows OUTPUT;
    IF @BadValueRows>0
        INSERT INTO #ColumnIssues(TableName,Problem,ColumnName)
        VALUES(@CheckTable,
               N'SOURCE HAS '+CONVERT(NVARCHAR(30),@BadValueRows)+N' NULL ROW(S) BUT TARGET COLUMN IS NOT NULL AND HAS NO DEFAULT',
               @CheckColumn);
    FETCH NEXT FROM NullValueCursor INTO @CheckTable,@CheckColumn;
END;
CLOSE NullValueCursor;
DEALLOCATE NullValueCursor;

/* The known legacy GroupEquipment schema is optional for Chief batching. */
IF EXISTS
(
    SELECT 1 FROM #ColumnIssues
    WHERE TableName IN ('PIP_M_GroupEquipment','PIP_M_GroupEquipment_Model')
)
BEGIN
    UPDATE #ManagedMasters
       SET CopyFromSource=0
     WHERE TableName IN ('PIP_M_GroupEquipment','PIP_M_GroupEquipment_Model');
    DELETE FROM #ColumnIssues
     WHERE TableName IN ('PIP_M_GroupEquipment','PIP_M_GroupEquipment_Model');
    INSERT INTO #PreflightErrors(TableName,Problem,ColumnName)
    VALUES(N'PIP_M_GroupEquipment / PIP_M_GroupEquipment_Model',
           N'OPTIONAL LOOKUP MASTERS WILL BE CLEARED BUT NOT RE-INSERTED BECAUSE SOURCE/TARGET SCHEMAS DIFFER',NULL);
END;

INSERT INTO #PreflightErrors(TableName,Problem,ColumnName)
SELECT TableName,Problem,ColumnName FROM #ColumnIssues;

/* Missing-in-both tables are informational; all other errors stop execution. */
SELECT TableName,Problem,ColumnName
FROM #PreflightErrors
ORDER BY TableName,Problem,ColumnName;

IF EXISTS
(
    SELECT 1 FROM #PreflightErrors
    WHERE Problem NOT IN ('TABLE ABSENT IN BOTH DATABASES; SKIPPED',
                          'OPTIONAL GROUP-EQUIPMENT TABLE EXISTS IN ONLY ONE DATABASE; TARGET WILL BE CLEARED IF PRESENT, SOURCE INSERT SKIPPED',
                          'OPTIONAL LOOKUP MASTERS WILL BE CLEARED BUT NOT RE-INSERTED BECAUSE SOURCE/TARGET SCHEMAS DIFFER')
)
BEGIN
    RAISERROR('PREFLIGHT FAILED: schema/table mismatch detected. No target data was changed.',16,1);
    RETURN;
END;

IF NOT EXISTS(SELECT 1 FROM #ManagedMasters WHERE CopyFromSource=1)
BEGIN
    RAISERROR('No compatible inspection master tables are available to copy from MULIA. No target data was changed.',16,1);
    RETURN;
END;

/* --------------------------------------------------------------------------
   FK CHECK 1: external target rows that currently reference a master to clear.
   Empty referencing tables and non-matching rows are intentionally ignored.
   -------------------------------------------------------------------------- */
DECLARE @ParentSchema SYSNAME,@ParentTable SYSNAME,@FKName SYSNAME;
DECLARE @RefSchema SYSNAME,@RefTable SYSNAME,@FKID INT;
DECLARE @JoinExpr NVARCHAR(MAX),@NullExpr NVARCHAR(MAX);
DECLARE @FKRows BIGINT;
CREATE TABLE #FKBlockers
(
    ReferencingTable SYSNAME,
    ForeignKeyName SYSNAME,
    ReferencedMasterTable SYSNAME,
    MatchingRows BIGINT
);

DECLARE BlockerCursor CURSOR LOCAL FAST_FORWARD FOR
SELECT PS.name,PT.name,FK.name,RS.name,RT.name,FK.object_id
FROM MULIATEST6.sys.foreign_keys FK
INNER JOIN MULIATEST6.sys.tables PT ON PT.object_id=FK.parent_object_id
INNER JOIN MULIATEST6.sys.schemas PS ON PS.schema_id=PT.schema_id
INNER JOIN MULIATEST6.sys.tables RT ON RT.object_id=FK.referenced_object_id
INNER JOIN MULIATEST6.sys.schemas RS ON RS.schema_id=RT.schema_id
INNER JOIN #ManagedMasters MM ON MM.TableName=RT.name
WHERE PS.name='dbo' AND RS.name='dbo'
  AND NOT EXISTS(SELECT 1 FROM #ManagedMasters X WHERE X.TableName=PT.name);
OPEN BlockerCursor;
FETCH NEXT FROM BlockerCursor INTO @ParentSchema,@ParentTable,@FKName,@RefSchema,@RefTable,@FKID;
WHILE @@FETCH_STATUS=0
BEGIN
    SET @JoinExpr=NULL;
    SELECT @JoinExpr=STUFF((
        SELECT N' AND C.'+QUOTENAME(PC.name)+N'=P.'+QUOTENAME(RC.name)
        FROM MULIATEST6.sys.foreign_key_columns FKC
        INNER JOIN MULIATEST6.sys.columns PC
          ON PC.object_id=FKC.parent_object_id AND PC.column_id=FKC.parent_column_id
        INNER JOIN MULIATEST6.sys.columns RC
          ON RC.object_id=FKC.referenced_object_id AND RC.column_id=FKC.referenced_column_id
        WHERE FKC.constraint_object_id=@FKID
        ORDER BY FKC.constraint_column_id
        FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,5,N'');

    IF @JoinExpr IS NOT NULL AND LEN(@JoinExpr)>0
    BEGIN
        SET @DynSQL=N'SELECT @N=COUNT_BIG(*) FROM '+QUOTENAME(@ParentSchema)+N'.'+QUOTENAME(@ParentTable)+N' C '
                   +N'INNER JOIN '+QUOTENAME(@RefSchema)+N'.'+QUOTENAME(@RefTable)+N' P ON '+@JoinExpr+N';';
        SET @FKRows=0;
        EXEC sp_executesql @DynSQL,N'@N BIGINT OUTPUT',@N=@FKRows OUTPUT;
        IF @FKRows>0
            INSERT INTO #FKBlockers(ReferencingTable,ForeignKeyName,ReferencedMasterTable,MatchingRows)
            VALUES(@ParentTable,@FKName,@RefTable,@FKRows);
    END;
    FETCH NEXT FROM BlockerCursor INTO @ParentSchema,@ParentTable,@FKName,@RefSchema,@RefTable,@FKID;
END;
CLOSE BlockerCursor;
DEALLOCATE BlockerCursor;

IF EXISTS(SELECT 1 FROM #FKBlockers)
BEGIN
    SELECT ReferencingTable,ForeignKeyName,ReferencedMasterTable,MatchingRows
    FROM #FKBlockers ORDER BY ReferencedMasterTable,ReferencingTable;
    RAISERROR('ABORTED: actual rows outside the selected master set still reference inspection masters. No data was changed. Empty FK child tables are ignored.',16,1);
    RETURN;
END;

/* --------------------------------------------------------------------------
   FK CHECK 2: source master rows must be compatible with preserved target-only
   parents (e.g. PIP_M_Section / organization masters). Do not copy PIP_M_Section.
   -------------------------------------------------------------------------- */
CREATE TABLE #ExternalFKProblems
(
    SourceTable SYSNAME,
    ForeignKeyName SYSNAME,
    ReferencedTargetTable SYSNAME,
    MissingReferences BIGINT
);

DECLARE ExternalFKCursor CURSOR LOCAL FAST_FORWARD FOR
SELECT PT.name,FK.name,RT.name,FK.object_id
FROM MULIATEST6.sys.foreign_keys FK
INNER JOIN MULIATEST6.sys.tables PT ON PT.object_id=FK.parent_object_id
INNER JOIN MULIATEST6.sys.schemas PS ON PS.schema_id=PT.schema_id
INNER JOIN MULIATEST6.sys.tables RT ON RT.object_id=FK.referenced_object_id
INNER JOIN MULIATEST6.sys.schemas RS ON RS.schema_id=RT.schema_id
INNER JOIN #ManagedMasters MM ON MM.TableName=PT.name AND MM.CopyFromSource=1
WHERE PS.name='dbo' AND RS.name='dbo'
  AND NOT EXISTS(SELECT 1 FROM #ManagedMasters X WHERE X.TableName=RT.name)
  AND OBJECT_ID(N'MULIA.dbo.'+PT.name,N'U') IS NOT NULL;
OPEN ExternalFKCursor;
FETCH NEXT FROM ExternalFKCursor INTO @ParentTable,@FKName,@RefTable,@FKID;
WHILE @@FETCH_STATUS=0
BEGIN
    SET @JoinExpr=NULL;
    SET @NullExpr=NULL;
    SELECT @JoinExpr=STUFF((
        SELECT N' AND C.'+QUOTENAME(PC.name)+N'=P.'+QUOTENAME(RC.name)
        FROM MULIATEST6.sys.foreign_key_columns FKC
        INNER JOIN MULIATEST6.sys.columns PC
          ON PC.object_id=FKC.parent_object_id AND PC.column_id=FKC.parent_column_id
        INNER JOIN MULIATEST6.sys.columns RC
          ON RC.object_id=FKC.referenced_object_id AND RC.column_id=FKC.referenced_column_id
        WHERE FKC.constraint_object_id=@FKID
        ORDER BY FKC.constraint_column_id
        FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,5,N'');
    SELECT @NullExpr=STUFF((
        SELECT N' AND C.'+QUOTENAME(PC.name)+N' IS NOT NULL'
        FROM MULIATEST6.sys.foreign_key_columns FKC
        INNER JOIN MULIATEST6.sys.columns PC
          ON PC.object_id=FKC.parent_object_id AND PC.column_id=FKC.parent_column_id
        WHERE FKC.constraint_object_id=@FKID
        ORDER BY FKC.constraint_column_id
        FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,5,N'');

    IF @JoinExpr IS NOT NULL AND LEN(@JoinExpr)>0
    BEGIN
        SET @DynSQL=N'SELECT @N=COUNT_BIG(*) FROM MULIA.dbo.'+QUOTENAME(@ParentTable)+N' C '
          +N'WHERE '+@NullExpr+N' AND NOT EXISTS (SELECT 1 FROM MULIATEST6.dbo.'+QUOTENAME(@RefTable)+N' P WHERE '+@JoinExpr+N');';
        SET @FKRows=0;
        EXEC sp_executesql @DynSQL,N'@N BIGINT OUTPUT',@N=@FKRows OUTPUT;
        IF @FKRows>0
            INSERT INTO #ExternalFKProblems(SourceTable,ForeignKeyName,ReferencedTargetTable,MissingReferences)
            VALUES(@ParentTable,@FKName,@RefTable,@FKRows);
    END;
    FETCH NEXT FROM ExternalFKCursor INTO @ParentTable,@FKName,@RefTable,@FKID;
END;
CLOSE ExternalFKCursor;
DEALLOCATE ExternalFKCursor;

IF EXISTS(SELECT 1 FROM #ExternalFKProblems)
BEGIN
    SELECT SourceTable,ForeignKeyName,ReferencedTargetTable,MissingReferences
    FROM #ExternalFKProblems ORDER BY SourceTable,ReferencedTargetTable;
    RAISERROR('ABORTED: source master rows reference target-only parent records that are missing in MULIATEST6. Refresh would violate FK integrity. No data was changed.',16,1);
    RETURN;
END;

/* --------------------------------------------------------------------------
   Build actual dependency order from MULIATEST6 FK metadata.
   Delete: dependent/child tables first.
   Insert: referenced/parent tables first.
   -------------------------------------------------------------------------- */
CREATE TABLE #DeletePlan(StepNo INT IDENTITY(1,1) NOT NULL,TableName SYSNAME NOT NULL);
CREATE TABLE #InsertPlan(StepNo INT IDENTITY(1,1) NOT NULL,TableName SYSNAME NOT NULL);
DECLARE @Remaining SYSNAME;

WHILE EXISTS(SELECT 1 FROM #ManagedMasters)
BEGIN
    SET @Remaining=NULL;
    SELECT TOP 1 @Remaining=MM.TableName
    FROM #ManagedMasters MM
    WHERE NOT EXISTS
    (
        SELECT 1
        FROM MULIATEST6.sys.foreign_keys FK
        INNER JOIN MULIATEST6.sys.tables ChildTable ON ChildTable.object_id=FK.parent_object_id
        INNER JOIN MULIATEST6.sys.schemas ChildSchema ON ChildSchema.schema_id=ChildTable.schema_id
        INNER JOIN #ManagedMasters ChildMM ON ChildMM.TableName=ChildTable.name
        WHERE FK.referenced_object_id=OBJECT_ID(N'MULIATEST6.dbo.'+MM.TableName)
          AND ChildSchema.name='dbo'
          AND ChildMM.TableName<>MM.TableName
    )
    ORDER BY MM.SortOrder,MM.TableName;

    IF @Remaining IS NULL
    BEGIN
        RAISERROR('FK dependency cycle detected among target inspection masters. No data was changed.',16,1);
        RETURN;
    END;
    INSERT INTO #DeletePlan(TableName) VALUES(@Remaining);
    DELETE FROM #ManagedMasters WHERE TableName=@Remaining;
END;

/* Rebuild the managed list for insert planning, excluding helper and skipped tables. */
INSERT INTO #ManagedMasters(SortOrder,TableName,CopyFromSource)
SELECT C.SortOrder,C.TableName,C.CopyFromSource
FROM
(
    SELECT MC.SortOrder,MC.TableName,
           CASE WHEN MC.IsOptionalGroupEquipment=1
                     AND EXISTS(SELECT 1 FROM #PreflightErrors E
                                WHERE E.TableName IN ('PIP_M_GroupEquipment','PIP_M_GroupEquipment_Model')
                                  AND E.Problem LIKE 'OPTIONAL%')
                THEN 0 ELSE 1 END AS CopyFromSource
    FROM #MasterCandidates MC
    WHERE OBJECT_ID(N'MULIATEST6.dbo.'+MC.TableName,N'U') IS NOT NULL
      AND OBJECT_ID(N'MULIA.dbo.'+MC.TableName,N'U') IS NOT NULL
) C
WHERE C.CopyFromSource=1;

/* Parent-first ordering for source rows based on actual target FK definitions. */
WHILE EXISTS(SELECT 1 FROM #ManagedMasters)
BEGIN
    SET @Remaining=NULL;
    SELECT TOP 1 @Remaining=MM.TableName
    FROM #ManagedMasters MM
    WHERE NOT EXISTS
    (
        SELECT 1
        FROM MULIATEST6.sys.foreign_keys FK
        INNER JOIN MULIATEST6.sys.tables RefTable ON RefTable.object_id=FK.referenced_object_id
        INNER JOIN MULIATEST6.sys.schemas RefSchema ON RefSchema.schema_id=RefTable.schema_id
        INNER JOIN #ManagedMasters RefMM ON RefMM.TableName=RefTable.name
        WHERE FK.parent_object_id=OBJECT_ID(N'MULIATEST6.dbo.'+MM.TableName)
          AND RefSchema.name='dbo'
          AND RefMM.TableName<>MM.TableName
    )
    ORDER BY MM.SortOrder,MM.TableName;

    IF @Remaining IS NULL
    BEGIN
        RAISERROR('FK dependency cycle detected while planning source master insertion. No data was changed.',16,1);
        RETURN;
    END;
    INSERT INTO #InsertPlan(TableName) VALUES(@Remaining);
    DELETE FROM #ManagedMasters WHERE TableName=@Remaining;
END;

/* Preview: report exact rows that will be removed and sourced from MULIA. */
CREATE TABLE #MasterPreview
(
    TableName SYSNAME NOT NULL,
    CurrentTargetRows BIGINT NULL,
    SourceRows BIGINT NULL,
    PlannedAction NVARCHAR(100) NOT NULL
);

DECLARE PreviewCursor CURSOR LOCAL FAST_FORWARD FOR
SELECT TableName FROM #MasterCandidates ORDER BY SortOrder;
OPEN PreviewCursor;
FETCH NEXT FROM PreviewCursor INTO @T;
WHILE @@FETCH_STATUS=0
BEGIN
    IF OBJECT_ID(N'MULIATEST6.dbo.'+@T,N'U') IS NOT NULL
    BEGIN
        SET @DynSQL=N'SELECT @N=COUNT_BIG(*) FROM MULIATEST6.dbo.'+QUOTENAME(@T)+N';';
        SET @FKRows=0; EXEC sp_executesql @DynSQL,N'@N BIGINT OUTPUT',@N=@FKRows OUTPUT;
        SET @SrcExists=CASE WHEN OBJECT_ID(N'MULIA.dbo.'+@T,N'U') IS NULL THEN 0 ELSE 1 END;
        IF @SrcExists=1
        BEGIN
            SET @DynSQL=N'SELECT @N=COUNT_BIG(*) FROM MULIA.dbo.'+QUOTENAME(@T)+N';';
            DECLARE @TargetCount BIGINT;
            SET @TargetCount=@FKRows;
            SET @FKRows=0; EXEC sp_executesql @DynSQL,N'@N BIGINT OUTPUT',@N=@FKRows OUTPUT;
            INSERT INTO #MasterPreview(TableName,CurrentTargetRows,SourceRows,PlannedAction)
            SELECT @T,@TargetCount,@FKRows,
                   CASE WHEN EXISTS(SELECT 1 FROM #InsertPlan WHERE TableName=@T)
                        THEN N'DELETE TARGET + INSERT ALL SOURCE ROWS'
                        ELSE N'DELETE TARGET ONLY (OPTIONAL SCHEMA MISMATCH)' END;
        END
        ELSE
            INSERT INTO #MasterPreview(TableName,CurrentTargetRows,SourceRows,PlannedAction)
            VALUES(@T,@FKRows,NULL,N'DELETE TARGET ONLY (SOURCE TABLE ABSENT)');
    END;
    FETCH NEXT FROM PreviewCursor INTO @T;
END;
CLOSE PreviewCursor;
DEALLOCATE PreviewCursor;

SELECT TableName,CurrentTargetRows,SourceRows,PlannedAction
FROM #MasterPreview ORDER BY TableName;
SELECT StepNo,TableName,'DELETE ORDER (CHILD FIRST)' AS PlanType FROM #DeletePlan ORDER BY StepNo;
SELECT StepNo,TableName,'INSERT ORDER (PARENT FIRST)' AS PlanType FROM #InsertPlan ORDER BY StepNo;

IF @Execute=0
BEGIN
    SELECT 'PREVIEW ONLY - no DELETE or INSERT has been executed.' AS ExecutionStatus,
           'After reviewing FK checks, schemas, row counts and ordering, set @Execute=1 and rerun the complete script.' AS NextStep;
    RETURN;
END;

/* --------------------------------------------------------------------------
   EXECUTION: atomic clear + refresh.
   -------------------------------------------------------------------------- */
DECLARE @Identity BIT,@Columns NVARCHAR(MAX),@SelectExpressions NVARCHAR(MAX),@InsertSQL NVARCHAR(MAX);
DECLARE @Inserted BIGINT,@SourceCount BIGINT;
DECLARE @ActiveIdentityTable SYSNAME;
DECLARE @ErrMsg NVARCHAR(4000);

BEGIN TRY
    BEGIN TRANSACTION;

    /* Re-check external dependent rows inside the transaction to reduce race risk. */
    IF EXISTS(SELECT 1 FROM #FKBlockers)
        RAISERROR('External FK blockers were present during preflight. Refresh cancelled.',16,1);

    DECLARE DeleteExecCursor CURSOR LOCAL FAST_FORWARD FOR
        SELECT TableName FROM #DeletePlan ORDER BY StepNo;
    OPEN DeleteExecCursor;
    FETCH NEXT FROM DeleteExecCursor INTO @T;
    WHILE @@FETCH_STATUS=0
    BEGIN
        SET @DynSQL=N'DELETE FROM MULIATEST6.dbo.'+QUOTENAME(@T)+N'; SELECT @N=@@ROWCOUNT;';
        SET @FKRows=0;
        EXEC sp_executesql @DynSQL,N'@N BIGINT OUTPUT',@N=@FKRows OUTPUT;
        SELECT @T AS DeletedTable,@FKRows AS DeletedRows;
        FETCH NEXT FROM DeleteExecCursor INTO @T;
    END;
    CLOSE DeleteExecCursor;
    DEALLOCATE DeleteExecCursor;

    DECLARE InsertExecCursor CURSOR LOCAL FAST_FORWARD FOR
        SELECT TableName FROM #InsertPlan ORDER BY StepNo;
    OPEN InsertExecCursor;
    FETCH NEXT FROM InsertExecCursor INTO @T;
    WHILE @@FETCH_STATUS=0
    BEGIN
        SET @Columns=NULL;
        SET @SelectExpressions=NULL;
        SELECT @Columns=STUFF((
            SELECT N','+QUOTENAME(SC.name)
            FROM MULIA.sys.columns SC
            INNER JOIN MULIATEST6.sys.columns TC
              ON TC.object_id=OBJECT_ID(N'MULIATEST6.dbo.'+@T)
             AND TC.name=SC.name
            WHERE SC.object_id=OBJECT_ID(N'MULIA.dbo.'+@T)
              AND SC.is_computed=0 AND SC.system_type_id<>189
              AND TC.is_computed=0 AND TC.system_type_id<>189
            ORDER BY SC.column_id
            FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,1,N'');

        /* If a common source column is nullable but target is NOT NULL and has
           a DEFAULT, apply that target default only to source NULL rows. */
        SELECT @SelectExpressions=STUFF((
            SELECT N','+CASE
                WHEN TC.is_nullable=0 AND DC.definition IS NOT NULL
                    THEN N'CASE WHEN S.'+QUOTENAME(SC.name)+N' IS NULL THEN '+DC.definition
                         +N' ELSE S.'+QUOTENAME(SC.name)+N' END'
                ELSE N'S.'+QUOTENAME(SC.name) END
            FROM MULIA.sys.columns SC
            INNER JOIN MULIATEST6.sys.columns TC
              ON TC.object_id=OBJECT_ID(N'MULIATEST6.dbo.'+@T)
             AND TC.name=SC.name
            LEFT JOIN MULIATEST6.sys.default_constraints DC
              ON DC.parent_object_id=TC.object_id
             AND DC.parent_column_id=TC.column_id
            WHERE SC.object_id=OBJECT_ID(N'MULIA.dbo.'+@T)
              AND SC.is_computed=0 AND SC.system_type_id<>189
              AND TC.is_computed=0 AND TC.system_type_id<>189
            ORDER BY SC.column_id
            FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,1,N'');

        IF @Columns IS NULL OR LEN(@Columns)=0 OR @SelectExpressions IS NULL OR LEN(@SelectExpressions)=0
        BEGIN
            SET @ErrMsg=N'No insertable common columns found for '+@T+N'.';
            RAISERROR(@ErrMsg,16,1);
        END;

        SET @Identity=CASE WHEN EXISTS
        (
            SELECT 1 FROM MULIATEST6.sys.columns
            WHERE object_id=OBJECT_ID(N'MULIATEST6.dbo.'+@T) AND is_identity=1
        ) THEN 1 ELSE 0 END;

        SET @InsertSQL=N'INSERT INTO MULIATEST6.dbo.'+QUOTENAME(@T)+N' ('+@Columns+N') '
                      +N'SELECT '+@SelectExpressions+N' FROM MULIA.dbo.'+QUOTENAME(@T)+N' AS S; '
                      +N'SELECT @N=@@ROWCOUNT;';
        SET @Inserted=0;
        IF @Identity=1
        BEGIN
            SET @ActiveIdentityTable=@T;
            SET @DynSQL=N'SET IDENTITY_INSERT MULIATEST6.dbo.'+QUOTENAME(@T)+N' ON;';
            EXEC (@DynSQL);
            EXEC sp_executesql @InsertSQL,N'@N BIGINT OUTPUT',@N=@Inserted OUTPUT;
            SET @DynSQL=N'SET IDENTITY_INSERT MULIATEST6.dbo.'+QUOTENAME(@T)+N' OFF;';
            EXEC (@DynSQL);
            SET @ActiveIdentityTable=NULL;
        END
        ELSE
            EXEC sp_executesql @InsertSQL,N'@N BIGINT OUTPUT',@N=@Inserted OUTPUT;

        SET @DynSQL=N'SELECT @N=COUNT_BIG(*) FROM MULIA.dbo.'+QUOTENAME(@T)+N';';
        SET @SourceCount=0;
        EXEC sp_executesql @DynSQL,N'@N BIGINT OUTPUT',@N=@SourceCount OUTPUT;
        IF @Inserted<>@SourceCount
        BEGIN
            SET @ErrMsg=N'Inserted row count does not match source count for '+@T+N'.';
            RAISERROR(@ErrMsg,16,1);
        END;
        SELECT @T AS InsertedTable,@SourceCount AS SourceRows,@Inserted AS InsertedRows;

        FETCH NEXT FROM InsertExecCursor INTO @T;
    END;
    CLOSE InsertExecCursor;
    DEALLOCATE InsertExecCursor;

    COMMIT TRANSACTION;
    SELECT 'SUCCESS - inspection masters in MULIATEST6 were refreshed from MULIA.' AS ExecutionStatus,
           'PIP_M_Section, COMVAL, organization masters and all PIP_T_* transactions were preserved.' AS Scope;
END TRY
BEGIN CATCH
    IF @ActiveIdentityTable IS NOT NULL
    BEGIN
        BEGIN TRY
            SET @DynSQL=N'SET IDENTITY_INSERT MULIATEST6.dbo.'+QUOTENAME(@ActiveIdentityTable)+N' OFF;';
            EXEC (@DynSQL);
        END TRY
        BEGIN CATCH
        END CATCH;
    END;
    IF CURSOR_STATUS('local','DeleteExecCursor')>=0 CLOSE DeleteExecCursor;
    IF CURSOR_STATUS('local','DeleteExecCursor')>-3 DEALLOCATE DeleteExecCursor;
    IF CURSOR_STATUS('local','InsertExecCursor')>=0 CLOSE InsertExecCursor;
    IF CURSOR_STATUS('local','InsertExecCursor')>-3 DEALLOCATE InsertExecCursor;
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    SET @ErrMsg=ERROR_MESSAGE();
    RAISERROR('INSPEC master refresh failed; all target changes were rolled back. Details: %s',16,1,@ErrMsg);
END CATCH;
GO
