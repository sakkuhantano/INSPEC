using System;
using System.Data;
using System.Data.SqlClient;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web;

namespace INSPEC.BRC
{
    // PHOTO-03A: server-side photo storage. No public URL is generated here.
    // Call only from an authenticated page whose CompanyID/LocationID come from Site1.Master.
    public sealed class T_InspectionPhotos : WAL.BR.BRInteractionBase
    {
        public sealed class PhotoInfo
        {
            public long PhotoID { get; set; }
            public int ObjectID { get; set; }
            public int ScheduleID { get; set; }
            public int MapID { get; set; }
            public string PhotoType { get; set; }
        }

        public List<PhotoInfo> ListByDate(string companyID, string locationID,
                                          DateTime date, string module)
        {
            if (module != "Lighting" && module != "Parking")
                throw new ArgumentException("Invalid photo module.");
            List<PhotoInfo> items = new List<PhotoInfo>();
            string sql = module == "Lighting" ? @"
                SELECT p.PhotoID,d.LightID AS ObjectID,d.ScheduleID,0 AS MapID,p.PhotoType
                FROM dbo.INSPEC_T_H_LightingInspection h
                JOIN dbo.INSPEC_T_D_LightingInspection d
                  ON d.CompanyID=h.CompanyID AND d.LocationID=h.LocationID
                 AND d.InspectionID=h.InspectionID
                JOIN dbo.INSPEC_T_D_LightingInspectionPhoto p
                  ON p.CompanyID=d.CompanyID AND p.LocationID=d.LocationID
                 AND p.InspectionDetailID=d.InspectionDetailID
                WHERE h.CompanyID=@c AND h.LocationID=@l AND h.InspectionDate=@dt
                  AND p.IsDeleted=0
                ORDER BY p.PhotoID" : @"
                SELECT p.PhotoID,d.SlotID AS ObjectID,0 AS ScheduleID,d.MapID,p.PhotoType
                FROM dbo.INSPEC_T_H_ParkingInspection h
                JOIN dbo.INSPEC_T_D_ParkingInspection d
                  ON d.CompanyID=h.CompanyID AND d.LocationID=h.LocationID
                 AND d.InspectionID=h.InspectionID AND d.MapID=h.MapID
                JOIN dbo.INSPEC_T_D_ParkingInspectionPhoto p
                  ON p.CompanyID=d.CompanyID AND p.LocationID=d.LocationID
                 AND p.InspectionID=d.InspectionID AND p.SlotID=d.SlotID
                WHERE h.CompanyID=@c AND h.LocationID=@l AND h.InspectionDate=@dt
                  AND p.IsDeleted=0
                ORDER BY p.PhotoID";
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand(sql, _mainConnection))
                {
                    P(cmd, "@c", SqlDbType.VarChar, 20, companyID);
                    P(cmd, "@l", SqlDbType.VarChar, 20, locationID);
                    P(cmd, "@dt", SqlDbType.Date, 0, date.Date);
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            items.Add(new PhotoInfo
                            {
                                PhotoID = reader.GetInt64(0),
                                ObjectID = reader.GetInt32(1),
                                ScheduleID = reader.GetInt32(2),
                                MapID = reader.GetInt32(3),
                                PhotoType = reader.GetString(4)
                            });
                    }
                }
                return items;
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }

        // PHOTO-03C: one canonical resolver shared by upload and preview.
        // StorageKey is always relative to PB.Path_WebFolder1.
        private static string ResolvePhotoPath(string root, string storageKey,
                                               string module, string companyID, string locationID)
        {
            if (String.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root))
                throw new InvalidOperationException("PB.Path_WebFolder1 harus berupa physical absolute path.");
            string requiredPrefix = "INSPEC/" + module + "/" +
                                    Segment(companyID) + "_" + Segment(locationID) + "/";
            if (String.IsNullOrWhiteSpace(storageKey) ||
                !storageKey.StartsWith(requiredPrefix, StringComparison.Ordinal) ||
                storageKey.IndexOf("..", StringComparison.Ordinal) >= 0 ||
                storageKey.IndexOf('\\') >= 0 ||
                storageKey.IndexOf(':') >= 0 ||
                storageKey.StartsWith("/", StringComparison.Ordinal))
                throw new UnauthorizedAccessException("Unsafe photo storage key.");

            string canonicalRoot = Path.GetFullPath(root)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(Path.Combine(canonicalRoot,
                storageKey.Replace('/', Path.DirectorySeparatorChar)));
            if (!fullPath.StartsWith(canonicalRoot, StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("Photo path is outside storage root.");
            return fullPath;
        }

        public byte[] ReadPhoto(string root, string companyID, string locationID,
                                DateTime date, string module, long photoID,
                                out string mimeType)
        {
            if (module != "Lighting" && module != "Parking" || photoID <= 0)
                throw new ArgumentException("Invalid photo query.");
            if (String.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root))
                throw new InvalidOperationException("Photo root must be an absolute physical path.");
            string sql = module == "Lighting" ? @"
                SELECT p.StorageKey,p.MimeType
                FROM dbo.INSPEC_T_H_LightingInspection h
                JOIN dbo.INSPEC_T_D_LightingInspection d
                  ON d.CompanyID=h.CompanyID AND d.LocationID=h.LocationID
                 AND d.InspectionID=h.InspectionID
                JOIN dbo.INSPEC_T_D_LightingInspectionPhoto p
                  ON p.CompanyID=d.CompanyID AND p.LocationID=d.LocationID
                 AND p.InspectionDetailID=d.InspectionDetailID
                WHERE h.CompanyID=@c AND h.LocationID=@l AND h.InspectionDate=@dt
                  AND p.PhotoID=@photo AND p.IsDeleted=0" : @"
                SELECT p.StorageKey,p.MimeType
                FROM dbo.INSPEC_T_H_ParkingInspection h
                JOIN dbo.INSPEC_T_D_ParkingInspection d
                  ON d.CompanyID=h.CompanyID AND d.LocationID=h.LocationID
                 AND d.InspectionID=h.InspectionID AND d.MapID=h.MapID
                JOIN dbo.INSPEC_T_D_ParkingInspectionPhoto p
                  ON p.CompanyID=d.CompanyID AND p.LocationID=d.LocationID
                 AND p.InspectionID=d.InspectionID AND p.SlotID=d.SlotID
                WHERE h.CompanyID=@c AND h.LocationID=@l AND h.InspectionDate=@dt
                  AND p.PhotoID=@photo AND p.IsDeleted=0";
            string storageKey = null, mime = null;
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand(sql, _mainConnection))
                {
                    P(cmd, "@c", SqlDbType.VarChar, 20, companyID);
                    P(cmd, "@l", SqlDbType.VarChar, 20, locationID);
                    P(cmd, "@dt", SqlDbType.Date, 0, date.Date);
                    P(cmd, "@photo", SqlDbType.BigInt, 0, photoID);
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read()) { storageKey = reader.GetString(0); mime = reader.GetString(1); }
                    }
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
            if (storageKey == null)
            {
                System.Diagnostics.Trace.TraceWarning(
                    "[INSPEC PHOTO] Metadata not found for module=" + module +
                    ", photoID=" + photoID + ", inspectionDate=" + date.ToString("yyyy-MM-dd"));
                throw new FileNotFoundException("Foto tidak terdaftar untuk tanggal inspeksi yang dipilih.");
            }
            string path = ResolvePhotoPath(root, storageKey, module, companyID, locationID);
            if (!File.Exists(path))
            {
                // Physical path is written only to server logs, never to browser.
                System.Diagnostics.Trace.TraceError(
                    "[INSPEC PHOTO] Physical file missing. PhotoID=" + photoID +
                    "; StorageKey=" + storageKey + "; FullPath=" + path);
                throw new FileNotFoundException("File fisik foto tidak ditemukan.", path);
            }
            mimeType = mime;
            if (mimeType != "image/png" && mimeType != "image/jpeg")
                throw new InvalidOperationException("MimeType foto tidak didukung.");
            return File.ReadAllBytes(path);
        }
        // PHOTO-03D: On a fresh GET the active Company/Location from Master may be empty.
        // Resolve ownership in SQL and enforce the user's allowed Company+Location.
        // callerUserID MUST originate from an authenticated/validated WAL server session.
        public byte[] ReadPhotoForUser(string root, string callerUserID,
                                       DateTime date, string module, long photoID,
                                       out string mimeType)
        {
            if (String.IsNullOrWhiteSpace(callerUserID))
                throw new UnauthorizedAccessException("Sesi WAL tidak tersedia.");
            if (module != "Lighting" && module != "Parking" || photoID <= 0)
                throw new ArgumentException("Invalid photo query.");
            if (String.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root))
                throw new InvalidOperationException("Photo root must be an absolute physical path.");

            string sql = module == "Lighting" ? @"
                SELECT p.StorageKey, p.MimeType, h.CompanyID, h.LocationID
                FROM dbo.INSPEC_T_D_LightingInspectionPhoto p
                JOIN dbo.INSPEC_T_D_LightingInspection d
                  ON d.CompanyID=p.CompanyID AND d.LocationID=p.LocationID
                 AND d.InspectionDetailID=p.InspectionDetailID
                JOIN dbo.INSPEC_T_H_LightingInspection h
                  ON h.CompanyID=d.CompanyID AND h.LocationID=d.LocationID
                 AND h.InspectionID=d.InspectionID
                WHERE p.PhotoID=@photo AND p.IsDeleted=0 AND h.InspectionDate=@dt
                  AND EXISTS (
                    SELECT 1 FROM dbo.SysWebUserCompanyLocation acl
                    JOIN dbo.SysWebUser u ON u.UserID=acl.UserID
                    WHERE acl.AppID='INSPEC' AND acl.UserID=@userID
                      AND acl.CompanyID=h.CompanyID AND acl.LocationID=h.LocationID
                      AND u.IsActive=1
                  )" : @"
                SELECT p.StorageKey, p.MimeType, h.CompanyID, h.LocationID
                FROM dbo.INSPEC_T_D_ParkingInspectionPhoto p
                JOIN dbo.INSPEC_T_D_ParkingInspection d
                  ON d.CompanyID=p.CompanyID AND d.LocationID=p.LocationID
                 AND d.InspectionID=p.InspectionID AND d.SlotID=p.SlotID
                JOIN dbo.INSPEC_T_H_ParkingInspection h
                  ON h.CompanyID=d.CompanyID AND h.LocationID=d.LocationID
                 AND h.InspectionID=d.InspectionID AND h.MapID=d.MapID
                WHERE p.PhotoID=@photo AND p.IsDeleted=0 AND h.InspectionDate=@dt
                  AND EXISTS (
                    SELECT 1 FROM dbo.SysWebUserCompanyLocation acl
                    JOIN dbo.SysWebUser u ON u.UserID=acl.UserID
                    WHERE acl.AppID='INSPEC' AND acl.UserID=@userID
                      AND acl.CompanyID=h.CompanyID AND acl.LocationID=h.LocationID
                      AND u.IsActive=1
                  )";
            string storageKey = null, mime = null, companyID = null, locationID = null;
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand(sql, _mainConnection))
                {
                    P(cmd, "@photo", SqlDbType.BigInt, 0, photoID);
                    P(cmd, "@dt", SqlDbType.Date, 0, date.Date);
                    P(cmd, "@userID", SqlDbType.VarChar, 50, callerUserID);
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            storageKey = reader.GetString(0);
                            mime = reader.GetString(1);
                            companyID = reader.GetString(2);
                            locationID = reader.GetString(3);
                        }
                    }
                }
            }
            finally
            {
                if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close();
            }
            if (storageKey == null)
            {
                System.Diagnostics.Trace.TraceWarning(
                    "[INSPEC PHOTO] Metadata absent or location access denied; module=" +
                    module + "; photoID=" + photoID + "; date=" + date.ToString("yyyy-MM-dd"));
                throw new FileNotFoundException("Foto tidak ditemukan atau tidak dapat diakses.");
            }
            string path = ResolvePhotoPath(root, storageKey, module, companyID, locationID);
            if (!File.Exists(path))
            {
                System.Diagnostics.Trace.TraceError(
                    "[INSPEC PHOTO] Physical file missing; photoID=" + photoID +
                    "; StorageKey=" + storageKey + "; FullPath=" + path);
                throw new FileNotFoundException("File fisik foto tidak ditemukan.", path);
            }
            if (mime != "image/png" && mime != "image/jpeg")
                throw new InvalidOperationException("MimeType foto tidak didukung.");
            mimeType = mime;
            return File.ReadAllBytes(path);
        }

        public bool HasLightingEvidence(string companyID, string locationID,
                                        DateTime date, int scheduleID, int lightID)
        {
            if (String.IsNullOrWhiteSpace(companyID) || String.IsNullOrWhiteSpace(locationID) ||
                scheduleID <= 0 || lightID <= 0) return false;
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand(@"
                    SELECT CASE WHEN EXISTS (
                        SELECT 1
                        FROM dbo.INSPEC_T_H_LightingInspection h
                        JOIN dbo.INSPEC_T_D_LightingInspection d
                          ON d.CompanyID=h.CompanyID AND d.LocationID=h.LocationID
                         AND d.InspectionID=h.InspectionID
                        JOIN dbo.INSPEC_T_D_LightingInspectionPhoto p
                          ON p.CompanyID=d.CompanyID AND p.LocationID=d.LocationID
                         AND p.InspectionDetailID=d.InspectionDetailID
                        WHERE h.CompanyID=@c AND h.LocationID=@l AND h.InspectionDate=@dt
                          AND d.ScheduleID=@sch AND d.LightID=@light
                          AND p.IsDeleted=0 AND p.PhotoType='EVIDENCE'
                    ) THEN 1 ELSE 0 END", _mainConnection))
                {
                    P(cmd, "@c", SqlDbType.VarChar, 20, companyID);
                    P(cmd, "@l", SqlDbType.VarChar, 20, locationID);
                    P(cmd, "@dt", SqlDbType.Date, 0, date.Date);
                    P(cmd, "@sch", SqlDbType.Int, 0, scheduleID);
                    P(cmd, "@light", SqlDbType.Int, 0, lightID);
                    return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }
        private static string Segment(string value)
        {
            if (String.IsNullOrWhiteSpace(value) ||
                !Regex.IsMatch(value, @"\A[A-Za-z0-9_-]{1,50}\z"))
                throw new ArgumentException("Invalid storage scope segment.");
            return value;
        }

        private static void P(SqlCommand command, string key, SqlDbType type, int length, object value)
        {
            SqlParameter parameter = length > 0
                ? command.Parameters.Add(key, type, length)
                : command.Parameters.Add(key, type);
            parameter.Value = value ?? DBNull.Value;
        }

        private static void ValidateImage(byte[] bytes, out string mime, out string ext,
                                          out int width, out int height, out byte[] digest)
        {
            if (bytes == null || bytes.Length < 20 || bytes.Length > 5242880)
                throw new InvalidOperationException("Foto harus berukuran 1 byte sampai 5 MB.");
            bool jpeg = bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff;
            bool png = bytes.Length >= 8 && bytes[0] == 137 && bytes[1] == 80 &&
                       bytes[2] == 78 && bytes[3] == 71 && bytes[4] == 13 &&
                       bytes[5] == 10 && bytes[6] == 26 && bytes[7] == 10;
            if (!jpeg && !png) throw new InvalidOperationException("Hanya JPEG dan PNG yang didukung.");
            mime = jpeg ? "image/jpeg" : "image/png";
            ext = jpeg ? ".jpg" : ".png";
            try
            {
                using (MemoryStream stream = new MemoryStream(bytes, false))
                using (Image image = Image.FromStream(stream, true, true))
                {
                    if (image.RawFormat.Guid != (jpeg ? System.Drawing.Imaging.ImageFormat.Jpeg.Guid :
                                                      System.Drawing.Imaging.ImageFormat.Png.Guid))
                        throw new InvalidOperationException("Format gambar tidak sesuai.");
                    width = image.Width; height = image.Height;
                }
            }
            catch (ArgumentException) { throw new InvalidOperationException("Gambar tidak valid."); }
            if (width < 1 || height < 1 || width > 10000 || height > 10000)
                throw new InvalidOperationException("Resolusi foto tidak valid.");
            using (SHA256 sha = SHA256.Create()) digest = sha.ComputeHash(bytes);
        }

        // Callers must provide a validated authenticated user ID (from Master.Mn_UserID).
        public long Upload(string root, string companyID, string locationID, string module,
                           int objectID, DateTime inspectionDate, int scheduleID,
                           int mapID, string photoType, HttpPostedFile file, string userID)
        {
            if (file == null || file.ContentLength <= 0) throw new InvalidOperationException("Pilih foto dahulu.");
            if (file.ContentLength > 5242880) throw new InvalidOperationException("Ukuran foto maksimal 5 MB.");
            if (String.IsNullOrWhiteSpace(file.FileName) ||
                Path.GetFileName(file.FileName).Length > 255)
                throw new InvalidOperationException("Nama file foto tidak valid.");
            if (String.IsNullOrWhiteSpace(userID)) throw new UnauthorizedAccessException("User login tidak tersedia.");
            if (module != "Lighting" && module != "Parking") throw new ArgumentException("Invalid module.");
            companyID = Segment(companyID); locationID = Segment(locationID);
            if (objectID <= 0 || (module == "Lighting" && scheduleID <= 0))
                throw new ArgumentException("Invalid inspected object.");
            if (inspectionDate.Date > DateTime.Today)
                throw new InvalidOperationException("Tanggal inspeksi tidak boleh di masa depan.");
            if (String.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root))
                throw new InvalidOperationException("PB.Path_WebFolder1 harus berupa absolute physical path.");
            byte[] bytes;
            using (MemoryStream buffer = new MemoryStream())
            {
                file.InputStream.CopyTo(buffer);
                if (buffer.Length > 5242880) throw new InvalidOperationException("Foto melebihi 5 MB.");
                bytes = buffer.ToArray();
            }
            string mime, ext; int width, height; byte[] sha;
            ValidateImage(bytes, out mime, out ext, out width, out height, out sha);
            string directory = Path.Combine(root, "INSPEC", module,
                                            companyID + "_" + locationID,
                                            objectID.ToString(System.Globalization.CultureInfo.InvariantCulture),
                                            "InspecPhotos", inspectionDate.ToString("yyyy-MM-dd"));
            string name = Guid.NewGuid().ToString("N") + ext;
            // StorageKey is relative to PB.Path_WebFolder1; never trust a client-supplied path.
            string storageKey = "INSPEC/" + module + "/" + companyID + "_" + locationID +
                                "/" + objectID + "/InspecPhotos/" +
                                inspectionDate.ToString("yyyy-MM-dd") + "/" + name;
            string path = ResolvePhotoPath(root, storageKey, module, companyID, locationID);
            directory = Path.GetDirectoryName(path);
            bool written = false;
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                // Resolve the transaction against current date and authenticated scope.
                // It must exist before registering photos (save the detail first).
                long lightingDetailID = 0;
                int parkingInspectionID = 0;
                if (module == "Lighting")
                {
                    using (SqlCommand lookup = new SqlCommand(@"
                        SELECT d.InspectionDetailID
                        FROM dbo.INSPEC_T_H_LightingInspection h
                        JOIN dbo.INSPEC_T_D_LightingInspection d
                          ON d.InspectionID=h.InspectionID AND d.CompanyID=h.CompanyID AND d.LocationID=h.LocationID
                        WHERE h.CompanyID=@c AND h.LocationID=@l AND h.InspectionDate=@dt
                          AND h.WorkflowStatus='DRAFT' AND d.ScheduleID=@sch AND d.LightID=@obj", _mainConnection))
                    {
                        P(lookup, "@c", SqlDbType.VarChar, 20, companyID);
                        P(lookup, "@l", SqlDbType.VarChar, 20, locationID);
                        P(lookup, "@dt", SqlDbType.Date, 0, inspectionDate.Date);
                        P(lookup, "@sch", SqlDbType.Int, 0, scheduleID);
                        P(lookup, "@obj", SqlDbType.Int, 0, objectID);
                        object result = lookup.ExecuteScalar();
                        if (result == null || result == DBNull.Value)
                            throw new InvalidOperationException("Simpan status lampu dahulu sebelum upload foto.");
                        lightingDetailID = Convert.ToInt64(result);
                    }
                }
                else
                {
                    using (SqlCommand lookup = new SqlCommand(@"
                        SELECT h.InspectionID
                        FROM dbo.INSPEC_T_H_ParkingInspection h
                        JOIN dbo.INSPEC_T_D_ParkingInspection d
                          ON d.CompanyID=h.CompanyID AND d.LocationID=h.LocationID
                         AND d.InspectionID=h.InspectionID AND d.MapID=h.MapID
                        WHERE h.CompanyID=@c AND h.LocationID=@l AND h.InspectionDate=@dt
                          AND h.MapID=@map AND h.WorkflowStatus='DRAFT' AND d.SlotID=@obj", _mainConnection))
                    {
                        P(lookup, "@c", SqlDbType.VarChar, 20, companyID);
                        P(lookup, "@l", SqlDbType.VarChar, 20, locationID);
                        P(lookup, "@dt", SqlDbType.Date, 0, inspectionDate.Date);
                        P(lookup, "@map", SqlDbType.Int, 0, mapID);
                        P(lookup, "@obj", SqlDbType.Int, 0, objectID);
                        object result = lookup.ExecuteScalar();
                        if (result == null || result == DBNull.Value)
                            throw new InvalidOperationException("Simpan parameter kendaraan dahulu sebelum upload foto.");
                        parkingInspectionID = Convert.ToInt32(result);
                    }
                }

                // Creates all missing parents, including INSPEC/module/scope/object/date.
                // Existing directories are safe: CreateDirectory is idempotent.
                Directory.CreateDirectory(directory);
                using (FileStream output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    output.Write(bytes, 0, bytes.Length);
                written = true;
                if (!File.Exists(path))
                    throw new IOException("Foto tidak ditemukan setelah disimpan.");
                using (SqlCommand cmd = new SqlCommand(module == "Lighting"
                    ? "dbo.spINSPEC_AddLightingInspectionPhoto"
                    : "dbo.spINSPEC_AddParkingInspectionPhoto", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    P(cmd, "@CompanyID", SqlDbType.VarChar, 20, companyID);
                    P(cmd, "@LocationID", SqlDbType.VarChar, 20, locationID);
                    if (module == "Lighting")
                        P(cmd, "@InspectionDetailID", SqlDbType.BigInt, 0, lightingDetailID);
                    else
                    {
                        P(cmd, "@InspectionID", SqlDbType.Int, 0, parkingInspectionID);
                        P(cmd, "@SlotID", SqlDbType.Int, 0, objectID);
                    }
                    P(cmd, "@PhotoType", SqlDbType.VarChar, 20, photoType);
                    P(cmd, "@StorageKey", SqlDbType.NVarChar, 450, storageKey);
                    P(cmd, "@OriginalFileName", SqlDbType.NVarChar, 255,
                      Path.GetFileName(file.FileName));
                    P(cmd, "@MimeType", SqlDbType.VarChar, 30, mime);
                    P(cmd, "@FileSizeBytes", SqlDbType.BigInt, 0, bytes.LongLength);
                    P(cmd, "@WidthPixels", SqlDbType.Int, 0, width);
                    P(cmd, "@HeightPixels", SqlDbType.Int, 0, height);
                    P(cmd, "@Sha256", SqlDbType.VarBinary, 32, sha);
                    P(cmd, "@UploadedBy", SqlDbType.NVarChar, 200, userID);
                    return Convert.ToInt64(cmd.ExecuteScalar());
                }
            }
            catch
            {
                if (written) { try { File.Delete(path); } catch { /* log failed cleanup in host application */ } }
                throw;
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }
    }
}
