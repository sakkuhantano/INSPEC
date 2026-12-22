using System;
using System.IO;
using System.Text;
using System.Web;
using System.Web.UI;
using WAL;

namespace INSPEC.Secure
{
    public partial class Help : Page
    {
        private static readonly string[] HelpDocumentFiles = new string[]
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
            "13-FAQ-Troubleshooting.html",
            "13-Lighting-and-Parking-Inspection.html"
        };

        private bool isArticleRequest;
        private string articleResponse = String.Empty;

        protected void Page_Load(object sender, EventArgs e)
        {
            string requestedFile = (Request.QueryString["article"] ?? String.Empty).Trim();
            if (String.IsNullOrWhiteSpace(requestedFile))
                return;

            isArticleRequest = true;
            Response.Clear();
            Response.ContentType = "text/html";
            Response.ContentEncoding = Encoding.UTF8;
            Response.Charset = "utf-8";
            Response.Cache.SetCacheability(HttpCacheability.NoCache);
            Response.Cache.SetNoStore();
            Response.TrySkipIisCustomErrors = true;

            // Only the known Help article filenames can be requested. Never
            // accept an arbitrary path from the query string.
            bool isAllowed = Array.IndexOf(HelpDocumentFiles, requestedFile) >= 0;
            if (!isAllowed)
            {
                Response.StatusCode = 404;
                articleResponse = "<article class=\"help-article\"><h2>Panduan tidak ditemukan</h2><p>Artikel yang diminta tidak tersedia.</p></article>";
                return;
            }

            articleResponse = ReadHelpDocument(requestedFile);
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

        private string ReadHelpDocument(string fileName)
        {
            string bundledFolder = Server.MapPath("~/HelpDocs");
            string bundledPath = Path.Combine(bundledFolder, fileName);
            string externalFolder = GetExternalHelpFolder();

            // The shared Help folder remains the primary source. A missing
            // external document is copied from the bundled article once.
            if (!String.IsNullOrWhiteSpace(externalFolder))
            {
                try
                {
                    if (!Directory.Exists(externalFolder))
                        Directory.CreateDirectory(externalFolder);

                    string externalPath = Path.Combine(externalFolder, fileName);
                    if (!File.Exists(externalPath) && File.Exists(bundledPath))
                        File.Copy(bundledPath, externalPath, false);

                    if (File.Exists(externalPath))
                        return File.ReadAllText(externalPath, Encoding.UTF8);
                }
                catch
                {
                    // Use the bundled copy if the shared Help folder is unavailable.
                }
            }

            if (File.Exists(bundledPath))
                return File.ReadAllText(bundledPath, Encoding.UTF8);

            return "<article class=\"help-article\"><h2>Dokumen belum tersedia</h2><p>File panduan " +
                HttpUtility.HtmlEncode(fileName) + " tidak ditemukan.</p></article>";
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
