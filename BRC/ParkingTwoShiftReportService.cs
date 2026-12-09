// Two-shift report input bridge; no email or database mutations.
// .NET Framework 4.5, Visual Studio 2013, existing INSPEC BRC only.
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;

namespace INSPEC.BRC
{
    public static class ParkingTwoShiftReportService
    {
        public sealed class Files
        {
            public byte[] Excel { get; internal set; }
            public byte[] FilledMapPdf { get; internal set; }
        }

        // Call from trusted internal/server-side code only (never from an unrestricted handler).
        // Both shifts must be VERIFIED before reading report evidence.
        public static Files BuildVerifiedDay(string company, string location, DateTime date,
            string photoStorageRoot, string mapStorageRoot)
        {
            var inputs = LoadVerifiedInputs(company, location, date, photoStorageRoot, mapStorageRoot, false);
            return new Files
            {
                Excel = ParkingInspectionExcelReport.BuildTwoShifts(inputs[0], inputs[1]),
                FilledMapPdf = ParkingInspectionPdfReport.BuildFilledMapsTwoShifts(inputs[0], inputs[1])
            };
        }

        public static byte[] BuildVerifiedDayExcel(string company, string location, DateTime date,
            string photoStorageRoot, string mapStorageRoot)
        {
            var inputs = LoadVerifiedInputs(company, location, date, photoStorageRoot, mapStorageRoot, true);
            return ParkingInspectionExcelReport.BuildTwoShifts(inputs[0], inputs[1]);
        }

        private static ParkingInspectionPdfReport.Input[] LoadVerifiedInputs(string company,
            string location, DateTime date, string photoStorageRoot, string mapStorageRoot,
            bool includeAcknowledged)
        {
            if (String.IsNullOrWhiteSpace(company) || String.IsNullOrWhiteSpace(location) ||
                String.IsNullOrWhiteSpace(photoStorageRoot) || !Path.IsPathRooted(photoStorageRoot) ||
                String.IsNullOrWhiteSpace(mapStorageRoot) || !Path.IsPathRooted(mapStorageRoot))
                throw new ArgumentException("Scoped report parameters missing.");
            using (var br = new T_ParkingInspection())
            {
                DataSet overview = br.GetShiftOverview(company, location, date);
                if (overview == null || overview.Tables.Count != 3)
                    throw new DataException("Unexpected parking workflow resultsets.");
                var history = overview.Tables[1];
                foreach (string shift in new[] { "SHIFT1", "SHIFT2" })
                    if (!history.Rows.Cast<DataRow>().Any(r =>
                        Convert.ToString(r["ActionCode"]) == "VERIFIED" &&
                        Convert.ToString(r["ShiftCode"]) == shift))
                        throw new InvalidOperationException("Report requires verified " + shift + ".");
                if (!includeAcknowledged)
                {
                    DataTable emailHistory = history.Clone();
                    foreach (DataRow row in history.Rows)
                        if (Convert.ToString(row["ActionCode"]) != "ACKNOWLEDGED")
                            emailHistory.ImportRow(row);
                    history = emailHistory;
                }
                // Freeze the relevant history as a table for report display; no legacy daily API.
                var shift1 = LoadInput(br, company, location, date, "SHIFT1", photoStorageRoot, mapStorageRoot, history);
                var shift2 = LoadInput(br, company, location, date, "SHIFT2", photoStorageRoot, mapStorageRoot, history);
                return new[] { shift1, shift2 };
            }
        }

        private static ParkingInspectionPdfReport.Input LoadInput(T_ParkingInspection br,
            string company, string location, DateTime date, string shift, string root,
            string mapStorageRoot, DataTable history)
        {
            DataSet ds = br.Get(company, location, date, shift);
            if (ds == null || ds.Tables.Count != 5 ||
                !ds.Tables[3].Columns.Contains("MapID") ||
                !ds.Tables[3].Columns.Contains("SlotID") ||
                !ds.Tables[3].Columns.Contains("InspectionID"))
                throw new DataException("Parking report requires 5 resultsets with InspectionID per slot.");
            if (ds.Tables[2].Rows.Count != 3)
                throw new InvalidOperationException("Expected three active Parking floor maps.");
            var knownSlots = new HashSet<string>();
            foreach (DataRow s in ds.Tables[3].Rows)
            {
                if (s.IsNull("InspectionID")) continue;
                knownSlots.Add(Convert.ToInt32(s["InspectionID"]) + ":" +
                    Convert.ToInt32(s["MapID"]) + ":" + Convert.ToInt32(s["SlotID"]));
            }
            List<T_ParkingShiftPhotos.PhotoInfo> source;
            using (var photos = new T_ParkingShiftPhotos())
                source = photos.ListForShift(company, location, date, shift);
            var proof = new List<ParkingInspectionPdfReport.PhotoEvidence>();
            var photoById = new Dictionary<long, T_ParkingShiftPhotos.PhotoInfo>();
            foreach (var p in source)
            {
                string key = p.InspectionID + ":" + p.MapID + ":" + p.ObjectID;
                if (!knownSlots.Contains(key))
                    throw new InvalidOperationException("Photo mismatches inspection dataset: " + p.PhotoID);
                if (photoById.ContainsKey(p.PhotoID))
                    throw new InvalidOperationException("Duplicate photo ID " + p.PhotoID);
                photoById.Add(p.PhotoID, p);
                proof.Add(new ParkingInspectionPdfReport.PhotoEvidence
                {
                    PhotoID = p.PhotoID,
                    InspectionID = p.InspectionID,
                    MapID = p.MapID,
                    SlotID = p.ObjectID,
                    ShiftCode = shift,
                    Type = p.PhotoType
                });
            }
            return new ParkingInspectionPdfReport.Input
            {
                CompanyID = company,
                LocationID = location,
                InspectionDate = date.Date,
                ShiftCode = shift,
                Status = "VERIFIED",
                Inspection = ds,
                ApprovalHistory = history,
                Photos = proof,
                StorageRoot = root,
                MapStorageRoot = mapStorageRoot,
                ReadPhoto = delegate(long id)
                {
                    T_ParkingShiftPhotos.PhotoInfo p;
                    if (!photoById.TryGetValue(id, out p))
                        throw new UnauthorizedAccessException("Photo ID is outside report shift.");
                    using (var photos = new T_ParkingShiftPhotos())
                        return photos.ReadForReport(root, company, location, date, shift,
                            p.InspectionID, p.MapID, p.ObjectID, id);
                }
            };
        }
    }
}
