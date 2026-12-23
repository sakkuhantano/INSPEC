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
    public partial class Help : Page
    {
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
                DataTable d = br.EQueryP(
                    @"SELECT HelpDocumentID,DocumentKey,PublishedTitle AS Title,PublishedCategory AS Category,PublishedDisplayOrder AS DisplayOrder,
                             RIGHT('00'+CONVERT(VARCHAR(10),PublishedDisplayOrder),2) AS DisplayNo
                      FROM dbo.INSPEC_M_HelpDocument
                      WHERE IsActive=1 AND IsPublished=1 AND PublishedContentHTML IS NOT NULL
                      ORDER BY PublishedDisplayOrder,HelpDocumentID",
                    new SqlParameter[0]
                );
                rptHelpDocuments.DataSource = d;
                rptHelpDocuments.DataBind();
            }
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
                !fileName.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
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