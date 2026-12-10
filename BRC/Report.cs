using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Net;

namespace INSPEC.BRC
{
    public class Report : WAL.BR.BRInteractionBase
    {
        #region Main Functions


        // Tetap didefinisikan dalam file ini; public agar code-behind bisa menggunakannya.
        public sealed class ItemDef
        {
            public string Id;
            public string Label;
            public int Order;
            // Metadata tambahan untuk header bertingkat. Tidak memengaruhi lookup Value.
            public string SectionKey;
            public string SectionName;
            public int SectionOrder;
            public string SubSectionKey;
            public string SubSectionName;
            public int SubSectionOrder;
            // Metadata untuk opsi pilihan pada laporan H (mis. FULL;NORMAL;LOW).
            // Value aktual tetap diambil dari PIP_T_InspectionResult.
            public string ItemType;
            public string OptionList;
            public string Unit; // Satuan checklist dari master (TIME_MATRIX).
        }

        // Daftar unit dari PIP_M_InspectionTypeDetail, termasuk unit tanpa transaksi.
        public sealed class UnitDef
        {
            public string Code;
            public string Name;
        }

        public sealed class ReportGroup
        {
            public string Layout;
            public string ChecklistHeaderMode; // NONE / SECTION / AUTO
            public string ReportMode; // STANDARD / TIME_MATRIX
            public TimeSpan OperationalStartTime;
            public string OperationalStartLabel; // Bisa berbeda antar-detail dalam satu sheet
            public string Title;
            public string DetailCode;
            public string DetailName;
            public string GroupLabel;  // Nama kunci grouping untuk subjudul Excel
            public List<DataRow> Headers;
            public List<ItemDef> Items;
            // V8.14: mapping lokal worksheet, hanya H + NONE lintas versi.
            public Dictionary<string, string> HorizontalNoneAliases;
            public List<UnitDef> Units;
        }

        public sealed class ReportData
        {
            public string Title; // Satu InspectionTypeName untuk judul semua sheet + nama file Excel
            public List<ReportGroup> Groups;
            public Dictionary<string, List<DataRow>> ResultLookup;
            // Template checklist (T) memakai master item per IDVersion/InspectionID.
            public DataTable MasterItems;
            // V8.16: resultset tambahan, hanya H + TIME_MATRIX.
            public DataTable MatrixUnits;
            public DataTable MatrixRepeatFields;
            public DataTable MatrixRepeatValues;
            // V8.25: dedicated H STANDARD AUTO resultsets; matrix contract unchanged.
            public DataTable HorizontalAutoChildFields;
            public DataTable HorizontalAutoChildValues;
            public Dictionary<string, BatchBlock> BatchBlocks;
        }

        public sealed class BatchBlock
        {
            public List<ItemDef> Items;
            public List<Dictionary<string, DataRow>> PointValues;
        }

        // Scope dari transaksi, bukan pengganti validasi hak akses login.
        public sealed class InspectionScope
        {
            public string CompanyID;
            public string LocationID;
        }

        // Mencari CompanyID/LocationID berdasarkan InspectionID (PK transaksi).
        // InspectionNo untuk isi Excel dibaca terpisah dari PIP_T_Inspection
        // melalui result set header stored procedure (SELECT h.*).
        // ID diinput sebagai teks agar DataTable dapat menyimpan int, long, atau string angka.
        // Semua ID dalam satu ekspor harus memiliki CompanyID/LocationID yang sama.
        public static InspectionScope GetInspectionScope(IEnumerable<string> inspectionIds)
        {
            if (inspectionIds == null) throw new ArgumentNullException("inspectionIds");

            List<long> selected = NormalizeInspectionIds(inspectionIds);
            //if (selected.Count == 0 || selected.Count > 500)
            //    throw new ArgumentException("Pilih 1 sampai 500 InspectionID.");

            using (var br = new Report())
            using (SqlCommand cmd = new SqlCommand())
            {
                cmd.Connection = br._mainConnection;
                cmd.CommandType = CommandType.Text;
                cmd.CommandTimeout = 120;

                List<string> parameters = new List<string>();
                for (int i = 0; i < selected.Count; i++)
                {
                    string parameterName = "@Id" + i.ToString(CultureInfo.InvariantCulture);
                    parameters.Add(parameterName);
                    cmd.Parameters.Add(parameterName, SqlDbType.BigInt).Value = selected[i];
                }

                cmd.CommandText = "SELECT InspectionID, CompanyID, LocationID " +
                    "FROM dbo.PIP_T_Inspection WHERE InspectionID IN (" +
                    String.Join(",", parameters.ToArray()) + ")";

                DataTable data = new DataTable();
                using (SqlDataAdapter adapter = new SqlDataAdapter(cmd))
                    adapter.Fill(data);

                if (data.Rows.Count != selected.Count ||
                    data.AsEnumerable().Select(r => Convert.ToInt64(r["InspectionID"]))
                        .Distinct().Count() != selected.Count)
                    throw new InvalidOperationException(
                        "InspectionID tidak ditemukan atau tidak unik pada PIP_T_Inspection.");

                string companyId = GetValue(data.Rows[0], "CompanyID").Trim();
                string locationId = GetValue(data.Rows[0], "LocationID").Trim();
                if (companyId.Length == 0 || locationId.Length == 0)
                    throw new InvalidOperationException(
                        "CompanyID/LocationID transaksi tidak boleh kosong.");

                if (data.AsEnumerable().Any(r =>
                    !String.Equals(GetValue(r, "CompanyID").Trim(), companyId,
                        StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(GetValue(r, "LocationID").Trim(), locationId,
                        StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException(
                        "Pilihan inspeksi mempunyai CompanyID/LocationID berbeda. " +
                        "Pilih transaksi dalam satu company dan location.");

                return new InspectionScope { CompanyID = companyId, LocationID = locationId };
            }
        }

        // Terima angka string dari DataTable/API, normalisasi (contoh "00101" -> 101),
        // hilangkan duplikat, dan tolak ID tidak valid sebelum mengakses database.
        public static List<long> NormalizeInspectionIds(IEnumerable<string> inspectionIds)
        {
            if (inspectionIds == null) throw new ArgumentNullException("inspectionIds");
            List<long> ids = new List<long>();
            HashSet<long> seen = new HashSet<long>();
            foreach (string input in inspectionIds)
            {
                string value = (input ?? String.Empty).Trim();
                long id;
                if (!Int64.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out id) || id <= 0)
                    throw new ArgumentException("InspectionID harus berupa bilangan bulat positif: " + value);
                if (seen.Add(id)) ids.Add(id);
                //if (ids.Count > 500) throw new ArgumentException("Maksimal 500 InspectionID per ekspor.");
            }
            return ids;
        }

        // Mengisi nama petugas dari master karyawan sekali per kumpulan inspeksi.
        // M_HRD_Employee.Name merupakan kolom nama; bukan EmployeeName.
        private static void PopulateInspectorNames(DataTable headers)
        {
            if (!headers.Columns.Contains("InspectedByName"))
                headers.Columns.Add("InspectedByName", typeof(string));

            List<string> employeeIds = headers.AsEnumerable()
                .Select(h => GetValue(h, "OwnerEmployeeID").Trim())
                .Where(id => id.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (employeeIds.Count == 0) return;

            Dictionary<string, string> names = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            using (var br = new Report())
            using (SqlCommand cmd = new SqlCommand())
            {
                cmd.Connection = br._mainConnection;
                List<string> parameters = new List<string>();
                for (int i = 0; i < employeeIds.Count; i++)
                {
                    string parameter = "@Emp" + i.ToString(CultureInfo.InvariantCulture);
                    parameters.Add(parameter);
                    cmd.Parameters.Add(parameter, SqlDbType.NVarChar, 100).Value = employeeIds[i];
                }
                cmd.CommandText = "SELECT EmployeeID, Name FROM dbo.M_HRD_Employee " +
                    "WHERE EmployeeID IN (" + String.Join(",", parameters.ToArray()) + ")";
                DataTable employeeTable = new DataTable();
                using (SqlDataAdapter adapter = new SqlDataAdapter(cmd))
                    adapter.Fill(employeeTable);

                foreach (DataRow emp in employeeTable.Rows)
                {
                    string id = GetValue(emp, "EmployeeID").Trim();
                    string fullName = GetValue(emp, "Name").Trim();
                    if (id.Length == 0) continue;
                    if (names.ContainsKey(id))
                        throw new InvalidOperationException("EmployeeID tidak unik pada M_HRD_Employee: " + id);
                    names.Add(id, fullName);
                }
            }
            foreach (DataRow header in headers.Rows)
            {
                string employeeId = GetValue(header, "OwnerEmployeeID").Trim();
                string fullName;
                header["InspectedByName"] = names.TryGetValue(employeeId, out fullName)
                    ? fullName : String.Empty;
            }
        }

        // V8.19: approval history per transaksi. Bandingkan ID, bukan nama.
        public enum ApprovalRole { Inspected, Approved, Approved2 }

        private static string ApprovalIdColumn(ApprovalRole role)
        {
            switch (role)
            {
                case ApprovalRole.Inspected: return "SubmittedBy";
                case ApprovalRole.Approved: return "ApprovedBy";
                case ApprovalRole.Approved2: return "Approved1By";
                default: throw new ArgumentOutOfRangeException("role");
            }
        }

        public static string ApprovalLabel(ApprovalRole role)
        {
            switch (role)
            {
                case ApprovalRole.Inspected: return "INSPECTED BY";
                case ApprovalRole.Approved: return "APPROVED BY";
                case ApprovalRole.Approved2: return "APPROVED 2 BY";
                default: throw new ArgumentOutOfRangeException("role");
            }
        }

        public static bool HasApprovalRole(DataRow header, ApprovalRole role)
        {
            if (role == ApprovalRole.Inspected) return true;
            string id = GetValue(header, ApprovalIdColumn(role)).Trim();
            if (id.Length == 0) return false;
            return role != ApprovalRole.Approved || !String.Equals(id,
                GetValue(header, "SubmittedBy").Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static string ApprovalNameColumn(ApprovalRole role)
        {
            return "ReportApproval" + role.ToString() + "Name";
        }

        private static string ApprovalTextColumn(ApprovalRole role)
        {
            return "ReportApproval" + role.ToString() + "Text";
        }

        public static string ApprovalPersonName(DataRow header, ApprovalRole role)
        {
            return HasApprovalRole(header, role)
                ? GetValue(header, ApprovalNameColumn(role)) : String.Empty;
        }

        public static string ApprovalDisplay(DataRow header, ApprovalRole role)
        {
            return HasApprovalRole(header, role)
                ? GetValue(header, ApprovalTextColumn(role)) : String.Empty;
        }

        // V8.24: approval kolektif dalam satu worksheet (GroupingBy).
        // Opsi C: sembunyikan approval pertama hanya bila semua inspector
        // yang tercatat adalah approver itu sendiri. Approval kedua independen.
        public static List<string> CollectiveApprovalEntries(IEnumerable<DataRow> headers,
            ApprovalRole role)
        {
            if (role != ApprovalRole.Approved && role != ApprovalRole.Approved2)
                throw new ArgumentOutOfRangeException("role");
            List<DataRow> rows = headers.ToList();
            var inspectors = new HashSet<string>(rows.Select(h => GetValue(h, "SubmittedBy").Trim())
                .Where(id => id.Length > 0), StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var entries = new List<string>();
            string dateColumn = role == ApprovalRole.Approved ? "ApprovedDate" : "Approved1Date";
            foreach (DataRow h in rows)
            {
                string id = GetValue(h, ApprovalIdColumn(role)).Trim();
                if (id.Length == 0) continue;
                if (role == ApprovalRole.Approved && inspectors.Count == 1 && inspectors.Contains(id))
                    continue;
                // Gunakan text mentah: HasApprovalRole per transaksi tidak cocok
                // untuk keputusan approval satu group (mis. inspector campuran).
                string entry = GetValue(h, ApprovalTextColumn(role));
                if (String.IsNullOrWhiteSpace(entry)) continue;
                string key = id + "\u001f" + ApprovalDateText(h, dateColumn);
                if (seen.Add(key)) entries.Add(entry);
            }
            return entries;
        }

        // SQL mengembalikan h.*. Ejaan tanggal submit dapat berbeda pada schema lama.
        private static string ResolveSubmittedDateColumn(DataTable headers)
        {
            foreach (string name in new string[] { "SubmittedDate", "Submittedate", "SubmitDate" })
                if (headers.Columns.Contains(name)) return name;
            throw new InvalidOperationException(
                "Dataset header tidak memiliki SubmittedDate/Submittedate/SubmitDate.");
        }

        private static string ApprovalDateText(DataRow header, string column)
        {
            object raw = header[column];
            if (raw == null || raw == DBNull.Value) return String.Empty;
            DateTime date;
            if (raw is DateTime) date = (DateTime)raw;
            else if (String.IsNullOrWhiteSpace(GetValue(header, column))) return String.Empty;
            else if (!DateTime.TryParse(GetValue(header, column), CultureInfo.InvariantCulture,
                DateTimeStyles.None, out date))
                throw new InvalidOperationException("Tanggal approval tidak valid pada kolom " +
                    column + ", InspectionID " + GetValue(header, "InspectionID"));
            return date.ToString("dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture);
        }

        private static void PopulateApprovalHistory(DataTable headers, bool collectiveVertical)
        {
            RequireColumns(headers, new string[] { "SubmittedBy", "ApprovedBy", "Approved1By",
                "ApprovedDate", "Approved1Date" }, "header approval");
            string submittedDate = ResolveSubmittedDateColumn(headers);
            ApprovalRole[] roles = { ApprovalRole.Inspected, ApprovalRole.Approved, ApprovalRole.Approved2 };
            foreach (ApprovalRole role in roles)
            {
                headers.Columns.Add(ApprovalNameColumn(role), typeof(string));
                headers.Columns.Add(ApprovalTextColumn(role), typeof(string));
            }

            // Maksimal 500 transaksi x 3 ID = 1500 parameter, di bawah batas SQL Server 2100.
            List<string> ids = headers.AsEnumerable().SelectMany(h => roles
                .Where(role => collectiveVertical || HasApprovalRole(h, role))
                .Select(role => GetValue(h, ApprovalIdColumn(role)).Trim()))
                .Where(id => id.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (ids.Count > 0)
            {
                using (var br = new Report())
                using (SqlCommand cmd = new SqlCommand())
                {
                    cmd.Connection = br._mainConnection;
                    List<string> args = new List<string>();
                    for (int i = 0; i < ids.Count; i++)
                    {
                        string key = "@ApprovalEmployee" + i.ToString(CultureInfo.InvariantCulture);
                        args.Add(key);
                        cmd.Parameters.Add(key, SqlDbType.NVarChar, 100).Value = ids[i];
                    }
                    cmd.CommandText = "SELECT EmployeeID, Name FROM dbo.M_HRD_Employee " +
                        "WHERE EmployeeID IN (" + String.Join(",", args.ToArray()) + ")";
                    DataTable employees = new DataTable();
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd)) da.Fill(employees);
                    foreach (DataRow employee in employees.Rows)
                    {
                        string id = GetValue(employee, "EmployeeID").Trim();
                        if (id.Length == 0) continue;
                        if (names.ContainsKey(id))
                            throw new InvalidOperationException("EmployeeID tidak unik pada M_HRD_Employee: " + id);
                        names.Add(id, GetValue(employee, "Name").Trim());
                    }
                }
            }
            foreach (DataRow h in headers.Rows)
            {
                foreach (ApprovalRole role in roles)
                {
                    h[ApprovalNameColumn(role)] = String.Empty;
                    h[ApprovalTextColumn(role)] = String.Empty;
                    if (!collectiveVertical && !HasApprovalRole(h, role)) continue;
                    string id = GetValue(h, ApprovalIdColumn(role)).Trim();
                    if (id.Length == 0) continue;
                    string name;
                    if (!names.TryGetValue(id, out name) || String.IsNullOrWhiteSpace(name))
                    {
                        // Pertahankan kebijakan V8.18: tidak menampilkan ID mentah.
                        System.Diagnostics.Trace.TraceWarning(ApprovalLabel(role) +
                            " EmployeeID tidak ditemukan di M_HRD_Employee: " + id);
                        continue;
                    }
                    string dateColumn = role == ApprovalRole.Inspected ? submittedDate :
                        (role == ApprovalRole.Approved ? "ApprovedDate" : "Approved1Date");
                    string date = ApprovalDateText(h, dateColumn);
                    h[ApprovalNameColumn(role)] = name;
                    h[ApprovalTextColumn(role)] = date.Length == 0 ? name : name + " (" + date + ")";
                }
            }
        }

        // Mengambil empat result set dari SQL Server 2008/2012.
        // 0 = header; 1 = checklist aktual; 2 = semua unit; 3 = definisi item.
        public DataSet usp_PIP_InspectionReportPreview(string inspectionIdsCsv,
            string companyid, string locationid)
        {
            if (String.IsNullOrWhiteSpace(inspectionIdsCsv))
                throw new ArgumentException("InspectionID tidak boleh kosong.");
            if (String.IsNullOrWhiteSpace(companyid) || String.IsNullOrWhiteSpace(locationid))
                throw new ArgumentException("CompanyID/LocationID wajib terisi.");

            using (SqlCommand cmd = new SqlCommand("usp_PIP_InspectionReportPreview", _mainConnection))
            using (SqlDataAdapter adapter = new SqlDataAdapter(cmd))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.CommandTimeout = 120;
                cmd.Parameters.Add("@InspectionIDs", SqlDbType.NVarChar, -1).Value = inspectionIdsCsv;
                cmd.Parameters.Add("@CompanyID", SqlDbType.NVarChar, 100).Value = companyid;
                cmd.Parameters.Add("@LocationID", SqlDbType.NVarChar, 100).Value = locationid;

                DataSet ds = new DataSet();
                bool openedHere = _mainConnection.State == ConnectionState.Closed;
                try
                {
                    if (openedHere) _mainConnection.Open();
                    adapter.Fill(ds);
                    return ds;
                }
                finally
                {
                    if (openedHere && _mainConnection.State != ConnectionState.Closed)
                        _mainConnection.Close();
                }
            }
        }

        // Data diambil dengan InspectionID, bukan InspectionNo.
        public static ReportData Prepare(IEnumerable<string> inspectionIds, string companyId, string locationId)
        {
            if (inspectionIds == null) throw new ArgumentNullException("inspectionIds");
            if (String.IsNullOrWhiteSpace(companyId) || String.IsNullOrWhiteSpace(locationId))
                throw new ArgumentException("CompanyID/LocationID login tidak tersedia.");

            List<long> ids = NormalizeInspectionIds(inspectionIds);
            if (ids.Count == 0)
                throw new ArgumentException("Pilih minimal satu InspectionID.");
            List<string> selected = ids.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToList();

            DataSet ds;
            using (var br = new Report())
            {
                ds = br.usp_PIP_InspectionReportPreview(
                    String.Join(",", selected.ToArray()), companyId, locationId);
            }
            return PrepareData(selected, ds, companyId, locationId);
        }

        private static ReportData PrepareData(List<string> selected, DataSet ds, string companyId, string locationId)
        {
            if (ds == null || ds.Tables.Count < 4 || ds.Tables[0].Rows.Count == 0)
                throw new InvalidOperationException("Data header dan hasil inspeksi tidak tersedia.");
            DataTable headers = ds.Tables[0];
            DataTable results = ds.Tables[1];
            DataTable masterUnits = ds.Tables[2];
            DataTable masterItems = ds.Tables[3];
            RequireColumns(masterItems, new string[] { "IDVersion", "IDItem", "ItemLabel", "DisplayOrder",
                "IDSection", "SectionName", "SectionDisplayOrder", "IDSubSection",
                "SubSectionName", "SubSectionDisplayOrder", "ItemType", "OptionList", "Unit" }, "master item");
            RequireColumns(masterUnits, new string[] {
                "InspectionTypeCode", "InspectionTypeDetailCode", "InspectionTypeDetailName"
            }, "master unit");
            RequireColumns(headers, new string[] { "InspectionID", "InspectionNo",
                "CompanyID", "LocationID", "InspectionTypeCode",
                "InspectionTypeDetailCode", "InspectionTypeDetailName",
                "IDTemplate", "IDVersion", "InspectionTypeName", "InspectionDate",
                "MasterInspectionTypeName", "MasterInspectionTypeDetailName",
                "ScheduledTime", "ReportLayout", "ReportMode", "OperationalStartTime",
                "GroupingBy", "ChecklistHeaderMode",
                "VersionCount", "VersionRemark1Required", "VersionRemark1Text",
                "VersionRemark2Required", "VersionRemark2Text",
                "TemplateVersion", "Summary",
                "FollowUpRemark", "OwnerEmployeeID", "ApprovedBy" }, "header");
            RequireColumns(results, new string[] { "InspectionID", "IDItem",
                "ItemLabel", "Value", "DisplayOrder", "Remark1", "Remark2",
                "NumericVariance", "NumericMTD", "NumericFactorLabel",
                "NumericFactor", "NumericFactorValue" }, "detail");

            List<DataRow> allHeaders = headers.AsEnumerable().ToList();
            var actualIds = new HashSet<long>(allHeaders.Select(h =>
                Convert.ToInt64(h["InspectionID"], CultureInfo.InvariantCulture)));
            if (allHeaders.Count != selected.Count || actualIds.Count != selected.Count ||
                selected.Any(id => !actualIds.Contains(Int64.Parse(id, CultureInfo.InvariantCulture))))
                throw new InvalidOperationException(
                    "Jumlah / daftar InspectionID dari database berbeda dengan yang dipilih.");

            if (allHeaders.Any(h =>
                !String.Equals(GetValue(h, "CompanyID").Trim(), companyId.Trim(),
                    StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(GetValue(h, "LocationID").Trim(), locationId.Trim(),
                    StringComparison.OrdinalIgnoreCase)))
                throw new UnauthorizedAccessException("Scope transaksi tidak sesuai company/location login.");

            List<string> types = allHeaders.Select(h => GetValue(h, "InspectionTypeCode").Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (types.Count != 1 || String.IsNullOrWhiteSpace(types[0]))
                throw new InvalidOperationException(
                    "InspectionTypeCode berbeda. Semua pilihan harus satu Inspection Type.");

            // ================================================================
            // V8.18: judul dan file XLSX memakai satu nama tipe dari master.
            // Nama snapshot tetap tersedia untuk GroupingBy yang sudah dikonfigurasi.
            // ================================================================
            List<string> inspectionTypeNames = allHeaders
                .Select(h => GetValue(h, "MasterInspectionTypeName").Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (inspectionTypeNames.Count != 1 || String.IsNullOrWhiteSpace(inspectionTypeNames[0]))
                throw new InvalidOperationException(
                    "InspectionTypeName master berbeda/kosong. Periksa PIP_M_InspectionType.");
            string reportTitle = inspectionTypeNames[0];

            // IDVersion tetap diperlukan untuk checklist historis,
            // tetapi bukan kunci grouping atau penamaan worksheet.
            List<string> versionIds = allHeaders
                .Select(h => GetValue(h, "IDVersion").Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (versionIds.Any(v => String.IsNullOrWhiteSpace(v)))
                throw new InvalidOperationException("IDVersion pada transaksi tidak boleh kosong.");

            // VALIDASI DETAIL LAMA (DINONAKTIFKAN UNTUK MODE 1 SHEET PER TYPE)
            // DetailCode/DetailName boleh beragam; ini tidak membagi worksheet.
            /*
            if (allHeaders.Any(h => String.IsNullOrWhiteSpace(GetValue(h, "InspectionTypeDetailCode")) ||
                                    String.IsNullOrWhiteSpace(GetValue(h, "InspectionTypeDetailName"))))
                throw new InvalidOperationException("Inspection Type Detail Code / Name wajib terisi.");

            bool nameConflict = allHeaders.GroupBy(h => String.Join("\u001f", new string[] {
                GetValue(h,"CompanyID").Trim(), GetValue(h,"LocationID").Trim(),
                GetValue(h,"InspectionTypeCode").Trim(), GetValue(h,"InspectionTypeDetailCode").Trim()
            }), StringComparer.OrdinalIgnoreCase).Any(g =>
                g.Select(h => GetValue(h, "InspectionTypeDetailName").Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1);
            if (nameConflict)
                throw new InvalidOperationException(
                    "Inspection Type Detail Code sama tetapi Name berbeda.");
            */

            // DAFTAR UNIT BARU (AKTIF): sumber dari master, BUKAN header transaksi.
            // Unit tanpa hasil tetap tampil kosong di Excel.
            List<UnitDef> units = masterUnits.AsEnumerable().Select(r => new UnitDef
            {
                Code = GetValue(r, "InspectionTypeDetailCode").Trim(),
                Name = GetValue(r, "InspectionTypeDetailName").Trim()
            }).ToList();
            bool usesUnitMaster = allHeaders.Any(h =>
                (String.Equals(GetValue(h, "ReportLayout").Trim(), "H",
                    StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(GetValue(h, "ReportLayout").Trim(), "V",
                    StringComparison.OrdinalIgnoreCase)) &&
                !String.Equals(GetValue(h, "ReportMode").Trim(), "TIME_MATRIX",
                    StringComparison.OrdinalIgnoreCase));
            if (usesUnitMaster && (units.Count == 0 ||
                units.Any(u => u.Code.Length == 0 || u.Name.Length == 0)))
                throw new InvalidOperationException("Daftar unit master tidak tersedia/lengkap.");
            if (usesUnitMaster && units.Select(u => u.Code)
                .Distinct(StringComparer.OrdinalIgnoreCase).Count() != units.Count)
                throw new InvalidOperationException("DetailCode master tidak unik.");
            var masterCodes = new HashSet<string>(units.Select(u => u.Code), StringComparer.OrdinalIgnoreCase);
            if (usesUnitMaster && allHeaders.Any(h =>
                !masterCodes.Contains(GetValue(h, "InspectionTypeDetailCode").Trim())))
                throw new InvalidOperationException("DetailCode transaksi tidak ada dalam master.");

            Dictionary<string, List<DataRow>> lookup = results.AsEnumerable()
                .GroupBy(r => GetValue(r, "InspectionID"), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            var headerIds = new HashSet<string>(allHeaders.Select(h => GetValue(h, "InspectionID")),
                StringComparer.OrdinalIgnoreCase);
            if (lookup.Keys.Any(k => !headerIds.Contains(k)))
                throw new InvalidOperationException("Ada Result yang tidak sesuai Header terpilih.");

            // ================================================================
            // GROUPING LAMA (DINONAKTIFKAN)
            // 1 sheet per DetailCode + Template + Version + Date + Layout.
            // Aktifkan lagi jika laporan perlu dipisah berdasarkan unit/tanggal.
            // ================================================================
            /*
            var groups = allHeaders.GroupBy(h => String.Join("\u001f", new string[] {
                GetValue(h,"CompanyID").Trim(), GetValue(h,"LocationID").Trim(),
                GetValue(h,"InspectionTypeCode").Trim(), GetValue(h,"InspectionTypeDetailCode").Trim(),
                GetValue(h,"InspectionTypeDetailName").Trim(), GetValue(h,"IDTemplate").Trim(),
                GetValue(h,"IDVersion").Trim(), GetValue(h,"InspectionTypeName").Trim(),
                DateKey(h), GetValue(h,"ReportLayout").Trim().ToUpperInvariant()
            }), StringComparer.OrdinalIgnoreCase);
            */

            // ================================================================
            // GROUPING LAMA (DINONAKTIFKAN) - satu sheet per InspectionTypeCode
            // var groups = allHeaders.GroupBy(h => GetValue(h, "InspectionTypeCode").Trim(),
            //     StringComparer.OrdinalIgnoreCase);
            // ================================================================

            // GROUPING BERDASARKAN MASTER (AKTIF): PIP_M_InspectionType.GroupingBy.
            // Contoh GroupingBy: "InspectionDate;SectionID".
            // IDVersion bukan bagian dari grouping.
            // GroupingBy kosong => 1 worksheet untuk InspectionType terpilih.
            // Nama field divalidasi terhadap dataset Header (BUKAN SQL dinamis).
            List<string> groupingConfigs = allHeaders
                .Select(h => GetValue(h, "GroupingBy").Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (groupingConfigs.Count != 1)
                throw new InvalidOperationException(
                    "GroupingBy tidak konsisten pada master InspectionType terpilih.");

            string groupingConfig = groupingConfigs[0];
            List<string> groupingFields = groupingConfig.Split(';')
                .Select(name => name.Trim())
                .Where(name => name.Length > 0)
                .Select(name => name.Equals("VerticalMode", StringComparison.OrdinalIgnoreCase)
                    ? "ReportMode" : name) // kompatibilitas GroupingBy lama
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (groupingFields.Count > 12)
                throw new InvalidOperationException("GroupingBy maksimal 12 field.");

            // V8.16: satu ReportMode untuk H dan V. NULL/kosong = STANDARD.
            List<string> reportModes = allHeaders
                .Select(h => GetValue(h, "ReportMode").Trim().ToUpperInvariant())
                .Select(m => m.Length == 0 ? "STANDARD" : m)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (reportModes.Count != 1 ||
                (reportModes[0] != "STANDARD" && reportModes[0] != "TIME_MATRIX"))
                throw new InvalidOperationException("ReportMode harus STANDARD atau TIME_MATRIX.");
            string reportMode = reportModes[0];
            bool verticalMatrix = reportMode == "TIME_MATRIX" && allHeaders.All(h =>
                String.Equals(GetValue(h, "ReportLayout").Trim(), "V", StringComparison.OrdinalIgnoreCase));
            bool horizontalMatrix = reportMode == "TIME_MATRIX" && allHeaders.All(h =>
                String.Equals(GetValue(h, "ReportLayout").Trim(), "H", StringComparison.OrdinalIgnoreCase));
            if (reportMode == "TIME_MATRIX" && !verticalMatrix && !horizontalMatrix)
                throw new InvalidOperationException("TIME_MATRIX membutuhkan ReportLayout H atau V yang konsisten.");

            // Jam mulai operasional berasal dari token pertama master detail ScheduleTime
            // PIP_M_InspectionTypeDetail yang sesuai SETIAP InspectionID.
            // Tidak memakai satu jam default 08:00 untuk semua detail.
            TimeSpan operationalStart = TimeSpan.Zero;
            if (verticalMatrix)
            {
                if (!headers.Columns.Contains("OperationalDate"))
                    headers.Columns.Add("OperationalDate", typeof(DateTime));
                foreach (DataRow h in allHeaders)
                {
                    TimeSpan rowStart;
                    string startText = GetValue(h, "OperationalStartTime").Trim();
                    if (!TimeSpan.TryParse(startText, CultureInfo.InvariantCulture, out rowStart) ||
                        rowStart < TimeSpan.Zero || rowStart >= TimeSpan.FromDays(1))
                        throw new InvalidOperationException(
                            "Jadwal master detail tidak valid untuk InspectionID " +
                            GetValue(h, "InspectionID") + ": '" + startText + "'.");
                    DateTime timestamp = InspectionTimestamp(h);
                    h["OperationalDate"] = timestamp.TimeOfDay < rowStart
                        ? timestamp.Date.AddDays(-1) : timestamp.Date;
                }
                // Untuk matriks, periode operasional selalu memisahkan worksheet.
                // GroupingBy=InspectionDate dialihkan ke OperationalDate TANPA
                // mengubah InspectionDate yang tersimpan di database.
                groupingFields = groupingFields.Select(f =>
                    f.Equals("InspectionDate", StringComparison.OrdinalIgnoreCase)
                        ? "OperationalDate" : f)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (!groupingFields.Contains("OperationalDate", StringComparer.OrdinalIgnoreCase))
                    groupingFields.Add("OperationalDate");
                if (groupingFields.Count > 12)
                    throw new InvalidOperationException("GroupingBy matriks maksimal 12 field.");
            }

            // H + TIME_MATRIX mengikuti tanggal kalender; satu log sheet per tanggal.
            // V + TIME_MATRIX tetap mengikuti OperationalDate seperti sebelumnya.
            if (horizontalMatrix)
            {
                if (!groupingFields.Contains("InspectionDate", StringComparer.OrdinalIgnoreCase))
                    groupingFields.Add("InspectionDate");
                if (groupingFields.Count > 12)
                    throw new InvalidOperationException("GroupingBy H TIME_MATRIX maksimal 12 field.");
                if (ds.Tables.Count != 7)
                    throw new InvalidOperationException("H TIME_MATRIX membutuhkan SP V8.16 (7 resultset).");
                RequireColumns(ds.Tables[4], new string[] { "IDTemplate", "IDVersion", "MasterDetailID",
                    "InspectionTypeDetailCode", "InspectionTypeDetailName", "ScheduleTime" }, "master unit H TIME_MATRIX");
                RequireColumns(ds.Tables[5], new string[] { "IDItem", "IDRepeat", "FieldLabel",
                    "FieldType", "Unit", "GroupName", "DisplayOrder" }, "master repeat H TIME_MATRIX");
                RequireColumns(ds.Tables[6], new string[] { "InspectionResultID", "FieldName", "Value" }, "nilai repeat H TIME_MATRIX");
                RequireColumns(results, new string[] { "InspectionResultID", "ItemType" }, "detail H TIME_MATRIX");
            }

            // Kompatibilitas grouping lama; nama tampilan approval tidak mengubah kunci group.
            if (groupingFields.Contains("InspectedByName", StringComparer.OrdinalIgnoreCase))
                PopulateInspectorNames(headers);

            foreach (string field in groupingFields)
            {
                if (!headers.Columns.Contains(field))
                    throw new InvalidOperationException(
                        "Kolom GroupingBy '" + field + "' tidak ditemukan pada dataset Header. " +
                        "Gunakan nama kolom PIP_T_Inspection atau kolom master yang diproyeksikan SP.");
            }

            // V8.29: resolve tenant display names only when TenantID is grouped.
            if (groupingFields.Contains("TenantID", StringComparer.OrdinalIgnoreCase))
                PopulateTenantDisplayNames(headers, companyId.Trim(), locationId.Trim());

            // Hanya kolom yang dikonfigurasi dalam GroupingBy menentukan worksheet.
            var groups = allHeaders.GroupBy(
                h => String.Join("\u001f", groupingFields
                    .Select(field => EncodeGroupValue(GroupValue(h, field)))
                    .ToArray()),
                StringComparer.OrdinalIgnoreCase).ToList();

            // V8.30: worksheet per unit follows the current master detail order.
            // Resultset 3 is already ordered by MasterDetailID ASC, DetailCode ASC.
            // Reuse its ordinal; do not change the SP contract or header/group membership.
            // Restrict to H/V STANDARD with detail-based GroupingBy; other layouts stay intact.
            if (usesUnitMaster && reportMode == "STANDARD" && groupingFields.Any(f =>
                f.Equals("InspectionTypeDetailCode", StringComparison.OrdinalIgnoreCase) ||
                f.Equals("InspectionTypeDetailName", StringComparison.OrdinalIgnoreCase)))
            {
                var unitOrder = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < units.Count; i++)
                    unitOrder.Add(units[i].Code, i);

                // If a name-based group contains several detail codes, use its first
                // master unit. OrderBy is stable for groups sharing the same ordinal.
                // Every selected detail code has already been validated against the master.
                groups = groups.OrderBy(g => g.Min(h => unitOrder[
                    GetValue(h, "InspectionTypeDetailCode").Trim()])).ToList();
            }

            // Satu sheet hanya bisa mempunyai satu orientasi H atau V.
            // Jika master menghasilkan layout yang berbeda, jangan memilih
            // orientasi dari transaksi pertama secara diam-diam.
            List<string> layouts = allHeaders
                .Select(h => GetValue(h, "ReportLayout").Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (layouts.Count != 1 ||
                (layouts[0] != "H" && layouts[0] != "V" && layouts[0] != "T"))
                throw new InvalidOperationException(
                    "ReportLayout tidak konsisten. Satu sheet membutuhkan layout H, V, atau T yang sama.");

            // V8.22: approval Opsi C berlaku juga untuk V TIME_MATRIX.
            // H TIME_MATRIX tetap tidak memiliki footer approval.
            if ((layouts[0] == "H" && !horizontalMatrix) ||
                layouts[0] == "V" || layouts[0] == "T")
                PopulateApprovalHistory(headers, layouts[0] == "V");

            // Mode header terpisah dari layout H/V agar template lama tidak berubah.
            List<string> headerModes = allHeaders
                .Select(h => GetValue(h, "ChecklistHeaderMode").Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (headerModes.Count != 1 ||
                (headerModes[0] != "NONE" && headerModes[0] != "SECTION" && headerModes[0] != "AUTO"))
                throw new InvalidOperationException("ChecklistHeaderMode harus NONE, SECTION, atau AUTO dan konsisten.");
            string headerMode = headerModes[0];
            bool horizontalAuto = layouts[0] == "H" && reportMode == "STANDARD" && headerMode == "AUTO";
            if (horizontalAuto)
            {
                if (ds.Tables.Count != 6)
                    throw new InvalidOperationException("H STANDARD AUTO membutuhkan SP V8.25 (6 resultset).");
                RequireColumns(ds.Tables[4], new string[] { "IDItem", "IDRepeat", "FieldLabel",
                    "FieldType", "GroupName", "DisplayOrder" }, "master child H STANDARD AUTO");
                RequireColumns(ds.Tables[5], new string[] { "InspectionResultID", "FieldName", "Value" },
                    "nilai child H STANDARD AUTO");
                RequireColumns(results, new string[] { "InspectionResultID" }, "detail H STANDARD AUTO");
            }
            if (verticalMatrix && headerMode == "NONE")
                throw new InvalidOperationException(
                    "TIME_MATRIX membutuhkan ChecklistHeaderMode SECTION atau AUTO.");
            // NONE: gunakan tampilan lama persis untuk H dan V.
            // SECTION/AUTO: metadata checklist sama, cara menggambar mengikuti layout:
            // H = header kelompok di atas kolom item; V = baris pemisah Section/SubSection.

            bool hasBatch = layouts[0] == "T" && allHeaders.Any(IsBatchInspection);
            Dictionary<string, BatchBlock> batchBlocks = null;
            if (hasBatch)
            {
                if (ds.Tables.Count != 5)
                    throw new InvalidOperationException("T BATCH membutuhkan SP V8.27 (5 resultset).");
                RequireColumns(ds.Tables[4], new string[] { "InspectionID",
                    "InspectionPointTransactionID", "PointCode", "InspectionDateTime" }, "point T BATCH");
                RequireColumns(results, new string[] { "InspectionPointTransactionID" }, "detail T BATCH");
                batchBlocks = PrepareBatchBlocks(allHeaders.Where(IsBatchInspection), lookup, ds.Tables[4]);
            }

            ReportData report = new ReportData
            {
                Title = reportTitle,
                Groups = new List<ReportGroup>(),
                ResultLookup = lookup,
                MasterItems = masterItems,
                MatrixUnits = horizontalMatrix ? ds.Tables[4] : null,
                MatrixRepeatFields = horizontalMatrix ? ds.Tables[5] : null,
                MatrixRepeatValues = horizontalMatrix ? ds.Tables[6] : null,
                HorizontalAutoChildFields = horizontalAuto ? ds.Tables[4] : null,
                HorizontalAutoChildValues = horizontalAuto ? ds.Tables[5] : null,
                BatchBlocks = batchBlocks
            };

            foreach (var g in groups)
            {
                List<DataRow> rows = g.ToList();
                string layout = GetValue(rows[0], "ReportLayout").Trim().ToUpperInvariant();
                if (layout != "H" && layout != "V" && layout != "T")
                    throw new InvalidOperationException("ReportLayout harus H, V, atau T.");
                // Semua group menggunakan judul tunggal dari master InspectionTypeName.
                string title = report.Title;
                // T dirender per InspectionID agar versi/kolom remark tidak tertukar.
                // H/V memakai penggabungan item lama tanpa perubahan.
                // BATCH uses transaction snapshots, not the old T template item aggregation.
                DataRow standardT = layout == "T" ? rows.FirstOrDefault(h => !IsBatchInspection(h)) : null;
                bool batchOnlyGroup = layout == "T" && standardT == null;
                List<ItemDef> items = (horizontalMatrix || batchOnlyGroup) ? new List<ItemDef>() :
                    CollectItems(layout == "T" ? new List<DataRow> { standardT } : rows,
                    lookup, masterItems, headerMode);
                // V8.14: jangan ubah ItemKey/ValuesFor global atau jalur layout lain.
                Dictionary<string, string> horizontalNoneAliases = null;
                if (layout == "H" && !horizontalMatrix && headerMode == "NONE" && rows.Select(h =>
                    GetValue(h, "IDVersion").Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
                {
                    horizontalNoneAliases = BuildHorizontalNoneAliases(rows, lookup, masterItems, items);
                    // Pertahankan urutan master V8.13; kemunculan pertama menjadi kolom wakil.
                    items = items.Where(i => !horizontalNoneAliases.ContainsKey(i.Id)).ToList();
                }
                if (!horizontalMatrix && !batchOnlyGroup && items.Count == 0)
                    throw new InvalidOperationException("Kelompok inspeksi tidak memiliki item checklist.");

                // GroupingBy dengan DetailCode/DetailName membatasi daftar
                // unit sheet ke unit yang sesuai; selain itu SEMUA unit master
                // tetap tampak, sekalipun belum memiliki hasil checklist.
                bool byUnit = groupingFields.Any(f =>
                    f.Equals("InspectionTypeDetailCode", StringComparison.OrdinalIgnoreCase) ||
                    f.Equals("InspectionTypeDetailName", StringComparison.OrdinalIgnoreCase));
                List<UnitDef> groupUnits = layout == "T" || horizontalMatrix || verticalMatrix
                    ? new List<UnitDef>()
                    : (byUnit
                        ? units.Where(u => rows.Any(h => String.Equals(
                            GetValue(h, "InspectionTypeDetailCode").Trim(), u.Code,
                            StringComparison.OrdinalIgnoreCase))).ToList()
                        : units);
                if (layout != "T" && !horizontalMatrix && !verticalMatrix && groupUnits.Count == 0)
                    throw new InvalidOperationException("Master unit tidak ditemukan untuk grup ini.");

                // Kunci group tetap GroupValue (kode / nilai asli). Hanya label
                // tampilan memakai nama master. Jangan menggabungkan kode yang
                // berbeda hanya karena nama tampilannya sama.
                string groupLabel = groupingFields.Count == 0
                    ? reportTitle
                    : String.Join(" | ", groupingFields.Select(f =>
                        DisplayGroupFieldName(f) + ": " + DisplayGroupLabel(rows, f)).ToArray());
                string sheetLabel = BuildSheetLabel(rows, groupingFields, reportTitle);
                if (String.IsNullOrWhiteSpace(sheetLabel))
                    sheetLabel = GetValue(rows[0], "InspectionTypeCode").Trim();

                // Dalam satu sheet beberapa detail bisa memiliki jadwal mulai berbeda.
                // Hitung label per group; tanggal operasional sudah dihitung per header.
                List<TimeSpan> groupStarts = verticalMatrix
                    ? rows.Select(h => TimeSpan.Parse(
                        GetValue(h, "OperationalStartTime").Trim(),
                        CultureInfo.InvariantCulture)).Distinct().ToList()
                    : new List<TimeSpan>();
                string startLabel = groupStarts.Count == 1
                    ? groupStarts[0].ToString(@"hh\:mm", CultureInfo.InvariantCulture)
                    : (groupStarts.Count > 1 ? "berbeda per unit" : String.Empty);
                if (verticalMatrix && groupStarts.Count > 0)
                    operationalStart = groupStarts[0];

                report.Groups.Add(new ReportGroup
                {
                    Layout = layout,
                    ChecklistHeaderMode = headerMode,
                    ReportMode = reportMode,
                    OperationalStartTime = operationalStart,
                    OperationalStartLabel = startLabel,
                    Title = title,
                    // DetailName dipakai sebagai nama TAB Excel, bukan label unit.
                    DetailCode = GetValue(rows[0], "InspectionTypeCode").Trim(),
                    DetailName = sheetLabel,
                    GroupLabel = groupLabel,
                    Headers = rows,
                    Items = items,
                    HorizontalNoneAliases = horizontalNoneAliases,
                    Units = groupUnits
                });
            }
            return report;
        }

        public static bool IsBatchInspection(DataRow header)
        {
            return header.Table.Columns.Contains("InspectionMode") &&
                String.Equals(GetValue(header, "InspectionMode").Trim(), "BATCH",
                    StringComparison.OrdinalIgnoreCase);
        }

        // V8.27: one result per (InspectionID, point transaction, IDItem).
        // Repeated IDItem across points is normal; never join on plate number.
        // Actual snapshot labels/order are used, without expanding OPTION or REPEAT.
        private static Dictionary<string, BatchBlock> PrepareBatchBlocks(
            IEnumerable<DataRow> headers, Dictionary<string, List<DataRow>> lookup, DataTable points)
        {
            var comparer = StringComparer.OrdinalIgnoreCase;
            var byInspection = points.AsEnumerable().ToLookup(p => GetValue(p, "InspectionID"), comparer);
            var blocks = new Dictionary<string, BatchBlock>(comparer);
            foreach (DataRow h in headers)
            {
                string id = GetValue(h, "InspectionID");
                var pointRows = byInspection[id].OrderBy(p => GetValue(p, "PointCode"), comparer)
                    .ThenBy(p => p["InspectionDateTime"] == DBNull.Value ? DateTime.MaxValue :
                        Convert.ToDateTime(p["InspectionDateTime"], CultureInfo.InvariantCulture))
                    .ThenBy(p => Convert.ToInt64(p["InspectionPointTransactionID"], CultureInfo.InvariantCulture)).ToList();
                if (pointRows.Count == 0)
                    throw new InvalidOperationException("InspectionPoint BATCH kosong untuk InspectionID " + id);
                var pointValues = new Dictionary<string, Dictionary<string, DataRow>>(comparer);
                var orderedValues = new List<Dictionary<string, DataRow>>();
                foreach (DataRow point in pointRows)
                {
                    string pointId = GetValue(point, "InspectionPointTransactionID").Trim();
                    if (pointId.Length == 0 || pointValues.ContainsKey(pointId))
                        throw new InvalidOperationException("InspectionPointTransactionID kosong/ganda pada InspectionID " + id);
                    var values = new Dictionary<string, DataRow>(comparer);
                    pointValues.Add(pointId, values);
                    orderedValues.Add(values);
                }
                var items = new Dictionary<string, ItemDef>(comparer);
                List<DataRow> details;
                if (lookup.TryGetValue(id, out details))
                    foreach (DataRow result in details)
                    {
                        string pointId = GetValue(result, "InspectionPointTransactionID").Trim();
                        string itemId = GetValue(result, "IDItem").Trim();
                        string label = GetValue(result, "ItemLabel");
                        Dictionary<string, DataRow> values;
                        if (!pointValues.TryGetValue(pointId, out values))
                            throw new InvalidOperationException("Result BATCH tidak memiliki point yang sesuai: InspectionID " + id + ", point " + pointId);
                        if (itemId.Length == 0 || String.IsNullOrWhiteSpace(label) || values.ContainsKey(itemId))
                            throw new InvalidOperationException("Item BATCH kosong/ganda: InspectionID " + id + ", point " + pointId + ", item " + itemId);
                        values.Add(itemId, result);
                        ItemDef item;
                        if (!items.TryGetValue(itemId, out item))
                            items.Add(itemId, new ItemDef { Id = itemId, Label = label, Order = Order(result) });
                        else
                        {
                            if (!String.Equals(item.Label, label, StringComparison.Ordinal))
                                throw new InvalidOperationException("ItemLabel BATCH berbeda untuk IDItem " + itemId + " pada InspectionID " + id);
                            item.Order = Math.Min(item.Order, Order(result));
                        }
                    }
                if (items.Count == 0)
                    throw new InvalidOperationException("Checklist hasil BATCH kosong untuk InspectionID " + id);
                blocks.Add(id, new BatchBlock
                {
                    Items = items.Values.OrderBy(i => i.Order).ThenBy(i => i.Id, comparer).ToList(),
                    PointValues = orderedValues
                });
            }
            return blocks;
        }

        // Nilai kunci sheet dibuat stabil untuk tanggal/waktu dan NULL.
        // Case-insensitive, tidak membuat query SQL dari teks GroupingBy.
        private static string GroupValue(DataRow row, string field)
        {
            object raw = row[field];
            if (raw == null || raw == DBNull.Value) return String.Empty;
            if (raw is DateTime)
            {
                DateTime dt = (DateTime)raw;
                if (field.Equals("InspectionDate", StringComparison.OrdinalIgnoreCase) ||
                    field.Equals("OperationalDate", StringComparison.OrdinalIgnoreCase))
                    return dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                return dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            }
            if (raw is TimeSpan)
                return ((TimeSpan)raw).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
            return Convert.ToString(raw, CultureInfo.InvariantCulture).Trim();
        }

        // Display only: preserve the original TenantID and lookup one set of IDs
        // within the already validated company/location. Never query per row.
        private const string TenantDisplayColumn = "ReportTenantDisplayName";

        private static void PopulateTenantDisplayNames(DataTable headers,
            string companyId, string locationId)
        {
            var comparer = StringComparer.OrdinalIgnoreCase;
            var ids = headers.AsEnumerable()
                .Select(h => GroupValue(h, "TenantID"))
                .Where(id => id.Length > 0).Distinct(comparer).ToList();
            if (headers.Columns.Contains(TenantDisplayColumn))
                throw new InvalidOperationException("Dataset header sudah memiliki kolom internal " + TenantDisplayColumn + ".");
            headers.Columns.Add(TenantDisplayColumn, typeof(string));
            if (ids.Count == 0) return;

            var names = new Dictionary<string, string>(comparer);
            var conflicts = new HashSet<string>(comparer);
            const int batchSize = 1000; // below SQL Server's 2100-parameter limit
            using (var br = new Report())
            {
                for (int start = 0; start < ids.Count; start += batchSize)
                {
                    using (SqlCommand cmd = new SqlCommand())
                    {
                        cmd.Connection = br._mainConnection;
                        cmd.CommandType = CommandType.Text;
                        cmd.CommandTimeout = 120;
                        cmd.Parameters.Add("@CompanyID", SqlDbType.NVarChar, 100).Value = companyId;
                        cmd.Parameters.Add("@LocationID", SqlDbType.NVarChar, 100).Value = locationId;
                        var parameters = new List<string>();
                        int end = start + Math.Min(batchSize, ids.Count - start);
                        for (int i = start; i < end; i++)
                        {
                            string key = "@Tenant" + (i - start).ToString(CultureInfo.InvariantCulture);
                            parameters.Add(key);
                            cmd.Parameters.Add(key, SqlDbType.NVarChar, ids[i].Length).Value = ids[i];
                        }
                        cmd.CommandText = "SELECT TenantID, TenantName FROM dbo.thd_M_GeneralInformation " +
                            "WHERE CompanyID = @CompanyID AND LocationID = @LocationID " +
                            "AND TenantID IN (" + String.Join(",", parameters.ToArray()) + ")";
                        DataTable tenants = new DataTable();
                        using (SqlDataAdapter da = new SqlDataAdapter(cmd)) da.Fill(tenants);
                        foreach (DataRow tenant in tenants.Rows)
                        {
                            string id = GetValue(tenant, "TenantID").Trim();
                            string name = GetValue(tenant, "TenantName").Trim();
                            if (id.Length == 0 || name.Length == 0 || conflicts.Contains(id)) continue;
                            string previous;
                            if (!names.TryGetValue(id, out previous))
                                names.Add(id, name);
                            else if (!String.Equals(previous, name, StringComparison.Ordinal))
                            {
                                // Conflicting master names: fall back to ID, never pick arbitrarily.
                                names.Remove(id);
                                conflicts.Add(id);
                            }
                        }
                    }
                }
            }
            foreach (string id in conflicts)
                System.Diagnostics.Trace.TraceWarning("Inspection report: TenantName master tidak konsisten untuk TenantID " + id);
            foreach (DataRow header in headers.Rows)
            {
                string id = GroupValue(header, "TenantID");
                string name;
                header[TenantDisplayColumn] = names.TryGetValue(id, out name) ? name : id;
            }
        }

        // V8.23: alias hanya untuk label Excel; field/kunci GroupingBy tetap asli.
        private static string DisplayGroupFieldName(string field)
        {
            if (field.Equals("InspectionTypeCode", StringComparison.OrdinalIgnoreCase) ||
                field.Equals("InspectionTypeName", StringComparison.OrdinalIgnoreCase))
                return "Inspection Type";
            if (field.Equals("InspectionTypeDetailCode", StringComparison.OrdinalIgnoreCase) ||
                field.Equals("InspectionTypeDetailName", StringComparison.OrdinalIgnoreCase))
                return "Inspection Type Detail";
            if (field.Equals("TenantID", StringComparison.OrdinalIgnoreCase))
                return "Tenant";
            return field;
        }

        private static string BuildSheetLabel(List<DataRow> rows,
            List<string> groupingFields, string reportTitle)
        {
            if (groupingFields.Count == 0) return reportTitle;
            string scheduleField = groupingFields.FirstOrDefault(f =>
                f.Equals("ScheduledTime", StringComparison.OrdinalIgnoreCase));
            if (scheduleField == null)
                return String.Join(" - ", groupingFields.Select(f =>
                    DisplayGroupLabel(rows, f)).ToArray());

            // Excel membatasi nama tab 31 karakter dan melarang titik dua.
            // Letakkan tanggal dan jam di depan agar NewSheetName memotong nama
            // master, bukan jadwal. Grouping tanpa ScheduledTime tetap seperti V8.22.
            string dateField = groupingFields.FirstOrDefault(f =>
                f.Equals("InspectionDate", StringComparison.OrdinalIgnoreCase) ||
                f.Equals("OperationalDate", StringComparison.OrdinalIgnoreCase));
            var parts = new List<string>();
            if (dateField != null) parts.Add(DisplayGroupLabel(rows, dateField));
            parts.Add(SheetScheduleLabel(rows[0], scheduleField));
            parts.AddRange(groupingFields.Where(f =>
                !String.Equals(f, dateField, StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(f, scheduleField, StringComparison.OrdinalIgnoreCase))
                .Select(f => DisplayGroupLabel(rows, f)));
            return String.Join(" ", parts.ToArray());
        }

        private static string SheetScheduleLabel(DataRow row, string field)
        {
            object raw = row[field];
            if (raw == null || raw == DBNull.Value) return "(Kosong)";
            TimeSpan time;
            if (raw is DateTime)
                time = ((DateTime)raw).TimeOfDay;
            else if (raw is TimeSpan)
                time = (TimeSpan)raw;
            else if (!TimeSpan.TryParse(GroupValue(row, field),
                CultureInfo.InvariantCulture, out time))
                return DisplayGroupValue(row, field).Replace(':', '.');
            if (time < TimeSpan.Zero || time >= TimeSpan.FromDays(1))
                return DisplayGroupValue(row, field).Replace(':', '.');
            return time.ToString(time.Seconds == 0 && time.Milliseconds == 0
                ? @"hh\.mm" : @"hh\.mm\.ss", CultureInfo.InvariantCulture);
        }

        private static string DisplayGroupLabel(List<DataRow> rows, string field)
        {
            bool isType = field.Equals("InspectionTypeCode", StringComparison.OrdinalIgnoreCase) ||
                field.Equals("InspectionTypeName", StringComparison.OrdinalIgnoreCase);
            bool isDetail = field.Equals("InspectionTypeDetailCode", StringComparison.OrdinalIgnoreCase) ||
                field.Equals("InspectionTypeDetailName", StringComparison.OrdinalIgnoreCase);
            if (!isType && !isDetail)
                return DisplayGroupValue(rows[0], field);

            // Name-based GroupingBy lama dapat memuat beberapa kode dalam satu grup.
            // Tampilkan seluruh nama berbeda tanpa mengubah keanggotaan grup.
            var names = rows.Select(h => isType
                ? GetValue(h, "MasterInspectionTypeName").Trim() : UnitName(h))
                .Where(n => !String.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            return names.Length == 0 ? "(Kosong)" : String.Join(" / ", names);
        }

        private static string DisplayGroupValue(DataRow row, string field)
        {
            if (field.Equals("TenantID", StringComparison.OrdinalIgnoreCase) &&
                row.Table.Columns.Contains(TenantDisplayColumn))
            {
                string tenantName = GetValue(row, TenantDisplayColumn).Trim();
                if (tenantName.Length > 0) return tenantName;
            }
            string value = field.Equals("InspectionDate", StringComparison.OrdinalIgnoreCase)
                ? DateOf(row)
                : field.Equals("OperationalDate", StringComparison.OrdinalIgnoreCase)
                    ? ((DateTime)row["OperationalDate"]).ToString("dd-MM-yyyy",
                        CultureInfo.InvariantCulture)
                    : GroupValue(row, field);
            return value.Length == 0 ? "(Kosong)" : value;
        }

        // Length prefix menghindari bentrok ketika nilai mengandung separator.
        private static string EncodeGroupValue(string value)
        {
            return value.Length.ToString(CultureInfo.InvariantCulture) + ":" + value;
        }

        private static void RequireColumns(DataTable table, IEnumerable<string> names, string part)
        {
            foreach (string name in names)
                if (!table.Columns.Contains(name))
                    throw new InvalidOperationException("Dataset " + part +
                        " tidak memiliki kolom '" + name + "'.");
        }

        // Saat beberapa template/version digabung dalam satu sheet, IDItem yang
        // sama dapat mempunyai ItemLabel berbeda. Keduanya harus tetap muncul
        // sebagai item terpisah, supaya tidak menghilangkan hasil historis.
        private static string ItemKey(DataRow r)
        {
            return GetValue(r, "IDItem").Trim() + "\u001f" + GetValue(r, "ItemLabel").Trim();
        }

        // Mode NONE tetap TANPA header Section/SubSection pada Excel.
        // Hanya URUTAN item yang sekarang mengacu pada master:
        // Section.DisplayOrder -> SubSection.DisplayOrder -> Item.DisplayOrder.
        // Snapshot ItemLabel/Value dan cara grouping worksheet tidak berubah.
        private static List<ItemDef> CollectItemsLegacy(List<DataRow> headers,
            Dictionary<string, List<DataRow>> lookup, DataTable masterItems)
        {
            Dictionary<string, ItemDef> byKey = new Dictionary<string, ItemDef>(
                StringComparer.OrdinalIgnoreCase);

            // Cari metadata master berdasarkan IDVersion + IDItem, bukan ItemLabel.
            Dictionary<string, DataRow> masterIndex = new Dictionary<string, DataRow>(
                StringComparer.OrdinalIgnoreCase);
            foreach (DataRow m in masterItems.Rows)
            {
                string key = MasterItemKey(GetValue(m, "IDVersion").Trim(),
                    GetValue(m, "IDItem").Trim());
                if (!masterIndex.ContainsKey(key)) masterIndex.Add(key, m);
            }
            // Simpan pasangan master untuk tiap key hasil; tidak mengubah ItemDef
            // karena metadata hierarchy pada mode NONE tidak dipakai renderer.
            Dictionary<string, DataRow> sortMaster = new Dictionary<string, DataRow>(
                StringComparer.OrdinalIgnoreCase);

            foreach (DataRow h in headers)
            {
                List<DataRow> details;
                if (!lookup.TryGetValue(GetValue(h, "InspectionID"), out details)) continue;
                string version = GetValue(h, "IDVersion").Trim();
                foreach (DataRow r in details)
                {
                    if (String.IsNullOrWhiteSpace(GetValue(r, "IDItem"))) continue;
                    string key = ItemKey(r);
                    if (byKey.ContainsKey(key)) continue;

                    byKey.Add(key, new ItemDef
                    {
                        Id = key,
                        Label = GetValue(r, "ItemLabel"), // snapshot transaksi dipertahankan
                        Order = Order(r)
                    });
                    DataRow master;
                    if (masterIndex.TryGetValue(MasterItemKey(version,
                        GetValue(r, "IDItem").Trim()), out master))
                        sortMaster.Add(key, master);
                }
            }
            // Master template hanya menambah item yang belum ada pada hasil aktual.
            var existingIds = new HashSet<string>(byKey.Keys.Select(k =>
                k.Split('\u001f')[0]), StringComparer.OrdinalIgnoreCase);
            var selectedVersions = new HashSet<string>(headers.Select(h =>
                GetValue(h, "IDVersion").Trim()), StringComparer.OrdinalIgnoreCase);
            foreach (DataRow r in masterItems.Rows)
            {
                if (!selectedVersions.Contains(GetValue(r, "IDVersion").Trim())) continue;
                string id = GetValue(r, "IDItem").Trim();
                if (id.Length == 0 || existingIds.Contains(id)) continue;
                string label = GetValue(r, "ItemLabel").Trim();
                string key = id + "\u001f" + label;
                if (!byKey.ContainsKey(key))
                {
                    byKey.Add(key, new ItemDef { Id = key, Label = label, Order = Order(r) });
                    sortMaster.Add(key, r);
                }
                existingIds.Add(id);
            }

            // DisplayOrder digunakan sebagai kunci SORT, bukan dicetak di Excel.
            // IDSection/IDSubSection/IDItem menjadi pengurut stabil jika terjadi nilai seri.
            // Item tanpa SubSection ditempatkan setelah blok SubSection dalam Section sama.
            return byKey.Values.Select(i =>
            {
                DataRow m;
                sortMaster.TryGetValue(i.Id, out m);
                int itemOrder = m == null ? i.Order : IntOrder(m, "DisplayOrder");
                if (itemOrder == Int32.MaxValue) itemOrder = i.Order;
                return new
                {
                    Item = i,
                    SectionOrder = m == null ? Int32.MaxValue : IntOrder(m, "SectionDisplayOrder"),
                    SectionKey = m == null ? String.Empty : GetValue(m, "IDSection").Trim(),
                    SubSectionOrder = m == null ? Int32.MaxValue : IntOrder(m, "SubSectionDisplayOrder"),
                    SubSectionKey = m == null ? String.Empty : GetValue(m, "IDSubSection").Trim(),
                    ItemOrder = itemOrder
                };
            })
            .OrderBy(x => x.SectionOrder)
            .ThenBy(x => x.SectionKey, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.SubSectionOrder)
            .ThenBy(x => x.SubSectionKey, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.ItemOrder)
            .ThenBy(x => x.Item.Id, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Item).ToList();
        }


        // Metadata master diikat ke pasangan IDVersion + IDItem, bukan teks ItemLabel,
        // agar item dengan nama sama tidak tertukar antar versi checklist.
        private static string MasterItemKey(string version, string itemId)
        {
            return version + "\u001f" + itemId;
        }

        private static ItemDef NewItemDefinition(string key, string label, int order,
            DataRow master, string mode)
        {
            ItemDef item = new ItemDef { Id = key, Label = label, Order = order };
            if (mode == "NONE") return item;
            if (master == null)
                throw new InvalidOperationException(
                    "Master checklist IDItem untuk header bertingkat tidak ditemukan: " + key);
            item.SectionKey = GetValue(master, "IDSection").Trim();
            item.SectionName = GetValue(master, "SectionName").Trim();
            item.SectionOrder = IntOrder(master, "SectionDisplayOrder");
            item.SubSectionKey = GetValue(master, "IDSubSection").Trim();
            if (item.SubSectionKey == "0") item.SubSectionKey = String.Empty;
            item.SubSectionName = GetValue(master, "SubSectionName").Trim();
            item.SubSectionOrder = IntOrder(master, "SubSectionDisplayOrder");
            item.ItemType = GetValue(master, "ItemType").Trim();
            item.OptionList = GetValue(master, "OptionList").Trim();
            item.Unit = GetValue(master, "Unit").Trim();
            if (item.SectionKey.Length == 0 || item.SectionName.Length == 0)
                throw new InvalidOperationException(
                    "IDSection/SectionName tidak lengkap untuk IDItem " + GetValue(master, "IDItem"));
            if (mode == "AUTO" && item.SubSectionKey.Length > 0 && item.SubSectionName.Length == 0)
                throw new InvalidOperationException(
                    "IDSubSection ada, tetapi master SubSection tidak ditemukan untuk IDItem " +
                    GetValue(master, "IDItem"));
            // SECTION memaksa header hanya dua tingkat, meski master mempunyai SubSection.
            if (mode == "SECTION")
            {
                item.SubSectionKey = String.Empty;
                item.SubSectionName = String.Empty;
            }
            return item;
        }

        private static int IntOrder(DataRow row, string column)
        {
            int num;
            return Int32.TryParse(GetValue(row, column), out num) ? num : Int32.MaxValue;
        }

        private static bool SameHierarchy(ItemDef x, ItemDef y)
        {
            return String.Equals(x.SectionKey, y.SectionKey, StringComparison.OrdinalIgnoreCase) &&
                   String.Equals(x.SubSectionKey, y.SubSectionKey, StringComparison.OrdinalIgnoreCase);
        }

        private static List<ItemDef> CollectItems(List<DataRow> headers,
            Dictionary<string, List<DataRow>> lookup, DataTable masterItems,
            string headerMode)
        {
            if (headerMode == "NONE")
                return CollectItemsLegacy(headers, lookup, masterItems);

            Dictionary<string, DataRow> masterIndex = new Dictionary<string, DataRow>(
                StringComparer.OrdinalIgnoreCase);
            foreach (DataRow m in masterItems.Rows)
            {
                string masterKey = MasterItemKey(GetValue(m, "IDVersion").Trim(),
                    GetValue(m, "IDItem").Trim());
                if (masterIndex.ContainsKey(masterKey))
                    throw new InvalidOperationException("Master checklist ganda untuk versi/item " + masterKey);
                masterIndex.Add(masterKey, m);
            }

            Dictionary<string, ItemDef> byKey = new Dictionary<string, ItemDef>(
                StringComparer.OrdinalIgnoreCase);
            foreach (DataRow h in headers)
            {
                List<DataRow> details;
                if (!lookup.TryGetValue(GetValue(h, "InspectionID"), out details)) continue;
                string version = GetValue(h, "IDVersion").Trim();
                foreach (DataRow r in details)
                {
                    string id = GetValue(r, "IDItem").Trim();
                    if (id.Length == 0) continue;
                    string key = ItemKey(r);
                    DataRow m;
                    masterIndex.TryGetValue(MasterItemKey(version, id), out m);
                    // Pada header bertingkat, posisi item harus mengikuti urutan
                    // master checklist. DisplayOrder pada transaksi hanya snapshot
                    // dan tidak boleh mengacak posisi SubSection di antara item lain.
                    ItemDef candidate = NewItemDefinition(key, GetValue(r, "ItemLabel"),
                        m == null ? Order(r) : Order(m), m, headerMode);
                    ItemDef existing;
                    if (!byKey.TryGetValue(key, out existing)) byKey.Add(key, candidate);
                    else if (headerMode != "NONE" && !SameHierarchy(existing, candidate))
                        throw new InvalidOperationException(
                            "Item checklist berpindah Section/SubSection antar versi: " + id +
                            ". Perlu aturan mapping historis sebelum diekspor bersamaan.");
                    else if (headerMode != "NONE" &&
                        (!String.Equals(existing.ItemType, candidate.ItemType,
                            StringComparison.OrdinalIgnoreCase) ||
                         !String.Equals(existing.OptionList, candidate.OptionList,
                            StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException(
                            "ItemType/OptionList IDItem " + id +
                            " berbeda antar versi. Jangan menggabungkan pilihan historis tanpa mapping.");
                }
            }

            // Pertahankan perilaku lama: snapshot ItemLabel Result diprioritaskan.
            // Master hanya menambah item yang belum punya hasil untuk IDItem tersebut.
            HashSet<string> existingIds = new HashSet<string>(byKey.Keys.Select(k =>
                k.Split('\u001f')[0]), StringComparer.OrdinalIgnoreCase);
            HashSet<string> selectedVersions = new HashSet<string>(headers.Select(h =>
                GetValue(h, "IDVersion").Trim()), StringComparer.OrdinalIgnoreCase);
            foreach (DataRow m in masterItems.Rows)
            {
                if (!selectedVersions.Contains(GetValue(m, "IDVersion").Trim())) continue;
                string id = GetValue(m, "IDItem").Trim();
                if (id.Length == 0 || existingIds.Contains(id)) continue;
                string label = GetValue(m, "ItemLabel").Trim();
                string key = id + "\u001f" + label;
                if (!byKey.ContainsKey(key))
                    byKey.Add(key, NewItemDefinition(key, label, Order(m), m, headerMode));
                existingIds.Add(id);
            }
            // Urutan gabungan Section -> blok SubSection / item langsung.
            // Blok SubSection mengikuti SubSection.DisplayOrder lebih dahulu.
            // Item.DisplayOrder menentukan urutan item DI DALAM SubSection.
            // Tanpa SubSection, item menggunakan Item.DisplayOrder sendiri.
            // Item langsung (tanpa SubSection) adalah blok tunggal dan bisa
            // berada sebelum, di antara, atau setelah blok SubSection.
            // Item di dalam satu SubSection tetap bersebelahan untuk merge Excel.
            // Urutan tie bersifat deterministik: blok SubSection lebih dahulu,
            // lalu SubSectionDisplayOrder dan key. DisplayOrder yang bentrok
            // tidak dapat menunjukkan urutan asli secara pasti.
            var orderedBlocks = byKey.Values
                .GroupBy(i => i.SectionKey + "\u001f" +
                    (headerMode == "AUTO" && !String.IsNullOrEmpty(i.SubSectionKey)
                        ? "S:" + i.SubSectionKey
                        : "I:" + i.Id), StringComparer.OrdinalIgnoreCase)
                .Select(g => new
                {
                    SectionOrder = g.First().SectionOrder,
                    SectionKey = g.First().SectionKey,
                    FirstItemOrder = g.Min(i => i.Order),
                    HasSubSection = headerMode == "AUTO" &&
                        !String.IsNullOrEmpty(g.First().SubSectionKey),
                    SubSectionOrder = g.Min(i => i.SubSectionOrder),
                    BlockKey = g.Key,
                    Items = g.OrderBy(i => i.Order).ThenBy(i => i.Id,
                        StringComparer.OrdinalIgnoreCase).ToList()
                })
                .OrderBy(g => g.SectionOrder)
                .ThenBy(g => g.SectionKey, StringComparer.OrdinalIgnoreCase)
                // SubSection.DisplayOrder adalah urutan GROUP, sedangkan
                // Item.DisplayOrder merupakan urutan ITEM di dalam group.
                // Jika SubSectionOrder kosong, fallback ke item pertama.
                // Item langsung dibanding memakai Item.DisplayOrder.
                .ThenBy(g => g.HasSubSection && g.SubSectionOrder != Int32.MaxValue
                    ? g.SubSectionOrder : g.FirstItemOrder)
                .ThenBy(g => g.HasSubSection ? 0 : 1)
                .ThenBy(g => g.FirstItemOrder)
                .ThenBy(g => g.BlockKey, StringComparer.OrdinalIgnoreCase);

            return orderedBlocks.SelectMany(g => g.Items).ToList();
        }

        // Satu blok T = satu header transaksi. Item master dibaca sesuai IDVersion
        // transaksi tersebut dan hasil ItemLabel aktual tetap diprioritaskan.
        public static List<ItemDef> ItemsForInspection(DataRow header,
            Dictionary<string, List<DataRow>> lookup, DataTable masterItems,
            string headerMode)
        {
            if (header == null) throw new ArgumentNullException("header");
            if (masterItems == null) throw new ArgumentNullException("masterItems");
            return CollectItems(new List<DataRow> { header }, lookup, masterItems,
                headerMode);
        }

        public static Dictionary<string, DataRow> ValuesFor(DataRow header,
            Dictionary<string, List<DataRow>> lookup)
        {
            Dictionary<string, DataRow> values = new Dictionary<string, DataRow>(
                StringComparer.OrdinalIgnoreCase);
            List<DataRow> details;
            if (!lookup.TryGetValue(GetValue(header, "InspectionID"), out details)) return values;
            foreach (DataRow r in details)
            {
                if (String.IsNullOrWhiteSpace(GetValue(r, "IDItem"))) continue;
                string key = ItemKey(r);
                if (values.ContainsKey(key))
                    throw new InvalidOperationException("Duplicate item " + GetValue(r, "IDItem") +
                        " pada InspectionID " + GetValue(header, "InspectionID"));
                values.Add(key, r);
            }
            return values;
        }

        // V8.14 -- hanya digunakan oleh H + NONE dengan beberapa IDVersion dalam worksheet.
        // IDItem asli tidak diubah. Alias menunjuk key asli milik kolom wakil, bukan ID master baru.
        private static string HorizontalNoneSignature(DataRow m)
        {
            string section = GetValue(m, "SectionName").Trim();
            string subId = GetValue(m, "IDSubSection").Trim();
            bool hasSub = subId.Length > 0 && subId != "0";
            string sub = GetValue(m, "SubSectionName").Trim();
            string label = GetValue(m, "ItemLabel").Trim();
            string type = GetValue(m, "ItemType").Trim().ToUpperInvariant();
            if (section.Length == 0 || label.Length == 0 || type.Length == 0 ||
                (hasSub && sub.Length == 0) || (!hasSub && sub.Length > 0)) return null;

            string options = GetValue(m, "OptionList").Trim();
            if (type == "OPTION" && options.Length == 0)
            {
                // OptionList kosong menggunakan StatusOption dari VERSION yang bersangkutan.
                options = GetValue(m, "VersionStatusOption").Trim();
                if (options.Length == 0) return null; // definisi pilihan tidak diketahui
            }
            options = String.Join(";", options.Split(';').Select(s => s.Trim())
                .Where(s => s.Length > 0).ToArray());
            if (type == "OPTION" && options.Length == 0) return null;
            return String.Join("|", new string[] { section, hasSub ? "1" : "0", sub,
                label, type, GetValue(m, "Unit").Trim(), options }
                .Select(EncodeGroupValue).ToArray());
        }

        private static Dictionary<string, string> BuildHorizontalNoneAliases(
            List<DataRow> headers, Dictionary<string, List<DataRow>> lookup,
            DataTable masterItems, List<ItemDef> orderedItems)
        {
            RequireColumns(masterItems, new string[] { "VersionStatusOption" },
                "master item (pasang stored procedure V8.14)");
            StringComparer comparer = StringComparer.OrdinalIgnoreCase;
            var aliases = new Dictionary<string, string>(comparer);
            var versions = new HashSet<string>(headers.Select(h =>
                GetValue(h, "IDVersion").Trim()), comparer);
            var master = masterItems.AsEnumerable().Where(m => versions.Contains(
                GetValue(m, "IDVersion").Trim())).ToList();
            var masterById = master.GroupBy(m => GetValue(m, "IDItem").Trim(), comparer)
                .ToDictionary(g => g.Key, g => g.ToList(), comparer);
            var itemsByKey = orderedItems.ToDictionary(i => i.Id, i => i, comparer);
            var position = orderedItems.Select((item, index) => new { item.Id, Index = index })
                .ToDictionary(x => x.Id, x => x.Index, comparer);

            // Snapshot harus cocok dengan versi, ID, label dan tipe master.
            // Item historis yang master-nya berubah/hilang tetap memakai kolom aslinya.
            var unsafeKeys = new HashSet<string>(comparer);
            var actualKeysByHeader = new List<HashSet<string>>();
            foreach (DataRow h in headers)
            {
                var actual = ValuesFor(h, lookup); // validasi duplikat lama tetap berlaku
                actualKeysByHeader.Add(new HashSet<string>(actual.Keys, comparer));
                string version = GetValue(h, "IDVersion").Trim();
                foreach (var pair in actual)
                {
                    DataRow result = pair.Value;
                    List<DataRow> matches;
                    if (!masterById.TryGetValue(GetValue(result, "IDItem").Trim(), out matches) ||
                        matches.Count != 1 ||
                        !comparer.Equals(GetValue(matches[0], "IDVersion").Trim(), version) ||
                        !comparer.Equals(ItemKey(matches[0]), pair.Key) ||
                        !result.Table.Columns.Contains("ItemType") ||
                        !comparer.Equals(GetValue(matches[0], "ItemType").Trim(),
                            GetValue(result, "ItemType").Trim()))
                        unsafeKeys.Add(pair.Key);
                }
            }

            var definitions = master.Select(m => new
            {
                Row = m,
                Signature = HorizontalNoneSignature(m),
                Version = GetValue(m, "IDVersion").Trim(),
                Key = ItemKey(m),
                Id = GetValue(m, "IDItem").Trim()
            }).Where(x => x.Signature != null);
            foreach (var same in definitions.GroupBy(x => x.Signature, comparer))
            {
                var candidates = same.ToList();
                // Nama sama dalam SATU versi bisa merupakan dua pemeriksaan berbeda.
                // Jangan gabungkan grup ambigu, termasuk item master yang belum punya hasil.
                if (candidates.Count < 2 || candidates.GroupBy(x => x.Version, comparer)
                    .Any(g => g.Count() != 1)) continue;
                if (candidates.Any(x => x.Id.Length == 0 || masterById[x.Id].Count != 1 ||
                    !itemsByKey.ContainsKey(x.Key) || unsafeKeys.Contains(x.Key))) continue;
                var keys = new HashSet<string>(candidates.Select(x => x.Key), comparer);
                if (actualKeysByHeader.Any(actual => actual.Count(k => keys.Contains(k)) > 1))
                    continue; // jangan menimpa hasil satu transaksi

                var sorted = candidates.OrderBy(x => position[x.Key]).ToList();
                string representative = sorted[0].Key;
                foreach (var x in sorted.Skip(1)) aliases.Add(x.Key, representative);
            }
            return aliases;
        }

        // Lookup hanya untuk renderer H. Nilai DataRow asli tetap dipakai, termasuk blank dan 0.
        public static Dictionary<string, DataRow> ValuesForHorizontalNone(DataRow header,
            Dictionary<string, List<DataRow>> lookup, Dictionary<string, string> aliases)
        {
            var original = ValuesFor(header, lookup);
            if (aliases == null || aliases.Count == 0) return original;
            var mapped = new Dictionary<string, DataRow>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in original)
            {
                string target;
                if (!aliases.TryGetValue(pair.Key, out target)) target = pair.Key;
                if (mapped.ContainsKey(target))
                    throw new InvalidOperationException("H/NONE: hasil checklist ambigu pada InspectionID " +
                        GetValue(header, "InspectionID") + ": " + GetValue(pair.Value, "ItemLabel"));
                mapped.Add(target, pair.Value);
            }
            return mapped;
        }

        public static string Notes(DataRow h, Dictionary<string, List<DataRow>> lookup)
        {
            List<string> remarks = new List<string>();
            if (!String.IsNullOrWhiteSpace(GetValue(h, "Summary"))) remarks.Add(GetValue(h, "Summary"));
            if (!String.IsNullOrWhiteSpace(GetValue(h, "FollowUpRemark")))
                remarks.Add("Follow-up: " + GetValue(h, "FollowUpRemark"));
            List<DataRow> details;
            if (lookup.TryGetValue(GetValue(h, "InspectionID"), out details))
                foreach (DataRow r in details)
                {
                    string note = String.Join(" / ", new string[] { GetValue(r, "Remark1"), GetValue(r, "Remark2") }
                        .Where(x => !String.IsNullOrWhiteSpace(x)).ToArray());
                    if (!String.IsNullOrWhiteSpace(note))
                        remarks.Add(GetValue(r, "ItemLabel") + ": " + note);
                }
            return String.Join(" | ", remarks.ToArray());
        }

        public static string UnitName(DataRow h)
        {
            // Master detail sudah dicocokkan dengan TypeCode, DetailCode dan
            // Company/Location login di SP. Bila tidak unik/kosong, gunakan kode
            // (jangan menebak nama dari baris master lain atau scope lain).
            string name = GetValue(h, "MasterInspectionTypeDetailName").Trim();
            return String.IsNullOrWhiteSpace(name) ? GetValue(h, "InspectionTypeDetailCode").Trim() : name;
        }

        // Gabungan tanggal sebenarnya + jam terjadwal. Tidak memakai jam string
        // untuk pengurutan karena 02:00 harus berada SETELAH 23:00 lintas hari.
        public static DateTime InspectionTimestamp(DataRow row)
        {
            if (row == null) throw new ArgumentNullException("row");
            object dateRaw = row["InspectionDate"];
            DateTime date;
            if (dateRaw is DateTime)
                date = (DateTime)dateRaw;
            else if (!DateTime.TryParse(GetValue(row, "InspectionDate"),
                CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
                throw new InvalidOperationException("InspectionDate tidak valid untuk TIME_MATRIX.");

            object timeRaw = row["ScheduledTime"];
            TimeSpan time;
            if (timeRaw is TimeSpan)
                time = (TimeSpan)timeRaw;
            else if (timeRaw is DateTime)
                time = ((DateTime)timeRaw).TimeOfDay;
            else if (!TimeSpan.TryParse(GetValue(row, "ScheduledTime"),
                CultureInfo.InvariantCulture, out time))
                throw new InvalidOperationException("ScheduledTime tidak valid untuk TIME_MATRIX.");
            if (time < TimeSpan.Zero || time >= TimeSpan.FromDays(1))
                throw new InvalidOperationException("ScheduledTime di luar rentang 00:00-23:59.");
            return date.Date.Add(time);
        }

        public static string DateKey(DataRow row)
        {
            object v = row["InspectionDate"];
            return v is DateTime ? ((DateTime)v).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                                 : GetValue(row, "InspectionDate");
        }
        public static string DateOf(DataRow row)
        {
            object v = row["InspectionDate"];
            return v is DateTime ? ((DateTime)v).ToString("dd-MM-yyyy", CultureInfo.InvariantCulture)
                                 : GetValue(row, "InspectionDate");
        }
        public static string TimeOf(DataRow row)
        {
            object v = row["ScheduledTime"];
            if (v == null || v == DBNull.Value) return String.Empty;
            if (v is TimeSpan) return ((TimeSpan)v).ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            if (v is DateTime) return ((DateTime)v).ToString("HH:mm", CultureInfo.InvariantCulture);
            TimeSpan ts;
            return TimeSpan.TryParse(GetValue(row, "ScheduledTime"), out ts)
                ? ts.ToString(@"hh\:mm", CultureInfo.InvariantCulture)
                : GetValue(row, "ScheduledTime");
        }
        public static string GetValue(DataRow row, string column)
        {
            object v = row[column];
            return v == null || v == DBNull.Value ? String.Empty
                : Convert.ToString(v, CultureInfo.InvariantCulture);
        }
        private static int Order(DataRow row)
        {
            int num;
            return Int32.TryParse(GetValue(row, "DisplayOrder"), out num) ? num : Int32.MaxValue;
        }
        #endregion
    }
}