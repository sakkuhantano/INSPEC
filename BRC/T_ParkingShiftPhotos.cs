using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web;

namespace INSPEC.BRC
{
    // R2D-03: Parking-specific photo bridge. Lighting photo code stays unchanged.
    public sealed class T_ParkingShiftPhotos : WAL.BR.BRInteractionBase
    {
        public sealed class PhotoInfo
        {
            public long PhotoID { get; set; }
            public int InspectionID { get; set; }
            public int ObjectID { get; set; }
            public int MapID { get; set; }
            public string PhotoType { get; set; }
        }

        public sealed class PreparedPhoto
        {
            public string PhotoType { get; internal set; }
            public string OriginalFileName { get; internal set; }
            public string Mime { get; internal set; }
            public string Extension { get; internal set; }
            public byte[] Content { get; internal set; }
            public byte[] Hash { get; internal set; }
            public int Width { get; internal set; }
            public int Height { get; internal set; }
        }

        private static void RequireShift(string shift)
        {
            if (shift != "SHIFT1" && shift != "SHIFT2")
                throw new ArgumentException("ShiftCode tidak valid.");
        }
        private static string Segment(string value)
        {
            if (String.IsNullOrWhiteSpace(value) || !Regex.IsMatch(value, @"\A[A-Za-z0-9_-]{1,50}\z"))
                throw new ArgumentException("Scope storage tidak valid.");
            return value;
        }
        private static void Param(SqlCommand cmd, string name, SqlDbType type, int size, object value)
        {
            var p = size > 0 ? cmd.Parameters.Add(name, type, size) : cmd.Parameters.Add(name, type);
            p.Value = value ?? DBNull.Value;
        }
        private static string ResolvePath(string root, string key, string company, string location)
        {
            if (String.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root))
                throw new InvalidOperationException("Storage root harus absolute physical path.");
            string prefix = "INSPEC/Parking/" + Segment(company) + "_" + Segment(location) + "/";
            if (String.IsNullOrWhiteSpace(key) || !key.StartsWith(prefix, StringComparison.Ordinal) ||
                key.Contains("..") || key.Contains("\\") || key.Contains(":"))
                throw new UnauthorizedAccessException("StorageKey tidak aman.");
            string canonical = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            string candidate = Path.GetFullPath(Path.Combine(canonical, key.Replace('/', Path.DirectorySeparatorChar)));
            if (!candidate.StartsWith(canonical, StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("Path di luar root.");
            return candidate;
        }
        public static PreparedPhoto Prepare(string photoType, HttpPostedFile file)
        {
            if (photoType != "OVERVIEW" && photoType != "DAMAGE")
                throw new ArgumentException("PhotoType tidak valid.");
            if (file == null || file.ContentLength <= 0 || file.ContentLength > 5242880)
                throw new InvalidOperationException("Ukuran foto harus 1 byte sampai 5 MB.");
            string fileName = Path.GetFileName(file.FileName);
            if (String.IsNullOrWhiteSpace(fileName) || fileName.Length > 255)
                throw new InvalidOperationException("Nama foto tidak valid.");
            byte[] bytes;
            using (var ms = new MemoryStream())
            {
                file.InputStream.CopyTo(ms);
                if (ms.Length < 20 || ms.Length > 5242880)
                    throw new InvalidOperationException("Konten foto tidak valid.");
                bytes = ms.ToArray();
            }
            bool jpeg = bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255;
            bool png = bytes[0] == 137 && bytes[1] == 80 && bytes[2] == 78 && bytes[3] == 71 &&
                bytes[4] == 13 && bytes[5] == 10 && bytes[6] == 26 && bytes[7] == 10;
            if (!jpeg && !png) throw new InvalidOperationException("Hanya JPEG/PNG yang didukung.");
            int width, height;
            try
            {
                using (var stream = new MemoryStream(bytes, false))
                using (var image = Image.FromStream(stream, true, true))
                {
                    var expected = jpeg ? System.Drawing.Imaging.ImageFormat.Jpeg.Guid :
                        System.Drawing.Imaging.ImageFormat.Png.Guid;
                    if (image.RawFormat.Guid != expected)
                        throw new InvalidOperationException("Format isi gambar tidak sesuai.");
                    width = image.Width; height = image.Height;
                }
            }
            catch (ArgumentException) { throw new InvalidOperationException("File gambar rusak."); }
            if (width < 1 || height < 1 || width > 10000 || height > 10000)
                throw new InvalidOperationException("Resolusi gambar tidak valid.");
            byte[] digest;
            using (var sha = SHA256.Create()) digest = sha.ComputeHash(bytes);
            return new PreparedPhoto
            {
                PhotoType = photoType,
                OriginalFileName = fileName,
                Mime = jpeg ? "image/jpeg" : "image/png",
                Extension = jpeg ? ".jpg" : ".png",
                Content = bytes,
                Hash = digest,
                Width = width,
                Height = height
            };
        }

        public int FindSlotInspectionID(string company, string location, DateTime date,
            string shift, int mapID, int slotID)
        {
            RequireShift(shift);
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (var cmd = new SqlCommand(@"
SELECT H.InspectionID FROM dbo.INSPEC_T_H_ParkingInspection H
JOIN dbo.INSPEC_T_D_ParkingInspection D
 ON D.CompanyID=H.CompanyID AND D.LocationID=H.LocationID
 AND D.InspectionID=H.InspectionID AND D.MapID=H.MapID
WHERE H.CompanyID=@c AND H.LocationID=@l AND H.InspectionDate=@dt
 AND H.ShiftCode=@sh AND H.MapID=@map AND D.SlotID=@slot", _mainConnection))
                {
                    Param(cmd, "@c", SqlDbType.VarChar, 20, company);
                    Param(cmd, "@l", SqlDbType.VarChar, 20, location);
                    Param(cmd, "@dt", SqlDbType.Date, 0, date.Date);
                    Param(cmd, "@sh", SqlDbType.VarChar, 10, shift);
                    Param(cmd, "@map", SqlDbType.Int, 0, mapID);
                    Param(cmd, "@slot", SqlDbType.Int, 0, slotID);
                    object v = cmd.ExecuteScalar(); return v == null || v == DBNull.Value ? 0 : Convert.ToInt32(v);
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed)_mainConnection.Close(); }
        }

        public bool HasEvidence(string company, string location, int inspectionID, int slotID, string type)
        {
            if (type != "OVERVIEW" && type != "DAMAGE") throw new ArgumentException("Invalid photo type.");
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (var cmd = new SqlCommand(@"
SELECT CASE WHEN EXISTS(SELECT 1 FROM dbo.INSPEC_T_D_ParkingInspectionPhoto P
 JOIN dbo.INSPEC_T_D_ParkingInspection D ON D.CompanyID=P.CompanyID AND D.LocationID=P.LocationID
 AND D.InspectionID=P.InspectionID AND D.SlotID=P.SlotID
 WHERE P.CompanyID=@c AND P.LocationID=@l AND P.InspectionID=@id
 AND P.SlotID=@slot AND P.PhotoType=@type AND P.IsDeleted=0)
THEN 1 ELSE 0 END", _mainConnection))
                {
                    Param(cmd, "@c", SqlDbType.VarChar, 20, company);
                    Param(cmd, "@l", SqlDbType.VarChar, 20, location);
                    Param(cmd, "@id", SqlDbType.Int, 0, inspectionID);
                    Param(cmd, "@slot", SqlDbType.Int, 0, slotID);
                    Param(cmd, "@type", SqlDbType.VarChar, 20, type);
                    return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed)_mainConnection.Close(); }
        }

        public List<PhotoInfo> ListForShift(string company, string location, DateTime date, string shift)
        {
            RequireShift(shift);
            var result = new List<PhotoInfo>();
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (var cmd = new SqlCommand(@"
SELECT P.PhotoID,H.InspectionID,D.SlotID,D.MapID,P.PhotoType
FROM dbo.INSPEC_T_H_ParkingInspection H
JOIN dbo.INSPEC_T_D_ParkingInspection D
 ON D.CompanyID=H.CompanyID AND D.LocationID=H.LocationID AND D.InspectionID=H.InspectionID AND D.MapID=H.MapID
JOIN dbo.INSPEC_T_D_ParkingInspectionPhoto P
 ON P.CompanyID=D.CompanyID AND P.LocationID=D.LocationID AND P.InspectionID=D.InspectionID AND P.SlotID=D.SlotID
WHERE H.CompanyID=@c AND H.LocationID=@l AND H.InspectionDate=@dt
 AND H.ShiftCode=@sh AND P.IsDeleted=0 ORDER BY P.PhotoID", _mainConnection))
                {
                    Param(cmd, "@c", SqlDbType.VarChar, 20, company);
                    Param(cmd, "@l", SqlDbType.VarChar, 20, location);
                    Param(cmd, "@dt", SqlDbType.Date, 0, date.Date);
                    Param(cmd, "@sh", SqlDbType.VarChar, 10, shift);
                    using (var r = cmd.ExecuteReader()) while (r.Read())
                            result.Add(new PhotoInfo
                            {
                                PhotoID = Convert.ToInt64(r[0]),
                                InspectionID = Convert.ToInt32(r[1]),
                                ObjectID = Convert.ToInt32(r[2]),
                                MapID = Convert.ToInt32(r[3]),
                                PhotoType = Convert.ToString(r[4])
                            });
                }
                return result;
            }
            finally { if (_mainConnection.State != ConnectionState.Closed)_mainConnection.Close(); }
        }

        public long Commit(string root, string company, string location, DateTime date,
            string shift, int inspectionID, int mapID, int slotID, PreparedPhoto photo, string actor)
        {
            RequireShift(shift); company = Segment(company); location = Segment(location);
            if (photo == null || inspectionID <= 0 || slotID <= 0 || mapID <= 0 || String.IsNullOrWhiteSpace(actor))
                throw new ArgumentException("Parameter penyimpanan foto tidak valid.");
            string key = "INSPEC/Parking/" + company + "_" + location + "/" + slotID +
                "/InspecPhotos/" + date.ToString("yyyy-MM-dd") + "/" + Guid.NewGuid().ToString("N") + photo.Extension;
            string path = ResolvePath(root, key, company, location);
            bool written = false;
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                // Explicit validation before filesystem write. The SP rechecks DRAFT under lock.
                using (var lookup = new SqlCommand(@"
SELECT COUNT(*) FROM dbo.INSPEC_T_H_ParkingInspection H
JOIN dbo.INSPEC_T_D_ParkingInspection D
 ON D.CompanyID=H.CompanyID AND D.LocationID=H.LocationID AND D.InspectionID=H.InspectionID AND D.MapID=H.MapID
WHERE H.CompanyID=@c AND H.LocationID=@l AND H.InspectionDate=@dt
 AND H.ShiftCode=@sh AND H.WorkflowStatus='DRAFT'
 AND H.InspectionID=@id AND H.MapID=@map AND D.SlotID=@slot
 AND NOT EXISTS(SELECT 1 FROM dbo.INSPEC_T_H_ParkingInspectionDaily DD
 WHERE DD.CompanyID=H.CompanyID AND DD.LocationID=H.LocationID
 AND DD.InspectionDate=H.InspectionDate AND DD.WorkflowStatus<>'DRAFT')
 AND NOT EXISTS(SELECT 1 FROM dbo.INSPEC_T_ParkingApprovalHistory A
 WHERE A.CompanyID=H.CompanyID AND A.LocationID=H.LocationID AND A.InspectionDate=H.InspectionDate
 AND A.ActionCode='VERIFIED' AND A.ShiftCode=H.ShiftCode)", _mainConnection))
                {
                    Param(lookup, "@c", SqlDbType.VarChar, 20, company);
                    Param(lookup, "@l", SqlDbType.VarChar, 20, location);
                    Param(lookup, "@dt", SqlDbType.Date, 0, date.Date);
                    Param(lookup, "@sh", SqlDbType.VarChar, 10, shift);
                    Param(lookup, "@id", SqlDbType.Int, 0, inspectionID);
                    Param(lookup, "@map", SqlDbType.Int, 0, mapID);
                    Param(lookup, "@slot", SqlDbType.Int, 0, slotID);
                    if (Convert.ToInt32(lookup.ExecuteScalar()) != 1)
                        throw new InvalidOperationException("Transaksi foto tidak DRAFT atau scope/shift berubah.");
                }
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    fs.Write(photo.Content, 0, photo.Content.Length);
                written = true;
                using (var cmd = new SqlCommand("dbo.spINSPEC_AddParkingInspectionPhoto", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    Param(cmd, "@CompanyID", SqlDbType.VarChar, 20, company);
                    Param(cmd, "@LocationID", SqlDbType.VarChar, 20, location);
                    Param(cmd, "@InspectionID", SqlDbType.Int, 0, inspectionID);
                    Param(cmd, "@SlotID", SqlDbType.Int, 0, slotID);
                    Param(cmd, "@PhotoType", SqlDbType.VarChar, 20, photo.PhotoType);
                    Param(cmd, "@StorageKey", SqlDbType.NVarChar, 450, key);
                    Param(cmd, "@OriginalFileName", SqlDbType.NVarChar, 255, photo.OriginalFileName);
                    Param(cmd, "@MimeType", SqlDbType.VarChar, 30, photo.Mime);
                    Param(cmd, "@FileSizeBytes", SqlDbType.BigInt, 0, photo.Content.LongLength);
                    Param(cmd, "@WidthPixels", SqlDbType.Int, 0, photo.Width);
                    Param(cmd, "@HeightPixels", SqlDbType.Int, 0, photo.Height);
                    Param(cmd, "@Sha256", SqlDbType.VarBinary, 32, photo.Hash);
                    Param(cmd, "@UploadedBy", SqlDbType.NVarChar, 200, actor);
                    return Convert.ToInt64(cmd.ExecuteScalar());
                }
            }
            catch
            {
                if (written) try { File.Delete(path); }
                    catch (Exception cleanup)
                    { System.Diagnostics.Trace.TraceError("[PARKING PHOTO] orphan cleanup failed: " + cleanup); }
                throw;
            }
            finally { if (_mainConnection.State != ConnectionState.Closed)_mainConnection.Close(); }
        }

        // R2E-02B: Internal report-only read, bound to the exact inspection/shift/slot.
        // This is NOT a public HTTP endpoint. Only use after server-side report authorization.
        internal byte[] ReadForReport(string root, string company, string location, DateTime date,
            string shift, int inspectionID, int mapID, int slotID, long photoID)
        {
            RequireShift(shift);
            company = Segment(company); location = Segment(location);
            if (inspectionID <= 0 || mapID <= 0 || slotID <= 0 || photoID <= 0)
                throw new ArgumentException("Invalid report photo identity.");
            string key = null, mime = null;
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                const string sql = @"SELECT P.StorageKey,P.MimeType
FROM dbo.INSPEC_T_D_ParkingInspectionPhoto P
INNER JOIN dbo.INSPEC_T_D_ParkingInspection D
 ON D.CompanyID=P.CompanyID AND D.LocationID=P.LocationID
 AND D.InspectionID=P.InspectionID AND D.SlotID=P.SlotID
INNER JOIN dbo.INSPEC_T_H_ParkingInspection H
 ON H.CompanyID=D.CompanyID AND H.LocationID=D.LocationID
 AND H.InspectionID=D.InspectionID AND H.MapID=D.MapID
WHERE P.PhotoID=@PhotoID AND P.IsDeleted=0
 AND P.CompanyID=@CompanyID AND P.LocationID=@LocationID
 AND P.InspectionID=@InspectionID AND P.SlotID=@SlotID
 AND D.MapID=@MapID AND H.InspectionDate=@InspectionDate
 AND H.ShiftCode=@ShiftCode";
                using (var cmd = new SqlCommand(sql, _mainConnection))
                {
                    Param(cmd, "@PhotoID", SqlDbType.BigInt, 0, photoID);
                    Param(cmd, "@CompanyID", SqlDbType.VarChar, 20, company);
                    Param(cmd, "@LocationID", SqlDbType.VarChar, 20, location);
                    Param(cmd, "@InspectionID", SqlDbType.Int, 0, inspectionID);
                    Param(cmd, "@SlotID", SqlDbType.Int, 0, slotID);
                    Param(cmd, "@MapID", SqlDbType.Int, 0, mapID);
                    Param(cmd, "@InspectionDate", SqlDbType.Date, 0, date.Date);
                    Param(cmd, "@ShiftCode", SqlDbType.VarChar, 10, shift);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (r.Read()) { key = Convert.ToString(r[0]); mime = Convert.ToString(r[1]); }
                    }
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
            if (key == null || (mime != "image/png" && mime != "image/jpeg"))
                throw new FileNotFoundException("Report photo not found in specified scope and shift.");
            string path = ResolvePath(root, key, company, location);
            var info = new FileInfo(path);
            if (!info.Exists || info.Length < 1 || info.Length > 5242880)
                throw new FileNotFoundException("Report photo missing or too large.");
            byte[] bytes = File.ReadAllBytes(path);
            if (mime == "image/png" && !(bytes.Length >= 8 && bytes[0] == 137 && bytes[1] == 80))
                throw new InvalidOperationException("Report photo mime mismatch (PNG).");
            if (mime == "image/jpeg" && !(bytes.Length >= 3 && bytes[0] == 255 && bytes[1] == 216))
                throw new InvalidOperationException("Report photo mime mismatch (JPEG).");
            return bytes;
        }

        public byte[] ReadForUser(string root, string actor, DateTime date, string shift, long photoID, out string mime)
        {
            RequireShift(shift);
            if (String.IsNullOrWhiteSpace(actor) || photoID <= 0)
                throw new UnauthorizedAccessException("Identitas pengguna tidak valid.");
            string key = null, company = null, location = null; mime = null;
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (var cmd = new SqlCommand(@"
SELECT P.StorageKey,P.MimeType,H.CompanyID,H.LocationID
FROM dbo.INSPEC_T_D_ParkingInspectionPhoto P
JOIN dbo.INSPEC_T_H_ParkingInspection H
 ON H.CompanyID=P.CompanyID AND H.LocationID=P.LocationID AND H.InspectionID=P.InspectionID
JOIN dbo.INSPEC_T_D_ParkingInspection D
 ON D.CompanyID=P.CompanyID AND D.LocationID=P.LocationID AND D.InspectionID=P.InspectionID AND D.SlotID=P.SlotID AND D.MapID=H.MapID
WHERE P.PhotoID=@id AND P.IsDeleted=0 AND H.InspectionDate=@dt AND H.ShiftCode=@sh
 AND EXISTS(SELECT 1 FROM dbo.SysWebUser U
 WHERE U.UserID=@actor AND U.IsActive=1
 AND EXISTS(SELECT 1 FROM dbo.SysWebUserCompanyLocation CL
 WHERE CL.UserID=U.UserID AND UPPER(CL.AppID)='INSPEC' AND CL.CompanyID=H.CompanyID AND CL.LocationID=H.LocationID)
 AND EXISTS(SELECT 1 FROM dbo.SysWebUserGroup G
 WHERE G.isActive=1 AND (G.UserGroupID=U.UserGroupID OR EXISTS(
 SELECT 1 FROM dbo.SysWebUserUserGroup UG WHERE UG.UserID=U.UserID AND UG.UserGroupID=G.UserGroupID))
 AND EXISTS(SELECT 1 FROM dbo.SysWebUserGroupApp GA WHERE GA.UserGroupID=G.UserGroupID AND UPPER(GA.AppID)='INSPECFO')
 AND EXISTS(SELECT 1 FROM dbo.SysWebUserGroupMenu GM JOIN dbo.SysWebMenu M ON M.MenuID=GM.MenuID
 WHERE GM.UserGroupID=G.UserGroupID AND GM.MenuID=20024 AND UPPER(M.AppID)='INSPECFO' AND M.isActive=1)))", _mainConnection))
                {
                    Param(cmd, "@id", SqlDbType.BigInt, 0, photoID);
                    Param(cmd, "@dt", SqlDbType.Date, 0, date.Date);
                    Param(cmd, "@sh", SqlDbType.VarChar, 10, shift);
                    Param(cmd, "@actor", SqlDbType.VarChar, 50, actor);
                    using (var r = cmd.ExecuteReader()) if (r.Read())
                        {
                            key = Convert.ToString(r[0]); mime = Convert.ToString(r[1]);
                            company = Convert.ToString(r[2]); location = Convert.ToString(r[3]);
                        }
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed)_mainConnection.Close(); }
            if (key == null) throw new FileNotFoundException("Foto tidak ditemukan atau tidak berizin.");
            if (mime != "image/png" && mime != "image/jpeg") throw new FileNotFoundException("Mime foto tidak valid.");
            string path = ResolvePath(root, key, company, location);
            if (!File.Exists(path)) throw new FileNotFoundException("File foto tidak ditemukan.");
            return File.ReadAllBytes(path);
        }
    }
}
