using System;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Text;
using System.Web;
using System.Web.UI;
using WAL;

namespace INSPEC.Secure
{
    public partial class Help : WAL.PB
    {
        private static readonly string[] LegacyHelpDocumentFiles = new string[]
        {
            "01-Getting-Started.html",
            "02-Inspection-Entry-Staff.html",
            "03-Checklist-Photos-Summary.html",
            "04-Offline-and-Sync.html",
            "05-SPV-Inspection-Approval.html",
            "06-Chief-Batch-Approval.html",
            "07-Outstanding-Inspection.html",
            "08-Work-Orders.html",
            "09-Daily-Log.html",
            "10-Meter-Reading.html",
            "11-Motor-Inspection.html",
            "12-Profile-and-Settings.html",
            "13-Lighting-and-Parking-Inspection.html",
            "14-FAQ-Troubleshooting.html"
        };

        private bool isArticleRequest;
        private string articleResponse = String.Empty;

        protected void Page_Load(object sender, EventArgs e)
        {
            string requestedFile = (Request.QueryString["article"] ?? String.Empty).Trim();
            if (!String.IsNullOrWhiteSpace(requestedFile))
            {
                isArticleRequest = true;
                Response.Clear();
                Response.ContentType = "text/html";
                Response.ContentEncoding = Encoding.UTF8;
                Response.Charset = "utf-8";
                Response.Cache.SetCacheability(HttpCacheability.NoCache);
                Response.Cache.SetNoStore();
                Response.TrySkipIisCustomErrors = true;
                articleResponse = ReadHelpDocument(requestedFile);
                return;
            }

            if (!IsPostBack)
            {
                BindHelpDocuments();
                lnkHelpEditor.Visible = IsAdministrator();
            }
        }

        protected override void Render(HtmlTextWriter writer)
        {
            if (isArticleRequest)
            {
                writer.Write(articleResponse);
                return;
            }
            base.Render(writer);
        }

        private void BindHelpDocuments()
        {
            using (var br = new WAL.BR.CF())
            {
                DataTable d;
                try
                {
                    d = br.EQueryP(
                        @"SELECT HelpDocumentID,DocumentKey,PublishedTitle AS Title,PublishedCategory AS Category,PublishedDisplayOrder AS DisplayOrder,
                                 RIGHT('00'+CONVERT(VARCHAR(10),PublishedDisplayOrder),2) AS DisplayNo
                          FROM dbo.INSPEC_M_HelpDocument
                          WHERE IsActive=1 AND IsPublished=1 AND PublishedContentHTML IS NOT NULL
                          ORDER BY PublishedDisplayOrder,HelpDocumentID",
                        new SqlParameter[0]
                    );
                }
                catch
                {
                    // Keep the existing Help navigation available until the SQL migration is run.
                    d = GetLegacyHelpDocuments();
                }
                rptHelpDocuments.DataSource = d;
                rptHelpDocuments.DataBind();
            }
        }

        private static DataTable GetLegacyHelpDocuments()
        {
            DataTable d = new DataTable();
            d.Columns.Add("DocumentKey", typeof(string));
            d.Columns.Add("Category", typeof(string));
            d.Columns.Add("DisplayNo", typeof(string));
            d.Columns.Add("Title", typeof(string));
            string[,] rows = new string[,]
            {
                { "01-Getting-Started.html", "basics", "01", "Mulai menggunakan INSPEC" },
                { "02-Inspection-Entry-Staff.html", "staff", "02", "Staff – Inspection Entry" },
                { "03-Checklist-Photos-Summary.html", "staff", "03", "Checklist, foto & summary" },
                { "04-Offline-and-Sync.html", "offline", "04", "Draft, offline & Sync" },
                { "05-SPV-Inspection-Approval.html", "spv", "05", "SPV – Inspection Approval" },
                { "06-Chief-Batch-Approval.html", "chief", "06", "Chief – Batch Approval" },
                { "07-Outstanding-Inspection.html", "schedule", "07", "Outstanding Inspection" },
                { "08-Work-Orders.html", "modules", "08", "Work Orders" },
                { "09-Daily-Log.html", "modules", "09", "Daily Log" },
                { "10-Meter-Reading.html", "modules", "10", "Meter Reading" },
                { "11-Motor-Inspection.html", "staff", "11", "Staff – Inspection Motor" },
                { "13-Lighting-and-Parking-Inspection.html", "modules", "12", "Lighting & Parking Inspection" },
                { "12-Profile-and-Settings.html", "basics", "13", "Profile & Settings" },
                { "14-FAQ-Troubleshooting.html", "basics", "14", "FAQ & Troubleshooting" }
            };
            for (int i = 0; i < rows.GetLength(0); i++)
                d.Rows.Add(rows[i, 0], rows[i, 1], rows[i, 2], rows[i, 3]);
            return d;
        }
        
        private bool IsAdministrator()
        {
            string employeeId = String.Empty;
            try { employeeId = Convert.ToString(Master.Mn_EmployeeID).Trim(); }
            catch { return false; }
            if (employeeId.Length == 0) return false;

            using (var br = new WAL.BR.CF())
            {
                DataTable d = br.EQueryP(
                    @"SELECT CASE WHEN EXISTS(
                        SELECT 1 FROM dbo.SysWebUserUserGroup
                        WHERE UserID=@U AND UserGroupID='administrator'
                      ) THEN 1 ELSE 0 END AS IsAdmin",
                    new SqlParameter[] { new SqlParameter("@U", employeeId) }
                );
                return d.Rows.Count > 0 && Convert.ToInt32(d.Rows[0]["IsAdmin"]) == 1;
            }
        }

        private string ReadHelpDocument(string documentKey)
        {
            // DocumentKey is a database key, never a physical path.
            try
            {
                using (var br = new WAL.BR.CF())
                {
                    DataTable d = br.EQueryP(
                        @"SELECT TOP 1 PublishedContentHTML
                          FROM dbo.INSPEC_M_HelpDocument
                          WHERE DocumentKey=@K AND IsActive=1 AND IsPublished=1 AND PublishedContentHTML IS NOT NULL",
                        new SqlParameter[] { new SqlParameter("@K", documentKey) }
                    );
                    if (d.Rows.Count > 0)
                        return Convert.ToString(d.Rows[0]["PublishedContentHTML"]);
                }
            }
            catch
            {
                // Keep the existing HTML source available during the SQL migration window.
            }

            return ReadLegacyHelpDocument(documentKey);
        }

        private string ReadLegacyHelpDocument(string fileName)
        {
            if (Path.GetFileName(fileName) != fileName ||
                Array.IndexOf(LegacyHelpDocumentFiles, fileName) < 0)
                return NotFoundArticle();

            string bundledFolder = Server.MapPath("~/HelpDocs");
            string bundledPath = Path.Combine(bundledFolder, fileName);
            string externalFolder = GetExternalHelpFolder();

            if (!String.IsNullOrWhiteSpace(externalFolder))
            {
                try
                {
                    string externalPath = Path.Combine(externalFolder, fileName);
                    if (File.Exists(externalPath))
                        return File.ReadAllText(externalPath, Encoding.UTF8);
                }
                catch { }
            }

            if (File.Exists(bundledPath))
                return File.ReadAllText(bundledPath, Encoding.UTF8);

            return NotFoundArticle();
        }

        private static string NotFoundArticle()
        {
            return "<article class=\"help-article\"><h2>Panduan tidak ditemukan</h2><p>Artikel yang diminta tidak tersedia atau belum diterbitkan.</p></article>";
        }

        private static string GetExternalHelpFolder()
        {
            string webFolder = (PB.Path_WebFolder1 ?? String.Empty).Trim();
            if (String.IsNullOrWhiteSpace(webFolder))
                return String.Empty;
            return Path.Combine(webFolder, "INSPEC", "Help");
        }
    }
}