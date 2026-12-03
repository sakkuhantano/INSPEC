
USE muliatest6;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

------------------------------------------------------------
-- 0 = PREVIEW SAJA (tidak ada perubahan permanen)
-- 1 = EKSEKUSI RESET
------------------------------------------------------------
DECLARE @Commit BIT;
SET @Commit = 0;

DECLARE @InspectionFrom DATETIME;
DECLARE @InspectionTo DATETIME;
DECLARE @LogFrom DATETIME;
DECLARE @LogTo DATETIME;

SET @InspectionFrom = CONVERT(DATETIME, '20261201', 112);
SET @InspectionTo   = DATEADD(DAY, 1, @InspectionFrom);

SET @LogFrom = CONVERT(DATETIME, '20261203', 112);
SET @LogTo   = DATEADD(DAY, 1, @LogFrom);

DECLARE @TargetBatch TABLE
(
    ApprovalBatchID BIGINT PRIMARY KEY,
    BatchNo VARCHAR(10),
    ProfitCenterNo VARCHAR(20)
);

DECLARE @ExpectedSection TABLE
(
    SectionID VARCHAR(10) PRIMARY KEY,
    ExpectedCount INT
);

INSERT INTO @ExpectedSection VALUES ('ELEC', 41);
INSERT INTO @ExpectedSection VALUES ('EPGD', 27);
INSERT INTO @ExpectedSection VALUES ('MECH', 28);
INSERT INTO @ExpectedSection VALUES ('HKAT', 590);
INSERT INTO @ExpectedSection VALUES ('PHKP', 177);

DECLARE @UpdatedInspectionRows INT;
DECLARE @DeletedBatchRows INT;
DECLARE @DeletedSectionLogRows INT;
DECLARE @DeletedRunLogRows INT;

BEGIN TRY

    BEGIN TRANSACTION;

    --------------------------------------------------------
    -- 1. VALIDASI DATABASE
    --------------------------------------------------------
    IF DB_NAME() <> 'muliatest6'
    BEGIN
        RAISERROR('RESET DIBATALKAN: Database bukan muliatest6.', 16, 1);
    END;

    IF OBJECT_ID('dbo.PIP_T_Inspection_ApprovalBatch', 'U') IS NULL
       OR OBJECT_ID('dbo.PIP_T_Inspection', 'U') IS NULL
       OR OBJECT_ID('dbo.INSPEC_SchedulerRunLog', 'U') IS NULL
       OR OBJECT_ID('dbo.INSPEC_SchedulerSectionLog', 'U') IS NULL
    BEGIN
        RAISERROR('RESET DIBATALKAN: Ada tabel yang tidak ditemukan.', 16, 1);
    END;

    --------------------------------------------------------
    -- 2. PASTIKAN SCHEDULER TIDAK SEDANG BERJALAN
    --------------------------------------------------------
    IF OBJECT_ID('dbo.INSPEC_SchedulerLock', 'U') IS NOT NULL
       AND EXISTS
       (
           SELECT 1
           FROM dbo.INSPEC_SchedulerLock
           WHERE LockID = 1
             AND LockToken IS NOT NULL
             AND LockUntil > GETDATE()
       )
    BEGIN
        RAISERROR('RESET DIBATALKAN: Scheduler masih memegang lock.', 16, 1);
    END;

    --------------------------------------------------------
    -- 3. PASTIKAN TIDAK ADA FK TAMBAHAN KE HEADER BATCH
    --------------------------------------------------------
    IF EXISTS
    (
        SELECT 1
        FROM sys.foreign_keys
        WHERE referenced_object_id =
              OBJECT_ID('dbo.PIP_T_Inspection_ApprovalBatch')
          AND parent_object_id <>
              OBJECT_ID('dbo.PIP_T_Inspection')
    )
    BEGIN
        RAISERROR('RESET DIBATALKAN: Ada tabel lain yang mereferensikan batch. Periksa FK terlebih dahulu.', 16, 1);
    END;

    --------------------------------------------------------
    -- 4. IDENTIFIKASI DUA BATCH PERCOBAAN
    --------------------------------------------------------
    INSERT INTO @TargetBatch
    (
        ApprovalBatchID,
        BatchNo,
        ProfitCenterNo
    )
    SELECT
        ApprovalBatchID,
        BatchNo,
        ProfitCenterNo
    FROM dbo.PIP_T_Inspection_ApprovalBatch
    WHERE ApprovalBatchID IN (1, 2);

    IF (SELECT COUNT(*) FROM @TargetBatch) <> 2
    BEGIN
        RAISERROR('RESET DIBATALKAN: Batch ID 1 dan 2 tidak ditemukan lengkap.', 16, 1);
    END;

    --------------------------------------------------------
    -- 5. VALIDASI HEADER BATCH
    -- Hanya boleh menghapus dua batch percobaan yang:
    -- Company I00024012 / Location R02
    -- ApprovedDate 01-Dec-2026
    -- Masih PENDING dan belum pernah mengirim email
    --------------------------------------------------------
    IF EXISTS
    (
        SELECT 1
        FROM dbo.PIP_T_Inspection_ApprovalBatch B
        WHERE B.ApprovalBatchID IN (1, 2)
          AND
          (
              B.CompanyID <> 'I00024012'
              OR B.LocationID <> 'R02'
              OR B.SectionID <> ''
              OR B.InspectionDate < @InspectionFrom
              OR B.InspectionDate >= @InspectionTo
              OR B.CreatedBy <> 'sa'
              OR B.BatchStatus <> 'PENDING'
              OR B.EmailStatus <> 'PENDING'
              OR B.SentDate IS NOT NULL
              OR B.EmailAttemptCount <> 0
              OR ISNULL(B.EmailTo, '') <> ''
              OR ISNULL(B.ReportSnapshotFolder, '') <> ''
              OR ISNULL(B.EmailError, '') <> ''
              OR ISNULL(B.ApprovedBy, '') <> ''
              OR B.ApprovedDate <> CONVERT(DATETIME, '19000101', 112)
              OR
              (
                  B.ApprovalBatchID = 1
                  AND
                  (
                      B.BatchNo <> '2026120001'
                      OR B.ProfitCenterNo <> 'PENG'
                  )
              )
              OR
              (
                  B.ApprovalBatchID = 2
                  AND
                  (
                      B.BatchNo <> '2026120002'
                      OR B.ProfitCenterNo <> 'PHKP'
                  )
              )
          )
    )
    BEGIN
        RAISERROR('RESET DIBATALKAN: Kondisi header batch tidak sesuai data percobaan yang diharapkan.', 16, 1);
    END;

    --------------------------------------------------------
    -- 6. VALIDASI JUMLAH INSPEKSI
    --------------------------------------------------------
    IF
    (
        SELECT COUNT(*)
        FROM dbo.PIP_T_Inspection
        WHERE ApprovalBatchID IN (1, 2)
    ) <> 863
    BEGIN
        RAISERROR('RESET DIBATALKAN: Jumlah inspeksi yang terhubung bukan 863.', 16, 1);
    END;

    IF EXISTS
    (
        SELECT 1
        FROM @ExpectedSection E
        WHERE
        (
            SELECT COUNT(*)
            FROM dbo.PIP_T_Inspection I
            WHERE I.ApprovalBatchID IN (1, 2)
              AND I.SectionID = E.SectionID
        ) <> E.ExpectedCount
    )
    OR EXISTS
    (
        SELECT 1
        FROM dbo.PIP_T_Inspection I
        WHERE I.ApprovalBatchID IN (1, 2)
          AND NOT EXISTS
          (
              SELECT 1
              FROM @ExpectedSection E
              WHERE E.SectionID = I.SectionID
          )
    )
    BEGIN
        RAISERROR('RESET DIBATALKAN: Distribusi inspeksi per Section berubah dari data percobaan.', 16, 1);
    END;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.PIP_T_Inspection I
        WHERE I.ApprovalBatchID IN (1, 2)
          AND
          (
              I.CompanyID <> 'I00024012'
              OR I.LocationID <> 'R02'
              OR I.ApprovedDate IS NULL
              OR I.ApprovedDate < @InspectionFrom
              OR I.ApprovedDate >= @InspectionTo
          )
    )
    BEGIN
        RAISERROR('RESET DIBATALKAN: Ada inspeksi di luar Company, Location atau ApprovedDate target.', 16, 1);
    END;

    --------------------------------------------------------
    -- 7. TAMPILKAN PREVIEW
    --------------------------------------------------------
    SELECT
        ApprovalBatchID,
        BatchNo,
        ProfitCenterNo
    FROM @TargetBatch
    ORDER BY ApprovalBatchID;

    SELECT
        SectionID,
        COUNT(*) AS InspectionsToReset
    FROM dbo.PIP_T_Inspection
    WHERE ApprovalBatchID IN (1, 2)
    GROUP BY SectionID
    ORDER BY SectionID;

    SELECT
        COUNT(*) AS SchedulerRunLogsToDelete
    FROM dbo.INSPEC_SchedulerRunLog
    WHERE StartedDate >= @LogFrom
      AND StartedDate < @LogTo;

    SELECT
        COUNT(*) AS SchedulerSectionLogsToDelete
    FROM dbo.INSPEC_SchedulerSectionLog
    WHERE LoggedDate >= @LogFrom
      AND LoggedDate < @LogTo;

    --------------------------------------------------------
    -- 8. MODE PREVIEW: BATALKAN TRANSAKSI
    --------------------------------------------------------
    IF @Commit = 0
    BEGIN
        ROLLBACK TRANSACTION;

        PRINT 'PREVIEW SELESAI. BELUM ADA DATA YANG DIUBAH.';
        PRINT 'Jika hasil preview benar, ubah @Commit menjadi 1.';

        RETURN;
    END;

    --------------------------------------------------------
    -- 9. LEPASKAN 863 INSPEKSI DARI BATCH
    -- Data inspeksi dan hasilnya tetap dipertahankan.
    --------------------------------------------------------
    UPDATE dbo.PIP_T_Inspection
    SET ApprovalBatchID = NULL,
        BatchNo = ''
    WHERE ApprovalBatchID IN (1, 2);

    SET @UpdatedInspectionRows = @@ROWCOUNT;

    IF @UpdatedInspectionRows <> 863
    BEGIN
        RAISERROR('RESET GAGAL: Jumlah inspeksi yang di-update bukan 863.', 16, 1);
    END;

    --------------------------------------------------------
    -- 10. HAPUS DUA HEADER BATCH
    --------------------------------------------------------
    DELETE B
    FROM dbo.PIP_T_Inspection_ApprovalBatch B
    INNER JOIN @TargetBatch T
        ON T.ApprovalBatchID = B.ApprovalBatchID;

    SET @DeletedBatchRows = @@ROWCOUNT;

    IF @DeletedBatchRows <> 2
    BEGIN
        RAISERROR('RESET GAGAL: Jumlah header batch yang dihapus bukan 2.', 16, 1);
    END;

    --------------------------------------------------------
    -- 11. HAPUS LOG SCHEDULER TANGGAL 03-DEC-2026
    --------------------------------------------------------
    DELETE FROM dbo.INSPEC_SchedulerSectionLog
    WHERE LoggedDate >= @LogFrom
      AND LoggedDate < @LogTo;

    SET @DeletedSectionLogRows = @@ROWCOUNT;

    DELETE FROM dbo.INSPEC_SchedulerRunLog
    WHERE StartedDate >= @LogFrom
      AND StartedDate < @LogTo;

    SET @DeletedRunLogRows = @@ROWCOUNT;

    --------------------------------------------------------
    -- 12. PASTIKAN RESET SELESAI
    --------------------------------------------------------
    IF EXISTS
    (
        SELECT 1
        FROM dbo.PIP_T_Inspection
        WHERE ApprovalBatchID IN (1, 2)
    )
    BEGIN
        RAISERROR('RESET GAGAL: Masih ada inspeksi yang terhubung ke batch lama.', 16, 1);
    END;

    COMMIT TRANSACTION;

    --------------------------------------------------------
    -- 13. HASIL RESET
    --------------------------------------------------------
    SELECT
        @UpdatedInspectionRows AS InspectionsReleased,
        @DeletedBatchRows AS BatchHeadersDeleted,
        @DeletedSectionLogRows AS SchedulerSectionLogsDeleted,
        @DeletedRunLogRows AS SchedulerRunLogsDeleted,
        'RESET SUCCESS' AS ResetStatus;

END TRY
BEGIN CATCH

    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    DECLARE @ErrorMessage NVARCHAR(4000);
    SELECT @ErrorMessage = ERROR_MESSAGE();

    RAISERROR(@ErrorMessage, 16, 1);

END CATCH;
GO
