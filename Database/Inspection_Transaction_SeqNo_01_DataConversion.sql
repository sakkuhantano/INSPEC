/*
    INSPEC transaction key conversion - phase 1: data conversion only.
    SQL Server 2008 compatible.

    Run with INSPEC upload, approval actions, approval-email dispatch, and report
    generation stopped. This script DOES NOT drop or rename any existing column.
    It adds staging columns and fills the new per-InspectionID keys so that phase 2
    can be validated before the physical layout is changed.

    Target keys:
      PIP_T_InspectionPoint       (InspectionID, SeqNo)
      PIP_T_InspectionResult      (InspectionID, SeqNo)
      PIP_T_InspectionResultValue (InspectionID, InspectionResultSeqNo, ObjectIndex, FieldName)
      PIP_T_InspectionPhoto       (InspectionID, SeqNo) with optional InspectionPointSeqNo
      PIP_T_InspectionApprovalHistory (InspectionID, SeqNo)
      PIP_T_InspectionEmailOutbox  (InspectionID, ApprovalSeqNo) -> history (InspectionID, SeqNo)

    Photo SeqNo is rebuilt as a single sequence per InspectionID. The point link
    remains nullable for STANDARD inspection-level photos.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID('dbo.PIP_T_Inspection','U') IS NULL
   OR OBJECT_ID('dbo.PIP_T_InspectionPoint','U') IS NULL
   OR OBJECT_ID('dbo.PIP_T_InspectionResult','U') IS NULL
   OR OBJECT_ID('dbo.PIP_T_InspectionResultValue','U') IS NULL
   OR OBJECT_ID('dbo.PIP_T_InspectionPhoto','U') IS NULL
   OR OBJECT_ID('dbo.PIP_T_InspectionApprovalHistory','U') IS NULL
   OR OBJECT_ID('dbo.PIP_T_InspectionEmailOutbox','U') IS NULL
BEGIN
    RAISERROR('One or more required INSPEC transaction tables are missing. No conversion was performed.',16,1);
    RETURN;
END;

IF COL_LENGTH('dbo.PIP_T_InspectionPoint','InspectionPointTransactionID') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionResult','InspectionResultID') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionResult','InspectionPointTransactionID') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionResultValue','InspectionResultID') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionPhoto','InspectionPhotoID') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionPhoto','InspectionPointTransactionID') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionPhoto','SeqNo') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionApprovalHistory','ApprovalEventID') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionApprovalHistory','EntityID') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionEmailOutbox','ApprovalEventID') IS NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionEmailOutbox','EntityID') IS NULL
BEGIN
    RAISERROR('The current legacy key layout does not match this conversion script. Stop and inspect the actual table schema.',16,1);
    RETURN;
END;

IF COL_LENGTH('dbo.PIP_T_InspectionPoint','SeqNo') IS NOT NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionResult','SeqNo') IS NOT NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionResult','InspectionPointSeqNo') IS NOT NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionResultValue','InspectionID') IS NOT NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionResultValue','InspectionResultSeqNo') IS NOT NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionPhoto','InspectionPointSeqNo') IS NOT NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionApprovalHistory','InspectionID') IS NOT NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionApprovalHistory','SeqNo') IS NOT NULL
   OR COL_LENGTH('dbo.PIP_T_InspectionEmailOutbox','ApprovalSeqNo') IS NOT NULL
BEGIN
    RAISERROR('One or more target columns already exist. This is not a clean legacy layout; inspect before continuing.',16,1);
    RETURN;
END;

IF COL_LENGTH('dbo.PIP_T_InspectionPoint','SeqNo_New') IS NULL
        ALTER TABLE dbo.PIP_T_InspectionPoint ADD SeqNo_New INT NULL;

    IF COL_LENGTH('dbo.PIP_T_InspectionResult','SeqNo_New') IS NULL
        ALTER TABLE dbo.PIP_T_InspectionResult ADD SeqNo_New INT NULL;
    IF COL_LENGTH('dbo.PIP_T_InspectionResult','InspectionPointSeqNo_New') IS NULL
        ALTER TABLE dbo.PIP_T_InspectionResult ADD InspectionPointSeqNo_New INT NULL;

    IF COL_LENGTH('dbo.PIP_T_InspectionResultValue','InspectionID_New') IS NULL
        ALTER TABLE dbo.PIP_T_InspectionResultValue ADD InspectionID_New BIGINT NULL;
    IF COL_LENGTH('dbo.PIP_T_InspectionResultValue','InspectionResultSeqNo_New') IS NULL
        ALTER TABLE dbo.PIP_T_InspectionResultValue ADD InspectionResultSeqNo_New INT NULL;

    IF COL_LENGTH('dbo.PIP_T_InspectionPhoto','SeqNo_New') IS NULL
        ALTER TABLE dbo.PIP_T_InspectionPhoto ADD SeqNo_New INT NULL;
    IF COL_LENGTH('dbo.PIP_T_InspectionPhoto','InspectionPointSeqNo_New') IS NULL
        ALTER TABLE dbo.PIP_T_InspectionPhoto ADD InspectionPointSeqNo_New INT NULL;

    IF COL_LENGTH('dbo.PIP_T_InspectionApprovalHistory','InspectionID_New') IS NULL
        ALTER TABLE dbo.PIP_T_InspectionApprovalHistory ADD InspectionID_New BIGINT NULL;
    IF COL_LENGTH('dbo.PIP_T_InspectionApprovalHistory','SeqNo_New') IS NULL
        ALTER TABLE dbo.PIP_T_InspectionApprovalHistory ADD SeqNo_New INT NULL;

    IF COL_LENGTH('dbo.PIP_T_InspectionEmailOutbox','ApprovalSeqNo_New') IS NULL
        ALTER TABLE dbo.PIP_T_InspectionEmailOutbox ADD ApprovalSeqNo_New INT NULL;
GO

/* Staging columns must be committed as a separate batch. SQL Server compiles
   each batch before executing it; without GO, later UPDATE statements can fail
   with Invalid column name '*_New' even though ALTER TABLE appears above them. */
BEGIN TRY
    BEGIN TRANSACTION;

    /* A local point sequence is assigned in the old global-ID order. */
    ;WITH NumberedPoints AS
    (
        SELECT InspectionPointTransactionID,
               ROW_NUMBER() OVER
                   (PARTITION BY InspectionID ORDER BY InspectionPointTransactionID) AS NewSeqNo
        FROM dbo.PIP_T_InspectionPoint
    )
    UPDATE P
       SET SeqNo_New=CONVERT(INT,N.NewSeqNo)
    FROM dbo.PIP_T_InspectionPoint P
    JOIN NumberedPoints N
      ON N.InspectionPointTransactionID=P.InspectionPointTransactionID;

    /* Result SeqNo is unique inside one inspection; old IDs preserve insert order. */
    ;WITH NumberedResults AS
    (
        SELECT InspectionResultID,
               ROW_NUMBER() OVER
                   (PARTITION BY InspectionID ORDER BY InspectionResultID) AS NewSeqNo
        FROM dbo.PIP_T_InspectionResult
    )
    UPDATE R
       SET SeqNo_New=CONVERT(INT,N.NewSeqNo)
    FROM dbo.PIP_T_InspectionResult R
    JOIN NumberedResults N
      ON N.InspectionResultID=R.InspectionResultID;

    /* Resolve result -> point using both the owning inspection and the old point ID. */
    UPDATE R
       SET InspectionPointSeqNo_New=P.SeqNo_New
    FROM dbo.PIP_T_InspectionResult R
    JOIN dbo.PIP_T_InspectionPoint P
      ON P.InspectionID=R.InspectionID
     AND P.InspectionPointTransactionID=R.InspectionPointTransactionID
    WHERE R.InspectionPointTransactionID IS NOT NULL;

    /* Resolve child values -> parent result using the old result ID. */
    UPDATE V
       SET InspectionID_New=R.InspectionID,
           InspectionResultSeqNo_New=R.SeqNo_New
    FROM dbo.PIP_T_InspectionResultValue V
    JOIN dbo.PIP_T_InspectionResult R
      ON R.InspectionResultID=V.InspectionResultID;

    /* Photo SeqNo becomes unique per inspection, while point ownership is remapped. */
    UPDATE P
       SET InspectionPointSeqNo_New=TP.SeqNo_New
    FROM dbo.PIP_T_InspectionPhoto P
    JOIN dbo.PIP_T_InspectionPoint TP
      ON TP.InspectionID=P.InspectionID
     AND TP.InspectionPointTransactionID=P.InspectionPointTransactionID
    WHERE P.InspectionPointTransactionID IS NOT NULL;

    ;WITH NumberedPhotos AS
    (
        SELECT InspectionPhotoID,
               ROW_NUMBER() OVER
               (
                   PARTITION BY InspectionID
                   ORDER BY InspectionPhotoID
               ) AS NewSeqNo
        FROM dbo.PIP_T_InspectionPhoto
    )
    UPDATE P
       SET SeqNo_New=CONVERT(INT,N.NewSeqNo)
    FROM dbo.PIP_T_InspectionPhoto P
    JOIN NumberedPhotos N
      ON N.InspectionPhotoID=P.InspectionPhotoID;

    /* History event ordering remains exactly the old ApprovalEventID order,
       but the sequence restarts at 1 for every InspectionID. */
    ;WITH NumberedHistory AS
    (
        SELECT ApprovalEventID,EntityID,
               ROW_NUMBER() OVER
                   (PARTITION BY EntityID ORDER BY ApprovalEventID) AS NewSeqNo
        FROM dbo.PIP_T_InspectionApprovalHistory
    )
    UPDATE H
       SET InspectionID_New=H.EntityID,
           SeqNo_New=CONVERT(INT,N.NewSeqNo)
    FROM dbo.PIP_T_InspectionApprovalHistory H
    JOIN NumberedHistory N
      ON N.ApprovalEventID=H.ApprovalEventID;

    /* Outbox InspectionID is copied from legacy EntityID; ApprovalSeqNo maps the old ApprovalEventID. */
    UPDATE O
       SET ApprovalSeqNo_New=H.SeqNo_New
    FROM dbo.PIP_T_InspectionEmailOutbox O
    JOIN dbo.PIP_T_InspectionApprovalHistory H
      ON H.EntityID=O.EntityID
     AND H.ApprovalEventID=O.ApprovalEventID
    WHERE O.ApprovalEventID IS NOT NULL;

    /* Fail closed before any old key is removed. */
    IF EXISTS (SELECT 1 FROM dbo.PIP_T_InspectionPoint WHERE SeqNo_New IS NULL)
        RAISERROR('Point sequence conversion left NULL values.',16,1);
    IF EXISTS (SELECT 1 FROM dbo.PIP_T_InspectionResult WHERE SeqNo_New IS NULL)
        RAISERROR('Result sequence conversion left NULL values.',16,1);
    IF EXISTS
    (
        SELECT 1 FROM dbo.PIP_T_InspectionResult
        WHERE InspectionPointTransactionID IS NOT NULL
          AND InspectionPointSeqNo_New IS NULL
    )
        RAISERROR('One or more result rows reference a point that cannot be mapped.',16,1);
    IF EXISTS
    (
        SELECT 1 FROM dbo.PIP_T_InspectionResultValue
        WHERE InspectionID_New IS NULL OR InspectionResultSeqNo_New IS NULL
    )
        RAISERROR('One or more result-value rows reference a result that cannot be mapped.',16,1);
    IF EXISTS
    (
        SELECT 1 FROM dbo.PIP_T_InspectionPhoto
        WHERE SeqNo_New IS NULL
           OR (InspectionPointTransactionID IS NOT NULL AND InspectionPointSeqNo_New IS NULL)
    )
        RAISERROR('One or more photo rows cannot be mapped to the new keys.',16,1);
    IF EXISTS
    (
        SELECT 1 FROM dbo.PIP_T_InspectionApprovalHistory
        WHERE InspectionID_New IS NULL OR SeqNo_New IS NULL
    )
        RAISERROR('One or more approval-history rows cannot be mapped.',16,1);
    IF EXISTS
    (
        SELECT 1
        FROM dbo.PIP_T_InspectionEmailOutbox O
        WHERE O.ApprovalEventID IS NOT NULL
          AND O.ApprovalSeqNo_New IS NULL
    )
        RAISERROR('One or more email-outbox rows reference an approval event that cannot be mapped.',16,1);

    IF EXISTS
    (
        SELECT 1 FROM dbo.PIP_T_InspectionPoint
        GROUP BY InspectionID,SeqNo_New HAVING COUNT(*)>1
    )
        RAISERROR('Duplicate converted point keys were found.',16,1);
    IF EXISTS
    (
        SELECT 1 FROM dbo.PIP_T_InspectionResult
        GROUP BY InspectionID,SeqNo_New HAVING COUNT(*)>1
    )
        RAISERROR('Duplicate converted result keys were found.',16,1);
    IF EXISTS
    (
        SELECT 1 FROM dbo.PIP_T_InspectionResultValue
        GROUP BY InspectionID_New,InspectionResultSeqNo_New,ObjectIndex,FieldName
        HAVING COUNT(*)>1
    )
        RAISERROR('Duplicate converted result-value keys were found.',16,1);
    IF EXISTS
    (
        SELECT 1 FROM dbo.PIP_T_InspectionPhoto
        GROUP BY InspectionID,SeqNo_New HAVING COUNT(*)>1
    )
        RAISERROR('Duplicate converted photo keys were found.',16,1);
    IF EXISTS
    (
        SELECT 1 FROM dbo.PIP_T_InspectionApprovalHistory
        GROUP BY InspectionID_New,SeqNo_New HAVING COUNT(*)>1
    )
        RAISERROR('Duplicate converted approval-history keys were found.',16,1);

    /* Historical orphan approval rows are intentionally retained.
       They still receive InspectionID_New and SeqNo_New above. Do not require
       a matching PIP_T_Inspection row here: test/import databases may contain
       approval history whose inspection header was not imported. The target
       history key is self-contained; any parent FK must be omitted in phase 2
       if these orphan rows are to remain convertible. */

    COMMIT TRANSACTION;

    SELECT 'DATA_CONVERSION_OK' AS ConversionStatus,
           (SELECT COUNT_BIG(*) FROM dbo.PIP_T_InspectionPoint) AS PointRows,
           (SELECT COUNT_BIG(*) FROM dbo.PIP_T_InspectionResult) AS ResultRows,
           (SELECT COUNT_BIG(*) FROM dbo.PIP_T_InspectionResultValue) AS ResultValueRows,
           (SELECT COUNT_BIG(*) FROM dbo.PIP_T_InspectionPhoto) AS PhotoRows,
           (SELECT COUNT_BIG(*) FROM dbo.PIP_T_InspectionApprovalHistory) AS ApprovalHistoryRows,
           (SELECT COUNT_BIG(*)
              FROM dbo.PIP_T_InspectionApprovalHistory H
              LEFT JOIN dbo.PIP_T_Inspection I ON I.InspectionID=H.InspectionID_New
             WHERE I.InspectionID IS NULL) AS OrphanApprovalHistoryRows,
           (SELECT COUNT_BIG(*) FROM dbo.PIP_T_InspectionEmailOutbox) AS EmailOutboxRows;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    DECLARE @Err NVARCHAR(4000),@Sev INT,@State INT;
    SELECT @Err=ERROR_MESSAGE(),@Sev=ERROR_SEVERITY(),@State=ERROR_STATE();
    RAISERROR(@Err,@Sev,@State);
    RETURN;
END CATCH;
