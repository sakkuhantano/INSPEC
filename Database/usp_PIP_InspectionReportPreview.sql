IF OBJECT_ID('dbo.usp_PIP_InspectionReportPreview','P') IS NULL
    EXEC('CREATE PROCEDURE dbo.usp_PIP_InspectionReportPreview AS RETURN 0;');
GO
ALTER PROCEDURE [dbo].[usp_PIP_InspectionReportPreview]  
    @InspectionIDs NVARCHAR(MAX),  
    @CompanyID NVARCHAR(100),  
    @LocationID NVARCHAR(100)  
AS  
BEGIN  
    SET NOCOUNT ON;  
  
    IF NULLIF(LTRIM(RTRIM(@CompanyID)), N'') IS NULL  
       OR NULLIF(LTRIM(RTRIM(@LocationID)), N'') IS NULL  
    BEGIN  
        RAISERROR(N'CompanyID dan LocationID wajib diisi.', 16, 1);  
        RETURN;  
    END;  
  
    IF NULLIF(LTRIM(RTRIM(@InspectionIDs)), N'') IS NULL  
    BEGIN  
        RAISERROR(N'Pilih minimal satu InspectionID.', 16, 1);  
        RETURN;  
    END;  
  
    -- Parse ID numerik dari DataTable checkbox, kompatibel SQL Server 2008/2012.  
    -- Hindari SQL dinamis dan validasi semua ID sebelum dipakai dalam JOIN.  
    DECLARE @Remaining NVARCHAR(MAX);  
    DECLARE @CurrentId NVARCHAR(100);  
    DECLARE @NumericId BIGINT;  
    DECLARE @Comma INT;  
  
    CREATE TABLE #Ids (InspectionID BIGINT NOT NULL PRIMARY KEY);  
    SET @Remaining = REPLACE(REPLACE(@InspectionIDs, CHAR(13), N','), CHAR(10), N',') + N',';  
  
    WHILE LEN(@Remaining) > 0  
    BEGIN  
        SET @Comma = CHARINDEX(N',', @Remaining);  
        IF @Comma = 0 BREAK;  
  
        SET @CurrentId = LTRIM(RTRIM(SUBSTRING(@Remaining, 1, @Comma - 1)));  
        SET @Remaining = SUBSTRING(@Remaining, @Comma + 1, LEN(@Remaining));  
  
        IF LEN(@CurrentId) = 0 OR LEN(@CurrentId) > 19 OR  
           @CurrentId LIKE N'%[^0-9]%'  
        BEGIN  
            RAISERROR(N'InspectionID harus berupa angka positif.', 16, 1);  
            RETURN;  
        END;  
  
        BEGIN TRY  
            SET @NumericId = CONVERT(BIGINT, @CurrentId);  
        END TRY  
        BEGIN CATCH  
            RAISERROR(N'InspectionID melampaui rentang BIGINT.', 16, 1);  
            RETURN;  
        END CATCH;  
  
        IF @NumericId <= 0  
        BEGIN  
            RAISERROR(N'InspectionID harus lebih besar dari nol.', 16, 1);  
            RETURN;  
        END;  
  
        IF NOT EXISTS (SELECT 1 FROM #Ids WHERE InspectionID = @NumericId)  
            INSERT INTO #Ids (InspectionID) VALUES (@NumericId);  
    END;  
  
    IF NOT EXISTS (SELECT 1 FROM #Ids)  
    BEGIN  
        RAISERROR(N'Tidak ada InspectionID yang valid.', 16, 1);  
        RETURN;  
    END;  
  
    --IF (SELECT COUNT(*) FROM #Ids) > 500  
    --BEGIN  
    --    RAISERROR(N'Maksimal 500 InspectionID per ekspor.', 16, 1);  
    --    RETURN;  
    --END;  
  
    SELECT  
        -- h.* memungkinkan GroupingBy memakai kolom lain dari PIP_T_Inspection  
        -- tanpa perlu menambah kolom per nama konfigurasi. Scope tetap dibatasi #Ids.  
        h.*,  
        -- V8.18: nama master untuk tampilan; kolom transaksi asli tetap utuh  
        -- agar GroupingBy dan identitas hasil tidak berubah.  
        cfg.MasterInspectionTypeName,  
        CASE WHEN schedule.ScheduleCount = 1 THEN schedule.MasterInspectionTypeDetailName  
             ELSE NULL END AS MasterInspectionTypeDetailName,  
        cfg.MasterCount, cfg.MinLayout, cfg.MaxLayout,  
        cfg.MaxLayout AS ReportLayout,  
        cfg.GroupingBy AS GroupingBy,  
        -- NONE untuk V + TIME_MATRIX ditampilkan sebagai SECTION secara otomatis.  
        -- Nilai master TIDAK diubah dan mode H/V standar/T tetap sesuai aslinya.  
        CASE WHEN cfg.MaxLayout = N'V'  
                  AND COALESCE(NULLIF(cfg.ReportMode, N''), N'STANDARD') = N'TIME_MATRIX'  
                  AND COALESCE(NULLIF(cfg.ChecklistHeaderMode, N''), N'NONE') = N'NONE'  
             THEN N'SECTION'  
             ELSE COALESCE(NULLIF(cfg.ChecklistHeaderMode, N''), N'NONE')  
        END AS ChecklistHeaderMode,  
        COALESCE(NULLIF(cfg.ReportMode, N''), N'STANDARD') AS ReportMode,  
        -- Alias OperationalStartTime hanya HASIL PERHITUNGAN query, bukan kolom fisik.  
        -- Ambil jam PERTAMA dari d.ScheduleTime master DETAIL yang sesuai.  
        -- Contoh: '20:00;23:00;02:00;06:00' -> mulai '20:00'.  
        -- Jam kolom Excel tetap dari h.ScheduledTime transaksi.  
        CASE WHEN cfg.MaxLayout = N'V'  
             AND COALESCE(NULLIF(cfg.ReportMode, N''), N'STANDARD') = N'TIME_MATRIX'  
             THEN firstSchedule.FirstScheduleTime ELSE NULL END AS OperationalStartTime,  
        CASE WHEN cfg.MaxLayout = N'V'  
                  AND COALESCE(NULLIF(cfg.ReportMode, N''), N'STANDARD') = N'TIME_MATRIX'  
             THEN schedule.ScheduleCount ELSE 0 END AS DetailScheduleCount,  
        ver.VersionCount,  
        ver.VersionRemark1Required, ver.VersionRemark1Text,  
        ver.VersionRemark2Required, ver.VersionRemark2Text  
    INTO #Headers  
    FROM dbo.PIP_T_Inspection AS h  
    INNER JOIN #Ids AS n  
        ON n.InspectionID = h.InspectionID  
    CROSS APPLY  
    (  
        SELECT COUNT(*) AS MasterCount,  
               MAX(NULLIF(LTRIM(RTRIM(CONVERT(NVARCHAR(4000), m.InspectionTypeName))), N''))  
                    AS MasterInspectionTypeName,  
               MIN(UPPER(LTRIM(RTRIM(m.ReportLayout)))) AS MinLayout,  
               MAX(UPPER(LTRIM(RTRIM(m.ReportLayout)))) AS MaxLayout,  
               -- GroupingBy berisi nama kolom header, dipisahkan titik koma (;).  
               -- Tidak pernah dipakai sebagai SQL dinamis (aman dari injection).  
               MAX(CAST(m.GroupingBy AS NVARCHAR(4000))) AS GroupingBy,  
               MAX(UPPER(LTRIM(RTRIM(CONVERT(NVARCHAR(20), m.ChecklistHeaderMode)))))  
                    AS ChecklistHeaderMode,  
               MAX(UPPER(LTRIM(RTRIM(CONVERT(NVARCHAR(20), m.ReportMode)))))  
                    AS ReportMode  
        FROM dbo.PIP_M_InspectionType AS m  
        WHERE m.InspectionTypeCode = h.InspectionTypeCode  
        -- Jika PIP_M_InspectionType memang punya kolom CompanyID / LocationID,  
        -- aktifkan pembatasan di bawah sesuai struktur database asli:  
        -- AND m.CompanyID = h.CompanyID  
        -- AND m.LocationID = h.LocationID  
    ) AS cfg  
    -- Satu detail master dipilih dari tipe, kode detail, company, dan location  
    -- transaksi. COUNT(*) membantu menangkap master yang hilang/duplikat.  
    OUTER APPLY  
    (  
        SELECT COUNT(*) AS ScheduleCount,  
               MAX(CONVERT(NVARCHAR(4000), d.ScheduleTime)) AS ScheduleText,  
               MAX(NULLIF(LTRIM(RTRIM(CONVERT(NVARCHAR(4000), d.InspectionTypeDetailName))), N''))  
                    AS MasterInspectionTypeDetailName  
        FROM dbo.PIP_M_InspectionTypeDetail AS d  
        WHERE d.InspectionTypeCode = h.InspectionTypeCode  
          AND d.InspectionTypeDetailCode = h.InspectionTypeDetailCode  
          AND d.CompanyID = h.CompanyID  
          AND d.LocationID = h.LocationID  
    ) AS schedule  
    OUTER APPLY  
    (  
        -- Ambil token PERTAMA, bukan MIN(jam).  
        -- Jika jadwal melintasi hari: 20:00;23:00;02:00 -> 20:00.  
        SELECT LTRIM(RTRIM(LEFT(  
               COALESCE(schedule.ScheduleText, N''),  
               CHARINDEX(N';', COALESCE(schedule.ScheduleText, N'') + N';') - 1)))  
               AS FirstScheduleTime  
    ) AS firstSchedule  
    -- Metadata judul kolom T berasal dari VERSION yang digunakan transaksi,  
    -- bukan dari item maupun hasil transaksi. H/V tidak diubah.  
    OUTER APPLY  
    (  
        SELECT COUNT(*) AS VersionCount,  
               MAX(CASE WHEN v.IsRemark1Required = 1 THEN 1 ELSE 0 END)  
                   AS VersionRemark1Required,  
               MAX(LTRIM(RTRIM(CONVERT(NVARCHAR(100), v.Remark1Text))))  
                   AS VersionRemark1Text,  
               MAX(CASE WHEN v.IsRemark2Required = 1 THEN 1 ELSE 0 END)  
                   AS VersionRemark2Required,  
               MAX(LTRIM(RTRIM(CONVERT(NVARCHAR(100), v.Remark2Text))))  
                   AS VersionRemark2Text  
        FROM dbo.PIP_M_CheckListWOPM_Version AS v  
        WHERE v.IDVersion = h.IDVersion  
          AND v.IDTemplate = h.IDTemplate  
    ) AS ver  
    WHERE h.CompanyID = @CompanyID  
      AND h.LocationID = @LocationID;  
  
    -- Setiap InspectionID yang diminta harus ditemukan dalam scope Company/Location.  
    IF EXISTS  
    (  
        SELECT 1  
    FROM #Ids AS n  
        LEFT JOIN #Headers AS h ON h.InspectionID = n.InspectionID  
        GROUP BY n.InspectionID  
        HAVING COUNT(h.InspectionID) <> 1  
    )  
    BEGIN  
        RAISERROR(N'Ada InspectionID yang tidak ditemukan atau tidak sesuai Company/Location.', 16, 1);  
        RETURN;  
    END;  
  
    IF EXISTS  
    (  
        SELECT 1 FROM #Headers  
        WHERE MasterCount <> 1  
           OR MinLayout IS NULL  
           OR MinLayout <> MaxLayout  
           OR ReportLayout NOT IN (N'H', N'V', N'T')  
           OR ChecklistHeaderMode NOT IN (N'NONE', N'SECTION', N'AUTO')  
    )  
    BEGIN  
        RAISERROR(N'Master InspectionType tidak unik/tidak ditemukan atau ReportLayout bukan H/V/T; periksa master dan scope.', 16, 1);  
        RETURN;  
    END;  
  
    -- Diagnostik terpisah agar penyebab kegagalan TIME_MATRIX dapat langsung  
    -- ditemukan dari InspectionID; jangan menebak atau menambah kolom database.  
    DECLARE @MatrixError NVARCHAR(2047);  
  
    IF EXISTS (SELECT 1 FROM #Headers  
               WHERE ReportMode NOT IN (N'STANDARD', N'TIME_MATRIX'))  
    BEGIN  
        SELECT TOP (1) @MatrixError =  
            N'InspectionID=' + CONVERT(NVARCHAR(30), InspectionID) +  
            N': ReportMode tidak dikenal: ' + COALESCE(ReportMode, N'(NULL)')  
        FROM #Headers WHERE ReportMode NOT IN (N'STANDARD', N'TIME_MATRIX')  
        ORDER BY InspectionID;  
        RAISERROR(@MatrixError, 16, 1);  
        RETURN;  
    END;  
  
    IF EXISTS (SELECT 1 FROM #Headers  
               WHERE ReportMode = N'TIME_MATRIX' AND ReportLayout NOT IN (N'H', N'V'))  
    BEGIN  
        SELECT TOP (1) @MatrixError =  
            N'InspectionID=' + CONVERT(NVARCHAR(30), InspectionID) +  
            N': TIME_MATRIX hanya berlaku untuk ReportLayout H atau V (saat ini ' +  
            COALESCE(ReportLayout, N'(NULL)') + N').'   
        FROM #Headers WHERE ReportMode = N'TIME_MATRIX' AND ReportLayout NOT IN (N'H', N'V')  
        ORDER BY InspectionID;  
        RAISERROR(@MatrixError, 16, 1);  
        RETURN;  
    END;  
  
    -- Join tepat satu master detail untuk transaksi yang dipilih.  
    IF EXISTS (SELECT 1 FROM #Headers  
               WHERE ReportLayout = N'V' AND ReportMode = N'TIME_MATRIX' AND DetailScheduleCount <> 1)  
    BEGIN  
        SELECT TOP (1) @MatrixError =  
            N'InspectionID=' + CONVERT(NVARCHAR(30), InspectionID) +  
            N': Master PIP_M_InspectionTypeDetail tidak cocok/duplikat (jumlah=' +  
            CONVERT(NVARCHAR(15), DetailScheduleCount) +  
            N'). Periksa TypeCode, DetailCode, CompanyID, LocationID. DetailCode=' +  
            COALESCE(InspectionTypeDetailCode, N'(NULL)')  
        FROM #Headers  
        WHERE ReportLayout = N'V' AND ReportMode = N'TIME_MATRIX' AND DetailScheduleCount <> 1  
        ORDER BY InspectionID;  
        RAISERROR(@MatrixError, 16, 1);  
        RETURN;  
    END;  
  
    -- ScheduleTime master berupa jadwal yang dipisahkan titik koma,  
    -- sedangkan ScheduledTime transaksi berisi satu jam inspeksi.  
    IF EXISTS (SELECT 1 FROM #Headers  
               WHERE ReportLayout = N'V' AND ReportMode = N'TIME_MATRIX' AND  
                 NULLIF(LTRIM(RTRIM(OperationalStartTime)), N'') IS NULL)  
    BEGIN  
        SELECT TOP (1) @MatrixError =  
            N'InspectionID=' + CONVERT(NVARCHAR(30), InspectionID) +  
            N': ScheduleTime master detail kosong/tidak memiliki jam pertama.'  
        FROM #Headers WHERE ReportLayout = N'V' AND ReportMode = N'TIME_MATRIX' AND  
            NULLIF(LTRIM(RTRIM(OperationalStartTime)), N'') IS NULL  
        ORDER BY InspectionID;  
        RAISERROR(@MatrixError, 16, 1);  
        RETURN;  
    END;  
  
    IF EXISTS (SELECT 1 FROM #Headers  
               WHERE ReportLayout = N'V' AND ReportMode = N'TIME_MATRIX' AND  
                 NULLIF(LTRIM(RTRIM(CONVERT(NVARCHAR(30), ScheduledTime))), N'') IS NULL)  
    BEGIN  
        SELECT TOP (1) @MatrixError =  
            N'InspectionID=' + CONVERT(NVARCHAR(30), InspectionID) +  
            N': PIP_T_Inspection.ScheduledTime transaksi kosong.'  
        FROM #Headers WHERE ReportLayout = N'V' AND ReportMode = N'TIME_MATRIX' AND  
            NULLIF(LTRIM(RTRIM(CONVERT(NVARCHAR(30), ScheduledTime))), N'') IS NULL  
        ORDER BY InspectionID;  
        RAISERROR(@MatrixError, 16, 1);  
        RETURN;  
    END;  
  
    IF EXISTS  
    (  
        SELECT 1 FROM #Headers  
        WHERE NULLIF(LTRIM(RTRIM(InspectionTypeCode)), N'') IS NULL  
    )  
    OR (SELECT COUNT(DISTINCT UPPER(LTRIM(RTRIM(InspectionTypeCode)))) FROM #Headers) <> 1  
    BEGIN  
        RAISERROR(N'InspectionTypeCode berbeda. Semua pilihan harus satu tipe.', 16, 1);  
        RETURN;  
    END;  
  
    IF EXISTS  
    (  
        SELECT 1 FROM #Headers  
        WHERE (ReportLayout IN (N'H', N'V') AND ReportMode = N'STANDARD')  
          AND (NULLIF(LTRIM(RTRIM(InspectionTypeDetailCode)), N'') IS NULL  
            OR NULLIF(LTRIM(RTRIM(InspectionTypeDetailName)), N'') IS NULL)  
    )  
    BEGIN  
        RAISERROR(N'InspectionTypeDetailCode/Name wajib terisi.', 16, 1);  
        RETURN;  
    END;  
  
    --IF EXISTS  
    --(  
    --    SELECT 1 FROM #Headers  
    --    WHERE (ReportLayout IN (N'H', N'V') AND ReportMode = N'STANDARD')  
    --    GROUP BY CompanyID, LocationID, InspectionTypeCode, InspectionTypeDetailCode  
    --    HAVING COUNT(DISTINCT LTRIM(RTRIM(InspectionTypeDetailName))) > 1  
    --)  
    --BEGIN  
    --    RAISERROR(N'Detail Code sama tetapi Detail Name berbeda.', 16, 1);  
    --    RETURN;  
    --END;  
  
    -- V8.18: judul diambil dari master, bukan nama snapshot transaksi.  
    -- Tetap wajib satu judul yang tidak kosong; kode tipe tetap divalidasi C#.  
    IF EXISTS (  
        SELECT 1 FROM #Headers  
        WHERE NULLIF(LTRIM(RTRIM(MasterInspectionTypeName)), N'') IS NULL  
    ) OR (SELECT COUNT(DISTINCT LTRIM(RTRIM(MasterInspectionTypeName))) FROM #Headers) <> 1  
    BEGIN  
        RAISERROR(N'InspectionTypeName master berbeda/kosong. Export ditolak.', 16, 1);  
        RETURN;  
    END;  
  
    -- Perbedaan IDVersion BOLEH dan tidak memecah sheet kecuali disebut dalam GroupingBy.  
    IF EXISTS (  
        SELECT 1 FROM #Headers  
        WHERE NULLIF(LTRIM(RTRIM(CONVERT(NVARCHAR(100), IDVersion))), N'') IS NULL  
    )  
    BEGIN  
        RAISERROR(N'IDVersion transaksi tidak boleh kosong.', 16, 1);  
        RETURN;  
    END;  
  
    -- T: kolom Remark hanya muncul jika flag versi = 1.  
    -- Jika aktif, judul RemarkText WAJIB terisi; jangan buat header kosong.  
    --IF EXISTS  
    --(  
    --    SELECT 1 FROM #Headers  
    --    WHERE ReportLayout = N'T'  
    --      AND (VersionCount <> 1  
    --           OR VersionRemark1Required IS NULL  
    --           OR VersionRemark2Required IS NULL  
    --           OR (VersionRemark1Required = 1 AND  
    --               NULLIF(LTRIM(RTRIM(VersionRemark1Text)), N'') IS NULL)  
    --           OR (VersionRemark2Required = 1 AND  
    --               NULLIF(LTRIM(RTRIM(VersionRemark2Text)), N'') IS NULL))  
    --)  
    --BEGIN  
    --    RAISERROR(N'Konfigurasi Version T tidak valid. Jika flag RemarkRequired = 1, RemarkText wajib terisi.', 16, 1);  
    --    RETURN;  
    --END;  
  
    -- UNIT MASTER: semua Lift/Floor yang terdaftar, walaupun belum punya transaksi.  
    -- Asumsi struktur master memiliki CompanyID, LocationID dan kolom code/name  
    -- seperti yang dijelaskan pada rancangan database. Cocokkan dengan DDL asli.  
    SELECT DISTINCT  
           m.ID AS MasterDetailID, -- Urutan sesuai ID pada PIP_M_InspectionTypeDetail  
           m.InspectionTypeCode,  
           m.InspectionTypeDetailCode,  
           -- Jika nama master kosong, tampilkan kode agar unit tidak hilang.  
           COALESCE(NULLIF(LTRIM(RTRIM(m.InspectionTypeDetailName)), N''),  
                    m.InspectionTypeDetailCode) AS InspectionTypeDetailName  
    INTO #MasterUnits  
    FROM dbo.PIP_M_InspectionTypeDetail AS m  
    INNER JOIN (SELECT DISTINCT InspectionTypeCode FROM #Headers) AS t  
        ON t.InspectionTypeCode = m.InspectionTypeCode  
    WHERE m.CompanyID = @CompanyID  
      AND m.LocationID = @LocationID  
      AND NULLIF(LTRIM(RTRIM(m.InspectionTypeDetailCode)), N'') IS NOT NULL;  
  
    IF EXISTS (SELECT 1 FROM #Headers WHERE (ReportLayout IN (N'H', N'V') AND ReportMode = N'STANDARD'))  
       AND NOT EXISTS (SELECT 1 FROM #MasterUnits)  
    BEGIN  
        RAISERROR(N'Master InspectionTypeDetail kosong untuk type/company/location terpilih.', 16, 1);  
        RETURN;  
    END;  
  
    -- Validasi unit standar tidak berlaku untuk T maupun H/V TIME_MATRIX.  
    -- Periksa duplikat unit hanya saat H/V STANDARD memakainya.  
    IF EXISTS (SELECT 1 FROM #Headers  
               WHERE ReportLayout IN (N'H', N'V') AND ReportMode = N'STANDARD')  
       AND EXISTS (  
        SELECT 1 FROM #MasterUnits  
        GROUP BY InspectionTypeCode, InspectionTypeDetailCode  
        HAVING COUNT(*) > 1  
    )  
    BEGIN  
        RAISERROR(N'Master DetailCode memiliki beberapa DetailName. Periksa master.', 16, 1);  
        RETURN;  
    END;  
  
    -- Jangan kehilangan hasil transaksi: semua DetailCode terpilih wajib ada di master.  
    IF EXISTS (  
        SELECT 1 FROM #Headers AS h  
        LEFT JOIN #MasterUnits AS m  
          ON m.InspectionTypeCode = h.InspectionTypeCode  
         AND m.InspectionTypeDetailCode = h.InspectionTypeDetailCode  
        WHERE (h.ReportLayout IN (N'H', N'V') AND h.ReportMode = N'STANDARD')  
          AND m.InspectionTypeDetailCode IS NULL  
    )  
    BEGIN  
        RAISERROR(N'DetailCode transaksi tidak ditemukan pada master InspectionTypeDetail.', 16, 1);  
        RETURN;  
    END;  
  
    /*
       REPEAT TIME variance / MTD:
       - TIME child pertama berdasarkan DisplayOrder = Start.
       - TIME child kedua berdasarkan DisplayOrder = End.
       - Start/End dipasangkan dengan InspectionResultSeqNo + ObjectIndex.
       - End < Start berarti End terjadi pada hari berikutnya.
       - MTD = jumlah durasi sejak tanggal 1 bulan transaksi sampai tanggal inspeksi.
    */
    SELECT DISTINCT F.IDItem,F.IDRepeat,F.DisplayOrder
    INTO #TimeFields
    FROM dbo.PIP_M_CheckListWOPM_ItemRepeatField F
    INNER JOIN dbo.PIP_M_CheckListWOPM_Item I
        ON I.IDItem=F.IDItem AND I.ItemType=N'REPEAT'
    INNER JOIN dbo.PIP_M_CheckListWOPM_ItemRepeat C ON C.IDItem=F.IDItem AND C.IsCalculateVarMtd=1
    INNER JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
    INNER JOIN #Headers H ON H.IDVersion=S.IDVersion
    WHERE UPPER(LTRIM(RTRIM(ISNULL(F.FieldType,N''))))=N'TIME';

    IF EXISTS
    (
        SELECT IDItem
        FROM #TimeFields
        GROUP BY IDItem
        HAVING COUNT(*)>2
    )
    BEGIN
        DECLARE @TimePairError NVARCHAR(2047);
        SELECT TOP 1 @TimePairError=
            N'REPEAT IDItem=' + CONVERT(NVARCHAR(20),IDItem) +
            N' memiliki lebih dari dua child TIME. Variance/MTD memerlukan dua field TIME: Start (DisplayOrder pertama) dan End (DisplayOrder kedua).'
        FROM #TimeFields
        GROUP BY IDItem
        HAVING COUNT(*)>2
        ORDER BY IDItem;
        RAISERROR(@TimePairError,16,1);
        RETURN;
    END;

    CREATE TABLE #TimeItemPair
    (
        IDItem INT NOT NULL PRIMARY KEY,
        StartIDRepeat INT NOT NULL,
        EndIDRepeat INT NOT NULL
    );

    ;WITH OrderedTimeFields AS
    (
        SELECT IDItem,IDRepeat,
               COUNT(*) OVER (PARTITION BY IDItem) AS TimeFieldCount,
               ROW_NUMBER() OVER (PARTITION BY IDItem ORDER BY DisplayOrder,IDRepeat) AS FieldOrder
        FROM #TimeFields
    )
    INSERT #TimeItemPair(IDItem,StartIDRepeat,EndIDRepeat)
    SELECT IDItem,
           MAX(CASE WHEN FieldOrder=1 THEN IDRepeat END),
           MAX(CASE WHEN FieldOrder=2 THEN IDRepeat END)
    FROM OrderedTimeFields
    WHERE TimeFieldCount=2
    GROUP BY IDItem;

    CREATE TABLE #TimeItemDuration
    (
        InspectionID BIGINT NOT NULL,
        IDItem INT NOT NULL,
        DurationMinutes BIGINT NOT NULL,
        PRIMARY KEY(InspectionID,IDItem)
    );

    ;WITH RepeatObjectDuration AS
    (
        SELECT R.InspectionID,R.IDItem,
               CASE WHEN T.EndMinutes>=T.StartMinutes
                    THEN T.EndMinutes-T.StartMinutes
                    ELSE T.EndMinutes+1440-T.StartMinutes
               END AS DurationMinutes
        FROM dbo.PIP_T_InspectionResult R
        INNER JOIN dbo.PIP_T_Inspection H ON H.InspectionID=R.InspectionID
        INNER JOIN #TimeItemPair P ON P.IDItem=R.IDItem
        INNER JOIN dbo.PIP_T_InspectionResultValue SV
            ON SV.InspectionID=R.InspectionID
           AND SV.InspectionResultSeqNo=R.SeqNo
           AND SV.FieldName=CONVERT(VARCHAR(11),P.StartIDRepeat)
        INNER JOIN dbo.PIP_T_InspectionResultValue EV
            ON EV.InspectionID=R.InspectionID
           AND EV.InspectionResultSeqNo=R.SeqNo
           AND EV.ObjectIndex=SV.ObjectIndex
           AND EV.FieldName=CONVERT(VARCHAR(11),P.EndIDRepeat)
        CROSS APPLY
        (
            SELECT
                CASE WHEN LEN(LTRIM(RTRIM(SV.Value)))=5
                       AND LTRIM(RTRIM(SV.Value)) LIKE '[0-2][0-9]:[0-5][0-9]'
                       AND LEFT(LTRIM(RTRIM(SV.Value)),2) BETWEEN '00' AND '23'
                     THEN CONVERT(INT,LEFT(LTRIM(RTRIM(SV.Value)),2))*60
                          +CONVERT(INT,RIGHT(LTRIM(RTRIM(SV.Value)),2))
                END AS StartMinutes,
                CASE WHEN LEN(LTRIM(RTRIM(EV.Value)))=5
                       AND LTRIM(RTRIM(EV.Value)) LIKE '[0-2][0-9]:[0-5][0-9]'
                       AND LEFT(LTRIM(RTRIM(EV.Value)),2) BETWEEN '00' AND '23'
                     THEN CONVERT(INT,LEFT(LTRIM(RTRIM(EV.Value)),2))*60
                          +CONVERT(INT,RIGHT(LTRIM(RTRIM(EV.Value)),2))
                END AS EndMinutes
        ) T
        WHERE H.CompanyID=@CompanyID
          AND H.LocationID=@LocationID
          AND ISNULL(H.IsActive,1)=1
          AND ISNULL(LTRIM(RTRIM(H.ReasonVoid)),N'')=N''
          AND ISNULL(LTRIM(RTRIM(H.ReasonVoid1)),N'')=N''
          AND ISNULL(LTRIM(RTRIM(H.ReasonVoid2)),N'')=N''
          AND H.InspectionDate >= DATEADD(MONTH,DATEDIFF(MONTH,0,(SELECT MIN(InspectionDate) FROM #Headers)),0)
          AND H.InspectionDate < DATEADD(DAY,1,CONVERT(DATETIME,
                CONVERT(VARCHAR(10),(SELECT MAX(InspectionDate) FROM #Headers),120),120))
          AND T.StartMinutes IS NOT NULL
          AND T.EndMinutes IS NOT NULL
    )
    INSERT #TimeItemDuration(InspectionID,IDItem,DurationMinutes)
    SELECT InspectionID,IDItem,SUM(CONVERT(BIGINT,DurationMinutes))
    FROM RepeatObjectDuration
    GROUP BY InspectionID,IDItem;

    CREATE TABLE #TimeItemSummary
    (
        InspectionID BIGINT NOT NULL,
        IDItem INT NOT NULL,
        TimeVarianceMinutes BIGINT NOT NULL,
        TimeMTDMinutes BIGINT NOT NULL,
        PRIMARY KEY(InspectionID,IDItem)
    );

    INSERT #TimeItemSummary
        (InspectionID,IDItem,TimeVarianceMinutes,TimeMTDMinutes)
    SELECT CurrentDuration.InspectionID,CurrentDuration.IDItem,
           CurrentDuration.DurationMinutes,
           CASE WHEN ISNULL(CurrentHeader.IsApproved,0)=1
                THEN CurrentDuration.DurationMinutes ELSE CONVERT(BIGINT,0) END +
           ISNULL(SUM(CASE WHEN HistoryHeader.InspectionID IS NOT NULL
                                AND HistoryHeader.InspectionID<>CurrentHeader.InspectionID
                           THEN HistoryDuration.DurationMinutes ELSE 0 END),0)
    FROM #TimeItemDuration CurrentDuration
    INNER JOIN #Headers CurrentHeader
        ON CurrentHeader.InspectionID=CurrentDuration.InspectionID
    LEFT JOIN #TimeItemDuration HistoryDuration
        ON HistoryDuration.IDItem=CurrentDuration.IDItem
    LEFT JOIN dbo.PIP_T_Inspection HistoryHeader
        ON HistoryHeader.InspectionID=HistoryDuration.InspectionID
       AND HistoryHeader.CompanyID=CurrentHeader.CompanyID
       AND HistoryHeader.LocationID=CurrentHeader.LocationID
       AND HistoryHeader.InspectionTypeCode=CurrentHeader.InspectionTypeCode
       AND HistoryHeader.InspectionTypeDetailCode=CurrentHeader.InspectionTypeDetailCode
       AND ISNULL(HistoryHeader.IsApproved,0)=1
       AND HistoryHeader.InspectionDate >= DATEADD(MONTH,
            DATEDIFF(MONTH,0,CurrentHeader.InspectionDate),0)
       AND HistoryHeader.InspectionDate < DATEADD(DAY,1,CONVERT(DATETIME,
            CONVERT(VARCHAR(10),CurrentHeader.InspectionDate,120),120))
       AND ISNULL(HistoryHeader.IsActive,1)=1
       AND ISNULL(LTRIM(RTRIM(HistoryHeader.ReasonVoid)),N'')=N''
       AND ISNULL(LTRIM(RTRIM(HistoryHeader.ReasonVoid1)),N'')=N''
       AND ISNULL(LTRIM(RTRIM(HistoryHeader.ReasonVoid2)),N'')=N''
    GROUP BY CurrentDuration.InspectionID,CurrentDuration.IDItem,
             CurrentDuration.DurationMinutes,CurrentHeader.IsApproved;

    /* REPEAT NUMERIC variance / MTD: enabled explicitly on parent REPEAT.
       Child 1 (DisplayOrder) = Start; child 2 = Stop; aggregate per inspection and item. */
    CREATE TABLE #NumericItemPair
    (
        IDItem INT NOT NULL PRIMARY KEY,
        StartIDRepeat INT NOT NULL,
        StopIDRepeat INT NOT NULL,
        VarianceFactor DECIMAL(18,6) NOT NULL,
        VarianceFactorLabel NVARCHAR(100) NULL
    );

    ;WITH NumericFieldSource AS
    (
        SELECT DISTINCT F.IDItem,F.IDRepeat,F.DisplayOrder,
               C.VarianceFactor,C.VarianceFactorLabel
        FROM dbo.PIP_M_CheckListWOPM_ItemRepeatField F
        INNER JOIN dbo.PIP_M_CheckListWOPM_ItemRepeat C ON C.IDItem=F.IDItem AND C.IsCalculateVarMtd=1
        INNER JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=F.IDItem AND I.ItemType=N'REPEAT'
        INNER JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
        INNER JOIN #Headers H ON H.IDVersion=S.IDVersion
        WHERE UPPER(LTRIM(RTRIM(ISNULL(F.FieldType,N''))))=N'NUMBER'
    ),
    NumericFields AS
    (
        SELECT IDItem,IDRepeat,DisplayOrder,VarianceFactor,VarianceFactorLabel,
               COUNT(*) OVER(PARTITION BY IDItem) AS FieldCount,
               ROW_NUMBER() OVER(PARTITION BY IDItem ORDER BY DisplayOrder,IDRepeat) AS FieldOrder
        FROM NumericFieldSource
    )
    INSERT #NumericItemPair
        (IDItem,StartIDRepeat,StopIDRepeat,VarianceFactor,VarianceFactorLabel)
    SELECT IDItem,
           MAX(CASE WHEN FieldOrder=1 THEN IDRepeat END),
           MAX(CASE WHEN FieldOrder=2 THEN IDRepeat END),
           ISNULL(MAX(VarianceFactor),1),
           MAX(NULLIF(LTRIM(RTRIM(VarianceFactorLabel)),N''))
    FROM NumericFields
    WHERE FieldCount=2
    GROUP BY IDItem;

    CREATE TABLE #NumericItemDuration
    (
        InspectionID BIGINT NOT NULL,
        IDItem INT NOT NULL,
        VarianceValue DECIMAL(18,4) NOT NULL,
        PRIMARY KEY(InspectionID,IDItem)
    );

    ;WITH NumericObjectVariance AS
    (
        SELECT R.InspectionID,R.IDItem,
               CONVERT(DECIMAL(18,4),
                   CONVERT(DECIMAL(18,4),StopValue.Value)-CONVERT(DECIMAL(18,4),StartValue.Value)) AS VarianceValue
        FROM dbo.PIP_T_InspectionResult R
        INNER JOIN dbo.PIP_T_Inspection H ON H.InspectionID=R.InspectionID
        INNER JOIN #NumericItemPair P ON P.IDItem=R.IDItem
        INNER JOIN dbo.PIP_T_InspectionResultValue SV
            ON SV.InspectionID=R.InspectionID AND SV.InspectionResultSeqNo=R.SeqNo
           AND SV.FieldName=CONVERT(VARCHAR(11),P.StartIDRepeat)
        INNER JOIN dbo.PIP_T_InspectionResultValue EV
            ON EV.InspectionID=R.InspectionID AND EV.InspectionResultSeqNo=R.SeqNo
           AND EV.ObjectIndex=SV.ObjectIndex
           AND EV.FieldName=CONVERT(VARCHAR(11),P.StopIDRepeat)
        CROSS APPLY
        (
            SELECT LTRIM(RTRIM(ISNULL(SV.Value,N''))) AS StartValue,
                   LTRIM(RTRIM(ISNULL(EV.Value,N''))) AS StopValue
        ) V
        CROSS APPLY
        (
            SELECT CASE WHEN ISNUMERIC(V.StartValue)=1 THEN V.StartValue END AS Value
        ) StartValue
        CROSS APPLY
        (
            SELECT CASE WHEN ISNUMERIC(V.StopValue)=1 THEN V.StopValue END AS Value
        ) StopValue
        WHERE H.CompanyID=@CompanyID
          AND H.LocationID=@LocationID
          AND ISNULL(H.IsActive,1)=1
          AND ISNULL(LTRIM(RTRIM(H.ReasonVoid)),N'')=N''
          AND ISNULL(LTRIM(RTRIM(H.ReasonVoid1)),N'')=N''
          AND ISNULL(LTRIM(RTRIM(H.ReasonVoid2)),N'')=N''
          AND H.InspectionDate >= DATEADD(MONTH,DATEDIFF(MONTH,0,(SELECT MIN(InspectionDate) FROM #Headers)),0)
          AND H.InspectionDate < DATEADD(DAY,1,CONVERT(DATETIME,CONVERT(VARCHAR(10),(SELECT MAX(InspectionDate) FROM #Headers),120),120))
          AND StartValue.Value IS NOT NULL AND StopValue.Value IS NOT NULL
    )
    INSERT #NumericItemDuration(InspectionID,IDItem,VarianceValue)
    SELECT InspectionID,IDItem,SUM(VarianceValue)
    FROM NumericObjectVariance
    GROUP BY InspectionID,IDItem;

    CREATE TABLE #NumericItemSummary
    (
        InspectionID BIGINT NOT NULL,
        IDItem INT NOT NULL,
        NumericVariance DECIMAL(18,4) NOT NULL,
        NumericMTD DECIMAL(18,4) NOT NULL,
        NumericFactorLabel NVARCHAR(100) NULL,
        NumericFactor DECIMAL(18,6) NOT NULL,
        NumericFactorValue DECIMAL(38,10) NULL,
        PRIMARY KEY(InspectionID,IDItem)
    );

    INSERT #NumericItemSummary
        (InspectionID,IDItem,NumericVariance,NumericMTD,
         NumericFactorLabel,NumericFactor,NumericFactorValue)
    SELECT CurrentValue.InspectionID,CurrentValue.IDItem,CurrentValue.VarianceValue,
           CASE WHEN ISNULL(CurrentHeader.IsApproved,0)=1
                THEN CurrentValue.VarianceValue ELSE CONVERT(DECIMAL(18,4),0) END +
           ISNULL(SUM(CASE WHEN HistoryHeader.InspectionID IS NOT NULL
                                AND HistoryHeader.InspectionID<>CurrentHeader.InspectionID
                           THEN HistoryValue.VarianceValue ELSE 0 END),0),
           Pair.VarianceFactorLabel,
           Pair.VarianceFactor,
           CASE WHEN Pair.VarianceFactorLabel IS NOT NULL
                THEN CONVERT(DECIMAL(38,10),CurrentValue.VarianceValue * Pair.VarianceFactor)
                ELSE NULL END
    FROM #NumericItemDuration CurrentValue
    INNER JOIN #Headers CurrentHeader ON CurrentHeader.InspectionID=CurrentValue.InspectionID
    INNER JOIN #NumericItemPair Pair ON Pair.IDItem=CurrentValue.IDItem
    LEFT JOIN #NumericItemDuration HistoryValue
        ON HistoryValue.IDItem=CurrentValue.IDItem
    LEFT JOIN dbo.PIP_T_Inspection HistoryHeader
        ON HistoryHeader.InspectionID=HistoryValue.InspectionID
       AND HistoryHeader.CompanyID=CurrentHeader.CompanyID
       AND HistoryHeader.LocationID=CurrentHeader.LocationID
       AND HistoryHeader.InspectionTypeCode=CurrentHeader.InspectionTypeCode
       AND HistoryHeader.InspectionTypeDetailCode=CurrentHeader.InspectionTypeDetailCode
       AND ISNULL(HistoryHeader.IsApproved,0)=1
       AND HistoryHeader.InspectionDate>=DATEADD(MONTH,DATEDIFF(MONTH,0,CurrentHeader.InspectionDate),0)
       AND HistoryHeader.InspectionDate<DATEADD(DAY,1,CONVERT(DATETIME,CONVERT(VARCHAR(10),CurrentHeader.InspectionDate,120),120))
       AND ISNULL(HistoryHeader.IsActive,1)=1
       AND ISNULL(LTRIM(RTRIM(HistoryHeader.ReasonVoid)),N'')=N''
       AND ISNULL(LTRIM(RTRIM(HistoryHeader.ReasonVoid1)),N'')=N''
       AND ISNULL(LTRIM(RTRIM(HistoryHeader.ReasonVoid2)),N'')=N''
    GROUP BY CurrentValue.InspectionID,CurrentValue.IDItem,CurrentValue.VarianceValue,
             Pair.VarianceFactorLabel,Pair.VarianceFactor,CurrentHeader.IsApproved;

    -- Resultset 1: header transaksi yang DIPILIH saja.  
    -- Resultset 1 mengembalikan seluruh kolom header transaksi, plus  
    -- ReportLayout dan GroupingBy dari PIP_M_InspectionType.  
    -- Field yang disebut dalam GroupingBy HARUS muncul sebagai kolom resultset ini.  
    SELECT *  
    FROM #Headers  
    ORDER BY InspectionTypeCode, IDVersion, InspectionDate,  
             InspectionTypeDetailCode, ScheduledTime, InspectionNo;  
  
    -- Resultset 2: checklist sesuai transaksi yang DIPILIH saja.  
    SELECT CONVERT(NVARCHAR(30),r.InspectionID) + N':' + CONVERT(NVARCHAR(20),r.SeqNo) AS InspectionResultID,
           r.InspectionID, r.IDItem, r.ItemLabel,
           r.ItemType, r.Value, r.Remark1, r.Remark2, r.IsAnomali,
           r.DisplayOrder, r.InspectionPointSeqNo AS InspectionPointTransactionID,
           ts.TimeVarianceMinutes,ts.TimeMTDMinutes,ns.NumericVariance,ns.NumericMTD,
           ns.NumericFactorLabel,ns.NumericFactor,ns.NumericFactorValue
    FROM #Headers AS h
    INNER JOIN dbo.PIP_T_InspectionResult AS r
        ON r.InspectionID = h.InspectionID
    LEFT JOIN #TimeItemSummary ts
        ON ts.InspectionID=r.InspectionID AND ts.IDItem=r.IDItem
    LEFT JOIN #NumericItemSummary ns
        ON ns.InspectionID=r.InspectionID AND ns.IDItem=r.IDItem
    ORDER BY h.InspectionTypeCode, h.IDVersion, h.InspectionDate,
             r.DisplayOrder, r.IDItem, h.InspectionNo;

    -- Resultset 3: SELURUH unit dari master, termasuk yang belum diinspeksi.  
    -- Ini menjadi sumber daftar Lift/Floor untuk layout H maupun V.  
    SELECT InspectionTypeCode, InspectionTypeDetailCode, InspectionTypeDetailName  
    FROM #MasterUnits  
    -- Urutan unit Excel H/V wajib mengikuti ID master, bukan DetailCode.  
    ORDER BY MasterDetailID ASC, InspectionTypeDetailCode ASC;  
  
    -- Resultset 4: item master beserta Section (wajib) dan SubSection (opsional).  
    -- Resultset tetap pada indeks 3 agar Report.cs tidak berubah urutan dataset.  
    -- LEFT JOIN tidak menghilangkan item saat IDSubSection NULL / 0.  
    SELECT DISTINCT  
           sec.IDVersion, i.IDItem, i.ItemLabel, i.DisplayOrder,  
           i.ItemType, CAST(i.OptionList AS NVARCHAR(4000)) AS OptionList,  
           i.Unit,  
           sec.IDSection, sec.SectionName,  
           sec.DisplayOrder AS SectionDisplayOrder,  
           i.IDSubSection,  
           sub.SubSectionName,  
           sub.DisplayOrder AS SubSectionDisplayOrder,  
           -- V8.14: opsi fallback untuk H/NONE lintas versi, hanya alias resultset 4.  
           -- Scalar aggregate tidak menambah baris atau mengubah grouping header.  
           (SELECT CASE WHEN COUNT(*) = 1  
                        THEN MAX(CONVERT(NVARCHAR(4000), mv.StatusOption)) ELSE NULL END  
            FROM dbo.PIP_M_CheckListWOPM_Version AS mv  
            WHERE mv.IDVersion = sec.IDVersion) AS VersionStatusOption  
    FROM (SELECT DISTINCT IDVersion FROM #Headers) AS v  
    INNER JOIN dbo.PIP_M_CheckListWOPM_Section AS sec  
        ON sec.IDVersion = v.IDVersion  
    INNER JOIN dbo.PIP_M_CheckListWOPM_Item AS i  
        ON i.IDSection = sec.IDSection  
    LEFT JOIN dbo.PIP_M_CheckListWOPM_SubSection AS sub  
        ON sub.IDSubSection = NULLIF(i.IDSubSection, 0)  
       AND sub.IDSection = sec.IDSection  
    ORDER BY sec.IDVersion, SectionDisplayOrder,  
             SubSectionDisplayOrder, i.DisplayOrder, i.IDItem;  
  
    -- V8.16: tambahan resultset HANYA untuk H + TIME_MATRIX.  
    -- 4 resultset lama tidak berubah bentuk, urutan atau isi.  
    IF EXISTS (SELECT 1 FROM #Headers WHERE ReportLayout = N'H' AND ReportMode = N'TIME_MATRIX')  
    BEGIN  
        -- 5: unit per template/version terpilih. Sertakan unit tanpa transaksi  
        -- bila ada mapping eksplisit pada master template (list kode ;).  
        -- Header terpilih selalu disertakan agar data aktual tidak hilang.  
        SELECT DISTINCT v.IDTemplate, v.IDVersion,  
            m.ID AS MasterDetailID, m.InspectionTypeDetailCode,  
            COALESCE(NULLIF(LTRIM(RTRIM(m.InspectionTypeDetailName)), N''),  
                     m.InspectionTypeDetailCode) AS InspectionTypeDetailName,  
            CONVERT(NVARCHAR(4000), m.ScheduleTime) AS ScheduleTime  
        FROM (SELECT DISTINCT IDTemplate, IDVersion, InspectionTypeCode  
              FROM #Headers WHERE ReportLayout = N'H' AND ReportMode = N'TIME_MATRIX') AS v  
        INNER JOIN dbo.PIP_M_CheckListWOPM AS t ON t.IDTemplate = v.IDTemplate  
        INNER JOIN dbo.PIP_M_InspectionTypeDetail AS m  
            ON m.InspectionTypeCode = v.InspectionTypeCode  
           AND m.CompanyID = @CompanyID AND m.LocationID = @LocationID  
        WHERE NULLIF(LTRIM(RTRIM(m.InspectionTypeDetailCode)), N'') IS NOT NULL  
          AND (EXISTS (SELECT 1 FROM #Headers AS h  
              WHERE h.IDTemplate = v.IDTemplate AND h.IDVersion = v.IDVersion  
                AND h.InspectionTypeDetailCode = m.InspectionTypeDetailCode)  
            OR CHARINDEX(N';' + REPLACE(LTRIM(RTRIM(m.InspectionTypeDetailCode)), N' ', N'') + N';',  
              N';' + REPLACE(COALESCE(CONVERT(NVARCHAR(MAX), t.InspectionTypeDetailCode), N''), N' ', N'') + N';') > 0)  
        ORDER BY v.IDTemplate, v.IDVersion, MasterDetailID, m.InspectionTypeDetailCode;  
  
        -- 6: master repeat, termasuk field yang belum diisi.  
        SELECT f.IDItem, f.IDRepeat, f.FieldLabel, f.FieldType,  
               f.OptionList, f.Unit, f.GroupName, f.DisplayOrder  
        FROM dbo.PIP_M_CheckListWOPM_ItemRepeatField AS f  
        WHERE EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_Item AS i  
            INNER JOIN dbo.PIP_M_CheckListWOPM_Section AS sec ON sec.IDSection = i.IDSection  
            INNER JOIN #Headers AS h ON h.IDVersion = sec.IDVersion  
            WHERE i.IDItem = f.IDItem AND i.ItemType = N'REPEAT')  
          AND EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_ItemRepeat AS p  
                      WHERE p.IDItem = f.IDItem)  
        ORDER BY f.IDItem, f.DisplayOrder, f.IDRepeat;  
  
        -- 7: nilai REPEAT transaksi yang dipilih saja. Jangan join master di sini:  
        -- field tidak dikenal harus terdeteksi C#, bukan dibuang diam-diam.  
        SELECT CONVERT(NVARCHAR(30),r.InspectionID) + N':' + CONVERT(NVARCHAR(20),r.SeqNo) AS InspectionResultID,
               v.FieldName, v.Value  
        FROM dbo.PIP_T_InspectionResultValue AS v  
        INNER JOIN dbo.PIP_T_InspectionResult AS r  
            ON r.InspectionID = v.InspectionID
           AND r.SeqNo = v.InspectionResultSeqNo  
        INNER JOIN #Headers AS h ON h.InspectionID = r.InspectionID  
        WHERE h.ReportLayout = N'H' AND h.ReportMode = N'TIME_MATRIX' AND r.ItemType = N'REPEAT'  
        ORDER BY v.InspectionID, v.InspectionResultSeqNo, v.FieldName;  
    END  
    ELSE IF EXISTS (SELECT 1 FROM #Headers WHERE ReportLayout = N'H'  
                    AND ReportMode = N'STANDARD' AND ChecklistHeaderMode = N'AUTO')  
    BEGIN  
        -- V8.25: 5 = master child fields (existence, not ItemType, decides expansion).  
        SELECT f.IDItem, f.IDRepeat, f.FieldLabel, f.FieldType,  
               f.OptionList, f.Unit, f.GroupName, f.DisplayOrder  
        FROM dbo.PIP_M_CheckListWOPM_ItemRepeatField AS f  
        WHERE EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM_Item AS i  
            INNER JOIN dbo.PIP_M_CheckListWOPM_Section AS sec ON sec.IDSection = i.IDSection  
            INNER JOIN #Headers AS h ON h.IDVersion = sec.IDVersion  
            WHERE i.IDItem = f.IDItem AND h.ReportLayout = N'H'  
              AND h.ReportMode = N'STANDARD' AND h.ChecklistHeaderMode = N'AUTO')  
        ORDER BY f.IDItem, f.DisplayOrder, f.IDRepeat;  
  
        -- 6 = child values from selected inspections only. No join to child master:  
        -- unknown FieldName for an expanded item must be detected in C#.  
        SELECT CONVERT(NVARCHAR(30),r.InspectionID) + N':' + CONVERT(NVARCHAR(20),r.SeqNo) AS InspectionResultID,
               v.FieldName, v.Value  
        FROM dbo.PIP_T_InspectionResultValue AS v  
        INNER JOIN dbo.PIP_T_InspectionResult AS r  
            ON r.InspectionID = v.InspectionID
           AND r.SeqNo = v.InspectionResultSeqNo  
        INNER JOIN #Headers AS h ON h.InspectionID = r.InspectionID  
        WHERE h.ReportLayout = N'H' AND h.ReportMode = N'STANDARD'  
          AND h.ChecklistHeaderMode = N'AUTO'  
        ORDER BY v.InspectionID, v.InspectionResultSeqNo, v.FieldName;  
    END
    ELSE IF EXISTS (SELECT 1 FROM #Headers WHERE ReportLayout = N'T'
                    AND UPPER(LTRIM(RTRIM(COALESCE(InspectionMode, N'')))) = N'BATCH')
    BEGIN
        -- V8.27: resultset 5 for T BATCH only. PointCode/time are internal ordering keys.
        -- InspectionPointID is optional; SeqNo is exposed with the legacy result-column alias.
        SELECT p.InspectionID, p.SeqNo AS InspectionPointTransactionID,
               p.PointCode, p.InspectionDateTime
        FROM dbo.PIP_T_InspectionPoint AS p
        INNER JOIN #Headers AS h ON h.InspectionID = p.InspectionID
        WHERE h.ReportLayout = N'T'
          AND UPPER(LTRIM(RTRIM(COALESCE(h.InspectionMode, N'')))) = N'BATCH'
        ORDER BY p.InspectionID, p.PointCode, p.InspectionDateTime,
                 p.SeqNo;
     END;
END;
