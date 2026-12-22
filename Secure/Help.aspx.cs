using System;
using System.IO;
using System.Text;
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
            "11-Lighting-and-Parking-Inspection.html",
            "12-Profile-and-Settings.html",
            "13-FAQ-Troubleshooting.html",
            "14-Motor-Inspection.html"
        };

        protected void Page_Load(object sender, EventArgs e)
        {
            StringBuilder html = new StringBuilder();

            foreach (string fileName in HelpDocumentFiles)
                html.Append(ReadHelpDocument(fileName));

            litHelpDocuments.Text = html.ToString();
        }

        private string ReadHelpDocument(string fileName)
        {
            string bundledFolder = Server.MapPath("~/HelpDocs");
            string bundledPath = Path.Combine(bundledFolder, fileName);
            string externalFolder = GetExternalHelpFolder();

            // The shared Help folder is the primary source. Missing documents are
            // copied from the deployed HelpDocs folder once, without overwriting
            // files that an administrator has already customized.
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
                    // Fall back to the copy deployed with the web application.
                    // The Help page remains available when the shared folder is
                    // temporarily unavailable or the application pool is read-only.
                }
            }

            if (File.Exists(bundledPath))
                return File.ReadAllText(bundledPath, Encoding.UTF8);

            return "<article class=\"help-article\" data-help-category=\"basics\"><h2>Dokumen belum tersedia</h2><p>File panduan " +
                System.Web.HttpUtility.HtmlEncode(fileName) + " tidak ditemukan.</p></article>";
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
