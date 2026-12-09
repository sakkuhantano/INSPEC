
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Web;
using System.Web.Script.Serialization;
using System.Web.UI;
using WAL;

namespace INSPEC.Secure
{
    public partial class T_ParkingInspection : WAL.PB, WAL.I_ToolBar_2
    {
        private const string _MenuID = "20024";
        private const string DateFormat = "yyyy-MM-dd";

        private string _initialJson = "{}";

        public string InitialJson
        {
            get { return _initialJson; }
        }

        public string SelectedDateIso
        {
            get
            {
                return (ViewState["ParkingDate"] as string)
                    ?? DateTime.Today.ToString(
                        DateFormat,
                        CultureInfo.InvariantCulture);
            }
        }

        public string SelectedShiftCode
        {
            get { return (ViewState["ParkingShift"] as string) ?? "SHIFT1"; }
        }

        private static string ValidateShift(string shift)
        {
            if (shift != "SHIFT1" && shift != "SHIFT2")
                throw new InvalidOperationException("Pilihan shift tidak valid.");
            return shift;
        }

        private string CompanyID
        {
            get { return Master.Mn_CompanyID; }
        }

        private string LocationID
        {
            get { return Master.Mn_LocationID; }
        }

        // =========================================================
        // TOOLBAR
        // =========================================================

        public void Toolbar_Click(
            object sender,
            ToolBarEventArgs_2 e)
        {
            if (e.ToolbarItem == ToolbarItem_2.Refresh)
            {
                BindPage();
            }
        }

        private void InitToolbar()
        {
            Master.TB_VisibleToolbar(false);

            Master.TB_VisibleButton(
                ToolbarItem_2.Refresh,
                false);
        }

        // =========================================================
        // PAGE LIFECYCLE
        // =========================================================

        protected override void OnInit(EventArgs e)
        {
            if (Context.User != null &&
                Context.User.Identity != null &&
                Context.User.Identity.IsAuthenticated)
            {
                ViewStateUserKey = Context.User.Identity.Name;
            }

            base.OnInit(e);
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            Page.Form.Enctype = "multipart/form-data";
            if (!String.IsNullOrEmpty(Request.QueryString["inspecPhoto"]))
            {
                ServePhotoPreview();
                return;
            }
            InitToolbar();

            DebugParkingScope("Page_Load");

            if (!IsPostBack)
            {
                string dateParameter = Request.QueryString["date"];
                if (!String.IsNullOrWhiteSpace(dateParameter))
                {
                    DateTime requestedDate;
                    if (!DateTime.TryParseExact(dateParameter, DateFormat,
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out requestedDate))
                        throw new HttpException(400, "Parameter tanggal inspeksi tidak valid.");
                    if (requestedDate.Date > DateTime.Today)
                        throw new HttpException(400, "Tanggal inspeksi tidak boleh melebihi hari ini.");
                    ViewState["ParkingDate"] = requestedDate.ToString(DateFormat,
                        CultureInfo.InvariantCulture);
                }
                LoadMenuTitle();
                BindPage();
            }
        }

        private void LoadMenuTitle()
        {
            using (WAL.BR.SysWebMenu sw =
                new WAL.BR.SysWebMenu())
            {
                sw.AppID = WAL.PB.AppID;
                sw.MenuID = _MenuID;

                DataTable menu = sw.SelectOneByMenuID();

                if (menu.Rows.Count == 0)
                {
                    throw new InvalidOperationException(
                        "Menu Parking Inspection tidak ditemukan. " +
                        "Periksa MenuID: " + _MenuID);
                }

                Master.Mn_lit_Title =
                    WAL.PB.AppID + " -> " +
                    sw.Description;
            }
        }

        // =========================================================
        // DATE
        // =========================================================

        private static DateTime ParseDate(string value)
        {
            return DateTime.ParseExact(
                value,
                DateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None);
        }

        protected void btnParkingLoad_Click(
            object sender,
            EventArgs e)
        {
            DateTime inspectionDate;
            string postedShift = ValidateShift(hfParkingShift.Value);

            if (!DateTime.TryParseExact(
                hfParkingDate.Value,
                DateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out inspectionDate))
            {
                Alert("Tanggal inspeksi tidak valid.");
                BindPage();
                return;
            }

            if (inspectionDate.Date > DateTime.Today)
            {
                Alert(
                    "Tanggal inspeksi tidak boleh " +
                    "melebihi hari ini.");

                BindPage();
                return;
            }

            ViewState["ParkingDate"] =
                inspectionDate.ToString(
                    DateFormat,
                    CultureInfo.InvariantCulture);

            ViewState["ParkingShift"] = postedShift;
            ViewState["ParkingCompassReady"] = true;
            BindPage();
        }

        // =========================================================
        // JSON HELPERS
        // =========================================================

        private static List<Dictionary<string, object>> Rows(
            DataTable table)
        {
            var result =
                new List<Dictionary<string, object>>();

            foreach (DataRow row in table.Rows)
            {
                var item =
                    new Dictionary<string, object>();

                foreach (DataColumn column in table.Columns)
                {
                    object value = row[column];

                    item[column.ColumnName] =
                        value == DBNull.Value
                            ? null
                            : value;
                }

                result.Add(item);
            }

            return result;
        }

        private static string Json(object value)
        {
            var serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 5000000;

            return serializer.Serialize(value)
                .Replace("<", "\\u003c")
                .Replace(">", "\\u003e")
                .Replace("&", "\\u0026");
        }

        private void Alert(string message)
        {
            ClientScript.RegisterStartupScript(
                GetType(),
                "parkingAlert",
                "alert(" + Json(message) + ");",
                true);
        }

        // =========================================================
        // LOAD PARKING INSPECTION
        // =========================================================


        // R2D-03: preview by photo ID + shift/date. WAL user authorization is
        // checked against the photo's actual company/location inside BRC.
        private void ServePhotoPreview()
        {
            long photoID;
            DateTime photoDate;
            string userID = Convert.ToString(Master.Mn_UserID).Trim();
            if (String.IsNullOrWhiteSpace(userID))
                throw new HttpException(403, "Sesi WAL tidak valid.");
            if (!Int64.TryParse(Request.QueryString["inspecPhoto"], out photoID) || photoID <= 0 ||
                !DateTime.TryParseExact(Request.QueryString["photoDate"], DateFormat,
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out photoDate))
                throw new HttpException(400, "Parameter preview tidak valid.");
            string requestedShift = Request.QueryString["photoShift"];
            if (requestedShift != "SHIFT1" && requestedShift != "SHIFT2")
                throw new HttpException(400, "Shift preview tidak valid.");
            try
            {
                string mime;
                byte[] bytes;
                using (var service = new INSPEC.BRC.T_ParkingShiftPhotos())
                    bytes = service.ReadForUser(PB.Path_WebFolder1, userID,
                        photoDate, requestedShift, photoID, out mime);
                Response.Clear();
                Response.ContentType = mime;
                Response.AddHeader("X-Content-Type-Options", "nosniff");
                Response.Cache.SetCacheability(HttpCacheability.NoCache);
                Response.Cache.SetNoStore();
                Response.BinaryWrite(bytes);
                Context.ApplicationInstance.CompleteRequest();
            }
            catch (System.IO.FileNotFoundException)
            { throw new HttpException(404, "Foto tidak ditemukan."); }
            catch (UnauthorizedAccessException)
            { throw new HttpException(403, "Akses foto ditolak."); }
        }

        private void BindPage()
        {
            try
            {
                string companyID = CompanyID;
                string locationID = LocationID;

                System.Diagnostics.Debug.WriteLine(
                    "[PARKING] CompanyID=[" + companyID +
                    "] LocationID=[" + locationID + "]");

                // Jangan hardcode CompanyID atau LocationID.
                // Keduanya tetap mengikuti konteks perusahaan/lokasi.
                if (String.IsNullOrWhiteSpace(companyID) ||
                    String.IsNullOrWhiteSpace(locationID))
                {
                    var emptyPayload = new Dictionary<string, object>();

                    emptyPayload["template"] = new object[0];
                    emptyPayload["items"] = new object[0];
                    emptyPayload["maps"] = new object[0];
                    emptyPayload["slots"] = new object[0];
                    emptyPayload["shapes"] = new object[0];
                    emptyPayload["scopePending"] = true;
                    emptyPayload["loadError"] = false;

                    _initialJson = Json(emptyPayload);

                    System.Diagnostics.Trace.TraceWarning(
                        "[PARKING] CompanyID/LocationID belum tersedia.");

                    return;
                }

                DateTime inspectionDate = ParseDate(SelectedDateIso);

                DataSet data;

                using (var br = new INSPEC.BRC.T_ParkingInspection())
                {
                    data = br.Get(
                        companyID,
                        locationID,
                        inspectionDate,
                        SelectedShiftCode);
                }

                if (data == null)
                {
                    throw new InvalidOperationException(
                        "Stored procedure tidak mengembalikan DataSet.");
                }

                // Mendukung:
                // 3 result set: Maps, Slots, Shapes
                // 5 result set: PIP Template, PIP Items, Maps, Slots, Shapes

                int mapIndex;
                int slotIndex;
                int shapeIndex;

                if (data.Tables.Count == 3)
                {
                    mapIndex = 0;
                    slotIndex = 1;
                    shapeIndex = 2;
                }
                else if (data.Tables.Count == 5)
                {
                    mapIndex = 2;
                    slotIndex = 3;
                    shapeIndex = 4;
                }
                else
                {
                    throw new InvalidOperationException(
                        "Format result set tidak sesuai. " +
                        "Ditemukan " + data.Tables.Count +
                        " result set. Diperlukan 3 atau 5.");
                }

                // Validasi struktur result set.
                if (!data.Tables[mapIndex].Columns.Contains("MapID") ||
                    !data.Tables[mapIndex].Columns.Contains("FloorCode"))
                {
                    throw new InvalidOperationException(
                        "Result set Parking Map tidak valid.");
                }

                if (!data.Tables[slotIndex].Columns.Contains("SlotID") ||
                    !data.Tables[slotIndex].Columns.Contains("MapID"))
                {
                    throw new InvalidOperationException(
                        "Result set Parking Slot tidak valid.");
                }

                if (!data.Tables[shapeIndex].Columns.Contains("MapID") ||
                    !data.Tables[shapeIndex].Columns.Contains("SlotID"))
                {
                    throw new InvalidOperationException(
                        "Result set Parking Shape tidak valid.");
                }

                // Checklist tetap khusus Parking Inspection.
                // Tidak mengambil definisi checklist dari tabel PIP.

                var checklist = new[]
        {
            new
            {
                Code = "NoPolisi",
                Label = "No Polisi",
                Type = "TEXT",
                Required = true,
                Options = new string[0]
            },
            new
            {
                Code = "Jenis",
                Label = "Jenis",
                Type = "TEXT",
                Required = true,
                Options = new string[0]
            },
            new
            {
                Code = "Pintu",
                Label = "Pintu",
                Type = "OPTION",
                Required = false,
                Options = new[] { "Terkunci", "Tidak terkunci" }
            },
            new
            {
                Code = "Body",
                Label = "Body",
                Type = "OPTION",
                Required = false,
                Options = new[] { "Bagus", "Baret" }
            },
            new
            {
                Code = "Roda",
                Label = "Roda",
                Type = "OPTION",
                Required = false,
                Options = new[] { "Bagus", "Kempes" }
            }
        };

                var payload = new Dictionary<string, object>();

                payload["template"] = new object[0];
                payload["items"] = checklist;
                var parkingMaps = Rows(data.Tables[mapIndex]);

                foreach (Dictionary<string, object> parkingMap in parkingMaps)
                {
                    string imagePath = Convert.ToString(parkingMap["ImagePath"]);

                    parkingMap["ImagePath"] = GetParkingImageUrl(imagePath);
                }

                payload["maps"] = parkingMaps;
                payload["slots"] = Rows(data.Tables[slotIndex]);
                payload["shapes"] = Rows(data.Tables[shapeIndex]);
                // R2D-03: exact InspectionID photo retrieval; no legacy date-only list.
                // Photos are scoped by the exact shift's InspectionID + SlotID.
                using (var service = new INSPEC.BRC.T_ParkingShiftPhotos())
                    payload["inspectionPhotos"] = service.ListForShift(
                        companyID, locationID, inspectionDate, SelectedShiftCode);
                payload["photoBridgePending"] = false;
                using (var approvalBR = new INSPEC.BRC.T_ParkingInspection())
                {
                    DataSet flow = approvalBR.GetShiftOverview(companyID, locationID, inspectionDate);
                    if (flow.Tables.Count != 3)
                        throw new DataException("Format result set approval R2D-02 tidak sesuai.");
                    payload["floorWorkflow"] = Rows(flow.Tables[0]);
                    payload["approvalHistory"] = Rows(flow.Tables[1]);
                    payload["dailyWorkflow"] = flow.Tables[2].Rows.Count == 0 ? "NOT CREATED" :
                        Convert.ToString(flow.Tables[2].Rows[0]["WorkflowStatus"]);
                    payload["approvalRowVer"] = flow.Tables[2].Rows.Count == 0 ? null :
                        Convert.ToBase64String((byte[])flow.Tables[2].Rows[0]["RowVer"]);
                    string actor = Convert.ToString(Master.Mn_UserID).Trim();
                    payload["approvalCanChecked"] = approvalBR.CanApprove(companyID, locationID, actor, "CHECKED");
                    payload["approvalCanVerified"] = approvalBR.CanApprove(companyID, locationID, actor, "VERIFIED");
                    payload["approvalCanAcknowledged"] = approvalBR.CanApprove(companyID, locationID, actor, "ACKNOWLEDGED");
                }
                payload["shiftCode"] = SelectedShiftCode;
                if (ViewState["ParkingCompassReady"] != null)
                {
                    using (var compass = new INSPEC.BRC.ParkingCompassConfig())
                        payload["compass"] = new JavaScriptSerializer().DeserializeObject(
                            compass.GetJson(companyID, locationID));
                }
                payload["scopePending"] = false;
                payload["loadError"] = false;

                _initialJson = Json(payload);

                System.Diagnostics.Debug.WriteLine(
                    "[PARKING] BindPage SUCCESS" +
                    " | Maps=" + data.Tables[mapIndex].Rows.Count +
                    " | Slots=" + data.Tables[slotIndex].Rows.Count +
                    " | Shapes=" + data.Tables[shapeIndex].Rows.Count +
                    " | Checklist=" + checklist.Length);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "[PARKING] BindPage gagal: " + ex.ToString());

                var errorPayload = new Dictionary<string, object>();

                errorPayload["template"] = new object[0];
                errorPayload["items"] = new object[0];
                errorPayload["maps"] = new object[0];
                errorPayload["slots"] = new object[0];
                errorPayload["shapes"] = new object[0];

                errorPayload["scopePending"] = false;
                errorPayload["loadError"] = true;
                errorPayload["errorMessage"] = ex.Message;

                _initialJson = Json(errorPayload);

                Alert("Load Parking Inspection gagal: " + ex.Message);
            }
        }


        private string GetParkingImageUrl(string imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath))
                return string.Empty;

            string relativePath = imagePath.Replace("\\", "/").Trim();

            if (relativePath.StartsWith("http://",
                    StringComparison.OrdinalIgnoreCase) ||
                relativePath.StartsWith("https://",
                    StringComparison.OrdinalIgnoreCase))
            {
                return relativePath;
            }

            int imagesIndex = relativePath.IndexOf(
                "/Images/",
                StringComparison.OrdinalIgnoreCase);

            if (imagesIndex >= 0)
            {
                relativePath = relativePath.Substring(
                    imagesIndex + "/Images/".Length);
            }

            relativePath = relativePath.TrimStart('/');

            if (relativePath.StartsWith("WebFolder/",
                    StringComparison.OrdinalIgnoreCase))
            {
                relativePath = relativePath.Substring("WebFolder/".Length);
            }

            if (relativePath.StartsWith("Images/",
                    StringComparison.OrdinalIgnoreCase))
            {
                relativePath = relativePath.Substring("Images/".Length);
            }

            return "/WebFolder/Images/" + relativePath;
        }



        // R2D-04: choose the exact action at the server, then let SQL enforce role/order.
        protected void btnParkingApprove_Click(object sender, EventArgs e)
        {
            string parkingEmailError = null;
            try
            {
                if (hfParkingDate.Value != SelectedDateIso || hfParkingShift.Value != SelectedShiftCode)
                    throw new InvalidOperationException("Tanggal atau shift berubah. Load Date / Shift kembali.");
                string actor = Convert.ToString(Master.Mn_UserID).Trim();
                if (String.IsNullOrWhiteSpace(actor) || actor.Length > 50 ||
                    String.IsNullOrWhiteSpace(CompanyID) || String.IsNullOrWhiteSpace(LocationID))
                    throw new UnauthorizedAccessException("User WAL atau scope tidak valid.");
                DateTime date = ParseDate(SelectedDateIso);
                string action = hfParkingApprovalAction.Value;
                int mapID;
                if (action != "CHECKED" && action != "VERIFIED" && action != "ACKNOWLEDGED")
                    throw new InvalidOperationException("Aksi approval tidak dikenal.");

                using (var br = new INSPEC.BRC.T_ParkingInspection())
                {
                    // A rejected role may not create a daily header as a side effect.
                    if (!br.CanApprove(CompanyID, LocationID, actor, action))
                        throw new UnauthorizedAccessException("Akun WAL tidak memiliki role approval ini.");
                    DataSet flow = br.GetShiftOverview(CompanyID, LocationID, date);
                    if (flow.Tables.Count != 3) throw new DataException("Overview approval tidak lengkap.");
                    if (flow.Tables[2].Rows.Count > 0 &&
                        Convert.ToString(flow.Tables[2].Rows[0]["WorkflowStatus"]) != "DRAFT")
                        throw new InvalidOperationException("Tanggal ini sudah terkunci/final.");
                    if (flow.Tables[0].AsEnumerable().Any(r => r.IsNull("ShiftCode")))
                        throw new InvalidOperationException("Tanggal legacy tidak boleh memakai approval dua shift.");

                    if (action == "CHECKED")
                    {
                        if (!Int32.TryParse(hfParkingApprovalMapID.Value, out mapID) || mapID <= 0)
                            throw new InvalidOperationException("MapID CHECKED tidak valid.");
                        bool active = false;
                        using (var verify = new INSPEC.BRC.T_ParkingInspection())
                        {
                            // Floor belongs to current maps and must have DRAFT header.
                            DataSet floorData = verify.Get(CompanyID, LocationID, date, SelectedShiftCode);
                            int mi = floorData.Tables.Count == 5 ? 2 : 0;
                            foreach (DataRow row in floorData.Tables[mi].Rows)
                                if (Convert.ToInt32(row["MapID"]) == mapID) active = true;
                        }
                        if (!active)
                            throw new InvalidOperationException("Lantai aktif tidak ditemukan dalam scope.");
                        DataRow existingFloor = flow.Tables[0].AsEnumerable().FirstOrDefault(r =>
                            Convert.ToInt32(r["MapID"]) == mapID &&
                            Convert.ToString(r["ShiftCode"]) == SelectedShiftCode);
                        if (existingFloor != null &&
                            Convert.ToString(existingFloor["WorkflowStatus"]) != "DRAFT")
                            throw new InvalidOperationException("Lantai ini sudah CHECKED atau terkunci.");
                        bool confirmEmpty = hfParkingConfirmNoVehicles.Value == "1";
                        // An absent header must only be initialized for an explicitly empty floor.
                        // SQL rechecks WAL access, scope, emptiness and locking under day applock.
                        if (existingFloor == null && !confirmEmpty)
                            throw new InvalidOperationException(
                                "Lantai belum dibuat. Konfirmasi bahwa lantai ini tidak memiliki kendaraan.");
                        br.EnsureDailyDraft(CompanyID, LocationID, date, actor);
                        if (existingFloor == null)
                            br.EnsureEmptyFloorDraft(CompanyID, LocationID, date,
                                mapID, SelectedShiftCode, actor, confirmEmpty);
                        br.CheckFloor(CompanyID, LocationID, date, mapID,
                            SelectedShiftCode, actor, confirmEmpty);
                    }
                    else if (action == "VERIFIED")
                    {
                        br.VerifyShift(
                            CompanyID,
                            LocationID,
                            date,
                            SelectedShiftCode,
                            actor);

                        try
                        {
                            using (var email =
                                new INSPEC.BRC.ParkingApprovalEmailDispatcher())
                            {
                                email.QueueAndDispatchCommitted(
                                    CompanyID,
                                    LocationID,
                                    date,
                                    SelectedShiftCode,
                                    actor,
                                    System.Configuration.ConfigurationManager
                                        .AppSettings["INSPECParkingBaseUrl"],
                                    WAL.PB.Path_WebFolder1,
                                    System.Configuration.ConfigurationManager
                                        .AppSettings["INSPECLightingImagePhysicalRoot"]);
                            }
                        }
                        catch (Exception emailError)
                        {
                            parkingEmailError = emailError.Message;
                            System.Diagnostics.Trace.TraceError(
                                "[INSPEC PARKING EMAIL] " +
                                "VERIFIED committed but email failed. " +
                                "Date=" + date.ToString("yyyy-MM-dd") +
                                "; Shift=" + SelectedShiftCode +
                                "; Error=" + emailError.ToString());

                            // Approval sudah committed, sehingga jangan throw ulang.
                            // Perlu ditampilkan melalui mekanisme notifikasi terpisah
                            // agar pengguna tahu email membutuhkan penanganan.
                        }
                    }
                    else
                    {
                        if (flow.Tables[2].Rows.Count != 1)
                            throw new InvalidOperationException("Header harian belum ada.");
                        byte[] posted;
                        try { posted = Convert.FromBase64String(hfParkingApprovalRowVer.Value); }
                        catch (FormatException) { throw new InvalidOperationException("RowVer tidak valid."); }
                        byte[] current = (byte[])flow.Tables[2].Rows[0]["RowVer"];
                        if (posted.Length != 8 || !posted.SequenceEqual(current))
                            throw new InvalidOperationException("Status berubah. Load Date kembali.");
                        br.AcknowledgeDay(CompanyID, LocationID, date, actor, posted);
                    }
                }
                BindPage();
                if (!String.IsNullOrWhiteSpace(parkingEmailError))
                    Alert("Approval " + action + " berhasil, tetapi email gagal: " + parkingEmailError);
                else
                    Alert(action == "CHECKED" ? "Submit berhasil." : "Approval " + action + " berhasil.");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("[PARKING R2D04 APPROVAL] " + ex);
                BindPage();
                Alert("Approval Parking gagal: " + ex.Message);
            }
        }

        protected void btnParkingExcel_Click(object sender, EventArgs e)
        {
            byte[] excel;
            DateTime date;
            try
            {
                if (hfParkingDate.Value != SelectedDateIso)
                    throw new InvalidOperationException("Tanggal berubah. Klik Load Date / Shift dahulu.");
                string actor = Convert.ToString(Master.Mn_UserID).Trim();
                if (String.IsNullOrWhiteSpace(actor) || actor.Length > 50 ||
                    String.IsNullOrWhiteSpace(CompanyID) || String.IsNullOrWhiteSpace(LocationID))
                    throw new UnauthorizedAccessException("User WAL atau scope tidak valid.");
                using (var br = new INSPEC.BRC.T_ParkingInspection())
                    if (!br.CanApprove(CompanyID, LocationID, actor, "VERIFIED") &&
                        !br.CanApprove(CompanyID, LocationID, actor, "ACKNOWLEDGED"))
                        throw new UnauthorizedAccessException("Hanya Supervisor dan Acknowledger 1 yang dapat mengunduh Excel.");
                date = ParseDate(SelectedDateIso);
                excel = INSPEC.BRC.ParkingTwoShiftReportService.BuildVerifiedDayExcel(
                    CompanyID, LocationID, date, WAL.PB.Path_WebFolder1,
                    System.Configuration.ConfigurationManager.AppSettings["INSPECLightingImagePhysicalRoot"]);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("[PARKING EXCEL] " + ex);
                BindPage();
                Alert("Generate Excel Parking gagal: " + ex.Message);
                return;
            }

            Response.Clear();
            Response.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            Response.AddHeader("Content-Disposition", "attachment; filename=ParkingInspection_" +
                date.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "_SHIFT1_SHIFT2.xlsx");
            Response.AddHeader("Content-Length", excel.Length.ToString(CultureInfo.InvariantCulture));
            Response.Cache.SetCacheability(HttpCacheability.NoCache);
            Response.Cache.SetNoStore();
            Response.BinaryWrite(excel);
            Response.Flush();
            Response.SuppressContent = true;
            Context.ApplicationInstance.CompleteRequest();
        }

        // =========================================================
        // SAVE MODEL
        // =========================================================

        private class Entry
        {
            public int MapID { get; set; }

            public int SlotID { get; set; }

            public string NoPolisi { get; set; }

            public string Jenis { get; set; }

            public string Pintu { get; set; }

            public string Body { get; set; }

            public string Roda { get; set; }

            public string Notes { get; set; }
        }

        // =========================================================
        // SAVE PARKING INSPECTION
        // =========================================================

        protected void btnParkingSave_Click(object sender, EventArgs e)
        {
            try
            {
                // Date+shift are both server-side ViewState; reject stale/forged posts.
                if (hfParkingDate.Value != SelectedDateIso ||
                    hfParkingShift.Value != SelectedShiftCode)
                    throw new InvalidOperationException("Tanggal/shift berubah. Klik Load Date / Shift.");
                string company = CompanyID, location = LocationID;
                string actor = Convert.ToString(Master.Mn_UserID).Trim();
                if (String.IsNullOrWhiteSpace(company) || String.IsNullOrWhiteSpace(location) ||
                    String.IsNullOrWhiteSpace(actor))
                    throw new UnauthorizedAccessException("Konteks WAL tidak valid.");
                DateTime date = ParseDate(SelectedDateIso);
                if (date > DateTime.Today)
                    throw new InvalidOperationException("Tanggal inspeksi tidak boleh di masa depan.");
                var serializer = new JavaScriptSerializer { MaxJsonLength = 5000000 };
                Entry item = serializer.Deserialize<Entry>(hfParkingPayload.Value);
                if (item == null || item.MapID <= 0 || item.SlotID <= 0)
                    throw new InvalidOperationException("MapID/SlotID tidak valid.");
                string plate = (item.NoPolisi ?? "").Trim().ToUpperInvariant();
                string jenis = (item.Jenis ?? "").Trim().ToUpperInvariant();
                string notes = (item.Notes ?? "").Trim();
                if (plate.Length < 1 || plate.Length > 40 || jenis.Length < 1 || jenis.Length > 100 ||
                    notes.Length > 2000)
                    throw new InvalidOperationException("No Polisi/Jenis/Catatan tidak sesuai batas panjang.");
                if (String.IsNullOrWhiteSpace(item.Pintu) || String.IsNullOrWhiteSpace(item.Body) ||
                    String.IsNullOrWhiteSpace(item.Roda))
                    throw new InvalidOperationException("Pintu/Body/Roda wajib diisi.");
                ValidateOption("Pintu", item.Pintu, "Terkunci", "Tidak terkunci");
                ValidateOption("Body", item.Body, "Bagus", "Baret");
                ValidateOption("Roda", item.Roda, "Bagus", "Kempes");

                // Fully validate uploaded image bytes BEFORE Save (avoid invalid file
                // creating a header/detail). File+SQL cannot be atomic; recover below.
                INSPEC.BRC.T_ParkingShiftPhotos.PreparedPhoto overview = null, damage = null;
                if (fuParkingPhoto.HasFile)
                    overview = INSPEC.BRC.T_ParkingShiftPhotos.Prepare("OVERVIEW", fuParkingPhoto.PostedFile);
                if (fuParkingDamagePhoto.HasFile)
                    damage = INSPEC.BRC.T_ParkingShiftPhotos.Prepare("DAMAGE", fuParkingDamagePhoto.PostedFile);
                bool damageRequired = item.Body == "Baret" || item.Roda == "Kempes";
                int existingID;
                bool existingDamage = false;
                using (var service = new INSPEC.BRC.T_ParkingShiftPhotos())
                {
                    existingID = service.FindSlotInspectionID(company, location, date,
                        SelectedShiftCode, item.MapID, item.SlotID);
                    if (existingID > 0)
                    {
                        existingDamage = service.HasEvidence(company, location, existingID, item.SlotID, "DAMAGE");
                    }
                }
                if (damageRequired && !existingDamage && damage == null)
                    throw new InvalidOperationException("Foto DAMAGE diperlukan untuk Baret/Kempes.");

                int inspectionID;
                using (var br = new INSPEC.BRC.T_ParkingInspection())
                    inspectionID = br.Save(company, location, item.MapID, date, item.SlotID,
                        plate, jenis, item.Pintu, item.Body, item.Roda, notes, actor, SelectedShiftCode);
                try
                {
                    using (var service = new INSPEC.BRC.T_ParkingShiftPhotos())
                    {
                        if (overview != null)
                            service.Commit(PB.Path_WebFolder1, company, location, date,
                                SelectedShiftCode, inspectionID, item.MapID, item.SlotID, overview, actor);
                        if (damage != null)
                            service.Commit(PB.Path_WebFolder1, company, location, date,
                                SelectedShiftCode, inspectionID, item.MapID, item.SlotID, damage, actor);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceError("[PARKING R2D03] SQL detail committed; photo failure: " + ex);
                    throw new InvalidOperationException("Data kendaraan sudah tersimpan sebagai DRAFT; satu atau lebih foto gagal. " +
                        "Buka slot pada tanggal/shift yang sama lalu upload ulang foto yang belum muncul. " + ex.Message);
                }
                BindPage();
                Alert("Inspeksi berhasil disimpan.");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("[PARKING R2D03] Save failed: " + ex);
                BindPage();
                Alert("Save Parking gagal: " + ex.Message);
            }
        }

        private static void ValidatePendingPhoto(System.Web.UI.WebControls.FileUpload control,
                                                 string label)
        {
            if (!control.HasFile) return;
            var posted = control.PostedFile;
            if (posted == null || posted.ContentLength <= 0 || posted.ContentLength > 5242880)
                throw new InvalidOperationException(label + " harus berukuran 1 byte sampai 5 MB.");
            string extension = System.IO.Path.GetExtension(posted.FileName).ToLowerInvariant();
            if (extension != ".jpg" && extension != ".jpeg" && extension != ".png")
                throw new InvalidOperationException(label + " harus berformat JPG atau PNG.");
            // The BRC Upload() performs authoritative image-content validation.
        }

        // =========================================================
        // VALIDATION
        // =========================================================

        private static void ValidateOption(
            string fieldName,
            string value,
            string allowed1,
            string allowed2)
        {
            if (String.IsNullOrWhiteSpace(value))
            {
                return;
            }

            if (!String.Equals(
                    value,
                    allowed1,
                    StringComparison.Ordinal) &&
                !String.Equals(
                    value,
                    allowed2,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Nilai " + fieldName +
                    " tidak sesuai master checklist.");
            }
        }

        private void DebugParkingScope(string stage)
        {
            System.Diagnostics.Trace.WriteLine(
                "[PARKING][" + stage + "] " +
                "IsPostBack=" + IsPostBack +
                ", Master.CompanyID=[" +
                Convert.ToString(Master.Mn_CompanyID) + "]" +
                ", Master.LocationID=[" +
                Convert.ToString(Master.Mn_LocationID) + "]" +
                ", UserID=[" +
                Convert.ToString(Master.Mn_UserID) + "]"
            );
        }
    }
}
