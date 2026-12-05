using System;
using System.Data;
using System.Web;
using System.Web.Services;
using System.Web.UI;
using System.Data.SqlClient;
using System.Collections.Generic;
using System.Configuration;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text.RegularExpressions;
using WAL;

namespace INSPEC.Secure
{
    public partial class profilesetting : System.Web.UI.Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            string employeeID = GFC.CurrentEmployeeID();
            if (!IsPostBack)
                LoadOrganizationProfile(employeeID);
        }

        private void LoadOrganizationProfile(string employeeID)
        {
            string sectionList = GFC.GetEmployeeSection(employeeID);
            var sectionIDs = new List<string>();
            var profitCenters = new List<string>();
            using (var br = new WAL.BR.CF())
            {
                DataTable sections = br.EQueryP(@"
SELECT DISTINCT S.SectionID, ISNULL(S.ProfitCenterNo,'') AS ProfitCenterNo
FROM dbo.PIP_M_Section S
WHERE EXISTS (
    SELECT 1 FROM dbo.SplitStringConvertToTable(@SectionList,';') A
    WHERE UPPER(LTRIM(RTRIM(A.val)))=UPPER(LTRIM(RTRIM(S.SectionID)))
)
ORDER BY S.SectionID",
                    new SqlParameter[] { new SqlParameter("@SectionList", sectionList ?? "") });

                foreach (DataRow row in sections.Rows)
                {
                    string sectionID = Convert.ToString(row["SectionID"]).Trim();
                    string profitCenter = Convert.ToString(row["ProfitCenterNo"]).Trim();
                    if (!String.IsNullOrEmpty(sectionID) && !sectionIDs.Contains(sectionID))
                        sectionIDs.Add(sectionID);
                    if (!String.IsNullOrEmpty(profitCenter) && !profitCenters.Contains(profitCenter))
                        profitCenters.Add(profitCenter);
                }
            }
            litSectionID.Text = sectionIDs.Count == 0 ? "-" :
                HttpUtility.HtmlEncode(String.Join(", ", sectionIDs.ToArray()));
            litProfitCenter.Text = profitCenters.Count == 0 ? "-" :
                HttpUtility.HtmlEncode(String.Join(", ", profitCenters.ToArray()));
        }

        private static string GetPersonalPhotoDirectory()
        {
            string root = ConfigurationManager.AppSettings["Path_WebFolder1"];
            if (String.IsNullOrWhiteSpace(root)) throw new ConfigurationErrorsException("Path_WebFolder1 is not configured.");
            return Path.Combine(root, "INSPEC", "PersonalPhoto");
        }

        private static string GetPersonalPhotoUrl(string employeeID)
        {
            if (String.IsNullOrWhiteSpace(employeeID) || !Regex.IsMatch(employeeID, @"^[A-Za-z0-9_-]{1,30}$")) return String.Empty;
            string directory = GetPersonalPhotoDirectory();
            string[] extensions = new string[] { ".jpg", ".jpeg", ".png", ".bmp" };
            string baseUrl = (ConfigurationManager.AppSettings["Url_WebFolder1"] ?? "/ToolsLib/").TrimEnd('/') + "/INSPEC/PersonalPhoto/";
            foreach (string extension in extensions)
            {
                string photoPath = Path.Combine(directory, employeeID + extension);
                if (File.Exists(photoPath))
                    return baseUrl + HttpUtility.UrlEncode(employeeID) + extension +
                        "?v=" + File.GetLastWriteTimeUtc(photoPath).Ticks.ToString();
            }
            return String.Empty;
        }

        [WebMethod]
        public static object GetPersonalPhotoUrl()
        {
            string employeeID = (GFC.CurrentEmployeeID() ?? "").Trim();
            if (String.IsNullOrEmpty(employeeID)) throw new HttpException(401, "Authenticated employee could not be resolved.");
            return new { url = GetPersonalPhotoUrl(employeeID) };
        }

        [WebMethod]
        public static object SavePersonalPhoto(string p_dataUrl)
        {
            string employeeID = (GFC.CurrentEmployeeID() ?? "").Trim();
            if (String.IsNullOrEmpty(employeeID) || !Regex.IsMatch(employeeID, @"^[A-Za-z0-9_-]{1,30}$"))
                throw new HttpException(401, "Authenticated employee could not be resolved.");
            if (String.IsNullOrWhiteSpace(p_dataUrl) || !p_dataUrl.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
                return new { message = "File foto tidak valid.", url = "" };
            int comma = p_dataUrl.IndexOf(',');
            if (comma < 0) return new { message = "Data foto tidak valid.", url = "" };
            byte[] bytes;
            try { bytes = Convert.FromBase64String(p_dataUrl.Substring(comma + 1)); }
            catch { return new { message = "Data foto tidak valid.", url = "" }; }
            if (bytes.Length == 0 || bytes.Length > 3 * 1024 * 1024) return new { message = "Ukuran foto maksimal 3 MB.", url = "" };

            string extension;
            try
            {
                using (MemoryStream stream = new MemoryStream(bytes))
                using (Image image = Image.FromStream(stream, false, true))
                {
                    Guid format = image.RawFormat.Guid;
                    if (format == ImageFormat.Jpeg.Guid) extension = ".jpg";
                    else if (format == ImageFormat.Png.Guid) extension = ".png";
                    else if (format == ImageFormat.Bmp.Guid) extension = ".bmp";
                    else return new { message = "Format foto harus JPG, PNG, atau BMP.", url = "" };
                    if (image.Width < 1 || image.Height < 1 || image.Width > 6000 || image.Height > 6000)
                        return new { message = "Dimensi foto tidak valid atau terlalu besar.", url = "" };
                }
            }
            catch { return new { message = "File bukan gambar yang valid.", url = "" }; }

            string directory = GetPersonalPhotoDirectory();
            if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
            string tempPath = Path.Combine(directory, employeeID + ".uploading");
            string finalPath = Path.Combine(directory, employeeID + extension);
            string[] oldExtensions = new string[] { ".jpg", ".jpeg", ".png", ".bmp" };
            try
            {
                File.WriteAllBytes(tempPath, bytes);
                if (File.Exists(finalPath))
                    File.Replace(tempPath, finalPath, null);
                else
                    File.Move(tempPath, finalPath);

                foreach (string oldExtension in oldExtensions)
                {
                    string oldPath = Path.Combine(directory, employeeID + oldExtension);
                    if (File.Exists(oldPath) && !String.Equals(oldPath, finalPath, StringComparison.OrdinalIgnoreCase))
                        File.Delete(oldPath);
                }
            }
            catch
            {
                return new { message = "Foto tidak dapat disimpan. Periksa izin folder PersonalPhoto.", url = "" };
            }
            finally { if (File.Exists(tempPath)) File.Delete(tempPath); }
            return new { message = "ok", url = GetPersonalPhotoUrl(employeeID) };
        }

        [WebMethod]
        public static object SaveSetting(string p_employeeid, string p_oldpassword, string p_newpassword, string p_theme)
        {
            string employeeID = (GFC.CurrentEmployeeID() ?? "").Trim();
            string requestedEmployeeID = (p_employeeid ?? "").Trim();

            // The client sends getLoginData().employeeid; verify it against the authenticated server identity.
            if (String.IsNullOrEmpty(employeeID) ||
                !String.Equals(requestedEmployeeID, employeeID, StringComparison.OrdinalIgnoreCase))
                throw new HttpException(401, "The authenticated INSPEC employee ID is invalid.");

            using (var oUser = new WAL.BR.CF())
            {
                DataTable dt = oUser.EQueryP(
                    "SELECT Password FROM dbo.SysWebUser WHERE EmployeeID=@EmployeeID AND IsActive=1",
                    new SqlParameter[] { new SqlParameter("@EmployeeID", employeeID) });
                if (dt.Rows.Count != 1) throw new HttpException(401, "The authenticated INSPEC user could not be resolved.");

                string oldHash = oUser.GetHashStringSQL(p_oldpassword ?? "");
                if (!String.IsNullOrEmpty(p_newpassword) &&
                    Convert.ToString(dt.Rows[0]["Password"]).Trim() != oldHash.Trim())
                    return new { message = "Wrong password" };

                if (!String.IsNullOrEmpty(p_newpassword))
                    oUser.EQueryP(
                        @"UPDATE dbo.SysWebUser
                          SET Password=@Password,
                              UserUpdate=@UserUpdate,
                              UpdateDate=GETDATE()
                          WHERE EmployeeID=@EmployeeID AND IsActive=1",
                        new SqlParameter[]
                        {
                            new SqlParameter("@Password", oUser.GetHashStringSQL(p_newpassword)),
                            new SqlParameter("@UserUpdate", employeeID),
                            new SqlParameter("@EmployeeID", employeeID)
                        });

                DataTable inspecUser = oUser.EQuery(
                    "SELECT TOP 1 UserID, Theme, IsActive, SectionList FROM INSPEC_User WHERE UserID=@EmployeeID",
                    "@EmployeeID=" + employeeID);

                if (inspecUser.Rows.Count == 0)
                {
                    DataTable employee = oUser.EQuery(
                        "SELECT TOP 1 ISNULL(SectionID, '') SectionID FROM M_HRD_Employee WHERE EmployeeID=@EmployeeID",
                        "@EmployeeID=" + employeeID);
                    string sectionList = employee.Rows.Count == 0
                        ? ""
                        : Convert.ToString(employee.Rows[0]["SectionID"]).Trim();

                    oUser.EQuery(
                        @"INSERT INTO INSPEC_User (UserID, Theme, IsActive, SectionList)
                          VALUES (@UserID, @Theme, 1, @SectionList)",
                        "@UserID=" + employeeID + GF.Str2 +
                        "@Theme=" + (p_theme ?? "") + GF.Str2 +
                        "@SectionList=" + sectionList);
                }
                else
                {
                    oUser.EQuery(
                        "UPDATE INSPEC_User SET Theme=@Theme WHERE UserID=@UserID",
                        "@UserID=" + employeeID + GF.Str2 + "@Theme=" + (p_theme ?? ""));
                }

                return new { message = "ok" };
            }
        }
    }
}