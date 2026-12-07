/* ============================================================================
   INSPEC - COPY APPROVED INSPECTION TRANSACTIONS ONLY
   Source : MULIA (read-only)
   Target : MULIATEST6
   Date   : ApprovedDate = 1 December 2026

   Uses the LEGACY transaction schema with InspectionResultID.
   Copies header, inspection points, results, result values, photo metadata,
   and inspection approval history. Re-numbers target keys and remaps children.
   Does not copy production email outbox or approval batches.
   Actual photo files are not copied; only SQL metadata is copied.
   SQL Server 2008+ compatible. Preview by default.
   ============================================================================ */
USE [MULIATEST6];
SET NOCOUNT ON;
SET XACT_ABORT ON;

/* ---------------------- CLEANUP PREVIOUS TEMP TABLES ---------------------
   Allows this script to be re-run in the same SSMS query session.
   Drop mapping tables first, then source snapshots.
*/
IF OBJECT_ID('tempdb..#HistoryMap') IS NOT NULL DROP TABLE #HistoryMap;
IF OBJECT_ID('tempdb..#PhotoMap') IS NOT NULL DROP TABLE #PhotoMap;
IF OBJECT_ID('tempdb..#ResultMap') IS NOT NULL DROP TABLE #ResultMap;
IF OBJECT_ID('tempdb..#PointMap') IS NOT NULL DROP TABLE #PointMap;
IF OBJECT_ID('tempdb..#InspectionMap') IS NOT NULL DROP TABLE #InspectionMap;

IF OBJECT_ID('tempdb..#SourceHistory') IS NOT NULL DROP TABLE #SourceHistory;
IF OBJECT_ID('tempdb..#SourcePhotos') IS NOT NULL DROP TABLE #SourcePhotos;
IF OBJECT_ID('tempdb..#SourceResultValues') IS NOT NULL DROP TABLE #SourceResultValues;
IF OBJECT_ID('tempdb..#SourceResults') IS NOT NULL DROP TABLE #SourceResults;
IF OBJECT_ID('tempdb..#SourcePoints') IS NOT NULL DROP TABLE #SourcePoints;
IF OBJECT_ID('tempdb..#SourceHeader') IS NOT NULL DROP TABLE #SourceHeader;
/* -------------------------------------------------------------------------- */

/* ----------------------------- USER SETTINGS ----------------------------- */
DECLARE @CopyDate DATE;
DECLARE @Execute BIT;
SET @CopyDate = '20261202';  -- Approval date to copy (1 December 2026)
SET @Execute = 0;            -- 0 = PREVIEW ONLY; 1 = INSERT INTO MULIATEST6
/* -------------------------------------------------------------------------- */

IF DB_NAME() <> 'MULIATEST6'
BEGIN
    RAISERROR('This script must be executed in database MULIATEST6.', 16, 1);
    RETURN;
END;

IF DB_ID('MULIA') IS NULL OR DB_ID('MULIATEST6') IS NULL
BEGIN
    RAISERROR('Database MULIA or MULIATEST6 is not accessible on this SQL Server instance.', 16, 1);
    RETURN;
END;

/* Required objects for the current INSPEC workflow. */
IF OBJECT_ID('MULIA.dbo.PIP_T_Inspection', 'U') IS NULL
 OR OBJECT_ID('MULIATEST6.dbo.PIP_T_Inspection', 'U') IS NULL
 OR OBJECT_ID('MULIA.dbo.PIP_M_InspectionType', 'U') IS NULL
 OR OBJECT_ID('MULIATEST6.dbo.PIP_M_InspectionType', 'U') IS NULL
 OR OBJECT_ID('MULIA.dbo.PIP_M_InspectionTypeDetail', 'U') IS NULL
 OR OBJECT_ID('MULIATEST6.dbo.PIP_M_InspectionTypeDetail', 'U') IS NULL
 OR OBJECT_ID('MULIA.dbo.PIP_M_CheckListWOPM', 'U') IS NULL
 OR OBJECT_ID('MULIATEST6.dbo.PIP_M_CheckListWOPM', 'U') IS NULL
 OR OBJECT_ID('MULIA.dbo.PIP_M_CheckListWOPM_Version', 'U') IS NULL
 OR OBJECT_ID('MULIATEST6.dbo.PIP_M_CheckListWOPM_Version', 'U') IS NULL
 OR OBJECT_ID('MULIA.dbo.PIP_M_CheckListWOPM_Section', 'U') IS NULL
 OR OBJECT_ID('MULIATEST6.dbo.PIP_M_CheckListWOPM_Section', 'U') IS NULL
 OR OBJECT_ID('MULIA.dbo.PIP_M_CheckListWOPM_Item', 'U') IS NULL
 OR OBJECT_ID('MULIATEST6.dbo.PIP_M_CheckListWOPM_Item', 'U') IS NULL
 OR OBJECT_ID('MULIA.dbo.PIP_T_InspectionResult', 'U') IS NULL
 OR OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionResult', 'U') IS NULL
 OR OBJECT_ID('MULIA.dbo.PIP_T_InspectionResultValue', 'U') IS NULL
 OR OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionResultValue', 'U') IS NULL
 OR OBJECT_ID('MULIA.dbo.PIP_T_InspectionPhoto', 'U') IS NULL
 OR OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionPhoto', 'U') IS NULL
 OR OBJECT_ID('MULIA.dbo.PIP_T_InspectionPoint', 'U') IS NULL
 OR OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionPoint', 'U') IS NULL
 OR OBJECT_ID('MULIA.dbo.PIP_T_InspectionApprovalHistory', 'U') IS NULL
 OR OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionApprovalHistory', 'U') IS NULL
BEGIN
    RAISERROR('Required INSPEC objects are missing in MULIA or MULIATEST6. No data has been copied. Check the deployed schema version first.', 16, 1);
    RETURN;
END;

/* Transaction tables must have compatible column layouts. This prevents a
   dynamic INSERT from silently omitting a newer approval or detail field. */
DECLARE @TransactionTables TABLE (TableName SYSNAME NOT NULL PRIMARY KEY);
INSERT INTO @TransactionTables(TableName)
VALUES ('PIP_T_Inspection'),
       ('PIP_T_InspectionPoint'),
       ('PIP_T_InspectionResult'),
       ('PIP_T_InspectionResultValue'),
       ('PIP_T_InspectionPhoto'),
       ('PIP_T_InspectionApprovalHistory');

IF EXISTS
(
    SELECT 1
    FROM @TransactionTables X
    INNER JOIN MULIA.sys.columns SC
        ON SC.object_id=OBJECT_ID(N'MULIA.dbo.'+X.TableName)
    WHERE SC.is_computed=0 AND SC.system_type_id<>189
      AND NOT EXISTS
      (
          SELECT 1 FROM MULIATEST6.sys.columns TC
          WHERE TC.object_id=OBJECT_ID(N'MULIATEST6.dbo.'+X.TableName)
            AND TC.name=SC.name
      )
)
BEGIN
    RAISERROR('MULIATEST6 is missing one or more transaction columns present in MULIA. Align INSPEC schema versions before copying.',16,1);
    RETURN;
END;

IF EXISTS
(
    SELECT 1
    FROM @TransactionTables X
    INNER JOIN MULIATEST6.sys.columns TC
        ON TC.object_id=OBJECT_ID(N'MULIATEST6.dbo.'+X.TableName)
    WHERE TC.is_computed=0 AND TC.is_identity=0
      AND TC.is_nullable=0 AND TC.system_type_id<>189
      AND NOT EXISTS
      (
          SELECT 1 FROM MULIATEST6.sys.default_constraints DC
          WHERE DC.parent_object_id=TC.object_id AND DC.parent_column_id=TC.column_id
      )
      AND NOT EXISTS
      (
          SELECT 1 FROM MULIA.sys.columns SC
          WHERE SC.object_id=OBJECT_ID(N'MULIA.dbo.'+X.TableName)
            AND SC.name=TC.name
      )
)
BEGIN
    RAISERROR('MULIATEST6 has a mandatory transaction column that is absent in MULIA. Align INSPEC schema versions before copying.',16,1);
    RETURN;
END;

/* Stop early if the source or target is missing columns required by the
   current SPV -> Chief workflow. */
IF COL_LENGTH('MULIA.dbo.PIP_T_Inspection', 'InspectionID') IS NULL
 OR COL_LENGTH('MULIA.dbo.PIP_T_Inspection', 'ClientInspectionID') IS NULL
 OR COL_LENGTH('MULIA.dbo.PIP_T_Inspection', 'InspectionMode') IS NULL
 OR COL_LENGTH('MULIA.dbo.PIP_T_Inspection', 'IsSubmitted') IS NULL
 OR COL_LENGTH('MULIA.dbo.PIP_T_Inspection', 'IsApproved') IS NULL
 OR COL_LENGTH('MULIA.dbo.PIP_T_Inspection', 'ApprovedDate') IS NULL
 OR COL_LENGTH('MULIA.dbo.PIP_T_Inspection', 'ApprovalBatchID') IS NULL
 OR COL_LENGTH('MULIA.dbo.PIP_T_Inspection', 'IsApproved1') IS NULL
 OR COL_LENGTH('MULIA.dbo.PIP_T_Inspection', 'ReasonVoid1') IS NULL
 OR COL_LENGTH('MULIA.dbo.PIP_T_Inspection', 'ReasonVoid2') IS NULL
 OR COL_LENGTH('MULIA.dbo.PIP_T_Inspection', 'InspectionMapID') IS NULL
 OR COL_LENGTH('MULIATEST6.dbo.PIP_T_Inspection', 'InspectionID') IS NULL
 OR COL_LENGTH('MULIATEST6.dbo.PIP_T_Inspection', 'ClientInspectionID') IS NULL
 OR COL_LENGTH('MULIATEST6.dbo.PIP_T_Inspection', 'InspectionMode') IS NULL
 OR COL_LENGTH('MULIATEST6.dbo.PIP_T_Inspection', 'IsApproved1') IS NULL
BEGIN
    RAISERROR('INSPEC workflow columns are incomplete. Apply the matching INSPEC database migrations to MULIATEST6 first.', 16, 1);
    RETURN;
END;

/* The current application expects the type-mode metadata used to decide
   STANDARD vs BATCH/PARAM eligibility. */
IF COL_LENGTH('MULIA.dbo.PIP_M_InspectionType', 'InspectionMode') IS NULL
 OR COL_LENGTH('MULIA.dbo.PIP_M_InspectionType', 'ScheduleSelectionMode') IS NULL
 OR COL_LENGTH('MULIATEST6.dbo.PIP_M_InspectionType', 'InspectionMode') IS NULL
 OR COL_LENGTH('MULIATEST6.dbo.PIP_M_InspectionType', 'ScheduleSelectionMode') IS NULL
BEGIN
    RAISERROR('PIP_M_InspectionType is missing InspectionMode or ScheduleSelectionMode. Update the target schema before copying.', 16, 1);
    RETURN;
END;

/* Verify the sequence keys are not IDENTITY. The script explicitly assigns
   fresh values because the deployed INSPEC schema defines these keys as
   manually-numbered BIGINT columns. */
IF EXISTS
(
    SELECT 1
    FROM MULIATEST6.sys.columns C
    WHERE C.object_id = OBJECT_ID('MULIATEST6.dbo.PIP_T_Inspection')
      AND C.name = 'InspectionID' AND C.is_identity = 1
)
 OR EXISTS
(
    SELECT 1 FROM MULIATEST6.sys.columns C
    WHERE C.object_id = OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionResult')
      AND C.name = 'InspectionResultID' AND C.is_identity = 1
)
 OR EXISTS
(
    SELECT 1 FROM MULIATEST6.sys.columns C
    WHERE C.object_id = OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionPoint')
      AND C.name = 'InspectionPointTransactionID' AND C.is_identity = 1
)
 OR EXISTS
(
    SELECT 1 FROM MULIATEST6.sys.columns C
    WHERE C.object_id = OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionPhoto')
      AND C.name = 'InspectionPhotoID' AND C.is_identity = 1
)
 OR EXISTS
(
    SELECT 1 FROM MULIATEST6.sys.columns C
    WHERE C.object_id = OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionApprovalHistory')
      AND C.name = 'ApprovalEventID' AND C.is_identity = 1
)
BEGIN
    RAISERROR('One or more transaction sequence keys (including ApprovalEventID) are IDENTITY in MULIATEST6. This script expects manually-numbered keys and has stopped safely.', 16, 1);
    RETURN;
END;

/* ------------------------- SELECT SOURCE TRANSACTIONS -------------------- */
/*
   Eligibility deliberately matches the STANDARD / BATCH;PARAM Chief-batch
   creation rules:
     active + DONE + submitted + SPV approved + not voided + no current batch;
     STANDARD, or BATCH with ScheduleSelectionMode=PARAM and Chief stage pending.
   BATCH/INSPECT (map/lightning-style schedule flow) is excluded here.
*/
SELECT I.*
INTO #SourceHeader
FROM MULIA.dbo.PIP_T_Inspection I
INNER JOIN MULIA.dbo.PIP_M_InspectionType IT
    ON IT.InspectionTypeCode = I.InspectionTypeCode
WHERE I.IsActive = 1
  AND I.Status = 'DONE'
  AND I.IsSubmitted = 1
  AND I.IsApproved = 1
  AND I.ApprovedDate >= CONVERT(DATETIME, @CopyDate)
  AND I.ApprovedDate < DATEADD(DAY, 1, CONVERT(DATETIME, @CopyDate))
  AND I.ApprovalBatchID IS NULL
  AND ISNULL(I.ReasonVoid, '') = ''
  AND ISNULL(I.ReasonVoid1, '') = ''
  AND ISNULL(I.ReasonVoid2, '') = ''
  AND
  (
      (
          ISNULL(NULLIF(I.InspectionMode, ''), 'STANDARD') = 'STANDARD'
          AND ISNULL(NULLIF(IT.InspectionMode, ''), 'STANDARD') = 'STANDARD'
      )
      OR
      (
          ISNULL(NULLIF(I.InspectionMode, ''), 'STANDARD') = 'BATCH'
          AND ISNULL(NULLIF(IT.InspectionMode, ''), 'STANDARD') = 'BATCH'
          AND ISNULL(NULLIF(IT.ScheduleSelectionMode, ''), 'PARAM') = 'PARAM'
          AND ISNULL(I.IsApproved1, 0) = 0
      )
  );

IF NOT EXISTS (SELECT 1 FROM #SourceHeader)
BEGIN
    SELECT @CopyDate AS ApprovalDate, 0 AS SelectedInspectionCount,
           'Tidak ada inspection yang memenuhi syarat untuk dikirim ke Chief.' AS Information;
    RETURN;
END;

/* Snapshot dependent transaction rows before writing anything to the target. */
SELECT P.*
INTO #SourcePoints
FROM MULIA.dbo.PIP_T_InspectionPoint P
INNER JOIN #SourceHeader H ON H.InspectionID = P.InspectionID;

SELECT R.*
INTO #SourceResults
FROM MULIA.dbo.PIP_T_InspectionResult R
INNER JOIN #SourceHeader H ON H.InspectionID = R.InspectionID;

SELECT V.*
INTO #SourceResultValues
FROM MULIA.dbo.PIP_T_InspectionResultValue V
INNER JOIN #SourceResults R ON R.InspectionResultID = V.InspectionResultID;

SELECT P.*
INTO #SourcePhotos
FROM MULIA.dbo.PIP_T_InspectionPhoto P
INNER JOIN #SourceHeader H ON H.InspectionID = P.InspectionID;

SELECT A.*
INTO #SourceHistory
FROM MULIA.dbo.PIP_T_InspectionApprovalHistory A
INNER JOIN #SourceHeader H
    ON A.EntityType = 'INSPECTION'
   AND A.EntityID = H.InspectionID;

/* ------------------------------- PREVIEW ---------------------------------- */
SELECT @CopyDate AS ApprovalDate,
       COUNT(1) AS SelectedInspectionCount,
       SUM(CASE WHEN ISNULL(InspectionMode,'STANDARD')='BATCH' THEN 1 ELSE 0 END) AS BatchParamCount,
       SUM(CASE WHEN ISNULL(InspectionMode,'STANDARD')='STANDARD' THEN 1 ELSE 0 END) AS StandardCount
FROM #SourceHeader;

SELECT InspectionID AS SourceInspectionID, ClientInspectionID, InspectionNo,
       CompanyID, LocationID, SectionID, InspectionTypeCode,
       InspectionTypeDetailCode, InspectionMode, IDTemplate, IDVersion,
       InspectionDate, ApprovedBy, ApprovedDate, ApprovalBatchID
FROM #SourceHeader
ORDER BY CompanyID, LocationID, SectionID, InspectionID;

SELECT 'PIP_T_InspectionPoint' AS TransactionTable, COUNT(1) AS SourceRows FROM #SourcePoints
UNION ALL SELECT 'PIP_T_InspectionResult', COUNT(1) FROM #SourceResults
UNION ALL SELECT 'PIP_T_InspectionResultValue', COUNT(1) FROM #SourceResultValues
UNION ALL SELECT 'PIP_T_InspectionPhoto (metadata only)', COUNT(1) FROM #SourcePhotos
UNION ALL SELECT 'PIP_T_InspectionApprovalHistory', COUNT(1) FROM #SourceHistory;

/* The known source anomaly is reported, not silently discarded. */
SELECT COUNT(*) AS OrphanResultRows,
       COUNT(DISTINCT R.InspectionID) AS InspectionsWithOrphanResults
FROM #SourceResults R
WHERE NOT EXISTS
(
    SELECT 1 FROM MULIA.dbo.PIP_M_CheckListWOPM_Item MI
    WHERE MI.IDItem=R.IDItem
);

IF @Execute=0
BEGIN
    SELECT 'PREVIEW ONLY - no transaction rows have been inserted.' AS ExecutionStatus,
           'Review selected headers and row counts, then set @Execute=1.' AS NextStep;
    RETURN;
END;

BEGIN TRY
    BEGIN TRANSACTION;

    CREATE TABLE #InspectionMap
    (
        SourceInspectionID BIGINT NOT NULL PRIMARY KEY,
        TargetInspectionID BIGINT NOT NULL,
        NeedsInsert BIT NOT NULL
    );

    /* Existing target header by stable ClientInspectionID supports safe reruns. */
    IF EXISTS
    (
        SELECT 1
        FROM #SourceHeader S
        INNER JOIN MULIATEST6.dbo.PIP_T_Inspection T
            ON T.ClientInspectionID = S.ClientInspectionID
        WHERE ISNULL(T.CompanyID,'') <> ISNULL(S.CompanyID,'')
           OR ISNULL(T.LocationID,'') <> ISNULL(S.LocationID,'')
           OR ISNULL(T.InspectionTypeCode,'') <> ISNULL(S.InspectionTypeCode,'')
           OR ISNULL(T.InspectionTypeDetailCode,'') <> ISNULL(S.InspectionTypeDetailCode,'')
           OR ISNULL(T.IDTemplate,-1) <> ISNULL(S.IDTemplate,-1)
           OR ISNULL(T.IDVersion,-1) <> ISNULL(S.IDVersion,-1)
           OR ISNULL(T.InspectionDate,'19000101') <> ISNULL(S.InspectionDate,'19000101')
    )
        RAISERROR('ClientInspectionID exists in MULIATEST6 but its core header data differs from MULIA. Resolve this collision manually.', 16, 1);

    INSERT INTO #InspectionMap(SourceInspectionID, TargetInspectionID, NeedsInsert)
    SELECT S.InspectionID, T.InspectionID, 0
    FROM #SourceHeader S
    INNER JOIN MULIATEST6.dbo.PIP_T_Inspection T
        ON T.ClientInspectionID = S.ClientInspectionID;

    DECLARE @MaxInspectionID BIGINT;
    SELECT @MaxInspectionID = ISNULL(MAX(InspectionID),0)
    FROM MULIATEST6.dbo.PIP_T_Inspection WITH (TABLOCKX, HOLDLOCK);

    ;WITH MissingHeader AS
    (
        SELECT S.InspectionID,
               ROW_NUMBER() OVER (ORDER BY S.InspectionID) AS RowNo
        FROM #SourceHeader S
        WHERE NOT EXISTS
        (
            SELECT 1 FROM MULIATEST6.dbo.PIP_T_Inspection T
            WHERE T.ClientInspectionID = S.ClientInspectionID
        )
    )
    INSERT INTO #InspectionMap(SourceInspectionID, TargetInspectionID, NeedsInsert)
    SELECT InspectionID, @MaxInspectionID + RowNo, 1
    FROM MissingHeader;

    /* Header insert uses the newly allocated target InspectionID. */
    DECLARE @HdrCols NVARCHAR(MAX);
    DECLARE @HdrExpr NVARCHAR(MAX);
    DECLARE @HdrSQL NVARCHAR(MAX);
    SELECT @HdrCols = STUFF
    (
        (
            SELECT N',' + QUOTENAME(SC.name)
            FROM MULIA.sys.columns SC
            INNER JOIN MULIATEST6.sys.columns TC
                ON TC.object_id = OBJECT_ID('MULIATEST6.dbo.PIP_T_Inspection')
               AND TC.name = SC.name
            WHERE SC.object_id = OBJECT_ID('MULIA.dbo.PIP_T_Inspection')
              AND SC.is_computed = 0 AND SC.system_type_id <> 189
              AND TC.is_computed = 0 AND TC.system_type_id <> 189
            ORDER BY SC.column_id
            FOR XML PATH(''), TYPE
        ).value('.', 'NVARCHAR(MAX)'), 1, 1, N''
    );
    SELECT @HdrExpr = STUFF
    (
        (
            SELECT N',' + CASE WHEN SC.name = 'InspectionID'
                               THEN N'M.TargetInspectionID'
                               ELSE N'S.' + QUOTENAME(SC.name) END
            FROM MULIA.sys.columns SC
            INNER JOIN MULIATEST6.sys.columns TC
                ON TC.object_id = OBJECT_ID('MULIATEST6.dbo.PIP_T_Inspection')
               AND TC.name = SC.name
            WHERE SC.object_id = OBJECT_ID('MULIA.dbo.PIP_T_Inspection')
              AND SC.is_computed = 0 AND SC.system_type_id <> 189
              AND TC.is_computed = 0 AND TC.system_type_id <> 189
            ORDER BY SC.column_id
            FOR XML PATH(''), TYPE
        ).value('.', 'NVARCHAR(MAX)'), 1, 1, N''
    );

    SET @HdrSQL = N'INSERT INTO MULIATEST6.dbo.PIP_T_Inspection (' + @HdrCols + N')
                   SELECT ' + @HdrExpr + N'
                   FROM #SourceHeader S
                   INNER JOIN #InspectionMap M ON M.SourceInspectionID=S.InspectionID
                   WHERE M.NeedsInsert=1;';
    EXEC sp_executesql @HdrSQL;

    /* ------------------ MAP AND COPY INSPECTION POINTS ------------------- */
    CREATE TABLE #PointMap
    (
        SourcePointTransactionID BIGINT NOT NULL PRIMARY KEY,
        TargetPointTransactionID BIGINT NOT NULL,
        NeedsInsert BIT NOT NULL
    );

    INSERT INTO #PointMap(SourcePointTransactionID, TargetPointTransactionID, NeedsInsert)
    SELECT S.InspectionPointTransactionID, T.InspectionPointTransactionID, 0
    FROM #SourcePoints S
    INNER JOIN #InspectionMap IM ON IM.SourceInspectionID=S.InspectionID
    INNER JOIN MULIATEST6.dbo.PIP_T_InspectionPoint T
        ON T.InspectionID=IM.TargetInspectionID
       AND T.InspectionPointID=S.InspectionPointID;

    DECLARE @MaxPointID BIGINT;
    SELECT @MaxPointID=ISNULL(MAX(InspectionPointTransactionID),0)
    FROM MULIATEST6.dbo.PIP_T_InspectionPoint WITH (TABLOCKX, HOLDLOCK);

    ;WITH MissingPoint AS
    (
        SELECT S.InspectionPointTransactionID,
               ROW_NUMBER() OVER (ORDER BY S.InspectionPointTransactionID) AS RowNo
        FROM #SourcePoints S
        INNER JOIN #InspectionMap IM ON IM.SourceInspectionID=S.InspectionID
        WHERE NOT EXISTS
        (
            SELECT 1 FROM MULIATEST6.dbo.PIP_T_InspectionPoint T
            WHERE T.InspectionID=IM.TargetInspectionID
              AND T.InspectionPointID=S.InspectionPointID
        )
    )
    INSERT INTO #PointMap(SourcePointTransactionID, TargetPointTransactionID, NeedsInsert)
    SELECT InspectionPointTransactionID, @MaxPointID + RowNo, 1
    FROM MissingPoint;

    DECLARE @PointCols NVARCHAR(MAX), @PointExpr NVARCHAR(MAX), @PointSQL NVARCHAR(MAX);
    SELECT @PointCols = STUFF
    (
        (SELECT N',' + QUOTENAME(SC.name)
         FROM MULIA.sys.columns SC
         INNER JOIN MULIATEST6.sys.columns TC ON TC.object_id=OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionPoint') AND TC.name=SC.name
         WHERE SC.object_id=OBJECT_ID('MULIA.dbo.PIP_T_InspectionPoint') AND SC.is_computed=0 AND SC.system_type_id<>189
           AND TC.is_computed=0 AND TC.system_type_id<>189
         ORDER BY SC.column_id FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,1,N''
    );
    SELECT @PointExpr = STUFF
    (
        (SELECT N',' + CASE
                WHEN SC.name='InspectionPointTransactionID' THEN N'PM.TargetPointTransactionID'
                WHEN SC.name='InspectionID' THEN N'IM.TargetInspectionID'
                ELSE N'S.'+QUOTENAME(SC.name) END
         FROM MULIA.sys.columns SC
         INNER JOIN MULIATEST6.sys.columns TC ON TC.object_id=OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionPoint') AND TC.name=SC.name
         WHERE SC.object_id=OBJECT_ID('MULIA.dbo.PIP_T_InspectionPoint') AND SC.is_computed=0 AND SC.system_type_id<>189
           AND TC.is_computed=0 AND TC.system_type_id<>189
         ORDER BY SC.column_id FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,1,N''
    );
    SET @PointSQL=N'INSERT INTO MULIATEST6.dbo.PIP_T_InspectionPoint ('+@PointCols+N')
                   SELECT '+@PointExpr+N'
                   FROM #SourcePoints S
                   INNER JOIN #InspectionMap IM ON IM.SourceInspectionID=S.InspectionID
                   INNER JOIN #PointMap PM ON PM.SourcePointTransactionID=S.InspectionPointTransactionID
                   WHERE PM.NeedsInsert=1;';
    EXEC sp_executesql @PointSQL;

    /* ------------------- MAP AND COPY INSPECTION RESULTS ----------------- */
    CREATE TABLE #ResultMap
    (
        SourceInspectionResultID BIGINT NOT NULL PRIMARY KEY,
        TargetInspectionResultID BIGINT NOT NULL,
        NeedsInsert BIT NOT NULL
    );

    INSERT INTO #ResultMap(SourceInspectionResultID, TargetInspectionResultID, NeedsInsert)
    SELECT S.InspectionResultID, T.InspectionResultID, 0
    FROM #SourceResults S
    INNER JOIN #InspectionMap IM ON IM.SourceInspectionID=S.InspectionID
    LEFT JOIN #PointMap PM ON PM.SourcePointTransactionID=S.InspectionPointTransactionID
    INNER JOIN MULIATEST6.dbo.PIP_T_InspectionResult T
        ON T.InspectionID=IM.TargetInspectionID
       AND T.IDItem=S.IDItem
       AND ISNULL(T.InspectionPointTransactionID,0)=ISNULL(PM.TargetPointTransactionID,0);

    DECLARE @MaxResultID BIGINT;
    SELECT @MaxResultID=ISNULL(MAX(InspectionResultID),0)
    FROM MULIATEST6.dbo.PIP_T_InspectionResult WITH (TABLOCKX, HOLDLOCK);

    ;WITH MissingResult AS
    (
        SELECT S.InspectionResultID,
               ROW_NUMBER() OVER (ORDER BY S.InspectionResultID) AS RowNo
        FROM #SourceResults S
        INNER JOIN #InspectionMap IM ON IM.SourceInspectionID=S.InspectionID
        LEFT JOIN #PointMap PM ON PM.SourcePointTransactionID=S.InspectionPointTransactionID
        WHERE NOT EXISTS
        (
            SELECT 1 FROM MULIATEST6.dbo.PIP_T_InspectionResult T
            WHERE T.InspectionID=IM.TargetInspectionID
              AND T.IDItem=S.IDItem
              AND ISNULL(T.InspectionPointTransactionID,0)=ISNULL(PM.TargetPointTransactionID,0)
        )
    )
    INSERT INTO #ResultMap(SourceInspectionResultID, TargetInspectionResultID, NeedsInsert)
    SELECT InspectionResultID, @MaxResultID + RowNo, 1
    FROM MissingResult;

    DECLARE @ResultCols NVARCHAR(MAX), @ResultExpr NVARCHAR(MAX), @ResultSQL NVARCHAR(MAX);
    SELECT @ResultCols = STUFF
    (
        (SELECT N',' + QUOTENAME(SC.name)
         FROM MULIA.sys.columns SC
         INNER JOIN MULIATEST6.sys.columns TC ON TC.object_id=OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionResult') AND TC.name=SC.name
         WHERE SC.object_id=OBJECT_ID('MULIA.dbo.PIP_T_InspectionResult') AND SC.is_computed=0 AND SC.system_type_id<>189
           AND TC.is_computed=0 AND TC.system_type_id<>189
         ORDER BY SC.column_id FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,1,N''
    );
    SELECT @ResultExpr = STUFF
    (
        (SELECT N',' + CASE
                WHEN SC.name='InspectionResultID' THEN N'RM.TargetInspectionResultID'
                WHEN SC.name='InspectionID' THEN N'IM.TargetInspectionID'
                WHEN SC.name='InspectionPointTransactionID' THEN N'PM.TargetPointTransactionID'
                ELSE N'S.'+QUOTENAME(SC.name) END
         FROM MULIA.sys.columns SC
         INNER JOIN MULIATEST6.sys.columns TC ON TC.object_id=OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionResult') AND TC.name=SC.name
         WHERE SC.object_id=OBJECT_ID('MULIA.dbo.PIP_T_InspectionResult') AND SC.is_computed=0 AND SC.system_type_id<>189
           AND TC.is_computed=0 AND TC.system_type_id<>189
         ORDER BY SC.column_id FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,1,N''
    );
    SET @ResultSQL=N'INSERT INTO MULIATEST6.dbo.PIP_T_InspectionResult ('+@ResultCols+N')
                    SELECT '+@ResultExpr+N'
                    FROM #SourceResults S
                    INNER JOIN #InspectionMap IM ON IM.SourceInspectionID=S.InspectionID
                    INNER JOIN #ResultMap RM ON RM.SourceInspectionResultID=S.InspectionResultID
                    LEFT JOIN #PointMap PM ON PM.SourcePointTransactionID=S.InspectionPointTransactionID
                    WHERE RM.NeedsInsert=1;';
    EXEC sp_executesql @ResultSQL;

    /* Result-value child rows keep the composite key but must use the new
       InspectionResultID. */
    DECLARE @ValueCols NVARCHAR(MAX), @ValueExpr NVARCHAR(MAX), @ValueSQL NVARCHAR(MAX);
    SELECT @ValueCols = STUFF
    (
        (SELECT N',' + QUOTENAME(SC.name)
         FROM MULIA.sys.columns SC
         INNER JOIN MULIATEST6.sys.columns TC ON TC.object_id=OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionResultValue') AND TC.name=SC.name
         WHERE SC.object_id=OBJECT_ID('MULIA.dbo.PIP_T_InspectionResultValue') AND SC.is_computed=0 AND SC.system_type_id<>189
           AND TC.is_computed=0 AND TC.system_type_id<>189
         ORDER BY SC.column_id FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,1,N''
    );
    SELECT @ValueExpr = STUFF
    (
        (SELECT N',' + CASE WHEN SC.name='InspectionResultID'
                            THEN N'RM.TargetInspectionResultID'
                            ELSE N'S.'+QUOTENAME(SC.name) END
         FROM MULIA.sys.columns SC
         INNER JOIN MULIATEST6.sys.columns TC ON TC.object_id=OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionResultValue') AND TC.name=SC.name
         WHERE SC.object_id=OBJECT_ID('MULIA.dbo.PIP_T_InspectionResultValue') AND SC.is_computed=0 AND SC.system_type_id<>189
           AND TC.is_computed=0 AND TC.system_type_id<>189
         ORDER BY SC.column_id FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,1,N''
    );
    SET @ValueSQL=N'INSERT INTO MULIATEST6.dbo.PIP_T_InspectionResultValue ('+@ValueCols+N')
                   SELECT '+@ValueExpr+N'
                   FROM #SourceResultValues S
                   INNER JOIN #ResultMap RM ON RM.SourceInspectionResultID=S.InspectionResultID
                   WHERE NOT EXISTS
                   (
                       SELECT 1 FROM MULIATEST6.dbo.PIP_T_InspectionResultValue T
                       WHERE T.InspectionResultID=RM.TargetInspectionResultID
                         AND T.ObjectIndex=S.ObjectIndex AND T.FieldName=S.FieldName
                   );';
    EXEC sp_executesql @ValueSQL;

    /* ---------------------- MAP AND COPY PHOTO METADATA ------------------ */
    CREATE TABLE #PhotoMap
    (
        SourceInspectionPhotoID BIGINT NOT NULL PRIMARY KEY,
        TargetInspectionPhotoID BIGINT NOT NULL,
        NeedsInsert BIT NOT NULL
    );

    INSERT INTO #PhotoMap(SourceInspectionPhotoID, TargetInspectionPhotoID, NeedsInsert)
    SELECT S.InspectionPhotoID, T.InspectionPhotoID, 0
    FROM #SourcePhotos S
    INNER JOIN #InspectionMap IM ON IM.SourceInspectionID=S.InspectionID
    LEFT JOIN #PointMap PM ON PM.SourcePointTransactionID=S.InspectionPointTransactionID
    INNER JOIN MULIATEST6.dbo.PIP_T_InspectionPhoto T
        ON T.InspectionID=IM.TargetInspectionID
       AND ISNULL(T.InspectionPointTransactionID,0)=ISNULL(PM.TargetPointTransactionID,0)
       AND T.SeqNo=S.SeqNo;

    DECLARE @MaxPhotoID BIGINT;
    SELECT @MaxPhotoID=ISNULL(MAX(InspectionPhotoID),0)
    FROM MULIATEST6.dbo.PIP_T_InspectionPhoto WITH (TABLOCKX, HOLDLOCK);

    ;WITH MissingPhoto AS
    (
        SELECT S.InspectionPhotoID,
               ROW_NUMBER() OVER (ORDER BY S.InspectionPhotoID) AS RowNo
        FROM #SourcePhotos S
        INNER JOIN #InspectionMap IM ON IM.SourceInspectionID=S.InspectionID
        LEFT JOIN #PointMap PM ON PM.SourcePointTransactionID=S.InspectionPointTransactionID
        WHERE NOT EXISTS
        (
            SELECT 1 FROM MULIATEST6.dbo.PIP_T_InspectionPhoto T
            WHERE T.InspectionID=IM.TargetInspectionID
              AND ISNULL(T.InspectionPointTransactionID,0)=ISNULL(PM.TargetPointTransactionID,0)
              AND T.SeqNo=S.SeqNo
        )
    )
    INSERT INTO #PhotoMap(SourceInspectionPhotoID, TargetInspectionPhotoID, NeedsInsert)
    SELECT InspectionPhotoID, @MaxPhotoID + RowNo, 1
    FROM MissingPhoto;

    DECLARE @PhotoCols NVARCHAR(MAX), @PhotoExpr NVARCHAR(MAX), @PhotoSQL NVARCHAR(MAX);
    SELECT @PhotoCols = STUFF
    (
        (SELECT N',' + QUOTENAME(SC.name)
         FROM MULIA.sys.columns SC
         INNER JOIN MULIATEST6.sys.columns TC ON TC.object_id=OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionPhoto') AND TC.name=SC.name
         WHERE SC.object_id=OBJECT_ID('MULIA.dbo.PIP_T_InspectionPhoto') AND SC.is_computed=0 AND SC.system_type_id<>189
           AND TC.is_computed=0 AND TC.system_type_id<>189
         ORDER BY SC.column_id FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,1,N''
    );
    SELECT @PhotoExpr = STUFF
    (
        (SELECT N',' + CASE
                WHEN SC.name='InspectionPhotoID' THEN N'PMAP.TargetInspectionPhotoID'
                WHEN SC.name='InspectionID' THEN N'IM.TargetInspectionID'
                WHEN SC.name='InspectionPointTransactionID' THEN N'PT.TargetPointTransactionID'
                ELSE N'S.'+QUOTENAME(SC.name) END
         FROM MULIA.sys.columns SC
         INNER JOIN MULIATEST6.sys.columns TC ON TC.object_id=OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionPhoto') AND TC.name=SC.name
         WHERE SC.object_id=OBJECT_ID('MULIA.dbo.PIP_T_InspectionPhoto') AND SC.is_computed=0 AND SC.system_type_id<>189
           AND TC.is_computed=0 AND TC.system_type_id<>189
         ORDER BY SC.column_id FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,1,N''
    );
    SET @PhotoSQL=N'INSERT INTO MULIATEST6.dbo.PIP_T_InspectionPhoto ('+@PhotoCols+N')
                   SELECT '+@PhotoExpr+N'
                   FROM #SourcePhotos S
                   INNER JOIN #InspectionMap IM ON IM.SourceInspectionID=S.InspectionID
                   INNER JOIN #PhotoMap PMAP ON PMAP.SourceInspectionPhotoID=S.InspectionPhotoID
                   LEFT JOIN #PointMap PT ON PT.SourcePointTransactionID=S.InspectionPointTransactionID
                   WHERE PMAP.NeedsInsert=1;';
    EXEC sp_executesql @PhotoSQL;

    /* ----------------------- COPY APPROVAL AUDIT HISTORY ----------------- */
    /* ApprovalEventID is a manually allocated BIGINT key (non-IDENTITY).
       Allocate fresh target IDs under an exclusive table lock in this same
       transaction. EntityID is translated to the new InspectionID.
       The email outbox is intentionally not copied. */
    CREATE TABLE #HistoryMap
    (
        SourceApprovalEventID BIGINT NOT NULL PRIMARY KEY,
        TargetApprovalEventID BIGINT NOT NULL,
        NeedsInsert BIT NOT NULL
    );

    DECLARE @MaxHistoryEventID BIGINT;
    SELECT @MaxHistoryEventID=ISNULL(MAX(ApprovalEventID),0)
    FROM MULIATEST6.dbo.PIP_T_InspectionApprovalHistory WITH (TABLOCKX, HOLDLOCK);

    ;WITH MissingHistory AS
    (
        SELECT S.ApprovalEventID,
               ROW_NUMBER() OVER (ORDER BY S.ApprovalEventID) AS RowNo
        FROM #SourceHistory S
        INNER JOIN #InspectionMap IM ON IM.SourceInspectionID=S.EntityID
        WHERE NOT EXISTS
        (
            SELECT 1
            FROM MULIATEST6.dbo.PIP_T_InspectionApprovalHistory T
            WHERE T.EntityType=S.EntityType
              AND T.EntityID=IM.TargetInspectionID
              AND T.CompanyID=S.CompanyID
              AND T.LocationID=S.LocationID
              AND ISNULL(T.SectionID,'')=ISNULL(S.SectionID,'')
              AND T.StageCode=S.StageCode
              AND T.ActionCode=S.ActionCode
              AND T.ActorEmployeeID=S.ActorEmployeeID
              AND T.ActionDate=S.ActionDate
              AND ISNULL(T.Remark,N'')=ISNULL(S.Remark,N'')
        )
    )
    INSERT INTO #HistoryMap(SourceApprovalEventID, TargetApprovalEventID, NeedsInsert)
    SELECT ApprovalEventID, @MaxHistoryEventID+RowNo, 1
    FROM MissingHistory;

    DECLARE @HistCols NVARCHAR(MAX), @HistExpr NVARCHAR(MAX), @HistSQL NVARCHAR(MAX);
    SELECT @HistCols = STUFF
    (
        (SELECT N',' + QUOTENAME(SC.name)
         FROM MULIA.sys.columns SC
         INNER JOIN MULIATEST6.sys.columns TC ON TC.object_id=OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionApprovalHistory') AND TC.name=SC.name
         WHERE SC.object_id=OBJECT_ID('MULIA.dbo.PIP_T_InspectionApprovalHistory')
           AND SC.is_computed=0 AND SC.system_type_id<>189
           AND TC.is_computed=0 AND TC.is_identity=0 AND TC.system_type_id<>189
         ORDER BY SC.column_id FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,1,N''
    );
    SELECT @HistExpr = STUFF
    (
        (SELECT N',' + CASE
                            WHEN SC.name='ApprovalEventID' THEN N'HM.TargetApprovalEventID'
                            WHEN SC.name='EntityID' THEN N'IM.TargetInspectionID'
                            ELSE N'S.'+QUOTENAME(SC.name) END
         FROM MULIA.sys.columns SC
         INNER JOIN MULIATEST6.sys.columns TC ON TC.object_id=OBJECT_ID('MULIATEST6.dbo.PIP_T_InspectionApprovalHistory') AND TC.name=SC.name
         WHERE SC.object_id=OBJECT_ID('MULIA.dbo.PIP_T_InspectionApprovalHistory')
           AND SC.is_computed=0 AND SC.system_type_id<>189
           AND TC.is_computed=0 AND TC.is_identity=0 AND TC.system_type_id<>189
         ORDER BY SC.column_id FOR XML PATH(''),TYPE).value('.','NVARCHAR(MAX)'),1,1,N''
    );
    SET @HistSQL=N'INSERT INTO MULIATEST6.dbo.PIP_T_InspectionApprovalHistory ('+@HistCols+N')
                  SELECT '+@HistExpr+N'
                  FROM #SourceHistory S
                  INNER JOIN #InspectionMap IM ON IM.SourceInspectionID=S.EntityID
                  INNER JOIN #HistoryMap HM ON HM.SourceApprovalEventID=S.ApprovalEventID
                  WHERE HM.NeedsInsert=1;';
    EXEC sp_executesql @HistSQL;

    COMMIT TRANSACTION;

    /* ------------------------------ RESULTS ------------------------------- */
    SELECT 'SUCCESS' AS ExecutionStatus,
           @CopyDate AS ApprovalDate,
           (SELECT COUNT(1) FROM #SourceHeader) AS SourceInspections,
           (SELECT COUNT(1) FROM #InspectionMap WHERE NeedsInsert=1) AS NewHeadersInserted,
           (SELECT COUNT(1) FROM #InspectionMap WHERE NeedsInsert=0) AS HeadersAlreadyExisted,
           (SELECT COUNT(1) FROM #PointMap WHERE NeedsInsert=1) AS NewPointTransactionsInserted,
           (SELECT COUNT(1) FROM #ResultMap WHERE NeedsInsert=1) AS NewInspectionResultsInserted,
           (SELECT COUNT(1) FROM #SourceResultValues) AS SourceResultValues,
           (SELECT COUNT(1) FROM #PhotoMap WHERE NeedsInsert=1) AS NewPhotoMetadataRowsInserted,
           (SELECT COUNT(1) FROM #HistoryMap WHERE NeedsInsert=1) AS NewApprovalHistoryRowsInserted,
           (SELECT COUNT(1) FROM #SourceHistory) AS SourceApprovalHistoryRows;

    SELECT M.SourceInspectionID, M.TargetInspectionID, H.ClientInspectionID,
           H.InspectionNo, H.CompanyID, H.LocationID, H.SectionID,
           H.InspectionTypeCode, H.InspectionTypeDetailCode,
           H.IDTemplate, H.IDVersion, H.IsApproved, H.ApprovedBy, H.ApprovedDate,
           H.ApprovalBatchID
    FROM #InspectionMap M
    INNER JOIN #SourceHeader H ON H.InspectionID=M.SourceInspectionID
    ORDER BY H.CompanyID, H.LocationID, H.SectionID, H.InspectionNo;

    SELECT 'PIP_T_Inspection_ApprovalBatch was not copied. New Chief batches can be created in MULIATEST6.' AS BatchNote,
           'PIP_T_InspectionEmailOutbox was not copied. No production email queue was duplicated.' AS EmailNote,
           'Photo metadata was copied; actual photo files were not copied by this SQL script.' AS PhotoNote;
END TRY

BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    DECLARE @ErrorMessage NVARCHAR(4000), @ErrorSeverity INT, @ErrorState INT;
    SELECT @ErrorMessage=ERROR_MESSAGE(), @ErrorSeverity=ERROR_SEVERITY(), @ErrorState=ERROR_STATE();
    RAISERROR(@ErrorMessage,@ErrorSeverity,@ErrorState);
END CATCH;
GO
