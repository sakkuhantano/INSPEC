// INSPEC.BRC - .NET Framework 4.5 / C# 5
// NuGet dependency: Svg (pin a version verified to target net45, e.g. 2.4.x).
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Web;
using Svg;

namespace INSPEC.BRC
{
    public sealed class LightingPngAttachment
    {
        public string FileName { get; set; }
        public byte[] Content { get; set; }
    }

    public sealed class LightingInspectionPngRenderer
    {
        private readonly string _imageRoot;
        public LightingInspectionPngRenderer(string imageRoot)
        {
            if (String.IsNullOrWhiteSpace(imageRoot)) throw new ArgumentException("Image root is required.");
            _imageRoot = Path.GetFullPath(imageRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        }

        public IList<LightingPngAttachment> Render(string company, string location, long inspectionId)
        {
            if (String.IsNullOrWhiteSpace(company) || String.IsNullOrWhiteSpace(location) || inspectionId <= 0)
                throw new ArgumentException("Invalid inspection scope.");
            // Resolve InspectionDate by scoped InspectionID; never trust a date supplied by the email recipient.
            DateTime date = ResolveInspectionDate(company, location, inspectionId);
            DataSet checklist, maps;
            using (var br = new T_LightingInspection()) checklist = br.GetLightingChecklist(company, location, date);
            if (checklist.Tables[0].Rows.Count != 1 || Convert.ToInt64(checklist.Tables[0].Rows[0]["InspectionID"]) != inspectionId)
                throw new DataException("Inspection header changed or is missing.");
            string workflow = Convert.ToString(checklist.Tables[0].Rows[0]["WorkflowStatus"]);

            // Laporan hanya boleh dibuat untuk inspeksi
            // yang sudah mencapai tahap VERIFIED atau lebih lanjut.
            //
            // Mendukung pengiriman ulang email yang tertunda
            // setelah workflow mencapai status final.
            if (workflow != "VERIFIED" &&
                workflow != "ACKNOWLEDGED_1" &&
                workflow != "ACKNOWLEDGED_2" &&
                workflow != "ACKNOWLEDGED") // Legacy compatibility
            {
                throw new DataException(
                    "Lighting Inspection belum VERIFIED.");
            }
            using (var br = new T_LightingInspection()) maps = br.GetLightingInspectionMap(company, location, date);
            if (maps.Tables.Count != 4 || maps.Tables[0].Rows.Count == 0)
                throw new DataException("Inspection snapshot has no maps.");
            var statuses = LightingInspectionSvgBuilder.BuildStatusLookup(checklist.Tables[1]);
            var scheduleIds = checklist.Tables[1].AsEnumerable()
                .Select(r => Convert.ToInt32(r["ScheduleID"])).Distinct().ToList();
            if (scheduleIds.Count == 0) throw new DataException("No inspection schedules.");
            var result = new List<LightingPngAttachment>();
            var builder = new LightingInspectionSvgBuilder();
            foreach (int scheduleId in scheduleIds)
            {
                DataRow schedule = checklist.Tables[1].AsEnumerable().First(r => Convert.ToInt32(r["ScheduleID"]) == scheduleId);
                string scheduleCode = SafeName(Convert.ToString(schedule["ScheduleCode"]));
                foreach (DataRow map in maps.Tables[0].Rows)
                {
                    int mapId = Convert.ToInt32(map["MapID"]);
                    bool hasPaths = maps.Tables[3].AsEnumerable().Any(p => Convert.ToInt32(p["MapID"]) == mapId);
                    if (!hasPaths) continue;
                    string mapCode = SafeName(Convert.ToString(map["MapCode"]));
                    string path = ResolveImagePath(Convert.ToString(map["ImagePath"]));
                    byte[] background = File.ReadAllBytes(path);
                    string mime = Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";
                    string svg = builder.Build(map, maps.Tables[3], statuses, scheduleId, background, mime);
                    double w = Convert.ToDouble(map["ViewBoxWidth"]), h = Convert.ToDouble(map["ViewBoxHeight"]);
                    const double scale = 2.0;
                    int pixelWidth = checked((int)Math.Ceiling(w * scale));
                    int pixelHeight = checked((int)Math.Ceiling(h * scale));
                    if (pixelWidth < 1 || pixelHeight < 1 || pixelWidth > 5000 || pixelHeight > 5000)
                        throw new DataException("Map dimensions exceed PNG limits.");
                    // Svg.NET handles SVG PATH, CIRCLE and embedded image data URI.
                    var document = SvgDocument.FromSvg<SvgDocument>(svg);
                    using (Bitmap bitmap = document.Draw(pixelWidth, pixelHeight))
                    using (var output = new MemoryStream())
                    {
                        if (bitmap == null) throw new InvalidOperationException("SVG rasterization failed.");
                        bitmap.Save(output, ImageFormat.Png);
                        result.Add(new LightingPngAttachment {
                            FileName = "Lighting_" + scheduleCode + "_" + mapCode + "_" + mapId + ".png",
                            Content = output.ToArray()
                        });
                    }
                }
            }
            if (result.Count == 0) throw new DataException("No mapped lighting images to attach.");
            return result;
        }

        private static string SafeName(string value)
        {
            if (String.IsNullOrWhiteSpace(value)) throw new DataException("Missing schedule/map code.");
            var chars = value.Select(c => Char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_').ToArray();
            return new string(chars);
        }

        private string ResolveImagePath(string dbPath)
        {
            if (String.IsNullOrWhiteSpace(dbPath)) throw new FileNotFoundException("Map image path is empty.");
            // Fail closed for remote URLs and absolute paths. Only files beneath configured image root.
            Uri url;
            if (Uri.TryCreate(dbPath, UriKind.Absolute, out url) && (url.Scheme == "http" || url.Scheme == "https"))
                throw new InvalidOperationException("Remote map images are not allowed in email renderer.");
            string relative = dbPath.Replace('\\', '/').Trim();
            int marker = relative.IndexOf("/Images/", StringComparison.OrdinalIgnoreCase);
            if (marker >= 0) relative = relative.Substring(marker + "/Images/".Length);
            else {
                relative = relative.TrimStart('~', '/');
                if (relative.StartsWith("WebFolder/Images/", StringComparison.OrdinalIgnoreCase)) relative = relative.Substring("WebFolder/Images/".Length);
                else if (relative.StartsWith("Images/", StringComparison.OrdinalIgnoreCase)) relative = relative.Substring("Images/".Length);
            }
            if (Path.IsPathRooted(relative) || relative.Contains(":")) throw new InvalidOperationException("Invalid map image path.");
            string full = Path.GetFullPath(Path.Combine(_imageRoot, relative.Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(_imageRoot, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Map image escapes image root.");
            string ext = Path.GetExtension(full);
            if (!ext.Equals(".png", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unsupported map image format.");
            if (!File.Exists(full)) throw new FileNotFoundException("Map background not found", full);
            return full;
        }

        private static DateTime ResolveInspectionDate(string company, string location, long inspectionId)
        {
            using (var br = new T_LightingInspection())
                return br.GetLightingInspectionDateById(company, location, inspectionId);
        }
    }
}
