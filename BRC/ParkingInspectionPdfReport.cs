// PARKING-APPROVAL-EMAIL-04B: report and filled-map PDF renderer, .NET 4.5 / VS2013.
// NuGet dependency: PDFsharp-gdi 1.50.5147 (PDFsharp license must be reviewed).
// No SMTP and no writes to database. Only accepts scoped, already-resolved report data.
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace INSPEC.BRC
{
    public static class ParkingInspectionPdfReport
    {
        private const int MaxEmailBytes = 2000000;
        public sealed class PhotoEvidence
        {
            public int MapID, SlotID, InspectionID;
            public string ShiftCode;
            public long PhotoID;
            public string Type;
        }
        public sealed class Input
        {
            public string CompanyID, LocationID, Status, ShiftCode;
            public DateTime InspectionDate;
            // Results from dbo.spINSPEC_GetParkingInspection, in its ORIGINAL order:
            // [0] template, [1] checklist, [2] chosen map versions, [3] slots, [4] SVG shapes.
            public DataSet Inspection;
            public DataTable ApprovalHistory;
            public IList<PhotoEvidence> Photos;
            public Func<long, byte[]> ReadPhoto;
            public string StorageRoot;
            public string MapStorageRoot;
        }

        private static readonly XFont Title = new XFont("Arial", 17, XFontStyle.Bold);
        private static readonly XFont Heading = new XFont("Arial", 11, XFontStyle.Bold);
        private static readonly XFont TextFont = new XFont("Arial", 8, XFontStyle.Regular);
        private static readonly XFont Small = new XFont("Arial", 7, XFontStyle.Regular);
        private static readonly XBrush Ink = XBrushes.Black;
        private const double Margin = 30;
        private static readonly Regex SvgTokens = new Regex(@"[MmLlHhVvZz]|[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?", RegexOptions.CultureInvariant);

        public static byte[] Build(Input input) { return BuildCore(input, true); }
        // Separate attachments: full inspection report and only the annotated floor maps.
        public static byte[] BuildReport(Input input) { return BuildCore(input, false); }
        public static byte[] BuildFilledMaps(Input input) { return BuildMapsOnly(input); }
        // R2E-03A: two separate, scoped shift inputs produce six map pages.
        // No mixing of slot or photo datasets between shifts.
        public static byte[] BuildFilledMapsTwoShifts(Input shift1, Input shift2)
        {
            Validate(shift1);
            Validate(shift2);
            if (shift1.ShiftCode != "SHIFT1" || shift2.ShiftCode != "SHIFT2" ||
                shift1.CompanyID != shift2.CompanyID || shift1.LocationID != shift2.LocationID ||
                shift1.InspectionDate.Date != shift2.InspectionDate.Date)
                throw new InvalidOperationException("Filled map PDF requires matching SHIFT1/SHIFT2 scope and date.");
            PdfDocument doc = new PdfDocument();
            List<string> scratch = new List<string>();
            try
            {
                doc.Info.Title = "INSPEC Parking Filled Maps (SHIFT1 / SHIFT2) " + shift1.InspectionDate.ToString("yyyy-MM-dd");
                AppendMaps(doc, shift1, scratch);
                AppendMaps(doc, shift2, scratch);
                using (MemoryStream ms = new MemoryStream())
                {
                    doc.Save(ms, false);
                    if (ms.Length > MaxEmailBytes)
                        throw new InvalidOperationException("Parking filled-map PDF exceeds 2 MB after compression.");
                    return ms.ToArray();
                }
            }
            finally
            {
                doc.Close();
                foreach (string f in scratch) try { if (File.Exists(f)) File.Delete(f); }
                    catch (IOException) { }
            }
        }

        private static byte[] BuildMapsOnly(Input input)
        {
            Validate(input);
            PdfDocument doc = new PdfDocument();
            List<string> scratch = new List<string>();
            try
            {
                doc.Info.Title = "INSPEC Parking Filled Maps " + input.InspectionDate.ToString("yyyy-MM-dd");
                AppendMaps(doc, input, scratch);
                using (MemoryStream ms = new MemoryStream()) { doc.Save(ms, false); return ms.ToArray(); }
            }
            finally { doc.Close(); foreach (string f in scratch) try { if (File.Exists(f)) File.Delete(f); } catch (IOException) { } }
        }
        private static byte[] BuildCore(Input input, bool includeMaps)
        {
            Validate(input);
            PdfDocument doc = new PdfDocument();
            doc.Info.Title = "INSPEC Parking Inspection " + input.InspectionDate.ToString("yyyy-MM-dd");
            List<string> scratch = new List<string>();
            try
            {
                DataTable maps = input.Inspection.Tables[2];
                DataTable slots = input.Inspection.Tables[3];
                DataTable shapes = input.Inspection.Tables[4];
                int evidenceCount = input.Photos == null ? 0 : input.Photos.Count;
                if (evidenceCount > 150) throw new InvalidOperationException("Too many photos for email PDF; split delivery is required.");
                int totalCars = 0;
                foreach (DataRow r in slots.Rows) if (HasVehicle(r)) totalCars++;

                PdfPage summary = NewPage(doc);
                using (XGraphics g = XGraphics.FromPdfPage(summary))
                {
                    double y = Header(g, summary, input, "SUMMARY");
                    y = PrintLine(g, "Vehicles recorded: " + totalCars + "   Photo evidence: " + evidenceCount, y, Heading);
                    y += 12;
                    y = PrintLine(g, "Floor             Map ID / Version     Inspected vehicles", y, Heading);
                    foreach (DataRow map in maps.Rows)
                    {
                        int id = Int(map, "MapID"), count = 0;
                        foreach (DataRow slot in slots.Rows)
                            if (Int(slot, "MapID") == id && HasVehicle(slot)) count++;
                        y = PrintLine(g, Trunc(Str(map, "FloorCode"), 15).PadRight(18) + "MapID " + id.ToString() + "                 " + count.ToString(), y, TextFont);
                    }
                    y += 18;
                    PrintLine(g, "Only slots containing inspection data are colored on the map. Empty slots remain unmarked.", y, TextFont);
                }
                if (includeMaps) AppendMaps(doc, input, scratch);
                AddVehicleTables(doc, input, slots);
                AddPhotos(doc, input, slots, scratch);
                AddHistory(doc, input);
                for (int n = 0; n < doc.Pages.Count; n++)
                    using (XGraphics g = XGraphics.FromPdfPage(doc.Pages[n], XGraphicsPdfPageOptions.Append))
                        g.DrawString("INSPEC PARKING  |  " + (n + 1) + " / " + doc.Pages.Count,
                            Small, XBrushes.Gray, doc.Pages[n].Width.Point - 140, doc.Pages[n].Height.Point - 16);
                using (MemoryStream ms = new MemoryStream()) { doc.Save(ms, false); return ms.ToArray(); }
            }
            finally { doc.Close(); foreach (string f in scratch) try { if (File.Exists(f)) File.Delete(f); } catch (IOException) { } }
        }
        private static void AppendMaps(PdfDocument doc, Input input, List<string> scratch)
        {
            DataTable maps = input.Inspection.Tables[2];
            DataTable slots = input.Inspection.Tables[3];
            DataTable shapes = input.Inspection.Tables[4];
            if (maps.Rows.Count == 0) throw new InvalidOperationException("No maps in Parking inspection report.");
            foreach (DataRow map in maps.Rows)
            {
                int mapId = Int(map, "MapID");
                string floor = Str(map, "FloorCode");
                string imagePath = SafeMapImagePath(input.MapStorageRoot, input.CompanyID, input.LocationID, Str(map, "ImagePath"));
                if (!File.Exists(imagePath)) throw new FileNotFoundException("Parking map image is missing for " + floor, imagePath);
                // JPEG temp file is deliberately outside web root and always deleted.
                string raster = Path.Combine(Path.GetTempPath(), "inspec-pdf-" + Guid.NewGuid().ToString("N") + ".jpg");
                scratch.Add(raster);
                RenderMap(input, map, slots, shapes, imagePath, raster);
                PdfPage page = NewPage(doc);
                using (XGraphics g = XGraphics.FromPdfPage(page))
                {
                    double y = Header(g, page, input, "MAP: " + (input.ShiftCode ?? "") + " / " + floor + "  [MapID " + mapId.ToString() + "]");
                    using (XImage img = XImage.FromFile(raster))
                    {
                        double maxW = page.Width.Point - 2 * Margin;
                        double maxH = page.Height.Point - y - 83;
                        double scale = Math.Min(maxW / img.PixelWidth, maxH / img.PixelHeight);
                        g.DrawImage(img, Margin, y, img.PixelWidth * scale, img.PixelHeight * scale);
                        y += img.PixelHeight * scale + 5;
                    }
                    g.DrawString("Green: normal vehicle   |   Orange: vehicle condition issue", Small, Ink, Margin, y + 9);
                    // Keep plate numbers outside the floor plan so slot numbers remain readable.
                    var occupied = slots.Rows.Cast<DataRow>()
                        .Where(r => Int(r, "MapID") == mapId && HasVehicle(r))
                        .OrderBy(r => Str(r, "SlotCode")).ToList();
                    string caption = occupied.Count == 0 ? "Kendaraan: tidak ada" :
                        "Kendaraan (" + occupied.Count + "): " + String.Join("   |   ", occupied.Take(3)
                            .Select(r => Str(r, "SlotCode") + " = " + Str(r, "NoPolisi")).ToArray());
                    if (occupied.Count > 3) caption += "   |   ... (lihat Excel)";
                    g.DrawString(Trunc(caption, 135), Small, Ink, Margin, y + 23);
                }
            }
        }
        private static void Validate(Input i)
        {
            if (i == null || String.IsNullOrWhiteSpace(i.CompanyID) || String.IsNullOrWhiteSpace(i.LocationID)
                || i.Inspection == null || i.Inspection.Tables.Count < 5 || i.StorageRoot == null || i.MapStorageRoot == null)
                throw new ArgumentException("Incomplete scoped report data.");
            if (!Path.IsPathRooted(i.StorageRoot)) throw new ArgumentException("StorageRoot must be a physical absolute path.");
            if (!Path.IsPathRooted(i.MapStorageRoot)) throw new ArgumentException("MapStorageRoot must be a physical absolute path.");
        }
        private static PdfPage NewPage(PdfDocument d)
        { PdfPage p = d.AddPage(); p.Size = PdfSharp.PageSize.A4; p.Orientation = PdfSharp.PageOrientation.Landscape; return p; }
        private static double Header(XGraphics g, PdfPage p, Input i, string section)
        {
            g.DrawString("PARKING INSPECTION REPORT", Title, Ink, Margin, 40);
            g.DrawString(section, Heading, Ink, Margin, 62);
            g.DrawString("Date: " + i.InspectionDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) +
                "    Company / Location: " + i.CompanyID + " / " + i.LocationID +
                "    Shift: " + (i.ShiftCode ?? "") + "    Workflow: " + (i.Status ?? ""), TextFont, Ink, Margin, 80);
            g.DrawLine(XPens.DarkGray, Margin, 89, p.Width.Point - Margin, 89);
            return 103;
        }
        private static double PrintLine(XGraphics g, string s, double y, XFont font)
        { g.DrawString(s ?? "", font, Ink, Margin, y); return y + 17; }
        private static string SafeMapImagePath(string root, string company, string location, string key)
        {
            // Only paths in the active company/location's Parking folder are allowed.
            string prefix = "INSPEC/Parking/" + company + "/" + location + "/";
            if (String.IsNullOrEmpty(key) || !key.StartsWith(prefix, StringComparison.Ordinal)
              || key.Contains("..") || key.Contains("\\") || key.Contains(":") || key.StartsWith("/"))
                throw new UnauthorizedAccessException("Unsafe parking map ImagePath.");
            string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(Path.Combine(fullRoot, key.Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) throw new UnauthorizedAccessException("Map image outside storage root.");
            return full;
        }
        private static void RenderMap(Input i, DataRow map, DataTable slots, DataTable shapes, string source, string destination)
        {
            double vx = Double(map, "ViewBoxX"), vy = Double(map, "ViewBoxY");
            double vw = Double(map, "ViewBoxWidth"), vh = Double(map, "ViewBoxHeight");
            if (vw <= 0 || vh <= 0) throw new InvalidOperationException("Invalid SVG viewbox.");
            using (Bitmap original = new Bitmap(source))
            using (Bitmap result = new Bitmap(original.Width, original.Height))
            using (Graphics g = Graphics.FromImage(result))
            {
                g.DrawImage(original, 0, 0, original.Width, original.Height);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int count = 0;
                foreach (DataRow shape in shapes.Rows)
                {
                    if (Int(shape, "MapID") != Int(map, "MapID")) continue;
                    DataRow vehicle = null;
                    foreach (DataRow slot in slots.Rows)
                        if (Int(slot, "MapID") == Int(map, "MapID") && Int(slot, "SlotID") == Int(shape, "SlotID") && HasVehicle(slot)) { vehicle = slot; break; }
                    if (vehicle == null) continue;
                    if (Str(shape, "ShapeType") != "PATH") throw new InvalidOperationException("Unsupported map shape for report: " + Str(shape, "ShapeType"));
                    using (GraphicsPath path = ParseSimpleSvgPath(Str(shape, "SvgPathData")))
                    {
                        using (Matrix mx = new Matrix((float)(original.Width / vw), 0, 0, (float)(original.Height / vh),
                                 (float)(-vx * original.Width / vw), (float)(-vy * original.Height / vh))) path.Transform(mx);
                        bool issue = Issue(Str(vehicle, "Pintu"), "Terkunci") || Issue(Str(vehicle, "Body"), "Bagus") || Issue(Str(vehicle, "Roda"), "Bagus");
                        using (SolidBrush fill = new SolidBrush(Color.FromArgb(105, issue ? Color.Orange : Color.LimeGreen))) g.FillPath(fill, path);
                        using (Pen line = new Pen(issue ? Color.DarkOrange : Color.DarkGreen, 2)) g.DrawPath(line, path);
                        count++;
                    }
                }
                int expected = 0;
                foreach (DataRow slot in slots.Rows) if (Int(slot, "MapID") == Int(map, "MapID") && HasVehicle(slot)) expected++;
                if (count < expected) throw new InvalidOperationException("Missing polygon for one or more inspected slots on map " + Int(map, "MapID"));
                SaveOptimizedJpeg(result, destination);
            }
        }
        // Six map pages share a 2 MB email budget, including PDF overhead.
        private static void SaveOptimizedJpeg(Bitmap full, string path)
        {
            int[] widths = { 2200, 1800, 1400, 1100, 900 };
            int[] heights = { 1600, 1300, 1000, 800, 650 };
            long[] qualities = { 75, 62, 48, 35, 25 };
            ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders()
                .FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
            if (codec == null) throw new InvalidOperationException("JPEG encoder not available for PDF maps.");
            for (int attempt = 0; attempt < widths.Length; attempt++)
            {
                double scale = Math.Min(1.0, Math.Min((double)widths[attempt] / full.Width,
                    (double)heights[attempt] / full.Height));
                int width = Math.Max(1, (int)Math.Round(full.Width * scale));
                int height = Math.Max(1, (int)Math.Round(full.Height * scale));
                using (Bitmap output = new Bitmap(width, height, PixelFormat.Format24bppRgb))
                using (Graphics g = Graphics.FromImage(output))
                using (EncoderParameters args = new EncoderParameters(1))
                using (MemoryStream jpeg = new MemoryStream())
                {
                    g.Clear(Color.White);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(full, new Rectangle(0, 0, width, height));
                    args.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,
                        qualities[attempt]);
                    output.Save(jpeg, codec, args);
                    if (jpeg.Length > 275 * 1024) continue;
                    File.WriteAllBytes(path, jpeg.ToArray());
                    return;
                }
            }
            throw new InvalidOperationException("Parking map cannot fit the 2 MB PDF email budget.");
        }
        // Intentionally supports only M/L/H/V/Z coordinate commands, including relative variants.
        // Unsupported commands are rejected rather than rendering misleading geometry.
        private static GraphicsPath ParseSimpleSvgPath(string data)
        {
            if (String.IsNullOrWhiteSpace(data)) throw new InvalidOperationException("Empty polygon path.");
            string[] tok = Regex.Matches(data, @"[A-Za-z]|[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?")
                .Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).ToArray();
            GraphicsPath path = new GraphicsPath();
            int j = 0; char cmd = ' '; float x = 0, y = 0, sx = 0, sy = 0; bool start = false;
            while (j < tok.Length)
            {
                if (Char.IsLetter(tok[j][0])) { cmd = tok[j++][0]; if (cmd == 'Z' || cmd == 'z') { path.CloseFigure(); x = sx; y = sy; continue; } }
                if ("MmLlHhVv".IndexOf(cmd) < 0) throw new InvalidOperationException("Unsupported SVG path command: " + cmd);
                bool rel = Char.IsLower(cmd); char upper = Char.ToUpperInvariant(cmd);
                float nx = x, ny = y;
                if (upper == 'H') nx = Float(tok, j++) + (rel ? x : 0);
                else if (upper == 'V') ny = Float(tok, j++) + (rel ? y : 0);
                else { nx = Float(tok, j++) + (rel ? x : 0); ny = Float(tok, j++) + (rel ? y : 0); }
                if (upper == 'M') { path.StartFigure(); sx = nx; sy = ny; start = true; cmd = rel ? 'l' : 'L'; }
                else { if (!start)throw new InvalidOperationException("SVG polygon without M command."); path.AddLine(x, y, nx, ny); }
                x = nx; y = ny;
            }
            return path;
        }
        private static float Float(string[] tok, int j)
        { if (j >= tok.Length || Char.IsLetter(tok[j][0]))throw new InvalidOperationException("Invalid SVG numeric token."); return float.Parse(tok[j], CultureInfo.InvariantCulture); }
        private static bool Issue(string val, string normal) { return !String.IsNullOrWhiteSpace(val) && !String.Equals(val, normal, StringComparison.OrdinalIgnoreCase); }
        private static bool HasVehicle(DataRow row) { return !String.IsNullOrWhiteSpace(Str(row, "NoPolisi")); }
        private static string Str(DataRow row, string name)
        { return row.Table.Columns.Contains(name) && row[name] != DBNull.Value ? Convert.ToString(row[name]) : ""; }
        private static int Int(DataRow r, string n) { return Convert.ToInt32(r[n]); }
        private static double Double(DataRow r, string n) { return Convert.ToDouble(r[n], CultureInfo.InvariantCulture); }
        private static string Trunc(string s, int max) { return (s ?? "").Length > max ? s.Substring(0, max - 1) + "…" : s ?? ""; }
        private static string Clean(string s) { return Regex.Replace(s ?? "", @"[\r\n\t]+", " "); }
        private static void AddVehicleTables(PdfDocument doc, Input i, DataTable slots)
        {
            PdfPage page = NewPage(doc); XGraphics g = XGraphics.FromPdfPage(page);
            try
            {
                double y = Header(g, page, i, "VEHICLE DETAILS");
                string[] headings = { "Floor / Slot", "No Polisi", "Jenis", "Pintu", "Body", "Roda", "Notes" };
                double[] widths = { 135, 100, 110, 90, 80, 75, 165 };
                Action header = () => { double x = Margin; for (int c = 0; c < headings.Length; c++) { g.DrawString(headings[c], Heading, Ink, x + 3, y + 12); x += widths[c]; } y += 23; g.DrawLine(XPens.DarkGray, Margin, y, page.Width.Point - Margin, y); };
                header();
                Dictionary<int, string> floors = new Dictionary<int, string>();
                foreach (DataRow m in i.Inspection.Tables[2].Rows) floors[Int(m, "MapID")] = Str(m, "FloorCode");
                foreach (DataRow r in slots.Rows)
                {
                    if (!HasVehicle(r)) continue;
                    string[] cells = { (floors.ContainsKey(Int(r, "MapID")) ? floors[Int(r, "MapID")] : "?") + " / " + Str(r, "SlotCode"), Str(r, "NoPolisi"), Str(r, "Jenis"), Str(r, "Pintu"), Str(r, "Body"), Str(r, "Roda"), Str(r, "Notes") };
                    int lines = 1; for (int c = 0; c < cells.Length; c++) lines = Math.Max(lines, Lines(Clean(cells[c]), widths[c] - 6, Small));
                    double h = Math.Max(23, lines * 12 + 8);
                    if (y + h > page.Height.Point - 35) { g.Dispose(); page = NewPage(doc); g = XGraphics.FromPdfPage(page); y = Header(g, page, i, "VEHICLE DETAILS (CONTINUED)"); header(); }
                    double x = Margin;
                    for (int c = 0; c < cells.Length; c++) { DrawWrap(g, Clean(cells[c]), x + 3, y + 12, widths[c] - 6, Small, lines); x += widths[c]; }
                    y += h; g.DrawLine(XPens.LightGray, Margin, y, page.Width.Point - Margin, y);
                }
            }
            finally { g.Dispose(); }
        }
        private static int Lines(string text, double width, XFont f)
        { return Wrap(text, (int)Math.Max(9, width / 4.5)).Count; }
        private static List<string> Wrap(string s, int chars)
        {
            List<string> lines = new List<string>(); string current = "";
            foreach (string word in (s ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (word.Length > chars) { if (current.Length > 0) { lines.Add(current); current = ""; } for (int j = 0; j < word.Length; j += chars)lines.Add(word.Substring(j, Math.Min(chars, word.Length - j))); continue; }
                if (current.Length > 0 && current.Length + word.Length + 1 > chars) { lines.Add(current); current = ""; }
                current += (current.Length == 0 ? "" : " ") + word;
            }
            if (current.Length > 0 || lines.Count == 0) lines.Add(current);
            return lines;
        }
        private static void DrawWrap(XGraphics g, string text, double x, double y, double width, XFont f, int limit)
        { int count = 0; foreach (string s in Wrap(text, (int)Math.Max(9, width / 4.5))) { if (count++ >= limit)break; g.DrawString(s, f, Ink, x, y + (count - 1) * 12); } }
        private static void AddPhotos(PdfDocument doc, Input i, DataTable slots, List<string> scratch)
        {
            if (i.Photos == null || i.Photos.Count == 0) return;
            if (i.ReadPhoto == null) throw new InvalidOperationException("Photo reader was not provided.");
            PdfPage page = null; XGraphics g = null; double y = 0; int idx = 0;
            try
            {
                foreach (PhotoEvidence ph in i.Photos)
                {
                    DataRow matching = null;
                    foreach (DataRow slot in slots.Rows) if (Int(slot, "MapID") == ph.MapID && Int(slot, "SlotID") == ph.SlotID && HasVehicle(slot)) { matching = slot; break; }
                    if (matching == null) continue;
                    if (page == null || y + 195 > page.Height.Point - 35)
                    { if (g != null)g.Dispose(); page = NewPage(doc); g = XGraphics.FromPdfPage(page); y = Header(g, page, i, "PHOTO EVIDENCE"); }
                    byte[] bytes = i.ReadPhoto(ph.PhotoID);
                    if (bytes == null || bytes.Length == 0 || bytes.Length > 5242880) throw new InvalidOperationException("Invalid/missing photo bytes for ID " + ph.PhotoID);
                    bool jpeg = bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
                    bool png = bytes.Length >= 8 && bytes[0] == 137 && bytes[1] == 80 && bytes[2] == 78 && bytes[3] == 71;
                    if (!jpeg && !png) throw new InvalidOperationException("Unsupported evidence image data for PhotoID " + ph.PhotoID);
                    string file = Path.Combine(Path.GetTempPath(), "inspec-evidence-" + Guid.NewGuid().ToString("N") + (png ? ".png" : ".jpg"));
                    scratch.Add(file); File.WriteAllBytes(file, bytes);
                    using (XImage img = XImage.FromFile(file))
                    {
                        double scale = Math.Min(300.0 / img.PixelWidth, 150.0 / img.PixelHeight);
                        g.DrawImage(img, Margin, y, img.PixelWidth * scale, img.PixelHeight * scale);
                    }
                    g.DrawString("Slot: " + Trunc(Str(matching, "SlotCode"), 32) + "   Plate: " + Trunc(Str(matching, "NoPolisi"), 32) + "   Type: " + Trunc(ph.Type, 20), Heading, Ink, Margin + 320, y + 22);
                    g.DrawString("Photo ID: " + ph.PhotoID.ToString(), Small, Ink, Margin + 320, y + 40);
                    y += 190; idx++;
                }
            }
            finally { if (g != null)g.Dispose(); }
        }
        private static void AddHistory(PdfDocument doc, Input i)
        {
            PdfPage page = NewPage(doc);
            using (XGraphics g = XGraphics.FromPdfPage(page))
            {
                double y = Header(g, page, i, "APPROVAL HISTORY");
                if (i.ApprovalHistory == null) { PrintLine(g, "Approval history unavailable in report input.", y, TextFont); return; }
                foreach (DataRow r in i.ApprovalHistory.Rows)
                {
                    if (y > page.Height.Point - 45) break; // max 3 levels normally
                    string status = Str(r, "ActionCode"), actor = Str(r, "ActionBy"), remarks = Str(r, "Remarks");
                    y = PrintLine(g, Trunc(status, 20).PadRight(24) + "  " + Trunc(actor, 35).PadRight(39) + "  " + Trunc(Convert.ToString(r["ActionDate"]), 28), y, TextFont);
                    if (remarks.Length > 0) y = PrintLine(g, "Remarks: " + Trunc(Clean(remarks), 110), y, Small);
                }
            }
        }
    }
}
