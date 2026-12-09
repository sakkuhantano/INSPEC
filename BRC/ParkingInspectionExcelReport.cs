// INSPEC PARKING-APPROVAL-EMAIL-05A / EPPlus 4.x (assembly 4.1.0.0)
// .NET Framework 4.5 / VS2013. No ClosedXML dependency.
// Per-shift worksheets: vehicles + scoped OVERVIEW/DAMAGE photos + approval history.
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using OfficeOpenXml;
using OfficeOpenXml.Style;

namespace INSPEC.BRC
{
    public static class ParkingInspectionExcelReport
    {
        private const int MaxEmailBytes = 2000000;
        private static readonly ImageCodecInfo JpegCodec = ImageCodecInfo.GetImageEncoders()
            .FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
        // Single-shift API retained for existing callers (never use it for two-shift email).
        public static byte[] Build(ParkingInspectionPdfReport.Input input)
        {
            return BuildWorkbook(new[] { input }, new[] { "Parking Inspection" }, false);
        }

        // R2E-02A: both shifts in one workbook, separate worksheets and photo sets.
        public static byte[] BuildTwoShifts(ParkingInspectionPdfReport.Input shift1,
            ParkingInspectionPdfReport.Input shift2)
        {
            ValidatePair(shift1, shift2);
            byte[] workbook = BuildWorkbook(new[] { shift1, shift2 }, new[] { "SHIFT1", "SHIFT2" }, true);
            if (workbook.Length > MaxEmailBytes)
                throw new InvalidOperationException("Parking Excel exceeds 2 MB after photo compression.");
            return workbook;
        }

        private static void ValidatePair(ParkingInspectionPdfReport.Input shift1,
            ParkingInspectionPdfReport.Input shift2)
        {
            if (shift1 == null || shift2 == null ||
                shift1.ShiftCode != "SHIFT1" || shift2.ShiftCode != "SHIFT2" ||
                shift1.CompanyID != shift2.CompanyID || shift1.LocationID != shift2.LocationID ||
                shift1.InspectionDate.Date != shift2.InspectionDate.Date)
                throw new InvalidOperationException("Excel report requires matching SHIFT1/SHIFT2 scope and date.");
        }

        private static byte[] BuildWorkbook(ParkingInspectionPdfReport.Input[] inputs,
            string[] sheetNames, bool strictPhotos)
        {
            var liveImages = new List<Image>();
            var imageStreams = new List<MemoryStream>();
            int photoCount = inputs.Where(i => i != null && i.Photos != null).Sum(i => i.Photos.Count);
            int photoBudget = photoCount == 0 ? MaxEmailBytes :
                Math.Max(800, 1300 * 1024 / photoCount);
            try
            {
                using (var package = new ExcelPackage())
                {
                    for (int i = 0; i < inputs.Length; i++)
                        AddSheet(package, inputs[i], sheetNames[i], liveImages, imageStreams,
                            photoBudget, strictPhotos);
                    return package.GetAsByteArray();
                }
            }
            finally
            {
                foreach (Image image in liveImages) image.Dispose();
                foreach (MemoryStream stream in imageStreams) stream.Dispose();
            }
        }

        private static void AddSheet(ExcelPackage package, ParkingInspectionPdfReport.Input input,
            string sheetName, IList<Image> liveImages, IList<MemoryStream> imageStreams,
            int photoBudget, bool strictPhotos)
        {
            if (input == null || input.Inspection == null || input.Inspection.Tables.Count < 5 ||
                input.Photos == null || input.ReadPhoto == null)
                throw new ArgumentException("Parking Excel input is incomplete.");
            DataTable maps = input.Inspection.Tables[2];
            DataTable slots = input.Inspection.Tables[3];
            var floors = new Dictionary<int, string>();
            foreach (DataRow m in maps.Rows)
                floors[ToInt(m, "MapID")] = Value(m, "FloorCode");
            ExcelWorksheet ws = package.Workbook.Worksheets.Add(sheetName);
            ws.View.ShowGridLines = false;
            double[] widths = { 10, 14, 20, 20, 19, 15, 15, 35, 25, 25 };
            for (int c = 1; c <= widths.Length; c++) ws.Column(c).Width = widths[c - 1];

            ws.Cells[1, 1, 2, 10].Merge = true;
            ws.Cells[1, 1].Value = "PARKING INSPECTION REPORT";
            StyleHeader(ws.Cells[1, 1, 2, 10], Color.FromArgb(22, 50, 79));
            ws.Cells[1, 1, 2, 10].Style.Font.Size = 17;
            ws.Row(1).Height = 23; ws.Row(2).Height = 19;

            MergeText(ws, 4, 1, 2, "Inspection Date");
            MergeText(ws, 4, 3, 4, input.InspectionDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture));
            MergeText(ws, 4, 5, 6, "Workflow / Event");
            MergeText(ws, 4, 7, 10, (input.ShiftCode ?? "") + " / " + (input.Status ?? ""));
            MergeText(ws, 5, 1, 2, "Company / Location");
            MergeText(ws, 5, 3, 4, input.CompanyID + " / " + input.LocationID);
            MergeText(ws, 5, 5, 10, "Vehicle photos are shown when available.");
            ws.Cells[4, 1, 5, 2].Style.Font.Bold = true;
            ws.Cells[4, 5, 4, 6].Style.Font.Bold = true;
            ws.Cells[5, 5, 5, 10].Style.Font.Color.SetColor(Color.Gray);

            string[] headings = { "Floor", "Slot", "No Polisi", "Jenis", "Pintu", "Body", "Roda", "Notes", "Foto Kendaraan", "Foto Kerusakan" };
            for (int c = 1; c <= headings.Length; c++) ws.Cells[7, c].Value = headings[c - 1];
            StyleHeader(ws.Cells[7, 1, 7, 10], Color.FromArgb(33, 73, 104));
            ws.Row(7).Height = 30;
            ws.View.FreezePanes(8, 1);

            int row = 8;
            int cars = 0;
            var ordered = slots.Rows.Cast<DataRow>()
                .Where(r => !String.IsNullOrWhiteSpace(Value(r, "NoPolisi")))
                .OrderBy(r => floors.ContainsKey(ToInt(r, "MapID")) ? floors[ToInt(r, "MapID")] : "")
                .ThenBy(r => Value(r, "SlotCode"))
                .ToList();
            foreach (DataRow s in ordered)
            {
                cars++;
                int mapID = ToInt(s, "MapID");
                int slotID = ToInt(s, "SlotID");
                var matching = input.Photos.Where(p => p.MapID == mapID && p.SlotID == slotID &&
                    (!strictPhotos || (p.ShiftCode == input.ShiftCode &&
                        p.InspectionID > 0 && p.InspectionID == ToInt(s, "InspectionID")))).ToList();
                var overviews = matching.Where(p => String.Equals(p.Type, "OVERVIEW", StringComparison.OrdinalIgnoreCase)).ToList();
                var damages = matching.Where(p => String.Equals(p.Type, "DAMAGE", StringComparison.OrdinalIgnoreCase)).ToList();
                int requiredRows = Math.Max(1, Math.Max(overviews.Count, damages.Count));
                for (int k = 0; k < requiredRows; k++)
                {
                    int current = row++;
                    ws.Row(current).Height = matching.Count > 0 ? 77 : 28;
                    ExcelRange r = ws.Cells[current, 1, current, 10];
                    r.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    r.Style.WrapText = true;
                    r.Style.Border.Bottom.Style = ExcelBorderStyle.Hair;
                    r.Style.Border.Bottom.Color.SetColor(Color.LightGray);
                    if (cars % 2 == 0) r.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    if (cars % 2 == 0) r.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(243, 247, 250));

                    if (k == 0)
                    {
                        ws.Cells[current, 1].Value = floors.ContainsKey(mapID) ? floors[mapID] : "MapID " + mapID;
                        ws.Cells[current, 2].Value = Value(s, "SlotCode");
                        ws.Cells[current, 3].Value = Value(s, "NoPolisi");
                        ws.Cells[current, 4].Value = Value(s, "Jenis");
                        ws.Cells[current, 5].Value = Value(s, "Pintu");
                        ws.Cells[current, 6].Value = Value(s, "Body");
                        ws.Cells[current, 7].Value = Value(s, "Roda");
                        ws.Cells[current, 8].Value = Value(s, "Notes");
                        if (String.Equals(Value(s, "Body"), "Baret", StringComparison.OrdinalIgnoreCase) ||
                            String.Equals(Value(s, "Roda"), "Kempes", StringComparison.OrdinalIgnoreCase) ||
                            String.Equals(Value(s, "Pintu"), "Tidak terkunci", StringComparison.OrdinalIgnoreCase))
                        {
                            ws.Cells[current, 5, current, 7].Style.Font.Bold = true;
                            ws.Cells[current, 5, current, 7].Style.Font.Color.SetColor(Color.DarkRed);
                        }
                    }
                    else
                    {
                        ws.Cells[current, 2].Value = "(foto lanjutan)";
                        ws.Cells[current, 2].Style.Font.Color.SetColor(Color.Gray);
                    }
                    if (k < overviews.Count) PutPhoto(ws, current, 9, overviews[k], input,
                        liveImages, imageStreams, photoBudget);
                    if (k < damages.Count) PutPhoto(ws, current, 10, damages[k], input,
                        liveImages, imageStreams, photoBudget);
                }
            }
            if (cars == 0)
            {
                MergeText(ws, row, 1, 10, "Tidak ada kendaraan tercatat pada shift ini.");
                ws.Row(row++).Height = 26;
            }

            row += 2;
            MergeText(ws, row, 1, 10, "APPROVAL HISTORY");
            StyleHeader(ws.Cells[row, 1, row, 10], Color.FromArgb(33, 73, 104));
            ws.Row(row++).Height = 27;
            MergeText(ws, row, 1, 2, "Action");
            MergeText(ws, row, 3, 4, "By");
            MergeText(ws, row, 5, 7, "Date / Time");
            MergeText(ws, row, 8, 10, "Shift / Lantai / Catatan");
            ExcelRange approvalHeader = ws.Cells[row, 1, row, 10];
            approvalHeader.Style.Fill.PatternType = ExcelFillStyle.Solid;
            approvalHeader.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(225, 235, 243));
            approvalHeader.Style.Font.Bold = true;
            ws.Row(row++).Height = 24;
            if (input.ApprovalHistory != null && input.ApprovalHistory.Rows.Count > 0)
            {
                foreach (DataRow h in input.ApprovalHistory.Rows.Cast<DataRow>()
                    .OrderBy(r => Value(r, "ActionCode") == "CHECKED" ? 0 :
                        Value(r, "ActionCode") == "VERIFIED" ? 1 : 2)
                    .ThenBy(r => r.Table.Columns.Contains("ActionDate") && !r.IsNull("ActionDate")
                        ? Convert.ToDateTime(r["ActionDate"]) : DateTime.MinValue))
                {
                    // CHECKED and VERIFIED belong to exactly one shift.
                    // Final ACKNOWLEDGED is a daily action and appears on both worksheets.
                    string action = Value(h, "ActionCode");
                    string historyShift = Value(h, "ShiftCode");
                    if (action == "CHECKED" || action == "VERIFIED")
                    {
                        if (historyShift != input.ShiftCode) continue;
                    }
                    else if (action != "ACKNOWLEDGED") continue;
                    string floor = "";
                    if (action == "CHECKED" && h.Table.Columns.Contains("MapID") && !h.IsNull("MapID"))
                    {
                        int approvedMapID = Convert.ToInt32(h["MapID"]);
                        floor = floors.ContainsKey(approvedMapID) ? floors[approvedMapID] : "MapID " + approvedMapID;
                    }
                    string scopeLabel = action == "ACKNOWLEDGED" ? "FINAL HARIAN" : historyShift;
                    if (floor.Length > 0) scopeLabel += " / " + floor;
                    string remarks = Value(h, "Remarks");
                    if (remarks.Length > 0) scopeLabel += " / " + remarks;
                    MergeText(ws, row, 1, 2, action);
                    MergeText(ws, row, 3, 4, Value(h, "ActionBy"));
                    MergeText(ws, row, 5, 7, DateTimeText(h, "ActionDate"));
                    MergeText(ws, row, 8, 10, scopeLabel);
                    ws.Cells[row, 1, row, 10].Style.WrapText = true;
                    ws.Cells[row, 1, row, 10].Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    ws.Row(row++).Height = 36;
                }
            }
            else MergeText(ws, row++, 1, 10, "Belum ada riwayat approval.");

            ws.Cells[4, 1, row - 1, 10].Style.Font.Name = "Arial";
            ws.Cells[4, 1, row - 1, 10].Style.Font.Size = 10;
            ws.Cells[1, 1, 2, 10].Style.Font.Name = "Arial";
            ws.PrinterSettings.Orientation = eOrientation.Landscape;
            ws.PrinterSettings.FitToPage = true;
            ws.PrinterSettings.FitToWidth = 1;
            ws.PrinterSettings.FitToHeight = 0;
            ws.PrinterSettings.PrintArea = ws.Cells[1, 1, row - 1, 10];
        }

        private static void PutPhoto(ExcelWorksheet ws, int row, int col,
            ParkingInspectionPdfReport.PhotoEvidence photo, ParkingInspectionPdfReport.Input input,
            IList<Image> images, IList<MemoryStream> imageStreams, int photoBudget)
        {
            byte[] data = input.ReadPhoto(photo.PhotoID);
            if (data == null || data.Length == 0 || data.Length > 5 * 1024 * 1024)
                throw new InvalidOperationException("Invalid Parking photo bytes. PhotoID=" + photo.PhotoID);
            if (JpegCodec == null)
                throw new InvalidOperationException("JPEG encoder is unavailable for Parking Excel photos.");
            using (var stream = new MemoryStream(data, false))
            using (var decoded = Image.FromStream(stream, true, true))
            {
                int[] widths = { 146, 120, 96, 72 };
                int[] heights = { 92, 76, 61, 46 };
                long[] qualities = { 65, 50, 35, 22 };
                for (int attempt = 0; attempt < widths.Length; attempt++)
                {
                    double scale = Math.Min(1.0, Math.Min((double)widths[attempt] / decoded.Width,
                        (double)heights[attempt] / decoded.Height));
                    int targetW = Math.Max(1, (int)Math.Round(decoded.Width * scale));
                    int targetH = Math.Max(1, (int)Math.Round(decoded.Height * scale));
                    using (var thumbnail = new Bitmap(targetW, targetH, PixelFormat.Format24bppRgb))
                    using (var graphics = Graphics.FromImage(thumbnail))
                    using (var parameters = new EncoderParameters(1))
                    {
                        graphics.Clear(Color.White);
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        graphics.DrawImage(decoded, new Rectangle(0, 0, targetW, targetH));
                        parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,
                            qualities[attempt]);
                        var compressed = new MemoryStream();
                        thumbnail.Save(compressed, JpegCodec, parameters);
                        if (compressed.Length > photoBudget)
                        {
                            compressed.Dispose();
                            continue;
                        }
                        compressed.Position = 0;
                        Image image = Image.FromStream(compressed, true, true);
                        images.Add(image);
                        imageStreams.Add(compressed);
                        // EPPlus 4.x drawing positions are zero-based.
                        var picture = ws.Drawings.AddPicture("ParkingPhoto_" + row + "_" + col + "_" + photo.PhotoID, image);
                        picture.SetPosition(row - 1, 3, col - 1, 3);
                        picture.SetSize(targetW, targetH);
                        return;
                    }
                }
            }
            throw new InvalidOperationException("Parking photo cannot fit the Excel email budget. PhotoID=" + photo.PhotoID);
        }
        private static void MergeText(ExcelWorksheet ws, int row, int first, int last, string value)
        {
            ws.Cells[row, first, row, last].Merge = true;
            ws.Cells[row, first].Value = value;
        }
        private static void StyleHeader(ExcelRange range, Color color)
        {
            range.Style.Fill.PatternType = ExcelFillStyle.Solid;
            range.Style.Fill.BackgroundColor.SetColor(color);
            range.Style.Font.Color.SetColor(Color.White);
            range.Style.Font.Bold = true;
            range.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
        }
        private static string Value(DataRow row, string col)
        {
            return row.Table.Columns.Contains(col) && row[col] != DBNull.Value ? Convert.ToString(row[col]) : "";
        }
        private static int ToInt(DataRow row, string col)
        {
            return row.Table.Columns.Contains(col) && row[col] != DBNull.Value ? Convert.ToInt32(row[col]) : 0;
        }
        private static string DateTimeText(DataRow row, string col)
        {
            if (!row.Table.Columns.Contains(col) || row[col] == DBNull.Value) return "";
            return Convert.ToDateTime(row[col]).ToString("dd MMM yyyy HH:mm:ss", CultureInfo.InvariantCulture);
        }
    }
}
