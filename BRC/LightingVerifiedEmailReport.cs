// INSPEC.BRC - .NET Framework 4.5 / C# 5
using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Web;
using WAL;

namespace INSPEC.BRC
{
    public static class LightingVerifiedEmailReport
    {
        public static bool Send(string company, string location, long inspectionId,
            string from, string recipient, string subject, string eventCode)
        {
            if (eventCode != "VERIFIED" && eventCode != "ACKNOWLEDGED_1")
                throw new ArgumentException("Unsupported Lighting notification event.", "eventCode");
            DateTime date;
            using (var inspection = new T_LightingInspection())
                date = inspection.GetLightingInspectionDateById(company, location, inspectionId);
            System.Data.DataSet checklist;
            using (var inspection = new T_LightingInspection())
                checklist = inspection.GetLightingChecklist(company, location, date);
            if (checklist.Tables[0].Rows.Count != 1 ||
                Convert.ToInt64(checklist.Tables[0].Rows[0]["InspectionID"]) != inspectionId ||
                !checklist.Tables[0].Columns.Contains("UserApprove1") ||
                !checklist.Tables[0].Columns.Contains("UserApprove2") ||
                (eventCode == "ACKNOWLEDGED_1" &&
                    !checklist.Tables[0].Columns.Contains("UserApprove3")))
                throw new InvalidOperationException("Lighting inspection or inspector is unavailable.");
            var header = checklist.Tables[0].Rows[0];
            string inspector = Convert.ToString(header["UserApprove1"]);
            string verifier = Convert.ToString(header["UserApprove2"]);
            string acknowledger1 = eventCode == "ACKNOWLEDGED_1"
                ? Convert.ToString(header["UserApprove3"]) : null;
            if (String.IsNullOrWhiteSpace(inspector) ||
                String.IsNullOrWhiteSpace(verifier) ||
                (eventCode == "ACKNOWLEDGED_1" && String.IsNullOrWhiteSpace(acknowledger1)))
                throw new InvalidOperationException("Lighting approval names are unavailable.");
            string baseUrl = ConfigurationManager.AppSettings["INSPECLightingBaseUrl"];
            Uri parsed;
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out parsed) ||
                (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps) ||
                !String.IsNullOrEmpty(parsed.UserInfo) ||
                !String.IsNullOrEmpty(parsed.Fragment) ||
                !parsed.AbsolutePath.EndsWith("/Secure/T_LightingInspection.aspx", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("INSPECLightingBaseUrl must point to the Lighting Inspection page.");
            var link = new UriBuilder(parsed);
            link.Query = "date=" + date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string status = eventCode == "VERIFIED" ? "VERIFIED" : "ACKNOWLEDGED_1";
            string htmlBody = "<p>Inspeksi lighting menunggu persetujuan Anda.</p>" +
                "<p>Tanggal inspeksi: " + HttpUtility.HtmlEncode(date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)) + "<br/>" +
                "Inspektor: " + HttpUtility.HtmlEncode(inspector) + "<br/>" +
                "Verified by: " + HttpUtility.HtmlEncode(verifier) + "<br/>" +
                (eventCode == "ACKNOWLEDGED_1" ?
                    "Acknowledged by 1: " + HttpUtility.HtmlEncode(acknowledger1) + "<br/>" : "") +
                "Status terakhir: " + status + "</p>" +
                "<p><a href=\"" + HttpUtility.HtmlAttributeEncode(link.Uri.AbsoluteUri) +
                "\" style=\"color:#1769aa;text-decoration:underline\">Buka Lighting Inspection</a></p>";
            // Must be the server physical folder matching /WebFolder/Images/.
            string root = ConfigurationManager.AppSettings["INSPECLightingImagePhysicalRoot"];
            if (String.IsNullOrWhiteSpace(root)) throw new InvalidOperationException("INSPECLightingImagePhysicalRoot missing.");
            var attachments = new LightingInspectionPngRenderer(root).Render(company, location, inspectionId);
            // GF.SplitStr uses semicolon as the default separator.
            const string delimiter = ";";
            if (attachments.Any(a => a.FileName.Contains(delimiter)))
                throw new InvalidOperationException("Attachment filename conflicts with delimiter.");
            string dir = Path.Combine(Path.GetTempPath(), "INSPEC-Lighting-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var paths = new List<string>();
                var titles = new List<string>();
                foreach (var attachment in attachments)
                {
                    string path = Path.Combine(dir, attachment.FileName);
                    if (path.Contains(delimiter))
                        throw new InvalidOperationException("Temporary attachment path contains a semicolon.");
                    File.WriteAllBytes(path, attachment.Content);
                    paths.Add(path);
                    titles.Add(attachment.FileName);
                }
                return GF.SendEmail(from, "INSPEC Lighting Inspection", recipient, subject,
                    htmlBody, "", "", String.Join(delimiter, titles), String.Join(delimiter, paths));
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch (Exception ex) { System.Diagnostics.Trace.TraceError("INSPEC temp PNG cleanup failed: " + ex); }
            }
        }
    }
}
