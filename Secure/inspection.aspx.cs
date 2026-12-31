using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Configuration;
using System.Globalization;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Net.Mail;
using System.Text;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Web;
using System.Web.Services;
using Newtonsoft.Json.Linq;
using WAL;

namespace INSPEC.Secure
{
    public partial class inspection : System.Web.UI.Page
    {
        // Inspection entry scope is based on explicit section assignment and the employee's HRD home section.
        // ProfitCenterNo is a grouping key only; it must never expand an employee into sibling sections.
        public static string GetInspectionEmployeeSectionList(string employeeId)
        {
            employeeId = (employeeId ?? "").Trim();
            if (employeeId.Length == 0) return "";

            HttpContext context = HttpContext.Current;
            string cacheKey = "INSPEC.InspectionSectionList." + employeeId;
            if (context != null && context.Items.Contains(cacheKey))
                return Convert.ToString(context.Items[cacheKey]);

            HashSet<string> sections = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var br = new WAL.BR.CF())
            {
                DataTable admin = br.EQueryP(@"
SELECT TOP 1 1
FROM dbo.SysWebUser SU
JOIN dbo.SysWebUserUserGroup UG ON UG.UserID=SU.UserID
WHERE SU.EmployeeID=@EmployeeID
  AND SU.IsActive=1
  AND UG.UserGroupID='administrator'",
                    new SqlParameter[] { new SqlParameter("@EmployeeID", employeeId) });
                bool isAdministrator = admin != null && admin.Rows.Count > 0;

                if (isAdministrator)
                {
                    // Preserve the established broad scope for INSPEC administrators.
                    string administratorSections = GFC.GetEmployeeSection(employeeId);
                    foreach (string section in (administratorSections ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string value = section.Trim();
                        if (value.Length > 0) sections.Add(value);
                    }
                }
                else
                {
                    DataTable employee = br.EQueryP(@"
SELECT TOP 1
       ISNULL(E.SectionID,'') SectionID,
       ISNULL(E.ProfitCenterNo,'') ProfitCenterNo,
       ISNULL(I.SectionList,'') ExplicitSectionList
FROM dbo.M_HRD_Employee E
LEFT JOIN dbo.INSPEC_User I
       ON I.UserID=E.EmployeeID
      AND ISNULL(I.IsActive,0)=1
WHERE E.EmployeeID=@EmployeeID
  AND ISNULL(E.TerminationDate,'')=''",
                        new SqlParameter[] { new SqlParameter("@EmployeeID", employeeId) });

                    if (employee != null && employee.Rows.Count > 0)
                    {
                        string sectionId = Convert.ToString(employee.Rows[0]["SectionID"]).Trim();
                        if (sectionId.Length > 0) sections.Add(sectionId);

                        // Add only the exact ProfitCenterNo as an additional SectionID master scope.
                        // This is a direct UNION, not an expansion to sibling PIP_M_Section rows.
                        string profitCenterNo = Convert.ToString(employee.Rows[0]["ProfitCenterNo"]).Trim();
                        if (profitCenterNo.Length > 0) sections.Add(profitCenterNo);

                        // Only an explicit INSPEC_User.SectionList may add other assigned sections.
                        string explicitSections = Convert.ToString(employee.Rows[0]["ExplicitSectionList"]);
                        foreach (string assignedSection in (explicitSections ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            string value = assignedSection.Trim();
                            if (value.Length > 0) sections.Add(value);
                        }
                    }
                }
            }

            string result = String.Join(";", sections.ToArray());
            if (context != null) context.Items[cacheKey] = result;
            return result;
        }

        [WebMethod]
        public static object GetInspectionEntrySections(string employeeId, string companyId, string locationId)
        {
            employeeId = GFC.RequireMenuEmployee("20021");
            if (String.IsNullOrWhiteSpace(employeeId))
                throw new HttpException(403, "Inspection identity is required.");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            return new { success = true, section = GFC.GetEmployeeSection(employeeId), standardSection = GetInspectionEmployeeSectionList(employeeId) };
        }

        private static bool IsInspectionAdministrator(string employeeId)
        {
            if (String.IsNullOrWhiteSpace(employeeId)) return false;

            // A WebForms request can call this check from Page_Load, multiple WebMethods,
            // queue loaders and approval actions. Cache only for the lifetime of the
            // current request: this removes repeated DB round-trips without allowing a
            // role change to remain cached across requests.
            HttpContext context = HttpContext.Current;
            string cacheKey = "INSPEC.IsAdministrator." + employeeId.Trim();
            if (context != null && context.Items.Contains(cacheKey))
                return Convert.ToBoolean(context.Items[cacheKey]);

            bool isAdministrator;
            using (var br = new WAL.BR.CF())
            {
                DataTable admin = br.EQueryP(@"
SELECT TOP 1 1
FROM dbo.SysWebUser SU
JOIN dbo.SysWebUserUserGroup UG ON UG.UserID=SU.UserID
WHERE SU.EmployeeID=@UserID
  AND SU.IsActive=1
  AND UG.UserGroupID='administrator'",
                    new SqlParameter[] { new SqlParameter("@UserID", employeeId) });
                isAdministrator = admin != null && admin.Rows.Count > 0;
            }

            if (context != null)
                context.Items[cacheKey] = isAdministrator;
            return isAdministrator;
        }

        private const string InspectionSyncMaintenanceMessage =
            "INSPEC sedang dalam maintenance. Upload/sinkronisasi transaksi, approval/void inspeksi, dan pengiriman email approval sementara dinonaktifkan. Silakan coba kembali setelah maintenance selesai.";

        private static bool IsInspectionSyncUploadAllowed()
        {
            bool enabled = false;

            // This is a global maintenance switch. Do not apply the previous
            // 192.168.23.128 workstation exception here: all clients and direct
            // database procedures must observe the same COMVAL value.
            try
            {
                using (var br = new WAL.BR.CF())
                {
                    DataTable config = br.EQueryP(@"
SELECT TOP 1 LTRIM(RTRIM(ISNULL(Description,''))) Enabled
FROM dbo.SysWebCommonValue
WHERE AppID='INSPEC'
  AND CommonGroup='Scheduler'
  AND ID='INSPECTION_SYNC_UPLOAD_ENABLED'
  AND IsDelete=0");
                    if (config != null && config.Rows.Count > 0)
                        Boolean.TryParse(Convert.ToString(config.Rows[0]["Enabled"]), out enabled);
                }
            }
            catch (Exception ex)
            {
                // Fail closed if COMVAL cannot be read.
                System.Diagnostics.Trace.TraceError(
                    "Unable to read INSPEC inspection maintenance COMVAL: {0}", ex);
            }

            return enabled;
        }

        private static bool IsInspectionSyncUploadEnabled()
        {
            return IsInspectionSyncUploadAllowed();
        }

        private static object InspectionSyncMaintenanceResponse()
        {
            return new
            {
                success = false,
                maintenance = true,
                message = InspectionSyncMaintenanceMessage
            };
        }

        private static void RequireInspectionSyncUploadEnabled()
        {
            if (!IsInspectionSyncUploadAllowed())
                throw new HttpException(503, InspectionSyncMaintenanceMessage);
        }

        [WebMethod]
        public static object GetInspectionSyncUploadStatus()
        {
            bool enabled = IsInspectionSyncUploadEnabled();
            return new
            {
                enabled = enabled,
                message = enabled ? "" :
                    "Program sedang dalam maintenance. Upload pending sync sementara dinonaktifkan. Data tetap tersimpan di perangkat dan dapat disinkronkan kembali setelah maintenance selesai."
            };
        }

        [WebMethod]
        public static object LogInspectionSyncOwnershipDiagnostic(
            string clientEmployeeId,
            string companyId,
            string locationId,
            int mismatchCount,
            string recordsJson)
        {
            string userId = GFC.RequireMenuEmployee("20021");
            if (String.IsNullOrWhiteSpace(userId))
                return new { success = false, message = "Login employee is required." };

            try
            {
                if (mismatchCount <= 0)
                    return new { success = true, logged = false };

                if (String.IsNullOrWhiteSpace(recordsJson) || recordsJson.Length > 12000)
                    return new { success = false, message = "Invalid diagnostic payload." };

                JArray rows = JArray.Parse(recordsJson);
                HttpContext context = HttpContext.Current;
                if (context == null || context.Server == null)
                    return new { success = false, message = "Diagnostic context is unavailable." };

                string appDataPath = context.Server.MapPath("~/App_Data");
                if (String.IsNullOrWhiteSpace(appDataPath))
                    return new { success = false, message = "Diagnostic path is unavailable." };

                Directory.CreateDirectory(appDataPath);
                DateTime jakartaNow = TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.UtcNow,
                    TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"));

                var details = new StringBuilder();
                foreach (JObject row in rows.OfType<JObject>().Take(10))
                {
                    details.AppendFormat(
                        CultureInfo.InvariantCulture,
                        "LocalInspectionID={0}; OwnerEmployeeID={1}; OwnerValueType={2}; SectionID={3}; Status={4}; SyncStatus={5}",
                        Limit(TokenString(row, "LocalInspectionID"), 80),
                        Limit(TokenString(row, "OwnerEmployeeID"), 40),
                        Limit(TokenString(row, "OwnerValueType"), 20),
                        Limit(TokenString(row, "SectionID"), 20),
                        Limit(TokenString(row, "Status"), 20),
                        Limit(TokenString(row, "SyncStatus"), 20));
                    details.AppendLine();
                }

                string entry = String.Format(
                    CultureInfo.InvariantCulture,
                    "===== {0:yyyy-MM-dd HH:mm:ss.fff} WIB (Asia/Jakarta) ====={1}Stage: LOCAL_OWNERSHIP_CHECK{1}SessionEmployeeID: {2}{1}ClientLoginEmployeeID: {3}{1}CompanyID: {4}{1}LocationID: {5}{1}MismatchCount: {6}{1}SampleRecords (max 10):{1}{7}{1}",
                    jakartaNow,
                    Environment.NewLine,
                    Limit(userId, 40),
                    Limit(clientEmployeeId, 40),
                    Limit(companyId, 10),
                    Limit(locationId, 10),
                    Math.Max(0, mismatchCount),
                    details.ToString());

                string logPath = Path.Combine(appDataPath, "inspection-ownership.log");
                lock (typeof(inspection))
                {
                    File.AppendAllText(logPath, entry, Encoding.UTF8);
                }

                return new { success = true, logged = true };
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Unable to write inspection ownership diagnostic: {0}", ex);
                return new { success = false, message = "Unable to write diagnostic log." };
            }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            // Scheduled Chief email links are bearer-token actions and must work without an INSPEC browser session.
            string chiefAction = (Request.QueryString["chiefAction"] ?? String.Empty).Trim().ToLowerInvariant();
            string chiefToken = (Request.QueryString["token"] ?? String.Empty).Trim();
            if (chiefAction == "download")
            {
                DownloadScheduledChiefReports(chiefToken);
                return;
            }
            if (chiefAction == "failure-download")
            {
                DownloadScheduledChiefFailureReport(chiefToken);
                return;
            }
            if (chiefAction == "approve")
            {
                ApproveScheduledChiefBatch(chiefToken);
                return;
            }

            // Handle report downloads first. Download URLs use ?download=TOKEN.
            string downloadToken = (Request.QueryString["download"] ?? String.Empty).Trim();

            if (!String.IsNullOrWhiteSpace(downloadToken))
            {
                DownloadInspectionReport(downloadToken);
                return;
            }

            // Normal inspection entry / approval page.
            string mode = (Request.QueryString["type"] ?? String.Empty)
                .Trim()
                .ToLowerInvariant();
            // Legacy dashboard/menu shortcuts without a type are treated as field entry.
            // Approval remains explicit and continues through the separate authorization check.
            if (String.IsNullOrWhiteSpace(mode)) mode = "entry";

            if (mode == "entry")
                GFC.RequireMenuEmployee("20021");
            else if (mode == "approval")
            {
                string currentEmployee = GFC.CurrentEmployeeID();
                if (!IsInspectionAdministrator(currentEmployee))
                    GFC.RequireMenuEmployee("20022");
            }
            else
                throw new HttpException(400, "Invalid Inspection mode.");
        }

        [WebMethod]
        public static object SyncInspections(object inspections, string userId)
        {
            if (!IsInspectionSyncUploadEnabled())
                return InspectionSyncMaintenanceResponse();

            userId = GFC.RequireMenuEmployee("20021");
            var outcomes = new List<object>();
            if (String.IsNullOrWhiteSpace(userId))
                return new { success = false, message = "Login employee is required.", results = outcomes };

            JArray records;
            try
            {
                records = JArray.FromObject(inspections);
            }
            catch (Exception ex)
            {
                WriteInspectionSyncError("deserialize inspection sync request", "", userId, null, ex,
                    "", null, "NOT_STARTED");
                return new { success = false, message = ex.Message, results = outcomes };
            }

            foreach (JObject record in records.OfType<JObject>())
            {
                string clientId = TokenString(record, "ClientInspectionID");
                string syncStage = "validate request";
                string attemptedProcedureName = "";
                SqlParameter[] attemptedSyncParameters = null;
                string transactionStatus = "NOT_STARTED";
                try
                {
                    if (String.IsNullOrWhiteSpace(clientId))
                        throw new Exception("ClientInspectionID is required.");

                    string status = TokenString(record, "Status").ToUpperInvariant();
                    string inspectionAvailability = String.IsNullOrWhiteSpace(TokenString(record, "InspectionAvailability"))
                        ? "AVAILABLE" : TokenString(record, "InspectionAvailability").Trim().ToUpperInvariant();
                    string inspectionExceptionReason = Limit(TokenString(record, "InspectionExceptionReason"), 30).Trim().ToUpperInvariant();
                    bool isException = inspectionAvailability == "EXCEPTION";
                    if (inspectionAvailability != "AVAILABLE" && !isException)
                        throw new Exception("Inspection Availability tidak valid.");
                    if (isException && !new[] { "UNDER_REPAIR", "OUT_OF_SERVICE", "ACCESS_RESTRICTED", "OTHER" }
                        .Contains(inspectionExceptionReason, StringComparer.OrdinalIgnoreCase))
                        throw new Exception("Exception Reason wajib dipilih.");
                    if (isException && status == "DONE" && String.IsNullOrWhiteSpace(Limit(TokenString(record, "Summary"), 500).Trim()))
                        throw new Exception("Final Inspection Summary wajib diisi untuk transaksi Exception.");
                    if (!isException)
                    {
                        inspectionExceptionReason = "";
                    }
                    string submittedMode = TokenString(record, "InspectionMode").Trim().ToUpperInvariant();
                    string inspectionMode = submittedMode;
                    if (inspectionMode == "") inspectionMode = "STANDARD";
                    string scheduleSelectionMode = TokenString(record, "ScheduleSelectionMode").Trim().ToUpperInvariant();
                    if (scheduleSelectionMode == "") scheduleSelectionMode = "PARAM";
                    bool isLightningInspection = inspectionMode == "BATCH" && scheduleSelectionMode == "INSPECT";
                    bool isBatchInspection = inspectionMode == "BATCH";
                    string inspectionPointMode = TokenString(record, "InspectionPointMode").Trim().ToUpperInvariant();
                    bool isDynamicPoints = inspectionPointMode == "DYNAMIC";
                    if (inspectionMode != "STANDARD" && inspectionMode != "BATCH")
                        throw new Exception("InspectionMode must be STANDARD or BATCH.");
                    if (inspectionMode == "STANDARD" && inspectionPointMode != "")
                        throw new Exception("STANDARD inspection must not define InspectionPointMode.");
                    if (isBatchInspection && inspectionPointMode != "MAP" && inspectionPointMode != "DYNAMIC")
                        throw new Exception("BATCH inspection requires InspectionPointMode MAP or DYNAMIC.");
                    if (isDynamicPoints && (!isBatchInspection || scheduleSelectionMode != "PARAM"))
                        throw new Exception("Dynamic inspection points require BATCH / PARAM.");
                    if (status != "DONE")
                        throw new Exception("Only completed inspections (DONE) can be synced to SQL Server.");

                    GFC.RequireCompanyLocation(userId, TokenString(record, "CompanyID"), TokenString(record, "LocationID"));
                    string recordOwner = TokenString(record, "OwnerEmployeeID");
                    if (String.IsNullOrWhiteSpace(recordOwner) ||
                        !String.Equals(recordOwner, userId, StringComparison.OrdinalIgnoreCase))
                        throw new Exception("This offline inspection belongs to another employee. No data was uploaded.");

                    /* Reconcile an interrupted client confirmation before validating/re-uploading
                       checklist and photo payloads. A submitted, active, non-void server row with
                       the same ClientInspectionID is already the committed transaction. Returning
                       its identifiers as success lets the client persist SYNCED in IndexedDB. */
                    string recordCompanyId = Limit(TokenString(record, "CompanyID"), 10);
                    string recordLocationId = Limit(TokenString(record, "LocationID"), 3);
                    string recordSectionId = Limit(TokenString(record, "SectionID"), 10);
                    using (var reconcileBr = new WAL.BR.CF())
                    {
                        syncStage = "reconcile existing submitted inspection";
                        DataTable reconciledRows = reconcileBr.EQueryP(@"
SELECT TOP 1 InspectionID, InspectionNo, CompanyID, LocationID, SectionID,
       OwnerEmployeeID, Status, IsSubmitted, IsActive,
       ReasonVoid, ReasonVoid1, ReasonVoid2
FROM dbo.PIP_T_Inspection
WHERE ClientInspectionID=@ClientInspectionID",
                            new SqlParameter[] { new SqlParameter("@ClientInspectionID", Limit(clientId, 36)) });
                        if (reconciledRows == null)
                            throw new Exception("Could not verify the existing inspection synchronization state.");

                        if (reconciledRows.Rows.Count > 0)
                        {
                            DataRow serverRecord = reconciledRows.Rows[0];
                            bool sameOwner = String.Equals(Convert.ToString(serverRecord["OwnerEmployeeID"]),
                                userId, StringComparison.OrdinalIgnoreCase);
                            bool sameCompany = String.Equals(Convert.ToString(serverRecord["CompanyID"]),
                                recordCompanyId, StringComparison.OrdinalIgnoreCase);
                            bool sameLocation = String.Equals(Convert.ToString(serverRecord["LocationID"]),
                                recordLocationId, StringComparison.OrdinalIgnoreCase);
                            bool sameSection = String.Equals(Convert.ToString(serverRecord["SectionID"]),
                                recordSectionId, StringComparison.OrdinalIgnoreCase);
                            if (!sameOwner || !sameCompany || !sameLocation || !sameSection)
                                throw new HttpException(403, "The existing server inspection does not match this employee and company/location/section.");

                            bool serverIsActive = serverRecord["IsActive"] == DBNull.Value ||
                                Convert.ToBoolean(serverRecord["IsActive"]);
                            bool serverIsSubmitted = serverRecord["IsSubmitted"] != DBNull.Value &&
                                Convert.ToBoolean(serverRecord["IsSubmitted"]);
                            bool serverIsDone = String.Equals(Convert.ToString(serverRecord["Status"]),
                                "DONE", StringComparison.OrdinalIgnoreCase);
                            bool serverHasVoidReason =
                                !String.IsNullOrWhiteSpace(Convert.ToString(serverRecord["ReasonVoid"])) ||
                                !String.IsNullOrWhiteSpace(Convert.ToString(serverRecord["ReasonVoid1"])) ||
                                !String.IsNullOrWhiteSpace(Convert.ToString(serverRecord["ReasonVoid2"]));

                            if (serverIsActive && serverIsDone && serverIsSubmitted && !serverHasVoidReason)
                            {
                                outcomes.Add(new
                                {
                                    ClientInspectionID = clientId,
                                    success = true,
                                    InspectionID = Convert.ToInt64(serverRecord["InspectionID"]),
                                    InspectionNo = Convert.ToString(serverRecord["InspectionNo"]),
                                    message = ""
                                });
                                continue;
                            }
                        }
                    }

                    syncStage = "build checklist data";
                    // dbo.Type_N_Tbl_C13: C1=IDItem, C2=ItemLabel, C3=ItemType,
                    // C4=Value, C5=Remark1, C6=IsAnomali, C7=DisplayOrder, C8=Remark2; C9-C13 unused.
                    DataTable items = new DataTable();
                    for (int i = 1; i <= 13; i++)
                        items.Columns.Add("C" + i, typeof(string));

                    // dbo.Type_N_Tbl_C5: C1=IDItem, C2=IDRepeat, C3=Value, C4=ObjectIndex.
                    DataTable itemValues = new DataTable();
                    for (int i = 1; i <= 5; i++)
                        itemValues.Columns.Add("C" + i, typeof(string));

                    DataTable batchPoints = new DataTable();
                    for (int i = 1; i <= 13; i++)
                        batchPoints.Columns.Add("C" + i, typeof(string));
                    DataTable batchItems = new DataTable();
                    for (int i = 1; i <= 13; i++)
                        batchItems.Columns.Add("C" + i, typeof(string));
                    DataTable batchItemValues = new DataTable();
                    for (int i = 1; i <= 5; i++)
                        batchItemValues.Columns.Add("C" + i, typeof(string));
                    DataTable lightningSchedules = new DataTable();
                    for (int i = 1; i <= 13; i++)
                        lightningSchedules.Columns.Add("C" + i, typeof(string));
                    if (isLightningInspection)
                    {
                        JArray scheduleArray = record["Schedules"] as JArray ?? new JArray();
                        var uniqueSchedules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (JToken scheduleToken in scheduleArray)
                        {
                            string scheduleTime = (scheduleToken.Type == JTokenType.Object
                                ? TokenString((JObject)scheduleToken, "ScheduleTime")
                                : scheduleToken.ToString()).Trim();
                            if (scheduleTime.Length != 5 || !uniqueSchedules.Add(scheduleTime))
                                throw new Exception("LIGHTNING ScheduleTime is invalid or duplicated.");
                            DataRow scheduleRow = lightningSchedules.NewRow();
                            scheduleRow["C1"] = scheduleTime;
                            lightningSchedules.Rows.Add(scheduleRow);
                        }
                        if (lightningSchedules.Rows.Count == 0)
                            throw new Exception("LIGHTNING daily inspection must contain all configured ScheduleTime values.");
                    }

                    JArray itemArray = record["Items"] as JArray ?? new JArray();
                    int displayOrder = 0;
                    foreach (JObject item in itemArray.OfType<JObject>())
                    {
                        displayOrder++;
                        DataRow row = items.NewRow();
                        row["C1"] = TokenInt(item, "IDItem").ToString(CultureInfo.InvariantCulture);
                        row["C2"] = Limit(TokenString(item, "ItemLabel"), 500);
                        row["C3"] = Limit(TokenString(item, "Type"), 20);
                        row["C4"] = DbString(Limit(TokenString(item, "Value"), 1000));
                        row["C5"] = DbString(Limit((TokenString(item, "Remark1") == "" ? TokenString(item, "Remark") : TokenString(item, "Remark1")), 500));
                        row["C8"] = DbString(Limit(TokenString(item, "Remark2"), 500));
                        row["C6"] = TokenBool(item, "IsAnomali") ? "1" : "0";
                        row["C7"] = (item["DisplayOrder"] == null ? displayOrder : TokenInt(item, "DisplayOrder")).ToString(CultureInfo.InvariantCulture);
                        items.Rows.Add(row);

                        JObject values = item["Values"] as JObject;
                        if (values != null)
                        {
                            foreach (JProperty field in values.Properties())
                            {
                                DataRow valueRow = itemValues.NewRow();
                                valueRow["C1"] = TokenInt(item, "IDItem").ToString(CultureInfo.InvariantCulture);
                                valueRow["C2"] = Limit(field.Name, 100);
                                valueRow["C3"] = DbString(field.Value == null || field.Value.Type == JTokenType.Null ? "" : field.Value.ToString());
                                itemValues.Rows.Add(valueRow);
                            }
                        }
                        JArray repeatValues = item["RepeatValues"] as JArray;
                        if (repeatValues != null)
                        {
                            foreach (JObject repeatObject in repeatValues.OfType<JObject>())
                            {
                                int objectIndex = TokenInt(repeatObject, "ObjectIndex");
                                JObject repeatFields = repeatObject["Values"] as JObject;
                                if (repeatFields == null) continue;
                                foreach (JProperty field in repeatFields.Properties())
                                {
                                    DataRow valueRow = itemValues.NewRow();
                                    valueRow["C1"] = TokenInt(item, "IDItem").ToString(CultureInfo.InvariantCulture);
                                    valueRow["C2"] = Limit(field.Name, 100);
                                    valueRow["C3"] = DbString(field.Value == null || field.Value.Type == JTokenType.Null ? "" : field.Value.ToString());
                                    valueRow["C4"] = objectIndex.ToString(CultureInfo.InvariantCulture);
                                    itemValues.Rows.Add(valueRow);
                                }
                            }
                        }
                    }

                    if (isBatchInspection)
                    {
                        JArray pointArray = record["Points"] as JArray ?? new JArray();
                        if (pointArray.Count == 0)
                            throw new Exception("BATCH inspection must contain at least one Inspection Point.");

                        var clientPointIDs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        var masterPointIDs = new HashSet<long>();
                        var dynamicPointCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        var dynamicPointNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        var schedulePointIDs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        int dynamicPointSequence = 0;
                        foreach (JObject point in pointArray.OfType<JObject>())
                        {
                            string clientPointID = Limit(TokenString(point, "ClientPointID"), 36);
                            long masterPointID = TokenLong(point, "InspectionPointID");
                            string pointStatus = TokenString(point, "Status").ToUpperInvariant();
                            string pointScheduleTime = isLightningInspection ? TokenString(point, "ScheduleTime").Trim() : "";
                            string pointCode = Limit(TokenString(point, "PointCode").Trim(), 100);
                            string pointName = Limit(TokenString(point, "PointName").Trim(), 200);
                            if (isDynamicPoints)
                            {
                                dynamicPointSequence++;
                                if (pointCode == "")
                                    pointCode = "M" + dynamicPointSequence.ToString("000", CultureInfo.InvariantCulture);
                                if (pointName == "")
                                    pointName = TokenString(point, "Nopol").Trim();
                                if (pointName == "")
                                    throw new Exception("Nopol / PointName wajib diisi untuk setiap kendaraan Motor.");
                                pointName = pointName.ToUpperInvariant();
                                if (masterPointID > 0)
                                    throw new Exception("Dynamic Motor point must not reference a master InspectionPointID.");
                            }
                            else
                            {
                                if (masterPointID <= 0)
                                    throw new Exception("Master-map InspectionPointID is required.");
                                if (pointCode == "") pointCode = "P" + masterPointID.ToString(CultureInfo.InvariantCulture);
                                if (pointName == "") pointName = pointCode;
                            }
                            bool duplicatePoint = isDynamicPoints
                                ? (!dynamicPointCodes.Add(pointCode) || !dynamicPointNames.Add(pointName))
                                : (isLightningInspection
                                    ? !schedulePointIDs.Add(pointScheduleTime + "|" + masterPointID.ToString(CultureInfo.InvariantCulture))
                                    : !masterPointIDs.Add(masterPointID));
                            if (String.IsNullOrWhiteSpace(clientPointID) ||
                                !clientPointIDs.Add(clientPointID) || duplicatePoint)
                                throw new Exception("BATCH/LIGHTNING Inspection Point identity is invalid or duplicated.");
                            if (pointStatus != "DONE" && pointStatus != "ABNORMAL")
                                throw new Exception("Every selected BATCH Inspection Point must be DONE or ABNORMAL.");

                            DataRow pointRow = batchPoints.NewRow();
                            pointRow["C1"] = clientPointID;
                            pointRow["C2"] = !isDynamicPoints ? masterPointID.ToString(CultureInfo.InvariantCulture) : "";
                            pointRow["C3"] = TokenString(point, "InspectionDateTime");
                            pointRow["C4"] = pointStatus;
                            // Dynamic Motor uses the existing point remark storage for its per-vehicle Summary.
                            // MAP inspections retain the original AbnormalRemark meaning.
                            string pointRemark = isDynamicPoints
                                ? TokenString(point, "Summary")
                                : TokenString(point, "AbnormalRemark");
                            pointRow["C5"] = DbString(Limit(pointRemark.Trim(), 500));
                            pointRow["C6"] = TokenString(point, "PointCondition").ToUpperInvariant();
                            pointRow["C7"] = pointScheduleTime;
                            pointRow["C8"] = "";
                            pointRow["C9"] = pointCode;
                            pointRow["C10"] = pointName;
                            batchPoints.Rows.Add(pointRow);

                            JArray pointItems = point["Items"] as JArray ?? new JArray();
                            foreach (JObject item in pointItems.OfType<JObject>())
                            {
                                DataRow itemRow = batchItems.NewRow();
                                itemRow["C1"] = clientPointID;
                                itemRow["C2"] = TokenInt(item, "IDItem").ToString(CultureInfo.InvariantCulture);
                                itemRow["C3"] = Limit(TokenString(item, "ItemLabel"), 500);
                                itemRow["C4"] = Limit(TokenString(item, "Type"), 20);
                                itemRow["C5"] = DbString(Limit(TokenString(item, "Value"), 1000));
                                itemRow["C6"] = DbString(Limit((TokenString(item, "Remark1") == "" ? TokenString(item, "Remark") : TokenString(item, "Remark1")), 500));
                                itemRow["C7"] = TokenBool(item, "IsAnomali") ? "1" : "0";
                                itemRow["C8"] = (item["DisplayOrder"] == null ? batchItems.Rows.Count + 1 : TokenInt(item, "DisplayOrder")).ToString(CultureInfo.InvariantCulture);
                                itemRow["C9"] = DbString(Limit(TokenString(item, "Remark2"), 500));
                                batchItems.Rows.Add(itemRow);

                                JObject values = item["Values"] as JObject;
                                if (values != null)
                                {
                                    foreach (JProperty field in values.Properties())
                                    {
                                        DataRow valueRow = batchItemValues.NewRow();
                                        valueRow["C1"] = clientPointID;
                                        valueRow["C2"] = TokenInt(item, "IDItem").ToString(CultureInfo.InvariantCulture);
                                        valueRow["C3"] = Limit(field.Name, 100);
                                        valueRow["C4"] = DbString(field.Value == null || field.Value.Type == JTokenType.Null ? "" : field.Value.ToString());
                                        batchItemValues.Rows.Add(valueRow);
                                    }
                                }
                                JArray repeatValues = item["RepeatValues"] as JArray;
                                if (repeatValues != null)
                                {
                                    foreach (JObject repeatObject in repeatValues.OfType<JObject>())
                                    {
                                        int objectIndex = TokenInt(repeatObject, "ObjectIndex");
                                        JObject repeatFields = repeatObject["Values"] as JObject;
                                        if (repeatFields == null) continue;
                                        foreach (JProperty field in repeatFields.Properties())
                                        {
                                            DataRow valueRow = batchItemValues.NewRow();
                                            valueRow["C1"] = clientPointID;
                                            valueRow["C2"] = TokenInt(item, "IDItem").ToString(CultureInfo.InvariantCulture);
                                            valueRow["C3"] = Limit(field.Name, 100);
                                            valueRow["C4"] = DbString(field.Value == null || field.Value.Type == JTokenType.Null ? "" : field.Value.ToString());
                                            valueRow["C5"] = objectIndex.ToString(CultureInfo.InvariantCulture);
                                            batchItemValues.Rows.Add(valueRow);
                                        }
                                    }
                                }
                            }
                        }
                    }

                    if (status != "DONE")
                        throw new Exception("Invalid inspection status.");

                    syncStage = "parse inspection photos";
                    JArray photoArray = record["Photos"] as JArray ?? new JArray();
                    var incomingPhotos = new List<Tuple<string, int, string, byte[]>>();
                    var incomingBatchPhotos = new List<Tuple<string, string, int, string, byte[]>>();
                    var pointPhotoSeqs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var usedSeqNos = new HashSet<int>();
                    foreach (JObject photo in photoArray.OfType<JObject>())
                    {
                        string type = TokenString(photo, "Type").ToUpperInvariant();
                        if (type != "BEFORE" && type != "AFTER")
                            throw new Exception("Invalid inspection photo type.");

                        int seqNo = TokenInt(photo, "SeqNo");
                        if (seqNo <= 0 || !usedSeqNos.Add(seqNo))
                            throw new Exception("Inspection photo SeqNo must be unique and greater than zero.");

                        string dataUrl = TokenString(photo, "Data");
                        int comma = dataUrl.IndexOf(',');
                        if (comma < 0)
                            throw new Exception("Inspection photo data is invalid.");
                        string header = dataUrl.Substring(0, comma).ToLowerInvariant();
                        string extension;
                        if (header.StartsWith("data:image/jpeg;") || header.StartsWith("data:image/jpg;")) extension = "jpg";
                        else if (header.StartsWith("data:image/png;")) extension = "png";
                        else if (header.StartsWith("data:image/webp;")) extension = "webp";
                        else if (header.StartsWith("data:image/gif;")) extension = "gif";
                        else throw new Exception("Unsupported Inspection photo format. Use JPEG, PNG, WEBP, or GIF.");

                        byte[] bytes = Convert.FromBase64String(dataUrl.Substring(comma + 1));
                        if (bytes.Length == 0 || bytes.Length > 1024 * 1024)
                            throw new Exception("Inspection photo must be between 1 byte and 1 MB.");
                        incomingPhotos.Add(Tuple.Create(type, seqNo, extension, bytes));
                    }

                    if (isBatchInspection)
                    {
                        JArray pointArray = record["Points"] as JArray ?? new JArray();
                        foreach (JObject point in pointArray.OfType<JObject>())
                        {
                            string clientPointID = Limit(TokenString(point, "ClientPointID"), 36);
                            JArray pointPhotos = point["Photos"] as JArray ?? new JArray();
                            foreach (JObject photo in pointPhotos.OfType<JObject>())
                            {
                                string type = TokenString(photo, "Type").ToUpperInvariant();
                                if (type != "BEFORE" && type != "AFTER")
                                    throw new Exception("Invalid BATCH inspection photo type.");
                                int seqNo = TokenInt(photo, "SeqNo");
                                string sequenceKey = clientPointID + "|" + seqNo.ToString(CultureInfo.InvariantCulture);
                                if (seqNo <= 0 || !pointPhotoSeqs.Add(sequenceKey))
                                    throw new Exception("BATCH photo SeqNo must be unique within each Inspection Point.");
                                string dataUrl = TokenString(photo, "Data");
                                int comma = dataUrl.IndexOf(',');
                                if (comma < 0) throw new Exception("BATCH inspection photo data is invalid.");
                                string header = dataUrl.Substring(0, comma).ToLowerInvariant();
                                string extension;
                                if (header.StartsWith("data:image/jpeg;") || header.StartsWith("data:image/jpg;")) extension = "jpg";
                                else if (header.StartsWith("data:image/png;")) extension = "png";
                                else if (header.StartsWith("data:image/webp;")) extension = "webp";
                                else if (header.StartsWith("data:image/gif;")) extension = "gif";
                                else throw new Exception("Unsupported BATCH inspection photo format.");
                                byte[] bytes = Convert.FromBase64String(dataUrl.Substring(comma + 1));
                                if (bytes.Length == 0 || bytes.Length > 1024 * 1024)
                                    throw new Exception("Each BATCH inspection photo must be between 1 byte and 1 MB.");
                                incomingBatchPhotos.Add(Tuple.Create(clientPointID, type, seqNo, extension, bytes));
                            }
                        }
                    }

                    string companyId = Limit(TokenString(record, "CompanyID"), 10);
                    string locationId = Limit(TokenString(record, "LocationID"), 3);
                    string sectionId = Limit(TokenString(record, "SectionID"), 10);
                    var employeeSections = (inspectionMode == "STANDARD" ? GetInspectionEmployeeSectionList(userId) : GFC.GetEmployeeSection(userId))
                        .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(x => x.Trim());
                    if (!employeeSections.Contains(sectionId, StringComparer.OrdinalIgnoreCase))
                        throw new HttpException(403, "Inspection section is not assigned to the logged-in employee.");
                    string inspectionTypeCode = Limit(TokenString(record, "InspectionTypeCode"), 10);
                    string inspectionTypeDetailCode = Limit(TokenString(record, "InspectionTypeDetailCode"), 20);
                    string tenantId = Limit(TokenString(record, "TenantID"), 10).Trim();
                    string suiteNo = Limit(TokenString(record, "SuiteNo"), 10).Trim();
                    DateTime inspectionDate = ParseDate(TokenString(record, "InspectionDate"), DateTime.Today);
                    string inspectionNo = "";
                    long existingInspectionId = 0;
                    DateTime oldInspectionDate = inspectionDate;
                    string oldCompanyId = companyId;
                    string oldLocationId = locationId;
                    string oldInspectionNo = "";
                    DataTable oldPhotoRows = null;

                    using (var br = new WAL.BR.CF())
                    {
                        syncStage = "validate inspection type configuration";
                        DataTable inspectionTypeConfig = br.EQueryP(@"
SELECT ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD') InspectionMode,
       ISNULL(NULLIF(IT.InspectionPointMode,''),'') InspectionPointMode,
       ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM') ScheduleSelectionMode
 FROM dbo.PIP_M_InspectionType IT
WHERE IT.InspectionTypeCode=@InspectionTypeCode
  AND IT.SectionID=@SectionID
  AND IT.IsActive=1",
                            new SqlParameter[] {
                                new SqlParameter("@InspectionTypeCode", inspectionTypeCode),
                                new SqlParameter("@SectionID", sectionId)
                            });
                        if (inspectionTypeConfig == null || inspectionTypeConfig.Rows.Count != 1)
                            throw new Exception("Inspection Type tidak ditemukan atau sudah tidak aktif.");

                        DataRow typeConfigRow = inspectionTypeConfig.Rows[0];
                        string serverInspectionMode = Convert.ToString(typeConfigRow["InspectionMode"]).Trim().ToUpperInvariant();
                        string serverInspectionPointMode = Convert.ToString(typeConfigRow["InspectionPointMode"]).Trim().ToUpperInvariant();
                        string serverScheduleSelectionMode = Convert.ToString(typeConfigRow["ScheduleSelectionMode"]).Trim().ToUpperInvariant();

                        // PIP_M_InspectionType is header-level, but CP contains both
                        // MAP car details and the dynamic Motor detail. Keep the master
                        // row unchanged and derive the effective point mode by detail.
                        if (String.Equals(inspectionTypeCode, "CP", StringComparison.OrdinalIgnoreCase) &&
                            String.Equals(inspectionTypeDetailCode, "MCDP-CP-MT", StringComparison.OrdinalIgnoreCase))
                            serverInspectionPointMode = "DYNAMIC";

                        if (serverInspectionMode != inspectionMode)
                            throw new Exception("Inspection Mode pada perangkat tidak sesuai dengan konfigurasi Master Inspection Type.");
                        if (serverInspectionPointMode != inspectionPointMode)
                            throw new Exception("Inspection Point Mode pada perangkat tidak sesuai dengan konfigurasi Master Inspection Type.");
                        if (serverScheduleSelectionMode != scheduleSelectionMode)
                            throw new Exception("Schedule Selection pada perangkat tidak sesuai dengan konfigurasi Master Inspection Type.");
                        if (serverInspectionMode == "STANDARD" && serverInspectionPointMode != "")
                            throw new Exception("Konfigurasi Standard tidak boleh memiliki InspectionPointMode.");
                        if (serverInspectionMode == "BATCH" && serverInspectionPointMode == "")
                            throw new Exception("Konfigurasi BATCH harus memiliki InspectionPointMode MAP atau DYNAMIC.");
                        if (serverInspectionPointMode == "DYNAMIC" &&
                            (serverInspectionMode != "BATCH" || serverScheduleSelectionMode != "PARAM"))
                            throw new Exception("Dynamic Motor harus menggunakan BATCH / DYNAMIC / PARAM.");
                        if (serverScheduleSelectionMode == "INSPECT" &&
                            (serverInspectionMode != "BATCH" || serverInspectionPointMode != "MAP"))
                            throw new Exception("Lightning daily harus menggunakan BATCH / MAP / INSPECT.");

                        record["_ServerInspectionMode"] = serverInspectionMode;
                        record["_ServerInspectionPointMode"] = serverInspectionPointMode;
                        record["_ServerScheduleSelectionMode"] = serverScheduleSelectionMode;

                        syncStage = "validate inspection template detail";
                        DataTable templateDetailCheck = br.EQueryP(@"
SELECT T.IDTemplate
FROM dbo.PIP_M_CheckListWOPM T
WHERE T.IDTemplate=@IDTemplate
  AND T.SectionID=@SectionID
  AND T.TemplateType='I'
  
  AND (ISNULL(T.CompanyScope,'S')='A'
       OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%'))
  AND (ISNULL(T.EmployeeList,'')=''
       OR (';' + ISNULL(T.EmployeeList,'') + ';' LIKE '%;' + @EmployeeID + ';%'))
  AND EXISTS (
       SELECT 1 FROM dbo.PIP_M_CheckListWOPM_Version V
       WHERE V.IDTemplate=T.IDTemplate
         AND V.IDVersion=@IDVersion
         AND V.Version=@TemplateVersion
         AND V.Status IN ('Active','Archieved')
  )
  AND T.InspectionTypeCode=@InspectionTypeCode
  AND EXISTS (
       SELECT 1 FROM dbo.PIP_M_InspectionType IT
       WHERE IT.InspectionTypeCode=@InspectionTypeCode
         AND IT.SectionID=@SectionID
         AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')=@InspectionMode
  )
  AND (
       ISNULL(T.InspectionTypeDetailCode,'')=''
       OR EXISTS (
           SELECT 1
           FROM dbo.SplitStringConvertToTable(T.InspectionTypeDetailCode, ';') AllowedDetail
           WHERE LTRIM(RTRIM(AllowedDetail.val))=@InspectionTypeDetailCode
       )
  )",
                            new SqlParameter[] {
                                new SqlParameter("@IDTemplate", TokenInt(record, "IDTemplate")),
                                new SqlParameter("@IDVersion", TokenInt(record, "IDVersion")),
                                new SqlParameter("@TemplateVersion", Limit(TokenString(record, "TemplateVersion"), 10)),
                                new SqlParameter("@SectionID", sectionId),
                                new SqlParameter("@CompanyID", companyId),
                                new SqlParameter("@LocationID", locationId),
                                new SqlParameter("@EmployeeID", userId),
                                new SqlParameter("@InspectionTypeCode", inspectionTypeCode),
                                new SqlParameter("@InspectionMode", inspectionMode),
                                new SqlParameter("@InspectionTypeDetailCode", inspectionTypeDetailCode)
                            });
                        if (templateDetailCheck == null || templateDetailCheck.Rows.Count == 0)
                            throw new Exception(
                                "TEMPLATE_DETAIL_MISMATCH: Inspection Detail tidak sesuai dengan batasan Inspection Detail pada Master Template. " +
                                "IDTemplate=" + TokenString(record, "IDTemplate") +
                                "; IDVersion=" + TokenString(record, "IDVersion") +
                                "; TemplateVersion=" + TokenString(record, "TemplateVersion") +
                                "; SectionID=" + sectionId +
                                "; InspectionTypeCode=" + inspectionTypeCode +
                                "; InspectionTypeDetailCode=" + inspectionTypeDetailCode +
                                ". Master Template/Inspection Type kemungkinan berubah; transaksi dikembalikan ke Draft untuk diperiksa.");

                        DataTable tenantDetail = br.EQueryP(@"
SELECT DB_NAME() AS ServerDatabaseName, ISNULL(IsTenantInspection,0) IsTenantInspection
FROM dbo.PIP_M_InspectionTypeDetail
WHERE InspectionTypeCode=@InspectionTypeCode
  AND InspectionTypeDetailCode=@InspectionTypeDetailCode
  AND CompanyID=@CompanyID AND LocationID=@LocationID AND IsActive=1",
                            new SqlParameter[] {
                                new SqlParameter("@InspectionTypeCode", inspectionTypeCode),
                                new SqlParameter("@InspectionTypeDetailCode", inspectionTypeDetailCode),
                                new SqlParameter("@CompanyID", companyId),
                                new SqlParameter("@LocationID", locationId)
                            });
                        if (tenantDetail == null || tenantDetail.Rows.Count == 0)
                            throw new Exception("Inspection Type Detail tidak ditemukan atau sudah tidak aktif.");
                        bool isTenantInspection = Convert.ToBoolean(tenantDetail.Rows[0]["IsTenantInspection"]);
                        record["_ServerDatabaseName"] = Convert.ToString(tenantDetail.Rows[0]["ServerDatabaseName"]);
                        record["_ServerIsTenantInspection"] = isTenantInspection ? "1" : "0";
                        if (isTenantInspection)
                        {
                            if (String.IsNullOrWhiteSpace(tenantId) || String.IsNullOrWhiteSpace(suiteNo))
                                throw new Exception("Tenant ID dan Suite No wajib dipilih untuk Inspection Detail ini.");
                            DataTable validTenantSuite = br.EQueryP(@"
SELECT TOP 1 G.TenantID, A.SuiteNo
FROM dbo.THD_M_GeneralInformation G
JOIN dbo.THD_M_AgreementInformation A
  ON A.CompanyID=G.CompanyID AND A.LocationID=G.LocationID AND A.TenantID=G.TenantID
WHERE G.CompanyID=@CompanyID AND G.LocationID=@LocationID AND G.TenantID=@TenantID
  AND (G.IsStoreClosed=0 OR G.DateClosed>GETDATE())
  AND A.SuiteNo=@SuiteNo AND A.LeaseTermDate>=GETDATE()",
                                new SqlParameter[] {
                                    new SqlParameter("@CompanyID", companyId),
                                    new SqlParameter("@LocationID", locationId),
                                    new SqlParameter("@TenantID", tenantId),
                                    new SqlParameter("@SuiteNo", suiteNo)
                                });
                            if (validTenantSuite == null || validTenantSuite.Rows.Count == 0)
                                throw new Exception("Tenant ID / Suite No tidak aktif atau tidak sesuai dengan master lease di lokasi ini.");
                        }
                        else
                        {
                            tenantId = "";
                            suiteNo = "";
                        }

                        if (isBatchInspection)
                        {
                            syncStage = "validate batch checklist version rules";
                            DataTable versionRules = br.EQueryP(@"
SELECT ISNULL(V.PhotoRequirement,'NONE') PhotoRequirement,
       ISNULL(V.IsSummaryRequired,1) IsSummaryRequired,
       ISNULL(V.IsFollowUpRequired,1) IsFollowUpRequired,
       ISNULL(V.IsRemark1Required,0) IsRemark1Required,
       ISNULL(V.IsRemark2Required,0) IsRemark2Required,
       ISNULL(V.StatusOption,'') StatusOption,
       ISNULL(V.RemarkRequiredOptions,'') RemarkRequiredOptions
FROM dbo.PIP_M_CheckListWOPM_Version V
WHERE V.IDTemplate=@IDTemplate AND V.IDVersion=@IDVersion",
                                new SqlParameter[] {
                                    new SqlParameter("@IDTemplate", TokenInt(record, "IDTemplate")),
                                    new SqlParameter("@IDVersion", TokenInt(record, "IDVersion"))
                                });
                            if (versionRules == null || versionRules.Rows.Count != 1)
                                throw new Exception("Master Checklist Version tidak ditemukan untuk validasi BATCH.");

                            DataRow versionRule = versionRules.Rows[0];
                            string photoRequirement = Convert.ToString(versionRule["PhotoRequirement"]).Trim().ToUpperInvariant();
                            if (photoRequirement != "NONE" && photoRequirement != "BEFORE" &&
                                photoRequirement != "AFTER" && photoRequirement != "BOTH")
                                throw new Exception("Photo Requirement pada Master Checklist Version tidak valid.");

                            // Final Inspection Summary is inspection-wide for every BATCH layout,
                            // including Dynamic Motor; it follows the master version flag.
                            if (Convert.ToBoolean(versionRule["IsSummaryRequired"]) &&
                                String.IsNullOrWhiteSpace(TokenString(record, "Summary")))
                                throw new Exception("Final Inspection Summary wajib diisi sesuai Master Checklist Version.");

                            if (Convert.ToBoolean(versionRule["IsFollowUpRequired"]) &&
                                String.Equals(TokenString(record, "FollowUp"), "Recommend Follow Up", StringComparison.OrdinalIgnoreCase) &&
                                (String.IsNullOrWhiteSpace(TokenString(record, "FollowUpSection")) ||
                                 String.IsNullOrWhiteSpace(TokenString(record, "FollowUpRemark"))))
                                throw new Exception("Responsible Section dan Follow Up Remark wajib diisi sesuai Master Checklist Version.");

                            DataTable versionItems = br.EQueryP(@"
SELECT I.IDItem, I.ItemLabel, I.ItemType, ISNULL(I.OptionList,'') OptionList,
       ISNULL(I.IsValueRequired,0) IsValueRequired,
       ISNULL(I.IsRemark1Required,0) IsRemark1Required,
       ISNULL(I.IsRemark2Required,0) IsRemark2Required,
       ISNULL(I.IsRemark1Mandatory,0) IsRemark1Mandatory,
       ISNULL(I.IsRemark2Mandatory,0) IsRemark2Mandatory,
       ISNULL(I.IsUseDefaultRemark1,0) IsUseDefaultRemark1,
       ISNULL(I.IsUseDefaultRemark2,0) IsUseDefaultRemark2,
       ISNULL(I.IsToleranceRequired,0) IsToleranceRequired,
       I.MinValue, I.MaxValue, I.MinTolerance, I.MaxTolerance,
       ISNULL(I.RemarkRequiredOptions,'') RemarkRequiredOptions
FROM dbo.PIP_M_CheckListWOPM_Item I
INNER JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
WHERE S.IDVersion=@IDVersion
ORDER BY S.DisplayOrder, I.DisplayOrder",
                                new SqlParameter[] {
                                    new SqlParameter("@IDVersion", TokenInt(record, "IDVersion"))
                                });
                            if (versionItems == null || versionItems.Rows.Count == 0)
                                throw new Exception("Master Checklist Version tidak memiliki item checklist.");

                            DataTable versionGroups = br.EQueryP(@"
SELECT G.IDItem, G.GroupName, G.FieldList
FROM dbo.PIP_M_CheckListWOPM_ItemGroup G
INNER JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=G.IDItem
INNER JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
WHERE S.IDVersion=@IDVersion
ORDER BY G.DisplayOrder",
                                new SqlParameter[] {
                                    new SqlParameter("@IDVersion", TokenInt(record, "IDVersion"))
                                });
                            DataTable versionRepeatConfig = br.EQueryP(@"
SELECT R.IDItem,R.RepeatMode,R.CountMode,R.FixedCount,R.MinCount,R.MaxCount,R.IsCalculateVarMtd,R.VarianceFactor,R.VarianceFactorLabel
FROM dbo.PIP_M_CheckListWOPM_ItemRepeat R
JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=R.IDItem
JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
WHERE S.IDVersion=@IDVersion",
                                new SqlParameter[] { new SqlParameter("@IDVersion", TokenInt(record, "IDVersion")) });
                            DataTable versionRepeatFields = br.EQueryP(@"
SELECT F.IDItem,F.IDRepeat,F.FieldLabel,F.FieldType,F.OptionList,F.MinValue,F.MaxValue,F.MinInclusive,F.MaxInclusive,F.IsRequired
FROM dbo.PIP_M_CheckListWOPM_ItemRepeatField F
JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=F.IDItem
JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
WHERE S.IDVersion=@IDVersion
ORDER BY F.IDItem,F.DisplayOrder",
                                new SqlParameter[] { new SqlParameter("@IDVersion", TokenInt(record, "IDVersion")) });

                            string versionRemarkOptions = Convert.ToString(versionRule["RemarkRequiredOptions"]);
                            JArray versionPointArray = record["Points"] as JArray ?? new JArray();
                            foreach (JObject versionPoint in versionPointArray.OfType<JObject>())
                            {
                                string pointCode = TokenString(versionPoint, "PointCode");
                                if (String.IsNullOrWhiteSpace(pointCode))
                                    pointCode = "Inspection Point " + TokenLong(versionPoint, "InspectionPointID").ToString(CultureInfo.InvariantCulture);
                                string pointPrefix = pointCode + ": ";
                                JArray submittedItems = versionPoint["Items"] as JArray ?? new JArray();
                                var submittedItemsById = new Dictionary<int, JObject>();
                                foreach (JObject submittedItem in submittedItems.OfType<JObject>())
                                {
                                    int submittedItemId = TokenInt(submittedItem, "IDItem");
                                    if (submittedItemId <= 0 || submittedItemsById.ContainsKey(submittedItemId))
                                        throw new Exception(pointPrefix + "Checklist item identity is invalid or duplicated.");
                                    submittedItemsById.Add(submittedItemId, submittedItem);
                                }

                                foreach (JObject submittedItem in submittedItems.OfType<JObject>())
                                {
                                    int submittedItemId = TokenInt(submittedItem, "IDItem");
                                    if (versionItems.Select("IDItem=" + submittedItemId.ToString(CultureInfo.InvariantCulture)).Length == 0)
                                        throw new Exception(pointPrefix + "Checklist item " + submittedItemId.ToString(CultureInfo.InvariantCulture) +
                                            " tidak termasuk Master Checklist Version yang dipilih.");
                                }

                                if (isDynamicPoints)
                                {
                                    string dynamicPointName = TokenString(versionPoint, "PointName").Trim();
                                    DataRow nopolTemplateItem = null;
                                    foreach (DataRow candidate in versionItems.Rows)
                                    {
                                        string candidateType = Convert.ToString(candidate["ItemType"]).ToUpperInvariant();
                                        string candidateLabel = Convert.ToString(candidate["ItemLabel"]).Trim().ToLowerInvariant();
                                        if (candidateType == "TEXT" &&
                                            (candidateLabel.Contains("nopol") || candidateLabel.Contains("no pol") || candidateLabel.Contains("polisi") ||
                                             candidateLabel.Contains("plat") || candidateLabel.Contains("nomor polisi") ||
                                             candidateLabel.Contains("license")))
                                        {
                                            nopolTemplateItem = candidate;
                                            break;
                                        }
                                    }
                                    if (nopolTemplateItem == null)
                                        throw new Exception(pointPrefix + "Master Checklist Version Motor wajib memiliki item TEXT untuk Nopol.");
                                    int nopolItemId = Convert.ToInt32(nopolTemplateItem["IDItem"]);
                                    JObject nopolAnswer;
                                    string nopolValue = submittedItemsById.TryGetValue(nopolItemId, out nopolAnswer)
                                        ? TokenString(nopolAnswer, "Value").Trim() : "";
                                    if (dynamicPointName == "" || !String.Equals(dynamicPointName, nopolValue, StringComparison.OrdinalIgnoreCase))
                                        throw new Exception(pointPrefix + "Nilai item TEXT Nopol harus sama dengan PointName kendaraan.");
                                }

                                bool hasAnomalousItem = false;
                                bool requiresAfterPhoto = false;
                                foreach (DataRow templateItem in versionItems.Rows)
                                {
                                    int itemId = Convert.ToInt32(templateItem["IDItem"]);
                                    string itemLabel = Convert.ToString(templateItem["ItemLabel"]);
                                    string itemType = Convert.ToString(templateItem["ItemType"]).ToUpperInvariant();
                                    JObject answer;
                                    submittedItemsById.TryGetValue(itemId, out answer);
                                    string value = answer == null ? "" : TokenString(answer, "Value");
                                    if ((photoRequirement == "AFTER" || photoRequirement == "BOTH") &&
                                        isDynamicPoints && itemType == "OPTION" &&
                                        !String.IsNullOrWhiteSpace(Convert.ToString(templateItem["RemarkRequiredOptions"])))
                                    {
                                        string selectedOption = value.Trim();
                                        if (selectedOption.Length > 0 &&
                                            Convert.ToString(templateItem["RemarkRequiredOptions"]).Split(';').Any(option =>
                                                String.Equals(option.Trim(), selectedOption, StringComparison.OrdinalIgnoreCase)))
                                            requiresAfterPhoto = true;
                                    }
                                    JObject values = answer == null ? null : answer["Values"] as JObject;
                                    string remark1 = answer == null ? "" : TokenString(answer, "Remark1");
                                    string remark2 = answer == null ? "" : TokenString(answer, "Remark2");

                                    if (itemType == "REPEAT")
                                    {
                                        DataRow[] repeatConfigRows = versionRepeatConfig.Select("IDItem=" + itemId.ToString(CultureInfo.InvariantCulture));
                                        DataRow[] repeatFields = versionRepeatFields.Select("IDItem=" + itemId.ToString(CultureInfo.InvariantCulture));
                                        if (repeatConfigRows.Length != 1 || repeatFields.Length == 0)
                                            throw new Exception(pointPrefix + "REPEAT " + itemLabel + " belum memiliki konfigurasi field yang valid.");
                                        DataRow repeatConfig = repeatConfigRows[0];
                                        string repeatMode = Convert.ToString(repeatConfig["RepeatMode"]).ToUpperInvariant();
                                        JArray repeatObjects = answer == null ? null : answer["RepeatValues"] as JArray;
                                        if (repeatObjects == null) repeatObjects = new JArray();
                                        if (!isException && repeatMode == "FIELDS" && repeatObjects.Count != 1)
                                            throw new Exception(pointPrefix + "REPEAT FIELDS " + itemLabel + " harus memiliki tepat satu record.");
                                        if (repeatMode == "OBJECTS")
                                        {
                                            int objectCount = repeatObjects.Count;
                                            string countMode = Convert.ToString(repeatConfig["CountMode"]).ToUpperInvariant();
                                            int minCount = repeatConfig["MinCount"] == DBNull.Value ? 0 : Convert.ToInt32(repeatConfig["MinCount"]);
                                            int maxCount = repeatConfig["MaxCount"] == DBNull.Value ? Int32.MaxValue : Convert.ToInt32(repeatConfig["MaxCount"]);
                                            if (!isException && countMode == "FIXED" && objectCount != Convert.ToInt32(repeatConfig["FixedCount"]))
                                                throw new Exception(pointPrefix + "Jumlah " + itemLabel + " harus " + Convert.ToString(repeatConfig["FixedCount"]) + ".");
                                            if (countMode == "FLEX" && ((!isException && objectCount < minCount) || objectCount > maxCount))
                                                throw new Exception(pointPrefix + "Jumlah " + itemLabel + " di luar batas yang ditentukan.");
                                        }
                                        var objectIndexes = new HashSet<int>();
                                        foreach (JObject repeatObject in repeatObjects.OfType<JObject>())
                                        {
                                            int objectIndex = TokenInt(repeatObject, "ObjectIndex");
                                            if (objectIndex < 0 || !objectIndexes.Add(objectIndex))
                                                throw new Exception(pointPrefix + "ObjectIndex REPEAT " + itemLabel + " tidak valid atau duplikat.");
                                            JObject childValues = repeatObject["Values"] as JObject;
                                            foreach (JProperty submittedField in (childValues == null ? new JObject() : childValues).Properties())
                                                if (!repeatFields.Any(f => String.Equals(Convert.ToString(f["IDRepeat"]), submittedField.Name, StringComparison.Ordinal)))
                                                    throw new Exception(pointPrefix + "Field REPEAT " + submittedField.Name + " tidak dikenal pada " + itemLabel + ".");
                                            foreach (DataRow field in repeatFields)
                                            {
                                                string repeatId = Convert.ToString(field["IDRepeat"]);
                                                string repeatFieldLabel = Convert.ToString(field["FieldLabel"]);
                                                JToken childValue = childValues == null ? null : childValues[repeatId];
                                                string childText = childValue == null || childValue.Type == JTokenType.Null ? "" : childValue.ToString().Trim();
                                                if (childText.Length == 0 && !isException)
                                                    throw new Exception(pointPrefix + repeatFieldLabel + " pada " + itemLabel + " wajib diisi.");
                                                if (childText.Length == 0) continue;
                                                string fieldType = Convert.ToString(field["FieldType"]).ToUpperInvariant();
                                                if (fieldType == "OPTION")
                                                {
                                                    string options = Convert.ToString(field["OptionList"]);
                                                    if (String.IsNullOrWhiteSpace(options) || !options.Split(';').Any(x => String.Equals(x.Trim(), childText, StringComparison.OrdinalIgnoreCase)))
                                                        throw new Exception(pointPrefix + "Pilihan " + repeatFieldLabel + " pada " + itemLabel + " tidak valid.");
                                                }
                                                if (fieldType == "NUMBER" || fieldType == "RANGE")
                                                {
                                                    decimal numeric;
                                                    if (!Decimal.TryParse(childText, NumberStyles.Any, CultureInfo.InvariantCulture, out numeric))
                                                        throw new Exception(pointPrefix + repeatFieldLabel + " pada " + itemLabel + " harus berupa angka.");
                                                    bool minInclusive = field["MinInclusive"] == DBNull.Value || Convert.ToBoolean(field["MinInclusive"]);
                                                    bool maxInclusive = field["MaxInclusive"] == DBNull.Value || Convert.ToBoolean(field["MaxInclusive"]);
                                                    if (field["MinValue"] != DBNull.Value &&
                                                        (numeric < Convert.ToDecimal(field["MinValue"]) || (!minInclusive && numeric == Convert.ToDecimal(field["MinValue"]))))
                                                        throw new Exception(pointPrefix + repeatFieldLabel + " pada " + itemLabel + " di bawah atau tepat pada batas minimum eksklusif.");
                                                    if (field["MaxValue"] != DBNull.Value &&
                                                        (numeric > Convert.ToDecimal(field["MaxValue"]) || (!maxInclusive && numeric == Convert.ToDecimal(field["MaxValue"]))))
                                                        throw new Exception(pointPrefix + repeatFieldLabel + " pada " + itemLabel + " di atas atau tepat pada batas maksimum eksklusif.");
                                                }
                                            }
                                        }
                                        if (repeatMode == "OBJECTS" && objectIndexes.Count > 0 &&
                                            (objectIndexes.Min() != 0 || objectIndexes.Max() != objectIndexes.Count - 1))
                                            throw new Exception(pointPrefix + "ObjectIndex REPEAT " + itemLabel + " harus berurutan mulai dari 0.");
                                    }

                                    if (!isException && Convert.ToBoolean(templateItem["IsValueRequired"]))
                                    {
                                        if (itemType == "GROUP")
                                        {
                                            DataRow[] groups = versionGroups.Select("IDItem=" + itemId.ToString(CultureInfo.InvariantCulture));
                                            if (groups.Length == 0)
                                                throw new Exception(pointPrefix + "GROUP " + itemLabel + " tidak memiliki konfigurasi kolom.");
                                            foreach (DataRow group in groups)
                                            {
                                                string[] fields = Convert.ToString(group["FieldList"]).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                                                    .Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
                                                if (fields.Length > 3 || fields.Length < 2)
                                                    throw new Exception(pointPrefix + "Konfigurasi GROUP " + Convert.ToString(group["GroupName"]) + " pada " + itemLabel + " tidak valid.");
                                                int filled = 0;
                                                foreach (string field in fields)
                                                {
                                                    JToken fieldValue = values == null ? null : values[field];
                                                    if (fieldValue != null && fieldValue.Type != JTokenType.Null &&
                                                        !String.IsNullOrWhiteSpace(fieldValue.ToString())) filled++;
                                                }
                                                if (filled < 2)
                                                    throw new Exception(pointPrefix + "Minimal 2 kolom GROUP " + Convert.ToString(group["GroupName"]) +
                                                        " pada " + itemLabel + " wajib diisi.");
                                            }
                                        }
                                        else if (itemType == "REPEAT")
                                        {
                                            JArray requiredRepeatValues = answer == null ? null : answer["RepeatValues"] as JArray;
                                            bool hasRepeatValue = requiredRepeatValues != null && requiredRepeatValues
                                                .OfType<JObject>()
                                                .Any(repeatObject =>
                                                {
                                                    JObject childValues = repeatObject["Values"] as JObject;
                                                    return childValues != null && childValues.Properties().Any(property =>
                                                        property.Value != null && property.Value.Type != JTokenType.Null &&
                                                        !String.IsNullOrWhiteSpace(property.Value.ToString()));
                                                });
                                            if (!hasRepeatValue)
                                                throw new Exception(pointPrefix + "Minimal satu nilai pada REPEAT " + itemLabel + " wajib diisi.");
                                        }
                                        else if (String.IsNullOrWhiteSpace(value))
                                        {
                                            throw new Exception(pointPrefix + "Checklist " + itemLabel + " wajib diisi.");
                                        }
                                    }

                                    if (itemType == "OPTION" && !String.IsNullOrWhiteSpace(value))
                                    {
                                        string optionList = Convert.ToString(templateItem["OptionList"]);
                                        if (String.IsNullOrWhiteSpace(optionList))
                                            optionList = Convert.ToString(versionRule["StatusOption"]);
                                        if (!String.IsNullOrWhiteSpace(optionList))
                                        {
                                            bool validOption = optionList.Split(';').Any(option =>
                                                String.Equals(option.Trim(), value.Trim(), StringComparison.OrdinalIgnoreCase));
                                            if (!validOption)
                                                throw new Exception(pointPrefix + "Option '" + value + "' pada " + itemLabel + " tidak tersedia di Master Version.");
                                        }
                                    }

                                    bool itemIsAnomalous = false;
                                    if (Convert.ToBoolean(templateItem["IsToleranceRequired"]) &&
                                        !String.IsNullOrWhiteSpace(value))
                                    {
                                        decimal numericValue;
                                        if (!Decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out numericValue))
                                            throw new Exception(pointPrefix + "Nilai " + itemLabel + " harus berupa angka.");

                                        bool hasLower = false;
                                        bool hasUpper = false;
                                        decimal lowerLimit = 0;
                                        decimal upperLimit = 0;
                                        if (itemType == "INPUT")
                                        {
                                            decimal inputMin = templateItem["MinValue"] == DBNull.Value ? 0m : Convert.ToDecimal(templateItem["MinValue"]);
                                            decimal inputMax = templateItem["MaxValue"] == DBNull.Value ? 0m : Convert.ToDecimal(templateItem["MaxValue"]);
                                            decimal inputMinTolerance = templateItem["MinTolerance"] == DBNull.Value ? 0m : Convert.ToDecimal(templateItem["MinTolerance"]);
                                            decimal inputMaxTolerance = templateItem["MaxTolerance"] == DBNull.Value ? 0m : Convert.ToDecimal(templateItem["MaxTolerance"]);
                                            bool hasInputRange = inputMin != 0m || inputMax != 0m ||
                                                inputMinTolerance != 0m || inputMaxTolerance != 0m;
                                            if (hasInputRange)
                                            {
                                                lowerLimit = inputMin - inputMinTolerance;
                                                upperLimit = inputMax + inputMaxTolerance;
                                                hasLower = hasUpper = true;
                                            }
                                        }
                                        else if (itemType == "RANGE" &&
                                            templateItem["MinValue"] != DBNull.Value &&
                                            templateItem["MaxValue"] != DBNull.Value &&
                                            templateItem["MinTolerance"] != DBNull.Value &&
                                            templateItem["MaxTolerance"] != DBNull.Value)
                                        {
                                            lowerLimit = Convert.ToDecimal(templateItem["MinValue"]) -
                                                Convert.ToDecimal(templateItem["MinTolerance"]);
                                            upperLimit = Convert.ToDecimal(templateItem["MaxValue"]) +
                                                Convert.ToDecimal(templateItem["MaxTolerance"]);
                                            hasLower = hasUpper = true;
                                        }
                                        if (hasLower && hasUpper)
                                            itemIsAnomalous = numericValue <= lowerLimit || numericValue >= upperLimit;
                                        if (answer != null) answer["IsAnomali"] = itemIsAnomalous;
                                        hasAnomalousItem = hasAnomalousItem || itemIsAnomalous;
                                    }

                                    string itemRemarkOptions = Convert.ToString(templateItem["RemarkRequiredOptions"]);
                                    bool selectedOptionRequiresRemark = itemType == "OPTION" &&
                                        ((!String.IsNullOrWhiteSpace(itemRemarkOptions) &&
                                            itemRemarkOptions.Split(';').Any(option => String.Equals(option.Trim(), value.Trim(), StringComparison.OrdinalIgnoreCase))) ||
                                         (!String.IsNullOrWhiteSpace(versionRemarkOptions) &&
                                            versionRemarkOptions.Split(';').Any(option => String.Equals(option.Trim(), value.Trim(), StringComparison.OrdinalIgnoreCase))));
                                    bool versionRemark1Enabled = Convert.ToBoolean(versionRule["IsRemark1Required"]);
                                    bool versionRemark2Enabled = Convert.ToBoolean(versionRule["IsRemark2Required"]);
                                    bool remark1Required = versionRemark1Enabled &&
                                        ((Convert.ToBoolean(templateItem["IsRemark1Mandatory"]) &&
                                          (Convert.ToBoolean(templateItem["IsUseDefaultRemark1"]) || Convert.ToBoolean(templateItem["IsRemark1Required"]))) ||
                                         selectedOptionRequiresRemark);
                                    bool remark2Required = versionRemark2Enabled &&
                                        ((Convert.ToBoolean(templateItem["IsRemark2Mandatory"]) &&
                                          (Convert.ToBoolean(templateItem["IsUseDefaultRemark2"]) || Convert.ToBoolean(templateItem["IsRemark2Required"]))) ||
                                         selectedOptionRequiresRemark);
                                    if (!isException && remark1Required && String.IsNullOrWhiteSpace(remark1))
                                        throw new Exception(pointPrefix + "Remark 1 wajib diisi pada " + itemLabel + ".");
                                    if (!isException && remark2Required && String.IsNullOrWhiteSpace(remark2))
                                        throw new Exception(pointPrefix + "Remark 2 wajib diisi pada " + itemLabel + ".");
                                }

                                if (hasAnomalousItem &&
                                    String.Equals(TokenString(versionPoint, "Status"), "DONE", StringComparison.OrdinalIgnoreCase))
                                    versionPoint["Status"] = "ABNORMAL";

                                JArray submittedPhotos = versionPoint["Photos"] as JArray ?? new JArray();
                                bool hasBefore = submittedPhotos.OfType<JObject>().Any(photo =>
                                    String.Equals(TokenString(photo, "Type"), "BEFORE", StringComparison.OrdinalIgnoreCase));
                                bool hasAfter = submittedPhotos.OfType<JObject>().Any(photo =>
                                    String.Equals(TokenString(photo, "Type"), "AFTER", StringComparison.OrdinalIgnoreCase));
                                if (!isException && (photoRequirement == "BEFORE" || photoRequirement == "BOTH") && !hasBefore)
                                    throw new Exception(pointPrefix + "Foto BEFORE wajib dilampirkan sesuai Master Checklist Version.");
                                if (isDynamicPoints)
                                {
                                    // Dynamic Motor OPTION may require AFTER evidence only when
                                    // the selected Template Version enables AFTER/BOTH photos.
                                    if (!isException && (photoRequirement == "AFTER" || photoRequirement == "BOTH") &&
                                        requiresAfterPhoto && !hasAfter)
                                        throw new Exception(pointPrefix + "Foto AFTER wajib dilampirkan karena terdapat pilihan OPTION yang mewajibkan remark.");
                                }
                                else if (!isException && (photoRequirement == "AFTER" || photoRequirement == "BOTH") && !hasAfter)
                                    throw new Exception(pointPrefix + "Foto AFTER wajib dilampirkan sesuai Master Checklist Version.");
                            }
                        }

                        if (isBatchInspection)
                        {
                            if (!isDynamicPoints)
                            {
                                syncStage = "validate batch map coverage";
                                JArray submittedPointArray = record["Points"] as JArray ?? new JArray();
                                var submittedPointIDs = new HashSet<long>();
                                foreach (JObject submittedPoint in submittedPointArray.OfType<JObject>())
                                    submittedPointIDs.Add(TokenLong(submittedPoint, "InspectionPointID"));

                                DataTable coveragePoints = br.EQueryP(@"
SELECT P.InspectionPointID, M.MapID, ISNULL(M.RequireAllPoints,1) AS RequireAllPoints,
       ISNULL(P.IsNormalAbnormalRequired,0) AS IsNormalAbnormalRequired, P.PointCode
FROM dbo.PIP_M_InspectionPoint P
INNER JOIN dbo.PIP_M_InspectionMap M ON M.MapID=P.MapID
LEFT JOIN dbo.PIP_M_InspectionMapGroup G ON G.MapGroupID=M.MapGroupID AND G.CompanyID=M.CompanyID AND G.LocationID=M.LocationID
WHERE M.CompanyID=@CompanyID AND M.LocationID=@LocationID
  AND M.InspectionTypeCode=@InspectionTypeCode
  AND M.InspectionTypeDetailCode=@InspectionTypeDetailCode
  AND P.IsActive=1 AND M.IsCurrentVersion=1 AND M.IsActive=1",
                                    new SqlParameter[] {
                                    new SqlParameter("@CompanyID", companyId),
                                    new SqlParameter("@LocationID", locationId),
                                    new SqlParameter("@InspectionTypeCode", inspectionTypeCode),
                                    new SqlParameter("@InspectionTypeDetailCode", inspectionTypeDetailCode)
                                });
                                var submittedMapIDs = new HashSet<long>();
                                foreach (DataRow coveragePoint in coveragePoints.Rows)
                                {
                                    long coveragePointID = Convert.ToInt64(coveragePoint["InspectionPointID"]);
                                    if (submittedPointIDs.Contains(coveragePointID))
                                        submittedMapIDs.Add(Convert.ToInt64(coveragePoint["MapID"]));
                                }
                                if (submittedMapIDs.Count == 0)
                                    throw new Exception("Inspection Point tidak termasuk master map aktif untuk Inspection Type dan Detail ini.");

                                var validMasterPointIDs = new HashSet<long>();
                                foreach (DataRow masterPoint in coveragePoints.Rows)
                                {
                                    long mapID = Convert.ToInt64(masterPoint["MapID"]);
                                    if (!submittedMapIDs.Contains(mapID))
                                        continue;

                                    long masterPointID = Convert.ToInt64(masterPoint["InspectionPointID"]);
                                    validMasterPointIDs.Add(masterPointID);
                                    if (Convert.ToBoolean(masterPoint["RequireAllPoints"]) && !submittedPointIDs.Contains(masterPointID))
                                        throw new Exception("Titik " + Convert.ToString(masterPoint["PointCode"]) +
                                            " wajib diinspeksi sesuai pengaturan master map.");

                                    JObject submittedPoint = (submittedPointArray.OfType<JObject>()).FirstOrDefault(point =>
                                        TokenLong(point, "InspectionPointID") == masterPointID);
                                    if (submittedPoint != null && Convert.ToBoolean(masterPoint["IsNormalAbnormalRequired"]))
                                    {
                                        string condition = TokenString(submittedPoint, "PointCondition").ToUpperInvariant();
                                        string abnormalRemark = TokenString(submittedPoint, "AbnormalRemark").Trim();
                                        if (condition != "NORMAL" && condition != "ABNORMAL")
                                            throw new Exception("Titik " + Convert.ToString(masterPoint["PointCode"]) +
                                                " wajib memilih kondisi NORMAL atau ABNORMAL.");
                                        if (condition == "ABNORMAL" && String.IsNullOrWhiteSpace(abnormalRemark))
                                            throw new Exception("Titik " + Convert.ToString(masterPoint["PointCode"]) +
                                                " wajib mengisi Abnormal Remark.");
                                    }
                                }
                                foreach (long submittedPointID in submittedPointIDs)
                                    if (!validMasterPointIDs.Contains(submittedPointID))
                                        throw new Exception("Inspection Point " + submittedPointID +
                                            " tidak termasuk master point aktif untuk Inspection Type dan Detail ini.");
                            }
                        }
                        else if (String.Equals(inspectionMode, "STANDARD", StringComparison.OrdinalIgnoreCase))
                        {
                            // STANDARD must validate mandatory checklist items against the CURRENT
                            // server master, not only the possibly stale offline TemplateSnapshot.
                            // This preflight runs before SyncInspection writes any physical photos.
                            syncStage = "validate standard required OPTION checklist items";
                            DataTable versionOptionItems = br.EQueryP(@"
SELECT I.IDItem, I.ItemLabel, ISNULL(I.IsValueRequired,0) IsValueRequired,
       ISNULL(NULLIF(LTRIM(RTRIM(I.OptionList)),''),ISNULL(V.StatusOption,'')) OptionList
FROM dbo.PIP_M_CheckListWOPM_Item I
INNER JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
INNER JOIN dbo.PIP_M_CheckListWOPM_Version V ON V.IDVersion=S.IDVersion
WHERE S.IDVersion=@IDVersion AND V.IDTemplate=@IDTemplate
  AND I.ItemType='OPTION'
ORDER BY S.DisplayOrder,I.DisplayOrder",
                                new SqlParameter[] {
                                    new SqlParameter("@IDVersion", TokenInt(record, "IDVersion")),
                                    new SqlParameter("@IDTemplate", TokenInt(record, "IDTemplate"))
                                });

                            JArray standardItems = record["Items"] as JArray ?? new JArray();
                            var standardItemsById = new Dictionary<int, JObject>();
                            foreach (JObject submittedItem in standardItems.OfType<JObject>())
                            {
                                int submittedItemId = TokenInt(submittedItem, "IDItem");
                                if (submittedItemId <= 0 || standardItemsById.ContainsKey(submittedItemId))
                                    throw new Exception("STANDARD checklist item identity is invalid or duplicated.");
                                standardItemsById.Add(submittedItemId, submittedItem);
                            }

                            foreach (DataRow versionItem in versionOptionItems.Rows)
                            {
                                int itemId = Convert.ToInt32(versionItem["IDItem"]);
                                string itemLabel = Convert.ToString(versionItem["ItemLabel"]);
                                JObject submittedAnswer;
                                string selectedValue = standardItemsById.TryGetValue(itemId, out submittedAnswer)
                                    ? TokenString(submittedAnswer, "Value").Trim() : "";

                                if (!isException && Convert.ToBoolean(versionItem["IsValueRequired"]) && selectedValue.Length == 0)
                                    throw new Exception("Checklist " + itemLabel +
                                        " (IDItem " + itemId.ToString(CultureInfo.InvariantCulture) +
                                        ") wajib dipilih sebelum Inspection sync.");

                                string optionList = Convert.ToString(versionItem["OptionList"]);
                                if (selectedValue.Length > 0 && !String.IsNullOrWhiteSpace(optionList) &&
                                    !optionList.Split(';').Any(option =>
                                        String.Equals(option.Trim(), selectedValue, StringComparison.OrdinalIgnoreCase)))
                                    throw new Exception("Pilihan '" + selectedValue + "' pada " + itemLabel +
                                        " (IDItem " + itemId.ToString(CultureInfo.InvariantCulture) +
                                        ") tidak tersedia pada Master Checklist Version.");
                            }
                        }

                        syncStage = "preflight existing inspection";
                        DataTable existingRows = br.EQueryP(@"
SELECT InspectionID, InspectionNo, InspectionDate, CompanyID, LocationID,
       StartDateTime, EndDateTime, ReasonVoid, ReasonVoid1, ReasonVoid2, IsSubmitted
FROM dbo.PIP_T_Inspection
WHERE ClientInspectionID=@ClientInspectionID",
                            new SqlParameter[] { new SqlParameter("@ClientInspectionID", Limit(clientId, 36)) });
                        if (existingRows != null && existingRows.Rows.Count > 0)
                        {
                            DataRow existing = existingRows.Rows[0];
                            existingInspectionId = Convert.ToInt64(existing["InspectionID"]);
                            oldInspectionNo = Convert.ToString(existing["InspectionNo"]);
                            if (existing["InspectionDate"] != DBNull.Value) oldInspectionDate = Convert.ToDateTime(existing["InspectionDate"]);
                            oldCompanyId = Convert.ToString(existing["CompanyID"]);
                            oldLocationId = Convert.ToString(existing["LocationID"]);
                            inspectionNo = oldInspectionNo;

                            if (!isLightningInspection && existing["IsSubmitted"] != DBNull.Value &&
                                Convert.ToBoolean(existing["IsSubmitted"]))
                                throw new Exception("Inspection sudah disubmit dan terkunci sampai approver memprosesnya.");

                            // A voided inspection returns to DRAFT for correction, but its original
                            // work timestamps are historical data and must not be reset/overwritten.
                            if (!String.IsNullOrWhiteSpace(Convert.ToString(existing["ReasonVoid"])) ||
                                !String.IsNullOrWhiteSpace(Convert.ToString(existing["ReasonVoid1"])) ||
                                !String.IsNullOrWhiteSpace(Convert.ToString(existing["ReasonVoid2"])))
                            {
                                if (existing["StartDateTime"] == DBNull.Value)
                                    record["StartDateTime"] = null;
                                else
                                    record["StartDateTime"] = JToken.FromObject(Convert.ToDateTime(existing["StartDateTime"]));

                                if (existing["EndDateTime"] == DBNull.Value)
                                    record["EndDateTime"] = null;
                                else
                                    record["EndDateTime"] = JToken.FromObject(Convert.ToDateTime(existing["EndDateTime"]));
                            }
                            oldPhotoRows = br.EQueryP(@"
SELECT FileName, FileType, PhotoType, SeqNo
FROM dbo.PIP_T_InspectionPhoto
WHERE InspectionID=@InspectionID",
                                new SqlParameter[] { new SqlParameter("@InspectionID", existingInspectionId) });
                            if (oldPhotoRows == null)
                                throw new Exception("Could not load existing Inspection photo records before sync.");
                        }

                        string appRoot = (HttpContext.Current.Request.ApplicationPath ?? "").TrimEnd('/');
                        string siteOrigin = HttpContext.Current.Request.Url.GetLeftPart(UriPartial.Authority);
                        string inspectionApprovalUrl = siteOrigin + appRoot + "/Secure/inspection.aspx?type=approval";
                        SqlParameter[] commonParameters = new SqlParameter[]
                        {
                            new SqlParameter("@p_ClientInspectionID", Limit(clientId, 36)),
                            new SqlParameter("@p_CompanyID", companyId),
                            new SqlParameter("@p_LocationID", locationId),
                            new SqlParameter("@p_SectionID", sectionId),
                            new SqlParameter("@p_InspectionTypeCode", inspectionTypeCode),
                            new SqlParameter("@p_InspectionTypeDetailCode", inspectionTypeDetailCode),
                            new SqlParameter("@p_TenantID", tenantId),
                            new SqlParameter("@p_SuiteNo", suiteNo),
                            new SqlParameter("@p_ScheduledTime", Limit(TokenString(record, "ScheduledTime"), 5)),
                            new SqlParameter("@p_IDTemplate", TokenInt(record, "IDTemplate")),
                            new SqlParameter("@p_IDVersion", TokenInt(record, "IDVersion")),
                            new SqlParameter("@p_TemplateNo", Limit(TokenString(record, "TemplateNo"), 50)),
                            new SqlParameter("@p_TemplateVersion", Limit(TokenString(record, "TemplateVersion"), 10)),
                            new SqlParameter("@p_InspectionDate", inspectionDate),
                            new SqlParameter("@p_StartDateTime", ParseNullableDate(TokenString(record, "StartDateTime"))),
                            new SqlParameter("@p_EndDateTime", ParseNullableDate(TokenString(record, "EndDateTime"))),
                            new SqlParameter("@p_Status", status),
                            new SqlParameter("@p_Summary", Limit(TokenString(record, "Summary"), 500)),
                            new SqlParameter("@p_FollowUp", Limit(String.IsNullOrWhiteSpace(TokenString(record, "FollowUp")) ? "No Follow Up" : TokenString(record, "FollowUp"), 30)),
                            new SqlParameter("@p_FollowUpSection", Limit(TokenString(record, "FollowUpSection"), 10)),
                            new SqlParameter("@p_FollowUpRemark", Limit(TokenString(record, "FollowUpRemark"), 300)),
                            new SqlParameter("@p_InspectionAvailability", inspectionAvailability),
                            new SqlParameter("@p_InspectionExceptionReason", inspectionExceptionReason),
                            new SqlParameter("@p_UpdateUser", Limit(userId, 50)),
                            CreateInspectionGpsDecimalParameter("@p_GPSLatitude", TokenString(record, "GPSLatitude"), 10, 7),
                            CreateInspectionGpsDecimalParameter("@p_GPSLongitude", TokenString(record, "GPSLongitude"), 10, 7),
                            CreateInspectionGpsDecimalParameter("@p_GPSAccuracy", TokenString(record, "GPSAccuracy"), 10, 2),
                            CreateInspectionGpsDateParameter("@p_GPSCapturedAt", TokenString(record, "GPSCapturedAt"))
                        };
                        string procedureName;
                        var syncParameters = new List<SqlParameter>(commonParameters);
                        if (isLightningInspection)
                        {
                            syncStage = "execute Lightning inspection sync procedure";
                            procedureName = "spUTL_PIP_T_Inspection_Lightning_Sync";
                            syncParameters.Add(new SqlParameter("@p_ApprovalUrl", inspectionApprovalUrl));
                            syncParameters.Add(new SqlParameter("@p_Points", batchPoints));
                            syncParameters.Add(new SqlParameter("@p_Schedules", lightningSchedules));
                            syncParameters.Add(new SqlParameter("@p_Items", batchItems));
                            syncParameters.Add(new SqlParameter("@p_ItemValues", batchItemValues));
                        }
                        else if (isBatchInspection)
                        {
                            syncStage = "execute Batch inspection sync procedure";
                            procedureName = "spUTL_PIP_T_Inspection_Batch_Sync";
                            syncParameters.Add(new SqlParameter("@p_ApprovalUrl", inspectionApprovalUrl));
                            syncParameters.Add(new SqlParameter("@p_Points", batchPoints));
                            syncParameters.Add(new SqlParameter("@p_Items", batchItems));
                            syncParameters.Add(new SqlParameter("@p_ItemValues", batchItemValues));
                        }
                        else
                        {
                            syncStage = "execute Standard inspection sync procedure";
                            procedureName = "spUTL_PIP_T_Inspection_Sync";
                            syncParameters.Add(new SqlParameter("@p_Items", items));
                            syncParameters.Add(new SqlParameter("@p_ItemValues", itemValues));
                            syncParameters.Add(new SqlParameter("@p_InspectionMode", inspectionMode));
                            syncParameters.Add(new SqlParameter("@p_ApprovalUrl", inspectionApprovalUrl));
                        }

                        attemptedProcedureName = procedureName;
                        attemptedSyncParameters = syncParameters.ToArray();
                        syncStage = "save inspection and photos in one BRC transaction";
                        DataTable saved;
                        string requestedInspectionNo = inspectionNo;
                        var inspectionBr = new INSPEC.BRC.PIP_T_WO();
                        saved = inspectionBr.SyncInspection(
                            procedureName,
                            syncParameters.ToArray(),
                            companyId,
                            locationId,
                            inspectionDate,
                            requestedInspectionNo,
                            clientId,
                            incomingPhotos,
                            incomingBatchPhotos,
                            out inspectionNo);
                        transactionStatus = "COMMITTED";
                        syncStage = "read saved inspection identifiers";
                        long inspectionId = Convert.ToInt64(saved.Rows[0]["InspectionID"]);

                        /* Standard and Batch submit their workflow inside the same SQL transaction
                           as the inspection header and child data. No second EQueryP call is required. */

                        bool alreadySubmitted = saved.Columns.Contains("WorkflowStatus") &&
                            String.Equals(Convert.ToString(saved.Rows[0]["WorkflowStatus"]),
                                "ALREADY_SUBMITTED", StringComparison.OrdinalIgnoreCase);

                        /* SQL metadata has committed successfully. Old photo files can now be cleaned up safely.
                           Do not remove the persisted photos when Lightning reports an idempotent retry. */
                        if (!alreadySubmitted && oldPhotoRows != null && !String.IsNullOrWhiteSpace(oldInspectionNo))
                        {
                            foreach (DataRow oldPhoto in oldPhotoRows.Rows)
                            {
                                string oldName = Convert.ToString(oldPhoto["FileName"]);
                                string oldType = Convert.ToString(oldPhoto["FileType"]);
                                if (String.IsNullOrWhiteSpace(oldName) || String.IsNullOrWhiteSpace(oldType)) continue;
                                try
                                {
                                    string oldPath = GetInspectionPhotoPath(oldCompanyId, oldLocationId, oldInspectionDate, oldInspectionNo, oldName, oldType);
                                    if (File.Exists(oldPath)) File.Delete(oldPath);
                                }
                                catch (Exception cleanupError)
                                {
                                    System.Diagnostics.Trace.TraceWarning("Could not remove superseded Inspection photo file {0}: {1}", oldName, cleanupError.Message);
                                }
                            }
                        }

                        outcomes.Add(new
                        {
                            ClientInspectionID = clientId,
                            success = true,
                            InspectionID = inspectionId,
                            InspectionNo = saved.Columns.Contains("InspectionNo") && saved.Rows[0]["InspectionNo"] != DBNull.Value
                                ? Convert.ToString(saved.Rows[0]["InspectionNo"]) : inspectionNo,
                            message = ""
                        });
                    }

                }
                catch (Exception ex)
                {
                    if (ex.Data.Contains("InspectionTransactionStatus"))
                        transactionStatus = Convert.ToString(ex.Data["InspectionTransactionStatus"]);
                    WriteInspectionSyncError(syncStage, clientId, userId, record, ex,
                        attemptedProcedureName, attemptedSyncParameters, transactionStatus);
                    System.Diagnostics.Trace.TraceError("SyncInspections failed at stage '{0}' for ClientInspectionID={1}, userId={2}: {3}",
                        syncStage, clientId, userId, ex.ToString());
                    // Keep technical diagnostics in App_Data/server logs only.
                    // Browser responses must contain a clear, non-technical explanation.
                    string userMessage = GetInspectionSyncUserMessage(ex, syncStage);
                    string failureCode = GetInspectionSyncFailureCode(ex, syncStage);
                    string failureAction = GetInspectionSyncFailureAction(failureCode);

                    outcomes.Add(new
                    {
                        ClientInspectionID = clientId,
                        success = false,
                        InspectionID = 0,
                        InspectionNo = "",
                        message = userMessage,
                        reasonCode = failureCode,
                        action = failureAction,
                        returnedToDraft = true
                    });
                }
            }

            bool allSuccess = outcomes.All(x => Convert.ToBoolean(x.GetType().GetProperty("success").GetValue(x, null)));
            string emailCompanyId = records.OfType<JObject>()
                .Select(record => TokenString(record, "CompanyID"))
                .FirstOrDefault(value => !String.IsNullOrWhiteSpace(value)) ?? "";
            object emailDispatch;
            try { emailDispatch = DispatchInspectionEmailOutbox(20, userId, emailCompanyId); }
            catch (Exception emailError)
            {
                WriteInspectionSyncError("dispatch inspection email outbox", "", userId, null, emailError,
                    "", null, "NOT_APPLICABLE");
                emailDispatch = new { configured = false, error = emailError.Message };
            }
            return new { success = allSuccess, results = outcomes, emailDispatch = emailDispatch };
        }

        private static string GetInspectionSyncUserMessage(Exception error, string stage)
        {
            string diagnostic = error == null ? "" : error.ToString();
            string normalized = diagnostic.ToLowerInvariant();

            // A second device may submit the same inspection slot after the first device
            // has already saved it. Treat this as a normal data conflict, not a system error.
            bool duplicateInspection =
                normalized.Contains("an inspection already exists for this date") ||
                normalized.Contains("already exists for this date") ||
                (normalized.Contains("duplicate") && normalized.Contains("inspection") &&
                 (normalized.Contains("schedule") || normalized.Contains("template")));

            if (duplicateInspection && normalized.Contains("tenant") && normalized.Contains("suite"))
            {
                return "Konflik data: inspeksi untuk Tenant dan Suite yang sama sudah lebih dulu disimpan dari perangkat lain dengan jadwal dan template tersebut. Data dari perangkat ini belum masuk ke data utama dan tetap disimpan sebagai DRAFT.";
            }
            if (duplicateInspection)
            {
                return "Konflik data: inspeksi dengan pilihan, template, dan jadwal yang sama sudah lebih dulu disimpan dari perangkat lain. Data dari perangkat ini belum masuk ke data utama dan tetap disimpan sebagai DRAFT.";
            }

            string rootMessage = "";
            try
            {
                rootMessage = error == null || error.GetBaseException() == null
                    ? ""
                    : error.GetBaseException().Message ?? "";
            }
            catch { }

            string rootLower = rootMessage.ToLowerInvariant();

            if (rootLower.Contains("required option checklist item must be selected") ||
                rootLower.Contains("wajib dipilih sebelum inspection sync"))
            {
                return "Data wajib belum lengkap: ada item OPTION/Checklist yang sekarang diwajibkan oleh Master Template tetapi belum memiliki jawaban. " +
                       "Data inspeksi tetap disimpan sebagai DRAFT. Buka Draft, lengkapi item yang wajib, lalu Sync ulang.";
            }

            if (rootLower.Contains("wajib diisi sebelum inspection sync"))
            {
                return "Data wajib belum lengkap: ada bagian inspeksi yang diwajibkan oleh Master Template tetapi belum terisi. " +
                       "Data inspeksi tetap disimpan sebagai DRAFT. Buka Draft, lengkapi data yang wajib, lalu Sync ulang.";
            }

            bool templateChanged =
                rootLower.Contains("template_detail_mismatch:") ||
                rootLower.Contains("inspection detail tidak sesuai dengan batasan inspection detail pada master template") ||
                rootLower.Contains("inspection type detail tidak ditemukan atau sudah tidak aktif") ||
                rootLower.Contains("tidak tersedia pada master checklist version") ||
                rootLower.Contains("tidak tersedia di master version") ||
                rootLower.Contains("inspection mode pada perangkat tidak sesuai dengan konfigurasi master inspection type") ||
                rootLower.Contains("inspection point mode pada perangkat tidak sesuai dengan konfigurasi master inspection type") ||
                rootLower.Contains("schedule selection pada perangkat tidak sesuai dengan konfigurasi master inspection type") ||
                rootLower.Contains("konfigurasi standard tidak boleh memiliki inspectionpointmode") ||
                rootLower.Contains("konfigurasi batch harus memiliki inspectionpointmode") ||
                rootLower.Contains("dynamic motor harus menggunakan batch / dynamic / param") ||
                rootLower.Contains("lightning daily harus menggunakan batch / map / inspect");

            if (templateChanged)
            {
                string detail = IsInspectionSyncTechnicalMessage(rootMessage) ? "" : Limit(rootMessage, 450);
                return "Master Template/Inspection Type di server sudah berubah atau tidak lagi sesuai dengan data inspeksi di perangkat. " +
                       (String.IsNullOrWhiteSpace(detail) ? "" : "Detail: " + detail + " ") +
                       "Data inspeksi tetap disimpan sebagai DRAFT. Periksa kembali checklist dengan Master Template terbaru, lalu Submit dan Sync ulang.";
            }

            if (rootLower.Contains("belongs to another employee"))
                return "Data inspeksi ini bukan milik akun teknisi yang sedang digunakan. Data lokal tetap disimpan sebagai DRAFT; gunakan akun teknisi yang membuat inspeksi tersebut.";

            if (rootLower.Contains("only completed inspections"))
                return "Inspeksi belum selesai. Data tetap disimpan sebagai DRAFT. Selesaikan pemeriksaan terlebih dahulu, lalu Submit dan Sync ulang.";

            if (rootLower.Contains("tenant id") && rootLower.Contains("suite no"))
                return "Data Tenant/Suite tidak sesuai dengan Master Lease saat ini. Data inspeksi tetap disimpan sebagai DRAFT. Periksa kembali Tenant dan Suite, lalu Sync ulang.";

            if (rootLower.Contains("not authorized") || rootLower.Contains("unauthorized") ||
                rootLower.Contains("menu_20021") || rootLower.Contains("menu_20022"))
            {
                return "Akun saat ini tidak memiliki otorisasi yang diperlukan untuk mengirim inspeksi ini. Data tetap disimpan sebagai DRAFT dan tidak dihapus dari perangkat.";
            }

            // Do not expose SQL messages, procedure names, stack traces, or transaction details.
            return "Inspeksi belum berhasil disinkronkan karena server belum dapat menerima data tersebut. " +
                   "Data tetap tersimpan sebagai DRAFT di perangkat ini. Periksa koneksi, buka Draft untuk melihat detail, lalu coba Submit dan Sync kembali. Jika tetap gagal, hubungi SPV.";
        }

        private static bool IsInspectionSyncTechnicalMessage(string message)
        {
            string normalized = (message ?? "").ToLowerInvariant();
            string[] markers = {
                "system.exception", "sqlexception", "uncommittable transaction",
                "stack trace", "procedure", " at inspec.", " at system.", "sql server",
                "incorrect syntax", "violation of", "deadlock", "timeout expired"
            };
            return markers.Any(marker => normalized.Contains(marker));
        }

        private static string GetInspectionSyncFailureCode(Exception error, string stage)
        {
            string message = error == null ? "" : error.ToString();
            string normalized = message.ToLowerInvariant();

            if (normalized.Contains("an inspection already exists for this date") ||
                normalized.Contains("already exists for this date") ||
                (normalized.Contains("duplicate") && normalized.Contains("inspection")))
                return "DATA_CONFLICT";

            if (normalized.Contains("required option checklist item must be selected") ||
                normalized.Contains("wajib dipilih sebelum inspection sync") ||
                normalized.Contains("wajib diisi sebelum inspection sync"))
                return "REQUIRED_DATA_MISSING";

            if (normalized.Contains("template_detail_mismatch:") ||
                normalized.Contains("inspection detail tidak sesuai dengan batasan inspection detail pada master template") ||
                normalized.Contains("inspection type detail tidak ditemukan atau sudah tidak aktif") ||
                normalized.Contains("tidak tersedia pada master checklist version") ||
                normalized.Contains("tidak tersedia di master version") ||
                normalized.Contains("inspection mode pada perangkat tidak sesuai dengan konfigurasi master inspection type") ||
                normalized.Contains("inspection point mode pada perangkat tidak sesuai dengan konfigurasi master inspection type") ||
                normalized.Contains("schedule selection pada perangkat tidak sesuai dengan konfigurasi master inspection type") ||
                normalized.Contains("konfigurasi standard tidak boleh memiliki inspectionpointmode") ||
                normalized.Contains("konfigurasi batch harus memiliki inspectionpointmode") ||
                normalized.Contains("dynamic motor harus menggunakan batch / dynamic / param") ||
                normalized.Contains("lightning daily harus menggunakan batch / map / inspect"))
                return "TEMPLATE_CHANGED";

            if (normalized.Contains("belongs to another employee") ||
                normalized.Contains("not authorized") || normalized.Contains("unauthorized") ||
                normalized.Contains("menu_20021") || normalized.Contains("menu_20022"))
                return "AUTHORIZATION";

            if (normalized.Contains("tenant id") && normalized.Contains("suite no"))
                return "MASTER_DATA_CHANGED";

            if (stage != null && stage.ToLowerInvariant().Contains("photo"))
                return "PHOTO_ERROR";

            return "SYNC_ERROR";
        }

        private static string GetInspectionSyncFailureAction(string failureCode)
        {
            switch ((failureCode ?? "").ToUpperInvariant())
            {
                case "DATA_CONFLICT":
                    return "Periksa detail konflik pada Draft. Jangan hapus Draft jika data server belum diverifikasi.";
                case "TEMPLATE_CHANGED":
                    return "Buka Draft, periksa checklist terhadap Master Template terbaru, lengkapi/perbaiki data, lalu Submit dan Sync ulang.";
                case "REQUIRED_DATA_MISSING":
                    return "Buka Draft, lengkapi semua item/data yang diwajibkan, lalu Submit dan Sync ulang.";
                case "MASTER_DATA_CHANGED":
                    return "Periksa kembali Tenant/Suite atau master terkait, lalu Submit dan Sync ulang.";
                case "AUTHORIZATION":
                    return "Pastikan login dan akses menu sesuai. Data tetap berada di perangkat.";
                case "PHOTO_ERROR":
                    return "Periksa foto wajib di Draft, pastikan foto masih tersedia, lalu Sync ulang.";
                default:
                    return "Buka Draft untuk melihat detail, perbaiki data bila diperlukan, lalu Submit dan Sync ulang.";
            }
        }

        private static string GetInspectionSyncLogField(JObject record, string field, int maxLength)
        {
            if (record == null) return "";
            string value = TokenString(record, field) ?? "";
            value = value.Replace("\r", " ").Replace("\n", " ").Trim();
            return Limit(value, maxLength);
        }

        private static bool IsInspectionTemplateRecoveryError(Exception error)
        {
            string message = error == null ? "" : error.ToString();
            string normalized = message.ToLowerInvariant();
            string[] markers = {
                "required option checklist item must be selected",
                "wajib dipilih sebelum inspection sync",
                "wajib diisi sebelum inspection sync",
                "tidak tersedia pada master checklist version",
                "tidak tersedia di master version",
                "template_detail_mismatch:",
                "inspection detail tidak sesuai dengan batasan inspection detail pada master template",
                "inspection type detail tidak ditemukan atau sudah tidak aktif",
                "inspection mode pada perangkat tidak sesuai dengan konfigurasi master inspection type",
                "inspection point mode pada perangkat tidak sesuai dengan konfigurasi master inspection type",
                "schedule selection pada perangkat tidak sesuai dengan konfigurasi master inspection type",
                "konfigurasi standard tidak boleh memiliki inspectionpointmode",
                "konfigurasi batch harus memiliki inspectionpointmode",
                "dynamic motor harus menggunakan batch / dynamic / param",
                "lightning daily harus menggunakan batch / map / inspect"
            };
            return markers.Any(marker => normalized.Contains(marker));
        }

        private static string GetInspectionSyncErrorCategory(string stage, Exception error)
        {
            string message = error == null ? "" : error.ToString();
            string normalized = message.ToLowerInvariant();
            string stageText = (stage ?? "").ToLowerInvariant();
            if (normalized.Contains("already exists for this date") ||
                (normalized.Contains("duplicate") && normalized.Contains("inspection")))
                return "DUPLICATE";
            if (error is SqlException || (error != null && error.GetBaseException() is SqlException))
                return "SQL";
            if (stageText.Contains("photo") || normalized.Contains("photo"))
                return "PHOTO";
            if (stageText.Contains("transaction") || normalized.Contains("rollback") ||
                normalized.Contains("commit"))
                return "TRANSACTION";
            return "VALIDATION_OR_APPLICATION";
        }

        private static string BuildInspectionRepeatPayloadDiagnostics(SqlParameter[] parameters)
        {
            try
            {
                if (parameters == null) return "(No parameters captured.)";
                SqlParameter itemsParameter = parameters.FirstOrDefault(p => p != null && String.Equals(p.ParameterName, "@p_Items", StringComparison.OrdinalIgnoreCase));
                DataTable items = itemsParameter == null ? null : itemsParameter.Value as DataTable;
                if (items == null) return "(No @p_Items DataTable captured.)";
                string[] requiredColumns = { "C1", "C2", "C3", "C7" };
                if (requiredColumns.Any(column => !items.Columns.Contains(column))) return "(Unexpected @p_Items column layout.)";
                var lines = new List<string>();
                int repeatCount = 0;
                for (int rowIndex = 0; rowIndex < items.Rows.Count; rowIndex++)
                {
                    DataRow row = items.Rows[rowIndex];
                    string itemType = Convert.ToString(row["C3"], CultureInfo.InvariantCulture).Trim();
                    if (!String.Equals(itemType, "REPEAT", StringComparison.OrdinalIgnoreCase)) continue;
                    repeatCount++;
                    if (lines.Count < 100)
                    {
                        string label = Convert.ToString(row["C2"], CultureInfo.InvariantCulture).Replace("\r", " ").Replace("\n", " ");
                        lines.Add(String.Format(CultureInfo.InvariantCulture, "Row={0}; IDItem={1}; ItemLabel={2}; ItemType={3}; DisplayOrder={4}", rowIndex,
                            Convert.ToString(row["C1"], CultureInfo.InvariantCulture), label, itemType, Convert.ToString(row["C7"], CultureInfo.InvariantCulture)));
                    }
                }
                if (repeatCount == 0) return "No REPEAT rows found in @p_Items. Total item rows=" + items.Rows.Count.ToString(CultureInfo.InvariantCulture) + ".";
                return "REPEAT row count=" + repeatCount.ToString(CultureInfo.InvariantCulture) + "; total item rows=" + items.Rows.Count.ToString(CultureInfo.InvariantCulture) +
                    Environment.NewLine + String.Join(Environment.NewLine, lines.ToArray()) +
                    (repeatCount > lines.Count ? Environment.NewLine + "[" + (repeatCount - lines.Count).ToString(CultureInfo.InvariantCulture) + " additional REPEAT rows omitted]" : "");
            }
            catch (Exception diagnosticError) { return "(Unable to build REPEAT payload diagnostics: " + diagnosticError.Message + ")"; }
        }
        private static string FormatInspectionSyncParameter(SqlParameter parameter)
        {
            if (parameter == null) return "(null parameter)";
            object value = parameter.Value;
            string formatted;
            if (value == null || value == DBNull.Value)
                formatted = "NULL";
            else if (value is DataTable)
            {
                DataTable table = (DataTable)value;
                var tableLog = new StringBuilder();
                tableLog.AppendFormat(CultureInfo.InvariantCulture,
                    "[TABLE rows={0}, columns={1}: {2}]",
                    table.Rows.Count, table.Columns.Count,
                    String.Join(",", table.Columns.Cast<DataColumn>().Select(column => column.ColumnName).ToArray()));
                int loggedRows = Math.Min(table.Rows.Count, 100);
                for (int rowIndex = 0; rowIndex < loggedRows; rowIndex++)
                {
                    tableLog.AppendLine();
                    tableLog.Append("  Row ").Append(rowIndex.ToString(CultureInfo.InvariantCulture)).Append(": ");
                    for (int columnIndex = 0; columnIndex < table.Columns.Count; columnIndex++)
                    {
                        if (columnIndex > 0) tableLog.Append(" | ");
                        string columnName = table.Columns[columnIndex].ColumnName ?? "";
                        string columnLower = columnName.ToLowerInvariant();
                        object cell = table.Rows[rowIndex][columnIndex];
                        string cellText = cell == null || cell == DBNull.Value
                            ? "NULL" : Convert.ToString(cell, CultureInfo.InvariantCulture);
                        if (columnLower.Contains("password") || columnLower.Contains("secret") ||
                            columnLower.Contains("token") || columnLower.Contains("photo") ||
                            columnLower.Contains("image") || columnLower.Contains("binary"))
                            cellText = "[REDACTED]";
                        cellText = (cellText ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
                        if (cellText.Length > 300) cellText = cellText.Substring(0, 300) + "...[TRUNCATED]";
                        tableLog.Append(columnName).Append("=").Append(cellText);
                    }
                    if (tableLog.Length > 18000)
                    {
                        tableLog.AppendLine().Append("  [TABLE LOG TRUNCATED]");
                        break;
                    }
                }
                if (table.Rows.Count > loggedRows)
                    tableLog.AppendLine().Append("  [").Append((table.Rows.Count - loggedRows).ToString(CultureInfo.InvariantCulture))
                        .Append(" additional rows omitted]");
                formatted = tableLog.ToString();
            }
            else if (value is byte[])
                formatted = "[BINARY length=" + ((byte[])value).Length.ToString(CultureInfo.InvariantCulture) + "]";
            else
                formatted = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";

            // Do not write credentials, tokens, or binary/photo payloads to the diagnostic log.
            string parameterName = parameter.ParameterName ?? "";
            string lowerName = parameterName.ToLowerInvariant();
            if (lowerName.Contains("password") || lowerName.Contains("secret") ||
                lowerName.Contains("token") || lowerName.Contains("authorization"))
                formatted = "[REDACTED]";
            formatted = formatted.Replace("\r", " ").Replace("\n", " ").Trim();
            if (formatted.Length > 2000) formatted = formatted.Substring(0, 2000) + "...[TRUNCATED]";
            return String.Format(CultureInfo.InvariantCulture, "{0} ({1}) = {2}",
                parameterName, parameter.SqlDbType, formatted);
        }

        private static string GetInspectionSqlErrorDetails(Exception error)
        {
            var details = new StringBuilder();
            Exception current = error;
            int depth = 0;
            while (current != null && depth < 12)
            {
                SqlException sql = current as SqlException;
                if (sql != null)
                {
                    foreach (SqlError item in sql.Errors)
                    {
                        details.AppendFormat(CultureInfo.InvariantCulture,
                            "SQL Number: {0}; State: {1}; Class: {2}; Procedure: {3}; Line: {4}; Message: {5}{6}",
                            item.Number, item.State, item.Class, item.Procedure, item.LineNumber,
                            item.Message, Environment.NewLine);
                    }
                }
                current = current.InnerException;
                depth++;
            }
            return details.ToString();
        }

        private static void WriteInspectionSyncError(
            string stage,
            string clientInspectionId,
            string userId,
            JObject record,
            Exception error,
            string procedureName,
            SqlParameter[] parameters,
            string transactionStatus)
        {
            try
            {
                HttpContext context = HttpContext.Current;
                if (context == null || context.Server == null)
                    return;

                string appDataPath = context.Server.MapPath("~/App_Data");
                if (String.IsNullOrWhiteSpace(appDataPath))
                    return;

                Directory.CreateDirectory(appDataPath);
                string logPath = Path.Combine(appDataPath, "submit.log");
                string recordContext = String.Format(
                    CultureInfo.InvariantCulture,
                    "CompanyID: {0}{10}LocationID: {1}{10}SectionID: {2}{10}InspectionTypeCode: {3}{10}InspectionTypeDetailCode: {4}{10}TenantID: {5}{10}SuiteNo: {6}{10}ScheduledTime: {7}{10}IDTemplate: {8}{10}InspectionDate: {9}{10}InspectionMode: {11}{10}ScheduleSelectionMode: {12}{10}InspectionPointMode: {13}{10}ServerDatabaseName: {14}{10}ServerIsTenantInspection: {15}",
                    GetInspectionSyncLogField(record, "CompanyID", 10),
                    GetInspectionSyncLogField(record, "LocationID", 3),
                    GetInspectionSyncLogField(record, "SectionID", 10),
                    GetInspectionSyncLogField(record, "InspectionTypeCode", 10),
                    GetInspectionSyncLogField(record, "InspectionTypeDetailCode", 20),
                    GetInspectionSyncLogField(record, "TenantID", 10),
                    GetInspectionSyncLogField(record, "SuiteNo", 10),
                    GetInspectionSyncLogField(record, "ScheduledTime", 20),
                    GetInspectionSyncLogField(record, "IDTemplate", 20),
                    GetInspectionSyncLogField(record, "InspectionDate", 30),
                    Environment.NewLine,
                    GetInspectionSyncLogField(record, "InspectionMode", 20),
                    GetInspectionSyncLogField(record, "ScheduleSelectionMode", 20),
                    GetInspectionSyncLogField(record, "InspectionPointMode", 20),
                    GetInspectionSyncLogField(record, "_ServerDatabaseName", 128),
                    GetInspectionSyncLogField(record, "_ServerIsTenantInspection", 1));

                DateTime jakartaNow = TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.UtcNow,
                    TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"));

                string parameterDetails = parameters == null || parameters.Length == 0
                    ? "(No stored-procedure parameters captured.)"
                    : String.Join(Environment.NewLine,
                        parameters.Select(FormatInspectionSyncParameter).ToArray());
                string sqlDetails = GetInspectionSqlErrorDetails(error);
                string recoveryAction = IsInspectionTemplateRecoveryError(error)
                    ? "Status inspeksi dikembalikan ke DRAFT oleh client setelah sync ditolak karena Master Template/Inspection Type tidak sesuai. SyncStatus dikembalikan ke PENDING untuk diperiksa dan diperbaiki."
                    : "Tidak ada recovery ke DRAFT oleh mekanisme Template Recovery.";
                string entry = String.Format(
                    CultureInfo.InvariantCulture,
                    "===== {0:yyyy-MM-dd HH:mm:ss.fff} WIB (Asia/Jakarta) ====={1}Category: {2}{1}Stage: {3}{1}ClientInspectionID: {4}{1}UserID: {5}{1}Procedure: {6}{1}TransactionStatus: {7}{1}RecoveryAction: {8}{1}Record Context:{1}{9}{1}Stored Procedure Parameters:{1}{10}{1}REPEAT Payload Diagnostics:{1}{13}{1}{11}Exception:{1}{12}{1}{1}",
                    jakartaNow,
                    Environment.NewLine,
                    GetInspectionSyncErrorCategory(stage, error),
                    stage ?? "",
                    clientInspectionId ?? "",
                    userId ?? "",
                    procedureName ?? "",
                    transactionStatus ?? "UNKNOWN",
                    recoveryAction,
                    recordContext,
                    parameterDetails,
                    String.IsNullOrWhiteSpace(sqlDetails) ? "" : "SQL Server Errors:" + Environment.NewLine + sqlDetails,
                    error == null ? "(no exception details)" : error.ToString(),
                    BuildInspectionRepeatPayloadDiagnostics(parameters));

                lock (typeof(inspection))
                {
                    File.AppendAllText(logPath, entry, Encoding.UTF8);
                }
            }
            catch (Exception logError)
            {
                System.Diagnostics.Trace.TraceError(
                    "Unable to write App_Data/submit.log: {0}",
                    logError.ToString());
            }
        }

        private static string GetInspectionPhotoFolder(string companyId, string locationId, DateTime inspectionDate, string inspectionNo)
        {
            if (String.IsNullOrWhiteSpace(companyId) || String.IsNullOrWhiteSpace(locationId) || String.IsNullOrWhiteSpace(inspectionNo) ||
                !String.Equals(Path.GetFileName(companyId), companyId, StringComparison.Ordinal) ||
                !String.Equals(Path.GetFileName(locationId), locationId, StringComparison.Ordinal) ||
                !String.Equals(Path.GetFileName(inspectionNo), inspectionNo, StringComparison.Ordinal))
                throw new Exception("Invalid Inspection photo folder identity.");

            HttpContext context = HttpContext.Current;
            if (context == null || context.Request == null)
                throw new InvalidOperationException("HTTP request context is unavailable while preparing Inspection photo storage.");
            string appPath = context.Request.ApplicationPath ?? "";
            string appId = PB.AppID ?? "";
            string root = appPath.Replace("/", "");
            if (!String.IsNullOrEmpty(appId)) root = root.Replace(appId, "PIP");
            string webFolder = PB.Path_WebFolder1;
            if (String.IsNullOrWhiteSpace(webFolder))
                throw new InvalidOperationException("PB.Path_WebFolder1 is empty; Inspection photo storage root is not configured.");
            return Path.Combine(webFolder, root, "PIP_T_Inspection",
                companyId + "_" + locationId,
                inspectionDate.ToString("yyyyMM", CultureInfo.InvariantCulture),
                inspectionNo);
        }

        private static string GetInspectionPhotoPath(string companyId, string locationId, DateTime inspectionDate, string inspectionNo, string fileName, string fileType)
        {
            if (String.IsNullOrWhiteSpace(fileName) || String.IsNullOrWhiteSpace(fileType) ||
                !String.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal) ||
                !String.Equals(Path.GetFileName(fileType), fileType, StringComparison.Ordinal))
                throw new Exception("Invalid Inspection photo filename.");
            return Path.Combine(GetInspectionPhotoFolder(companyId, locationId, inspectionDate, inspectionNo), fileName + "." + fileType);
        }

        private static string GetInspectionPhotoDataUrl(string companyId, string locationId, DateTime inspectionDate, string inspectionNo, string fileName, string fileType)
        {
            string path = GetInspectionPhotoPath(companyId, locationId, inspectionDate, inspectionNo, fileName, fileType);
            if (!File.Exists(path)) return "";
            byte[] bytes = File.ReadAllBytes(path);
            string mime = "image/jpeg";
            switch ((fileType ?? "").ToLowerInvariant())
            {
                case "png": mime = "image/png"; break;
                case "webp": mime = "image/webp"; break;
                case "gif": mime = "image/gif"; break;
            }
            return "data:" + mime + ";base64," + Convert.ToBase64String(bytes);
        }

        [WebMethod]
        public static object GetInspectionRepeatMtd(string employeeId, string companyId, string locationId,
            string inspectionTypeCode, string inspectionTypeDetailCode,
            int idItem, int startRepeatId, int stopRepeatId, string inspectionDate, long inspectionId)
        {
            employeeId = GFC.RequireMenuEmployee("20021");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            if (String.IsNullOrWhiteSpace(companyId) || String.IsNullOrWhiteSpace(locationId) ||
                String.IsNullOrWhiteSpace(inspectionTypeCode) || String.IsNullOrWhiteSpace(inspectionTypeDetailCode) ||
                idItem <= 0 || startRepeatId <= 0 || stopRepeatId <= 0 || startRepeatId == stopRepeatId ||
                inspectionId < 0)
                throw new HttpException(400, "Invalid REPEAT MTD request.");

            DateTime parsedInspectionDate = ParseDate(inspectionDate, DateTime.Today).Date;
            using (var br = new WAL.BR.CF())
            {
                DataTable configuredFields = br.EQueryP(@"
SELECT F1.FieldType AS CalculationType
FROM dbo.PIP_M_CheckListWOPM_ItemRepeat R
INNER JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=R.IDItem AND I.ItemType='REPEAT'
INNER JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F1 ON F1.IDItem=R.IDItem AND F1.IDRepeat=@StartRepeatID
INNER JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F2 ON F2.IDItem=R.IDItem AND F2.IDRepeat=@StopRepeatID
WHERE R.IDItem=@IDItem
  AND R.IsCalculateVarMtd=1
  AND F1.DisplayOrder<F2.DisplayOrder
  AND F1.FieldType=F2.FieldType
  AND F1.FieldType IN ('NUMBER','TIME')",
                    new SqlParameter[] {
                        new SqlParameter("@IDItem", idItem),
                        new SqlParameter("@StartRepeatID", startRepeatId),
                        new SqlParameter("@StopRepeatID", stopRepeatId)
                    });
                if (configuredFields == null || configuredFields.Rows.Count != 1)
                    throw new HttpException(400, "REPEAT calculation configuration is invalid.");

                string calculationType = Convert.ToString(configuredFields.Rows[0]["CalculationType"]).Trim().ToUpperInvariant();
                string varianceExpression = calculationType == "TIME"
                    ? @"CASE
                            WHEN LEN(V.StartValue)=5 AND V.StartValue LIKE '[0-2][0-9]:[0-5][0-9]'
                             AND LEFT(V.StartValue,2) BETWEEN '00' AND '23'
                             AND LEN(V.StopValue)=5 AND V.StopValue LIKE '[0-2][0-9]:[0-5][0-9]'
                             AND LEFT(V.StopValue,2) BETWEEN '00' AND '23'
                            THEN CONVERT(DECIMAL(18,4),
                                CASE WHEN (CONVERT(INT,LEFT(V.StopValue,2))*60+CONVERT(INT,RIGHT(V.StopValue,2))) >=
                                          (CONVERT(INT,LEFT(V.StartValue,2))*60+CONVERT(INT,RIGHT(V.StartValue,2)))
                                     THEN (CONVERT(INT,LEFT(V.StopValue,2))*60+CONVERT(INT,RIGHT(V.StopValue,2))) -
                                          (CONVERT(INT,LEFT(V.StartValue,2))*60+CONVERT(INT,RIGHT(V.StartValue,2)))
                                     ELSE (CONVERT(INT,LEFT(V.StopValue,2))*60+CONVERT(INT,RIGHT(V.StopValue,2))) + 1440 -
                                          (CONVERT(INT,LEFT(V.StartValue,2))*60+CONVERT(INT,RIGHT(V.StartValue,2)))
                                END)
                        END"
                    : @"CASE WHEN ISNUMERIC(V.StartValue)=1 AND ISNUMERIC(V.StopValue)=1
                             THEN CONVERT(DECIMAL(18,4),
                                  CONVERT(DECIMAL(18,4),V.StopValue)-CONVERT(DECIMAL(18,4),V.StartValue))
                        END";

                string sql = @"
SELECT ISNULL(SUM(InspectionVariance.VarianceValue),CONVERT(DECIMAL(18,4),0)) AS MtdBase
FROM
(
    SELECT R.InspectionID, SUM(" + varianceExpression + @") AS VarianceValue
    FROM dbo.PIP_T_InspectionResult R
    INNER JOIN dbo.PIP_T_Inspection H ON H.InspectionID=R.InspectionID
    INNER JOIN dbo.PIP_T_InspectionResultValue SV
        ON SV.InspectionID=R.InspectionID
       AND SV.InspectionResultSeqNo=R.SeqNo
       AND SV.FieldName=@StartFieldName
    INNER JOIN dbo.PIP_T_InspectionResultValue EV
        ON EV.InspectionID=R.InspectionID
       AND EV.InspectionResultSeqNo=R.SeqNo
       AND EV.ObjectIndex=SV.ObjectIndex
       AND EV.FieldName=@StopFieldName
    CROSS APPLY
    (
        SELECT LTRIM(RTRIM(ISNULL(SV.Value,''))) AS StartValue,
               LTRIM(RTRIM(ISNULL(EV.Value,''))) AS StopValue
    ) V
    WHERE R.IDItem=@IDItem
      AND H.CompanyID=@CompanyID
      AND H.LocationID=@LocationID
      AND H.InspectionTypeCode=@InspectionTypeCode
      AND H.InspectionTypeDetailCode=@InspectionTypeDetailCode
      AND ISNULL(H.IsActive,1)=1
      AND ISNULL(H.IsApproved,0)=1
      AND (@CurrentInspectionID<=0 OR H.InspectionID<>@CurrentInspectionID)
      AND ISNULL(LTRIM(RTRIM(H.ReasonVoid)),'')=''
      AND ISNULL(LTRIM(RTRIM(H.ReasonVoid1)),'')=''
      AND ISNULL(LTRIM(RTRIM(H.ReasonVoid2)),'')=''
      AND H.InspectionDate>=@MonthStart
      AND H.InspectionDate<@NextDay
    GROUP BY R.InspectionID
) InspectionVariance";
                DataTable result = br.EQueryP(sql, new SqlParameter[] {
                    new SqlParameter("@IDItem", idItem),
                    new SqlParameter("@StartFieldName", startRepeatId.ToString(CultureInfo.InvariantCulture)),
                    new SqlParameter("@StopFieldName", stopRepeatId.ToString(CultureInfo.InvariantCulture)),
                    new SqlParameter("@CompanyID", companyId),
                    new SqlParameter("@LocationID", locationId),
                    new SqlParameter("@InspectionTypeCode", inspectionTypeCode.Trim()),
                    new SqlParameter("@InspectionTypeDetailCode", inspectionTypeDetailCode.Trim()),
                    new SqlParameter("@CurrentInspectionID", inspectionId),
                    new SqlParameter("@MonthStart", new DateTime(parsedInspectionDate.Year, parsedInspectionDate.Month, 1)),
                    new SqlParameter("@NextDay", parsedInspectionDate.AddDays(1))
                });
                decimal mtdBase = result != null && result.Rows.Count > 0 && result.Rows[0]["MtdBase"] != DBNull.Value
                    ? Convert.ToDecimal(result.Rows[0]["MtdBase"], CultureInfo.InvariantCulture)
                    : 0m;
                return new { success = true, mtdBase = mtdBase, calculationType = calculationType };
            }
        }

        [WebMethod]
        public static object CheckInspectionDuplicate(string employeeId, string companyId, string locationId,
            string sectionId, string inspectionTypeCode, string inspectionTypeDetailCode,
            string scheduledTime, int templateId, string inspectionDate, string tenantId, string suiteNo)
        {
            employeeId = GFC.RequireMenuEmployee("20021");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            if (String.IsNullOrWhiteSpace(employeeId) || String.IsNullOrWhiteSpace(companyId) || String.IsNullOrWhiteSpace(locationId))
                throw new HttpException(400, "Employee, company, and location are required.");

            using (var br = new WAL.BR.CF())
            {
                DataTable modeRow = br.EQueryP(@"
SELECT ISNULL(NULLIF(InspectionMode,''),'STANDARD') InspectionMode
FROM dbo.PIP_M_InspectionType
WHERE InspectionTypeCode=@InspectionTypeCode AND SectionID=@SectionID AND IsActive=1",
                    new SqlParameter[] {
                        new SqlParameter("@InspectionTypeCode", inspectionTypeCode),
                        new SqlParameter("@SectionID", sectionId)
                    });
                string inspectionMode = modeRow != null && modeRow.Rows.Count > 0
                    ? Convert.ToString(modeRow.Rows[0]["InspectionMode"]).Trim().ToUpperInvariant()
                    : "STANDARD";
                bool isStandardInspection = inspectionMode != "BATCH";
                string sectionList = isStandardInspection
                    ? GetInspectionEmployeeSectionList(employeeId)
                    : GFC.GetEmployeeSection(employeeId);
                DataTable auth = br.EQueryP(@"
SELECT @SectionList Section, CASE WHEN EXISTS (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo', @EmployeeID, '') AM WHERE AM.MenuID='20021') THEN 1 ELSE 0 END IsWO
FROM dbo.SysWebUser SU

WHERE SU.EmployeeID=@EmployeeID AND SU.IsActive=1
  AND (
      EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
              WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                AND C.CompanyID=@CompanyID AND C.LocationID=@LocationID)
      OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip', SU.EmployeeID, '') L
                 WHERE L.CompanyID=@CompanyID AND L.LocationID=@LocationID)
  )",
                    new SqlParameter[] {
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@SectionList", sectionList),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });

                if (auth.Rows.Count == 0 || !Convert.ToBoolean(auth.Rows[0]["IsWO"]))
                    throw new HttpException(403, "This account is not authorized for Inspection entry.");

                var sections = auth.Rows[0]["Section"].ToString()
                    .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
                if (!sections.Contains(sectionId, StringComparer.OrdinalIgnoreCase))
                    throw new HttpException(403, "This inspection section is not assigned to the current employee.");

                DataTable templateAccess = br.EQueryP(@"
SELECT 1
FROM dbo.PIP_M_CheckListWOPM T
WHERE T.IDTemplate=@IDTemplate
  AND T.SectionID=@SectionID
  AND ISNULL(T.TemplateType,'W')='I'
  AND (ISNULL(T.CompanyScope,'S')='A'
       OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%'))
  AND (ISNULL(T.EmployeeList,'')=''
       OR (';' + ISNULL(T.EmployeeList,'') + ';' LIKE '%;' + @EmployeeID + ';%'))
  AND
      (
          @IsStandardInspection=0
          OR EXISTS
             (SELECT 1 FROM dbo.M_HRD_Employee E
              WHERE E.EmployeeID=@EmployeeID
                AND ISNULL(E.TerminationDate,'')=''
                AND (E.SectionID=@SectionID OR EXISTS (SELECT 1 FROM dbo.PIP_M_Section PS WHERE PS.SectionID=@SectionID AND LTRIM(RTRIM(ISNULL(PS.ProfitCenterNo,'')))=LTRIM(RTRIM(ISNULL(E.ProfitCenterNo,'')))))
                AND (ISNULL(T.CompanyScope,'S')='A' OR E.CompanyID=@CompanyID))
      )",
                    new SqlParameter[] {
new SqlParameter("@IDTemplate", templateId),
                        new SqlParameter("@SectionID", sectionId),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId),
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@IsStandardInspection", isStandardInspection ? 1 : 0)
                    });
                if (templateAccess.Rows.Count == 0)
                    throw new HttpException(403, "This employee is not assigned to the selected Inspection template and company/location.");

                DataTable tenantDetail = br.EQueryP(@"
SELECT ISNULL(IsTenantInspection,0) IsTenantInspection
FROM dbo.PIP_M_InspectionTypeDetail
WHERE InspectionTypeCode=@InspectionTypeCode
  AND InspectionTypeDetailCode=@InspectionTypeDetailCode
  AND CompanyID=@CompanyID AND LocationID=@LocationID AND IsActive=1",
                    new SqlParameter[] {
                        new SqlParameter("@InspectionTypeCode", inspectionTypeCode),
                        new SqlParameter("@InspectionTypeDetailCode", inspectionTypeDetailCode),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
                if (tenantDetail == null || tenantDetail.Rows.Count == 0)
                    throw new HttpException(404, "Inspection Type Detail is not active for this company/location.");
                bool isTenantInspection = Convert.ToBoolean(tenantDetail.Rows[0]["IsTenantInspection"]);
                tenantId = Limit(tenantId, 10).Trim();
                suiteNo = Limit(suiteNo, 10).Trim();
                if (isTenantInspection)
                {
                    if (tenantId == "" || suiteNo == "")
                        throw new HttpException(400, "Tenant ID and Suite No are required.");
                    DataTable validTenantSuite = br.EQueryP(@"
SELECT TOP 1 G.TenantID
FROM dbo.THD_M_GeneralInformation G
JOIN dbo.THD_M_AgreementInformation A
  ON A.CompanyID=G.CompanyID AND A.LocationID=G.LocationID AND A.TenantID=G.TenantID
WHERE G.CompanyID=@CompanyID AND G.LocationID=@LocationID AND G.TenantID=@TenantID
  AND (G.IsStoreClosed=0 OR G.DateClosed>GETDATE())
  AND A.SuiteNo=@SuiteNo AND A.LeaseTermDate>=GETDATE()",
                        new SqlParameter[] {
                            new SqlParameter("@CompanyID", companyId),
                            new SqlParameter("@LocationID", locationId),
                            new SqlParameter("@TenantID", tenantId),
                            new SqlParameter("@SuiteNo", suiteNo)
                        });
                    if (validTenantSuite == null || validTenantSuite.Rows.Count == 0)
                        throw new HttpException(400, "Selected Tenant ID / Suite No is not an active lease for this company/location.");
                }
                else
                {
                    tenantId = "";
                    suiteNo = "";
                }

                DataTable duplicate = br.EQueryP(@"
SELECT TOP 1 InspectionNo, OwnerEmployeeID, Status
FROM dbo.PIP_T_Inspection
WHERE CompanyID=@CompanyID AND LocationID=@LocationID AND SectionID=@SectionID
  AND ISNULL(IsActive,1)=1
  AND InspectionTypeCode=@InspectionTypeCode
  AND InspectionTypeDetailCode=@InspectionTypeDetailCode
  AND ISNULL(ScheduledTime,'')=ISNULL(@ScheduledTime,'')
  AND IDTemplate=@IDTemplate
  AND ISNULL(TenantID,'')=CASE WHEN @IsTenantInspection=1 THEN @TenantID ELSE '' END
  AND ISNULL(SuiteNo,'')=CASE WHEN @IsTenantInspection=1 THEN @SuiteNo ELSE '' END
  AND InspectionDate >= CONVERT(DATETIME, CONVERT(VARCHAR(10), @InspectionDate, 120), 120)
  AND InspectionDate < DATEADD(DAY, 1, CONVERT(DATETIME, CONVERT(VARCHAR(10), @InspectionDate, 120), 120))
ORDER BY InspectionID DESC",
                    new SqlParameter[] {
new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId),
                        new SqlParameter("@SectionID", sectionId),
                        new SqlParameter("@InspectionTypeCode", inspectionTypeCode),
                        new SqlParameter("@InspectionTypeDetailCode", inspectionTypeDetailCode),
                        new SqlParameter("@ScheduledTime", scheduledTime ?? ""),
                        new SqlParameter("@IDTemplate", templateId),
                        new SqlParameter("@IsTenantInspection", isTenantInspection ? 1 : 0),
                        new SqlParameter("@TenantID", tenantId),
                        new SqlParameter("@SuiteNo", suiteNo),
                        new SqlParameter("@InspectionDate", ParseDate(inspectionDate, DateTime.Today))
                    });

                return new
                {
                    success = true,
                    duplicate = duplicate.Rows.Count > 0,
                    InspectionNo = duplicate.Rows.Count > 0 ? Convert.ToString(duplicate.Rows[0]["InspectionNo"]) : "",
                    OwnerEmployeeID = duplicate.Rows.Count > 0 ? Convert.ToString(duplicate.Rows[0]["OwnerEmployeeID"]) : "",
                    Status = duplicate.Rows.Count > 0 ? Convert.ToString(duplicate.Rows[0]["Status"]) : ""
                };
            }
        }

        [WebMethod]
        public static object GetInspectionSectionProfitCenter(string employeeId, string companyId,
            string locationId, string sectionId)
        {
            employeeId = GFC.RequireMenuEmployee("20021");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            sectionId = Limit(sectionId, 10).Trim().ToUpperInvariant();
            if (String.IsNullOrWhiteSpace(sectionId))
                throw new HttpException(400, "Inspection Section is required.");

            string sectionList = GFC.GetEmployeeSection(employeeId);
            using (var br = new WAL.BR.CF())
            {
                DataTable rows = br.EQueryP(@"
SELECT TOP 1 S.SectionID, ISNULL(S.ProfitCenterNo,'') AS ProfitCenterNo
FROM dbo.PIP_M_Section S
WHERE S.SectionID=@SectionID
  AND
      (
          EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(@SectionList,';') A
                  WHERE UPPER(LTRIM(RTRIM(A.val)))=UPPER(S.SectionID))
          OR
          EXISTS
          (
              SELECT 1
              FROM dbo.PIP_M_InspectionType IT
              JOIN dbo.PIP_M_CheckListWOPM C
                ON C.InspectionTypeCode=IT.InspectionTypeCode
               AND C.SectionID=IT.SectionID
              WHERE IT.SectionID=S.SectionID
                AND IT.IsActive=1
                AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD'
                AND C.IsActive=1
                AND ISNULL(C.TemplateType,'W')='I'
                AND (ISNULL(C.CompanyScope,'S')='A'
                     OR (';' + ISNULL(C.CompanyLocationList,'') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%'))
                AND (ISNULL(C.EmployeeList,'')=''
                     OR (';' + ISNULL(C.EmployeeList,'') + ';' LIKE '%;' + @EmployeeID + ';%'))
                AND EXISTS
                    (SELECT 1 FROM dbo.M_HRD_Employee E
                     WHERE E.EmployeeID=@EmployeeID
                       AND ISNULL(E.TerminationDate,'')=''
                       AND (E.SectionID=S.SectionID OR EXISTS (SELECT 1 FROM dbo.PIP_M_Section PS WHERE PS.SectionID=S.SectionID AND LTRIM(RTRIM(ISNULL(PS.ProfitCenterNo,'')))=LTRIM(RTRIM(ISNULL(E.ProfitCenterNo,'')))))
                       AND (ISNULL(C.CompanyScope,'S')='A' OR E.CompanyID=@CompanyID))
          )
      )",
                    new SqlParameter[] {
                        new SqlParameter("@SectionID", sectionId),
                        new SqlParameter("@SectionList", sectionList),
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
                if (rows == null || rows.Rows.Count == 0)
                    throw new HttpException(403, "Inspection Section is not assigned to this employee.");

                return new
                {
                    success = true,
                    SectionID = Convert.ToString(rows.Rows[0]["SectionID"]),
                    ProfitCenterNo = Convert.ToString(rows.Rows[0]["ProfitCenterNo"])
                };
            }
        }

        [WebMethod]
        public static object GetInspectionTenantList(string employeeId, string companyId, string locationId)
        {
            employeeId = GFC.RequireMenuEmployee("20021");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            if (String.IsNullOrWhiteSpace(employeeId) || String.IsNullOrWhiteSpace(companyId) || String.IsNullOrWhiteSpace(locationId))
                throw new HttpException(400, "Employee, company, and location are required.");

            using (var br = new WAL.BR.CF())
            {
                DataTable auth = br.EQueryP(@"
SELECT 1
FROM dbo.SysWebUser SU
WHERE SU.EmployeeID=@EmployeeID AND SU.IsActive=1
  AND EXISTS (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo',@EmployeeID,'') AM WHERE AM.MenuID='20021')
  AND (
      EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
              WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                AND C.CompanyID=@CompanyID AND C.LocationID=@LocationID)
      OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip',SU.EmployeeID,'') L
                 WHERE L.CompanyID=@CompanyID AND L.LocationID=@LocationID)
  )",
                    new SqlParameter[] {
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
                if (auth == null || auth.Rows.Count == 0)
                    throw new HttpException(403, "This account is not authorized for Inspection tenant lookup.");

                DataTable rows = br.EQueryP(@"
SELECT G.TenantID,G.TenantName
FROM dbo.THD_M_GeneralInformation G
WHERE (G.IsStoreClosed=0 OR G.DateClosed>GETDATE())
  AND EXISTS (
      SELECT 1
      FROM dbo.THD_M_AgreementInformation A
      WHERE A.CompanyID=G.CompanyID
        AND A.LocationID=G.LocationID
        AND A.TenantID=G.TenantID
        AND A.LeaseTermDate<> ''
        AND A.LeaseTermDate>=GETDATE()
  )
  AND G.CompanyID=@CompanyID
  AND G.LocationID=@LocationID
ORDER BY G.TenantName,G.TenantID",
                    new SqlParameter[] {
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
                var data = new List<Dictionary<string, object>>();
                foreach (DataRow row in rows.Rows)
                    data.Add(new Dictionary<string, object> {
                        { "TenantID", GF.GetString(row["TenantID"]) },
                        { "TenantName", GF.GetString(row["TenantName"]) },
                        { "CompanyID", companyId },
                        { "LocationID", locationId }
                    });
                return new { success = true, data = data };
            }
        }

        [WebMethod]
        public static object GetInspectionTenantSuites(string employeeId, string companyId, string locationId, string tenantId)
        {
            employeeId = GFC.RequireMenuEmployee("20021");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            tenantId = Limit(tenantId, 10).Trim();
            if (String.IsNullOrWhiteSpace(employeeId) || String.IsNullOrWhiteSpace(companyId) ||
                String.IsNullOrWhiteSpace(locationId))
                throw new HttpException(400, "Employee, company, and location are required.");

            using (var br = new WAL.BR.CF())
            {
                DataTable auth = br.EQueryP(@"
SELECT 1
FROM dbo.SysWebUser SU
WHERE SU.EmployeeID=@EmployeeID AND SU.IsActive=1
  AND EXISTS (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo',@EmployeeID,'') AM WHERE AM.MenuID='20021')
  AND (
      EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
              WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                AND C.CompanyID=@CompanyID AND C.LocationID=@LocationID)
      OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip',SU.EmployeeID,'') L
                 WHERE L.CompanyID=@CompanyID AND L.LocationID=@LocationID)
  )",
                    new SqlParameter[] {
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
                if (auth == null || auth.Rows.Count == 0)
                    throw new HttpException(403, "This account is not authorized for Inspection suite lookup.");

                DataTable rows = br.EQueryP(@"
SELECT A.TenantID,A.SuiteNo
FROM dbo.THD_M_AgreementInformation A
JOIN dbo.THD_M_GeneralInformation G
  ON G.CompanyID=A.CompanyID AND G.LocationID=A.LocationID AND G.TenantID=A.TenantID
WHERE A.CompanyID=@CompanyID AND A.LocationID=@LocationID
  AND (@TenantID='' OR A.TenantID=@TenantID)
  AND (G.IsStoreClosed=0 OR G.DateClosed>GETDATE())
  AND A.LeaseTermDate<> ''
  AND A.LeaseTermDate>=GETDATE()
ORDER BY A.SuiteNo",
                    new SqlParameter[] {
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId),
                        new SqlParameter("@TenantID", tenantId)
                    });
                var data = new List<Dictionary<string, object>>();
                foreach (DataRow row in rows.Rows)
                    data.Add(new Dictionary<string, object> {
                        { "TenantID", GF.GetString(row["TenantID"]) },
                        { "SuiteNo", GF.GetString(row["SuiteNo"]) },
                        { "CompanyID", companyId },
                        { "LocationID", locationId }
                    });
                return new { success = true, data = data };
            }
        }

        [WebMethod]
        public static object GetTodayInspectionSlots(string employeeId, string companyId, string locationId)
        {
            employeeId = GFC.RequireMenuEmployee("20021");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            if (String.IsNullOrWhiteSpace(employeeId) || String.IsNullOrWhiteSpace(companyId) || String.IsNullOrWhiteSpace(locationId))
                throw new HttpException(400, "Employee, company, and location are required.");

            using (var br = new WAL.BR.CF())
            {
                DataTable auth = br.EQueryP(@"
SELECT @SectionList Section, CASE WHEN EXISTS (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo', @EmployeeID, '') AM WHERE AM.MenuID='20021') THEN 1 ELSE 0 END IsWO
FROM dbo.SysWebUser SU

WHERE SU.EmployeeID=@EmployeeID AND SU.IsActive=1
  AND (EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
               WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                 AND C.CompanyID=@CompanyID AND C.LocationID=@LocationID)
       OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip', SU.EmployeeID, '') L
                  WHERE L.CompanyID=@CompanyID AND L.LocationID=@LocationID))",
                    new SqlParameter[] {
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@SectionList", GetInspectionEmployeeSectionList(employeeId)),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
                if (auth.Rows.Count == 0 || !Convert.ToBoolean(auth.Rows[0]["IsWO"]))
                    throw new HttpException(403, "This account is not authorized to view Inspection schedules.");

                var sections = auth.Rows[0]["Section"].ToString()
                    .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
                if (sections.Count == 0)
                    return new { success = true, data = new List<Dictionary<string, object>>() };

                DataTable rows = br.EQueryP(@"
SELECT I.InspectionID, I.ClientInspectionID, I.InspectionNo,
       I.CompanyID, I.LocationID, I.TenantID, I.SuiteNo, I.SectionID, I.InspectionTypeCode,
       I.InspectionTypeName, I.InspectionTypeDetailCode, I.InspectionTypeDetailName,
       I.ScheduledTime, I.IDTemplate, I.IDVersion, I.TemplateNo, I.TemplateName,
       I.TemplateVersion, I.InspectionDate, I.StartDateTime, I.EndDateTime,
       I.OwnerEmployeeID, ISNULL(E.Name, I.OwnerEmployeeID) TechnicianName,
       I.Status, I.IsApproved, I.ReasonVoid
FROM dbo.PIP_T_Inspection I
LEFT JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
LEFT JOIN dbo.M_HRD_Employee E ON E.EmployeeID=I.OwnerEmployeeID
WHERE I.CompanyID=@CompanyID AND I.LocationID=@LocationID
  AND ISNULL(I.IsActive,1)=1
  AND I.InspectionDate >= CONVERT(DATETIME, CONVERT(VARCHAR(10), GETDATE(), 120), 120)
  AND I.InspectionDate < DATEADD(DAY, 1, CONVERT(DATETIME, CONVERT(VARCHAR(10), GETDATE(), 120), 120))
  AND
      (
          EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(@LegacySectionList,';') S WHERE S.val=I.SectionID)
          OR
          (
              ISNULL(NULLIF(I.InspectionMode,''),ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD'))='STANDARD'
              AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(@SectionList,';') S WHERE S.val=I.SectionID)
              AND EXISTS (SELECT 1 FROM dbo.M_HRD_Employee HE
                          WHERE HE.EmployeeID=@EmployeeID AND ISNULL(HE.TerminationDate,'')=''
                            AND (HE.SectionID=I.SectionID OR EXISTS (SELECT 1 FROM dbo.PIP_M_Section PS WHERE PS.SectionID=I.SectionID AND LTRIM(RTRIM(ISNULL(PS.ProfitCenterNo,'')))=LTRIM(RTRIM(ISNULL(HE.ProfitCenterNo,'')))))
                            AND EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM HT
                                        WHERE HT.IDTemplate=I.IDTemplate
                                          AND (ISNULL(HT.CompanyScope,'S')='A' OR HE.CompanyID=I.CompanyID))
                         )
          )
      )
  AND EXISTS (
      SELECT 1
      FROM dbo.PIP_M_CheckListWOPM T
      WHERE T.IDTemplate=I.IDTemplate
        AND T.SectionID=I.SectionID
        AND ISNULL(T.TemplateType,'W')='I'
        AND (ISNULL(T.CompanyScope,'S')='A'
             OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + I.CompanyID + I.LocationID + ';%'))
        AND (ISNULL(T.EmployeeList,'')=''
             OR (';' + ISNULL(T.EmployeeList,'') + ';' LIKE '%;' + I.OwnerEmployeeID + ';%'))
  )
ORDER BY I.InspectionDate, I.ScheduledTime, I.InspectionID",
                    new SqlParameter[] {
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId),
                        new SqlParameter("@SectionList", GetInspectionEmployeeSectionList(employeeId)),
                         new SqlParameter("@LegacySectionList", GFC.GetEmployeeSection(employeeId))
                    });
                var result = new List<Dictionary<string, object>>();
                foreach (DataRow row in rows.Rows)
                {
                    var item = new Dictionary<string, object>();
                    foreach (DataColumn col in rows.Columns)
                        item[col.ColumnName] = row[col] == DBNull.Value ? null : row[col];
                    result.Add(item);
                }
                return new { success = true, data = result };
            }
        }

        private static void ValidateInspectionDeleteAccess(WAL.BR.CF br, JObject record,
            string employeeId, string companyId, string locationId)
        {
            string sectionId = TokenString(record, "SectionID");
            // Resolve mode from the current server master; never trust an offline snapshot
            // to decide whether ProfitCenter-based STANDARD access applies.
            DataTable modeRow = br.EQueryP(@"
SELECT ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD') InspectionMode
FROM dbo.PIP_M_InspectionType IT
WHERE IT.InspectionTypeCode=@InspectionTypeCode
  AND IT.SectionID=@SectionID",
                new SqlParameter[] {
                    new SqlParameter("@InspectionTypeCode", TokenString(record, "InspectionTypeCode")),
                    new SqlParameter("@SectionID", sectionId)
                });
            string inspectionMode = modeRow != null && modeRow.Rows.Count > 0
                ? Convert.ToString(modeRow.Rows[0]["InspectionMode"]).Trim().ToUpperInvariant()
                : "BATCH";
            string sectionList = inspectionMode == "STANDARD"
                ? GetInspectionEmployeeSectionList(employeeId)
                : GFC.GetEmployeeSection(employeeId);
            DataTable auth = br.EQueryP(@"
SELECT @SectionList Section, CASE WHEN EXISTS (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo', @EmployeeID, '') AM WHERE AM.MenuID='20021') THEN 1 ELSE 0 END IsWO
FROM dbo.SysWebUser SU

WHERE SU.EmployeeID=@EmployeeID AND SU.IsActive=1
  AND (EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
               WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                 AND C.CompanyID=@CompanyID AND C.LocationID=@LocationID)
       OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip', SU.EmployeeID, '') L
                  WHERE L.CompanyID=@CompanyID AND L.LocationID=@LocationID))",
                new SqlParameter[] {
                    new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@SectionList", sectionList),
                    new SqlParameter("@CompanyID", companyId),
                    new SqlParameter("@LocationID", locationId)
                });
            if (auth.Rows.Count == 0 || !Convert.ToBoolean(auth.Rows[0]["IsWO"]))
                throw new HttpException(403, "This account is not authorized to delete Inspection transactions.");
            var sections = auth.Rows[0]["Section"].ToString()
                .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim()).Where(s => s.Length > 0);
            if (!sections.Contains(sectionId, StringComparer.OrdinalIgnoreCase))
                throw new HttpException(403, "This inspection section is not assigned to the current employee.");

            DataTable templateAccess = br.EQueryP(@"
SELECT 1
FROM dbo.PIP_M_CheckListWOPM T
WHERE T.IDTemplate=@IDTemplate
  AND T.SectionID=@SectionID
  AND ISNULL(T.TemplateType,'W')='I'
  AND (ISNULL(T.CompanyScope,'S')='A'
       OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + @CompanyID + @LocationID + ';%'))
  AND (ISNULL(T.EmployeeList,'')=''
       OR (';' + ISNULL(T.EmployeeList,'') + ';' LIKE '%;' + @EmployeeID + ';%'))
  AND
      (
          @InspectionMode<>'STANDARD'
          OR EXISTS
             (SELECT 1 FROM dbo.M_HRD_Employee E
              WHERE E.EmployeeID=@EmployeeID
                AND ISNULL(E.TerminationDate,'')=''
                AND (E.SectionID=@SectionID OR EXISTS (SELECT 1 FROM dbo.PIP_M_Section PS WHERE PS.SectionID=@SectionID AND LTRIM(RTRIM(ISNULL(PS.ProfitCenterNo,'')))=LTRIM(RTRIM(ISNULL(E.ProfitCenterNo,'')))))
                AND (ISNULL(T.CompanyScope,'S')='A' OR E.CompanyID=@CompanyID))
      )",
                new SqlParameter[] {
new SqlParameter("@IDTemplate", TokenInt(record, "IDTemplate")),
                    new SqlParameter("@SectionID", sectionId),
                    new SqlParameter("@CompanyID", companyId),
                    new SqlParameter("@LocationID", locationId),
                    new SqlParameter("@EmployeeID", employeeId),
                    new SqlParameter("@InspectionMode", inspectionMode)
                });
            if (templateAccess.Rows.Count == 0)
                throw new HttpException(403, "This employee is not assigned to the Inspection template and company/location.");
        }

        [WebMethod]
        public static object ArchiveInspectionDelete(string employeeId, string companyId, string locationId,
            string clientInspectionId, string reasonCancel, string originalTransactionJson)
        {
            if (!IsInspectionSyncUploadEnabled())
                return InspectionSyncMaintenanceResponse();

            employeeId = GFC.RequireMenuEmployee("20021");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            if (String.IsNullOrWhiteSpace(employeeId) || String.IsNullOrWhiteSpace(clientInspectionId) ||
                String.IsNullOrWhiteSpace(originalTransactionJson))
                throw new HttpException(400, "Employee, client transaction ID, and transaction snapshot are required.");
            JObject record;
            try { record = JObject.Parse(originalTransactionJson); }
            catch { throw new HttpException(400, "The original inspection snapshot is invalid."); }
            if (!String.Equals(TokenString(record, "LocalInspectionID"), clientInspectionId, StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(TokenString(record, "OwnerEmployeeID"), employeeId, StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(TokenString(record, "CompanyID"), companyId, StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(TokenString(record, "LocationID"), locationId, StringComparison.OrdinalIgnoreCase))
                throw new HttpException(403, "The transaction snapshot does not match the logged-in employee and company/location.");
            if (!String.Equals(TokenString(record, "SyncStatus"), "DELETE_PENDING", StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(TokenString(record, "DeleteOriginalSyncStatus"), "CONFLICT", StringComparison.OrdinalIgnoreCase))
                throw new HttpException(400, "Only a queued local conflict can be archived for deletion.");

            reasonCancel = Limit(String.IsNullOrWhiteSpace(reasonCancel)
                ? (TokenString(record, "DeleteReasonCancel") == "" ? TokenString(record, "ConflictReason") : TokenString(record, "DeleteReasonCancel"))
                : reasonCancel, 1000);
            if (String.IsNullOrWhiteSpace(reasonCancel)) reasonCancel = "Deleted by technician due to sync conflict.";
            using (var br = new WAL.BR.CF())
            {
                ValidateInspectionDeleteAccess(br, record, employeeId, companyId, locationId);
                br.EQueryP(@"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM dbo.PIP_T_Inspection_Delete WITH (UPDLOCK, HOLDLOCK) WHERE ClientInspectionID=@ClientInspectionID)
BEGIN
    DECLARE @NextDeleteArchiveID BIGINT;
    SELECT @NextDeleteArchiveID=ISNULL(MAX(DeleteArchiveID),0)+1 FROM dbo.PIP_T_Inspection_Delete WITH (UPDLOCK, HOLDLOCK);
    INSERT dbo.PIP_T_Inspection_Delete
    (DeleteArchiveID, ClientInspectionID, CompanyID, LocationID, SectionID,
     InspectionTypeCode, InspectionTypeDetailCode, IDTemplate, InspectionDate,
     OriginalStatus, OriginalSyncStatus, ReasonCancel, DeletedBy, OriginalTransactionJson)
    VALUES
    (@NextDeleteArchiveID, @ClientInspectionID, @CompanyID, @LocationID, @SectionID,
     @InspectionTypeCode, @InspectionTypeDetailCode, @IDTemplate, @InspectionDate,
     @OriginalStatus, @OriginalSyncStatus, @ReasonCancel, @DeletedBy, @OriginalTransactionJson);
END;
COMMIT TRANSACTION;",
                    new SqlParameter[] {
new SqlParameter("@ClientInspectionID", Limit(clientInspectionId, 36)),
                        new SqlParameter("@CompanyID", Limit(companyId, 10)),
                        new SqlParameter("@LocationID", Limit(locationId, 3)),
                        new SqlParameter("@SectionID", Limit(TokenString(record, "SectionID"), 10)),
                        new SqlParameter("@InspectionTypeCode", Limit(TokenString(record, "InspectionTypeCode"), 10)),
                        new SqlParameter("@InspectionTypeDetailCode", Limit(TokenString(record, "InspectionTypeDetailCode"), 20)),
                        new SqlParameter("@IDTemplate", TokenInt(record, "IDTemplate")),
                        new SqlParameter("@InspectionDate", ParseDate(TokenString(record, "InspectionDate"), DateTime.Today)),
                        new SqlParameter("@OriginalStatus", DbString(Limit(TokenString(record, "Status"), 10))),
                        new SqlParameter("@OriginalSyncStatus", DbString(Limit(TokenString(record, "DeleteOriginalSyncStatus"), 20))),
                        new SqlParameter("@ReasonCancel", DbString(reasonCancel)),
                        new SqlParameter("@DeletedBy", Limit(employeeId, 50)),
                        new SqlParameter("@OriginalTransactionJson", SqlDbType.NVarChar, -1) { Value = originalTransactionJson }
                    });
                DataTable confirmed = br.EQueryP(
                    "SELECT COUNT(1) AS SavedCount FROM dbo.PIP_T_Inspection_Delete WHERE ClientInspectionID=@ClientInspectionID AND DeletedBy=@DeletedBy",
                    new SqlParameter[] {
new SqlParameter("@ClientInspectionID", Limit(clientInspectionId, 36)),
                        new SqlParameter("@DeletedBy", Limit(employeeId, 50))
                    });
                return new { success = confirmed.Rows.Count > 0 && Convert.ToInt32(confirmed.Rows[0]["SavedCount"]) > 0 };
            }
        }

        [WebMethod]
        public static object DeactivateVoidedInspection(string employeeId, string companyId, string locationId,
            string clientInspectionId, string reasonCancel, string originalTransactionJson)
        {
            if (!IsInspectionSyncUploadEnabled())
                return InspectionSyncMaintenanceResponse();

            employeeId = GFC.RequireMenuEmployee("20021");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            if (String.IsNullOrWhiteSpace(employeeId) || String.IsNullOrWhiteSpace(clientInspectionId) ||
                String.IsNullOrWhiteSpace(originalTransactionJson))
                throw new HttpException(400, "Employee, client transaction ID, and transaction snapshot are required.");
            JObject record;
            try { record = JObject.Parse(originalTransactionJson); }
            catch { throw new HttpException(400, "The original inspection snapshot is invalid."); }
            if (!String.Equals(TokenString(record, "LocalInspectionID"), clientInspectionId, StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(TokenString(record, "OwnerEmployeeID"), employeeId, StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(TokenString(record, "CompanyID"), companyId, StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(TokenString(record, "LocationID"), locationId, StringComparison.OrdinalIgnoreCase))
                throw new HttpException(403, "The transaction snapshot does not match the logged-in employee and company/location.");
            if (!String.Equals(TokenString(record, "SyncStatus"), "DELETE_PENDING", StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(TokenString(record, "DeleteOriginalSyncStatus"), "VOIDED", StringComparison.OrdinalIgnoreCase) ||
                String.IsNullOrWhiteSpace(TokenString(record, "ReasonVoid")) || TokenInt(record, "ServerInspectionID") <= 0)
                throw new HttpException(400, "Only a queued server-backed SPV-voided inspection can be deactivated.");
            reasonCancel = Limit(String.IsNullOrWhiteSpace(reasonCancel) ? TokenString(record, "DeleteReasonCancel") : reasonCancel, 500);
            if (String.IsNullOrWhiteSpace(reasonCancel)) reasonCancel = "Deleted by technician after SPV void.";

            using (var br = new WAL.BR.CF())
            {
                ValidateInspectionDeleteAccess(br, record, employeeId, companyId, locationId);
                br.EQueryP(@"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF EXISTS
(
    SELECT 1 FROM dbo.PIP_T_Inspection WITH (UPDLOCK, HOLDLOCK)
    WHERE InspectionID=@InspectionID AND ClientInspectionID=@ClientInspectionID
      AND CompanyID=@CompanyID AND LocationID=@LocationID AND SectionID=@SectionID
      AND OwnerEmployeeID=@EmployeeID AND ISNULL(IsActive,1)=0
)
BEGIN
    UPDATE dbo.PIP_T_Inspection SET ReasonCancel=CASE WHEN ISNULL(ReasonCancel,'')='' THEN @ReasonCancel ELSE ReasonCancel END
    WHERE InspectionID=@InspectionID AND ClientInspectionID=@ClientInspectionID
      AND CompanyID=@CompanyID AND LocationID=@LocationID AND OwnerEmployeeID=@EmployeeID;
END
ELSE
BEGIN
    UPDATE dbo.PIP_T_Inspection
    SET IsActive=0, ReasonCancel=@ReasonCancel, UpdateUser=@EmployeeID, UpdateDate=GETDATE(), SyncDate=GETDATE()
    WHERE InspectionID=@InspectionID AND ClientInspectionID=@ClientInspectionID
      AND CompanyID=@CompanyID AND LocationID=@LocationID AND SectionID=@SectionID
      AND OwnerEmployeeID=@EmployeeID AND ISNULL(IsActive,1)=1
      AND Status='DRAFT' AND ISNULL(IsSubmitted,0)=0
      AND ISNULL(ReasonVoid,'')<>'';
    IF @@ROWCOUNT=0
    BEGIN
        ROLLBACK TRANSACTION;
        RAISERROR('The server inspection is not eligible for technician deletion.',16,1);
        RETURN;
    END;
END;
COMMIT TRANSACTION;",
                    new SqlParameter[] {
new SqlParameter("@InspectionID", TokenInt(record, "ServerInspectionID")),
                        new SqlParameter("@ClientInspectionID", Limit(clientInspectionId, 36)),
                        new SqlParameter("@CompanyID", Limit(companyId, 10)),
                        new SqlParameter("@LocationID", Limit(locationId, 3)),
                        new SqlParameter("@SectionID", Limit(TokenString(record, "SectionID"), 10)),
                        new SqlParameter("@EmployeeID", Limit(employeeId, 50)),
                        new SqlParameter("@ReasonCancel", DbString(reasonCancel))
                    });
                DataTable confirmed = br.EQueryP(@"
SELECT COUNT(1) AS SavedCount FROM dbo.PIP_T_Inspection
WHERE InspectionID=@InspectionID AND ClientInspectionID=@ClientInspectionID
  AND CompanyID=@CompanyID AND LocationID=@LocationID AND OwnerEmployeeID=@EmployeeID AND IsActive=0",
                    new SqlParameter[] {
new SqlParameter("@InspectionID", TokenInt(record, "ServerInspectionID")),
                        new SqlParameter("@ClientInspectionID", Limit(clientInspectionId, 36)),
                        new SqlParameter("@CompanyID", Limit(companyId, 10)),
                        new SqlParameter("@LocationID", Limit(locationId, 3)),
                        new SqlParameter("@EmployeeID", Limit(employeeId, 50))
                    });
                return new { success = confirmed.Rows.Count > 0 && Convert.ToInt32(confirmed.Rows[0]["SavedCount"]) > 0 };
            }
        }

        [WebMethod]
        public static object GetBatchInspectionMap(string inspectionTypeCode, string inspectionTypeDetailCode,
            string employeeId, string companyId, string locationId)
        {
            employeeId = GFC.RequireAnyMenuEmployee("20021", "20022");
            if (String.IsNullOrWhiteSpace(employeeId))
                throw new HttpException(403, "Inspection identity is required.");

            companyId = (companyId ?? "").Trim();
            locationId = (locationId ?? "").Trim();
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);

            // SA is allowed to inspect every section within the already-authorized
            // company/location. Other employees remain restricted to their assigned sections.
            bool isSa = String.Equals(employeeId, "sa", StringComparison.OrdinalIgnoreCase);
            string sectionList = GFC.GetEmployeeSection(employeeId);
            string typeCode = Limit(inspectionTypeCode, 10).ToUpperInvariant();
            string detailCode = Limit(inspectionTypeDetailCode, 20).ToUpperInvariant();
            if (typeCode == "" || detailCode == "")
                throw new HttpException(400, "Inspection Type and Detail are required.");

            using (var br = new WAL.BR.CF())
            {
                DataTable type = br.EQueryP(@"
SELECT IT.InspectionTypeCode, IT.InspectionTypeName, IT.SectionID,
       IT.InspectionMode,IT.InspectionPointMode,IT.ScheduleSelectionMode
FROM dbo.PIP_M_InspectionType IT
WHERE IT.InspectionTypeCode=@TypeCode AND IT.IsActive=1
  AND
  (
      ISNULL(IT.InspectionMode,'STANDARD')='BATCH'
      AND ISNULL(IT.InspectionPointMode,'')='MAP'
      AND ISNULL(IT.ScheduleSelectionMode,'PARAM') IN ('PARAM','INSPECT')
  )
  AND (@IsSa=1 OR EXISTS (
      SELECT 1 FROM dbo.SplitStringConvertToTable(@SectionList,';') S WHERE S.val=IT.SectionID
  ))",
                    new SqlParameter[] {
                        new SqlParameter("@TypeCode", typeCode),
                        new SqlParameter("@SectionList", sectionList),
                        new SqlParameter("@IsSa", isSa ? 1 : 0)
                    });
                if (type == null || type.Rows.Count == 0)
                    throw new HttpException(403, "Inspection Type is not configured for BATCH/MAP with PARAM or INSPECT schedule, or not assigned to this inspector.");

                DataTable detail = br.EQueryP(@"
SELECT InspectionTypeDetailCode, InspectionTypeDetailName, ScheduleTime
FROM dbo.PIP_M_InspectionTypeDetail
WHERE InspectionTypeCode=@TypeCode AND InspectionTypeDetailCode=@DetailCode
  AND CompanyID=@CompanyID AND LocationID=@LocationID AND IsActive=1",
                    new SqlParameter[] {
                        new SqlParameter("@TypeCode", typeCode),
                        new SqlParameter("@DetailCode", detailCode),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
                if (detail == null || detail.Rows.Count == 0)
                    throw new HttpException(404, "Inspection Type Detail is not active for this company/location.");

                DataTable points = br.EQueryP(@"
SELECT P.InspectionPointID, P.PointCode, P.PointName, P.PointObjectType,
       P.PointDescription, P.ObjectReferenceType, P.ObjectReferenceID,
       P.ObjectReferenceCode, M.MapID AS MapID, P.MapX, P.MapY,
       ISNULL(P.ShapeType,'CIRCLE') AS ShapeType,P.SvgPathData,P.ShapeAttributes,P.StrokeWidth,P.DisplayOrder,
       M.MapCode, M.MapName, M.Description, M.ImagePath AS MapUrl, M.MapVersion,
       M.MapGroupID, ISNULL(G.GroupCode,'') AS GroupCode, ISNULL(G.GroupName,'') AS GroupName,
       ISNULL(G.Description,'') AS GroupDescription,
       ISNULL(M.RequireAllPoints,1) AS RequireAllPoints,
       ISNULL(P.IsNormalAbnormalRequired,0) AS IsNormalAbnormalRequired
FROM dbo.PIP_M_InspectionMap M
LEFT JOIN dbo.PIP_M_InspectionPoint P ON P.MapID=M.MapID AND P.IsActive=1
LEFT JOIN dbo.PIP_M_InspectionMapGroup G ON G.MapGroupID=M.MapGroupID AND G.CompanyID=M.CompanyID AND G.LocationID=M.LocationID
WHERE M.CompanyID=@CompanyID AND M.LocationID=@LocationID
  AND M.InspectionTypeCode=@TypeCode
  AND M.InspectionTypeDetailCode=@DetailCode
  AND M.IsCurrentVersion=1 AND M.IsActive=1
ORDER BY ISNULL(M.MapCode,''), P.DisplayOrder, P.PointCode",
                    new SqlParameter[] {
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId),
                        new SqlParameter("@TypeCode", typeCode),
                        new SqlParameter("@DetailCode", detailCode)
                    });

                var mapRows = new List<Dictionary<string, object>>();
                var mapIds = new HashSet<long>();
                var pointRows = new List<Dictionary<string, object>>();
                foreach (DataRow row in points.Rows)
                {
                    long mapId = row["MapID"] == DBNull.Value ? 0 : Convert.ToInt64(row["MapID"]);
                    if (mapId > 0 && mapIds.Add(mapId))
                    {
                        mapRows.Add(new Dictionary<string, object> {
                            { "MapID", mapId },
                            { "MapCode", GF.GetString(row["MapCode"]) },
                            { "MapName", GF.GetString(row["MapName"]) },
                            { "Description", GF.GetString(row["Description"]) },
                            { "MapGroupID", row["MapGroupID"] == DBNull.Value ? 0 : Convert.ToInt64(row["MapGroupID"]) },
                            { "GroupCode", GF.GetString(row["GroupCode"]) },
                            { "GroupName", GF.GetString(row["GroupName"]) },
                            { "GroupDescription", GF.GetString(row["GroupDescription"]) },
                            { "MapUrl", ResolveInspectionMapUrl(GF.GetString(row["MapUrl"]), companyId, locationId) },
                            { "MapVersion", row["MapVersion"] == DBNull.Value ? 0 : Convert.ToInt32(row["MapVersion"]) },
                            { "RequireAllPoints", Convert.ToBoolean(row["RequireAllPoints"]) }
                        });
                    }

                    if (row["InspectionPointID"] == DBNull.Value) continue;

                    pointRows.Add(new Dictionary<string, object> {
                        { "InspectionPointID", Convert.ToInt64(row["InspectionPointID"]) },
                        { "PointCode", GF.GetString(row["PointCode"]) },
                        { "PointName", GF.GetString(row["PointName"]) },
                        { "PointObjectType", GF.GetString(row["PointObjectType"]) },
                        { "PointDescription", GF.GetString(row["PointDescription"]) },
                        { "ObjectReferenceType", GF.GetString(row["ObjectReferenceType"]) },
                        { "ObjectReferenceID", GF.GetString(row["ObjectReferenceID"]) },
                        { "ObjectReferenceCode", GF.GetString(row["ObjectReferenceCode"]) },
                        { "MapID", mapId },
                        { "MapX", row["MapX"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(row["MapX"]) },
                        { "MapY", row["MapY"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(row["MapY"]) },
                        { "ShapeType", GF.GetString(row["ShapeType"]) },
                        { "SvgPathData", GF.GetString(row["SvgPathData"]) },
                        { "ShapeAttributes", GF.GetString(row["ShapeAttributes"]) },
                        { "StrokeWidth", row["StrokeWidth"] == DBNull.Value ? 1.5m : Convert.ToDecimal(row["StrokeWidth"]) },
                        { "DisplayOrder", Convert.ToInt32(row["DisplayOrder"]) },
                        { "MapCode", GF.GetString(row["MapCode"]) },
                        { "RequireAllPoints", Convert.ToBoolean(row["RequireAllPoints"]) },
                        { "IsNormalAbnormalRequired", Convert.ToBoolean(row["IsNormalAbnormalRequired"]) }
                    });
                }

                var groupRows = new List<Dictionary<string, object>>();
                var groupIds = new HashSet<long>();
                foreach (var map in mapRows)
                {
                    long groupId = Convert.ToInt64(map["MapGroupID"]);
                    if (groupId <= 0 || String.IsNullOrWhiteSpace(Convert.ToString(map["GroupName"]))) continue;
                    if (groupIds.Add(groupId))
                    {
                        groupRows.Add(new Dictionary<string, object> {
                            { "MapGroupID", groupId },
                            { "GroupCode", Convert.ToString(map["GroupCode"]) },
                            { "GroupName", Convert.ToString(map["GroupName"]) },
                            { "Description", Convert.ToString(map["GroupDescription"]) },
                            { "MapCount", mapRows.Count(m => Convert.ToInt64(m["MapGroupID"]) == groupId) }
                        });
                    }
                }

                DataRow t = type.Rows[0];
                DataRow d = detail.Rows[0];
                return new
                {
                    success = true,
                    inspectionType = new
                    {
                        InspectionTypeCode = GF.GetString(t["InspectionTypeCode"]),
                        InspectionTypeName = GF.GetString(t["InspectionTypeName"]),
                        SectionID = GF.GetString(t["SectionID"])
                    },
                    inspectionDetail = new
                    {
                        InspectionTypeDetailCode = GF.GetString(d["InspectionTypeDetailCode"]),
                        InspectionTypeDetailName = GF.GetString(d["InspectionTypeDetailName"]),
                        ScheduleTime = GF.GetString(d["ScheduleTime"])
                    },
                    groups = groupRows,
                    maps = mapRows,
                    points = pointRows
                };
            }
        }

        [WebMethod]
        public static object GetInspectionEntryList(string employeeId, string companyId, string locationId, string fromDate, string thruDate,
            string sectionId = "", string profitCenterNo = "")
        {
            employeeId = GFC.RequireMenuEmployee("20021");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            if (String.IsNullOrWhiteSpace(employeeId) || String.IsNullOrWhiteSpace(companyId) || String.IsNullOrWhiteSpace(locationId))
                throw new HttpException(400, "Employee, company, and location are required.");

            DateTime submittedFrom = ParseDate(fromDate, DateTime.Today).Date;
            DateTime submittedThru = ParseDate(thruDate, DateTime.Today).Date;
            if (submittedFrom > submittedThru)
                throw new HttpException(400, "From date cannot be later than Thru date.");

            using (var br = new WAL.BR.CF())
            {
                DataTable auth = br.EQueryP(@"
SELECT @SectionList Section, CASE WHEN EXISTS (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo', @EmployeeID, '') AM WHERE AM.MenuID='20021') THEN 1 ELSE 0 END IsWO,
       ISNULL(E.Name, SU.EmployeeID) TechnicianName
FROM dbo.SysWebUser SU

LEFT JOIN dbo.M_HRD_Employee E ON E.EmployeeID=SU.EmployeeID
WHERE SU.EmployeeID=@EmployeeID AND SU.IsActive=1
  AND (
      EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
              WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                AND C.CompanyID=@CompanyID AND C.LocationID=@LocationID)
      OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip', SU.EmployeeID, '') L
                 WHERE L.CompanyID=@CompanyID AND L.LocationID=@LocationID)
  )",
                    new SqlParameter[] {
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@SectionList", GetInspectionEmployeeSectionList(employeeId)),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });

                if (auth.Rows.Count == 0 || !Convert.ToBoolean(auth.Rows[0]["IsWO"]))
                    throw new HttpException(403, "This account is not authorized to view Inspection entry records.");

                bool isSa = String.Equals(employeeId, "sa", StringComparison.OrdinalIgnoreCase);
                var sections = auth.Rows[0]["Section"].ToString()
                    .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
                string technicianName = Convert.ToString(auth.Rows[0]["TechnicianName"]);
                sectionId = Limit(sectionId, 10).Trim();
                profitCenterNo = Limit(profitCenterNo, 20).Trim();
                if (!isSa && sections.Count == 0)
                    return new { success = true, technicianName = technicianName, isSa = false,
                        sections = new List<object>(), profitCenters = new List<string>(),
                        data = new List<Dictionary<string, object>>() };

                DataTable rows = br.EQueryP(@"
SELECT I.InspectionID, I.ClientInspectionID, I.InspectionNo,
       I.CompanyID, I.LocationID, I.TenantID, I.SuiteNo, I.SectionID, I.InspectionTypeCode,
       I.InspectionTypeName, I.InspectionTypeDetailCode, I.InspectionTypeDetailName,
       I.ScheduledTime, I.IDTemplate, I.IDVersion, I.TemplateNo, I.TemplateName,
       I.TemplateVersion, I.InspectionDate, I.StartDateTime, I.EndDateTime,
       I.OwnerEmployeeID, ISNULL(E.Name, I.OwnerEmployeeID) TechnicianName,
       ISNULL(PS.ProfitCenterNo,'') ProfitCenterNo, I.Status,
       I.InspectionAvailability, I.InspectionExceptionReason,
       I.IsSubmitted, I.IsApproved, I.IsApproved1, I.IsApproved2,
       I.ApprovedDate, I.SyncDate, I.ReasonVoid, I.ReasonVoid1, I.ReasonVoid2,
       ISNULL(NULLIF(I.InspectionMode,''),ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')) AS InspectionMode,
       ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM') AS ScheduleSelectionMode
FROM dbo.PIP_T_Inspection I
LEFT JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
LEFT JOIN dbo.M_HRD_Employee E ON E.EmployeeID=I.OwnerEmployeeID
LEFT JOIN dbo.PIP_M_Section PS ON PS.SectionID=I.SectionID
LEFT JOIN dbo.M_HRD_Employee ES ON ES.EmployeeID=I.SubmittedBy
LEFT JOIN dbo.M_HRD_Employee EA ON EA.EmployeeID=I.ApprovedBy
WHERE I.CompanyID=@CompanyID AND I.LocationID=@LocationID
  AND (@IsSa=1 OR I.OwnerEmployeeID=@EmployeeID)
  AND ISNULL(I.IsActive,1)=1
  AND EXISTS (
      SELECT 1
      FROM dbo.PIP_M_CheckListWOPM T
      WHERE T.IDTemplate=I.IDTemplate
        AND T.SectionID=I.SectionID
        AND ISNULL(T.TemplateType,'W')='I'
        AND (ISNULL(T.CompanyScope,'S')='A'
             OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + I.CompanyID + I.LocationID + ';%'))
        AND (ISNULL(T.EmployeeList,'')=''
             OR (';' + ISNULL(T.EmployeeList,'') + ';' LIKE '%;' + I.OwnerEmployeeID + ';%'))
  )
  AND I.InspectionDate >= @FromDate AND I.InspectionDate < DATEADD(DAY, 1, @ThruDate)
  -- Submitted includes every workflow/approval status, but never unsent drafts.
  AND ISNULL(I.IsSubmitted,0)=1
  AND ISNULL(I.Status,'')<>'DRAFT'
  AND
      (
          @IsSa=1
          OR EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(@LegacySectionList,';') L WHERE L.val=I.SectionID)
          OR
          (
              ISNULL(NULLIF(I.InspectionMode,''),ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD'))='STANDARD'
              AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(@SectionList,';') S WHERE S.val=I.SectionID)
              AND EXISTS (SELECT 1 FROM dbo.M_HRD_Employee HE
                          WHERE HE.EmployeeID=@EmployeeID AND ISNULL(HE.TerminationDate,'')=''
                            AND (HE.SectionID=I.SectionID OR EXISTS (SELECT 1 FROM dbo.PIP_M_Section PS WHERE PS.SectionID=I.SectionID AND LTRIM(RTRIM(ISNULL(PS.ProfitCenterNo,'')))=LTRIM(RTRIM(ISNULL(HE.ProfitCenterNo,'')))))
                            AND EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM HT
                                        WHERE HT.IDTemplate=I.IDTemplate
                                          AND HT.SectionID=I.SectionID
                                          AND (ISNULL(HT.CompanyScope,'S')='A' OR HE.CompanyID=I.CompanyID))
                         )
          )
      )
  AND (@SectionFilter='' OR I.SectionID=@SectionFilter)
  AND (@ProfitCenterFilter='' OR LTRIM(RTRIM(ISNULL(PS.ProfitCenterNo,'')))=@ProfitCenterFilter)
ORDER BY I.ApprovedDate DESC, I.EndDateTime DESC, I.StartDateTime DESC, I.InspectionID DESC",
                    new SqlParameter[] {
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId),
                        new SqlParameter("@FromDate", submittedFrom),
                        new SqlParameter("@ThruDate", submittedThru),
                        new SqlParameter("@SectionList", String.Join(";", sections)),
                        new SqlParameter("@LegacySectionList", GFC.GetEmployeeSection(employeeId)),
                        new SqlParameter("@IsSa", isSa ? 1 : 0),
                        new SqlParameter("@SectionFilter", isSa ? sectionId : ""),
                        new SqlParameter("@ProfitCenterFilter", isSa ? profitCenterNo : "")
                    });

                var result = new List<Dictionary<string, object>>();
                foreach (DataRow row in rows.Rows)
                {
                    var item = new Dictionary<string, object>();
                    foreach (DataColumn col in rows.Columns)
                        item[col.ColumnName] = row[col] == DBNull.Value ? null : row[col];
                    result.Add(item);
                }
                var filterRows = br.EQueryP(@"
SELECT DISTINCT S.SectionID, LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,''))) ProfitCenterNo
FROM dbo.PIP_M_Section S
WHERE ISNULL(S.SectionID,'')<>''
ORDER BY S.SectionID",
                    new SqlParameter[] {
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
                var sectionOptions = new List<Dictionary<string, object>>();
                var profitCenterOptions = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                if (filterRows != null)
                {
                    foreach (DataRow filterRow in filterRows.Rows)
                    {
                        string optionSection = Convert.ToString(filterRow["SectionID"]).Trim();
                        string optionProfitCenter = Convert.ToString(filterRow["ProfitCenterNo"]).Trim();
                        if (optionSection.Length == 0) continue;
                        sectionOptions.Add(new Dictionary<string, object> {
                            { "SectionID", optionSection }, { "ProfitCenterNo", optionProfitCenter }
                        });
                        if (optionProfitCenter.Length > 0) profitCenterOptions.Add(optionProfitCenter);
                    }
                }
                return new {
                    success = true, technicianName = technicianName, isSa = isSa,
                    sections = isSa ? sectionOptions : new List<Dictionary<string, object>>(),
                    profitCenters = isSa ? profitCenterOptions.ToList() : new List<string>(),
                    data = result
                };
            }
        }

        private static SqlParameter CreateInspectionTemplateIdParameter(string templateId)
        {
            SqlParameter parameter = new SqlParameter("@TemplateId", SqlDbType.Int);
            if (String.IsNullOrWhiteSpace(templateId))
            {
                parameter.Value = DBNull.Value;
                return parameter;
            }

            int parsedTemplateId;
            if (!Int32.TryParse(templateId, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedTemplateId) ||
                parsedTemplateId <= 0)
                throw new HttpException(400, "Template filter is invalid.");

            parameter.Value = parsedTemplateId;
            return parameter;
        }

        private static List<Dictionary<string, object>> ParseUnifiedApprovalFilterRows(string packed)
        {
            var filters = new List<Dictionary<string, object>>();
            if (String.IsNullOrEmpty(packed)) return filters;
            string[] entries = packed.Split(new[] { (char)10 }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string entry in entries)
            {
                string[] values = entry.Split(new[] { (char)9 });
                if (values.Length < 7) continue;
                filters.Add(new Dictionary<string, object>
                {
                    { "InspectionTypeCode", values[0] },
                    { "InspectionTypeName", values[1] },
                    { "InspectionTypeDetailCode", values[2] },
                    { "InspectionTypeDetailName", values[3] },
                    { "IDTemplate", String.IsNullOrEmpty(values[4]) ? null : (object)values[4] },
                    { "TemplateNo", values[5] },
                    { "ScheduledTime", values[6] }
                });
            }
            return filters;
        }

        private static string GetInspectionApprovalOptimizationSql()
        {
            // Materialize role membership, user scope and approval history once per queue request.
            // A VOIDED event is superseded only by a strictly later SUBMITTED/RESUBMITTED event.
            return @"
SET NOCOUNT ON;
IF OBJECT_ID('tempdb..#EmployeeApprovalConfig') IS NOT NULL DROP TABLE #EmployeeApprovalConfig;
IF OBJECT_ID('tempdb..#ApprovalSectionRole') IS NOT NULL DROP TABLE #ApprovalSectionRole;
IF OBJECT_ID('tempdb..#ApprovalHistorySummary') IS NOT NULL DROP TABLE #ApprovalHistorySummary;
IF OBJECT_ID('tempdb..#RequiredApprovalHistory') IS NOT NULL DROP TABLE #RequiredApprovalHistory;

DECLARE @ApprovalUserScopeValid BIT;
DECLARE @ApprovalToday DATETIME;
SET @ApprovalToday=CONVERT(DATETIME,CONVERT(VARCHAR(10),GETDATE(),120),120);
SELECT @ApprovalUserScopeValid =
    CASE WHEN EXISTS
    (
        SELECT 1 FROM dbo.SysWebUser SU
        WHERE SU.EmployeeID=@EmployeeID AND SU.IsActive=1
          AND (@IsAdministrator=1 OR EXISTS
              (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo',@EmployeeID,'') AM WHERE AM.MenuID='20022'))
          AND
          (
              EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
                      WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                        AND C.CompanyID=@CompanyID AND C.LocationID=@LocationID)
              OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip',SU.EmployeeID,'') L
                         WHERE L.CompanyID=@CompanyID AND L.LocationID=@LocationID)
          )
    ) THEN 1 ELSE 0 END;

SELECT DISTINCT C.ID
INTO #EmployeeApprovalConfig
FROM dbo.SysWebCommonValue C
WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
  AND C.ID LIKE @CompanyID + @LocationID + ';%'
  AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(C.Description,';') X
              WHERE LTRIM(RTRIM(X.val))=@EmployeeID);

SELECT S.SectionID, dbo.fnINSPEC_ChiefRoleForSection(S.SectionID) ChiefRole
INTO #ApprovalSectionRole
FROM
(
    SELECT DISTINCT I.SectionID
    FROM dbo.PIP_T_Inspection I
    WHERE I.CompanyID=@CompanyID AND I.LocationID=@LocationID AND I.SectionID IS NOT NULL
) S;

-- Create the same summary shape for every tab, but only read history events
-- that can affect the requested tab. This avoids scanning all approval history
-- while loading the common OUTSTANDING / BATCH_SUBMITTED queues.
SELECT TOP 0
       H.EntityType,H.InspectionID AS EntityID,H.StageCode,
       CAST(NULL AS DATETIME) AS LastVoidDate,
       CAST(NULL AS DATETIME) AS LastResubmitDate,
       CAST(0 AS INT) AS HasVoid,
       CAST(0 AS INT) AS HasVoidWithoutDate,
       CAST(0 AS INT) AS HasApprovedInRange,
       CAST(0 AS INT) AS HasApprovedToday
INTO #ApprovalHistorySummary
FROM dbo.PIP_T_InspectionApprovalHistory H;

IF @ApprovalTab='VOID'
BEGIN
    INSERT INTO #ApprovalHistorySummary
    (
        EntityType,EntityID,StageCode,LastVoidDate,LastResubmitDate,
        HasVoid,HasVoidWithoutDate,HasApprovedInRange,HasApprovedToday
    )
    SELECT H.EntityType,H.InspectionID AS EntityID,H.StageCode,
           MAX(CASE WHEN H.ActionCode='VOIDED' THEN H.ActionDate END),
           MAX(CASE WHEN H.ActionCode IN ('SUBMITTED','RESUBMITTED') THEN H.ActionDate END),
           MAX(CASE WHEN H.ActionCode='VOIDED' THEN 1 ELSE 0 END),
           MAX(CASE WHEN H.ActionCode='VOIDED' AND H.ActionDate IS NULL THEN 1 ELSE 0 END),
           0,0
    FROM dbo.PIP_T_InspectionApprovalHistory H
    INNER JOIN dbo.PIP_T_Inspection I ON I.InspectionID=H.InspectionID
    WHERE I.CompanyID=@CompanyID AND I.LocationID=@LocationID
      AND H.EntityType IN ('INSPECTION','LIGHTNING')
      AND H.ActionCode IN ('VOIDED','SUBMITTED','RESUBMITTED')
    GROUP BY H.EntityType,H.InspectionID,H.StageCode;
END
ELSE IF @ApprovalTab='APPROVED'
BEGIN
    -- Chief history is only required for batch inspections approved at a Chief
    -- stage. Build that small key set first; ordinary SPV-visible Approved rows
    -- do not require an approval-history lookup.
    SELECT DISTINCT R.EntityType,R.EntityID,R.StageCode
    INTO #RequiredApprovalHistory
    FROM
    (
        SELECT 'INSPECTION' AS EntityType,
               I.InspectionID AS EntityID,
               SR.ChiefRole AS StageCode
        FROM dbo.PIP_T_Inspection I
        INNER JOIN dbo.PIP_M_InspectionType IT
            ON IT.InspectionTypeCode=I.InspectionTypeCode
        INNER JOIN #ApprovalSectionRole SR
            ON SR.SectionID=I.SectionID
        INNER JOIN #EmployeeApprovalConfig C
            ON C.ID=CONVERT(VARCHAR(30),I.CompanyID)
                +CONVERT(VARCHAR(30),I.LocationID)+';'+SR.ChiefRole
        WHERE I.CompanyID=@CompanyID AND I.LocationID=@LocationID
          AND ISNULL(I.IsActive,1)=1
          AND ISNULL(IT.InspectionMode,'STANDARD')='BATCH'
          AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'
          AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
          AND ISNULL(I.IsApproved,0)=1 AND ISNULL(I.IsApproved1,0)=1
          AND I.Approved1Date>=@DateFrom
          AND I.Approved1Date<DATEADD(DAY,1,@DateThru)

        UNION ALL

        SELECT 'LIGHTNING' AS EntityType,
               I.InspectionID AS EntityID,
               'CHIEF_SEC' AS StageCode
        FROM dbo.PIP_T_Inspection I
        INNER JOIN dbo.PIP_M_InspectionType IT
            ON IT.InspectionTypeCode=I.InspectionTypeCode
        WHERE I.CompanyID=@CompanyID AND I.LocationID=@LocationID
          AND ISNULL(I.IsActive,1)=1
          AND ISNULL(IT.InspectionMode,'STANDARD')='BATCH'
          AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='INSPECT'
          AND I.InspectionMode='BATCH'
          AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
          AND ISNULL(I.IsApproved1,0)=1
          AND I.Approved1Date>=@DateFrom
          AND I.Approved1Date<DATEADD(DAY,1,@DateThru)
          AND EXISTS
          (
              SELECT 1
              FROM #EmployeeApprovalConfig C
              WHERE C.ID=CONVERT(VARCHAR(30),I.CompanyID)
                  +CONVERT(VARCHAR(30),I.LocationID)+';CHIEF_SEC'
          )

        UNION ALL

        SELECT 'LIGHTNING' AS EntityType,
               I.InspectionID AS EntityID,
               'CHIEF_ENG' AS StageCode
        FROM dbo.PIP_T_Inspection I
        INNER JOIN dbo.PIP_M_InspectionType IT
            ON IT.InspectionTypeCode=I.InspectionTypeCode
        WHERE I.CompanyID=@CompanyID AND I.LocationID=@LocationID
          AND ISNULL(I.IsActive,1)=1
          AND ISNULL(IT.InspectionMode,'STANDARD')='BATCH'
          AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='INSPECT'
          AND I.InspectionMode='BATCH'
          AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
          AND ISNULL(I.IsApproved2,0)=1
          AND I.Approved2Date>=@DateFrom
          AND I.Approved2Date<DATEADD(DAY,1,@DateThru)
          AND EXISTS
          (
              SELECT 1
              FROM #EmployeeApprovalConfig C
              WHERE C.ID=CONVERT(VARCHAR(30),I.CompanyID)
                  +CONVERT(VARCHAR(30),I.LocationID)+';CHIEF_ENG'
          )
    ) R;

    CREATE UNIQUE CLUSTERED INDEX IX_RequiredApprovalHistory
        ON #RequiredApprovalHistory(EntityType,EntityID,StageCode);

    IF EXISTS (SELECT 1 FROM #RequiredApprovalHistory)
    BEGIN
        INSERT INTO #ApprovalHistorySummary
        (
            EntityType,EntityID,StageCode,LastVoidDate,LastResubmitDate,
            HasVoid,HasVoidWithoutDate,HasApprovedInRange,HasApprovedToday
        )
        SELECT DISTINCT H.EntityType,H.InspectionID AS EntityID,H.StageCode,
               NULL,NULL,0,0,1,0
        FROM dbo.PIP_T_InspectionApprovalHistory H
        INNER JOIN #RequiredApprovalHistory R
            ON R.EntityType=H.EntityType
           AND R.EntityID=H.InspectionID
           AND R.StageCode=H.StageCode
        WHERE H.ActionCode='APPROVED'
          AND H.ActionDate>=@DateFrom
          AND H.ActionDate<DATEADD(DAY,1,@DateThru);
    END;

    DROP TABLE #RequiredApprovalHistory;
END
ELSE IF @ApprovalTab='DASHBOARD'
BEGIN
    -- Dashboard counts do not need every approval-history row in the location.
    -- For void cards, read the history only for records that are still in the
    -- current draft/void state. Retain the full event sequence so a later
    -- submit/resubmit can still supersede an earlier void.
    INSERT INTO #ApprovalHistorySummary
    (
        EntityType,EntityID,StageCode,LastVoidDate,LastResubmitDate,
        HasVoid,HasVoidWithoutDate,HasApprovedInRange,HasApprovedToday
    )
    SELECT H.EntityType,H.InspectionID AS EntityID,H.StageCode,
           MAX(CASE WHEN H.ActionCode='VOIDED' THEN H.ActionDate END),
           MAX(CASE WHEN H.ActionCode IN ('SUBMITTED','RESUBMITTED') THEN H.ActionDate END),
           MAX(CASE WHEN H.ActionCode='VOIDED' THEN 1 ELSE 0 END),
           MAX(CASE WHEN H.ActionCode='VOIDED' AND H.ActionDate IS NULL THEN 1 ELSE 0 END),
           0,0
    FROM dbo.PIP_T_InspectionApprovalHistory H
    INNER JOIN dbo.PIP_T_Inspection I ON I.InspectionID=H.InspectionID
    WHERE I.CompanyID=@CompanyID AND I.LocationID=@LocationID
      AND I.Status='DRAFT' AND ISNULL(I.IsSubmitted,0)=0
      AND ISNULL(I.IsApproved,0)=0 AND ISNULL(I.IsApproved1,0)=0
      AND ISNULL(I.IsApproved2,0)=0
      AND (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')
      AND H.EntityType IN ('INSPECTION','LIGHTNING')
      AND H.ActionCode IN ('VOIDED','SUBMITTED','RESUBMITTED')
    GROUP BY H.EntityType,H.InspectionID,H.StageCode;

    -- Approved Today only needs current approvals in the dashboard date range.
    -- Older approval events cannot affect today's counters or Chief-stage checks.
    INSERT INTO #ApprovalHistorySummary
    (
        EntityType,EntityID,StageCode,LastVoidDate,LastResubmitDate,
        HasVoid,HasVoidWithoutDate,HasApprovedInRange,HasApprovedToday
    )
    SELECT H.EntityType,H.InspectionID AS EntityID,H.StageCode,
           NULL,NULL,0,0,1,
           MAX(CASE WHEN H.ActionDate>=@ApprovalToday
                         AND H.ActionDate<DATEADD(DAY,1,@ApprovalToday)
                    THEN 1 ELSE 0 END)
    FROM dbo.PIP_T_InspectionApprovalHistory H
    INNER JOIN dbo.PIP_T_Inspection I ON I.InspectionID=H.InspectionID
    WHERE I.CompanyID=@CompanyID AND I.LocationID=@LocationID
      AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
      AND H.EntityType IN ('INSPECTION','LIGHTNING')
      AND H.ActionCode='APPROVED'
      AND H.ActionDate>=@DateFrom
      AND H.ActionDate<DATEADD(DAY,1,@DateThru)
    GROUP BY H.EntityType,H.InspectionID,H.StageCode;
END;

CREATE UNIQUE CLUSTERED INDEX IX_EmployeeApprovalConfig ON #EmployeeApprovalConfig(ID);
CREATE UNIQUE CLUSTERED INDEX IX_ApprovalSectionRole ON #ApprovalSectionRole(SectionID);
CREATE UNIQUE CLUSTERED INDEX IX_ApprovalHistorySummary ON #ApprovalHistorySummary(EntityType,EntityID,StageCode);
";
        }

        private static bool IsInspectionDeadlockException(Exception exception)
        {
            while (exception != null)
            {
                SqlException sqlException = exception as SqlException;
                if (sqlException != null)
                {
                    foreach (SqlError error in sqlException.Errors)
                        if (error.Number == 1205) return true;
                    if (sqlException.Number == 1205) return true;
                }
                exception = exception.InnerException;
            }
            return false;
        }

        [WebMethod]
        public static object GetInspectionApprovalQueueUnified(string employeeId, string companyId, string locationId,
            string approvalTab, string dateFrom, string dateThru, string inspectionTypeCode,
            string inspectionTypeDetailCode, string templateId, string scheduleTime,
            string inspectionDateFrom, string inspectionDateThru, string sectionId, string batchStatus,
            int page, int pageSize, string sortColumn, string sortDirection, string profitCenterNo = "",
            string submittedDateFrom = "", string submittedDateThru = "",
            string voidDateFrom = "", string voidDateThru = "")
        {
            employeeId = GFC.CurrentEmployeeID();
            bool isAdministrator = IsInspectionAdministrator(employeeId);
            if (!isAdministrator) employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            if (String.IsNullOrWhiteSpace(employeeId))
                throw new HttpException(403, "Supervisor identity is required.");

            approvalTab = String.Equals(approvalTab, "DASHBOARD", StringComparison.OrdinalIgnoreCase) ? "DASHBOARD" :
                (String.Equals(approvalTab, "APPROVED", StringComparison.OrdinalIgnoreCase) ? "APPROVED" :
                (String.Equals(approvalTab, "BATCH_SUBMITTED", StringComparison.OrdinalIgnoreCase) ? "BATCH_SUBMITTED" :
                (String.Equals(approvalTab, "VOID", StringComparison.OrdinalIgnoreCase) ? "VOID" : "OUTSTANDING")));

            DateTime fromDate;
            DateTime thruDate;
            if (!DateTime.TryParseExact(dateFrom, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out fromDate))
                fromDate = DateTime.Today;
            if (!DateTime.TryParseExact(dateThru, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out thruDate))
                thruDate = fromDate;
            if (fromDate > thruDate)
                throw new HttpException(400, "Approved From tidak boleh melewati Approved Thru.");

            // Parse optional inspection dates in .NET and pass typed SQL dates.
            DateTime parsedInspectionDateFrom;
            DateTime parsedInspectionDateThru;
            DateTime? inspectionDateFromValue = null;
            DateTime? inspectionDateThruValue = null;
            if (!String.IsNullOrWhiteSpace(inspectionDateFrom))
            {
                if (!DateTime.TryParseExact(inspectionDateFrom.Trim(), "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedInspectionDateFrom))
                    throw new HttpException(400, "Inspection Date From tidak valid. Gunakan format yyyy-MM-dd.");
                inspectionDateFromValue = parsedInspectionDateFrom;
            }
            if (!String.IsNullOrWhiteSpace(inspectionDateThru))
            {
                if (!DateTime.TryParseExact(inspectionDateThru.Trim(), "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedInspectionDateThru))
                    throw new HttpException(400, "Inspection Date Thru tidak valid. Gunakan format yyyy-MM-dd.");
                inspectionDateThruValue = parsedInspectionDateThru;
            }
            if (inspectionDateFromValue.HasValue && inspectionDateThruValue.HasValue &&
                inspectionDateFromValue.Value > inspectionDateThruValue.Value)
                throw new HttpException(400, "Inspection Date From tidak boleh melewati Inspection Date Thru.");

            DateTime parsedSubmittedDateFrom;
            DateTime parsedSubmittedDateThru;
            DateTime parsedVoidDateFrom;
            DateTime parsedVoidDateThru;
            DateTime? submittedDateFromValue = null;
            DateTime? submittedDateThruValue = null;
            DateTime? voidDateFromValue = null;
            DateTime? voidDateThruValue = null;

            if (!String.IsNullOrWhiteSpace(submittedDateFrom))
            {
                if (!DateTime.TryParseExact(submittedDateFrom.Trim(), "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedSubmittedDateFrom))
                    throw new HttpException(400, "Submitted Date From tidak valid. Gunakan format yyyy-MM-dd.");
                submittedDateFromValue = parsedSubmittedDateFrom;
            }
            if (!String.IsNullOrWhiteSpace(submittedDateThru))
            {
                if (!DateTime.TryParseExact(submittedDateThru.Trim(), "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedSubmittedDateThru))
                    throw new HttpException(400, "Submitted Date Thru tidak valid. Gunakan format yyyy-MM-dd.");
                submittedDateThruValue = parsedSubmittedDateThru;
            }
            if (submittedDateFromValue.HasValue && submittedDateThruValue.HasValue &&
                submittedDateFromValue.Value > submittedDateThruValue.Value)
                throw new HttpException(400, "Submitted Date From tidak boleh melewati Submitted Date Thru.");

            if (!String.IsNullOrWhiteSpace(voidDateFrom))
            {
                if (!DateTime.TryParseExact(voidDateFrom.Trim(), "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedVoidDateFrom))
                    throw new HttpException(400, "Void Date From tidak valid. Gunakan format yyyy-MM-dd.");
                voidDateFromValue = parsedVoidDateFrom;
            }
            if (!String.IsNullOrWhiteSpace(voidDateThru))
            {
                if (!DateTime.TryParseExact(voidDateThru.Trim(), "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedVoidDateThru))
                    throw new HttpException(400, "Void Date Thru tidak valid. Gunakan format yyyy-MM-dd.");
                voidDateThruValue = parsedVoidDateThru;
            }
            if (voidDateFromValue.HasValue && voidDateThruValue.HasValue &&
                voidDateFromValue.Value > voidDateThruValue.Value)
                throw new HttpException(400, "Void Date From tidak boleh melewati Void Date Thru.");

            bool countOnly = pageSize == 0;
            page = page < 1 ? 1 : page;
            pageSize = countOnly ? 0 : (pageSize <= 0 ? 25 : Math.Min(pageSize, 100));
            sortColumn = String.IsNullOrWhiteSpace(sortColumn) ? "InspectionDate" : sortColumn;
            sortDirection = String.Equals(sortDirection, "ASC", StringComparison.OrdinalIgnoreCase) ? "ASC" : "DESC";

            string[] allowedSortColumns = new[] { "InspectionDate", "InspectionNo", "InspectionTypeName",
                "InspectionTypeDetailName", "InspectionTypeCombined", "ScheduledTime", "StartDateTime", "EndDateTime", "TechnicianName", "WorkflowStatus" };
            if (!allowedSortColumns.Contains(sortColumn))
                sortColumn = "InspectionDate";

            string sql = GetInspectionApprovalOptimizationSql() + @"
SET NOCOUNT ON;

IF OBJECT_ID('tempdb..#Ranked') IS NOT NULL DROP TABLE #Ranked;
IF OBJECT_ID('tempdb..#U') IS NOT NULL DROP TABLE #U;

CREATE TABLE #U
(
    InspectionID BIGINT NOT NULL,
    ClientInspectionID VARCHAR(100) NULL,
    InspectionNo VARCHAR(100) NULL,
    CompanyID VARCHAR(10) NULL,
    LocationID VARCHAR(3) NULL,
    SectionID VARCHAR(10) NULL,
    InspectionTypeCode VARCHAR(20) NULL,
    InspectionTypeName VARCHAR(255) NULL,
    InspectionTypeDetailCode VARCHAR(50) NULL,
    InspectionTypeDetailName VARCHAR(255) NULL,
    TenantID VARCHAR(100) NULL,
    SuiteNo VARCHAR(100) NULL,
    IDTemplate INT NULL,
    IDVersion INT NULL,
    ScheduledTime VARCHAR(5) NULL,
    TemplateNo VARCHAR(100) NULL,
    TemplateName VARCHAR(255) NULL,
    TemplateVersion VARCHAR(100) NULL,
    InspectionDate DATETIME NULL,
    StartDateTime DATETIME NULL,
    EndDateTime DATETIME NULL,
    Summary VARCHAR(MAX) NULL,
    OwnerEmployeeID VARCHAR(50) NULL,
    TechnicianName VARCHAR(255) NULL,
    Status VARCHAR(20) NULL,
    IsSubmitted BIT NULL,
    SubmittedBy VARCHAR(50) NULL,
    SubmittedDate DATETIME NULL,
    IsApproved BIT NULL,
    ApprovedBy VARCHAR(50) NULL,
    ActionApprovedByName VARCHAR(255) NULL,
    ApprovedDate DATETIME NULL,
    SentDate DATETIME NULL,
    ApprovalBatchID BIGINT NULL,
    IsApproved1 BIT NULL,
    Approved1By VARCHAR(50) NULL,
    Approved1Date DATETIME NULL,
    IsApproved2 BIT NULL,
    Approved2By VARCHAR(50) NULL,
    Approved2Date DATETIME NULL,
    ApprovalRemark VARCHAR(MAX) NULL,
    ReasonVoid VARCHAR(MAX) NULL,
    ReasonVoid1 VARCHAR(MAX) NULL,
    ReasonVoid2 VARCHAR(MAX) NULL,
    FollowUp VARCHAR(MAX) NULL,
    FollowUpSection VARCHAR(50) NULL,
    FollowUpRemark VARCHAR(MAX) NULL,
    FollowUpWONo VARCHAR(100) NULL,
    InspectionMode VARCHAR(20) NULL,
    ScheduleSelectionMode VARCHAR(20) NULL,
    InspectionPointMode VARCHAR(20) NULL,
    WorkflowStatus VARCHAR(50) NULL,
    CurrentStageCode VARCHAR(30) NULL,
    BatchStatus VARCHAR(30) NULL,
    DashboardApprovedToday BIT NULL
);

INSERT INTO #U
(
    InspectionID,ClientInspectionID,InspectionNo,CompanyID,LocationID,SectionID,
    InspectionTypeCode,InspectionTypeName,InspectionTypeDetailCode,InspectionTypeDetailName,
    TenantID,SuiteNo,IDTemplate,IDVersion,ScheduledTime,TemplateNo,TemplateName,TemplateVersion,
    InspectionDate,StartDateTime,EndDateTime,Summary,OwnerEmployeeID,TechnicianName,Status,
    IsSubmitted,SubmittedBy,SubmittedDate,IsApproved,ApprovedBy,ActionApprovedByName,ApprovedDate,SentDate,ApprovalBatchID,
    IsApproved1,Approved1By,Approved1Date,IsApproved2,Approved2By,Approved2Date,
    ApprovalRemark,ReasonVoid,ReasonVoid1,ReasonVoid2,FollowUp,FollowUpSection,FollowUpRemark,FollowUpWONo,
    InspectionMode,ScheduleSelectionMode,InspectionPointMode,WorkflowStatus,CurrentStageCode,BatchStatus,DashboardApprovedToday
)
SELECT
    I.InspectionID,I.ClientInspectionID,I.InspectionNo,I.CompanyID,I.LocationID,I.SectionID,
    I.InspectionTypeCode,I.InspectionTypeName,I.InspectionTypeDetailCode,I.InspectionTypeDetailName,
    I.TenantID,I.SuiteNo,I.IDTemplate,I.IDVersion,I.ScheduledTime,I.TemplateNo,I.TemplateName,I.TemplateVersion,
    I.InspectionDate,I.StartDateTime,I.EndDateTime,I.Summary,I.OwnerEmployeeID,ISNULL(TE.Name,I.OwnerEmployeeID),I.Status,
    I.IsSubmitted,I.SubmittedBy,I.SubmittedDate,I.IsApproved,I.ApprovedBy,CASE WHEN ISNULL(I.IsApproved2,0)=1 OR NULLIF(LTRIM(RTRIM(I.Approved2By)),'') IS NOT NULL
           THEN ISNULL(NULLIF(LTRIM(RTRIM(A2E.Name)),''),I.Approved2By)
         WHEN ISNULL(I.IsApproved1,0)=1 OR NULLIF(LTRIM(RTRIM(I.Approved1By)),'') IS NOT NULL
           THEN ISNULL(NULLIF(LTRIM(RTRIM(A1E.Name)),''),I.Approved1By)
         WHEN ISNULL(I.IsApproved,0)=1
           THEN ISNULL(NULLIF(LTRIM(RTRIM(AE.Name)),''),I.ApprovedBy)
         ELSE ISNULL(NULLIF(LTRIM(RTRIM(AE.Name)),''),I.ApprovedBy) END,I.ApprovedDate,B.SentDate,ISNULL(B.ApprovalBatchID,I.ApprovalBatchID),
    I.IsApproved1,I.Approved1By,I.Approved1Date,I.IsApproved2,I.Approved2By,I.Approved2Date,
    I.ApprovalRemark,I.ReasonVoid,I.ReasonVoid1,I.ReasonVoid2,I.FollowUp,I.FollowUpSection,I.FollowUpRemark,I.FollowUpWONo,
    ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD'),
    ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM'),
    CASE WHEN ISNULL(NULLIF(IT.InspectionPointMode,''),'')<>'' THEN IT.InspectionPointMode
         WHEN I.InspectionTypeCode='CP' AND I.InspectionTypeDetailCode='MCDP-CP-MT' THEN 'DYNAMIC'
         ELSE '' END,
    CASE WHEN I.Status='DRAFT' AND (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'') THEN 'VOID'
         WHEN ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM' AND ISNULL(I.IsApproved1,0)=1 THEN 'ACKNOWLEDGED'
         WHEN ISNULL(ISNULL(B.ApprovalBatchID,I.ApprovalBatchID),0)>0 THEN 'BATCHED'
         WHEN ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM' AND ISNULL(I.IsApproved,0)=1 THEN 'VERIFIED'
         WHEN ISNULL(I.IsApproved,0)=1 THEN 'SPV APPROVED'
         WHEN ISNULL(I.IsSubmitted,0)=1 THEN 'PENDING SPV' ELSE I.Status END,
    CASE WHEN ISNULL(I.IsApproved,0)=0 THEN 'SPV'
         WHEN ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM' AND ISNULL(I.IsApproved1,0)=0 THEN (SELECT SR.ChiefRole FROM #ApprovalSectionRole SR WHERE SR.SectionID=I.SectionID)
         ELSE 'COMPLETED' END,
    CASE WHEN ISNULL(B.ApprovalBatchID,I.ApprovalBatchID) IS NULL THEN NULL ELSE B.BatchStatus END,
    CASE WHEN @ApprovalTab='DASHBOARD' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
         AND
         (
           (ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'
             AND ISNULL(I.IsApproved,0)=1 AND ISNULL(I.IsApproved1,0)=0 AND B.ApprovalBatchID IS NULL
             AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru)
             AND (@IsAdministrator=1 OR R.IsSPV=1))
           OR
           (ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'
             AND ISNULL(I.IsApproved,0)=1 AND ISNULL(I.IsApproved1,0)=1
             AND I.Approved1Date>=@DateFrom AND I.Approved1Date<DATEADD(DAY,1,@DateThru)
             AND (@IsAdministrator=1 OR R.IsSPV=1 OR (R.IsBatchChief=1 AND EXISTS
                 (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='INSPECTION'
                  AND H.EntityID=I.InspectionID
                  AND H.StageCode=(SELECT SR.ChiefRole FROM #ApprovalSectionRole SR WHERE SR.SectionID=I.SectionID)
                  AND H.HasApprovedInRange=1))))
           OR
           (NOT (ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM')
             AND ISNULL(I.IsApproved,0)=1
             AND (B.ApprovalBatchID IS NULL OR B.BatchStatus='APPROVED')
             AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru)
             AND (@IsAdministrator=1 OR R.IsSPV=1))
         )
         THEN 1 ELSE 0 END
FROM dbo.PIP_T_Inspection I
LEFT JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
LEFT JOIN dbo.M_HRD_Employee TE ON TE.EmployeeID=I.OwnerEmployeeID
LEFT JOIN dbo.M_HRD_Employee AE ON AE.EmployeeID=I.ApprovedBy
LEFT JOIN dbo.M_HRD_Employee A1E ON A1E.EmployeeID=I.Approved1By
LEFT JOIN dbo.M_HRD_Employee A2E ON A2E.EmployeeID=I.Approved2By
LEFT JOIN dbo.PIP_T_Inspection_ApprovalBatch B
    ON B.BatchNo=I.BatchNo AND B.CompanyID=I.CompanyID AND B.LocationID=I.LocationID
CROSS APPLY
(
    SELECT
      CASE WHEN EXISTS
      (
        SELECT 1 FROM #EmployeeApprovalConfig C
        WHERE 1=1
          AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';SPV;'+I.SectionID
          
      ) THEN 1 ELSE 0 END IsSPV,
      CASE WHEN ISNULL(IT.InspectionMode,'STANDARD')='BATCH'
             AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'
             AND EXISTS
      (
        SELECT 1 FROM #EmployeeApprovalConfig C
        WHERE 1=1
          AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';'+(SELECT SR.ChiefRole FROM #ApprovalSectionRole SR WHERE SR.SectionID=I.SectionID)
          
      ) THEN 1 ELSE 0 END IsBatchChief
) R
CROSS APPLY
(
    SELECT
      CASE WHEN ISNULL(I.ReasonVoid,'')<>'' AND
        (ISNULL(I.ApprovedDate,CONVERT(DATETIME,'19000101',112))>CONVERT(DATETIME,'19000101',112)
         OR EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='INSPECTION' AND H.EntityID=I.InspectionID AND H.StageCode='SPV' AND H.HasVoid=1 AND (H.HasVoidWithoutDate=1 OR H.LastResubmitDate IS NULL OR H.LastVoidDate>=H.LastResubmitDate))) THEN 1 ELSE 0 END VoidSPV,
      CASE WHEN ISNULL(I.ReasonVoid1,'')<>'' AND
        EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='INSPECTION' AND H.EntityID=I.InspectionID AND H.StageCode=(SELECT SR.ChiefRole FROM #ApprovalSectionRole SR WHERE SR.SectionID=I.SectionID) AND H.HasVoid=1 AND (H.HasVoidWithoutDate=1 OR H.LastResubmitDate IS NULL OR H.LastVoidDate>=H.LastResubmitDate)) THEN 1 ELSE 0 END VoidBatchChief,
      (SELECT MAX(H.LastVoidDate)
       FROM #ApprovalHistorySummary H
       WHERE H.EntityType='INSPECTION' AND H.EntityID=I.InspectionID
         AND H.HasVoid=1 AND H.LastVoidDate IS NOT NULL
         AND (H.LastResubmitDate IS NULL OR H.LastVoidDate>=H.LastResubmitDate)) AS VoidDate
) V
WHERE I.CompanyID=@CompanyID AND I.LocationID=@LocationID AND ISNULL(I.IsActive,1)=1
  AND ISNULL(IT.InspectionMode,'STANDARD') IN ('STANDARD','BATCH')
  AND ISNULL(IT.ScheduleSelectionMode,'PARAM')<>'INSPECT'
  AND EXISTS
  (
    SELECT 1 FROM dbo.PIP_M_CheckListWOPM T
    WHERE T.IDTemplate=I.IDTemplate AND T.SectionID=I.SectionID AND ISNULL(T.TemplateType,'W')='I'
      AND (ISNULL(T.CompanyScope,'S')='A' OR (';'+ISNULL(T.CompanyLocationList,'')+';' LIKE '%;'+I.CompanyID+I.LocationID+';%'))
      AND (ISNULL(T.EmployeeList,'')='' OR (';'+ISNULL(T.EmployeeList,'')+';' LIKE '%;'+I.OwnerEmployeeID+';%'))
  )
  AND @ApprovalUserScopeValid=1
  AND
  (
    (@ApprovalTab='OUTSTANDING' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
      AND ISNULL(I.IsApproved,0)=0 AND (@IsAdministrator=1 OR R.IsSPV=1))
    OR
    (@ApprovalTab='APPROVED' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
      AND ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'
      AND ISNULL(I.IsApproved,0)=1 AND ISNULL(I.IsApproved1,0)=0 AND B.ApprovalBatchID IS NULL
      AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru)
      AND (@IsAdministrator=1 OR R.IsSPV=1))
    OR
    (@ApprovalTab='APPROVED' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
      AND ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'
      AND ISNULL(I.IsApproved,0)=1 AND ISNULL(I.IsApproved1,0)=1
      AND I.Approved1Date>=@DateFrom AND I.Approved1Date<DATEADD(DAY,1,@DateThru)
      AND (@IsAdministrator=1 OR R.IsSPV=1 OR (R.IsBatchChief=1 AND EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='INSPECTION' AND H.EntityID=I.InspectionID AND H.StageCode=(SELECT SR.ChiefRole FROM #ApprovalSectionRole SR WHERE SR.SectionID=I.SectionID) AND H.HasApprovedInRange=1))))
    OR
    (@ApprovalTab='APPROVED' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
      AND NOT (ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM')
      AND ISNULL(I.IsApproved,0)=1
      AND (B.ApprovalBatchID IS NULL OR B.BatchStatus='APPROVED')
      AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru)
      AND (@IsAdministrator=1 OR R.IsSPV=1))
    OR
    (@ApprovalTab='BATCH_SUBMITTED' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
      AND ((ISNULL(IT.InspectionMode,'STANDARD')='STANDARD')
        OR (ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'))
      AND ISNULL(I.IsApproved,0)=1 AND B.ApprovalBatchID IS NOT NULL
      AND (@IsAdministrator=1 OR R.IsSPV=1))
    OR
    (@ApprovalTab='VOID' AND I.Status='DRAFT' AND ISNULL(I.IsSubmitted,0)=0
      AND ISNULL(I.IsApproved,0)=0 AND ISNULL(I.IsApproved1,0)=0 AND ISNULL(I.IsApproved2,0)=0
      AND (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')
      AND (@IsAdministrator=1 OR R.IsSPV=1 OR R.IsBatchChief=1))
    OR
    (@ApprovalTab='DASHBOARD' AND
      (
        (I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
          AND ISNULL(I.IsApproved,0)=0 AND (@IsAdministrator=1 OR R.IsSPV=1))
        OR
        (I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
          AND ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'
          AND ISNULL(I.IsApproved,0)=1 AND ISNULL(I.IsApproved1,0)=0 AND B.ApprovalBatchID IS NULL
          AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru)
          AND (@IsAdministrator=1 OR R.IsSPV=1))
        OR
        (I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
          AND ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'
          AND ISNULL(I.IsApproved,0)=1 AND ISNULL(I.IsApproved1,0)=1
          AND I.Approved1Date>=@DateFrom AND I.Approved1Date<DATEADD(DAY,1,@DateThru)
          AND (@IsAdministrator=1 OR R.IsSPV=1 OR (R.IsBatchChief=1 AND EXISTS
              (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='INSPECTION'
               AND H.EntityID=I.InspectionID
               AND H.StageCode=(SELECT SR.ChiefRole FROM #ApprovalSectionRole SR WHERE SR.SectionID=I.SectionID)
               AND H.HasApprovedInRange=1))))
        OR
        (I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
          AND NOT (ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM')
          AND ISNULL(I.IsApproved,0)=1
          AND (B.ApprovalBatchID IS NULL OR B.BatchStatus='APPROVED')
          AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru)
          AND (@IsAdministrator=1 OR R.IsSPV=1))
        OR
        (I.Status='DRAFT' AND ISNULL(I.IsSubmitted,0)=0
          AND ISNULL(I.IsApproved,0)=0 AND ISNULL(I.IsApproved1,0)=0 AND ISNULL(I.IsApproved2,0)=0
          AND (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')
          AND (@IsAdministrator=1 OR R.IsSPV=1 OR R.IsBatchChief=1))
      ))
  )
  -- Batch Submitted date is based on the batch email dispatch timestamp.
  AND
  (
      @ApprovalTab<>'BATCH_SUBMITTED'
      OR
      (
          (@SubmittedDateFrom IS NULL OR B.SentDate>=@SubmittedDateFrom)
          AND (@SubmittedDateThru IS NULL OR B.SentDate<DATEADD(DAY,1,@SubmittedDateThru))
      )
  )
  AND
  (
      @ApprovalTab NOT IN ('VOID','DASHBOARD')
      OR
      (
          (@VoidDateFrom IS NULL OR V.VoidDate>=@VoidDateFrom)
          AND (@VoidDateThru IS NULL OR V.VoidDate<DATEADD(DAY,1,@VoidDateThru))
      )
  )
  AND (@InspectionTypeCode='' OR I.InspectionTypeCode=@InspectionTypeCode)
  AND (@InspectionTypeDetailCode='' OR I.InspectionTypeDetailCode=@InspectionTypeDetailCode)
  AND (@TemplateId IS NULL OR I.IDTemplate=@TemplateId)
  AND (@ScheduleTime='' OR I.ScheduledTime=@ScheduleTime)
  AND (@InspectionDateFrom IS NULL OR I.InspectionDate>=@InspectionDateFrom)
  AND (@InspectionDateThru IS NULL OR I.InspectionDate<DATEADD(DAY,1,@InspectionDateThru))
  AND (@SectionFilter='' OR I.SectionID=@SectionFilter)
  AND (@ProfitCenterFilter='' OR EXISTS (
      SELECT 1 FROM dbo.PIP_M_Section PS
      WHERE PS.SectionID=I.SectionID
        AND LTRIM(RTRIM(ISNULL(PS.ProfitCenterNo,'')))=@ProfitCenterFilter
  ));

INSERT INTO #U
(
    InspectionID,ClientInspectionID,InspectionNo,CompanyID,LocationID,SectionID,
    InspectionTypeCode,InspectionTypeName,InspectionTypeDetailCode,InspectionTypeDetailName,
    TenantID,SuiteNo,IDTemplate,IDVersion,ScheduledTime,TemplateNo,TemplateName,TemplateVersion,
    InspectionDate,StartDateTime,EndDateTime,Summary,OwnerEmployeeID,TechnicianName,Status,
    IsSubmitted,SubmittedBy,SubmittedDate,IsApproved,ApprovedBy,ActionApprovedByName,ApprovedDate,SentDate,ApprovalBatchID,
    IsApproved1,Approved1By,Approved1Date,IsApproved2,Approved2By,Approved2Date,
    ApprovalRemark,ReasonVoid,ReasonVoid1,ReasonVoid2,FollowUp,FollowUpSection,FollowUpRemark,FollowUpWONo,
    InspectionMode,ScheduleSelectionMode,InspectionPointMode,WorkflowStatus,CurrentStageCode,BatchStatus,DashboardApprovedToday
)
SELECT
    I.InspectionID,I.ClientInspectionID,I.InspectionNo,I.CompanyID,I.LocationID,I.SectionID,
    I.InspectionTypeCode,I.InspectionTypeName,I.InspectionTypeDetailCode,I.InspectionTypeDetailName,
    I.TenantID,I.SuiteNo,I.IDTemplate,I.IDVersion,I.ScheduledTime,I.TemplateNo,I.TemplateName,I.TemplateVersion,
    I.InspectionDate,I.StartDateTime,I.EndDateTime,I.Summary,I.OwnerEmployeeID,ISNULL(TE.Name,I.OwnerEmployeeID),I.Status,
    I.IsSubmitted,I.SubmittedBy,I.SubmittedDate,I.IsApproved,I.ApprovedBy,CASE WHEN ISNULL(I.IsApproved2,0)=1 OR NULLIF(LTRIM(RTRIM(I.Approved2By)),'') IS NOT NULL
           THEN ISNULL(NULLIF(LTRIM(RTRIM(A2E.Name)),''),I.Approved2By)
         WHEN ISNULL(I.IsApproved1,0)=1 OR NULLIF(LTRIM(RTRIM(I.Approved1By)),'') IS NOT NULL
           THEN ISNULL(NULLIF(LTRIM(RTRIM(A1E.Name)),''),I.Approved1By)
         WHEN ISNULL(I.IsApproved,0)=1
           THEN ISNULL(NULLIF(LTRIM(RTRIM(AE.Name)),''),I.ApprovedBy)
         ELSE ISNULL(NULLIF(LTRIM(RTRIM(AE.Name)),''),I.ApprovedBy) END,I.ApprovedDate,
    CAST(NULL AS DATETIME),CAST(NULL AS BIGINT),I.IsApproved1,I.Approved1By,I.Approved1Date,I.IsApproved2,I.Approved2By,I.Approved2Date,
    I.ApprovalRemark,I.ReasonVoid,I.ReasonVoid1,I.ReasonVoid2,I.FollowUp,I.FollowUpSection,I.FollowUpRemark,I.FollowUpWONo,
    'BATCH',ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM'),
    ISNULL(NULLIF(IT.InspectionPointMode,''),''),
    CASE WHEN I.Status='DRAFT' AND (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'') THEN 'VOID'
         WHEN I.IsApproved2=1 THEN 'ACKNOWLEDGE 2'
         WHEN I.IsApproved1=1 THEN 'ACKNOWLEDGE 1'
         WHEN I.IsApproved=1 THEN 'VERIFIED' ELSE 'CHECKED' END,
    CASE WHEN I.IsApproved=0 THEN 'SPV' WHEN I.IsApproved1=0 THEN 'CHIEF_SEC'
         WHEN I.IsApproved2=0 THEN 'CHIEF_ENG' ELSE 'COMPLETED' END,
    NULL,
    CASE WHEN @ApprovalTab='DASHBOARD' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
         AND
         (
           (@IsAdministrator=1 AND
             ((ISNULL(I.IsApproved,0)=1 AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru))
              OR (ISNULL(I.IsApproved1,0)=1 AND I.Approved1Date>=@DateFrom AND I.Approved1Date<DATEADD(DAY,1,@DateThru))
              OR (ISNULL(I.IsApproved2,0)=1 AND I.Approved2Date>=@DateFrom AND I.Approved2Date<DATEADD(DAY,1,@DateThru))))
           OR (R.IsSPV=1 AND ISNULL(I.IsApproved,0)=1 AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru))
           OR (R.IsCS=1 AND ISNULL(I.IsApproved1,0)=1 AND I.Approved1Date>=@DateFrom AND I.Approved1Date<DATEADD(DAY,1,@DateThru)
               AND EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='CHIEF_SEC' AND H.HasApprovedInRange=1))
           OR (R.IsCE=1 AND ISNULL(I.IsApproved2,0)=1 AND I.Approved2Date>=@DateFrom AND I.Approved2Date<DATEADD(DAY,1,@DateThru)
               AND EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='CHIEF_ENG' AND H.HasApprovedInRange=1))
         )
         THEN 1 ELSE 0 END
FROM dbo.PIP_T_Inspection I
LEFT JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
LEFT JOIN dbo.M_HRD_Employee TE ON TE.EmployeeID=I.OwnerEmployeeID
LEFT JOIN dbo.M_HRD_Employee AE ON AE.EmployeeID=I.ApprovedBy
LEFT JOIN dbo.M_HRD_Employee A1E ON A1E.EmployeeID=I.Approved1By
LEFT JOIN dbo.M_HRD_Employee A2E ON A2E.EmployeeID=I.Approved2By
CROSS APPLY
(
    SELECT
      CASE WHEN EXISTS (SELECT 1 FROM #EmployeeApprovalConfig C WHERE 1=1
        AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';SPV;'+I.SectionID
        ) THEN 1 ELSE 0 END IsSPV,
      CASE WHEN EXISTS (SELECT 1 FROM #EmployeeApprovalConfig C WHERE 1=1
        AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';CHIEF_SEC'
        ) THEN 1 ELSE 0 END IsCS,
      CASE WHEN EXISTS (SELECT 1 FROM #EmployeeApprovalConfig C WHERE 1=1
        AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';CHIEF_ENG'
        ) THEN 1 ELSE 0 END IsCE
) R
CROSS APPLY
(
    SELECT
      CASE WHEN ISNULL(I.ReasonVoid,'')<>'' AND
        (ISNULL(I.ApprovedDate,CONVERT(DATETIME,'19000101',112))>CONVERT(DATETIME,'19000101',112)
         OR EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='SPV' AND H.HasVoid=1 AND (H.HasVoidWithoutDate=1 OR H.LastResubmitDate IS NULL OR H.LastVoidDate>=H.LastResubmitDate))) THEN 1 ELSE 0 END VoidSPV,
      CASE WHEN ISNULL(I.ReasonVoid1,'')<>'' AND
        (ISNULL(I.Approved1Date,CONVERT(DATETIME,'19000101',112))>CONVERT(DATETIME,'19000101',112)
         OR EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='CHIEF_SEC' AND H.HasVoid=1 AND (H.HasVoidWithoutDate=1 OR H.LastResubmitDate IS NULL OR H.LastVoidDate>=H.LastResubmitDate))) THEN 1 ELSE 0 END VoidCE,
      CASE WHEN ISNULL(I.ReasonVoid2,'')<>'' AND
        (ISNULL(I.Approved2Date,CONVERT(DATETIME,'19000101',112))>CONVERT(DATETIME,'19000101',112)
         OR EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='CHIEF_ENG' AND H.HasVoid=1 AND (H.HasVoidWithoutDate=1 OR H.LastResubmitDate IS NULL OR H.LastVoidDate>=H.LastResubmitDate))) THEN 1 ELSE 0 END VoidCS,
      (SELECT MAX(H.LastVoidDate)
       FROM #ApprovalHistorySummary H
       WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID
         AND H.HasVoid=1 AND H.LastVoidDate IS NOT NULL
         AND (H.LastResubmitDate IS NULL OR H.LastVoidDate>=H.LastResubmitDate)) AS VoidDate
) V
WHERE ISNULL(IT.InspectionMode,'STANDARD')='BATCH'
  AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='INSPECT'
  AND I.InspectionMode='BATCH'
  AND I.CompanyID=@CompanyID AND I.LocationID=@LocationID AND ISNULL(I.IsActive,1)=1
  AND @ApprovalUserScopeValid=1
  AND EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM T WHERE T.IDTemplate=I.IDTemplate AND T.SectionID=I.SectionID AND ISNULL(T.TemplateType,'W')='I'
      AND (ISNULL(T.CompanyScope,'S')='A' OR (';'+ISNULL(T.CompanyLocationList,'')+';' LIKE '%;'+I.CompanyID+I.LocationID+';%'))
      AND (ISNULL(T.EmployeeList,'')='' OR (';'+ISNULL(T.EmployeeList,'')+';' LIKE '%;'+I.OwnerEmployeeID+';%')))
  AND
  (
    (@ApprovalTab='OUTSTANDING' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1 AND
      ((@IsAdministrator=1 AND ISNULL(I.IsApproved2,0)=0) OR (R.IsSPV=1 AND ISNULL(I.IsApproved,0)=0)
       OR (R.IsCS=1 AND ISNULL(I.IsApproved,0)=1 AND ISNULL(I.IsApproved1,0)=0)
       OR (R.IsCE=1 AND ISNULL(I.IsApproved1,0)=1 AND ISNULL(I.IsApproved2,0)=0)))
    OR
    (@ApprovalTab='APPROVED' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1 AND
      ((@IsAdministrator=1 AND
        ((ISNULL(I.IsApproved,0)=1 AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru))
         OR (ISNULL(I.IsApproved1,0)=1 AND I.Approved1Date>=@DateFrom AND I.Approved1Date<DATEADD(DAY,1,@DateThru))
         OR (ISNULL(I.IsApproved2,0)=1 AND I.Approved2Date>=@DateFrom AND I.Approved2Date<DATEADD(DAY,1,@DateThru))))
       OR (R.IsSPV=1 AND ISNULL(I.IsApproved,0)=1 AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru))
       OR (R.IsCS=1 AND ISNULL(I.IsApproved1,0)=1 AND I.Approved1Date>=@DateFrom AND I.Approved1Date<DATEADD(DAY,1,@DateThru)
           AND EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='CHIEF_SEC' AND H.HasApprovedInRange=1))
       OR (R.IsCE=1 AND ISNULL(I.IsApproved2,0)=1 AND I.Approved2Date>=@DateFrom AND I.Approved2Date<DATEADD(DAY,1,@DateThru)
           AND EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='CHIEF_ENG' AND H.HasApprovedInRange=1))))
    OR
    (@ApprovalTab='VOID' AND I.Status='DRAFT' AND ISNULL(I.IsSubmitted,0)=0 AND ISNULL(I.IsApproved,0)=0
      AND ISNULL(I.IsApproved1,0)=0 AND ISNULL(I.IsApproved2,0)=0
      AND (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')
      AND
      (
        (@IsAdministrator=1 AND (V.VoidSPV=1 OR V.VoidCE=1 OR V.VoidCS=1))
        OR (R.IsSPV=1 AND V.VoidSPV=1)
        OR (R.IsCS=1 AND V.VoidCE=1)
        OR (R.IsCE=1 AND V.VoidCS=1)
      ))
    OR
    (@ApprovalTab='DASHBOARD' AND
      (
        (I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1 AND
          ((@IsAdministrator=1 AND ISNULL(I.IsApproved2,0)=0)
           OR (R.IsSPV=1 AND ISNULL(I.IsApproved,0)=0)
           OR (R.IsCS=1 AND ISNULL(I.IsApproved,0)=1 AND ISNULL(I.IsApproved1,0)=0)
           OR (R.IsCE=1 AND ISNULL(I.IsApproved1,0)=1 AND ISNULL(I.IsApproved2,0)=0)))
        OR
        (I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1 AND
          ((@IsAdministrator=1 AND
            ((ISNULL(I.IsApproved,0)=1 AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru))
             OR (ISNULL(I.IsApproved1,0)=1 AND I.Approved1Date>=@DateFrom AND I.Approved1Date<DATEADD(DAY,1,@DateThru))
             OR (ISNULL(I.IsApproved2,0)=1 AND I.Approved2Date>=@DateFrom AND I.Approved2Date<DATEADD(DAY,1,@DateThru))))
           OR (R.IsSPV=1 AND ISNULL(I.IsApproved,0)=1 AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru))
           OR (R.IsCS=1 AND ISNULL(I.IsApproved1,0)=1 AND I.Approved1Date>=@DateFrom AND I.Approved1Date<DATEADD(DAY,1,@DateThru)
               AND EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='CHIEF_SEC' AND H.HasApprovedInRange=1))
           OR (R.IsCE=1 AND ISNULL(I.IsApproved2,0)=1 AND I.Approved2Date>=@DateFrom AND I.Approved2Date<DATEADD(DAY,1,@DateThru)
               AND EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='CHIEF_ENG' AND H.HasApprovedInRange=1))))
        OR
        (I.Status='DRAFT' AND ISNULL(I.IsSubmitted,0)=0 AND ISNULL(I.IsApproved,0)=0
          AND ISNULL(I.IsApproved1,0)=0 AND ISNULL(I.IsApproved2,0)=0
          AND (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')
          AND
          (
            (@IsAdministrator=1 AND (V.VoidSPV=1 OR V.VoidCE=1 OR V.VoidCS=1))
            OR (R.IsSPV=1 AND V.VoidSPV=1)
            OR (R.IsCS=1 AND V.VoidCE=1)
            OR (R.IsCE=1 AND V.VoidCS=1)
          ))
      ))
  )
  AND
  (
      @ApprovalTab NOT IN ('VOID','DASHBOARD')
      OR
      (
          (@VoidDateFrom IS NULL OR V.VoidDate>=@VoidDateFrom)
          AND (@VoidDateThru IS NULL OR V.VoidDate<DATEADD(DAY,1,@VoidDateThru))
      )
  )
  AND (@InspectionTypeCode='' OR I.InspectionTypeCode=@InspectionTypeCode)
  AND (@InspectionTypeDetailCode='' OR I.InspectionTypeDetailCode=@InspectionTypeDetailCode)
  AND (@TemplateId IS NULL OR I.IDTemplate=@TemplateId)
  AND (@ScheduleTime='' OR I.ScheduledTime=@ScheduleTime)
  AND (@InspectionDateFrom IS NULL OR I.InspectionDate>=@InspectionDateFrom)
  AND (@InspectionDateThru IS NULL OR I.InspectionDate<DATEADD(DAY,1,@InspectionDateThru))
  AND (@SectionFilter='' OR I.SectionID=@SectionFilter)
  AND (@ProfitCenterFilter='' OR EXISTS (
      SELECT 1 FROM dbo.PIP_M_Section PS
      WHERE PS.SectionID=I.SectionID
        AND LTRIM(RTRIM(ISNULL(PS.ProfitCenterNo,'')))=@ProfitCenterFilter
  ));

-- Count-only calls stop here: badges need only the count, not filter metadata,
-- sorting, ROW_NUMBER, or a paged result set.
IF @PageSize=0
BEGIN
    DELETE FROM #U
    WHERE
        (@BatchStatus='NOT_SENT' AND ApprovalBatchID IS NOT NULL)
     OR (@BatchStatus='SENT' AND ApprovalBatchID IS NULL)
     OR (@BatchStatus NOT IN ('','NOT_SENT','SENT')
         AND ISNULL(BatchStatus,'')<>@BatchStatus);

    IF @ApprovalTab='DASHBOARD'
    BEGIN
        SELECT
            SUM(CASE WHEN Status='DONE' AND ISNULL(IsSubmitted,0)=1
                AND ((ScheduleSelectionMode='INSPECT' AND CurrentStageCode<>'COMPLETED')
                     OR (ISNULL(ScheduleSelectionMode,'PARAM')<>'INSPECT' AND ISNULL(IsApproved,0)=0))
                THEN 1 ELSE 0 END) AS PendingApproval,
            SUM(CASE WHEN ISNULL(DashboardApprovedToday,0)=1
                THEN 1 ELSE 0 END) AS ApprovedToday,
            SUM(CASE WHEN Status='DRAFT' AND ISNULL(IsSubmitted,0)=0
                AND ISNULL(IsApproved,0)=0 AND ISNULL(IsApproved1,0)=0 AND ISNULL(IsApproved2,0)=0
                AND (ISNULL(ReasonVoid,'')<>'' OR ISNULL(ReasonVoid1,'')<>'' OR ISNULL(ReasonVoid2,'')<>'')
                THEN 1 ELSE 0 END) AS VoidCount
        FROM #U;
        DROP TABLE #U;
        RETURN;
    END;

    SELECT COUNT(1) AS TotalCount FROM #U;
    DROP TABLE #U;
    RETURN;
END;

SELECT
    STUFF((SELECT DISTINCT CHAR(10)
             +ISNULL(CONVERT(VARCHAR(50),F.InspectionTypeCode),'')+CHAR(9)+ISNULL(F.InspectionTypeName,'')
             +CHAR(9)+ISNULL(CONVERT(VARCHAR(50),F.InspectionTypeDetailCode),'')+CHAR(9)+ISNULL(F.InspectionTypeDetailName,'')
             +CHAR(9)+ISNULL(CONVERT(VARCHAR(50),F.IDTemplate),'')+CHAR(9)+ISNULL(F.TemplateNo,'')
             +CHAR(9)+ISNULL(F.ScheduledTime,'')
           FROM #U F FOR XML PATH(''), TYPE).value('.','VARCHAR(MAX)'),1,1,'') AS FilterRows
INTO #UF;

DELETE FROM #U
WHERE
    (@BatchStatus='NOT_SENT' AND ApprovalBatchID IS NOT NULL)
 OR (@BatchStatus='SENT' AND ApprovalBatchID IS NULL)
 OR (@BatchStatus NOT IN ('','NOT_SENT','SENT')
     AND ISNULL(BatchStatus,'')<>@BatchStatus);

-- Keep the sort/paging table narrow. The checklist detail is fetched by
-- InspectionID on demand; large narrative/remark/follow-up fields are not needed
-- to render or select a row in the SPV queue.
SELECT
    U.InspectionID,U.ClientInspectionID,U.InspectionNo,U.CompanyID,U.LocationID,U.SectionID,
    U.InspectionTypeCode,U.InspectionTypeName,U.InspectionTypeDetailCode,U.InspectionTypeDetailName,
    U.TenantID,U.SuiteNo,U.IDTemplate,U.ScheduledTime,U.TemplateNo,
    U.InspectionDate,U.StartDateTime,U.EndDateTime,
    U.OwnerEmployeeID,U.TechnicianName,U.Status,U.IsSubmitted,U.SubmittedDate,
    U.IsApproved,U.ApprovedBy,U.ActionApprovedByName,U.ApprovedDate,U.SentDate,U.ApprovalBatchID,
    U.IsApproved1,U.Approved1Date,U.IsApproved2,U.Approved2Date,
    U.ReasonVoid,U.ReasonVoid1,U.ReasonVoid2,
    U.InspectionMode,U.ScheduleSelectionMode,U.InspectionPointMode,
    U.WorkflowStatus,U.CurrentStageCode,U.BatchStatus,
    ROW_NUMBER() OVER
    (
      ORDER BY
        CASE WHEN @SortColumn='InspectionDate' AND @SortDirection='ASC' THEN U.InspectionDate END ASC,
        CASE WHEN @SortColumn='InspectionDate' AND @SortDirection='DESC' THEN U.InspectionDate END DESC,
        CASE WHEN @SortColumn='InspectionNo' AND @SortDirection='ASC' THEN U.InspectionNo END ASC,
        CASE WHEN @SortColumn='InspectionNo' AND @SortDirection='DESC' THEN U.InspectionNo END DESC,
        CASE WHEN @SortColumn='InspectionTypeName' AND @SortDirection='ASC' THEN U.InspectionTypeName END ASC,
        CASE WHEN @SortColumn='InspectionTypeName' AND @SortDirection='DESC' THEN U.InspectionTypeName END DESC,
        CASE WHEN @SortColumn='InspectionTypeCombined' AND @SortDirection='ASC' THEN
            ISNULL(NULLIF(U.InspectionTypeName,''), ISNULL(U.InspectionTypeCode,'')) +
            CASE WHEN ISNULL(NULLIF(U.InspectionTypeDetailName,''), ISNULL(U.InspectionTypeDetailCode,'')) <> ''
                 THEN ' — ' + ISNULL(NULLIF(U.InspectionTypeDetailName,''), ISNULL(U.InspectionTypeDetailCode,'')) ELSE '' END
        END ASC,
        CASE WHEN @SortColumn='InspectionTypeCombined' AND @SortDirection='DESC' THEN
            ISNULL(NULLIF(U.InspectionTypeName,''), ISNULL(U.InspectionTypeCode,'')) +
            CASE WHEN ISNULL(NULLIF(U.InspectionTypeDetailName,''), ISNULL(U.InspectionTypeDetailCode,'')) <> ''
                 THEN ' — ' + ISNULL(NULLIF(U.InspectionTypeDetailName,''), ISNULL(U.InspectionTypeDetailCode,'')) ELSE '' END
        END DESC,
        CASE WHEN @SortColumn='InspectionTypeDetailName' AND @SortDirection='ASC' THEN U.InspectionTypeDetailName END ASC,
        CASE WHEN @SortColumn='InspectionTypeDetailName' AND @SortDirection='DESC' THEN U.InspectionTypeDetailName END DESC,
        CASE WHEN @SortColumn='ScheduledTime' AND @SortDirection='ASC' THEN U.ScheduledTime END ASC,
        CASE WHEN @SortColumn='ScheduledTime' AND @SortDirection='DESC' THEN U.ScheduledTime END DESC,
        CASE WHEN @SortColumn='StartDateTime' AND @SortDirection='ASC' THEN U.StartDateTime END ASC,
        CASE WHEN @SortColumn='StartDateTime' AND @SortDirection='DESC' THEN U.StartDateTime END DESC,
        CASE WHEN @SortColumn='EndDateTime' AND @SortDirection='ASC' THEN U.EndDateTime END ASC,
        CASE WHEN @SortColumn='EndDateTime' AND @SortDirection='DESC' THEN U.EndDateTime END DESC,
        CASE WHEN @SortColumn='TechnicianName' AND @SortDirection='ASC' THEN U.TechnicianName END ASC,
        CASE WHEN @SortColumn='TechnicianName' AND @SortDirection='DESC' THEN U.TechnicianName END DESC,
        CASE WHEN @SortColumn='WorkflowStatus' AND @SortDirection='ASC' THEN U.WorkflowStatus END ASC,
        CASE WHEN @SortColumn='WorkflowStatus' AND @SortDirection='DESC' THEN U.WorkflowStatus END DESC,
        U.InspectionID DESC
    ) AS RowNumber
INTO #Ranked
FROM #U U;

SELECT R.*, VD.VoidDate,
       (SELECT COUNT(1) FROM #Ranked) AS TotalCount,
       F.FilterRows
FROM #Ranked R
CROSS JOIN #UF F
OUTER APPLY
(
    SELECT MAX(H.LastVoidDate) AS VoidDate
    FROM #ApprovalHistorySummary H
    WHERE H.EntityID=R.InspectionID
      AND H.EntityType=CASE
          WHEN R.InspectionMode='BATCH' AND R.ScheduleSelectionMode='INSPECT'
              THEN 'LIGHTNING'
          ELSE 'INSPECTION'
      END
      AND H.HasVoid=1
      AND H.LastVoidDate IS NOT NULL
      AND (H.LastResubmitDate IS NULL OR H.LastVoidDate>=H.LastResubmitDate)
) VD
WHERE R.RowNumber BETWEEN ((@Page-1)*@PageSize)+1 AND @Page*@PageSize
ORDER BY R.RowNumber;

DROP TABLE #Ranked;

DROP TABLE #UF;

DROP TABLE #U;";

            SqlParameter[] queueParameters = new SqlParameter[] {
                new SqlParameter("@EmployeeID", employeeId),
                new SqlParameter("@IsAdministrator", isAdministrator ? 1 : 0),
                new SqlParameter("@ApprovalTab", approvalTab),
                new SqlParameter("@CompanyID", companyId),
                new SqlParameter("@LocationID", locationId),
                new SqlParameter("@DateFrom", fromDate),
                new SqlParameter("@DateThru", thruDate),
                new SqlParameter("@InspectionTypeCode", inspectionTypeCode ?? ""),
                new SqlParameter("@InspectionTypeDetailCode", inspectionTypeDetailCode ?? ""),
                CreateInspectionTemplateIdParameter(templateId),
                new SqlParameter("@ScheduleTime", scheduleTime ?? ""),
                new SqlParameter("@InspectionDateFrom", SqlDbType.DateTime) {
                    Value = inspectionDateFromValue.HasValue ? (object)inspectionDateFromValue.Value : DBNull.Value
                },
                new SqlParameter("@InspectionDateThru", SqlDbType.DateTime) {
                    Value = inspectionDateThruValue.HasValue ? (object)inspectionDateThruValue.Value : DBNull.Value
                },
                new SqlParameter("@SectionFilter", sectionId ?? ""),
                new SqlParameter("@ProfitCenterFilter", String.Equals(profitCenterNo, "ALL", StringComparison.OrdinalIgnoreCase) ? "" : (profitCenterNo ?? "")),
                new SqlParameter("@SubmittedDateFrom", SqlDbType.DateTime) {
                    Value = submittedDateFromValue.HasValue ? (object)submittedDateFromValue.Value : DBNull.Value
                },
                new SqlParameter("@SubmittedDateThru", SqlDbType.DateTime) {
                    Value = submittedDateThruValue.HasValue ? (object)submittedDateThruValue.Value : DBNull.Value
                },
                new SqlParameter("@VoidDateFrom", SqlDbType.DateTime) {
                    Value = voidDateFromValue.HasValue ? (object)voidDateFromValue.Value : DBNull.Value
                },
                new SqlParameter("@VoidDateThru", SqlDbType.DateTime) {
                    Value = voidDateThruValue.HasValue ? (object)voidDateThruValue.Value : DBNull.Value
                },
                new SqlParameter("@BatchStatus", batchStatus ?? ""),
                new SqlParameter("@Page", page),
                new SqlParameter("@PageSize", pageSize),
                new SqlParameter("@SortColumn", sortColumn),
                new SqlParameter("@SortDirection", sortDirection)
            };

            DataTable rows = null;
            Exception lastQueueException = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    using (var br = new WAL.BR.CF())
                    {
                        rows = br.EQueryP(sql, queueParameters);
                    }
                    lastQueueException = null;
                    break;
                }
                catch (Exception ex)
                {
                    lastQueueException = ex;
                    if (!IsInspectionDeadlockException(ex) || attempt >= 2)
                        break;

                    // SQL Server error 1205 rolls back the selected statement/transaction.
                    // Recreate the data-access wrapper and retry the read-only queue query
                    // after a short increasing delay to avoid immediately colliding again.
                    System.Threading.Thread.Sleep(attempt == 0 ? 150 : 350);
                }
            }
            if (lastQueueException != null)
            {
                Exception ex = lastQueueException;
                string sqlFingerprint;
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(sql ?? ""));
                    sqlFingerprint = BitConverter.ToString(hash).Replace("-", "");
                }

                const string buildTag = "INSPEC_APPROVAL_QUEUE_AUDIT_20261130_01";
                WriteInspectionSyncError(
                    "GetInspectionApprovalQueueUnified SQL execution [" + buildTag + "; SQL_SHA256=" + sqlFingerprint + "]",
                    "",
                    employeeId,
                    null,
                    ex,
                    "GetInspectionApprovalQueueUnified",
                    queueParameters,
                    "NOT_STARTED");

                throw new Exception(
                    buildTag + "; SQL_SHA256=" + sqlFingerprint + "; " +
                    (ex.Message ?? "Approval queue SQL execution failed."),
                    ex);
            }

            if (countOnly)
            {
                if (approvalTab == "DASHBOARD")
                {
                    DataRow dashboardRow = rows == null || rows.Rows.Count == 0 ? null : rows.Rows[0];
                    Func<string, int> readDashboardCount = delegate(string columnName)
                    {
                        if (dashboardRow == null || !rows.Columns.Contains(columnName) ||
                            dashboardRow[columnName] == DBNull.Value) return 0;
                        return Convert.ToInt32(dashboardRow[columnName]);
                    };
                    return new
                    {
                        success = true,
                        pendingApproval = readDashboardCount("PendingApproval"),
                        approvedToday = readDashboardCount("ApprovedToday"),
                        voidCount = readDashboardCount("VoidCount")
                    };
                }

                int count = rows == null || rows.Rows.Count == 0 || rows.Rows[0]["TotalCount"] == DBNull.Value
                    ? 0 : Convert.ToInt32(rows.Rows[0]["TotalCount"]);
                return new { success = true, totalCount = count };
            }

            var data = new List<Dictionary<string, object>>();
            var filters = new List<Dictionary<string, object>>();
            int totalCount = 0;
            foreach (DataRow row in rows.Rows)
            {
                if (row["TotalCount"] != DBNull.Value) totalCount = Convert.ToInt32(row["TotalCount"]);
                var item = new Dictionary<string, object>();
                foreach (DataColumn col in rows.Columns)
                {
                    if (col.ColumnName == "TotalCount" || col.ColumnName == "RowNumber" || col.ColumnName == "FilterRows") continue;
                    item[col.ColumnName] = row[col] == DBNull.Value ? null : row[col];
                }
                data.Add(item);
                if (filters.Count == 0)
                    filters = ParseUnifiedApprovalFilterRows(Convert.ToString(row["FilterRows"]));
            }
            return new { success = true, data = data, totalCount = totalCount, page = page, pageSize = pageSize, filters = filters };
        }

        [WebMethod]
        public static object GetInspectionApprovalQueue(string employeeId, string companyId, string locationId,
            string approvalTab, string dateFrom, string dateThru, string inspectionTypeCode,
            string inspectionTypeDetailCode, string templateId, string scheduleTime,
            string inspectionDateFrom, string inspectionDateThru, string sectionId)
        {
            return GetInspectionApprovalQueueInternal(employeeId, companyId, locationId, approvalTab, dateFrom, dateThru, inspectionTypeCode, inspectionTypeDetailCode, templateId, scheduleTime, false, false, inspectionDateFrom, inspectionDateThru, sectionId);
        }

        private static object GetInspectionApprovalQueueInternal(string employeeId, string companyId, string locationId,
            string approvalTab, string dateFrom, string dateThru, string inspectionTypeCode,
            string inspectionTypeDetailCode, string templateId, string scheduleTime, bool countOnly, bool dispatchOutbox,
            string inspectionDateFrom = "", string inspectionDateThru = "", string sectionId = "",
            bool authorizationValidated = false)
        {
            if (!authorizationValidated)
            {
                employeeId = GFC.CurrentEmployeeID();
                bool isAdministratorForRequest = IsInspectionAdministrator(employeeId);
                if (!isAdministratorForRequest) employeeId = GFC.RequireMenuEmployee("20022");
                GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            }
            bool isAdministrator = IsInspectionAdministrator(employeeId);
            if (dispatchOutbox)
            {
                try { DispatchInspectionEmailOutbox(10, employeeId, companyId); }
                catch (Exception dispatchError) { System.Diagnostics.Trace.TraceWarning("Inspection email outbox retry failed: {0}", dispatchError.Message); }
            }
            if (String.IsNullOrWhiteSpace(employeeId))
                throw new HttpException(403, "Supervisor identity is required.");

            approvalTab = String.Equals(approvalTab, "APPROVED", StringComparison.OrdinalIgnoreCase) ? "APPROVED" :
                (String.Equals(approvalTab, "BATCH_SUBMITTED", StringComparison.OrdinalIgnoreCase) ? "BATCH_SUBMITTED" :
                (String.Equals(approvalTab, "VOID", StringComparison.OrdinalIgnoreCase) ? "VOID" : "OUTSTANDING"));
            DateTime fromDate;
            DateTime thruDate;
            if (!DateTime.TryParseExact(dateFrom, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out fromDate))
                fromDate = DateTime.Today;
            if (!DateTime.TryParseExact(dateThru, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out thruDate))
                thruDate = fromDate;
            if (fromDate > thruDate)
                throw new HttpException(400, "Approved From tidak boleh melewati Approved Thru.");

            string fromWhere = @"
FROM dbo.PIP_T_Inspection I
LEFT JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
CROSS APPLY (SELECT
 CASE WHEN EXISTS
 (
   SELECT 1 FROM #EmployeeApprovalConfig C
   WHERE 1=1
     AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';SPV;'+I.SectionID
     
 ) THEN 1 ELSE 0 END IsSPV,
 CASE WHEN ISNULL(IT.InspectionMode,'STANDARD')='BATCH'
        AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'
        AND EXISTS
        (
          SELECT 1 FROM #EmployeeApprovalConfig C
          WHERE 1=1
            AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';'+(SELECT SR.ChiefRole FROM #ApprovalSectionRole SR WHERE SR.SectionID=I.SectionID)
            
        ) THEN 1 ELSE 0 END IsBatchChief
) R
CROSS APPLY (SELECT
 CASE WHEN ISNULL(I.ReasonVoid,'')<>'' AND
   (ISNULL(I.ApprovedDate,CONVERT(DATETIME,'19000101',112))>CONVERT(DATETIME,'19000101',112)
    OR EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='INSPECTION' AND H.EntityID=I.InspectionID AND H.StageCode='SPV' AND H.HasVoid=1 AND (H.HasVoidWithoutDate=1 OR H.LastResubmitDate IS NULL OR H.LastVoidDate>=H.LastResubmitDate))) THEN 1 ELSE 0 END VoidSPV,
 CASE WHEN ISNULL(I.ReasonVoid1,'')<>'' AND
   EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='INSPECTION' AND H.EntityID=I.InspectionID AND H.StageCode=(SELECT SR.ChiefRole FROM #ApprovalSectionRole SR WHERE SR.SectionID=I.SectionID) AND H.HasVoid=1 AND (H.HasVoidWithoutDate=1 OR H.LastResubmitDate IS NULL OR H.LastVoidDate>=H.LastResubmitDate)) THEN 1 ELSE 0 END VoidBatchChief
) V
WHERE I.CompanyID=@CompanyID AND I.LocationID=@LocationID AND ISNULL(I.IsActive,1)=1
 AND ISNULL(IT.InspectionMode,'STANDARD') IN ('STANDARD','BATCH')
 AND ISNULL(IT.ScheduleSelectionMode,'PARAM')<>'INSPECT'
 AND EXISTS
 (
   SELECT 1 FROM dbo.PIP_M_CheckListWOPM T
   WHERE T.IDTemplate=I.IDTemplate AND T.SectionID=I.SectionID
     AND ISNULL(T.TemplateType,'W')='I'
     AND (ISNULL(T.CompanyScope,'S')='A' OR (';'+ISNULL(T.CompanyLocationList,'')+';' LIKE '%;'+I.CompanyID+I.LocationID+';%'))
     AND (ISNULL(T.EmployeeList,'')='' OR (';'+ISNULL(T.EmployeeList,'')+';' LIKE '%;'+I.OwnerEmployeeID+';%'))
 )
 AND @ApprovalUserScopeValid=1
 AND
 (
   (@ApprovalTab='OUTSTANDING' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
      AND ISNULL(I.IsApproved,0)=0 AND (@IsAdministrator=1 OR R.IsSPV=1))
   OR
   (@ApprovalTab='APPROVED' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
      AND ISNULL(IT.InspectionMode,'STANDARD')='BATCH'
      AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'
      AND ISNULL(I.IsApproved,0)=1 AND ISNULL(I.IsApproved1,0)=0
      AND I.ApprovalBatchID IS NULL
      AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru)
      AND (@IsAdministrator=1 OR R.IsSPV=1))
   OR
   (@ApprovalTab='APPROVED' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
      AND ISNULL(IT.InspectionMode,'STANDARD')='BATCH'
      AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'
      AND ISNULL(I.IsApproved,0)=1 AND ISNULL(I.IsApproved1,0)=1
      AND I.Approved1Date>=@DateFrom AND I.Approved1Date<DATEADD(DAY,1,@DateThru)
      AND (@IsAdministrator=1 OR R.IsSPV=1 OR
           (R.IsBatchChief=1 AND EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='INSPECTION' AND H.EntityID=I.InspectionID AND H.StageCode=(SELECT SR.ChiefRole FROM #ApprovalSectionRole SR WHERE SR.SectionID=I.SectionID) AND H.HasApprovedInRange=1))))
   OR
   (@ApprovalTab='APPROVED' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
      AND NOT (ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM')
      AND ISNULL(I.IsApproved,0)=1
      AND (I.ApprovalBatchID IS NULL OR EXISTS
           (SELECT 1 FROM dbo.PIP_T_Inspection_ApprovalBatch B
            WHERE B.ApprovalBatchID=I.ApprovalBatchID AND B.BatchStatus='APPROVED'))
      AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru)
      AND (@IsAdministrator=1 OR R.IsSPV=1))
   OR
   (@ApprovalTab='BATCH_SUBMITTED' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
      AND ((ISNULL(IT.InspectionMode,'STANDARD')='STANDARD')
           OR (ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'))
      AND ISNULL(I.IsApproved,0)=1 AND I.BatchNo IS NOT NULL
      AND EXISTS (SELECT 1 FROM dbo.PIP_T_Inspection_ApprovalBatch B
                  WHERE B.BatchNo=I.BatchNo AND B.CompanyID=I.CompanyID AND B.LocationID=I.LocationID)
      AND (@IsAdministrator=1 OR R.IsSPV=1))
   OR
   (@ApprovalTab='VOID' AND I.Status='DRAFT' AND ISNULL(I.IsSubmitted,0)=0
      AND ISNULL(I.IsApproved,0)=0 AND ISNULL(I.IsApproved1,0)=0 AND ISNULL(I.IsApproved2,0)=0
      AND (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')
      AND
      (
        (@IsAdministrator=1 AND (V.VoidSPV=1 OR V.VoidBatchChief=1))
        OR (R.IsSPV=1 AND V.VoidSPV=1)
        OR (R.IsBatchChief=1 AND V.VoidBatchChief=1)
      ))
 )";


            SqlParameter[] filterOptionParameters = new SqlParameter[] {
                new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@IsAdministrator", isAdministrator ? 1 : 0),
                        new SqlParameter("@ApprovalTab", approvalTab),
                new SqlParameter("@CompanyID", companyId),
                new SqlParameter("@LocationID", locationId),
                new SqlParameter("@DateFrom", fromDate),
                new SqlParameter("@DateThru", thruDate),
                new SqlParameter("@SectionFilter", "")
            };

            using (var br = new WAL.BR.CF())
            {
                // Count requests must stay scalar. Previously countOnly still loaded every
                // inspection row (and also ran the filter query) seven times for tab badges.
                if (countOnly)
                {
                    DataTable countRows = br.EQueryP(GetInspectionApprovalOptimizationSql() + "SELECT COUNT(1) AS TotalCount " + fromWhere,
                        filterOptionParameters);
                    return countRows == null || countRows.Rows.Count == 0 || countRows.Rows[0]["TotalCount"] == DBNull.Value
                        ? 0 : Convert.ToInt32(countRows.Rows[0]["TotalCount"]);
                }

                DataTable rows = br.EQueryP(GetInspectionApprovalOptimizationSql() + @"
SET NOCOUNT ON;
SELECT I.InspectionID, I.ClientInspectionID, I.InspectionNo, I.CompanyID, I.LocationID, I.SectionID,
       I.InspectionTypeCode, I.InspectionTypeName, I.InspectionTypeDetailCode, I.InspectionTypeDetailName,
       I.TenantID, I.SuiteNo, I.IDTemplate, I.IDVersion, I.ScheduledTime, I.TemplateNo, I.TemplateName, I.TemplateVersion,
       I.InspectionDate, CONVERT(VARCHAR(23), I.StartDateTime, 126) AS StartDateTime, CONVERT(VARCHAR(23), I.EndDateTime, 126) AS EndDateTime, I.Summary, I.OwnerEmployeeID,
       CAST(NULL AS NVARCHAR(255)) AS TechnicianName, I.Status,
       I.IsSubmitted,I.SubmittedBy,CAST(NULL AS NVARCHAR(255)) AS SubmittedByName,I.SubmittedDate,
       I.IsApproved,I.ApprovedBy,CAST(NULL AS NVARCHAR(255)) AS ApprovedByName,I.ApprovedDate,I.ApprovalBatchID,
       I.IsApproved1,I.Approved1By,CAST(NULL AS NVARCHAR(255)) AS Approved1ByName,I.Approved1Date,
       I.IsApproved2,I.Approved2By,CAST(NULL AS NVARCHAR(255)) AS Approved2ByName,I.Approved2Date,
       I.ApprovalRemark,I.ReasonVoid,I.ReasonVoid1,
       I.FollowUp, I.FollowUpSection, I.FollowUpRemark, I.FollowUpWONo,
       ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD') AS InspectionMode,
       ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM') AS ScheduleSelectionMode,
       CASE
           WHEN ISNULL(NULLIF(IT.InspectionPointMode,''),'')<>'' THEN ISNULL(NULLIF(IT.InspectionPointMode,''),'')
           WHEN I.InspectionTypeCode='CP' AND I.InspectionTypeDetailCode='MCDP-CP-MT' THEN 'DYNAMIC'
           ELSE ISNULL(NULLIF(IT.InspectionPointMode,''),'')
       END AS InspectionPointMode,
        CASE WHEN I.Status='DRAFT' AND (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'') THEN 'VOID'
             WHEN ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM' AND ISNULL(I.IsApproved1,0)=1 THEN 'ACKNOWLEDGED'
             WHEN ISNULL(I.ApprovalBatchID,0)>0 THEN 'BATCHED'
             WHEN ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM' AND ISNULL(I.IsApproved,0)=1 THEN 'VERIFIED'
             WHEN ISNULL(I.IsApproved,0)=1 THEN 'SPV APPROVED'
             WHEN ISNULL(I.IsSubmitted,0)=1 THEN 'PENDING SPV' ELSE I.Status END AS WorkflowStatus
INTO #InspectionApprovalQueue
" + fromWhere + @"
  AND (@InspectionTypeCode='' OR I.InspectionTypeCode=@InspectionTypeCode)
  AND (@InspectionTypeDetailCode='' OR I.InspectionTypeDetailCode=@InspectionTypeDetailCode)
  AND (@TemplateId IS NULL OR I.IDTemplate=@TemplateId)
  AND (@ScheduleTime='' OR I.ScheduledTime=@ScheduleTime)
  AND (@InspectionDateFrom IS NULL OR I.InspectionDate>=@InspectionDateFrom)
  AND (@InspectionDateThru IS NULL OR I.InspectionDate<DATEADD(DAY,1,@InspectionDateThru))
  AND (@SectionFilter='' OR I.SectionID=@SectionFilter)
UPDATE Q SET Q.TechnicianName=E.Name FROM #InspectionApprovalQueue Q INNER JOIN dbo.M_HRD_Employee E ON E.EmployeeID=Q.OwnerEmployeeID;
UPDATE Q SET Q.SubmittedByName=E.Name FROM #InspectionApprovalQueue Q INNER JOIN dbo.M_HRD_Employee E ON E.EmployeeID=Q.SubmittedBy;
UPDATE Q SET Q.ApprovedByName=ISNULL(NULLIF(LTRIM(RTRIM(E.Name)),''),Q.ApprovedBy)
FROM #InspectionApprovalQueue Q LEFT JOIN dbo.M_HRD_Employee E ON LTRIM(RTRIM(E.EmployeeID))=LTRIM(RTRIM(Q.ApprovedBy));
UPDATE Q SET Q.Approved1ByName=ISNULL(NULLIF(LTRIM(RTRIM(E.Name)),''),Q.Approved1By)
FROM #InspectionApprovalQueue Q LEFT JOIN dbo.M_HRD_Employee E ON LTRIM(RTRIM(E.EmployeeID))=LTRIM(RTRIM(Q.Approved1By));
UPDATE Q SET Q.Approved2ByName=ISNULL(NULLIF(LTRIM(RTRIM(E.Name)),''),Q.Approved2By)
FROM #InspectionApprovalQueue Q LEFT JOIN dbo.M_HRD_Employee E ON LTRIM(RTRIM(E.EmployeeID))=LTRIM(RTRIM(Q.Approved2By));
SELECT * FROM #InspectionApprovalQueue ORDER BY InspectionDate DESC, InspectionID DESC;
DROP TABLE #InspectionApprovalQueue",
                    new SqlParameter[] {
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@IsAdministrator", isAdministrator ? 1 : 0),
                        new SqlParameter("@ApprovalTab", approvalTab),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId),
                        new SqlParameter("@DateFrom", fromDate),
                        new SqlParameter("@DateThru", thruDate),
                        new SqlParameter("@InspectionTypeCode", inspectionTypeCode ?? ""),
                        new SqlParameter("@InspectionTypeDetailCode", inspectionTypeDetailCode ?? ""),
                        CreateInspectionTemplateIdParameter(templateId),
                        new SqlParameter("@ScheduleTime", scheduleTime ?? ""),
                        new SqlParameter("@InspectionDateFrom", inspectionDateFrom ?? ""),
                        new SqlParameter("@InspectionDateThru", inspectionDateThru ?? ""),
                        new SqlParameter("@SectionFilter", sectionId ?? "")
                    });
                var result = new List<Dictionary<string, object>>();
                var filters = new List<Dictionary<string, object>>();
                var filterKeys = new HashSet<string>(StringComparer.Ordinal);
                foreach (DataRow row in rows.Rows)
                {
                    var item = new Dictionary<string, object>();
                    foreach (DataColumn col in rows.Columns)
                        item[col.ColumnName] = row[col] == DBNull.Value ? null : row[col];
                    result.Add(item);

                    // Filter choices are projected from the queue result itself; a second
                    // near-identical SQL scan used to run only to populate the four dropdowns.
                    string filterKey = String.Join("\u001f", new string[] {
                        Convert.ToString(item["InspectionTypeCode"]),
                        Convert.ToString(item["InspectionTypeDetailCode"]),
                        Convert.ToString(item["IDTemplate"]),
                        Convert.ToString(item["ScheduledTime"])
                    });
                    if (filterKeys.Add(filterKey))
                    {
                        filters.Add(new Dictionary<string, object>
                        {
                            { "InspectionTypeCode", item["InspectionTypeCode"] },
                            { "InspectionTypeName", item["InspectionTypeName"] },
                            { "InspectionTypeDetailCode", item["InspectionTypeDetailCode"] },
                            { "InspectionTypeDetailName", item["InspectionTypeDetailName"] },
                            { "IDTemplate", item["IDTemplate"] },
                            { "TemplateNo", item["TemplateNo"] },
                            { "ScheduledTime", item["ScheduledTime"] }
                        });
                    }
                }
                return new { success = true, data = result, filters = filters };
            }
        }

        [WebMethod]
        public static object GetInspectionDashboardSummary(string employeeId, string companyId, string locationId, string today = "")
        {
            // The unified queue has a dedicated count-only DASHBOARD mode. It
            // returns Pending / Approved Today / Void from one SQL execution,
            // avoiding three separate queue scans on every dashboard refresh.
            DateTime dashboardToday;
            if (!DateTime.TryParseExact(today, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out dashboardToday))
                dashboardToday = DateTime.Today;
            string dashboardDate = dashboardToday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            // PendingApproval in DASHBOARD mode uses the same active-stage rules
            // as the OUTSTANDING queue; both paths share authorization and scope.
            return GetInspectionApprovalQueueUnified(
                employeeId, companyId, locationId, "DASHBOARD",
                dashboardDate, dashboardDate,
                "", "", "", "", "", "", "", "",
                1, 0, "InspectionDate", "DESC", "",
                "", "", "", "");
        }

        [WebMethod]
        public static object GetReturnedInspectionPhotos(string clientInspectionId, string employeeId, string companyId, string locationId)
        {
            employeeId = GFC.RequireMenuEmployee("20021");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            if (String.IsNullOrWhiteSpace(clientInspectionId) || String.IsNullOrWhiteSpace(employeeId))
                throw new HttpException(400, "Inspection and technician identity are required.");
            using (var br = new WAL.BR.CF())
            {
                DataTable rows = br.EQueryP(@"
SELECT P.PhotoType, P.FileName, P.FileType, P.SeqNo, TP.ClientPointID,
       I.InspectionID, I.InspectionNo, I.CompanyID, I.LocationID, I.InspectionDate
FROM dbo.PIP_T_InspectionPhoto P
JOIN dbo.PIP_T_Inspection I ON I.InspectionID=P.InspectionID
LEFT JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
LEFT JOIN dbo.PIP_T_InspectionPoint TP ON TP.InspectionID=P.InspectionID AND TP.SeqNo=P.InspectionPointSeqNo
WHERE I.ClientInspectionID=@ClientInspectionID
  AND I.OwnerEmployeeID=@EmployeeID AND I.CompanyID=@CompanyID AND I.LocationID=@LocationID
  AND I.Status='DRAFT' AND I.IsApproved=0
  AND EXISTS (
      SELECT 1 FROM dbo.SysWebUser SU

WHERE SU.EmployeeID=@EmployeeID AND SU.IsActive=1 AND EXISTS (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo', @EmployeeID, '') AM WHERE AM.MenuID='20021')
        AND
        (
            EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(@LegacySectionList,';') L
                    WHERE L.val=I.SectionID)
            OR
            (
                ISNULL(NULLIF(I.InspectionMode,''),ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD'))='STANDARD'
                AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(@SectionList,';') S WHERE S.val=I.SectionID)
                AND EXISTS (SELECT 1 FROM dbo.M_HRD_Employee HE
                            WHERE HE.EmployeeID=@EmployeeID AND ISNULL(HE.TerminationDate,'')=''
                              AND (HE.SectionID=I.SectionID OR EXISTS (SELECT 1 FROM dbo.PIP_M_Section PS WHERE PS.SectionID=I.SectionID AND LTRIM(RTRIM(ISNULL(PS.ProfitCenterNo,'')))=LTRIM(RTRIM(ISNULL(HE.ProfitCenterNo,'')))))
                              AND EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM HT
                                          WHERE HT.IDTemplate=I.IDTemplate AND HT.SectionID=I.SectionID
                                            AND (ISNULL(HT.CompanyScope,'S')='A' OR HE.CompanyID=I.CompanyID))
                           )
            )
        )
        AND (
            EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
                    WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                      AND C.CompanyID=I.CompanyID AND C.LocationID=I.LocationID)
            OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip', SU.EmployeeID, '') L
                       WHERE L.CompanyID=I.CompanyID AND L.LocationID=I.LocationID)
        )
  )
ORDER BY P.SeqNo",
                    new SqlParameter[] {
                        new SqlParameter("@ClientInspectionID", clientInspectionId),
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@SectionList", GetInspectionEmployeeSectionList(employeeId)),
                         new SqlParameter("@LegacySectionList", GFC.GetEmployeeSection(employeeId)),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
                var photos = new List<Dictionary<string, object>>();
                foreach (DataRow row in rows.Rows)
                {
                    string fileName = row["FileName"] == DBNull.Value ? "" : row["FileName"].ToString();
                    string fileType = row["FileType"] == DBNull.Value ? "" : row["FileType"].ToString();
                    DateTime photoDate = Convert.ToDateTime(row["InspectionDate"]);
                    string dataUrl = GetInspectionPhotoDataUrl(row["CompanyID"].ToString(), row["LocationID"].ToString(), photoDate, row["InspectionNo"].ToString(), fileName, fileType);
                    if (String.IsNullOrEmpty(dataUrl)) continue;
                    photos.Add(new Dictionary<string, object> {
                        { "Type", row["PhotoType"] == DBNull.Value ? "" : row["PhotoType"].ToString() },
                        { "FileName", fileName + "." + fileType },
                        { "SeqNo", row["SeqNo"] == DBNull.Value ? 0 : Convert.ToInt32(row["SeqNo"]) },
                        { "PointID", GF.GetString(row["ClientPointID"]) },
                        { "Data", dataUrl }
                    });
                }
                return new { success = true, data = photos };
            }
        }

        [WebMethod]
        public static object GetLightningInspectionApprovalQueue(string employeeId, string companyId, string locationId,
            string approvalTab, string dateFrom, string dateThru, string inspectionTypeCode,
            string inspectionTypeDetailCode, string templateId, string scheduleTime,
            string inspectionDateFrom, string inspectionDateThru, string sectionId)
        {
            return GetLightningInspectionApprovalQueueInternal(employeeId, companyId, locationId, approvalTab, dateFrom, dateThru, inspectionTypeCode, inspectionTypeDetailCode, templateId, scheduleTime, false, false, inspectionDateFrom, inspectionDateThru, sectionId);
        }

        private static object GetLightningInspectionApprovalQueueInternal(string employeeId, string companyId, string locationId,
            string approvalTab, string dateFrom, string dateThru, string inspectionTypeCode,
            string inspectionTypeDetailCode, string templateId, string scheduleTime, bool countOnly, bool dispatchOutbox,
            string inspectionDateFrom = "", string inspectionDateThru = "", string sectionId = "",
            bool authorizationValidated = false)
        {
            if (!authorizationValidated)
            {
                employeeId = GFC.CurrentEmployeeID();
                bool isAdministratorForRequest = IsInspectionAdministrator(employeeId);
                if (!isAdministratorForRequest) employeeId = GFC.RequireMenuEmployee("20022");
                GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            }
            bool isAdministrator = IsInspectionAdministrator(employeeId);
            if (dispatchOutbox)
            {
                try { DispatchInspectionEmailOutbox(10, employeeId, companyId); }
                catch (Exception dispatchError) { System.Diagnostics.Trace.TraceWarning("Inspection email outbox retry failed: {0}", dispatchError.Message); }
            }
            if (String.IsNullOrWhiteSpace(employeeId))
                throw new HttpException(403, "Chief Engineering / Chief Security identity is required.");

            approvalTab = String.Equals(approvalTab, "APPROVED", StringComparison.OrdinalIgnoreCase) ? "APPROVED" :
                (String.Equals(approvalTab, "VOID", StringComparison.OrdinalIgnoreCase) ? "VOID" : "OUTSTANDING");
            DateTime fromDate, thruDate;
            if (!DateTime.TryParseExact(dateFrom, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out fromDate))
                fromDate = DateTime.Today;
            if (!DateTime.TryParseExact(dateThru, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out thruDate))
                thruDate = fromDate;
            if (fromDate > thruDate) throw new HttpException(400, "Approved From tidak boleh melewati Approved Thru.");

            using (var br = new WAL.BR.CF())
            {
                Func<bool, SqlParameter[]> createParameters = includeScheduleTime => new SqlParameter[] {
                    new SqlParameter("@EmployeeID", employeeId),
                    new SqlParameter("@IsAdministrator", isAdministrator ? 1 : 0),
                    new SqlParameter("@CompanyID", companyId),
                    new SqlParameter("@LocationID", locationId),
                    new SqlParameter("@ApprovalTab", approvalTab),
                    new SqlParameter("@DateFrom", fromDate),
                    new SqlParameter("@DateThru", thruDate),
                    new SqlParameter("@InspectionTypeCode", inspectionTypeCode ?? ""),
                    new SqlParameter("@InspectionTypeDetailCode", inspectionTypeDetailCode ?? ""),
                    CreateInspectionTemplateIdParameter(templateId),
                    new SqlParameter("@ScheduleTime", includeScheduleTime ? (scheduleTime ?? "") : ""),
                    new SqlParameter("@InspectionDateFrom", inspectionDateFrom ?? ""),
                    new SqlParameter("@InspectionDateThru", inspectionDateThru ?? ""),
                    new SqlParameter("@SectionFilter", sectionId ?? "")
                };
                const string scope = @"
FROM dbo.PIP_T_Inspection I
LEFT JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
CROSS APPLY (SELECT
 CASE WHEN EXISTS(SELECT 1 FROM #EmployeeApprovalConfig C WHERE 1=1 AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';SPV;'+I.SectionID ) THEN 1 ELSE 0 END IsSPV,
 CASE WHEN EXISTS(SELECT 1 FROM #EmployeeApprovalConfig C WHERE 1=1 AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';CHIEF_ENG' ) THEN 1 ELSE 0 END IsCE,
 CASE WHEN EXISTS(SELECT 1 FROM #EmployeeApprovalConfig C WHERE 1=1 AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';CHIEF_SEC' ) THEN 1 ELSE 0 END IsCS
) R
CROSS APPLY (SELECT
 CASE WHEN ISNULL(I.ReasonVoid,'')<>'' AND (ISNULL(I.ApprovedDate,CONVERT(DATETIME,'19000101',112))>CONVERT(DATETIME,'19000101',112) OR EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='SPV' AND H.HasVoid=1 AND (H.HasVoidWithoutDate=1 OR H.LastResubmitDate IS NULL OR H.LastVoidDate>=H.LastResubmitDate))) THEN 1 ELSE 0 END VoidSPV,
 CASE WHEN ISNULL(I.ReasonVoid1,'')<>'' AND (ISNULL(I.Approved1Date,CONVERT(DATETIME,'19000101',112))>CONVERT(DATETIME,'19000101',112) OR EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='CHIEF_SEC' AND H.HasVoid=1 AND (H.HasVoidWithoutDate=1 OR H.LastResubmitDate IS NULL OR H.LastVoidDate>=H.LastResubmitDate))) THEN 1 ELSE 0 END VoidCE,
 CASE WHEN ISNULL(I.ReasonVoid2,'')<>'' AND (ISNULL(I.Approved2Date,CONVERT(DATETIME,'19000101',112))>CONVERT(DATETIME,'19000101',112) OR EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='CHIEF_ENG' AND H.HasVoid=1 AND (H.HasVoidWithoutDate=1 OR H.LastResubmitDate IS NULL OR H.LastVoidDate>=H.LastResubmitDate))) THEN 1 ELSE 0 END VoidCS
) V
WHERE ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
 AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='INSPECT'
 AND I.InspectionMode='BATCH'
 AND I.CompanyID=@CompanyID AND I.LocationID=@LocationID AND ISNULL(I.IsActive,1)=1
 AND @ApprovalUserScopeValid=1
 AND (
  (@ApprovalTab='OUTSTANDING' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1 AND (
    (@IsAdministrator=1 AND ISNULL(I.IsApproved2,0)=0)
    OR (R.IsSPV=1 AND ISNULL(I.IsApproved,0)=0)
    OR (R.IsCS=1 AND ISNULL(I.IsApproved,0)=1 AND ISNULL(I.IsApproved1,0)=0)
    OR (R.IsCE=1 AND ISNULL(I.IsApproved1,0)=1 AND ISNULL(I.IsApproved2,0)=0)
  ))
  OR
  (@ApprovalTab='APPROVED' AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1 AND (
    (@IsAdministrator=1 AND (
      (ISNULL(I.IsApproved,0)=1 AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru))
      OR (ISNULL(I.IsApproved1,0)=1 AND I.Approved1Date>=@DateFrom AND I.Approved1Date<DATEADD(DAY,1,@DateThru)
       AND EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='CHIEF_SEC' AND H.HasApprovedInRange=1))
      OR (ISNULL(I.IsApproved2,0)=1 AND I.Approved2Date>=@DateFrom AND I.Approved2Date<DATEADD(DAY,1,@DateThru)
       AND EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='CHIEF_ENG' AND H.HasApprovedInRange=1))
    ))
    OR (R.IsSPV=1 AND ISNULL(I.IsApproved,0)=1 AND I.ApprovedDate>=@DateFrom AND I.ApprovedDate<DATEADD(DAY,1,@DateThru))
    OR (R.IsCS=1 AND ISNULL(I.IsApproved1,0)=1 AND I.Approved1Date>=@DateFrom AND I.Approved1Date<DATEADD(DAY,1,@DateThru)
      AND EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='CHIEF_SEC' AND H.HasApprovedInRange=1))
    OR (R.IsCE=1 AND ISNULL(I.IsApproved2,0)=1 AND I.Approved2Date>=@DateFrom AND I.Approved2Date<DATEADD(DAY,1,@DateThru)
      AND EXISTS (SELECT 1 FROM #ApprovalHistorySummary H WHERE H.EntityType='LIGHTNING' AND H.EntityID=I.InspectionID AND H.StageCode='CHIEF_ENG' AND H.HasApprovedInRange=1))
  ))
  OR
  (@ApprovalTab='VOID' AND I.Status='DRAFT' AND ISNULL(I.IsSubmitted,0)=0 AND ISNULL(I.IsApproved,0)=0 AND ISNULL(I.IsApproved1,0)=0 AND ISNULL(I.IsApproved2,0)=0
    AND (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')
    AND ((@IsAdministrator=1 AND (V.VoidSPV=1 OR V.VoidCE=1 OR V.VoidCS=1))
      OR (R.IsSPV=1 AND V.VoidSPV=1)
      OR (R.IsCS=1 AND V.VoidCE=1)
      OR (R.IsCE=1 AND V.VoidCS=1))
  ))
 AND EXISTS(SELECT 1 FROM dbo.PIP_M_CheckListWOPM T WHERE T.IDTemplate=I.IDTemplate AND T.SectionID=I.SectionID AND ISNULL(T.TemplateType,'W')='I' AND (ISNULL(T.CompanyScope,'S')='A' OR (';'+ISNULL(T.CompanyLocationList,'')+';' LIKE '%;'+I.CompanyID+I.LocationID+';%')) AND (ISNULL(T.EmployeeList,'')='' OR (';'+ISNULL(T.EmployeeList,'')+';' LIKE '%;'+I.OwnerEmployeeID+';%')))
 AND (@InspectionTypeCode='' OR I.InspectionTypeCode=@InspectionTypeCode)
 AND (@InspectionTypeDetailCode='' OR I.InspectionTypeDetailCode=@InspectionTypeDetailCode)
 AND (@TemplateId IS NULL OR I.IDTemplate=@TemplateId)
 AND (@ScheduleTime='' OR I.ScheduledTime=@ScheduleTime)
 AND (@InspectionDateFrom IS NULL OR I.InspectionDate>=@InspectionDateFrom)
 AND (@InspectionDateThru IS NULL OR I.InspectionDate<DATEADD(DAY,1,@InspectionDateThru))
 AND (@SectionFilter='' OR I.SectionID=@SectionFilter)";

                if (countOnly)
                {
                    DataTable countRows = br.EQueryP(GetInspectionApprovalOptimizationSql() + "SELECT COUNT(1) AS TotalCount " + scope, createParameters(false));
                    return countRows == null || countRows.Rows.Count == 0 || countRows.Rows[0]["TotalCount"] == DBNull.Value
                        ? 0 : Convert.ToInt32(countRows.Rows[0]["TotalCount"]);
                }

                DataTable rows = br.EQueryP(GetInspectionApprovalOptimizationSql() + @"
SET NOCOUNT ON;
SELECT I.InspectionID,I.ClientInspectionID,I.InspectionNo,I.CompanyID,I.LocationID,I.TenantID,I.SuiteNo,I.SectionID,
       I.InspectionTypeCode,I.InspectionTypeName,I.InspectionTypeDetailCode,I.InspectionTypeDetailName,
       I.IDTemplate,I.IDVersion,I.ScheduledTime,I.TemplateNo,I.TemplateName,I.TemplateVersion,
       I.InspectionDate,CONVERT(VARCHAR(23),I.StartDateTime,126) StartDateTime,
       CONVERT(VARCHAR(23),I.EndDateTime,126) EndDateTime,I.Summary,I.OwnerEmployeeID,
       CAST(NULL AS NVARCHAR(255)) TechnicianName,I.Status,
       I.IsSubmitted,I.SubmittedBy,CAST(NULL AS NVARCHAR(255)) SubmittedByName,I.SubmittedDate,
       I.IsApproved,I.ApprovedBy,CAST(NULL AS NVARCHAR(255)) ApprovedByName,I.ApprovedDate,
       I.IsApproved1,I.Approved1By,CAST(NULL AS NVARCHAR(255)) Approved1ByName,I.Approved1Date,
       I.IsApproved2,I.Approved2By,CAST(NULL AS NVARCHAR(255)) Approved2ByName,I.Approved2Date,I.ApprovalRemark,I.ReasonVoid,I.ReasonVoid1,I.ReasonVoid2,
       I.FollowUp,I.FollowUpSection,I.FollowUpRemark,I.FollowUpWONo,
       'BATCH' InspectionMode,ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM') ScheduleSelectionMode,
       CASE WHEN I.Status='DRAFT' AND (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'') THEN 'VOID'
            WHEN I.IsApproved2=1 THEN 'ACKNOWLEDGE 2'
            WHEN I.IsApproved1=1 THEN 'ACKNOWLEDGE 1' WHEN I.IsApproved=1 THEN 'VERIFIED' ELSE 'CHECKED' END WorkflowStatus,
       CASE WHEN I.IsApproved=0 THEN 'SPV' WHEN I.IsApproved1=0 THEN 'CHIEF_SEC' WHEN I.IsApproved2=0 THEN 'CHIEF_ENG' ELSE 'COMPLETED' END CurrentStageCode
INTO #LightningApprovalQueue
" + scope + @"
UPDATE Q SET Q.TechnicianName=E.Name FROM #LightningApprovalQueue Q INNER JOIN dbo.M_HRD_Employee E ON E.EmployeeID=Q.OwnerEmployeeID;
UPDATE Q SET Q.SubmittedByName=E.Name FROM #LightningApprovalQueue Q INNER JOIN dbo.M_HRD_Employee E ON E.EmployeeID=Q.SubmittedBy;
UPDATE Q SET Q.ApprovedByName=ISNULL(NULLIF(LTRIM(RTRIM(E.Name)),''),Q.ApprovedBy)
FROM #LightningApprovalQueue Q LEFT JOIN dbo.M_HRD_Employee E ON LTRIM(RTRIM(E.EmployeeID))=LTRIM(RTRIM(Q.ApprovedBy));
UPDATE Q SET Q.Approved1ByName=ISNULL(NULLIF(LTRIM(RTRIM(E.Name)),''),Q.Approved1By)
FROM #LightningApprovalQueue Q LEFT JOIN dbo.M_HRD_Employee E ON LTRIM(RTRIM(E.EmployeeID))=LTRIM(RTRIM(Q.Approved1By));
UPDATE Q SET Q.Approved2ByName=ISNULL(NULLIF(LTRIM(RTRIM(E.Name)),''),Q.Approved2By)
FROM #LightningApprovalQueue Q LEFT JOIN dbo.M_HRD_Employee E ON LTRIM(RTRIM(E.EmployeeID))=LTRIM(RTRIM(Q.Approved2By));
SELECT * FROM #LightningApprovalQueue ORDER BY InspectionDate DESC, InspectionID DESC;
DROP TABLE #LightningApprovalQueue", createParameters(true));
                var data = new List<Dictionary<string, object>>();
                var filters = new List<Dictionary<string, object>>();
                var filterKeys = new HashSet<string>(StringComparer.Ordinal);
                foreach (DataRow row in rows.Rows)
                {
                    var item = new Dictionary<string, object>();
                    foreach (DataColumn col in rows.Columns) item[col.ColumnName] = row[col] == DBNull.Value ? null : row[col];
                    data.Add(item);

                    string filterKey = String.Join("\u001f", new string[] {
                        Convert.ToString(item["InspectionTypeCode"]),
                        Convert.ToString(item["InspectionTypeDetailCode"]),
                        Convert.ToString(item["IDTemplate"]),
                        Convert.ToString(item["ScheduledTime"])
                    });
                    if (filterKeys.Add(filterKey))
                    {
                        filters.Add(new Dictionary<string, object>
                        {
                            { "InspectionTypeCode", item["InspectionTypeCode"] },
                            { "InspectionTypeName", item["InspectionTypeName"] },
                            { "InspectionTypeDetailCode", item["InspectionTypeDetailCode"] },
                            { "InspectionTypeDetailName", item["InspectionTypeDetailName"] },
                            { "IDTemplate", item["IDTemplate"] },
                            { "TemplateNo", item["TemplateNo"] },
                            { "ScheduledTime", item["ScheduledTime"] }
                        });
                    }
                }
                return new { data = data, filters = filters };
            }
        }

        [WebMethod]
        public static object GetInspectionApprovalTabCount(
            string employeeId, string companyId, string locationId, string approvalTab,
            string dateFrom = "", string dateThru = "", string profitCenterNo = "",
            string inspectionTypeCode = "", string inspectionTypeDetailCode = "", string templateId = "",
            string scheduleTime = "", string inspectionDateFrom = "", string inspectionDateThru = "",
            string sectionId = "", string batchStatus = "",
            string submittedDateFrom = "", string submittedDateThru = "",
            string voidDateFrom = "", string voidDateThru = "")
        {
            string tab = (approvalTab ?? "").Trim().ToUpperInvariant();
            if (tab != "OUTSTANDING" && tab != "APPROVED" &&
                tab != "BATCH_SUBMITTED" && tab != "VOID")
                throw new HttpException(400, "Invalid inspection approval tab.");

            // Execute exactly one tab count on this ASP.NET request thread.
            // Do not fan out Task.Factory workers here: the queue authorization
            // depends on the current ASP.NET login/session context.
            bool usesStandardFilters = tab == "OUTSTANDING" || tab == "APPROVED";
            bool usesInspectionDate = tab == "OUTSTANDING" || tab == "APPROVED" || tab == "VOID";
            object queue = GetInspectionApprovalQueueUnified(
                employeeId, companyId, locationId, tab,
                tab == "APPROVED" ? dateFrom : "",
                tab == "APPROVED" ? dateThru : "",
                usesStandardFilters ? (inspectionTypeCode ?? "") : "",
                usesStandardFilters ? (inspectionTypeDetailCode ?? "") : "",
                usesStandardFilters ? (templateId ?? "") : "",
                usesStandardFilters ? (scheduleTime ?? "") : "",
                usesInspectionDate ? (inspectionDateFrom ?? "") : "",
                usesInspectionDate ? (inspectionDateThru ?? "") : "",
                sectionId ?? "",
                tab == "APPROVED" ? (batchStatus ?? "") : "",
                1, 0, "InspectionDate", "DESC", profitCenterNo ?? "",
                tab == "BATCH_SUBMITTED" ? (submittedDateFrom ?? "") : "",
                tab == "BATCH_SUBMITTED" ? (submittedDateThru ?? "") : "",
                tab == "VOID" ? (voidDateFrom ?? "") : "",
                tab == "VOID" ? (voidDateThru ?? "") : "");

            System.Reflection.PropertyInfo countProperty = queue == null
                ? null : queue.GetType().GetProperty("totalCount");
            int count = countProperty == null
                ? 0 : Convert.ToInt32(countProperty.GetValue(queue, null));
            return new { success = true, tab = tab, count = count };
        }

        [WebMethod]
        public static object ProcessLightningInspectionApproval(long inspectionId, string action, string employeeId,
            string companyId, string locationId, string remark, string approvalToken)
        {
            RequireSameOriginPost();
            if (!IsInspectionSyncUploadEnabled())
                return InspectionSyncMaintenanceResponse();
            employeeId = GFC.CurrentEmployeeID();
            bool isAdministrator = IsInspectionAdministrator(employeeId);
            if (!isAdministrator) employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            if (String.IsNullOrWhiteSpace(employeeId))
                throw new HttpException(403, "Approver identity is required.");
            if (!String.Equals(action, "APPROVE", StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(action, "VOID", StringComparison.OrdinalIgnoreCase))
                throw new HttpException(400, "Invalid Lightning approval action.");
            if (String.Equals(action, "VOID", StringComparison.OrdinalIgnoreCase) && String.IsNullOrWhiteSpace(remark))
                throw new HttpException(400, "Reason for void is required.");

            Guid parsedApprovalToken;
            if (!String.IsNullOrWhiteSpace(approvalToken) && !Guid.TryParse(approvalToken, out parsedApprovalToken))
                throw new HttpException(400, "Invalid approval email token.");

            string appRoot = (HttpContext.Current.Request.ApplicationPath ?? "").TrimEnd('/');
            string origin = HttpContext.Current.Request.Url.GetLeftPart(UriPartial.Authority);
            string approvalUrl = origin + appRoot + "/Secure/inspection.aspx?type=approval";
            string correctionUrl = origin + appRoot + "/Secure/inspection.aspx?type=entry&inspectionId=" +
                inspectionId.ToString(CultureInfo.InvariantCulture);

            using (var br = new WAL.BR.CF())
            {
                DataTable saved = br.EQueryP("spUTL_PIP_T_Inspection_Lightning_Approval", new SqlParameter[] {
                    new SqlParameter("@p_InspectionID", inspectionId),
                    new SqlParameter("@p_ActorEmployeeID", employeeId),
                    new SqlParameter("@p_Action", action.ToUpperInvariant()),
                    new SqlParameter("@p_Remark", String.IsNullOrWhiteSpace(remark) ? "" : remark),
                    new SqlParameter("@p_ApprovalUrl", approvalUrl),
                    new SqlParameter("@p_CorrectionUrl", correctionUrl),
                    new SqlParameter("@p_ApprovalToken", String.IsNullOrWhiteSpace(approvalToken) ? (object)DBNull.Value : new Guid(approvalToken))
                }, true, true);
                object emailDispatch;
                try { emailDispatch = DispatchInspectionEmailOutbox(20, employeeId, companyId); }
                catch (Exception emailError) { emailDispatch = new { configured = false, error = emailError.Message }; }
                return new
                {
                    success = true,
                    action = action.ToUpperInvariant(),
                    inspectionId = inspectionId,
                    workflowStatus = saved != null && saved.Rows.Count > 0 ? Convert.ToString(saved.Rows[0]["WorkflowStatus"]) : "",
                    currentStageCode = saved != null && saved.Rows.Count > 0 ? Convert.ToString(saved.Rows[0]["CurrentStageCode"]) : "",
                    emailDispatch = emailDispatch
                };
            }
        }

        private static object BuildInspectionRepeatConfig(DataRow row)
        {
            if (row == null) return null;
            return new Dictionary<string, object>
            {
                { "repeatMode", GF.GetString(row["RepeatMode"]) },
                { "columnCount", Convert.ToInt32(row["ColumnCount"]) },
                { "objectLabel", GF.GetString(row["ObjectLabel"]) },
                { "countMode", GF.GetString(row["CountMode"]) },
                { "fixedCount", row["FixedCount"] == DBNull.Value ? (int?)null : Convert.ToInt32(row["FixedCount"]) },
                { "minCount", row["MinCount"] == DBNull.Value ? (int?)null : Convert.ToInt32(row["MinCount"]) },
                { "maxCount", row["MaxCount"] == DBNull.Value ? (int?)null : Convert.ToInt32(row["MaxCount"]) },
                { "isCalculateVarMtd", row.Table.Columns.Contains("IsCalculateVarMtd") && row["IsCalculateVarMtd"] != DBNull.Value && Convert.ToBoolean(row["IsCalculateVarMtd"]) },
                { "varianceFactor", row.Table.Columns.Contains("VarianceFactor") && row["VarianceFactor"] != DBNull.Value ? Convert.ToDecimal(row["VarianceFactor"], CultureInfo.InvariantCulture) : 1m },
                { "varianceFactorLabel", row.Table.Columns.Contains("VarianceFactorLabel") ? GF.GetString(row["VarianceFactorLabel"]) : "" }
            };
        }

        private static List<Dictionary<string, object>> BuildInspectionRepeatFields(DataTable fields, int idItem)
        {
            if (fields == null) return new List<Dictionary<string, object>>();
            return fields.AsEnumerable()
                .Where(row => Convert.ToInt32(row["IDItem"]) == idItem)
                .OrderBy(row => Convert.ToInt32(row["DisplayOrder"]))
                .Select(row => new Dictionary<string, object>
                {
                    { "idRepeat", Convert.ToInt32(row["IDRepeat"]) },
                    { "fieldLabel", GF.GetString(row["FieldLabel"]) },
                    { "fieldType", GF.GetString(row["FieldType"]) },
                    { "optionList", String.IsNullOrWhiteSpace(GF.GetString(row["OptionList"])) ? new string[0] : GF.GetString(row["OptionList"]).Split(';') },
                    { "unit", GF.GetString(row["Unit"]) },
                    { "min", row["MinValue"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(row["MinValue"]) },
                    { "max", row["MaxValue"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(row["MaxValue"]) },
                    { "minInclusive", row["MinInclusive"] == DBNull.Value || Convert.ToBoolean(row["MinInclusive"]) },
                    { "maxInclusive", row["MaxInclusive"] == DBNull.Value || Convert.ToBoolean(row["MaxInclusive"]) },
                    { "isRequired", Convert.ToBoolean(row["IsRequired"]) },
                    { "groupName", GF.GetString(row["GroupName"]) },
                    { "displayOrder", Convert.ToInt32(row["DisplayOrder"]) }
                }).ToList();
        }

        [WebMethod]
        public static object GetInspectionApprovalDetail(long inspectionId, string employeeId)
        {
            employeeId = GFC.CurrentEmployeeID();
            if (!IsInspectionAdministrator(employeeId))
                employeeId = GFC.RequireMenuEmployee("20022");
            if (String.IsNullOrWhiteSpace(employeeId))
                throw new HttpException(403, "Supervisor identity is required.");
            return GetInspectionDetail(inspectionId, employeeId, false);
        }

        [WebMethod]
        public static object GetTechnicianSubmittedInspectionDetail(long inspectionId, string employeeId)
        {
            employeeId = GFC.RequireMenuEmployee("20021");
            if (String.IsNullOrWhiteSpace(employeeId))
                throw new HttpException(403, "Technician identity is required.");
            return GetInspectionDetail(inspectionId, employeeId, true);
        }

        private static object GetInspectionDetail(long inspectionId, string employeeId, bool technicianView)
        {
            // The SA account is explicitly allowed to browse all technicians' submitted
            // inspections by GetInspectionEntryList. Preserve that same rule when opening
            // a server-only submission; all company/location and template checks remain.
            bool isSaTechnicianView = technicianView &&
                String.Equals(employeeId, "sa", StringComparison.OrdinalIgnoreCase);
            using (var br = new WAL.BR.CF())
            {
                DataTable header = br.EQueryP(@"
SELECT I.InspectionID, I.InspectionNo, I.CompanyID, I.LocationID, I.SectionID,
       ISNULL(S.ProfitCenterNo,'') AS ProfitCenterNo, I.Status, I.InspectionTypeName,
       I.InspectionTypeDetailName, ISNULL(NULLIF(I.InspectionMode,''),ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')) AS InspectionMode,
       CASE
            WHEN CASE
                  WHEN ISNULL(NULLIF(IT.InspectionPointMode,''),'')<>'' THEN ISNULL(NULLIF(IT.InspectionPointMode,''),'')
                  WHEN I.InspectionTypeCode='CP' AND I.InspectionTypeDetailCode='MCDP-CP-MT' THEN 'DYNAMIC'
                  ELSE ISNULL(NULLIF(IT.InspectionPointMode,''),'')
              END='DYNAMIC' THEN 'DYNAMIC_LIST'
            WHEN CASE
                  WHEN ISNULL(NULLIF(IT.InspectionPointMode,''),'')<>'' THEN ISNULL(NULLIF(IT.InspectionPointMode,''),'')
                  WHEN I.InspectionTypeCode='CP' AND I.InspectionTypeDetailCode='MCDP-CP-MT' THEN 'DYNAMIC'
                  ELSE ISNULL(NULLIF(IT.InspectionPointMode,''),'')
              END='MAP' THEN 'MAP'
            ELSE 'STANDARD'
       END AS InspectionLayoutCode,
       CASE
           WHEN ISNULL(NULLIF(IT.InspectionPointMode,''),'')<>'' THEN ISNULL(NULLIF(IT.InspectionPointMode,''),'')
           WHEN I.InspectionTypeCode='CP' AND I.InspectionTypeDetailCode='MCDP-CP-MT' THEN 'DYNAMIC'
           ELSE ISNULL(NULLIF(IT.InspectionPointMode,''),'')
       END AS InspectionPointMode,
       ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM') AS ScheduleSelectionMode,
       CASE WHEN I.Status='DRAFT' AND (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'') THEN 'VOID'
            WHEN ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='INSPECT' THEN CASE WHEN I.IsApproved2=1 THEN 'ACKNOWLEDGE 2' WHEN I.IsApproved1=1 THEN 'ACKNOWLEDGE 1' WHEN I.IsApproved=1 THEN 'VERIFIED' ELSE 'CHECKED' END
            WHEN ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM' THEN CASE WHEN I.IsApproved1=1 THEN 'ACKNOWLEDGED' WHEN I.IsApproved=1 THEN 'VERIFIED' ELSE 'CHECKED' END
            WHEN I.IsApproved=1 THEN 'APPROVED' ELSE 'SUBMITTED' END WorkflowStatus,
       CASE WHEN ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='INSPECT' THEN CASE WHEN I.IsApproved=0 THEN 'SPV' WHEN I.IsApproved1=0 THEN 'CHIEF_SEC' WHEN I.IsApproved2=0 THEN 'CHIEF_ENG' ELSE 'COMPLETED' END
            WHEN ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM' THEN CASE WHEN I.IsApproved=0 THEN 'SPV' WHEN I.IsApproved1=0 THEN dbo.fnINSPEC_ChiefRoleForSection(I.SectionID) ELSE 'COMPLETED' END
            WHEN I.IsApproved=0 THEN 'SPV' ELSE 'COMPLETED' END CurrentStageCode,
       I.InspectionTypeCode, I.InspectionTypeDetailCode, I.ScheduledTime, I.IDTemplate, I.IDVersion, I.TemplateNo, I.TemplateVersion,
       I.InspectionDate, CONVERT(VARCHAR(23), I.StartDateTime, 126) AS StartDateTime, CONVERT(VARCHAR(23), I.EndDateTime, 126) AS EndDateTime, I.Summary, I.OwnerEmployeeID,
       ISNULL(ET.Name,I.OwnerEmployeeID) AS TechnicianName,
       I.InspectionAvailability,I.InspectionExceptionReason,
       I.IsSubmitted,I.SubmittedBy,ISNULL(ES.Name,I.SubmittedBy) AS SubmittedByName,I.SubmittedDate,
       I.IsApproved,I.ApprovedBy,ISNULL(EA.Name,I.ApprovedBy) AS ApprovedByName,I.ApprovedDate,
       I.ApprovalRemark,I.ReasonVoid,I.ReasonVoid1,I.ReasonVoid2,
       I.IsApproved1,I.Approved1By,ISNULL(EA1.Name,I.Approved1By) AS Approved1ByName,I.Approved1Date,
       I.IsApproved2,I.Approved2By,ISNULL(EA2.Name,I.Approved2By) AS Approved2ByName,I.Approved2Date,
       I.FollowUp, I.FollowUpSection, I.FollowUpRemark, I.FollowUpWONo,
       I.TenantID,I.SuiteNo,ISNULL(TG.TenantName,'') AS TenantName,
       I.GPSLatitude,I.GPSLongitude,I.GPSAccuracy,I.GPSCapturedAt
FROM dbo.PIP_T_Inspection I
LEFT JOIN dbo.PIP_M_Section S ON S.SectionID=I.SectionID
LEFT JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
LEFT JOIN dbo.THD_M_GeneralInformation TG
       ON TG.CompanyID=I.CompanyID AND TG.LocationID=I.LocationID AND TG.TenantID=I.TenantID
LEFT JOIN dbo.M_HRD_Employee ET ON ET.EmployeeID=I.OwnerEmployeeID
LEFT JOIN dbo.M_HRD_Employee ES ON ES.EmployeeID=I.SubmittedBy
LEFT JOIN dbo.M_HRD_Employee EA ON EA.EmployeeID=I.ApprovedBy
LEFT JOIN dbo.M_HRD_Employee EA1 ON EA1.EmployeeID=I.Approved1By
LEFT JOIN dbo.M_HRD_Employee EA2 ON EA2.EmployeeID=I.Approved2By
WHERE I.InspectionID=@InspectionID
  AND EXISTS (
      SELECT 1
      FROM dbo.PIP_M_CheckListWOPM T
      WHERE T.IDTemplate=I.IDTemplate
        AND T.SectionID=I.SectionID
        AND ISNULL(T.TemplateType,'W')='I'
        AND (ISNULL(T.CompanyScope,'S')='A'
             OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + I.CompanyID + I.LocationID + ';%'))
        AND (ISNULL(T.EmployeeList,'')=''
             OR (';' + ISNULL(T.EmployeeList,'') + ';' LIKE '%;' + I.OwnerEmployeeID + ';%'))
  )
  AND (
       ((I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1)
        OR (I.Status='DRAFT' AND ISNULL(I.IsSubmitted,0)=0 AND (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')))
  )
  AND (
      (@TechnicianView=1
       AND (@IsSaTechnicianView=1 OR I.OwnerEmployeeID=@EmployeeID)
       AND I.Status='DONE'
       AND ISNULL(I.IsSubmitted,0)=1
       AND EXISTS (
           SELECT 1
           FROM dbo.SysWebUser SU
           WHERE SU.EmployeeID=@EmployeeID
             AND SU.IsActive=1
             AND (
                 EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
                         WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                           AND C.CompanyID=I.CompanyID AND C.LocationID=I.LocationID)
                 OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip', SU.EmployeeID, '') L
                            WHERE L.CompanyID=I.CompanyID AND L.LocationID=I.LocationID)
             )
       )
      )
      OR
      (@TechnicianView=0
       AND EXISTS (
           SELECT 1 FROM dbo.SysWebUser SU
           WHERE SU.EmployeeID=@EmployeeID AND SU.IsActive=1
             AND (@IsAdministrator=1 OR EXISTS (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo', @EmployeeID, '') AM WHERE AM.MenuID='20022'))
             AND (@IsAdministrator=1 OR (
               (
                 ((ISNULL(I.InspectionMode,'STANDARD')='STANDARD' AND ISNULL(IT.InspectionMode,'STANDARD')='STANDARD') OR ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')<>'INSPECT')
                 AND EXISTS (
                   SELECT 1 FROM dbo.SysWebCommonValue C
                   WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
                     AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';SPV;'+I.SectionID
                     AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(C.Description,';') X WHERE LTRIM(RTRIM(X.val))=@EmployeeID)
                 )
               )
               OR (ISNULL(IT.InspectionMode,'STANDARD')='BATCH'
                   AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'
                   AND ISNULL(IT.InspectionMode,'STANDARD')='BATCH'
                   AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'
                   AND ISNULL(I.IsApproved,0)=1 AND ISNULL(I.IsApproved1,0)=0
                   AND EXISTS (
                       SELECT 1 FROM dbo.SysWebCommonValue C
                       WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
                         AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';'+dbo.fnINSPEC_ChiefRoleForSection(I.SectionID)
                         AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(C.Description,';') X WHERE LTRIM(RTRIM(X.val))=@EmployeeID)
                   ))
               OR (ISNULL(I.InspectionMode,'STANDARD')='STANDARD'
                   AND ISNULL(IT.InspectionMode,'STANDARD')='STANDARD'
                   AND ISNULL(I.IsApproved,0)=1 AND I.ApprovalBatchID IS NOT NULL
                   AND EXISTS (
                       SELECT 1 FROM dbo.PIP_T_Inspection_ApprovalBatch B
                       WHERE B.ApprovalBatchID=I.ApprovalBatchID AND B.BatchStatus IN ('PENDING','APPROVED')
                         AND EXISTS (
                             SELECT 1 FROM dbo.SysWebCommonValue C
                             WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
                               AND C.ID=CONVERT(VARCHAR(30),B.CompanyID)+CONVERT(VARCHAR(30),B.LocationID)+';'+CASE UPPER(LTRIM(RTRIM(ISNULL(B.ProfitCenterNo,'')))) WHEN 'PENG' THEN 'CHIEF_ENG' WHEN 'PSEC' THEN 'CHIEF_SEC' WHEN 'PHKP' THEN 'CHIEF_HK' ELSE '' END
                               AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(C.Description,';') X WHERE LTRIM(RTRIM(X.val))=@EmployeeID)
                         )
                   ))
               OR ((ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH' AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='INSPECT') AND (
                   EXISTS (
                       SELECT 1 FROM dbo.SysWebCommonValue C
                       WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
                         AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(C.Description,';') X WHERE LTRIM(RTRIM(X.val))=@EmployeeID)
                         AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';SPV;'+I.SectionID
                   )
                   OR EXISTS (
                       SELECT 1 FROM dbo.SysWebCommonValue C
                       WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
                         AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(C.Description,';') X WHERE LTRIM(RTRIM(X.val))=@EmployeeID)
                         AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';CHIEF_ENG'
                   )
                   OR EXISTS (
                       SELECT 1 FROM dbo.SysWebCommonValue C
                       WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
                         AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(C.Description,';') X WHERE LTRIM(RTRIM(X.val))=@EmployeeID)
                         AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';CHIEF_SEC'
                   )
               ))
             ))
             AND (
                 EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
                         WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                           AND C.CompanyID=I.CompanyID AND C.LocationID=I.LocationID)
                 OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip', SU.EmployeeID, '') L
                            WHERE L.CompanyID=I.CompanyID AND L.LocationID=I.LocationID)
             )
       )
      )
  )",
                    new SqlParameter[] {
                        new SqlParameter("@SectionList", GFC.GetEmployeeSection(employeeId)),
                        new SqlParameter("@InspectionID", inspectionId),
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@TechnicianView", technicianView ? 1 : 0),
                        new SqlParameter("@IsSaTechnicianView", isSaTechnicianView ? 1 : 0),
                        new SqlParameter("@IsAdministrator", !technicianView && IsInspectionAdministrator(employeeId) ? 1 : 0)
                    });
                if (header.Rows.Count == 0)
                    throw new HttpException(404, "Inspection not found or not authorized for approval.");

                DataTable results = br.EQueryP(@"
SELECT R.IDItem, R.ItemLabel, R.ItemType, R.Value, R.Remark1, R.Remark2, R.IsAnomali,
       V.ObjectIndex, V.FieldName, V.Value AS FieldValue, R.DisplayOrder
FROM dbo.PIP_T_InspectionResult R
JOIN dbo.PIP_T_Inspection I ON I.InspectionID=R.InspectionID
LEFT JOIN dbo.PIP_T_InspectionResultValue V ON V.InspectionID=R.InspectionID AND V.InspectionResultSeqNo=R.SeqNo
WHERE I.InspectionID=@InspectionID AND R.InspectionPointSeqNo IS NULL
ORDER BY R.DisplayOrder, V.FieldName",
                    new SqlParameter[] {
new SqlParameter("@InspectionID", inspectionId) });

                var groupedItems = new Dictionary<int, Dictionary<string, object>>();
                foreach (DataRow row in results.Rows)
                {
                    int itemId = Convert.ToInt32(row["IDItem"]);
                    Dictionary<string, object> item;
                    if (!groupedItems.TryGetValue(itemId, out item))
                    {
                        item = new Dictionary<string, object> {
                            { "IDItem", itemId },
                            { "ItemLabel", row["ItemLabel"] == DBNull.Value ? "" : row["ItemLabel"].ToString() },
                            { "ItemType", row["ItemType"] == DBNull.Value ? "" : row["ItemType"].ToString() },
                            { "Value", row["Value"] == DBNull.Value ? "" : row["Value"].ToString() },
                            { "Remark1", row["Remark1"] == DBNull.Value ? "" : row["Remark1"].ToString() },
                            { "Remark2", row["Remark2"] == DBNull.Value ? "" : row["Remark2"].ToString() },
                            { "IsAnomali", row["IsAnomali"] != DBNull.Value && Convert.ToBoolean(row["IsAnomali"]) },
                            { "DisplayOrder", row["DisplayOrder"] == DBNull.Value ? 0 : Convert.ToInt32(row["DisplayOrder"]) },
                            { "Values", new Dictionary<string, object>() },
                            { "RepeatValues", new List<Dictionary<string, object>>() }
                        };
                        groupedItems.Add(itemId, item);
                    }
                    if (row["FieldName"] != DBNull.Value)
                    {
                        if (String.Equals(Convert.ToString(item["ItemType"]), "REPEAT", StringComparison.OrdinalIgnoreCase))
                        {
                            int objectIndex = row["ObjectIndex"] == DBNull.Value ? 0 : Convert.ToInt32(row["ObjectIndex"]);
                            var repeatRows = (List<Dictionary<string, object>>)item["RepeatValues"];
                            var repeatRow = repeatRows.FirstOrDefault(x => Convert.ToInt32(x["ObjectIndex"]) == objectIndex);
                            if (repeatRow == null)
                            {
                                repeatRow = new Dictionary<string, object> { { "ObjectIndex", objectIndex }, { "Values", new Dictionary<string, object>() } };
                                repeatRows.Add(repeatRow);
                            }
                            ((Dictionary<string, object>)repeatRow["Values"])[row["FieldName"].ToString()] =
                                row["FieldValue"] == DBNull.Value ? "" : row["FieldValue"].ToString();
                        }
                        else
                            ((Dictionary<string, object>)item["Values"])[row["FieldName"].ToString()] =
                                row["FieldValue"] == DBNull.Value ? "" : row["FieldValue"].ToString();
                    }
                }
                var itemRows = groupedItems.Values.OrderBy(x => Convert.ToInt32(x["DisplayOrder"])).ToList();

                var batchPointRows = new List<Dictionary<string, object>>();
                var batchMapRows = new List<Dictionary<string, object>>();
                var batchScheduleRows = new List<Dictionary<string, object>>();
                string approvalInspectionMode = Convert.ToString(header.Rows[0]["InspectionMode"]);
                string approvalScheduleMode = GF.GetString(header.Rows[0]["ScheduleSelectionMode"]).ToUpperInvariant();
                bool isLightningApproval = String.Equals(approvalInspectionMode, "BATCH", StringComparison.OrdinalIgnoreCase) && approvalScheduleMode == "INSPECT";
                string approvalPointMode = GF.GetString(header.Rows[0]["InspectionPointMode"]).ToUpperInvariant();
                bool isDynamicMotorPoints = String.Equals(approvalInspectionMode, "BATCH", StringComparison.OrdinalIgnoreCase) &&
                    approvalPointMode == "DYNAMIC";
                if (String.Equals(approvalInspectionMode, "BATCH", StringComparison.OrdinalIgnoreCase))
                {
                    DataTable pointMasterRows = br.EQueryP(@"
SELECT TP.SeqNo AS InspectionPointTransactionID, TP.ClientPointID, TP.InspectionPointID,
       TP.PointCode,TP.PointName,
       TP.ScheduleTime, TP.InspectionDateTime, TP.Status, TP.AbnormalRemark,
       ISNULL(P.IsNormalAbnormalRequired,0) IsNormalAbnormalRequired,
       ISNULL(NULLIF(TP.PointCode,''),P.PointCode) AS ResolvedPointCode,
       ISNULL(NULLIF(TP.PointName,''),P.PointName) AS ResolvedPointName,
       P.PointObjectType,P.PointDescription,P.MapID,P.MapX,P.MapY,
       P.ShapeType,P.SvgPathData,P.ShapeAttributes,P.StrokeWidth,
       M.MapCode,M.MapName,M.ImagePath AS MapUrl,M.MapVersion,M.MapGroupID,
       MG.GroupCode,MG.GroupName,MG.DisplayOrder MapGroupSequence
FROM dbo.PIP_T_InspectionPoint TP
LEFT JOIN dbo.PIP_M_InspectionPoint P ON P.InspectionPointID=TP.InspectionPointID
LEFT JOIN dbo.PIP_M_InspectionMap M ON M.MapID=P.MapID
LEFT JOIN dbo.PIP_M_InspectionMapGroup MG ON MG.MapGroupID=M.MapGroupID
WHERE TP.InspectionID=@InspectionID
ORDER BY ISNULL(P.DisplayOrder,0),ISNULL(TP.PointCode,P.PointCode)",
                        new SqlParameter[] { new SqlParameter("@InspectionID", inspectionId) });

                    DataTable pointResultRows = br.EQueryP(@"
SELECT R.InspectionPointSeqNo AS InspectionPointTransactionID,R.IDItem,R.ItemLabel,R.ItemType,R.Value,
       R.Remark1,R.Remark2,R.IsAnomali,R.DisplayOrder,V.ObjectIndex,V.FieldName,V.Value AS FieldValue
FROM dbo.PIP_T_InspectionResult R
LEFT JOIN dbo.PIP_T_InspectionResultValue V ON V.InspectionID=R.InspectionID AND V.InspectionResultSeqNo=R.SeqNo
WHERE R.InspectionID=@InspectionID
ORDER BY R.InspectionPointSeqNo,R.DisplayOrder,V.FieldName",
                        new SqlParameter[] { new SqlParameter("@InspectionID", inspectionId) });

                    var pointItems = new Dictionary<long, Dictionary<int, Dictionary<string, object>>>();
                    foreach (DataRow row in pointResultRows.Rows)
                    {
                        long pointTransactionID = Convert.ToInt64(row["InspectionPointTransactionID"]);
                        int itemID = Convert.ToInt32(row["IDItem"]);
                        if (!pointItems.ContainsKey(pointTransactionID))
                            pointItems[pointTransactionID] = new Dictionary<int, Dictionary<string, object>>();
                        Dictionary<string, object> item;
                        if (!pointItems[pointTransactionID].TryGetValue(itemID, out item))
                        {
                            item = new Dictionary<string, object> {
                                { "IDItem", itemID },
                                { "ItemLabel", GF.GetString(row["ItemLabel"]) },
                                { "Type", GF.GetString(row["ItemType"]) },
                                { "Value", GF.GetString(row["Value"]) },
                                { "Remark1", GF.GetString(row["Remark1"]) },
                                { "Remark2", GF.GetString(row["Remark2"]) },
                                { "IsAnomali", row["IsAnomali"] != DBNull.Value && Convert.ToBoolean(row["IsAnomali"]) },
                                { "DisplayOrder", row["DisplayOrder"] == DBNull.Value ? 0 : Convert.ToInt32(row["DisplayOrder"]) },
                                { "Values", new Dictionary<string, object>() },
                                { "RepeatValues", new List<Dictionary<string, object>>() }
                            };
                            pointItems[pointTransactionID].Add(itemID, item);
                        }
                        if (row["FieldName"] != DBNull.Value)
                        {
                            if (String.Equals(Convert.ToString(item["Type"]), "REPEAT", StringComparison.OrdinalIgnoreCase))
                            {
                                int objectIndex = row["ObjectIndex"] == DBNull.Value ? 0 : Convert.ToInt32(row["ObjectIndex"]);
                                var repeatRows = (List<Dictionary<string, object>>)item["RepeatValues"];
                                var repeatRow = repeatRows.FirstOrDefault(x => Convert.ToInt32(x["ObjectIndex"]) == objectIndex);
                                if (repeatRow == null)
                                {
                                    repeatRow = new Dictionary<string, object> { { "ObjectIndex", objectIndex }, { "Values", new Dictionary<string, object>() } };
                                    repeatRows.Add(repeatRow);
                                }
                                ((Dictionary<string, object>)repeatRow["Values"])[GF.GetString(row["FieldName"])] = GF.GetString(row["FieldValue"]);
                            }
                            else
                                ((Dictionary<string, object>)item["Values"])[GF.GetString(row["FieldName"])] = GF.GetString(row["FieldValue"]);
                        }
                    }

                    var mapIDs = new HashSet<long>();
                    foreach (DataRow pointRow in pointMasterRows.Rows)
                    {
                        long pointTransactionID = Convert.ToInt64(pointRow["InspectionPointTransactionID"]);
                        long mapID = pointRow["MapID"] == DBNull.Value ? 0 : Convert.ToInt64(pointRow["MapID"]);
                        var pointData = new Dictionary<string, object> {
                            { "InspectionPointTransactionID", pointTransactionID },
                            { "ClientPointID", GF.GetString(pointRow["ClientPointID"]) },
                                        { "InspectionPointID", pointRow["InspectionPointID"] == DBNull.Value ? -(batchPointRows.Count + 1) : Convert.ToInt64(pointRow["InspectionPointID"]) },
                            { "ScheduleTime", GF.GetString(pointRow["ScheduleTime"]) },
                            { "InspectionDateTime", pointRow["InspectionDateTime"] == DBNull.Value ? "" : Convert.ToDateTime(pointRow["InspectionDateTime"]).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) },
                            { "Status", GF.GetString(pointRow["Status"]) },
                            { "AbnormalRemark", isDynamicMotorPoints ? "" : GF.GetString(pointRow["AbnormalRemark"]) },
                            { "Summary", isDynamicMotorPoints ? GF.GetString(pointRow["AbnormalRemark"]) : "" },
                            { "PointCondition", isDynamicMotorPoints ? "" : (String.IsNullOrWhiteSpace(GF.GetString(pointRow["AbnormalRemark"])) ? (String.Equals(GF.GetString(pointRow["Status"]), "DONE", StringComparison.OrdinalIgnoreCase) || String.Equals(GF.GetString(pointRow["Status"]), "ABNORMAL", StringComparison.OrdinalIgnoreCase) ? "NORMAL" : "") : "ABNORMAL") },
                            { "IsNormalAbnormalRequired", pointRow["IsNormalAbnormalRequired"] != DBNull.Value && Convert.ToBoolean(pointRow["IsNormalAbnormalRequired"]) },
                            { "PointCode", GF.GetString(pointRow["PointCode"]) },
                            { "PointName", GF.GetString(pointRow["PointName"]) },
                            { "PointObjectType", GF.GetString(pointRow["PointObjectType"]) },
                            { "PointDescription", GF.GetString(pointRow["PointDescription"]) },
                            { "MapID", mapID },
                            { "MapX", pointRow["MapX"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(pointRow["MapX"]) },
                            { "MapY", pointRow["MapY"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(pointRow["MapY"]) },
                            { "ShapeType", GF.GetString(pointRow["ShapeType"]) },
                            { "SvgPathData", GF.GetString(pointRow["SvgPathData"]) },
                            { "ShapeAttributes", GF.GetString(pointRow["ShapeAttributes"]) },
                            { "StrokeWidth", pointRow["StrokeWidth"] == DBNull.Value ? 1.5m : Convert.ToDecimal(pointRow["StrokeWidth"]) },
                            { "MapCode", GF.GetString(pointRow["MapCode"]) },
                            { "MapGroupID", pointRow["MapGroupID"] == DBNull.Value ? 0 : Convert.ToInt64(pointRow["MapGroupID"]) },
                            { "GroupCode", GF.GetString(pointRow["GroupCode"]) },
                            { "GroupName", GF.GetString(pointRow["GroupName"]) },
                            { "Items", pointItems.ContainsKey(pointTransactionID) ? (object)pointItems[pointTransactionID].Values.OrderBy(x => Convert.ToInt32(x["DisplayOrder"])).ToList() : new List<Dictionary<string, object>>() }
                        };
                        batchPointRows.Add(pointData);
                        if (mapID > 0 && mapIDs.Add(mapID))
                        {
                            batchMapRows.Add(new Dictionary<string, object> {
                                { "MapID", mapID },
                                { "MapCode", GF.GetString(pointRow["MapCode"]) },
                                { "MapName", GF.GetString(pointRow["MapName"]) },
                                { "MapGroupID", pointRow["MapGroupID"] == DBNull.Value ? 0 : Convert.ToInt64(pointRow["MapGroupID"]) },
                                { "GroupCode", GF.GetString(pointRow["GroupCode"]) },
                                { "GroupName", GF.GetString(pointRow["GroupName"]) },
                                { "GroupSequence", pointRow["MapGroupSequence"] == DBNull.Value ? 0 : Convert.ToInt32(pointRow["MapGroupSequence"]) },
                                { "MapUrl", ResolveInspectionMapUrl(GF.GetString(pointRow["MapUrl"]), GF.GetString(header.Rows[0]["CompanyID"]), GF.GetString(header.Rows[0]["LocationID"])) },
                                { "MapVersion", pointRow["MapVersion"] == DBNull.Value ? 0 : Convert.ToInt32(pointRow["MapVersion"]) }
                            });
                        }
                    }

                    if (isLightningApproval)
                    {
                        DataTable scheduleRows = br.EQueryP(@"
SELECT DISTINCT D.ScheduleTime,'SUBMITTED' ScheduleStatus,I.SubmittedDate
FROM dbo.PIP_T_Inspection I
JOIN dbo.PIP_M_InspectionTypeDetail D
  ON D.InspectionTypeCode=I.InspectionTypeCode
 AND D.InspectionTypeDetailCode=I.InspectionTypeDetailCode
WHERE I.InspectionID=@InspectionID
ORDER BY D.ScheduleTime",
                            new SqlParameter[] { new SqlParameter("@InspectionID", inspectionId) });
                        foreach (DataRow scheduleRow in scheduleRows.Rows)
                            batchScheduleRows.Add(new Dictionary<string, object> {
                                { "ScheduleTime", GF.GetString(scheduleRow["ScheduleTime"]) },
                                { "ScheduleStatus", GF.GetString(scheduleRow["ScheduleStatus"]) },
                                { "SubmittedDate", scheduleRow["SubmittedDate"] == DBNull.Value ? "" : Convert.ToDateTime(scheduleRow["SubmittedDate"]).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) }
                            });
                    }
                }

                var h = new Dictionary<string, object>();
                foreach (DataColumn col in header.Columns)
                    h[col.ColumnName] = header.Rows[0][col] == DBNull.Value ? null : header.Rows[0][col];
                object approvalTemplateSnapshot = null;
                DataTable meta = br.EQueryP(@"
SELECT T.IDTemplate, T.TemplateNo, T.TemplateName, T.SectionID, T.InspectionTypeCode,
   V.IDVersion, V.Version, V.StatusOption, ISNULL(V.PhotoRequirement,'NONE') PhotoRequirement, ISNULL(V.SummarySampleText,'') SummarySampleText, ISNULL(V.IsSummaryRequired,1) VersionIsSummaryRequired, ISNULL(V.IsFollowUpRequired,1) VersionIsFollowUpRequired, V.IsRemark1Required VersionIsRemark1Required, V.Remark1Text VersionRemark1Text, V.IsRemark2Required VersionIsRemark2Required, V.Remark2Text VersionRemark2Text, V.RemarkRequiredOptions VersionRemarkRequiredOptions
FROM dbo.PIP_M_CheckListWOPM T
JOIN dbo.PIP_M_CheckListWOPM_Version V ON V.IDTemplate=T.IDTemplate
WHERE T.IDTemplate=@IDTemplate AND V.IDVersion=@IDVersion AND ISNULL(T.TemplateType,'W')='I'",
                    new SqlParameter[] {
new SqlParameter("@IDTemplate", Convert.ToInt32(header.Rows[0]["IDTemplate"])),
                        new SqlParameter("@IDVersion", Convert.ToInt32(header.Rows[0]["IDVersion"]))
                    });
                if (meta.Rows.Count > 0)
                {
                    DataRow m = meta.Rows[0];
                    DataTable templateItems = br.EQueryP(@"
SELECT S.IDSection, S.SectionName, S.DisplayOrder AS SectionOrder,
   I.IDItem, I.IDSubSection, ISNULL(SS.SubSectionName,'') AS SubSectionName,
   ISNULL(SS.DisplayOrder,0) AS SubSectionOrder,
   I.ItemLabel, I.ItemType, ISNULL(I.OptionList,'') OptionList,
   I.MinValue, I.MaxValue, ISNULL(I.Unit,'') Unit, ISNULL(I.ShowUnitInRange,0) ShowUnitInRange, I.IsValueRequired,
   I.IsRemark1Required, I.IsRemark2Required, I.IsRemark1Mandatory, I.IsRemark2Mandatory, I.Remark1Text, I.Remark2Text, I.IsUseDefaultRemark1, I.IsUseDefaultRemark2, ISNULL(I.RemarkRequiredOptions,'') RemarkRequiredOptions, I.DisplayOrder AS ItemOrder, V.StatusOption,
   I.ModelCode, I.MinTolerance, I.MaxTolerance, I.IsToleranceRequired
FROM dbo.PIP_M_CheckListWOPM_Section S
JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDSection=S.IDSection
LEFT JOIN dbo.PIP_M_CheckListWOPM_SubSection SS ON SS.IDSubSection=I.IDSubSection
JOIN dbo.PIP_M_CheckListWOPM_Version V ON V.IDVersion=S.IDVersion
WHERE V.IDVersion=@IDVersion
ORDER BY S.DisplayOrder,
     CASE WHEN ISNULL(I.IDSubSection,0)=0 THEN I.DisplayOrder ELSE SS.DisplayOrder END,
     I.DisplayOrder",
                        new SqlParameter[] {
new SqlParameter("@IDVersion", Convert.ToInt32(header.Rows[0]["IDVersion"])) });
                    DataTable templateGroups = br.EQueryP(@"
SELECT G.IDItem, G.GroupName, G.FieldList, G.Unit, G.DisplayOrder
FROM dbo.PIP_M_CheckListWOPM_ItemGroup G
JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=G.IDItem
JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
WHERE S.IDVersion=@IDVersion
ORDER BY G.DisplayOrder",
                        new SqlParameter[] {
new SqlParameter("@IDVersion", Convert.ToInt32(header.Rows[0]["IDVersion"])) });
                    DataTable templateRepeatConfig = br.EQueryP(@"
SELECT R.IDItem,R.RepeatMode,R.ColumnCount,R.ObjectLabel,R.CountMode,R.FixedCount,R.MinCount,R.MaxCount,R.IsCalculateVarMtd,R.VarianceFactor,R.VarianceFactorLabel
FROM dbo.PIP_M_CheckListWOPM_ItemRepeat R
JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=R.IDItem
JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
WHERE S.IDVersion=@IDVersion",
                        new SqlParameter[] { new SqlParameter("@IDVersion", Convert.ToInt32(header.Rows[0]["IDVersion"])) });
                    DataTable templateRepeatFields = br.EQueryP(@"
SELECT F.IDItem,F.IDRepeat,F.FieldLabel,F.FieldType,F.OptionList,F.Unit,F.MinValue,F.MaxValue,
       F.MinInclusive,F.MaxInclusive,F.IsRequired,F.GroupName,F.DisplayOrder
FROM dbo.PIP_M_CheckListWOPM_ItemRepeatField F
JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=F.IDItem
JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
WHERE S.IDVersion=@IDVersion
ORDER BY F.IDItem,F.DisplayOrder,F.IDRepeat",
                        new SqlParameter[] { new SqlParameter("@IDVersion", Convert.ToInt32(header.Rows[0]["IDVersion"])) });

                    var sections = templateItems.AsEnumerable()
                        .GroupBy(row => new
                        {
                            IDSection = Convert.ToInt32(row["IDSection"]),
                            SectionName = row["SectionName"].ToString(),
                            SectionOrder = Convert.ToInt32(row["SectionOrder"])
                        })
                        .OrderBy(group => group.Key.SectionOrder)
                        .Select(group => new
                        {
                            idSection = group.Key.IDSection,
                            sectionName = group.Key.SectionName,
                            items = group.Select(itemRow =>
                            {
                                string itemType = itemRow["ItemType"].ToString();
                                string optionList = itemType == "OPTION"
                                    ? (String.IsNullOrEmpty(itemRow["OptionList"].ToString())
                                        ? itemRow["StatusOption"].ToString() : itemRow["OptionList"].ToString())
                                    : "";
                                var itemGroups = templateGroups.AsEnumerable()
                                    .Where(g => g["IDItem"].ToString() == itemRow["IDItem"].ToString())
                                    .OrderBy(g => g["DisplayOrder"])
                                    .Select(g => new
                                    {
                                        groupName = g["GroupName"].ToString(),
                                        fieldList = g["FieldList"].ToString(),
                                        unit = g["Unit"].ToString()
                                    }).ToList();
                                int repeatItemId = Convert.ToInt32(itemRow["IDItem"]);
                                DataRow repeatConfigRow = templateRepeatConfig.AsEnumerable()
                                    .FirstOrDefault(row => Convert.ToInt32(row["IDItem"]) == repeatItemId);
                                var itemRepeatFields = BuildInspectionRepeatFields(templateRepeatFields, repeatItemId);
                                return new
                                {
                                    idItem = Convert.ToInt32(itemRow["IDItem"]),
                                    idSubSection = itemRow["IDSubSection"] == DBNull.Value ? 0 : Convert.ToInt32(itemRow["IDSubSection"]),
                                    subSectionName = itemRow["SubSectionName"] == DBNull.Value ? "" : itemRow["SubSectionName"].ToString(),
                                    subSectionOrder = itemRow["SubSectionOrder"] == DBNull.Value ? 0 : Convert.ToInt32(itemRow["SubSectionOrder"]),
                                    itemOrder = itemRow["ItemOrder"] == DBNull.Value ? 0 : Convert.ToInt32(itemRow["ItemOrder"]),
                                    label = itemRow["ItemLabel"].ToString(),
                                    type = itemType,
                                    optionList = optionList,
                                    min = itemRow["MinValue"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(itemRow["MinValue"]),
                                    max = itemRow["MaxValue"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(itemRow["MaxValue"]),
                                    unit = itemRow["Unit"].ToString(),
                                    showUnitInRange = Convert.ToBoolean(itemRow["ShowUnitInRange"]),
                                    isValueRequired = Convert.ToBoolean(itemRow["IsValueRequired"]),

                                    versionIsRemark1Required = Convert.ToBoolean(m["VersionIsRemark1Required"]),
                                    versionIsRemark2Required = Convert.ToBoolean(m["VersionIsRemark2Required"]),
                                    versionRemark1Text = GF.GetString(m["VersionRemark1Text"]),
                                    versionRemark2Text = GF.GetString(m["VersionRemark2Text"]),
                                    isRemark1Required = Convert.ToBoolean(m["VersionIsRemark1Required"]) && (Convert.ToBoolean(itemRow["IsUseDefaultRemark1"]) || Convert.ToBoolean(itemRow["IsRemark1Required"])),
                                    isRemark2Required = Convert.ToBoolean(m["VersionIsRemark2Required"]) && (Convert.ToBoolean(itemRow["IsUseDefaultRemark2"]) || Convert.ToBoolean(itemRow["IsRemark2Required"])),
                                    isRemark1Mandatory = Convert.ToBoolean(itemRow["IsRemark1Mandatory"]),
                                    isRemark2Mandatory = Convert.ToBoolean(itemRow["IsRemark2Mandatory"]),
                                    remark1Text = Convert.ToBoolean(itemRow["IsUseDefaultRemark1"]) ? GF.GetString(m["VersionRemark1Text"]) : (itemRow["Remark1Text"] == DBNull.Value ? "Remark" : itemRow["Remark1Text"].ToString()),
                                    remark2Text = Convert.ToBoolean(itemRow["IsUseDefaultRemark2"]) ? GF.GetString(m["VersionRemark2Text"]) : (itemRow["Remark2Text"] == DBNull.Value ? "Remark" : itemRow["Remark2Text"].ToString()),
                                    remarkRequiredOptions = !(Convert.ToBoolean(m["VersionIsRemark1Required"]) || Convert.ToBoolean(m["VersionIsRemark2Required"])) ? new string[0] : (String.IsNullOrWhiteSpace(GF.GetString(m["VersionRemarkRequiredOptions"])) ? new string[0] : GF.GetString(m["VersionRemarkRequiredOptions"]).Split(';')),
                                    photoAfterRequiredOptions = String.IsNullOrWhiteSpace(GF.GetString(itemRow["RemarkRequiredOptions"])) ? new string[0] : GF.GetString(itemRow["RemarkRequiredOptions"]).Split(';'),
                                    isToleranceRequired = itemRow["IsToleranceRequired"] != DBNull.Value && Convert.ToBoolean(itemRow["IsToleranceRequired"]),
                                    mintol = itemRow["MinTolerance"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(itemRow["MinTolerance"]),
                                    maxtol = itemRow["MaxTolerance"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(itemRow["MaxTolerance"]),
                                    modelcode = itemRow["ModelCode"] == DBNull.Value ? "" : itemRow["ModelCode"].ToString(),
                                    groups = itemGroups.Count > 0 ? itemGroups : null,
                                    repeat = itemType == "REPEAT" ? BuildInspectionRepeatConfig(repeatConfigRow) : null,
                                    repeatFields = itemType == "REPEAT" && itemRepeatFields.Count > 0 ? itemRepeatFields : null
                                };
                            }).ToList()
                        }).ToList();
                    approvalTemplateSnapshot = new
                    {
                        IDTemplate = Convert.ToInt32(m["IDTemplate"]),
                        IDVersion = Convert.ToInt32(m["IDVersion"]),
                        Version = m["Version"].ToString(),
                        SectionID = m["SectionID"].ToString(),
                        TemplateType = "I",
                        InspectionTypeCode = m["InspectionTypeCode"].ToString(),
                        TemplateNo = m["TemplateNo"].ToString(),
                        TemplateName = m["TemplateName"].ToString(),
                        StatusOption = m["StatusOption"].ToString(),
                        SummarySampleText = GF.GetString(m["SummarySampleText"]),
                        PhotoRequirement = GF.GetString(m["PhotoRequirement"]),
                        IsSummaryRequired = m["VersionIsSummaryRequired"] == DBNull.Value || Convert.ToBoolean(m["VersionIsSummaryRequired"]),
                        IsFollowUpRequired = m["VersionIsFollowUpRequired"] == DBNull.Value || Convert.ToBoolean(m["VersionIsFollowUpRequired"]),
                        IsRemark1Required = Convert.ToBoolean(m["VersionIsRemark1Required"]),
                        Remark1Text = GF.GetString(m["VersionRemark1Text"]),
                        IsRemark2Required = Convert.ToBoolean(m["VersionIsRemark2Required"]),
                        Remark2Text = GF.GetString(m["VersionRemark2Text"]),
                        RemarkRequiredOptions = String.IsNullOrWhiteSpace(GF.GetString(m["VersionRemarkRequiredOptions"])) ? new string[0] : GF.GetString(m["VersionRemarkRequiredOptions"]).Split(';'),
                        sections = sections
                    };
                }
                DataTable photoTable = br.EQueryP(@"
SELECT P.PhotoType, P.FileName, P.FileType, P.SeqNo,
       P.InspectionPointSeqNo AS InspectionPointTransactionID,
       TP.ClientPointID
FROM dbo.PIP_T_InspectionPhoto P
LEFT JOIN dbo.PIP_T_InspectionPoint TP
  ON TP.InspectionID=P.InspectionID AND TP.SeqNo=P.InspectionPointSeqNo
WHERE P.InspectionID=@InspectionID
ORDER BY P.SeqNo",
                    new SqlParameter[] { new SqlParameter("@InspectionID", inspectionId) });
                var photos = new List<Dictionary<string, object>>();
                foreach (DataRow photo in photoTable.Rows)
                {
                    string fileName = photo["FileName"] == DBNull.Value ? "" : photo["FileName"].ToString();
                    string fileType = photo["FileType"] == DBNull.Value ? "" : photo["FileType"].ToString();
                    DateTime inspectionDate = Convert.ToDateTime(header.Rows[0]["InspectionDate"]);
                    string dataUrl = GetInspectionPhotoDataUrl(header.Rows[0]["CompanyID"].ToString(), header.Rows[0]["LocationID"].ToString(), inspectionDate, header.Rows[0]["InspectionNo"].ToString(), fileName, fileType);
                    if (String.IsNullOrEmpty(dataUrl)) continue;
                    photos.Add(new Dictionary<string, object> {
                        { "Type", photo["PhotoType"] == DBNull.Value ? "" : photo["PhotoType"].ToString() },
                        { "FileName", fileName + "." + fileType },
                        { "SeqNo", photo["SeqNo"] == DBNull.Value ? 0 : Convert.ToInt32(photo["SeqNo"]) },
                        { "PointID", photo["InspectionPointTransactionID"] == DBNull.Value ? "" : Convert.ToString(photo["InspectionPointTransactionID"]) },
                        { "InspectionPointTransactionID", photo["InspectionPointTransactionID"] == DBNull.Value ? "" : Convert.ToString(photo["InspectionPointTransactionID"]) },
                        { "ClientPointID", GF.GetString(photo["ClientPointID"]) },
                        { "Data", dataUrl }
                    });
                }
                return new
                {
                    success = true,
                    header = h,
                    items = itemRows,
                    photos = photos,
                    template = approvalTemplateSnapshot,
                    points = batchPointRows,
                    maps = batchMapRows,
                    schedules = batchScheduleRows
                };
            }
        }

        [WebMethod]
        public static object GetReturnedInspections(string employeeId, string companyId, string locationId)
        {
            employeeId = GFC.RequireMenuEmployee("20021");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            if (String.IsNullOrWhiteSpace(employeeId))
                throw new HttpException(403, "Technician identity is required.");
            using (var br = new WAL.BR.CF())
            {
                DataTable headers = br.EQueryP(@"
SELECT I.InspectionID, I.ClientInspectionID, I.InspectionNo, I.CompanyID, I.LocationID,
       I.TenantID, I.SuiteNo, ISNULL(TG.TenantName,'') AS TenantName, I.SectionID,
       I.InspectionTypeCode, I.InspectionTypeName, I.InspectionTypeDetailCode,
       I.InspectionTypeDetailName, I.ScheduledTime, I.IDTemplate, I.IDVersion,
       I.TemplateNo, I.TemplateName, I.TemplateVersion,
       CONVERT(VARCHAR(10),I.InspectionDate,120) InspectionDate,
       CONVERT(VARCHAR(23),I.StartDateTime,126) StartDateTime,
       CONVERT(VARCHAR(23),I.EndDateTime,126) EndDateTime,
       I.Status, I.Summary, I.InspectionAvailability, I.InspectionExceptionReason, I.OwnerEmployeeID,
       I.FollowUp,I.FollowUpSection,I.FollowUpRemark,I.FollowUpWONo,
       ISNULL(NULLIF(I.ReasonVoid,''),ISNULL(NULLIF(I.ReasonVoid1,''),ISNULL(I.ReasonVoid2,''))) AS ReasonVoid,
       I.ReasonVoid1, I.ReasonVoid2, I.IsSubmitted, I.SubmittedBy, I.SubmittedDate,
       I.IsApproved, I.ApprovedBy, I.ApprovedDate, I.IsApproved1, I.Approved1By, I.Approved1Date,
       I.IsApproved2, I.Approved2By, I.Approved2Date, I.UpdateDate,
       ISNULL(NULLIF(I.InspectionMode,''),ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')) AS InspectionMode,
       CASE
           WHEN ISNULL(NULLIF(IT.InspectionPointMode,''),'')<>'' THEN ISNULL(NULLIF(IT.InspectionPointMode,''),'')
           WHEN I.InspectionTypeCode='CP' AND I.InspectionTypeDetailCode='MCDP-CP-MT' THEN 'DYNAMIC'
           ELSE ISNULL(NULLIF(IT.InspectionPointMode,''),'')
       END AS InspectionPointMode,
       ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM') AS ScheduleSelectionMode
FROM dbo.PIP_T_Inspection I
LEFT JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
LEFT JOIN dbo.THD_M_GeneralInformation TG
       ON TG.CompanyID=I.CompanyID AND TG.LocationID=I.LocationID AND TG.TenantID=I.TenantID
WHERE I.OwnerEmployeeID=@EmployeeID AND I.CompanyID=@CompanyID AND I.LocationID=@LocationID
  AND ISNULL(I.IsActive,1)=1
  AND I.Status='DRAFT'
  AND ISNULL(I.IsSubmitted,0)=0 AND (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')
  AND EXISTS (SELECT 1 FROM dbo.SysWebUser SU

WHERE SU.EmployeeID=@EmployeeID AND SU.IsActive=1 AND EXISTS (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo', @EmployeeID, '') AM WHERE AM.MenuID='20021')
              AND
              (
                  EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(@LegacySectionList,';') L WHERE L.val=I.SectionID)
                  OR
                  (
                      ISNULL(NULLIF(I.InspectionMode,''),ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD'))='STANDARD'
                      AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(@SectionList,';') S WHERE S.val=I.SectionID)
                      AND EXISTS (SELECT 1 FROM dbo.M_HRD_Employee HE
                                  WHERE HE.EmployeeID=@EmployeeID AND ISNULL(HE.TerminationDate,'')=''
                                    AND (HE.SectionID=I.SectionID OR EXISTS (SELECT 1 FROM dbo.PIP_M_Section PS WHERE PS.SectionID=I.SectionID AND LTRIM(RTRIM(ISNULL(PS.ProfitCenterNo,'')))=LTRIM(RTRIM(ISNULL(HE.ProfitCenterNo,'')))))
                                    AND EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM HT
                                                WHERE HT.IDTemplate=I.IDTemplate AND HT.SectionID=I.SectionID
                                                  AND (ISNULL(HT.CompanyScope,'S')='A' OR HE.CompanyID=I.CompanyID))
                                 )
                  )
              )
              AND (
                  EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
                          WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                            AND C.CompanyID=I.CompanyID AND C.LocationID=I.LocationID)
                  OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip', SU.EmployeeID, '') L
                             WHERE L.CompanyID=I.CompanyID AND L.LocationID=I.LocationID)
              ))
ORDER BY I.UpdateDate DESC",
                    new SqlParameter[] {
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@SectionList", GetInspectionEmployeeSectionList(employeeId)),
                        new SqlParameter("@LegacySectionList", GFC.GetEmployeeSection(employeeId)),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
                var result = new List<Dictionary<string, object>>();
                foreach (DataRow header in headers.Rows)
                {
                    long id = Convert.ToInt64(header["InspectionID"]);
                    DataTable rows = br.EQueryP(@"
SELECT R.IDItem, R.ItemLabel, R.ItemType, R.Value, R.Remark1, R.Remark2, R.IsAnomali, R.DisplayOrder,
       V.ObjectIndex,V.FieldName, V.Value AS FieldValue
FROM dbo.PIP_T_InspectionResult R
LEFT JOIN dbo.PIP_T_InspectionResultValue V ON V.InspectionID=R.InspectionID AND V.InspectionResultSeqNo=R.SeqNo
WHERE R.InspectionID=@InspectionID
ORDER BY R.DisplayOrder, V.FieldName",
                        new SqlParameter[] {
new SqlParameter("@InspectionID", id) });
                    var grouped = new Dictionary<int, Dictionary<string, object>>();
                    foreach (DataRow row in rows.Rows)
                    {
                        int itemId = Convert.ToInt32(row["IDItem"]);
                        Dictionary<string, object> item;
                        if (!grouped.TryGetValue(itemId, out item))
                        {
                            item = new Dictionary<string, object> {
                                { "IDItem", itemId },
                                { "ItemLabel", row["ItemLabel"] == DBNull.Value ? "" : row["ItemLabel"].ToString() },
                                { "Type", row["ItemType"] == DBNull.Value ? "" : row["ItemType"].ToString() },
                                { "Value", row["Value"] == DBNull.Value ? "" : row["Value"].ToString() },
                                { "Remark1", row["Remark1"] == DBNull.Value ? "" : row["Remark1"].ToString() },
                                { "Remark2", row["Remark2"] == DBNull.Value ? "" : row["Remark2"].ToString() },
                                { "IsAnomali", row["IsAnomali"] != DBNull.Value && Convert.ToBoolean(row["IsAnomali"]) },
                                { "DisplayOrder", row["DisplayOrder"] == DBNull.Value ? 0 : Convert.ToInt32(row["DisplayOrder"]) },
                                { "Values", new Dictionary<string, object>() },
                                { "RepeatValues", new List<Dictionary<string, object>>() }
                            };
                            grouped.Add(itemId, item);
                        }
                        if (row["FieldName"] != DBNull.Value)
                        {
                            if (String.Equals(Convert.ToString(item["Type"]), "REPEAT", StringComparison.OrdinalIgnoreCase))
                            {
                                int objectIndex = row["ObjectIndex"] == DBNull.Value ? 0 : Convert.ToInt32(row["ObjectIndex"]);
                                var repeatRows = (List<Dictionary<string, object>>)item["RepeatValues"];
                                var repeatRow = repeatRows.FirstOrDefault(x => Convert.ToInt32(x["ObjectIndex"]) == objectIndex);
                                if (repeatRow == null) { repeatRow = new Dictionary<string, object> { { "ObjectIndex", objectIndex }, { "Values", new Dictionary<string, object>() } }; repeatRows.Add(repeatRow); }
                                ((Dictionary<string, object>)repeatRow["Values"])[row["FieldName"].ToString()] = row["FieldValue"] == DBNull.Value ? "" : row["FieldValue"].ToString();
                            }
                            else ((Dictionary<string, object>)item["Values"])[row["FieldName"].ToString()] = row["FieldValue"] == DBNull.Value ? "" : row["FieldValue"].ToString();
                        }
                    }
                    var record = new Dictionary<string, object>();
                    foreach (DataColumn col in headers.Columns)
                        record[col.ColumnName] = header[col] == DBNull.Value ? null : header[col];
                    record["Items"] = grouped.Values.OrderBy(x => Convert.ToInt32(x["DisplayOrder"])).ToList();

                    if (String.Equals(GF.GetString(header["InspectionMode"]), "BATCH", StringComparison.OrdinalIgnoreCase))
                    {
                        DataTable returnedPoints = br.EQueryP(@"
SELECT TP.SeqNo AS InspectionPointTransactionID,TP.ClientPointID,TP.InspectionPointID,
       TP.PointCode,TP.PointName,
       TP.ScheduleTime,TP.InspectionDateTime,TP.Status,TP.AbnormalRemark,ISNULL(P.IsNormalAbnormalRequired,0) IsNormalAbnormalRequired,
       P.PointObjectType,
       P.PointDescription,P.MapID,P.MapX,P.MapY,
       P.ShapeType,P.SvgPathData,P.ShapeAttributes,P.StrokeWidth
FROM dbo.PIP_T_InspectionPoint TP
LEFT JOIN dbo.PIP_M_InspectionPoint P ON P.InspectionPointID=TP.InspectionPointID
WHERE TP.InspectionID=@InspectionID
ORDER BY ISNULL(P.DisplayOrder,0),TP.PointCode",
                            new SqlParameter[] { new SqlParameter("@InspectionID", id) });
                        DataTable returnedPointItems = br.EQueryP(@"
SELECT R.InspectionPointSeqNo AS InspectionPointTransactionID,R.IDItem,R.ItemLabel,R.ItemType,R.Value,
       R.Remark1,R.Remark2,R.IsAnomali,R.DisplayOrder,V.ObjectIndex,V.FieldName,V.Value AS FieldValue
FROM dbo.PIP_T_InspectionResult R
LEFT JOIN dbo.PIP_T_InspectionResultValue V ON V.InspectionID=R.InspectionID AND V.InspectionResultSeqNo=R.SeqNo
WHERE R.InspectionID=@InspectionID AND R.InspectionPointSeqNo IS NOT NULL
ORDER BY R.InspectionPointSeqNo,R.DisplayOrder,V.FieldName",
                            new SqlParameter[] { new SqlParameter("@InspectionID", id) });
                        var pointGroups = new Dictionary<long, Dictionary<int, Dictionary<string, object>>>();
                        foreach (DataRow pointItemRow in returnedPointItems.Rows)
                        {
                            long pointTransactionID = Convert.ToInt64(pointItemRow["InspectionPointTransactionID"]);
                            int itemID = Convert.ToInt32(pointItemRow["IDItem"]);
                            if (!pointGroups.ContainsKey(pointTransactionID))
                                pointGroups[pointTransactionID] = new Dictionary<int, Dictionary<string, object>>();
                            Dictionary<string, object> pointItem;
                            if (!pointGroups[pointTransactionID].TryGetValue(itemID, out pointItem))
                            {
                                pointItem = new Dictionary<string, object> {
                                    { "IDItem", itemID },
                                    { "ItemLabel", GF.GetString(pointItemRow["ItemLabel"]) },
                                    { "Type", GF.GetString(pointItemRow["ItemType"]) },
                                    { "Value", GF.GetString(pointItemRow["Value"]) },
                                    { "Remark1", GF.GetString(pointItemRow["Remark1"]) },
                                    { "Remark2", GF.GetString(pointItemRow["Remark2"]) },
                                    { "IsAnomali", pointItemRow["IsAnomali"] != DBNull.Value && Convert.ToBoolean(pointItemRow["IsAnomali"]) },
                                    { "DisplayOrder", pointItemRow["DisplayOrder"] == DBNull.Value ? 0 : Convert.ToInt32(pointItemRow["DisplayOrder"]) },
                                    { "Values", new Dictionary<string, object>() },
                                    { "RepeatValues", new List<Dictionary<string, object>>() }
                                };
                                pointGroups[pointTransactionID].Add(itemID, pointItem);
                            }
                            if (pointItemRow["FieldName"] != DBNull.Value)
                            {
                                if (String.Equals(Convert.ToString(pointItem["Type"]), "REPEAT", StringComparison.OrdinalIgnoreCase))
                                {
                                    int objectIndex = pointItemRow["ObjectIndex"] == DBNull.Value ? 0 : Convert.ToInt32(pointItemRow["ObjectIndex"]);
                                    var repeatRows = (List<Dictionary<string, object>>)pointItem["RepeatValues"];
                                    var repeatRow = repeatRows.FirstOrDefault(x => Convert.ToInt32(x["ObjectIndex"]) == objectIndex);
                                    if (repeatRow == null) { repeatRow = new Dictionary<string, object> { { "ObjectIndex", objectIndex }, { "Values", new Dictionary<string, object>() } }; repeatRows.Add(repeatRow); }
                                    ((Dictionary<string, object>)repeatRow["Values"])[GF.GetString(pointItemRow["FieldName"])] = GF.GetString(pointItemRow["FieldValue"]);
                                }
                                else ((Dictionary<string, object>)pointItem["Values"])[GF.GetString(pointItemRow["FieldName"])] = GF.GetString(pointItemRow["FieldValue"]);
                            }
                        }

                        var returnedPointList = new List<Dictionary<string, object>>();
                        foreach (DataRow pointRow in returnedPoints.Rows)
                        {
                            long pointTransactionID = Convert.ToInt64(pointRow["InspectionPointTransactionID"]);
                            returnedPointList.Add(new Dictionary<string, object> {
                                { "InspectionPointTransactionID", Convert.ToInt64(pointRow["InspectionPointTransactionID"]) },
                                { "ClientPointID", GF.GetString(pointRow["ClientPointID"]) },
                
                                { "InspectionPointID", pointRow["InspectionPointID"] == DBNull.Value ? -(returnedPointList.Count + 1) : Convert.ToInt64(pointRow["InspectionPointID"]) },
                                { "ScheduleTime", GF.GetString(pointRow["ScheduleTime"]) },
                                { "PointCode", GF.GetString(pointRow["PointCode"]) },
                                { "PointName", GF.GetString(pointRow["PointName"]) },
                                { "AbnormalRemark", GF.GetString(pointRow["AbnormalRemark"]) },
                                { "PointCondition", String.IsNullOrWhiteSpace(GF.GetString(pointRow["AbnormalRemark"])) ? (String.Equals(GF.GetString(pointRow["Status"]), "DONE", StringComparison.OrdinalIgnoreCase) || String.Equals(GF.GetString(pointRow["Status"]), "ABNORMAL", StringComparison.OrdinalIgnoreCase) ? "NORMAL" : "") : "ABNORMAL" },
                                { "IsNormalAbnormalRequired", pointRow["IsNormalAbnormalRequired"] != DBNull.Value && Convert.ToBoolean(pointRow["IsNormalAbnormalRequired"]) },
                                { "PointObjectType", GF.GetString(pointRow["PointObjectType"]) },
                                { "PointDescription", GF.GetString(pointRow["PointDescription"]) },
                                { "MapID", pointRow["MapID"] == DBNull.Value ? 0 : Convert.ToInt64(pointRow["MapID"]) },
                                { "MapX", pointRow["MapX"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(pointRow["MapX"]) },
                                { "MapY", pointRow["MapY"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(pointRow["MapY"]) },
                                { "ShapeType", GF.GetString(pointRow["ShapeType"]) },
                                { "SvgPathData", GF.GetString(pointRow["SvgPathData"]) },
                                { "ShapeAttributes", GF.GetString(pointRow["ShapeAttributes"]) },
                                { "StrokeWidth", pointRow["StrokeWidth"] == DBNull.Value ? 1.5m : Convert.ToDecimal(pointRow["StrokeWidth"]) },
                                { "InspectionDateTime", pointRow["InspectionDateTime"] == DBNull.Value ? "" : Convert.ToDateTime(pointRow["InspectionDateTime"]).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) },
                                { "Status", GF.GetString(pointRow["Status"]) },
                                { "Items", pointGroups.ContainsKey(pointTransactionID) ? (object)pointGroups[pointTransactionID].Values.OrderBy(x => Convert.ToInt32(x["DisplayOrder"])).ToList() : new List<Dictionary<string, object>>() }
                            });
                        }
                        record["Points"] = returnedPointList;
                        if (String.Equals(GF.GetString(header["ScheduleSelectionMode"]), "INSPECT", StringComparison.OrdinalIgnoreCase))
                        {
                            DataTable returnedSchedules = br.EQueryP(@"
SELECT DISTINCT D.ScheduleTime,'SUBMITTED' ScheduleStatus,I.SubmittedDate
FROM dbo.PIP_T_Inspection I
JOIN dbo.PIP_M_InspectionTypeDetail D
  ON D.InspectionTypeCode=I.InspectionTypeCode
 AND D.InspectionTypeDetailCode=I.InspectionTypeDetailCode
WHERE I.InspectionID=@InspectionID
ORDER BY D.ScheduleTime",
                                new SqlParameter[] { new SqlParameter("@InspectionID", id) });
                            record["Schedules"] = returnedSchedules.AsEnumerable().Select(row => new
                            {
                                ScheduleTime = GF.GetString(row["ScheduleTime"]),
                                ScheduleStatus = GF.GetString(row["ScheduleStatus"]),
                                SubmittedDate = row["SubmittedDate"] == DBNull.Value ? "" :
                                    Convert.ToDateTime(row["SubmittedDate"]).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture)
                            }).ToList();
                            record["ActiveScheduleTime"] = returnedSchedules.Rows.Count > 0
                                ? GF.GetString(returnedSchedules.Rows[0]["ScheduleTime"]) : "";
                        }
                    }

                    DataTable meta = br.EQueryP(@"
SELECT T.IDTemplate, T.TemplateNo, T.TemplateName, T.SectionID, T.InspectionTypeCode,
       V.IDVersion, V.Version, V.StatusOption, ISNULL(V.PhotoRequirement,'NONE') PhotoRequirement, ISNULL(V.SummarySampleText,'') SummarySampleText, ISNULL(V.IsSummaryRequired,1) VersionIsSummaryRequired, ISNULL(V.IsFollowUpRequired,1) VersionIsFollowUpRequired, V.IsRemark1Required VersionIsRemark1Required, V.Remark1Text VersionRemark1Text, V.IsRemark2Required VersionIsRemark2Required, V.Remark2Text VersionRemark2Text, V.RemarkRequiredOptions VersionRemarkRequiredOptions
FROM dbo.PIP_M_CheckListWOPM T
JOIN dbo.PIP_M_CheckListWOPM_Version V ON V.IDTemplate=T.IDTemplate
WHERE T.IDTemplate=@IDTemplate AND V.IDVersion=@IDVersion AND ISNULL(T.TemplateType,'W')='I'",
                        new SqlParameter[] {
new SqlParameter("@IDTemplate", Convert.ToInt32(header["IDTemplate"])),
                            new SqlParameter("@IDVersion", Convert.ToInt32(header["IDVersion"]))
                        });
                    if (meta.Rows.Count > 0)
                    {
                        DataRow m = meta.Rows[0];
                        DataTable templateItems = br.EQueryP(@"
SELECT S.IDSection, S.SectionName, S.DisplayOrder AS SectionOrder,
       I.IDItem, I.IDSubSection, ISNULL(SS.SubSectionName,'') AS SubSectionName,
       ISNULL(SS.DisplayOrder,0) AS SubSectionOrder,
       I.ItemLabel, I.ItemType, ISNULL(I.OptionList,'') OptionList,
       I.MinValue, I.MaxValue, ISNULL(I.Unit,'') Unit, ISNULL(I.ShowUnitInRange,0) ShowUnitInRange, I.IsValueRequired,
       I.IsRemark1Required, I.IsRemark2Required, I.IsRemark1Mandatory, I.IsRemark2Mandatory, I.Remark1Text, I.Remark2Text, I.IsUseDefaultRemark1, I.IsUseDefaultRemark2, ISNULL(I.RemarkRequiredOptions,'') RemarkRequiredOptions, I.DisplayOrder AS ItemOrder, V.StatusOption,
       I.ModelCode, I.MinTolerance, I.MaxTolerance, I.IsToleranceRequired
FROM dbo.PIP_M_CheckListWOPM_Section S
JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDSection=S.IDSection
LEFT JOIN dbo.PIP_M_CheckListWOPM_SubSection SS ON SS.IDSubSection=I.IDSubSection
JOIN dbo.PIP_M_CheckListWOPM_Version V ON V.IDVersion=S.IDVersion
WHERE V.IDVersion=@IDVersion
ORDER BY S.DisplayOrder,
         CASE WHEN ISNULL(I.IDSubSection,0)=0 THEN I.DisplayOrder ELSE SS.DisplayOrder END,
         I.DisplayOrder",
                            new SqlParameter[] {
new SqlParameter("@IDVersion", Convert.ToInt32(header["IDVersion"])) });
                        DataTable templateGroups = br.EQueryP(@"
SELECT G.IDItem, G.GroupName, G.FieldList, G.Unit, G.DisplayOrder
FROM dbo.PIP_M_CheckListWOPM_ItemGroup G
JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=G.IDItem
JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
WHERE S.IDVersion=@IDVersion
ORDER BY G.DisplayOrder",
                            new SqlParameter[] {
new SqlParameter("@IDVersion", Convert.ToInt32(header["IDVersion"])) });
                        DataTable templateRepeatConfig = br.EQueryP(@"
SELECT R.IDItem,R.RepeatMode,R.ColumnCount,R.ObjectLabel,R.CountMode,R.FixedCount,R.MinCount,R.MaxCount,R.IsCalculateVarMtd,R.VarianceFactor,R.VarianceFactorLabel
FROM dbo.PIP_M_CheckListWOPM_ItemRepeat R
JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=R.IDItem
JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
WHERE S.IDVersion=@IDVersion",
                            new SqlParameter[] { new SqlParameter("@IDVersion", Convert.ToInt32(header["IDVersion"])) });
                        DataTable templateRepeatFields = br.EQueryP(@"
SELECT F.IDItem,F.IDRepeat,F.FieldLabel,F.FieldType,F.OptionList,F.Unit,F.MinValue,F.MaxValue,
       F.MinInclusive,F.MaxInclusive,F.IsRequired,F.GroupName,F.DisplayOrder
FROM dbo.PIP_M_CheckListWOPM_ItemRepeatField F
JOIN dbo.PIP_M_CheckListWOPM_Item I ON I.IDItem=F.IDItem
JOIN dbo.PIP_M_CheckListWOPM_Section S ON S.IDSection=I.IDSection
WHERE S.IDVersion=@IDVersion
ORDER BY F.IDItem,F.DisplayOrder,F.IDRepeat",
                            new SqlParameter[] { new SqlParameter("@IDVersion", Convert.ToInt32(header["IDVersion"])) });

                        var sections = templateItems.AsEnumerable()
                            .GroupBy(row => new
                            {
                                IDSection = Convert.ToInt32(row["IDSection"]),
                                SectionName = row["SectionName"].ToString(),
                                SectionOrder = Convert.ToInt32(row["SectionOrder"])
                            })
                            .OrderBy(group => group.Key.SectionOrder)
                            .Select(group => new
                            {
                                idSection = group.Key.IDSection,
                                sectionName = group.Key.SectionName,
                                items = group.Select(itemRow =>
                                {
                                    string itemType = itemRow["ItemType"].ToString();
                                    string optionList = itemType == "OPTION"
                                        ? (String.IsNullOrEmpty(itemRow["OptionList"].ToString())
                                            ? itemRow["StatusOption"].ToString() : itemRow["OptionList"].ToString())
                                        : "";
                                    var itemGroups = templateGroups.AsEnumerable()
                                        .Where(g => g["IDItem"].ToString() == itemRow["IDItem"].ToString())
                                        .OrderBy(g => g["DisplayOrder"])
                                        .Select(g => new
                                        {
                                            groupName = g["GroupName"].ToString(),
                                            fieldList = g["FieldList"].ToString(),
                                            unit = g["Unit"].ToString()
                                        }).ToList();
                                    int repeatItemId = Convert.ToInt32(itemRow["IDItem"]);
                                    DataRow repeatConfigRow = templateRepeatConfig.AsEnumerable()
                                        .FirstOrDefault(row => Convert.ToInt32(row["IDItem"]) == repeatItemId);
                                    var itemRepeatFields = BuildInspectionRepeatFields(templateRepeatFields, repeatItemId);
                                    return new
                                    {
                                        idItem = Convert.ToInt32(itemRow["IDItem"]),
                                        idSubSection = itemRow["IDSubSection"] == DBNull.Value ? 0 : Convert.ToInt32(itemRow["IDSubSection"]),
                                        subSectionName = itemRow["SubSectionName"] == DBNull.Value ? "" : itemRow["SubSectionName"].ToString(),
                                        subSectionOrder = itemRow["SubSectionOrder"] == DBNull.Value ? 0 : Convert.ToInt32(itemRow["SubSectionOrder"]),
                                        itemOrder = itemRow["ItemOrder"] == DBNull.Value ? 0 : Convert.ToInt32(itemRow["ItemOrder"]),
                                        label = itemRow["ItemLabel"].ToString(),
                                        type = itemType,
                                        optionList = optionList,
                                        min = itemRow["MinValue"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(itemRow["MinValue"]),
                                        max = itemRow["MaxValue"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(itemRow["MaxValue"]),
                                        unit = itemRow["Unit"].ToString(),
                                        showUnitInRange = Convert.ToBoolean(itemRow["ShowUnitInRange"]),
                                        isValueRequired = Convert.ToBoolean(itemRow["IsValueRequired"]),

                                        versionIsRemark1Required = Convert.ToBoolean(m["VersionIsRemark1Required"]),
                                        versionIsRemark2Required = Convert.ToBoolean(m["VersionIsRemark2Required"]),
                                        versionRemark1Text = GF.GetString(m["VersionRemark1Text"]),
                                        versionRemark2Text = GF.GetString(m["VersionRemark2Text"]),
                                        isRemark1Required = Convert.ToBoolean(m["VersionIsRemark1Required"]) && (Convert.ToBoolean(itemRow["IsUseDefaultRemark1"]) || Convert.ToBoolean(itemRow["IsRemark1Required"])),
                                        isRemark2Required = Convert.ToBoolean(m["VersionIsRemark2Required"]) && (Convert.ToBoolean(itemRow["IsUseDefaultRemark2"]) || Convert.ToBoolean(itemRow["IsRemark2Required"])),
                                        isRemark1Mandatory = Convert.ToBoolean(itemRow["IsRemark1Mandatory"]),
                                        isRemark2Mandatory = Convert.ToBoolean(itemRow["IsRemark2Mandatory"]),
                                        remark1Text = Convert.ToBoolean(itemRow["IsUseDefaultRemark1"]) ? GF.GetString(m["VersionRemark1Text"]) : (itemRow["Remark1Text"] == DBNull.Value ? "Remark" : itemRow["Remark1Text"].ToString()),
                                        remark2Text = Convert.ToBoolean(itemRow["IsUseDefaultRemark2"]) ? GF.GetString(m["VersionRemark2Text"]) : (itemRow["Remark2Text"] == DBNull.Value ? "Remark" : itemRow["Remark2Text"].ToString()),
                                        remarkRequiredOptions = !(Convert.ToBoolean(m["VersionIsRemark1Required"]) || Convert.ToBoolean(m["VersionIsRemark2Required"])) ? new string[0] : (String.IsNullOrWhiteSpace(GF.GetString(m["VersionRemarkRequiredOptions"])) ? new string[0] : GF.GetString(m["VersionRemarkRequiredOptions"]).Split(';')),
                                        photoAfterRequiredOptions = String.IsNullOrWhiteSpace(GF.GetString(itemRow["RemarkRequiredOptions"])) ? new string[0] : GF.GetString(itemRow["RemarkRequiredOptions"]).Split(';'),
                                        isToleranceRequired = itemRow["IsToleranceRequired"] != DBNull.Value && Convert.ToBoolean(itemRow["IsToleranceRequired"]),
                                        mintol = itemRow["MinTolerance"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(itemRow["MinTolerance"]),
                                        maxtol = itemRow["MaxTolerance"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(itemRow["MaxTolerance"]),
                                        modelcode = itemRow["ModelCode"] == DBNull.Value ? "" : itemRow["ModelCode"].ToString(),
                                        groups = itemGroups.Count > 0 ? itemGroups : null,
                                        repeat = itemType == "REPEAT" ? BuildInspectionRepeatConfig(repeatConfigRow) : null,
                                        repeatFields = itemType == "REPEAT" && itemRepeatFields.Count > 0 ? itemRepeatFields : null
                                    };
                                }).ToList()
                            }).ToList();
                        record["TemplateSnapshot"] = new
                        {
                            IDTemplate = Convert.ToInt32(m["IDTemplate"]),
                            IDVersion = Convert.ToInt32(m["IDVersion"]),
                            Version = m["Version"].ToString(),
                            SectionID = m["SectionID"].ToString(),
                            TemplateType = "I",
                            InspectionTypeCode = m["InspectionTypeCode"].ToString(),
                            TemplateNo = m["TemplateNo"].ToString(),
                            TemplateName = m["TemplateName"].ToString(),
                            StatusOption = m["StatusOption"].ToString(),
                            PhotoRequirement = GF.GetString(m["PhotoRequirement"]),
                            SummarySampleText = GF.GetString(m["SummarySampleText"]),
                            IsSummaryRequired = m["VersionIsSummaryRequired"] == DBNull.Value || Convert.ToBoolean(m["VersionIsSummaryRequired"]),
                            IsFollowUpRequired = m["VersionIsFollowUpRequired"] == DBNull.Value || Convert.ToBoolean(m["VersionIsFollowUpRequired"]),
                            IsRemark1Required = Convert.ToBoolean(m["VersionIsRemark1Required"]),
                            Remark1Text = GF.GetString(m["VersionRemark1Text"]),
                            IsRemark2Required = Convert.ToBoolean(m["VersionIsRemark2Required"]),
                            Remark2Text = GF.GetString(m["VersionRemark2Text"]),
                            RemarkRequiredOptions = String.IsNullOrWhiteSpace(GF.GetString(m["VersionRemarkRequiredOptions"])) ? new string[0] : GF.GetString(m["VersionRemarkRequiredOptions"]).Split(';'),
                            sections = sections
                        };
                    }
                    result.Add(record);
                }
                return new { success = true, data = result };
            }
        }



        private const int InspectionPreviewReportRetentionHours = 24;
        private const int InspectionApprovalBatchReportRetentionDays = 30;

        private static string GetInspectionApprovalBatchRoot()
        {
            string root = GF.Path_FolerView();
            if (String.IsNullOrWhiteSpace(root))
                throw new InvalidOperationException("Folder report INSPEC belum dikonfigurasi.");
            return Path.Combine(root, "InspectionApprovalBatch");
        }

        private static string GetStandardBatchSnapshotFolder(long approvalBatchId)
        {
            return GetStandardBatchSnapshotFolder(approvalBatchId, GF.DBSDatetime().Date);
        }

        private static string GetStandardBatchSnapshotFolder(long approvalBatchId, DateTime schedulerRunDate)
        {
            return Path.Combine(GetInspectionApprovalBatchRoot(), "XLSX",
                schedulerRunDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
                approvalBatchId.ToString(CultureInfo.InvariantCulture));
        }

        private static string GetScheduledChiefZipFolder()
        {
            return Path.Combine(GetInspectionApprovalBatchRoot(), "ZIP");
        }

        // Build a ZIP containing only this Preview's report files in ViewTmp\\<NIK>.
        private static string CreateInspectionReportZip(IEnumerable<string> reportPaths,
            string previewFolder, string zipFileName)
        {
            List<string> sourcePaths = (reportPaths ?? Enumerable.Empty<string>())
                .Where(path => !String.IsNullOrWhiteSpace(path) && File.Exists(path))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (sourcePaths.Count == 0)
                throw new InvalidOperationException("Tidak ada file XLSX yang tersedia untuk dimasukkan ke ZIP.");

            string zipRoot = Path.GetFullPath(previewFolder);
            if (!String.Equals(Path.GetDirectoryName(zipRoot),
                Path.GetFullPath(GF.Path_FolerView()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Folder ZIP Preview NIK tidak valid.");
            if (!Directory.Exists(zipRoot))
                Directory.CreateDirectory(zipRoot);

            string uniqueId = Guid.NewGuid().ToString("N");
            string stagingFolder = Path.Combine(zipRoot, "_stage_" + uniqueId);
            string safeZipName = Path.GetFileName(zipFileName ?? String.Empty);
            if (String.IsNullOrWhiteSpace(safeZipName) ||
                !String.Equals(Path.GetExtension(safeZipName), ".zip", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Nama file ZIP Preview tidak valid.");
            string zipPath = Path.Combine(zipRoot,
                Path.GetFileNameWithoutExtension(safeZipName) + "_" + uniqueId.Substring(0, 8) + ".zip");
            Directory.CreateDirectory(stagingFolder);

            try
            {
                var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int copiedCount = 0;
                foreach (string sourcePath in sourcePaths)
                {
                    if (!File.Exists(sourcePath))
                        continue;

                    string entryName = Path.GetFileName(sourcePath);
                    string extension = Path.GetExtension(entryName);
                    string baseName = Path.GetFileNameWithoutExtension(entryName);
                    int suffix = 2;
                    while (!usedNames.Add(entryName))
                        entryName = baseName + "_" + (suffix++).ToString(CultureInfo.InvariantCulture) + extension;

                    File.Copy(sourcePath, Path.Combine(stagingFolder, entryName), false);
                    copiedCount++;
                }

                if (copiedCount == 0)
                    throw new InvalidOperationException("File XLSX report tidak ditemukan saat membuat ZIP.");

                ZipFile.CreateFromDirectory(stagingFolder, zipPath, CompressionLevel.Fastest, false);
                return zipPath;
            }
            catch
            {
                try { if (File.Exists(zipPath)) File.Delete(zipPath); }
                catch { }
                throw;
            }
            finally
            {
                try
                {
                    if (Directory.Exists(stagingFolder))
                        Directory.Delete(stagingFolder, true);
                }
                catch (Exception cleanupError)
                {
                    System.Diagnostics.Trace.TraceWarning(
                        "Inspection Preview ZIP staging cleanup skipped: " + cleanupError.Message);
                }
            }
        }

        private static string RegisterInspectionReportDownload(string filePath, string fileName,
            bool deleteAfterDownload)
        {
            string token = Guid.NewGuid().ToString("N");
            HttpContext.Current.Session["InspectionReport_" + token] = filePath;
            HttpContext.Current.Session["InspectionReportName_" + token] = Path.GetFileName(fileName);
            HttpContext.Current.Session["InspectionReportDeleteAfterDownload_" + token] = deleteAfterDownload;
            return VirtualPathUtility.ToAbsolute("~/Secure/inspection.aspx?download=" + token);
        }

        private static void TryDeleteScheduledChiefZipLock(string lockPath)
        {
            try
            {
                if (!File.Exists(lockPath))
                    return;

                // Probe the lock exclusively. If a download still owns it, opening
                // this file throws IOException and the active download is left alone.
                using (var probe = new FileStream(lockPath, FileMode.Open,
                    FileAccess.ReadWrite, FileShare.None))
                {
                }

                if (File.Exists(lockPath))
                    File.Delete(lockPath);
            }
            catch (IOException)
            {
                // Active download: keep its lock file.
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning(
                    "Scheduled Chief ZIP lock cleanup skipped for " +
                    lockPath + ": " + ex.Message);
            }
        }

        private static void CleanupScheduledChiefZipFiles()
        {
            try
            {
                string zipRoot = GetScheduledChiefZipFolder();
                if (!Directory.Exists(zipRoot))
                    Directory.CreateDirectory(zipRoot);

                // Keep recent downloads available; remove only ZIP files older than 24 hours.
                DateTime cutoffUtc = DateTime.UtcNow.AddHours(-24);
                foreach (string file in Directory.GetFiles(zipRoot, "*.zip"))
                {
                    FileStream zipLease = null;
                    string lockPath = file + ".lock";
                    bool deleted = false;
                    try
                    {
                        FileInfo info = new FileInfo(file);
                        if (!info.Exists || info.LastWriteTimeUtc >= cutoffUtc)
                            continue;

                        // An active download owns this exclusive lease. Skip it rather than
                        // deleting a file while IIS is transmitting it.
                        zipLease = new FileStream(lockPath, FileMode.OpenOrCreate,
                            FileAccess.ReadWrite, FileShare.None);

                        if (File.Exists(file))
                            File.Delete(file);
                        deleted = !File.Exists(file);
                    }
                    catch (IOException ex)
                    {
                        System.Diagnostics.Trace.TraceWarning(
                            "Scheduled Chief ZIP cleanup skipped (file is in use) for " +
                            file + ": " + ex.Message);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Trace.TraceWarning(
                            "Scheduled Chief ZIP cleanup skipped for " + file + ": " + ex.Message);
                    }
                    finally
                    {
                        if (zipLease != null)
                            zipLease.Dispose();
                    }

                    if (deleted)
                        TryDeleteScheduledChiefZipLock(lockPath);
                }

                // Also remove stale locks for recent ZIPs and orphan locks whose ZIP
                // no longer exists. An active download keeps the lock exclusively open,
                // so it cannot be removed by this sweep.
                foreach (string lockPath in Directory.GetFiles(zipRoot, "*.zip.lock"))
                    TryDeleteScheduledChiefZipLock(lockPath);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning(
                    "Scheduled Chief ZIP cleanup failed: " + ex.Message);
            }
        }

        private static bool IsLegacyGeneratedInspectionExportFolder(string folderPath, string exportRoot)
        {
            if (String.IsNullOrWhiteSpace(folderPath) || String.IsNullOrWhiteSpace(exportRoot))
                return false;

            string fullFolder = Path.GetFullPath(folderPath).TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullRoot = Path.GetFullPath(exportRoot).TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string parent = Path.GetDirectoryName(fullFolder);
            if (!String.Equals(parent, fullRoot, StringComparison.OrdinalIgnoreCase))
                return false;

            // Legacy exports used one [NIK]timestamp_GUID8 directory per generated workbook.
            return System.Text.RegularExpressions.Regex.IsMatch(
                Path.GetFileName(fullFolder),
                @"^\[[^\]]{1,40}\].*_[0-9A-Fa-f]{8}$",
                System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        }

        private static void TryDeleteEmptyInspectionExportFolder(string generatedFilePath)
        {
            try
            {
                if (String.IsNullOrWhiteSpace(generatedFilePath)) return;
                string exportRoot = GF.Path_FolerView();
                if (String.IsNullOrWhiteSpace(exportRoot)) return;

                string folder = Path.GetDirectoryName(Path.GetFullPath(generatedFilePath));
                if (!IsLegacyGeneratedInspectionExportFolder(folder, exportRoot) ||
                    !Directory.Exists(folder))
                    return;

                if (Directory.GetFileSystemEntries(folder).Length == 0)
                    Directory.Delete(folder, false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning(
                    "Inspection report export-folder cleanup skipped: " + ex.Message);
            }
        }

        private static string SafeInspectionPreviewFolderSegment(string value)
        {
            string clean = System.Text.RegularExpressions.Regex.Replace(
                (value ?? String.Empty).Trim(), @"[\\/:*?""<>|\x00-\x1F]", "_")
                .Trim().Trim('.');
            if (clean.Length == 0) clean = "USER";
            return clean.Substring(0, Math.Min(40, clean.Length));
        }

        private static string GetInspectionPreviewFolderPath(string employeeId)
        {
            string exportRoot = GF.Path_FolerView();
            if (String.IsNullOrWhiteSpace(exportRoot))
                throw new InvalidOperationException("Folder report INSPEC belum dikonfigurasi.");

            string fullRoot = Path.GetFullPath(exportRoot).TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string userFolderName = SafeInspectionPreviewFolderSegment(employeeId);
            string userFolder = Path.GetFullPath(Path.Combine(fullRoot, userFolderName))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (!String.Equals(Path.GetDirectoryName(userFolder), fullRoot,
                StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(Path.GetFileName(userFolder), userFolderName,
                StringComparison.Ordinal))
                throw new InvalidOperationException("Folder Preview NIK tidak valid.");

            return userFolder;
        }

        // Before every manual Preview, completely clear this employee's ViewTmp folder.
        // This intentionally removes all files and subfolders, regardless of which feature created them.
        // The NIK folder itself is retained; scheduler snapshots live outside this folder.
        private static void ClearInspectionPreviewFilesForEmployee(string employeeId)
        {
            string userFolder = GetInspectionPreviewFolderPath(employeeId);

            try
            {
                if (!Directory.Exists(userFolder))
                {
                    Directory.CreateDirectory(userFolder);
                    return;
                }

                ClearInspectionPreviewDirectoryContents(userFolder);
            }
            catch (Exception cleanupError)
            {
                System.Diagnostics.Trace.TraceError(
                    "Inspection Preview folder cleanup failed. EmployeeID={0}; Folder={1}; Error={2}",
                    employeeId, userFolder, cleanupError);

                throw new InvalidOperationException(
                    "Gagal membersihkan seluruh isi folder Preview untuk NIK " +
                    SafeInspectionPreviewFolderSegment(employeeId) +
                    ". Pastikan tidak ada file yang sedang digunakan dan akun IIS memiliki izin menghapus file.",
                    cleanupError);
            }
        }

        // Delete all contents recursively without following directory junctions/symlinks
        // outside the employee folder. Reparse-point entries are removed as links only.
        private static void ClearInspectionPreviewDirectoryContents(string folderPath)
        {
            foreach (string file in Directory.GetFiles(folderPath))
                File.Delete(file);

            foreach (string childFolder in Directory.GetDirectories(folderPath))
            {
                FileAttributes attributes = File.GetAttributes(childFolder);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                {
                    Directory.Delete(childFolder, false);
                    continue;
                }

                ClearInspectionPreviewDirectoryContents(childFolder);
                Directory.Delete(childFolder, false);
            }
        }

        private static void CleanupStaleInspectionExportFolders()
        {
            try
            {
                string exportRoot = GF.Path_FolerView();
                if (String.IsNullOrWhiteSpace(exportRoot)) return;
                string fullRoot = Path.GetFullPath(exportRoot).TrimEnd(
                    Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (!Directory.Exists(fullRoot)) return;

                DateTime cutoffUtc = DateTime.UtcNow.AddHours(-InspectionPreviewReportRetentionHours);
                foreach (string folder in Directory.GetDirectories(fullRoot))
                {
                    try
                    {
                        if (Directory.GetDirectories(folder).Length != 0)
                            continue;

                        string[] files = Directory.GetFiles(folder);
                        if (IsLegacyGeneratedInspectionExportFolder(folder, fullRoot))
                        {
                            // Remove abandoned folders created by the old [NIK]time_GUID layout.
                            if (files.Any(file => !String.Equals(
                                Path.GetExtension(file), ".xlsx", StringComparison.OrdinalIgnoreCase)))
                                continue;

                            DateTime newestWriteUtc = Directory.GetLastWriteTimeUtc(folder);
                            foreach (string file in files)
                            {
                                DateTime fileWriteUtc = File.GetLastWriteTimeUtc(file);
                                if (fileWriteUtc > newestWriteUtc) newestWriteUtc = fileWriteUtc;
                            }
                            if (newestWriteUtc >= cutoffUtc) continue;

                            foreach (string file in files)
                                File.Delete(file);

                            if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0)
                                Directory.Delete(folder, false);
                            continue;
                        }

                        // New layout: ViewTmp\\<NIK>\\<report>.xlsx.
                        // Only delete XLSX files carrying this generator's own marker and older than 24h.
                        // The NIK directory itself is shared/reused and must never be removed.
                        foreach (string file in files)
                        {
                            string fileName = Path.GetFileName(file);
                            if (!System.Text.RegularExpressions.Regex.IsMatch(
                                fileName,
                                @"__INSPEC_[0-9]{17}_[0-9A-Fa-f]{8}\.xlsx$",
                                System.Text.RegularExpressions.RegexOptions.IgnoreCase |
                                System.Text.RegularExpressions.RegexOptions.CultureInvariant))
                                continue;

                            if (File.GetLastWriteTimeUtc(file) < cutoffUtc)
                                File.Delete(file);
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Trace.TraceWarning(
                            "Stale Inspection export cleanup skipped for " + folder + ": " + ex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning(
                    "Stale Inspection export cleanup failed: " + ex.Message);
            }
        }

        private static void CleanupExpiredScheduledChiefFailureReports()
        {
            try
            {
                string failureRoot = Path.Combine(GetInspectionApprovalBatchRoot(), "XLSX", "Failure");
                if (!Directory.Exists(failureRoot)) return;

                DateTime cutoffDate = GF.DBSDatetime().Date.AddDays(-InspectionApprovalBatchReportRetentionDays);
                foreach (string dateFolder in Directory.GetDirectories(failureRoot))
                {
                    DateTime folderDate;
                    if (!DateTime.TryParseExact(Path.GetFileName(dateFolder), "yyyyMMdd",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out folderDate) ||
                        folderDate.Date >= cutoffDate.Date)
                        continue;

                    try { Directory.Delete(dateFolder, true); }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Trace.TraceWarning(
                            "Expired Scheduled Chief failure XLSX cleanup skipped for " +
                            dateFolder + ": " + ex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning(
                    "Scheduled Chief failure XLSX cleanup failed: " + ex.Message);
            }
        }

        private static void CleanupExpiredInspectionApprovalBatchSnapshots(long preserveBatchId)
        {
            try
            {
                string xlsxRoot = Path.Combine(GetInspectionApprovalBatchRoot(), "XLSX");
                if (!Directory.Exists(xlsxRoot)) return;

                DateTime cutoffDate = GF.DBSDatetime().Date.AddDays(-InspectionApprovalBatchReportRetentionDays);
                foreach (string dateFolder in Directory.GetDirectories(xlsxRoot))
                {
                    string folderName = Path.GetFileName(dateFolder);
                    DateTime folderDate;
                    if (!DateTime.TryParseExact(folderName, "yyyyMMdd",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out folderDate))
                        continue;

                    if (folderDate.Date >= cutoffDate.Date) continue;

                    try
                    {
                        // Only date folders created by this scheduler are eligible.
                        // A date folder is removed as a unit so its ApprovalBatchID subfolders
                        // and all XLSX snapshots are cleaned together.
                        Directory.Delete(dateFolder, true);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Trace.TraceWarning(
                            "Expired Inspection XLSX date-folder cleanup skipped for " +
                            dateFolder + ": " + ex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                // Cleanup must never block Preview, batch creation, or the scheduled Chief job.
                System.Diagnostics.Trace.TraceWarning(
                    "Expired Inspection XLSX cleanup failed: " + ex.Message);
            }
        }

        private static void CleanupInspectionReportStorage(long preserveBatchId)
        {
            CleanupStaleInspectionExportFolders();
            CleanupExpiredInspectionApprovalBatchSnapshots(preserveBatchId);
        }

        private static string SafeBatchReportSegment(string value)
        {
            string clean = System.Text.RegularExpressions.Regex.Replace(
                (value ?? "").Trim(), @"[\\/:*?""<>|\x00-\x1F]", "_").Trim().Trim('.');
            return clean.Length == 0 ? "TYPE" : clean.Substring(0, Math.Min(40, clean.Length));
        }

        private static void WriteReportErrorsLog(
            string processMode, long approvalBatchId, string batchNo, string inspectionTypeCode,
            string inspectionIds, Exception error)
        {
            try
            {
                HttpContext context = HttpContext.Current;
                if (context == null || context.Server == null)
                    throw new InvalidOperationException("ASP.NET context is unavailable for report error logging.");

                string appDataPath = context.Server.MapPath("~/App_Data");
                if (String.IsNullOrWhiteSpace(appDataPath))
                    throw new InvalidOperationException("App_Data path could not be resolved.");

                Directory.CreateDirectory(appDataPath);
                DateTime jakartaNow = TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.UtcNow,
                    TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"));

                string entry = String.Format(
                    CultureInfo.InvariantCulture,
                    "===== {0:yyyy-MM-dd HH:mm:ss.fff} WIB (Asia/Jakarta) ====={1}ProcessMode: {2}{1}ApprovalBatchID: {3}{1}BatchNo: {4}{1}InspectionTypeCode: {5}{1}InspectionIDs: {6}{1}Error: {7}{1}{1}",
                    jakartaNow,
                    Environment.NewLine,
                    Limit(processMode, 80),
                    approvalBatchId,
                    Limit(batchNo, 80),
                    Limit(inspectionTypeCode, 80),
                    Limit(inspectionIds, 2000),
                    error == null ? "Unknown report error." : error.ToString());

                string logPath = Path.Combine(appDataPath, "reporterrors.log");
                lock (typeof(inspection))
                {
                    File.AppendAllText(logPath, entry, Encoding.UTF8);
                }
            }
            catch (Exception logError)
            {
                System.Diagnostics.Trace.TraceError(
                    "Unable to write App_Data/reporterrors.log. ReportMode={0}; BatchID={1}; Error={2}; LogError={3}",
                    processMode, approvalBatchId, error, logError);
            }
        }

        private static List<Dictionary<string, string>> GenerateStandardBatchReports(
            long approvalBatchId, string employeeId, string companyId, string locationId,
            bool createSnapshot, string processMode)
        {
            DataTable members;
            using (var br = new WAL.BR.CF())
            {
                members = br.EQueryP(@"
SELECT I.InspectionID,I.InspectionTypeCode,I.InspectionTypeName,
       I.TemplateNo,T.TemplateName,
       B.BatchNo,B.ReportSnapshotFolder,B.EmailStatus
FROM dbo.PIP_T_Inspection_ApprovalBatch B
JOIN dbo.PIP_T_Inspection I ON I.ApprovalBatchID=B.ApprovalBatchID
LEFT JOIN dbo.PIP_M_CheckListWOPM T ON T.IDTemplate=I.IDTemplate
WHERE B.ApprovalBatchID=@BatchID
  AND B.CompanyID=@CompanyID AND B.LocationID=@LocationID
ORDER BY I.InspectionTypeCode,I.InspectionID",
                    new SqlParameter[] {
                        new SqlParameter("@BatchID", approvalBatchId),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
            }
            if (members == null || members.Rows.Count == 0)
                throw new InvalidOperationException("Batch tidak memiliki inspeksi yang dapat dibuatkan report.");

            string storedSnapshotFolder = Convert.ToString(members.Rows[0]["ReportSnapshotFolder"]);
            string snapshotFolder = createSnapshot
                ? (String.IsNullOrWhiteSpace(storedSnapshotFolder)
                    ? GetStandardBatchSnapshotFolder(approvalBatchId) : storedSnapshotFolder)
                : GetInspectionPreviewFolderPath(employeeId);
            if (!Directory.Exists(snapshotFolder))
                Directory.CreateDirectory(snapshotFolder);

            var reports = new List<Dictionary<string, string>>();
            var groups = members.AsEnumerable()
                .GroupBy(row => Convert.ToString(row["InspectionTypeCode"]).Trim(),
                    StringComparer.OrdinalIgnoreCase)
                .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase);

            foreach (var group in groups)
            {
                string typeCode = group.Key;
                long[] memberIds = group.Select(row => Convert.ToInt64(row["InspectionID"]))
                    .OrderBy(id => id).ToArray();

                string reportTechnicalMessage = "";
                try
                {
                    if (String.IsNullOrWhiteSpace(typeCode))
                        throw new InvalidOperationException("InspectionTypeCode kosong pada anggota batch.");

                    string memberKey = String.Join(",", memberIds.Select(id =>
                        id.ToString(CultureInfo.InvariantCulture)).ToArray());
                    byte[] signatureBytes;
                    using (var sha = System.Security.Cryptography.SHA256.Create())
                        signatureBytes = sha.ComputeHash(Encoding.UTF8.GetBytes(memberKey));
                    string memberSignature = BitConverter.ToString(signatureBytes, 0, 8)
                        .Replace("-", "").ToLowerInvariant();
                    string prefix = "TYPE_" + SafeBatchReportSegment(typeCode) + "_" + memberSignature + "_";

                    string existingSnapshot = null;
                    if (createSnapshot && Directory.Exists(snapshotFolder))
                        existingSnapshot = Directory.GetFiles(snapshotFolder, prefix + "*.xlsx")
                            .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();

                    string reportPath = existingSnapshot;
                    string reportName = existingSnapshot == null ? "" : Path.GetFileName(existingSnapshot);

                    if (String.IsNullOrWhiteSpace(reportPath))
                    {
                        DataTable selected = new DataTable();
                        selected.Columns.Add("InspectionID", typeof(long));
                        foreach (DataRow row in group)
                            selected.Rows.Add(Convert.ToInt64(row["InspectionID"]));

                        var report = R_Report.GenerateInspectionXlsx(
                            selected, companyId, locationId, employeeId);

                        // Preserve the generator's full technical diagnostics separately
                        // from the user-friendly message used in the batch/email summary.
                        reportTechnicalMessage = report == null
                            ? "ReportFileResult is null."
                            : "Generator=R_Report.GenerateInspectionXlsx" + Environment.NewLine +
                              "Status=" + Convert.ToString(report.Status) + Environment.NewLine +
                              "Success=" + report.Success.ToString() + Environment.NewLine +
                              "FileName=" + Convert.ToString(report.FileName) + Environment.NewLine +
                              "StoragePath=" + Convert.ToString(report.StoragePath) + Environment.NewLine +
                              "FileExists=" + (!String.IsNullOrWhiteSpace(report.StoragePath) &&
                                  File.Exists(report.StoragePath)).ToString() + Environment.NewLine +
                              "Message=" + Convert.ToString(report.Message) + Environment.NewLine +
                              "TechnicalMessage:" + Environment.NewLine +
                              Convert.ToString(report.TechnicalMessage);

                        if (report == null || !report.Success ||
                            String.IsNullOrWhiteSpace(report.StoragePath) || !File.Exists(report.StoragePath))
                        {
                            string reportFailureMessage = report != null &&
                                !String.IsNullOrWhiteSpace(report.Message)
                                    ? report.Message : "R_Report gagal membuat XLSX.";

                            throw new InvalidOperationException(reportFailureMessage);
                        }

                        string generatedFileName = String.IsNullOrWhiteSpace(report.FileName)
                            ? Path.GetFileName(report.StoragePath) : Path.GetFileName(report.FileName);
                        reportName = prefix + generatedFileName;
                        reportPath = report.StoragePath;

                        if (createSnapshot || Directory.Exists(snapshotFolder))
                        {
                            if (!Directory.Exists(snapshotFolder))
                                Directory.CreateDirectory(snapshotFolder);
                            string snapshotPath = Path.Combine(snapshotFolder, reportName);
                            if (File.Exists(snapshotPath)) File.Delete(snapshotPath);
                            File.Move(report.StoragePath, snapshotPath);
                            TryDeleteEmptyInspectionExportFolder(report.StoragePath);
                            reportPath = snapshotPath;
                        }
                    }

                    reports.Add(new Dictionary<string, string>
                    {
                        { "InspectionTypeCode", typeCode },
                        { "InspectionTypeName", Convert.ToString(group.First()["InspectionTypeName"]) },
                        { "TemplateNo", String.Join(", ", group.Select(row => Convert.ToString(row["TemplateNo"]).Trim()).Where(value => value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()) },
                        { "TemplateName", String.Join(", ", group.Select(row => Convert.ToString(row["TemplateName"]).Trim()).Where(value => value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()) },
                        { "FileName", reportName },
                        { "StoragePath", reportPath },
                        { "Error", "" },
                        { "TechnicalError", "" }
                    });
                }
                catch (Exception reportError)
                {
                    string detail = reportError.GetBaseException().Message ?? reportError.Message ?? "Unknown report error.";
                    if (detail.Length > 1500) detail = detail.Substring(0, 1500);
                    string technicalDetail = reportError.ToString() ?? detail;
                    if (!String.IsNullOrWhiteSpace(reportTechnicalMessage))
                        technicalDetail += Environment.NewLine + Environment.NewLine +
                            "----- R_Report Technical Diagnostics -----" + Environment.NewLine +
                            reportTechnicalMessage;
                    if (technicalDetail.Length > 7000) technicalDetail = technicalDetail.Substring(0, 7000);
                    string ids = String.Join(",", memberIds.Select(id =>
                        id.ToString(CultureInfo.InvariantCulture)).ToArray());

                    // Log and trace the original generator diagnostics as well as the
                    // wrapper exception, without replacing the friendly batch error message.
                    Exception diagnosticError = new InvalidOperationException(
                        technicalDetail, reportError);
                    WriteReportErrorsLog(
                        processMode, approvalBatchId, Convert.ToString(group.First()["BatchNo"]),
                        typeCode, ids, diagnosticError);
                    System.Diagnostics.Trace.TraceError(
                        "INSPEC batch XLSX failed. Mode={0}; ApprovalBatchID={1}; InspectionTypeCode={2}; InspectionIDs={3}; Error={4}",
                        processMode, approvalBatchId, typeCode, ids, diagnosticError);

                    reports.Add(new Dictionary<string, string>
                    {
                        { "InspectionTypeCode", typeCode },
                        { "InspectionTypeName", Convert.ToString(group.First()["InspectionTypeName"]) },
                        { "TemplateNo", String.Join(", ", group.Select(row => Convert.ToString(row["TemplateNo"]).Trim()).Where(value => value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()) },
                        { "TemplateName", String.Join(", ", group.Select(row => Convert.ToString(row["TemplateName"]).Trim()).Where(value => value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()) },
                        { "FileName", "" },
                        { "StoragePath", "" },
                        { "Error", detail },
                        { "TechnicalError", technicalDetail }
                    });
                }
            }

            if (createSnapshot)
            {
                using (var br = new WAL.BR.CF())
                {
                    br.EQueryP(@"
UPDATE dbo.PIP_T_Inspection_ApprovalBatch
SET ReportSnapshotFolder=@Folder
WHERE ApprovalBatchID=@BatchID AND CompanyID=@CompanyID AND LocationID=@LocationID",
                        new SqlParameter[] {
                            new SqlParameter("@Folder", snapshotFolder),
                            new SqlParameter("@BatchID", approvalBatchId),
                            new SqlParameter("@CompanyID", companyId),
                            new SqlParameter("@LocationID", locationId)
                        }, false, true);
                }
            }
            return reports;
        }

        // Optional application-wide BCC for INSPEC email notifications.
        // The COMVAL Description contains email addresses separated by semicolons or commas.
        // Missing/deleted/empty configuration must not block the primary email delivery.
        private static List<string> GetInspectionGlobalBccAddresses(string recipientAddresses)
        {
            var recipientSet = new HashSet<string>(
                (recipientAddresses ?? "").Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(address => address.Trim())
                    .Where(address => address.Length > 0),
                StringComparer.OrdinalIgnoreCase);
            var bccAddresses = new List<string>();

            try
            {
                using (var br = new WAL.BR.CF())
                {
                    DataTable rows = br.EQueryP(@"
SELECT LTRIM(RTRIM(ISNULL(Description,''))) BccAddresses
FROM dbo.SysWebCommonValue
WHERE AppID='pip'
  AND CommonGroup='bcc'
  AND IsDelete=0
  AND ISNULL(LTRIM(RTRIM(Description)),'')<>''",
                        new SqlParameter[] { });

                    if (rows != null)
                    {
                        foreach (DataRow row in rows.Rows)
                        {
                            string configuredAddresses = Convert.ToString(row["BccAddresses"]);
                            foreach (string address in configuredAddresses.Split(
                                new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
                            {
                                string normalizedAddress = address.Trim();
                                if (normalizedAddress.Length == 0 || recipientSet.Contains(normalizedAddress))
                                    continue;

                                if (!bccAddresses.Contains(normalizedAddress, StringComparer.OrdinalIgnoreCase))
                                    bccAddresses.Add(normalizedAddress);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Global BCC is optional. Preserve Chief/failure email delivery if its COMVAL
                // cannot be read; the issue remains visible in the application trace.
                System.Diagnostics.Trace.TraceWarning(
                    "Unable to read optional INSPEC global BCC COMVAL (pip/bcc): {0}", ex);
            }

            return bccAddresses;
        }

        private static List<string> MergeInspectionBccAddresses(
            IEnumerable<string> existingAddresses, IEnumerable<string> additionalAddresses)
        {
            return (existingAddresses ?? Enumerable.Empty<string>())
                .Concat(additionalAddresses ?? Enumerable.Empty<string>())
                .Select(address => (address ?? "").Trim())
                .Where(address => address.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // Scheduled Daily Log workbooks are generated once per Company/Location/period
        // during one scheduler run, then only the matching Profit Center file is copied
        // into each immutable batch snapshot. A Daily Log failure must never block INSPEC reports.
        // Generate one Daily Log workbook for each distinct InspectionDate in the batch.
        // A batch is grouped by SPV ApprovedDate, so its members may span multiple inspection dates.
        private static bool AddScheduledDailyLogSnapshot(
            IDictionary<string, ReportFileResult[]> dailyLogReportCache,
            long approvalBatchId, string employeeId, string companyId, string locationId,
            DataRow batch, IList<ScheduledChiefFailure> failureCollector,
            string destinationFolder = null)
        {
            string profitCenterNo = Convert.ToString(batch["ProfitCenterNo"]).Trim();
            var inspectionDates = new List<DateTime>();
            using (var br = new WAL.BR.CF())
            {
                DataTable dateRows = br.EQueryP(@"
SELECT DISTINCT CONVERT(DATETIME,CONVERT(VARCHAR(10),I.InspectionDate,120),120) InspectionDate
FROM dbo.PIP_T_Inspection I
WHERE I.ApprovalBatchID=@BatchID
  AND I.CompanyID=@CompanyID
  AND I.LocationID=@LocationID
  AND I.InspectionDate IS NOT NULL
ORDER BY InspectionDate",
                    new SqlParameter[] {
                        new SqlParameter("@BatchID", approvalBatchId),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
                if (dateRows != null)
                    inspectionDates = dateRows.AsEnumerable()
                        .Where(row => row["InspectionDate"] != DBNull.Value)
                        .Select(row => Convert.ToDateTime(row["InspectionDate"]).Date)
                        .Distinct().OrderBy(date => date).ToList();
            }

            if (inspectionDates.Count == 0)
            {
                AddScheduledDailyLogFailure(failureCollector, approvalBatchId, batch,
                    companyId, locationId, profitCenterNo,
                    Convert.ToDateTime(batch["InspectionDate"]).Date,
                    "Batch tidak memiliki Inspection Date yang valid untuk pembuatan Daily Log.");
                return false;
            }

            string snapshotFolder = "";
            try
            {
                if (!String.IsNullOrWhiteSpace(destinationFolder))
                    snapshotFolder = destinationFolder;
                else
                {
                    using (var br = new WAL.BR.CF())
                    {
                        DataTable folderRow = br.EQueryP(@"
SELECT TOP 1 ReportSnapshotFolder
FROM dbo.PIP_T_Inspection_ApprovalBatch
WHERE ApprovalBatchID=@BatchID AND CompanyID=@CompanyID AND LocationID=@LocationID",
                            new SqlParameter[] {
                                new SqlParameter("@BatchID", approvalBatchId),
                                new SqlParameter("@CompanyID", companyId),
                                new SqlParameter("@LocationID", locationId)
                            });
                        if (folderRow != null && folderRow.Rows.Count > 0)
                            snapshotFolder = Convert.ToString(folderRow.Rows[0]["ReportSnapshotFolder"]).Trim();
                    }
                    if (String.IsNullOrWhiteSpace(snapshotFolder))
                        snapshotFolder = GetStandardBatchSnapshotFolder(approvalBatchId);
                }
                snapshotFolder = Path.GetFullPath(snapshotFolder);
                if (!Directory.Exists(snapshotFolder))
                    Directory.CreateDirectory(snapshotFolder);
            }
            catch (Exception folderError)
            {
                foreach (DateTime inspectionDate in inspectionDates)
                    AddScheduledDailyLogFailure(failureCollector, approvalBatchId, batch,
                        companyId, locationId, profitCenterNo, inspectionDate,
                        "Gagal menyiapkan folder snapshot Daily Log: " + folderError);
                System.Diagnostics.Trace.TraceError(
                    "Scheduled Daily Log snapshot folder failed. ApprovalBatchID={0}; Error={1}",
                    approvalBatchId, folderError);
                return false;
            }

            bool copiedAny = false;
            if (dailyLogReportCache == null)
                dailyLogReportCache = new Dictionary<string, ReportFileResult[]>(StringComparer.OrdinalIgnoreCase);

            foreach (DateTime inspectionDate in inspectionDates)
            {
                string cacheKey = String.Join("|", new string[] {
                    (companyId ?? "").Trim(), (locationId ?? "").Trim(),
                    inspectionDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture)
                });
                ReportFileResult[] results;
                if (!dailyLogReportCache.TryGetValue(cacheKey, out results))
                {
                    results = R_Report.GenerateDailyLogXlsx(
                        companyId, locationId, inspectionDate, employeeId) ?? new ReportFileResult[0];
                    dailyLogReportCache[cacheKey] = results;
                }

                bool copiedDate = false;
                foreach (ReportFileResult result in results)
                {
                    if (result == null) continue;
                    string resultProfitCenter = (result.ProfitCenterNo ?? "").Trim();
                    bool scopeFailure = !result.Success && resultProfitCenter.Length == 0;
                    if (!scopeFailure && !String.Equals(
                        resultProfitCenter, profitCenterNo, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!result.Success)
                    {
                        AddScheduledDailyLogFailure(failureCollector, approvalBatchId, batch,
                            companyId, locationId, profitCenterNo, inspectionDate,
                            String.IsNullOrWhiteSpace(result.TechnicalMessage)
                                ? (String.IsNullOrWhiteSpace(result.Message) ? "Daily Log gagal dibuat." : result.Message)
                                : result.TechnicalMessage);
                        continue;
                    }

                    try
                    {
                        if (String.IsNullOrWhiteSpace(result.StoragePath) || !File.Exists(result.StoragePath))
                            throw new FileNotFoundException("File hasil Daily Log tidak ditemukan.", result.StoragePath);
                        string sourcePath = Path.GetFullPath(result.StoragePath);
                        string sourceName = Path.GetFileName(String.IsNullOrWhiteSpace(result.FileName)
                            ? sourcePath : result.FileName);
                        if (String.IsNullOrWhiteSpace(sourceName) ||
                            !String.Equals(Path.GetFileName(sourceName), sourceName, StringComparison.Ordinal))
                            throw new InvalidOperationException("Nama file hasil Daily Log tidak valid.");

                        string destinationName = "DAILYLOG_" +
                            inspectionDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "_" +
                            SafeBatchReportSegment(profitCenterNo) + "_" + sourceName;
                        string destinationPath = Path.Combine(snapshotFolder, destinationName);
                        if (!String.Equals(sourcePath, Path.GetFullPath(destinationPath), StringComparison.OrdinalIgnoreCase) &&
                            !File.Exists(destinationPath))
                            File.Copy(sourcePath, destinationPath, false);
                        if (!File.Exists(destinationPath))
                            throw new IOException("File Daily Log tidak berhasil disalin ke snapshot batch.");
                        copiedDate = true;
                        copiedAny = true;
                    }
                    catch (Exception copyError)
                    {
                        AddScheduledDailyLogFailure(failureCollector, approvalBatchId, batch,
                            companyId, locationId, profitCenterNo, inspectionDate,
                            "Gagal menyalin file Daily Log ke snapshot: " + copyError);
                        System.Diagnostics.Trace.TraceError(
                            "Scheduled Daily Log snapshot copy failed. ApprovalBatchID={0}; ProfitCenterNo={1}; InspectionDate={2}; Error={3}",
                            approvalBatchId, profitCenterNo,
                            inspectionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), copyError);
                    }
                }
                if (!copiedDate)
                    System.Diagnostics.Trace.TraceWarning(
                        "No Daily Log workbook copied. ApprovalBatchID={0}; ProfitCenterNo={1}; InspectionDate={2}",
                        approvalBatchId, profitCenterNo,
                        inspectionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            }
            return copiedAny;
        }

        private static void AddScheduledDailyLogFailure(
            IList<ScheduledChiefFailure> failureCollector, long approvalBatchId,
            DataRow batch, string companyId, string locationId,
            string profitCenterNo, DateTime inspectionDate, string errorMessage)
        {
            string detail = errorMessage ?? "Daily Log gagal dibuat.";
            if (detail.Length > 7000) detail = detail.Substring(0, 7000);
            var failure = new ScheduledChiefFailure
            {
                CompanyID = companyId,
                LocationID = locationId,
                ProfitCenterNo = profitCenterNo,
                SectionIDs = Convert.ToString(batch["SectionID"]),
                InspectionDate = inspectionDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
                ApprovalBatchID = approvalBatchId,
                BatchNo = Convert.ToString(batch["BatchNo"]),
                FailureStage = "Generate Daily Log XLSX",
                InspectionTypeCode = "DAILY LOG",
                InspectionTypeName = "Daily Log",
                TemplateNo = "",
                TemplateName = "",
                ErrorMessage = detail
            };
            if (failureCollector != null)
                failureCollector.Add(failure);
            else
                System.Diagnostics.Trace.TraceError(
                    "Scheduled Daily Log failure. ApprovalBatchID={0}; ProfitCenterNo={1}; Error={2}",
                    approvalBatchId, profitCenterNo, detail);
        }

        private static string SendStandardBatchEmail(
            long approvalBatchId, string employeeId, string companyId, string locationId,
            DataRow batch, int reportTypeCount, bool isScheduled, DateTime batchSentAt,
            IList<ScheduledChiefFailure> reportFailureCollector,
            IDictionary<string, ReportFileResult[]> dailyLogReportCache)
        {
            string recipients = Convert.ToString(batch["ChiefRecipients"]);
            DataTable recipientRows;
            using (var br = new WAL.BR.CF())
            {
                recipientRows = br.EQueryP(@"
SELECT DISTINCT LTRIM(RTRIM(E.EmployeeID)) EmployeeID,
       LTRIM(RTRIM(ISNULL(E.emailaddress,''))) EmailAddress,
       LTRIM(RTRIM(ISNULL(E.Name,''))) EmployeeName
FROM dbo.SplitStringConvertToTable(@Recipients,';') X
JOIN dbo.M_HRD_Employee E ON E.EmployeeID=LTRIM(RTRIM(X.val))",
                    new SqlParameter[] { new SqlParameter("@Recipients", recipients ?? "") });
            }
            if (recipientRows == null || recipientRows.Rows.Count == 0)
                throw new InvalidOperationException("Daftar penerima CHIEF tidak memiliki data karyawan yang valid.");
            string missingEmailEmployees = String.Join(", ", recipientRows.AsEnumerable()
                .Where(row => String.IsNullOrWhiteSpace(Convert.ToString(row["EmailAddress"])))
                .Select(row => Convert.ToString(row["EmployeeID"]).Trim())
                .Where(id => id.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
            if (!String.IsNullOrWhiteSpace(missingEmailEmployees))
                throw new InvalidOperationException("Alamat email CHIEF belum tersedia untuk NIK: " + missingEmailEmployees + ".");
            string emailTo = String.Join(";", recipientRows.AsEnumerable()
                .Select(row => Convert.ToString(row["EmailAddress"]).Trim())
                .Where(address => address.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray());

            // Optional BCC list is scoped to one Company + Location.
            // Missing/deleted/empty COMVAL must never block delivery to Chief.
            var chiefBccAddresses = new List<string>();
            using (var bccBr = new WAL.BR.CF())
            {
                DataTable bccRows = bccBr.EQueryP(@"
SELECT DISTINCT LTRIM(RTRIM(E.emailaddress)) EmailAddress
FROM dbo.SysWebCommonValue C
CROSS APPLY dbo.SplitStringConvertToTable(ISNULL(C.Description,''),';') X
INNER JOIN dbo.M_HRD_Employee E
    ON E.EmployeeID=LTRIM(RTRIM(X.val))
WHERE C.AppID='INSPEC'
  AND C.CommonGroup='Scheduler'
  AND C.ID=@BccConfigID
  AND C.IsDelete=0
  AND LTRIM(RTRIM(ISNULL(X.val,'')))<>''
  AND LTRIM(RTRIM(ISNULL(E.emailaddress,'')))<>''
  AND ISNULL(E.TerminationDate,'')=''
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.SplitStringConvertToTable(@ChiefEmails,';') T
      WHERE LTRIM(RTRIM(T.val))=LTRIM(RTRIM(E.emailaddress))
  )",
                    new SqlParameter[] {
                        new SqlParameter("@BccConfigID", (companyId ?? "").Trim() + (locationId ?? "").Trim() + "_CHIEFBCC"),
                        new SqlParameter("@ChiefEmails", emailTo)
                    });
                if (bccRows != null)
                {
                    chiefBccAddresses = bccRows.AsEnumerable()
                        .Select(row => Convert.ToString(row["EmailAddress"]).Trim())
                        .Where(address => address.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                }
            }

            chiefBccAddresses = MergeInspectionBccAddresses(
                chiefBccAddresses, GetInspectionGlobalBccAddresses(emailTo));

            using (var br = new WAL.BR.CF())
            {
                br.EQueryP("UPDATE dbo.PIP_T_Inspection_ApprovalBatch SET EmailTo=@EmailTo WHERE ApprovalBatchID=@BatchID",
                    new SqlParameter[] { new SqlParameter("@EmailTo", emailTo), new SqlParameter("@BatchID", approvalBatchId) }, false, true);
            }

            string fromAddress = "";
            string fromName = employeeId;
            string spvEmployeeName = employeeId;
            using (var br = new WAL.BR.CF())
            {
                if (isScheduled)
                {
                    DataTable sender = br.EQueryP(@"
SELECT LTRIM(RTRIM(ISNULL(Description,''))) EmailAddress,
       LTRIM(RTRIM(ISNULL(GroupDescription,''))) EmployeeName
FROM dbo.SysWebCommonValue
WHERE AppID='pip' AND CommonGroup='AutoEmail' AND IsDelete=0
  AND ISNULL(LTRIM(RTRIM(Description)),'')<>''
  AND ISNULL(LTRIM(RTRIM(GroupDescription)),'')<>''", new SqlParameter[] { });
                    if (sender == null || sender.Rows.Count != 1)
                        throw new InvalidOperationException("AutoEmail harus memiliki tepat satu konfigurasi aktif untuk AppID=pip.");
                    fromAddress = Convert.ToString(sender.Rows[0]["EmailAddress"]).Trim();
                    fromName = "IT Software";
                }
                else
                {
                    DataTable sender = br.EQueryP(@"
SELECT TOP 1 ISNULL(LTRIM(RTRIM(emailaddress)),'') EmailAddress,
       ISNULL(NULLIF(LTRIM(RTRIM(Name)),''),@EmployeeID) EmployeeName
FROM dbo.M_HRD_Employee
WHERE EmployeeID=@EmployeeID AND CompanyID=@CompanyID
  AND ISNULL(TerminationDate,'')=''",
                        new SqlParameter[] {
                            new SqlParameter("@EmployeeID", employeeId),
                            new SqlParameter("@CompanyID", companyId)
                        });
                    if (sender == null || sender.Rows.Count != 1)
                        throw new InvalidOperationException("Data karyawan SPV tidak ditemukan di M_HRD_Employee.");
                    fromAddress = Convert.ToString(sender.Rows[0]["EmailAddress"]).Trim();
                    spvEmployeeName = Convert.ToString(sender.Rows[0]["EmployeeName"]).Trim();
                    fromName = spvEmployeeName;

                    // Keep the SPV as the sender whenever their email is registered.
                    // If it is blank, fall back to the same AutoEmail COMVAL as scheduler.
                    if (String.IsNullOrWhiteSpace(fromAddress))
                    {
                        DataTable fallbackSender = br.EQueryP(@"
SELECT LTRIM(RTRIM(ISNULL(Description,''))) EmailAddress,
       LTRIM(RTRIM(ISNULL(GroupDescription,''))) EmployeeName
FROM dbo.SysWebCommonValue
WHERE AppID='pip' AND CommonGroup='AutoEmail' AND IsDelete=0
  AND ISNULL(LTRIM(RTRIM(Description)),'')<>''
  AND ISNULL(LTRIM(RTRIM(GroupDescription)),'')<>''",
                            new SqlParameter[] { });
                        if (fallbackSender == null || fallbackSender.Rows.Count != 1)
                            throw new InvalidOperationException("Email SPV kosong dan konfigurasi fallback AutoEmail belum tersedia atau tidak tunggal.");
                        fromAddress = Convert.ToString(fallbackSender.Rows[0]["EmailAddress"]).Trim();
                        fromName = Convert.ToString(fallbackSender.Rows[0]["EmployeeName"]).Trim();
                    }
                }
            }
            if (String.IsNullOrWhiteSpace(fromAddress) || String.IsNullOrWhiteSpace(fromName))
                throw new InvalidOperationException("Konfigurasi From Name / From Email pengirim belum lengkap.");
            if (String.IsNullOrWhiteSpace(spvEmployeeName))
                spvEmployeeName = employeeId;

            string host = ConfigurationManager.AppSettings["smtpHost"];
            int port;
            if (String.IsNullOrWhiteSpace(host) ||
                !Int32.TryParse(ConfigurationManager.AppSettings["smtpPort"], out port) || port <= 0)
                throw new InvalidOperationException("Konfigurasi SMTP aplikasi belum lengkap.");

            string appRoot = (HttpContext.Current.Request.ApplicationPath ?? "").TrimEnd('/');
            string origin = HttpContext.Current.Request.Url.GetLeftPart(UriPartial.Authority);
            string workflowKey = Convert.ToString(batch["WorkflowKey"]);
            string workflowLabel = String.Equals(workflowKey, "BATCH;PARAM", StringComparison.OrdinalIgnoreCase)
                ? "BATCH" : (String.Equals(workflowKey, "MIXED", StringComparison.OrdinalIgnoreCase)
                    ? "STANDARD & BATCH" : "STANDARD");
            string sectionId = Convert.ToString(batch["SectionID"]);
            string profitCenterNo = Convert.ToString(batch["ProfitCenterNo"]).Trim();

            // A batch is grouped by SPV ApprovedDate; member InspectionDates may differ.
            // Read the actual date ranges from member inspections so the Chief email
            // never presents InspectionDate as though it were the approval/send date.
            DateTime minInspectionDate = Convert.ToDateTime(batch["InspectionDate"]).Date;
            DateTime maxInspectionDate = minInspectionDate;
            DateTime minApprovedDate = minInspectionDate;
            DateTime maxApprovedDate = minInspectionDate;
            using (var dateBr = new WAL.BR.CF())
            {
                DataTable batchDates = dateBr.EQueryP(@"
SELECT MIN(I.InspectionDate) MinInspectionDate,
       MAX(I.InspectionDate) MaxInspectionDate,
       MIN(I.ApprovedDate) MinApprovedDate,
       MAX(I.ApprovedDate) MaxApprovedDate
FROM dbo.PIP_T_Inspection I
WHERE I.ApprovalBatchID=@BatchID
  AND I.CompanyID=@CompanyID
  AND I.LocationID=@LocationID",
                    new SqlParameter[] {
                        new SqlParameter("@BatchID", approvalBatchId),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
                if (batchDates != null && batchDates.Rows.Count > 0)
                {
                    DataRow dateRow = batchDates.Rows[0];
                    if (dateRow["MinInspectionDate"] != DBNull.Value)
                        minInspectionDate = Convert.ToDateTime(dateRow["MinInspectionDate"]).Date;
                    if (dateRow["MaxInspectionDate"] != DBNull.Value)
                        maxInspectionDate = Convert.ToDateTime(dateRow["MaxInspectionDate"]).Date;
                    if (dateRow["MinApprovedDate"] != DBNull.Value)
                        minApprovedDate = Convert.ToDateTime(dateRow["MinApprovedDate"]).Date;
                    if (dateRow["MaxApprovedDate"] != DBNull.Value)
                        maxApprovedDate = Convert.ToDateTime(dateRow["MaxApprovedDate"]).Date;
                }
            }

            string inspectionDateText = minInspectionDate == maxInspectionDate
                ? minInspectionDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture)
                : minInspectionDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture) + " to " +
                    maxInspectionDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);
            string approvedDateText = minApprovedDate == maxApprovedDate
                ? minApprovedDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture)
                : minApprovedDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture) + " to " +
                    maxApprovedDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);
            string batchSentDateText = batchSentAt.ToString("dd-MMM-yyyy HH:mm:ss", CultureInfo.InvariantCulture);
            // Keep the email subject date tied to the SPV approval date.
            string dateText = approvedDateText;
            string batchNo = Convert.ToString(batch["BatchNo"]);
            if (String.IsNullOrWhiteSpace(batchNo))
                batchNo = approvalBatchId.ToString(CultureInfo.InvariantCulture);
            string chiefReviewUrl = origin + appRoot + "/Secure/inspection.aspx?type=approval&view=chiefbatch&batchId=" +
                approvalBatchId.ToString(CultureInfo.InvariantCulture);
            int totalInspectionTypeCount = reportTypeCount;

            // Scheduled template coverage: active inspection templates which have
            // no SPV-approved inspection for the batch's exact ApprovedDate.
            // Use the batch date (not server today) so test-date override is respected.
            DataTable scheduledTemplateMonitoring = null;
            int missingApprovedInspectionTypeCount = 0;
            int pendingSpvTemplateCount = 0;
            int noInspectionTemplateCount = 0;
            if (isScheduled)
            {
                DateTime monitoringApprovedDate = minApprovedDate;
                using (var br = new WAL.BR.CF())
                {
                    scheduledTemplateMonitoring = br.EQueryP(@"
SELECT
       T.IDTemplate,
       T.TemplateNo,
       T.TemplateName,
       T.InspectionTypeCode,
       ISNULL(IT.InspectionTypeName, '') AS InspectionTypeName,
       T.SectionID,
       ISNULL(PendingSPV.PendingSPVInspectionCount, 0) AS PendingSPVInspectionCount,
       CASE WHEN ISNULL(PendingSPV.PendingSPVInspectionCount, 0) > 0
            THEN 'PENDING_SPV' ELSE 'MISSING' END AS MonitoringStatus
FROM dbo.PIP_M_CheckListWOPM T
INNER JOIN dbo.PIP_M_CheckListWOPM_Version V
    ON V.IDTemplate = T.IDTemplate
   AND V.[Status] = 'Active'
INNER JOIN dbo.PIP_M_InspectionType IT
    ON IT.InspectionTypeCode = T.InspectionTypeCode
INNER JOIN dbo.PIP_M_Section S
    ON S.SectionID = T.SectionID
OUTER APPLY
(
    SELECT COUNT(1) AS PendingSPVInspectionCount
    FROM dbo.PIP_T_Inspection PI
    WHERE PI.IDTemplate = T.IDTemplate
      AND PI.IDVersion = V.IDVersion
      AND PI.InspectionTypeCode = T.InspectionTypeCode
      AND PI.CompanyID = @CompanyID
      AND PI.LocationID = @LocationID
      AND PI.SectionID = T.SectionID
      AND PI.InspectionDate >= @ApprovedDate
      AND PI.InspectionDate < DATEADD(DAY, 1, @ApprovedDate)
      AND ISNULL(PI.IsActive, 1) = 1
      AND PI.Status = 'DONE'
      AND ISNULL(PI.IsSubmitted, 0) = 1
      AND ISNULL(PI.IsApproved, 0) = 0
      AND ISNULL(PI.ReasonVoid, '') = ''
      AND ISNULL(PI.ReasonVoid1, '') = ''
      AND ISNULL(PI.ReasonVoid2, '') = ''
) PendingSPV
WHERE T.TemplateType = 'I'
  AND T.IsActive = 1
  AND UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo, ''))))
      = UPPER(@ProfitCenterNo)
  AND
  (
      ISNULL(T.CompanyScope, 'S') = 'A'
      OR
      (
          ';' + ISNULL(T.CompanyLocationList, '') + ';'
          LIKE '%;' + @CompanyID + @LocationID + ';%'
      )
  )
  AND
  (
      ISNULL(PendingSPV.PendingSPVInspectionCount, 0) > 0
      OR NOT EXISTS
      (
          SELECT 1
          FROM dbo.PIP_T_Inspection I
          WHERE I.IDTemplate = T.IDTemplate
            AND I.IDVersion = V.IDVersion
            AND I.InspectionTypeCode = T.InspectionTypeCode
            AND I.CompanyID = @CompanyID
            AND I.LocationID = @LocationID
            AND I.SectionID = T.SectionID
            AND ISNULL(I.IsActive, 1) = 1
            AND I.Status = 'DONE'
            AND ISNULL(I.IsSubmitted, 0) = 1
            AND ISNULL(I.IsApproved, 0) = 1
            AND I.ApprovedDate >= @ApprovedDate
            AND I.ApprovedDate < DATEADD(DAY, 1, @ApprovedDate)
            AND ISNULL(I.ReasonVoid, '') = ''
            AND ISNULL(I.ReasonVoid1, '') = ''
            AND ISNULL(I.ReasonVoid2, '') = ''
      )
  )
ORDER BY
    T.TemplateNo,
    T.TemplateName,
    T.InspectionTypeCode",
                        new SqlParameter[] {
                            new SqlParameter("@CompanyID", companyId),
                            new SqlParameter("@LocationID", locationId),
                            new SqlParameter("@ProfitCenterNo", profitCenterNo),
                            new SqlParameter("@ApprovedDate", SqlDbType.DateTime) {
                                Value = monitoringApprovedDate
                            }
                        });
                }

                if (scheduledTemplateMonitoring != null)
                {
                    // Keep the summary aligned with the main detail-table rows:
                    // one count per Inspection Type + Monitoring Status group.
                    var monitoringSummaryGroups = scheduledTemplateMonitoring.AsEnumerable()
                        .Where(row => !String.IsNullOrWhiteSpace(
                            Convert.ToString(row["InspectionTypeCode"]).Trim()))
                        .GroupBy(row => new
                        {
                            Code = Convert.ToString(row["InspectionTypeCode"]).Trim(),
                            Status = Convert.ToString(row["MonitoringStatus"]).Trim()
                        })
                        .ToList();

                    missingApprovedInspectionTypeCount = monitoringSummaryGroups.Count;
                    pendingSpvTemplateCount = monitoringSummaryGroups
                        .Count(group => String.Equals(group.Key.Status, "PENDING_SPV",
                            StringComparison.OrdinalIgnoreCase));
                    noInspectionTemplateCount = Math.Max(0,
                        missingApprovedInspectionTypeCount - pendingSpvTemplateCount);
                }
            }

            string downloadUrl = "";
            int scheduledReportTypeCount = reportTypeCount;
            List<Dictionary<string, string>> scheduledReportFailures =
                new List<Dictionary<string, string>>();
            DateTime approvalTokenExpiresUtc = DateTime.UtcNow.AddDays(30);
            {
                // Manual Send to Chief and the scheduler use the same immutable XLSX snapshot.
                // The public download token allows Chief to download the ZIP without the SPV session.
                List<Dictionary<string, string>> batchReports = GenerateStandardBatchReports(
                    approvalBatchId, employeeId, companyId, locationId, true,
                    isScheduled ? "SCHEDULED_SEND_TO_CHIEF" : "MANUAL_SEND_TO_CHIEF");
                scheduledReportTypeCount = batchReports.Count(report =>
                    !String.IsNullOrWhiteSpace(report["StoragePath"]) &&
                    String.IsNullOrWhiteSpace(report["Error"]) &&
                    File.Exists(report["StoragePath"]));

                // Manual and scheduled batches both include one Daily Log workbook
                // for each distinct InspectionDate represented by their member inspections.
                if (AddScheduledDailyLogSnapshot(
                    dailyLogReportCache, approvalBatchId, employeeId,
                    companyId, locationId, batch, reportFailureCollector))
                    scheduledReportTypeCount++;

                using (var countBr = new WAL.BR.CF())
                {
                    DataTable inspectionTypeCount = countBr.EQueryP(@"
SELECT COUNT(DISTINCT I.InspectionTypeCode) AS InspectionTypeCount
FROM dbo.PIP_T_Inspection I
WHERE I.ApprovalBatchID=@BatchID
  AND I.CompanyID=@CompanyID
  AND I.LocationID=@LocationID",
                        new SqlParameter[] {
                            new SqlParameter("@BatchID", approvalBatchId),
                            new SqlParameter("@CompanyID", companyId),
                            new SqlParameter("@LocationID", locationId)
                        });
                    if (inspectionTypeCount != null && inspectionTypeCount.Rows.Count > 0)
                        totalInspectionTypeCount = Convert.ToInt32(inspectionTypeCount.Rows[0]["InspectionTypeCount"]);
                }

                scheduledReportFailures = batchReports.Where(report =>
                    !String.IsNullOrWhiteSpace(report["Error"])).ToList();

                if (isScheduled && scheduledReportFailures.Count > 0)
                {
                    var reportFailureNotices = scheduledReportFailures.Select(report =>
                        new ScheduledChiefFailure
                        {
                            CompanyID = companyId,
                            LocationID = locationId,
                            ProfitCenterNo = Convert.ToString(batch["ProfitCenterNo"]),
                            SectionIDs = Convert.ToString(batch["SectionID"]),
                            InspectionDate = Convert.ToDateTime(batch["InspectionDate"]).ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
                            ApprovalBatchID = approvalBatchId,
                            BatchNo = Convert.ToString(batch["BatchNo"]),
                            FailureStage = "Generate XLSX",
                            InspectionTypeCode = Convert.ToString(report["InspectionTypeCode"]),
                            InspectionTypeName = Convert.ToString(report["InspectionTypeName"]),
                            TemplateNo = Convert.ToString(report["TemplateNo"]),
                            TemplateName = Convert.ToString(report["TemplateName"]),
                            ErrorMessage = Convert.ToString(report["TechnicalError"])
                        }).ToList();

                    if (reportFailureCollector != null)
                    {
                        foreach (ScheduledChiefFailure reportFailure in reportFailureNotices)
                            reportFailureCollector.Add(reportFailure);
                    }
                    else
                        System.Diagnostics.Trace.TraceError(
                            "INSPEC XLSX failures could not be added to the scheduler notification collector. ApprovalBatchID={0}; Count={1}",
                            approvalBatchId, reportFailureNotices.Count);
                }

                if (scheduledReportTypeCount > 0)
                {
                    string downloadToken = CreateScheduledChiefActionToken(approvalBatchId, "DOWNLOAD", approvalTokenExpiresUtc);
                    downloadUrl = origin + appRoot + "/Secure/inspection.aspx?chiefAction=download&token=" +
                        HttpUtility.UrlEncode(downloadToken);
                }
            }

            // Manual and scheduled messages both use a Chief-specific, one-time approval token.
            // All tokens are persisted before the first message is sent.
            var approvalUrlsByEmployee = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataRow recipient in recipientRows.Rows)
            {
                string recipientEmployeeId = Convert.ToString(recipient["EmployeeID"]).Trim();
                string approvalToken = CreateScheduledChiefApprovalToken(
                    approvalBatchId, recipientEmployeeId, approvalTokenExpiresUtc);
                approvalUrlsByEmployee[recipientEmployeeId] =
                    origin + appRoot + "/Secure/inspection.aspx?chiefAction=approve&token=" +
                    HttpUtility.UrlEncode(approvalToken);
            }

            // Deliver one personalized email per Chief, as in scheduler.
            List<DataRow> deliveries = recipientRows.AsEnumerable().ToList();

            foreach (DataRow delivery in deliveries)
            {
                string recipientEmployeeId = Convert.ToString(delivery["EmployeeID"]).Trim();
                string recipientEmail = Convert.ToString(delivery["EmailAddress"]).Trim();
                string recipientName = Convert.ToString(delivery["EmployeeName"]).Trim();
                string individualApprovalUrl = approvalUrlsByEmployee[recipientEmployeeId];

                string messageSubject = isScheduled
                    ? "INSPEC - Chief Approval Required - " + profitCenterNo + " - " + dateText + " - " + batchNo
                    : "INSPEC - Chief Approval Required - " + sectionId + " - " + dateText + " - " + batchNo;

                var body = new StringBuilder();
                body.Append("<p>Dear Mr/Mrs ")
                    .Append(HttpUtility.HtmlEncode(String.IsNullOrWhiteSpace(recipientName)
                        ? "Chief" : recipientName))
                    .Append(",</p>")
                    .Append("<p>").Append(HttpUtility.HtmlEncode(workflowLabel)).Append(" inspection approval batch menunggu pemeriksaan dan approval.</p>")
                    .Append("<p><b>Batch No:</b> ").Append(HttpUtility.HtmlEncode(batchNo))
                    .Append("<br/><b>Profit Center:</b> ").Append(HttpUtility.HtmlEncode(profitCenterNo))
                    .Append("<br/><b>Inspection Date:</b> ").Append(HttpUtility.HtmlEncode(inspectionDateText))
                    .Append("<br/><b>SPV Approved Date:</b> ").Append(HttpUtility.HtmlEncode(approvedDateText))
                    .Append("<br/><b>Batch Sent Date:</b> ").Append(HttpUtility.HtmlEncode(batchSentDateText))
                    .Append("<br/><b>Total inspections:</b> ").Append(totalInspectionTypeCount.ToString("N0", CultureInfo.InvariantCulture))
                    .Append("<br/><b>XLSX report files:</b> ").Append(scheduledReportTypeCount.ToString(CultureInfo.InvariantCulture)).Append("</p>");

                if (isScheduled)
                {
                    body.Append("<h3>Monitoring Template Inspeksi</h3>")
                        .Append("<p><b>Tanggal monitoring:</b> ")
                        .Append(HttpUtility.HtmlEncode(dateText))
                        .Append("<br/><b>Belum ada inspeksi:</b> ")
                        .Append(noInspectionTemplateCount.ToString(CultureInfo.InvariantCulture))
                        .Append("<br/><b>Ada inspeksi, menunggu approval SPV:</b> ")
                        .Append(pendingSpvTemplateCount.ToString(CultureInfo.InvariantCulture))
                        .Append("</p>");

                    if (missingApprovedInspectionTypeCount > 0)
                    {
                        var missingInspectionTypeGroups = scheduledTemplateMonitoring.AsEnumerable()
                            .GroupBy(row => new
                            {
                                Code = Convert.ToString(row["InspectionTypeCode"]).Trim(),
                                Status = Convert.ToString(row["MonitoringStatus"]).Trim()
                            })
                            .Where(group => !String.IsNullOrWhiteSpace(group.Key.Code))
                            .OrderBy(group => group.Key.Code, StringComparer.OrdinalIgnoreCase)
                            .ThenBy(group => group.Key.Status, StringComparer.OrdinalIgnoreCase);

                        body.Append("<table border=\"1\" cellpadding=\"5\" cellspacing=\"0\" style=\"border-collapse:collapse;width:100%\">")
                            .Append("<tr><th>No.</th><th>Section</th><th>Type Code</th><th>Inspection Type Name</th><th>Status</th></tr>");

                        int inspectionTypeRowNo = 0;
                        foreach (var typeGroup in missingInspectionTypeGroups)
                        {
                            inspectionTypeRowNo++;
                            string sections = String.Join(", ", typeGroup
                                .Select(row => Convert.ToString(row["SectionID"]).Trim())
                                .Where(value => !String.IsNullOrWhiteSpace(value))
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
                                .ToArray());
                            string typeName = typeGroup
                                .Select(row => Convert.ToString(row["InspectionTypeName"]).Trim())
                                .FirstOrDefault(value => !String.IsNullOrWhiteSpace(value)) ?? "";
                            string statusText = typeGroup.Key.Status == "PENDING_SPV"
                                ? "PENDING SPV" : "BELUM ADA INSPEKSI";

                            body.Append("<tr><td>")
                                .Append(inspectionTypeRowNo.ToString(CultureInfo.InvariantCulture))
                                .Append("</td><td>").Append(HttpUtility.HtmlEncode(sections))
                                .Append("</td><td>").Append(HttpUtility.HtmlEncode(typeGroup.Key.Code))
                                .Append("</td><td>").Append(HttpUtility.HtmlEncode(typeName))
                                .Append("</td><td><b>").Append(HttpUtility.HtmlEncode(statusText))
                                .Append("</b></td></tr>");

                            body.Append("<tr><td colspan=\"5\" style=\"padding-left:28px\"><ul style=\"margin:4px 0;padding-left:20px\">");
                            foreach (DataRow templateRow in typeGroup)
                            {
                                string templateNo = Convert.ToString(templateRow["TemplateNo"]).Trim();
                                string templateName = Convert.ToString(templateRow["TemplateName"]).Trim();
                                string templateLabel = (templateNo + " " + templateName).Trim();
                                int pendingCount = Convert.ToInt32(templateRow["PendingSPVInspectionCount"]);
                                if (pendingCount > 0)
                                    templateLabel += " — PENDING SPV: " + pendingCount.ToString(CultureInfo.InvariantCulture);
                                body.Append("<li>").Append(HttpUtility.HtmlEncode(templateLabel)).Append("</li>");
                            }
                            body.Append("</ul></td></tr>");
                        }

                        body.Append("</table>");
                    }
                    else
                    {
                        body.Append("<p>Tidak ditemukan template aktif yang memerlukan tindak lanjut pada tanggal tersebut.</p>");
                    }

                    if (!String.IsNullOrWhiteSpace(downloadUrl))
                        body.Append("<p><a href=\"").Append(HttpUtility.HtmlAttributeEncode(downloadUrl))
                            .Append("\"><b>Download Reports</b></a></p>");
                    body.Append("<p><a href=\"").Append(HttpUtility.HtmlAttributeEncode(individualApprovalUrl))
                        .Append("\"><b>Approve All Inspection</b></a></p>")
                        .Append("<p><a href=\"").Append(HttpUtility.HtmlAttributeEncode(chiefReviewUrl))
                        .Append("\"><b>Menu for Review Approve/Void</b></a></p>")
                        .Append("<p>Link approval ini khusus untuk NIK ").Append(HttpUtility.HtmlEncode(recipientEmployeeId))
                        .Append(" dan hanya dapat digunakan sekali. Jika Chief lain sudah melakukan approval, link ini otomatis tidak berlaku.</p>")
                        .Append("<p>Best Regards,<br/>IT Software</p>");
                }
                else
                {
                    if (!String.IsNullOrWhiteSpace(downloadUrl))
                        body.Append("<p><a href=\"").Append(HttpUtility.HtmlAttributeEncode(downloadUrl))
                            .Append("\"><b>Download Reports</b></a></p>");
                    body.Append("<p>Silakan gunakan link berikut untuk melakukan approval seluruh inspection pada batch ini:</p>")
                        .Append("<p><a href=\"").Append(HttpUtility.HtmlAttributeEncode(individualApprovalUrl))
                        .Append("\"><b>Approve All Inspection</b></a></p>")
                        .Append("<p><a href=\"").Append(HttpUtility.HtmlAttributeEncode(chiefReviewUrl))
                        .Append("\"><b>Menu for Review Approve/Void</b></a></p>")
                        .Append("<p>Link approval ini khusus untuk NIK ").Append(HttpUtility.HtmlEncode(recipientEmployeeId))
                        .Append(" dan hanya dapat digunakan sekali. Jika Chief lain sudah melakukan approval, link ini otomatis tidak berlaku.</p>")
                        .Append("<p>Best Regards,<br/>").Append(HttpUtility.HtmlEncode(spvEmployeeName)).Append("</p>");
                }

                string chiefBcc = String.Join(";", chiefBccAddresses);
                string smtpPort = ConfigurationManager.AppSettings["smtpPort"];
                string smtpUseSSL = ConfigurationManager.AppSettings["smtpUseSSL"];
                string smtpHost = ConfigurationManager.AppSettings["smtpHost"];
                string smtpUser = ConfigurationManager.AppSettings["smtpUser"];
                string smtpPassword = ConfigurationManager.AppSettings["smtpPassword"];

                if (!GF.SendEmail(
                        fromAddress,
                        fromName,
                        recipientEmail,
                        messageSubject,
                        body.ToString(),
                        "",
                        chiefBcc,
                        "",
                        "",
                        MailPriority.Normal,
                        smtpPort,
                        smtpUseSSL,
                        smtpHost,
                        smtpUser,
                        smtpPassword))
                    throw new InvalidOperationException("GF.SendEmail returned false.");
            }
            return emailTo;
        }

        [WebMethod]
        public static object GetSPVApprovalSections(string employeeId, string companyId, string locationId)
        {
            employeeId = GFC.CurrentEmployeeID();
            bool isAdministrator = IsInspectionAdministrator(employeeId);
            if (!isAdministrator) employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            using (var br = new WAL.BR.CF())
            {
                DataTable rows = br.EQueryP(@"
SELECT DISTINCT S.SectionID,S.ProfitCenterNo
FROM dbo.PIP_M_Section S
WHERE (@IsAdministrator=1 OR EXISTS
(
    SELECT 1 FROM dbo.SysWebCommonValue C
    WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
      AND C.ID=CONVERT(VARCHAR(30),@CompanyID)+CONVERT(VARCHAR(30),@LocationID)+';SPV;'+S.SectionID
      AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(C.Description,';') X
                  WHERE LTRIM(RTRIM(X.val))=@EmployeeID)
))
ORDER BY S.SectionID",
                    new SqlParameter[] {
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId),
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@IsAdministrator", isAdministrator ? 1 : 0)
                    });
                var data = new List<Dictionary<string, object>>();
                foreach (DataRow row in rows.Rows)
                    data.Add(new Dictionary<string, object> {
                        { "SectionID", Convert.ToString(row["SectionID"]) },
                        { "ProfitCenterNo", Convert.ToString(row["ProfitCenterNo"]) }
                    });
                return new { success = true, data = data };
            }
        }

        [WebMethod]
        public static object GetChiefApprovalBatchSections(string employeeId, string companyId, string locationId)
        {
            employeeId = GFC.CurrentEmployeeID();
            bool isAdministrator = IsInspectionAdministrator(employeeId) ||
                String.Equals(employeeId, "sa", StringComparison.OrdinalIgnoreCase);
            if (!isAdministrator) employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            using (var br = new WAL.BR.CF())
            {
                DataTable rows = br.EQueryP(@"
SELECT DISTINCT S.SectionID,S.ProfitCenterNo
FROM dbo.PIP_M_Section S
WHERE
  (
      EXISTS (SELECT 1 FROM dbo.PIP_T_Inspection I
              WHERE I.CompanyID=@CompanyID AND I.LocationID=@LocationID AND I.SectionID=S.SectionID)
      OR EXISTS
      (
          SELECT 1
          FROM dbo.PIP_M_InspectionType IT
          INNER JOIN dbo.PIP_M_InspectionTypeDetail D
              ON D.InspectionTypeCode=IT.InspectionTypeCode
          WHERE IT.SectionID=S.SectionID AND IT.IsActive=1
            AND D.CompanyID=@CompanyID AND D.LocationID=@LocationID AND D.IsActive=1
            AND ISNULL(LTRIM(RTRIM(D.ScheduleTime)),'')<>''
      )
  )
  AND (@IsAdministrator=1 OR EXISTS
  (
      SELECT 1 FROM dbo.SysWebCommonValue C
      WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
        AND C.ID=CONVERT(VARCHAR(30),@CompanyID)+CONVERT(VARCHAR(30),@LocationID)+';'+CASE UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,'')))) WHEN 'PENG' THEN 'CHIEF_ENG' WHEN 'PSEC' THEN 'CHIEF_SEC' WHEN 'PHKP' THEN 'CHIEF_HK' ELSE '' END
        AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(C.Description,';') X
                    WHERE LTRIM(RTRIM(X.val))=@EmployeeID)
  ))
ORDER BY S.SectionID",
                    new SqlParameter[] {
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId),
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@IsAdministrator", isAdministrator ? 1 : 0)
                    });
                var data = new List<Dictionary<string, object>>();
                foreach (DataRow row in rows.Rows)
                    data.Add(new Dictionary<string, object> {
                        { "SectionID", Convert.ToString(row["SectionID"]) },
                        { "ProfitCenterNo", Convert.ToString(row["ProfitCenterNo"]) }
                    });
                return new { success = true, data = data, isAdministrator = isAdministrator };
            }
        }

        [WebMethod]
        public static object GetChiefOutstandingInspectionFilters(string employeeId, string companyId, string locationId,
            string profitCenterNo, string sectionId)
        {
            employeeId = GFC.CurrentEmployeeID();
            bool isSaLogin = String.Equals(employeeId, "sa", StringComparison.OrdinalIgnoreCase);
            bool isAdministrator = IsInspectionAdministrator(employeeId) || isSaLogin;
            if (!isAdministrator) employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);

            profitCenterNo = Limit(profitCenterNo, 20).Trim().ToUpperInvariant();
            sectionId = Limit(sectionId, 10).Trim().ToUpperInvariant();

            using (var br = new WAL.BR.CF())
            {
                DataTable rows = br.EQueryP(@"
SELECT DISTINCT
       IT.InspectionTypeCode,
       IT.InspectionTypeName,
       D.InspectionTypeDetailCode,
       D.InspectionTypeDetailName
FROM dbo.PIP_M_InspectionType IT
INNER JOIN dbo.PIP_M_InspectionTypeDetail D
    ON D.InspectionTypeCode=IT.InspectionTypeCode
INNER JOIN dbo.PIP_M_Section S
    ON S.SectionID=IT.SectionID
WHERE IT.IsActive=1
  AND D.CompanyID=@CompanyID AND D.LocationID=@LocationID AND D.IsActive=1
  AND ISNULL(LTRIM(RTRIM(D.ScheduleTime)),'')<>''
  AND (@ProfitCenterNo='' OR UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,''))))=@ProfitCenterNo)
  AND (@SectionID='' OR IT.SectionID=@SectionID)
  AND
  (
      @IsAdministrator=1
      OR EXISTS
      (
          SELECT 1
          FROM dbo.SysWebCommonValue C
          CROSS APPLY dbo.SplitStringConvertToTable(C.Description,';') X
          WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
            AND C.ID=@CompanyID+@LocationID+';'+
                CASE UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,''))))
                    WHEN 'PENG' THEN 'CHIEF_ENG'
                    WHEN 'PSEC' THEN 'CHIEF_SEC'
                    WHEN 'PHKP' THEN 'CHIEF_HK'
                    ELSE ''
                END
            AND LTRIM(RTRIM(X.val))=@EmployeeID
      )
  )
ORDER BY IT.InspectionTypeName,D.InspectionTypeDetailName",
                    new SqlParameter[] {
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId),
                        new SqlParameter("@ProfitCenterNo", profitCenterNo),
                        new SqlParameter("@SectionID", sectionId),
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@IsAdministrator", isAdministrator ? 1 : 0)
                    });

                var types = new List<Dictionary<string, object>>();
                var details = new List<Dictionary<string, object>>();
                var typeKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (DataRow row in rows.Rows)
                {
                    string typeCode = Convert.ToString(row["InspectionTypeCode"]);
                    string typeName = Convert.ToString(row["InspectionTypeName"]);
                    string detailCode = Convert.ToString(row["InspectionTypeDetailCode"]);
                    string detailName = Convert.ToString(row["InspectionTypeDetailName"]);

                    if (typeKeys.Add(typeCode))
                        types.Add(new Dictionary<string, object> {
                            { "InspectionTypeCode", typeCode },
                            { "InspectionTypeName", typeName }
                        });

                    details.Add(new Dictionary<string, object> {
                        { "InspectionTypeCode", typeCode },
                        { "InspectionTypeDetailCode", detailCode },
                        { "InspectionTypeDetailName", detailName }
                    });
                }

                return new { success = true, types = types, details = details };
            }
        }

        [WebMethod]
        public static object GetChiefOutstandingInspections(string employeeId, string companyId, string locationId,
            string inspectionDate, string profitCenterNo, string sectionId, string inspectionTypeCode,
            string inspectionTypeDetailCode, string status = "ALL")
        {
            employeeId = GFC.CurrentEmployeeID();
            bool isSaLogin = String.Equals(employeeId, "sa", StringComparison.OrdinalIgnoreCase);
            bool isAdministrator = IsInspectionAdministrator(employeeId) || isSaLogin;
            if (!isAdministrator) employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);

            DateTime targetDate;
            if (!DateTime.TryParseExact(inspectionDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out targetDate))
                throw new HttpException(400, "Inspection Date tidak valid. Gunakan format yyyy-MM-dd.");

            profitCenterNo = Limit(profitCenterNo, 20).Trim().ToUpperInvariant();
            sectionId = Limit(sectionId, 10).Trim().ToUpperInvariant();
            inspectionTypeCode = Limit(inspectionTypeCode, 10).Trim().ToUpperInvariant();
            inspectionTypeDetailCode = Limit(inspectionTypeDetailCode, 20).Trim().ToUpperInvariant();
            status = Limit(status, 20).Trim().ToUpperInvariant();
            if (status != "ALL" && status != "MISSING" && status != "PENDING_SPV")
                throw new HttpException(400, "Status Outstanding Inspection tidak valid.");

            using (var br = new WAL.BR.CF())
            {
                DataTable rows = br.EQueryP(@"
SET NOCOUNT ON;

-- Read only the selected Company's/Location's DONE transactions for the requested date.
-- This date-bounded working set is indexed and reused by both missing-slot and Pending SPV checks.
SELECT
       I.SectionID,
       I.InspectionTypeCode,
       I.InspectionTypeDetailCode,
       LTRIM(RTRIM(ISNULL(I.ScheduledTime,''))) AS ScheduleTime,
       ISNULL(I.IsSubmitted,0) AS IsSubmitted,
       ISNULL(I.IsApproved,0) AS IsApproved
INTO #ChiefOutstandingDayInspection
FROM dbo.PIP_T_Inspection I
WHERE I.CompanyID=@CompanyID
  AND I.LocationID=@LocationID
  AND I.InspectionDate>=@InspectionDate
  AND I.InspectionDate<DATEADD(DAY,1,@InspectionDate)
  AND ISNULL(I.IsActive,1)=1
  AND I.Status='DONE'
  AND ISNULL(I.ReasonVoid,'')=''
  AND ISNULL(I.ReasonVoid1,'')=''
  AND ISNULL(I.ReasonVoid2,'')='';

CREATE NONCLUSTERED INDEX IX_ChiefOutstandingDayInspection_Key
    ON #ChiefOutstandingDayInspection
       (SectionID,InspectionTypeCode,InspectionTypeDetailCode);

-- Materialize eligible active detail schedules once, including the Chief's access scope.
SELECT DISTINCT
       IT.SectionID,
       IT.InspectionTypeCode,
       IT.InspectionTypeName,
       D.InspectionTypeDetailCode,
       D.InspectionTypeDetailName,
       ISNULL(D.ScheduleTime,'') AS ScheduleTimes
INTO #ChiefOutstandingEligibleSchedule
FROM dbo.PIP_M_InspectionType IT
INNER JOIN dbo.PIP_M_InspectionTypeDetail D
    ON D.InspectionTypeCode=IT.InspectionTypeCode
INNER JOIN dbo.PIP_M_Section S
    ON S.SectionID=IT.SectionID
WHERE IT.IsActive=1
  AND D.CompanyID=@CompanyID
  AND D.LocationID=@LocationID
  AND D.IsActive=1
  AND ISNULL(LTRIM(RTRIM(D.ScheduleTime)),'')<>''
  AND (@ProfitCenterNo='' OR UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,''))))=@ProfitCenterNo)
  AND (@SectionID='' OR IT.SectionID=@SectionID)
  AND (@InspectionTypeCode='' OR IT.InspectionTypeCode=@InspectionTypeCode)
  AND (@InspectionTypeDetailCode='' OR D.InspectionTypeDetailCode=@InspectionTypeDetailCode)
  AND
  (
      @IsAdministrator=1
      OR EXISTS
      (
          SELECT 1
          FROM dbo.SysWebCommonValue C
          CROSS APPLY dbo.SplitStringConvertToTable(C.Description,';') X
          WHERE C.AppID='INSPEC'
            AND C.CommonGroup='EmailApproval'
            AND C.IsDelete=0
            AND C.ID=@CompanyID+@LocationID+';'+
                CASE UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,''))))
                    WHEN 'PENG' THEN 'CHIEF_ENG'
                    WHEN 'PSEC' THEN 'CHIEF_SEC'
                    WHEN 'PHKP' THEN 'CHIEF_HK'
                    ELSE ''
                END
            AND LTRIM(RTRIM(X.val))=@EmployeeID
      )
  );

CREATE CLUSTERED INDEX IX_ChiefOutstandingEligibleSchedule_Key
    ON #ChiefOutstandingEligibleSchedule
       (SectionID,InspectionTypeCode,InspectionTypeDetailCode);

-- Scheduled slots with no DONE transaction on the selected date.
SELECT DISTINCT
       E.SectionID,
       E.InspectionTypeCode,
       E.InspectionTypeName,
       E.InspectionTypeDetailCode,
       E.InspectionTypeDetailName,
       LTRIM(RTRIM(T.val)) AS ScheduleTime
INTO #ChiefOutstandingMissingSchedule
FROM #ChiefOutstandingEligibleSchedule E
CROSS APPLY dbo.SplitStringConvertToTable(E.ScheduleTimes,';') T
WHERE ISNULL(LTRIM(RTRIM(T.val)),'')<>''
  AND NOT EXISTS
  (
      SELECT 1
      FROM #ChiefOutstandingDayInspection DI
      WHERE DI.SectionID=E.SectionID
        AND DI.InspectionTypeCode=E.InspectionTypeCode
        AND DI.InspectionTypeDetailCode=E.InspectionTypeDetailCode
        AND DI.ScheduleTime=LTRIM(RTRIM(T.val))
  );

-- Submitted and completed transactions which are still waiting for SPV approval.
SELECT DISTINCT
       E.SectionID,
       E.InspectionTypeCode,
       E.InspectionTypeName,
       E.InspectionTypeDetailCode,
       E.InspectionTypeDetailName,
       DI.ScheduleTime
INTO #ChiefOutstandingPendingSPV
FROM #ChiefOutstandingEligibleSchedule E
INNER JOIN #ChiefOutstandingDayInspection DI
    ON DI.SectionID=E.SectionID
   AND DI.InspectionTypeCode=E.InspectionTypeCode
   AND DI.InspectionTypeDetailCode=E.InspectionTypeDetailCode
WHERE DI.IsSubmitted=1
  AND DI.IsApproved=0;

;WITH Combined AS
(
    SELECT
        M.InspectionTypeCode,
        M.InspectionTypeName,
        M.InspectionTypeDetailCode,
        M.InspectionTypeDetailName,
        STUFF
        (
            (
                SELECT '; ' + X.ScheduleTime
                FROM
                (
                    SELECT DISTINCT M2.ScheduleTime
                    FROM #ChiefOutstandingMissingSchedule M2
                    WHERE M2.InspectionTypeCode=M.InspectionTypeCode
                      AND M2.InspectionTypeDetailCode=M.InspectionTypeDetailCode
                      AND ISNULL(M2.ScheduleTime,'')<>''
                ) X
                ORDER BY X.ScheduleTime
                FOR XML PATH(''),TYPE
            ).value('.','VARCHAR(2000)'),1,2,''
        ) AS ScheduleTime,
        'MISSING' AS Status
    FROM #ChiefOutstandingMissingSchedule M
    GROUP BY M.InspectionTypeCode,M.InspectionTypeName,
             M.InspectionTypeDetailCode,M.InspectionTypeDetailName

    UNION ALL

    SELECT
        P.InspectionTypeCode,
        P.InspectionTypeName,
        P.InspectionTypeDetailCode,
        P.InspectionTypeDetailName,
        STUFF
        (
            (
                SELECT '; ' + X.ScheduleTime
                FROM
                (
                    SELECT DISTINCT P2.ScheduleTime
                    FROM #ChiefOutstandingPendingSPV P2
                    WHERE P2.InspectionTypeCode=P.InspectionTypeCode
                      AND P2.InspectionTypeDetailCode=P.InspectionTypeDetailCode
                      AND ISNULL(P2.ScheduleTime,'')<>''
                ) X
                ORDER BY X.ScheduleTime
                FOR XML PATH(''),TYPE
            ).value('.','VARCHAR(2000)'),1,2,''
        ) AS ScheduleTime,
        'PENDING_SPV' AS Status
    FROM #ChiefOutstandingPendingSPV P
    GROUP BY P.InspectionTypeCode,P.InspectionTypeName,
             P.InspectionTypeDetailCode,P.InspectionTypeDetailName
)
SELECT ROW_NUMBER() OVER (ORDER BY C.InspectionTypeName,C.InspectionTypeDetailName,C.Status) AS [No],
       C.InspectionTypeName AS [Type],
       C.InspectionTypeDetailName AS [Detail Name],
       C.ScheduleTime,
       C.Status
FROM Combined C
WHERE @Status='ALL' OR C.Status=@Status
ORDER BY C.InspectionTypeName,C.InspectionTypeDetailName,C.Status",
                    new SqlParameter[] {
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId),
                        new SqlParameter("@InspectionDate", targetDate.Date),
                        new SqlParameter("@ProfitCenterNo", profitCenterNo),
                        new SqlParameter("@SectionID", sectionId),
                        new SqlParameter("@InspectionTypeCode", inspectionTypeCode),
                        new SqlParameter("@InspectionTypeDetailCode", inspectionTypeDetailCode),
                        new SqlParameter("@Status", status),
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@IsAdministrator", isAdministrator ? 1 : 0)
                    });

                var data = new List<Dictionary<string, object>>();
                foreach (DataRow row in rows.Rows)
                {
                    var item = new Dictionary<string, object>();
                    foreach (DataColumn col in rows.Columns)
                        item[col.ColumnName] = row[col] == DBNull.Value ? null : row[col];
                    data.Add(item);
                }
                return new { success = true, data = data };
            }
        }

        [WebMethod]
        public static object GetChiefApprovalBatchQueue(string employeeId, string companyId, string locationId,
            string sectionId, string dateFrom, string dateThru, string batchStatus,
            string chiefApprovedDateFrom = "", string chiefApprovedDateThru = "")
        {
            employeeId = GFC.CurrentEmployeeID();
            bool isAdministrator = IsInspectionAdministrator(employeeId);
            if (!isAdministrator) employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            batchStatus = String.Equals(batchStatus, "APPROVED", StringComparison.OrdinalIgnoreCase)
                ? "APPROVED" : "PENDING";
            DateTime fromDate, thruDate;
            bool hasFrom = DateTime.TryParseExact(dateFrom, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out fromDate);
            bool hasThru = DateTime.TryParseExact(dateThru, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out thruDate);
            if (hasFrom && hasThru && fromDate > thruDate)
                throw new HttpException(400, "Tanggal SPV Approved From tidak boleh melewati tanggal Thru.");

            DateTime chiefApprovedFromDate, chiefApprovedThruDate;
            bool hasChiefApprovedFrom = DateTime.TryParseExact(chiefApprovedDateFrom, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out chiefApprovedFromDate);
            bool hasChiefApprovedThru = DateTime.TryParseExact(chiefApprovedDateThru, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out chiefApprovedThruDate);
            if (!String.IsNullOrWhiteSpace(chiefApprovedDateFrom) && !hasChiefApprovedFrom)
                throw new HttpException(400, "Chief Approved From tidak valid. Gunakan format yyyy-MM-dd.");
            if (!String.IsNullOrWhiteSpace(chiefApprovedDateThru) && !hasChiefApprovedThru)
                throw new HttpException(400, "Chief Approved Thru tidak valid. Gunakan format yyyy-MM-dd.");
            if (hasChiefApprovedFrom && hasChiefApprovedThru && chiefApprovedFromDate > chiefApprovedThruDate)
                throw new HttpException(400, "Chief Approved From tidak boleh melewati Chief Approved Thru.");

            using (var br = new WAL.BR.CF())
            {
                DataTable rows = br.EQueryP(@"
DECLARE @CanChiefENG BIT;
DECLARE @CanChiefSEC BIT;
DECLARE @CanChiefHK BIT;
SET @CanChiefENG=0;
SET @CanChiefSEC=0;
SET @CanChiefHK=0;

IF OBJECT_ID('tempdb..#ChiefApprovalConfig') IS NOT NULL DROP TABLE #ChiefApprovalConfig;
SELECT TOP 0 C.ID
INTO #ChiefApprovalConfig
FROM dbo.SysWebCommonValue C;
CREATE UNIQUE CLUSTERED INDEX IX_ChiefApprovalConfig ON #ChiefApprovalConfig(ID);

IF @IsAdministrator=0
BEGIN
    INSERT INTO #ChiefApprovalConfig(ID)
    SELECT DISTINCT C.ID
    FROM dbo.SysWebCommonValue C
    CROSS APPLY dbo.SplitStringConvertToTable(C.Description,';') X
    WHERE C.AppID='INSPEC'
      AND C.CommonGroup='EmailApproval'
      AND C.IsDelete=0
      AND C.ID IN
      (
          @CompanyID + @LocationID + ';CHIEF_ENG',
          @CompanyID + @LocationID + ';CHIEF_SEC',
          @CompanyID + @LocationID + ';CHIEF_HK'
      )
      AND LTRIM(RTRIM(X.val))=@EmployeeID;
END;

SELECT
    @CanChiefENG=ISNULL(MAX(CASE WHEN ID=@CompanyID+@LocationID+';CHIEF_ENG' THEN 1 ELSE 0 END),0),
    @CanChiefSEC=ISNULL(MAX(CASE WHEN ID=@CompanyID+@LocationID+';CHIEF_SEC' THEN 1 ELSE 0 END),0),
    @CanChiefHK=ISNULL(MAX(CASE WHEN ID=@CompanyID+@LocationID+';CHIEF_HK' THEN 1 ELSE 0 END),0)
FROM #ChiefApprovalConfig;

;WITH FilteredBatch AS
(
    SELECT B.*
    FROM dbo.PIP_T_Inspection_ApprovalBatch B
    WHERE B.CompanyID=@CompanyID
      AND B.LocationID=@LocationID
      AND B.BatchStatus=@BatchStatus
      AND (@BatchStatus<>'APPROVED' OR @HasChiefApprovedFrom=0 OR B.ApprovedDate>=@ChiefApprovedDateFrom)
      AND (@BatchStatus<>'APPROVED' OR @HasChiefApprovedThru=0 OR B.ApprovedDate<DATEADD(DAY,1,@ChiefApprovedDateThru))
      AND
      (
          @IsAdministrator=1
          OR (UPPER(LTRIM(RTRIM(ISNULL(B.ProfitCenterNo,''))))='PENG' AND @CanChiefENG=1)
          OR (UPPER(LTRIM(RTRIM(ISNULL(B.ProfitCenterNo,''))))='PSEC' AND @CanChiefSEC=1)
          OR (UPPER(LTRIM(RTRIM(ISNULL(B.ProfitCenterNo,''))))='PHKP' AND @CanChiefHK=1)
      )
),
BatchInspectionSummary AS
(
    SELECT
        FB.ApprovalBatchID,
        MIN(I.ApprovedDate) SPVApprovedDate,
        COUNT(DISTINCT I.InspectionTypeCode) InspectionCount,
        MAX(CASE WHEN @SectionID='' OR I.SectionID=@SectionID THEN 1 ELSE 0 END) HasSection,
        MAX(CASE WHEN I.ApprovedDate>=@DateFrom THEN 1 ELSE 0 END) HasFromDate,
        MAX(CASE WHEN I.ApprovedDate<DATEADD(DAY,1,@DateThru) THEN 1 ELSE 0 END) HasThruDate
    FROM dbo.PIP_T_Inspection I
    INNER JOIN FilteredBatch FB
        ON FB.BatchNo=I.BatchNo AND FB.CompanyID=I.CompanyID AND FB.LocationID=I.LocationID
    GROUP BY FB.ApprovalBatchID
)
SELECT
    B.ApprovalBatchID,B.BatchNo,B.CompanyID,B.LocationID,
    ISNULL(NULLIF(STUFF((
        SELECT '; ' + X.SectionID
        FROM
        (
            SELECT DISTINCT LTRIM(RTRIM(I2.SectionID)) SectionID
            FROM dbo.PIP_T_Inspection I2
            WHERE I2.BatchNo=B.BatchNo AND I2.CompanyID=B.CompanyID AND I2.LocationID=B.LocationID
              AND ISNULL(LTRIM(RTRIM(I2.SectionID)),'')<>''
        ) X
        ORDER BY X.SectionID
        FOR XML PATH(''),TYPE
    ).value('.','VARCHAR(500)'),1,2,''),''),ISNULL(B.SectionID,'')) SectionID,
    B.InspectionDate,S.SPVApprovedDate,
    B.ProfitCenterNo,B.WorkflowKey,B.CreatedBy,B.CreatedDate,B.SentDate,B.BatchStatus,
    B.ApprovedBy,B.ApprovedDate,B.EmailStatus,
    ISNULL(EC.Name,B.CreatedBy) CreatedByName,
    ISNULL(EA.Name,B.ApprovedBy) ApprovedByName,
    ISNULL(S.InspectionCount,0) InspectionCount,
    ISNULL(NULLIF(STUFF((
        SELECT DISTINCT '; ' + ISNULL(NULLIF(LTRIM(RTRIM(ESP.Name)),''),I3.ApprovedBy)
        FROM dbo.PIP_T_Inspection I3
        LEFT JOIN dbo.M_HRD_Employee ESP ON ESP.EmployeeID=I3.ApprovedBy
        WHERE I3.BatchNo=B.BatchNo AND I3.CompanyID=B.CompanyID AND I3.LocationID=B.LocationID
          AND ISNULL(I3.ApprovedBy,'')<>''
        FOR XML PATH(''),TYPE
    ).value('.','VARCHAR(2000)'),1,2,''),''),'') SPVApprovedByNames
FROM FilteredBatch B
LEFT JOIN BatchInspectionSummary S ON S.ApprovalBatchID=B.ApprovalBatchID
LEFT JOIN dbo.M_HRD_Employee EC ON EC.EmployeeID=B.CreatedBy
LEFT JOIN dbo.M_HRD_Employee EA ON EA.EmployeeID=B.ApprovedBy
WHERE (@SectionID='' OR ISNULL(S.HasSection,0)=1)
  AND (@HasFrom=0 OR ISNULL(S.HasFromDate,0)=1)
  AND (@HasThru=0 OR ISNULL(S.HasThruDate,0)=1)
ORDER BY B.InspectionDate DESC,B.ApprovalBatchID DESC",
                    new SqlParameter[] {
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId),
                        new SqlParameter("@SectionID", sectionId ?? ""),
                        new SqlParameter("@HasFrom", hasFrom ? 1 : 0),
                        new SqlParameter("@HasThru", hasThru ? 1 : 0),
                        new SqlParameter("@DateFrom", SqlDbType.DateTime) { Value = hasFrom ? (object)fromDate : DBNull.Value },
                        new SqlParameter("@DateThru", SqlDbType.DateTime) { Value = hasThru ? (object)thruDate : DBNull.Value },
                        new SqlParameter("@HasChiefApprovedFrom", hasChiefApprovedFrom ? 1 : 0),
                        new SqlParameter("@HasChiefApprovedThru", hasChiefApprovedThru ? 1 : 0),
                        new SqlParameter("@ChiefApprovedDateFrom", SqlDbType.DateTime) { Value = hasChiefApprovedFrom ? (object)chiefApprovedFromDate : DBNull.Value },
                        new SqlParameter("@ChiefApprovedDateThru", SqlDbType.DateTime) { Value = hasChiefApprovedThru ? (object)chiefApprovedThruDate : DBNull.Value },
                        new SqlParameter("@BatchStatus", batchStatus),
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@IsAdministrator", isAdministrator ? 1 : 0)
                    });
                var data = new List<Dictionary<string, object>>();
                foreach (DataRow row in rows.Rows)
                {
                    var item = new Dictionary<string, object>();
                    foreach (DataColumn col in rows.Columns)
                        item[col.ColumnName] = row[col] == DBNull.Value ? null : row[col];
                    data.Add(item);
                }
                return new { success = true, data = data };
            }
        }

        [WebMethod]
        public static object GetChiefApprovalBatchDetail(long approvalBatchId, string employeeId,
            string companyId, string locationId)
        {
            employeeId = GFC.CurrentEmployeeID();
            bool isAdministrator = IsInspectionAdministrator(employeeId);
            if (!isAdministrator) employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            using (var br = new WAL.BR.CF())
            {
                DataTable header = br.EQueryP(@"
SELECT B.ApprovalBatchID,B.BatchNo,B.CompanyID,B.LocationID,
       ISNULL(NULLIF(STUFF((SELECT '; ' + X.SectionID FROM (SELECT DISTINCT LTRIM(RTRIM(I2.SectionID)) SectionID FROM dbo.PIP_T_Inspection I2 WHERE I2.ApprovalBatchID=B.ApprovalBatchID AND ISNULL(LTRIM(RTRIM(I2.SectionID)),'')<>'') X ORDER BY X.SectionID FOR XML PATH(''),TYPE).value('.','VARCHAR(500)'),1,2,''),''),B.SectionID) SectionID,
       B.InspectionDate,B.ProfitCenterNo,B.WorkflowKey,B.CreatedBy,B.CreatedDate,B.SentDate,B.BatchStatus,
       B.ApprovedBy,B.ApprovedDate,B.EmailStatus,
       CASE UPPER(LTRIM(RTRIM(ISNULL(B.ProfitCenterNo,'')))) WHEN 'PENG' THEN 'CHIEF_ENG' WHEN 'PSEC' THEN 'CHIEF_SEC' WHEN 'PHKP' THEN 'CHIEF_HK' ELSE '' END ChiefRole,
       ISNULL(EC.Name,B.CreatedBy) CreatedByName,
       ISNULL(EA.Name,B.ApprovedBy) ApprovedByName
FROM dbo.PIP_T_Inspection_ApprovalBatch B
LEFT JOIN dbo.M_HRD_Employee EC ON EC.EmployeeID=B.CreatedBy
LEFT JOIN dbo.M_HRD_Employee EA ON EA.EmployeeID=B.ApprovedBy
WHERE B.ApprovalBatchID=@BatchID
  AND B.CompanyID=@CompanyID AND B.LocationID=@LocationID
  AND (@IsAdministrator=1 OR EXISTS
  (
      SELECT 1 FROM dbo.SysWebCommonValue C
      WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
        AND C.ID=CONVERT(VARCHAR(30),B.CompanyID)+CONVERT(VARCHAR(30),B.LocationID)+';'+CASE UPPER(LTRIM(RTRIM(ISNULL(B.ProfitCenterNo,'')))) WHEN 'PENG' THEN 'CHIEF_ENG' WHEN 'PSEC' THEN 'CHIEF_SEC' WHEN 'PHKP' THEN 'CHIEF_HK' ELSE '' END
        AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(C.Description,';') X
                    WHERE LTRIM(RTRIM(X.val))=@EmployeeID)
  ))",
                    new SqlParameter[] {
                        new SqlParameter("@BatchID", approvalBatchId),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId),
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@IsAdministrator", isAdministrator ? 1 : 0)
                    });
                if (header == null || header.Rows.Count == 0)
                    throw new HttpException(404, "Approval batch tidak ditemukan atau di luar kewenangan CHIEF.");
                DataTable members = br.EQueryP(@"
SELECT I.InspectionID,I.InspectionNo,I.SectionID,I.InspectionTypeCode,I.InspectionTypeName,
       I.InspectionTypeDetailCode,I.InspectionTypeDetailName,I.InspectionDate,
       I.TemplateNo,I.TemplateName,I.TemplateVersion,I.OwnerEmployeeID,I.SubmittedDate,
       ISNULL(E.Name,I.OwnerEmployeeID) TechnicianName,
       I.ApprovedBy,ISNULL(SPV.Name,I.ApprovedBy) ApprovedByName,I.ApprovedDate
FROM dbo.PIP_T_Inspection I
LEFT JOIN dbo.M_HRD_Employee E ON E.EmployeeID=I.OwnerEmployeeID
LEFT JOIN dbo.M_HRD_Employee SPV ON SPV.EmployeeID=I.ApprovedBy
WHERE I.ApprovalBatchID=@BatchID
ORDER BY I.InspectionTypeCode,I.InspectionID",
                    new SqlParameter[] { new SqlParameter("@BatchID", approvalBatchId) });
                var items = new List<Dictionary<string, object>>();
                foreach (DataRow row in members.Rows)
                {
                    var item = new Dictionary<string, object>();
                    foreach (DataColumn col in members.Columns)
                        item[col.ColumnName] = row[col] == DBNull.Value ? null : row[col];
                    items.Add(item);
                }
                var h = new Dictionary<string, object>();
                foreach (DataColumn col in header.Columns)
                    h[col.ColumnName] = header.Rows[0][col] == DBNull.Value ? null : header.Rows[0][col];
                return new { success = true, header = h, inspections = items };
            }
        }

        [WebMethod]
        public static object VoidChiefApprovalBatch(long approvalBatchId, long[] inspectionIds,
            string employeeId, string companyId, string locationId, string remark)
        {
            RequireSameOriginPost();
            if (!IsInspectionSyncUploadEnabled())
                return InspectionSyncMaintenanceResponse();
            employeeId = GFC.CurrentEmployeeID();
            if (!IsInspectionAdministrator(employeeId))
                employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            remark = (remark ?? String.Empty).Trim();
            if (String.IsNullOrWhiteSpace(remark))
                throw new HttpException(400, "Reason Void wajib diisi.");
            if (remark.Length > 500)
                throw new HttpException(400, "Reason Void maksimal 500 karakter.");

            string selectedIds = String.Empty;
            if (inspectionIds != null && inspectionIds.Length > 0)
            {
                if (inspectionIds.Any(id => id <= 0) ||
                    inspectionIds.Distinct().Count() != inspectionIds.Length)
                    throw new HttpException(400, "Daftar inspeksi untuk Void tidak valid.");
                selectedIds = String.Join(",", inspectionIds.Select(id => id.ToString(CultureInfo.InvariantCulture)));
            }

            using (var br = new WAL.BR.CF())
            {
                DataTable saved = br.EQueryP("spUTL_PIP_T_Inspection_ApprovalBatch_Void",
                    new SqlParameter[] {
                        new SqlParameter("@p_ApprovalBatchID", approvalBatchId),
                        new SqlParameter("@p_InspectionIDs", SqlDbType.VarChar, -1) { Value = selectedIds },
                        new SqlParameter("@p_EmployeeID", employeeId),
                        new SqlParameter("@p_CompanyID", companyId),
                        new SqlParameter("@p_LocationID", locationId),
                        new SqlParameter("@p_Remark", remark)
                    }, true, true);
                if (saved == null || saved.Rows.Count == 0)
                    throw new HttpException(500, "Void batch tidak mengembalikan status hasil.");
                return new
                {
                    success = true,
                    approvalBatchId = approvalBatchId,
                    voidCount = Convert.ToInt32(saved.Rows[0]["VoidCount"]),
                    remainingCount = Convert.ToInt32(saved.Rows[0]["RemainingCount"]),
                    batchStatus = Convert.ToString(saved.Rows[0]["BatchStatus"])
                };
            }
        }

        [WebMethod]
        public static object ApproveChiefApprovalBatch(long approvalBatchId, string employeeId,
            string companyId, string locationId)
        {
            RequireSameOriginPost();
            if (!IsInspectionSyncUploadEnabled())
                return InspectionSyncMaintenanceResponse();
            employeeId = GFC.CurrentEmployeeID();
            if (!IsInspectionAdministrator(employeeId))
                employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            using (var br = new WAL.BR.CF())
            {
                DataTable saved = br.EQueryP("spUTL_PIP_T_Inspection_ApprovalBatch_Approve",
                    new SqlParameter[] {
                        new SqlParameter("@p_ApprovalBatchID", approvalBatchId),
                        new SqlParameter("@p_EmployeeID", employeeId),
                        new SqlParameter("@p_CompanyID", companyId),
                        new SqlParameter("@p_LocationID", locationId)
                    }, true, true);
                return new
                {
                    success = true,
                    approvalBatchId = approvalBatchId,
                    approvedBy = employeeId,
                    inspectionCount = saved != null && saved.Rows.Count > 0
                        ? Convert.ToInt32(saved.Rows[0]["InspectionCount"]) : 0
                };
            }
        }

        [WebMethod(EnableSession = true)]
        public static object GenerateChiefApprovalBatchReports(long approvalBatchId, string employeeId,
            string companyId, string locationId)
        {
            RequireSameOriginPost();
            employeeId = GFC.CurrentEmployeeID();
            if (!IsInspectionAdministrator(employeeId))
                employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            GetChiefApprovalBatchDetail(approvalBatchId, employeeId, companyId, locationId);
            try
            {
                // Clean this Chief's previous manual Preview files only. Do not alter the
                // scheduler's ReportSnapshotFolder or its 30-day XLSX snapshots.
                CleanupInspectionReportStorage(approvalBatchId);
                ClearInspectionPreviewFilesForEmployee(employeeId);
                string previewFolder = GetInspectionPreviewFolderPath(employeeId);
                List<Dictionary<string, string>> reports = GenerateStandardBatchReports(
                    approvalBatchId, employeeId, companyId, locationId, false, "CHIEF_BATCH_REPORT_PREVIEW");
                List<Dictionary<string, string>> availableReports = reports
                    .Where(report => !String.IsNullOrWhiteSpace(report["StoragePath"]) &&
                        String.IsNullOrWhiteSpace(report["Error"]) &&
                        File.Exists(report["StoragePath"]))
                    .ToList();

                // Chief Preview must include the Daily Log workbook too, just like the
                // scheduled batch email. Write it to the employee preview folder only;
                // never touch the immutable scheduler snapshot folder.
                DataRow previewBatch;
                using (var br = new WAL.BR.CF())
                {
                    DataTable batchRows = br.EQueryP(@"
SELECT B.BatchNo,B.InspectionDate,B.ProfitCenterNo,
       ISNULL(MIN(I.SectionID),'') AS SectionID
FROM dbo.PIP_T_Inspection_ApprovalBatch B
LEFT JOIN dbo.PIP_T_Inspection I ON I.ApprovalBatchID=B.ApprovalBatchID
WHERE B.ApprovalBatchID=@BatchID
  AND B.CompanyID=@CompanyID AND B.LocationID=@LocationID
GROUP BY B.BatchNo,B.InspectionDate,B.ProfitCenterNo",
                        new SqlParameter[] {
                            new SqlParameter("@BatchID", approvalBatchId),
                            new SqlParameter("@CompanyID", companyId),
                            new SqlParameter("@LocationID", locationId)
                        });
                    if (batchRows == null || batchRows.Rows.Count == 0)
                        throw new InvalidOperationException("Data batch tidak ditemukan untuk membuat Daily Log Preview.");
                    previewBatch = batchRows.Rows[0];
                }

                bool dailyLogAdded = AddScheduledDailyLogSnapshot(
                    new Dictionary<string, ReportFileResult[]>(StringComparer.OrdinalIgnoreCase),
                    approvalBatchId, employeeId, companyId, locationId,
                    previewBatch, null, previewFolder);

                string[] dailyLogFiles = dailyLogAdded
                    ? Directory.GetFiles(previewFolder, "DAILYLOG_*", SearchOption.TopDirectoryOnly)
                    : new string[0];
                IEnumerable<string> zipFiles = availableReports.Select(report => report["StoragePath"])
                    .Concat(dailyLogFiles)
                    .Distinct(StringComparer.OrdinalIgnoreCase);
                string[] zipFileList = zipFiles.Where(File.Exists).ToArray();
                if (zipFileList.Length == 0)
                    throw new InvalidOperationException("Tidak ada file XLSX report yang berhasil dibuat untuk batch ini.");

                // Chief always receives one ZIP, even when the batch contains only one Inspection Type Code.
                string zipName = "INSPEC_CHIEF_BATCH_" +
                    approvalBatchId.ToString(CultureInfo.InvariantCulture) + "_Reports.zip";
                string zipPath = CreateInspectionReportZip(
                    zipFileList,
                    previewFolder, zipName);
                string downloadUrl = RegisterInspectionReportDownload(zipPath, zipName, true);
                return new
                {
                    success = true,
                    isZip = true,
                    reportCount = zipFileList.Length,
                    fileName = zipName,
                    downloadUrl = downloadUrl
                };
            }
            catch (Exception ex)
            {
                WriteReportErrorsLog("CHIEF_BATCH_REPORT_PREVIEW", approvalBatchId, "", "", "", ex);
                System.Diagnostics.Trace.TraceError("GenerateChiefApprovalBatchReports: " + ex);
                return new
                {
                    success = false,
                    message = HttpContext.Current.IsDebuggingEnabled
                        ? ex.GetBaseException().Message : "Gagal membuat report batch CHIEF."
                };
            }
        }

        [WebMethod(EnableSession = true)]
        public static object RecoverChiefApprovalBatchReportSnapshots(long approvalBatchId, string employeeId,
            string companyId, string locationId)
        {
            RequireSameOriginPost();
            employeeId = GFC.CurrentEmployeeID();
            if (!String.Equals((employeeId ?? "").Trim(), "sa", StringComparison.OrdinalIgnoreCase) ||
                !IsInspectionAdministrator(employeeId))
                throw new UnauthorizedAccessException("Repair Missing Reports hanya tersedia untuk login sa.");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            GetChiefApprovalBatchDetail(approvalBatchId, employeeId, companyId, locationId);

            if (approvalBatchId <= 0)
                throw new HttpException(400, "ApprovalBatchID tidak valid.");

            try
            {
                DataRow batch;
                using (var br = new WAL.BR.CF())
                {
                    DataTable rows = br.EQueryP(@"
SELECT B.BatchNo,B.InspectionDate,B.ProfitCenterNo,
       ISNULL(MIN(I.SectionID),'') AS SectionID,
       B.EmailStatus
FROM dbo.PIP_T_Inspection_ApprovalBatch B
LEFT JOIN dbo.PIP_T_Inspection I ON I.ApprovalBatchID=B.ApprovalBatchID
WHERE B.ApprovalBatchID=@BatchID
  AND B.CompanyID=@CompanyID AND B.LocationID=@LocationID
GROUP BY B.BatchNo,B.InspectionDate,B.ProfitCenterNo,B.EmailStatus",
                        new SqlParameter[] {
                            new SqlParameter("@BatchID", approvalBatchId),
                            new SqlParameter("@CompanyID", companyId),
                            new SqlParameter("@LocationID", locationId)
                        }, false, false);
                    if (rows == null || rows.Rows.Count != 1)
                        throw new HttpException(404, "Approval batch tidak ditemukan.");
                    batch = rows.Rows[0];
                }

                if (!String.Equals(Convert.ToString(batch["EmailStatus"]).Trim(), "SENT",
                    StringComparison.OrdinalIgnoreCase))
                    return new
                    {
                        success = false,
                        message = "Pemulihan snapshot hanya tersedia untuk batch dengan EmailStatus SENT. Email Chief tidak diubah atau dikirim ulang."
                    };

                // Reuse successful immutable snapshots and generate only missing Inspection Type XLSX files.
                // This path deliberately does not call SendStandardBatchEmail and does not change EmailStatus.
                List<Dictionary<string, string>> reports = GenerateStandardBatchReports(
                    approvalBatchId, employeeId, companyId, locationId, true,
                    "CHIEF_BATCH_REPORT_RECOVERY");

                string snapshotFolder = "";
                using (var br = new WAL.BR.CF())
                {
                    DataTable folder = br.EQueryP(@"
SELECT TOP 1 ReportSnapshotFolder
FROM dbo.PIP_T_Inspection_ApprovalBatch
WHERE ApprovalBatchID=@BatchID AND CompanyID=@CompanyID AND LocationID=@LocationID",
                        new SqlParameter[] {
                            new SqlParameter("@BatchID", approvalBatchId),
                            new SqlParameter("@CompanyID", companyId),
                            new SqlParameter("@LocationID", locationId)
                        }, false, false);
                    if (folder != null && folder.Rows.Count > 0)
                        snapshotFolder = Convert.ToString(folder.Rows[0]["ReportSnapshotFolder"]).Trim();
                }

                if (String.IsNullOrWhiteSpace(snapshotFolder) || !Directory.Exists(snapshotFolder))
                    throw new DirectoryNotFoundException("Folder snapshot batch tidak tersedia setelah proses generate.");

                var dailyLogFailures = new List<ScheduledChiefFailure>();
                bool dailyLogIncluded = Directory.GetFiles(
                    snapshotFolder, "DAILYLOG_*", SearchOption.TopDirectoryOnly).Length > 0;

                // Re-run the date-by-date snapshot check: this fills missing InspectionDate
                // workbooks even when an earlier recovery left only a partial Daily Log set.
                dailyLogIncluded = AddScheduledDailyLogSnapshot(
                    new Dictionary<string, ReportFileResult[]>(StringComparer.OrdinalIgnoreCase),
                    approvalBatchId, employeeId, companyId, locationId,
                    batch, dailyLogFailures) || dailyLogIncluded;

                List<Dictionary<string, string>> availableReports = reports
                    .Where(report =>
                        !String.IsNullOrWhiteSpace(report["StoragePath"]) &&
                        String.IsNullOrWhiteSpace(report["Error"]) &&
                        File.Exists(report["StoragePath"]))
                    .ToList();

                List<Dictionary<string, string>> failedReports = reports
                    .Where(report =>
                        String.IsNullOrWhiteSpace(report["StoragePath"]) ||
                        !String.IsNullOrWhiteSpace(report["Error"]) ||
                        !File.Exists(report["StoragePath"]))
                    .ToList();

                var failures = new List<Dictionary<string, string>>();
                foreach (Dictionary<string, string> report in failedReports)
                {
                    failures.Add(new Dictionary<string, string>
                    {
                        { "InspectionTypeCode", Convert.ToString(report["InspectionTypeCode"]) },
                        { "Error", Convert.ToString(report["Error"]) }
                    });
                }
                foreach (ScheduledChiefFailure failure in dailyLogFailures)
                {
                    failures.Add(new Dictionary<string, string>
                    {
                        { "InspectionTypeCode", "DAILY LOG" },
                        { "Error", Convert.ToString(failure.ErrorMessage) }
                    });
                }

                int snapshotFileCount = Directory.GetFiles(
                    snapshotFolder, "*.xlsx", SearchOption.TopDirectoryOnly).Length;
                string downloadUrl = "";
                if (snapshotFileCount > 0)
                {
                    string downloadToken = CreateScheduledChiefActionToken(
                        approvalBatchId, "DOWNLOAD", DateTime.UtcNow.AddDays(30));
                    string appRoot = (HttpContext.Current.Request.ApplicationPath ?? "").TrimEnd('/');
                    string origin = HttpContext.Current.Request.Url.GetLeftPart(UriPartial.Authority);
                    downloadUrl = origin + appRoot + "/Secure/inspection.aspx?chiefAction=download&token=" +
                        HttpUtility.UrlEncode(downloadToken);
                }

                return new
                {
                    success = failedReports.Count == 0 && dailyLogFailures.Count == 0,
                    downloadUrl = downloadUrl,
                    approvalBatchId = approvalBatchId,
                    batchNo = Convert.ToString(batch["BatchNo"]),
                    totalReportTypes = reports.Count,
                    availableReportTypes = availableReports.Count,
                    failedReportTypes = failedReports.Count,
                    dailyLogIncluded = dailyLogIncluded,
                    dailyLogFailureCount = dailyLogFailures.Count,
                    snapshotFileCount = snapshotFileCount,
                    failures = failures,
                    message = "Pemulihan XLSX selesai. Email Chief tidak dikirim ulang; link Download Reports pada email lama membaca folder snapshot batch ini."
                };
            }
            catch (Exception ex)
            {
                WriteReportErrorsLog("CHIEF_BATCH_REPORT_RECOVERY", approvalBatchId, "", "", "", ex);
                System.Diagnostics.Trace.TraceError(
                    "RecoverChiefApprovalBatchReportSnapshots failed. ApprovalBatchID={0}; Error={1}",
                    approvalBatchId, ex);
                return new
                {
                    success = false,
                    message = HttpContext.Current.IsDebuggingEnabled
                        ? ex.GetBaseException().Message
                        : "Gagal memulihkan XLSX report batch. Periksa App_Data/reporterrors.log."
                };
            }
        }

        private static string CreateScheduledChiefApprovalToken(
            long approvalBatchId, string employeeId, DateTime expiresUtc)
        {
            if (approvalBatchId <= 0 || String.IsNullOrWhiteSpace(employeeId))
                throw new InvalidOperationException("Approval batch dan NIK Chief wajib tersedia untuk membuat token.");

            Guid token = Guid.NewGuid();
            using (var br = new WAL.BR.CF())
            {
                br.EQueryP(@"
IF NOT EXISTS
(
    SELECT 1
    FROM dbo.PIP_T_Inspection_ApprovalBatch WITH (UPDLOCK,HOLDLOCK)
    WHERE ApprovalBatchID=@BatchID AND BatchStatus='PENDING'
)
BEGIN
    RAISERROR('Approval batch is not pending. A Chief approval token cannot be issued.',16,1);
    RETURN;
END;

UPDATE dbo.PIP_T_Inspection_ApprovalBatchApproverToken WITH (UPDLOCK,HOLDLOCK)
SET ApprovalToken=@Token,
    CreatedDateUtc=GETUTCDATE(),
    ExpiresDateUtc=@ExpiresUtc,
    UsedDateUtc=NULL,
    RevokedDateUtc=NULL
WHERE ApprovalBatchID=@BatchID AND EmployeeID=@EmployeeID;

IF @@ROWCOUNT=0
BEGIN
    INSERT dbo.PIP_T_Inspection_ApprovalBatchApproverToken
        (ApprovalBatchID,EmployeeID,ApprovalToken,CreatedDateUtc,ExpiresDateUtc,UsedDateUtc,RevokedDateUtc)
    VALUES
        (@BatchID,@EmployeeID,@Token,GETUTCDATE(),@ExpiresUtc,NULL,NULL);
END;",
                    new SqlParameter[] {
                        new SqlParameter("@BatchID", approvalBatchId),
                        new SqlParameter("@EmployeeID", employeeId.Trim()),
                        new SqlParameter("@Token", token),
                        new SqlParameter("@ExpiresUtc", expiresUtc)
                    }, false, true);
            }
            return token.ToString("N");
        }

        private static string CreateScheduledChiefActionToken(long approvalBatchId, string action, DateTime expiresUtc)
        {
            string payload = approvalBatchId.ToString(CultureInfo.InvariantCulture) + "|" +
                (action ?? "").Trim().ToUpperInvariant() + "|" +
                expiresUtc.Ticks.ToString(CultureInfo.InvariantCulture);
            byte[] protectedBytes = System.Web.Security.MachineKey.Protect(
                Encoding.UTF8.GetBytes(payload), "INSPEC", "ScheduledChiefAction", "v1");
            return HttpServerUtility.UrlTokenEncode(protectedBytes);
        }

        private static bool TryReadScheduledChiefActionToken(string token, string expectedAction, out long approvalBatchId)
        {
            approvalBatchId = 0;
            try
            {
                if (String.IsNullOrWhiteSpace(token)) return false;
                byte[] protectedBytes = HttpServerUtility.UrlTokenDecode(token);
                if (protectedBytes == null || protectedBytes.Length == 0) return false;
                byte[] raw = System.Web.Security.MachineKey.Unprotect(
                    protectedBytes, "INSPEC", "ScheduledChiefAction", "v1");
                string[] parts = Encoding.UTF8.GetString(raw ?? new byte[0]).Split('|');
                if (parts.Length != 3) return false;
                long batchId, expiresTicks;
                if (!Int64.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out batchId) ||
                    !Int64.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out expiresTicks) ||
                    batchId <= 0) return false;
                if (!String.Equals(parts[1], (expectedAction ?? "").Trim().ToUpperInvariant(), StringComparison.Ordinal))
                    return false;
                if (DateTime.UtcNow > new DateTime(expiresTicks, DateTimeKind.Utc)) return false;
                approvalBatchId = batchId;
                return true;
            }
            catch { return false; }
        }

        private static void WritePublicChiefActionPage(string title, string message)
        {
            HttpResponse response = HttpContext.Current.Response;
            response.Clear();
            response.ClearHeaders();
            response.ContentType = "text/html; charset=utf-8";
            response.BufferOutput = false;
            response.Write("<!doctype html><html><head><meta charset=\"utf-8\"><title>" +
                HttpUtility.HtmlEncode(title) +
                "</title></head><body style=\"font-family:Arial,sans-serif;padding:40px;\">" +
                "<h2>" + HttpUtility.HtmlEncode(title) + "</h2>" +
                "<p>" + HttpUtility.HtmlEncode(message) + "</p></body></html>");
            response.Flush();
            response.SuppressContent = true;
            HttpContext.Current.ApplicationInstance.CompleteRequest();
        }

        private static void DownloadScheduledChiefReports(string token)
        {
            long batchId;
            if (!TryReadScheduledChiefActionToken(token, "DOWNLOAD", out batchId))
            {
                WritePublicChiefActionPage("Link tidak valid", "Link download sudah tidak valid atau sudah kedaluwarsa.");
                return;
            }

            string snapshotFolder = "", profitCenter = "";
            DateTime inspectionDate = DateTime.MinValue;
            using (var br = new WAL.BR.CF())
            {
                DataTable batch = br.EQueryP(@"
SELECT TOP 1 ReportSnapshotFolder,ProfitCenterNo,InspectionDate
FROM dbo.PIP_T_Inspection_ApprovalBatch
WHERE ApprovalBatchID=@BatchID",
                    new SqlParameter[] { new SqlParameter("@BatchID", batchId) });
                if (batch == null || batch.Rows.Count == 0)
                {
                    WritePublicChiefActionPage("Batch tidak ditemukan", "Approval batch sudah tidak tersedia.");
                    return;
                }
                snapshotFolder = Convert.ToString(batch.Rows[0]["ReportSnapshotFolder"]).Trim();
                profitCenter = Convert.ToString(batch.Rows[0]["ProfitCenterNo"]).Trim();
                inspectionDate = Convert.ToDateTime(batch.Rows[0]["InspectionDate"]);
            }

            if (String.IsNullOrWhiteSpace(snapshotFolder) || !Directory.Exists(snapshotFolder))
            {
                WritePublicChiefActionPage("Report belum tersedia", "File report untuk batch ini belum berhasil dibuat.");
                return;
            }

            string[] reports = Directory.GetFiles(snapshotFolder, "*.xlsx");
            if (reports.Length == 0)
            {
                WritePublicChiefActionPage("Report belum tersedia", "Tidak ada file Excel yang tersedia untuk batch ini.");
                return;
            }

            string zipFolder = GetScheduledChiefZipFolder();
            string zipPath = Path.Combine(zipFolder,
                "INSPEC_CHIEF_" + batchId.ToString(CultureInfo.InvariantCulture) + "_" +
                Guid.NewGuid().ToString("N") + ".zip");
            string zipLockPath = zipPath + ".lock";
            FileStream zipLease = null;
            try
            {
                // Apply retention cleanup on download as well as at scheduler startup.
                CleanupScheduledChiefZipFiles();

                if (!Directory.Exists(zipFolder))
                    Directory.CreateDirectory(zipFolder);

                // Keep an exclusive lease until the response has been flushed. Cleanup
                // will skip this ZIP if another request tries to remove it concurrently.
                zipLease = new FileStream(zipLockPath, FileMode.OpenOrCreate,
                    FileAccess.ReadWrite, FileShare.None);

                ZipFile.CreateFromDirectory(snapshotFolder, zipPath, CompressionLevel.Fastest, false);
                string zipName = "INSPEC_" + SafeBatchReportSegment(profitCenter) + "_" +
                    inspectionDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "_Reports.zip";
                HttpResponse response = HttpContext.Current.Response;
                response.Clear();
                response.ClearHeaders();
                response.BufferOutput = false;
                response.ContentType = "application/zip";
                response.AddHeader("Content-Disposition", "attachment; filename=\"" + zipName + "\"");
                response.AddHeader("Content-Length", new FileInfo(zipPath).Length.ToString(CultureInfo.InvariantCulture));
                response.TransmitFile(zipPath);
                response.Flush();
                response.SuppressContent = true;
                HttpContext.Current.ApplicationInstance.CompleteRequest();
            }
            catch (Exception ex)
            {
                try { if (File.Exists(zipPath)) File.Delete(zipPath); }
                catch { }
                System.Diagnostics.Trace.TraceError("DownloadScheduledChiefReports: " + ex);
                WritePublicChiefActionPage("Gagal download report", "Report tidak dapat dipaketkan. Silakan hubungi Admin.");
            }
            finally
            {
                if (zipLease != null)
                {
                    zipLease.Dispose();
                    zipLease = null;
                }

                // The response has been flushed (or the request has failed), so this
                // download no longer needs its lease. Delete the lock even when the
                // ZIP itself was created successfully.
                try
                {
                    if (File.Exists(zipLockPath))
                        File.Delete(zipLockPath);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceWarning(
                        "Scheduled Chief ZIP lock cleanup skipped for " +
                        zipLockPath + ": " + ex.Message);
                }
            }
        }

        private static void ApproveScheduledChiefBatch(string token)
        {
            if (!IsInspectionSyncUploadEnabled())
            {
                WritePublicChiefActionPage("Maintenance", InspectionSyncMaintenanceMessage);
                return;
            }

            Guid approvalToken;
            if (!Guid.TryParseExact(token, "N", out approvalToken) || approvalToken == Guid.Empty)
            {
                WritePublicChiefActionPage("Link tidak valid", "Link approval sudah tidak valid atau sudah kedaluwarsa.");
                return;
            }

            try
            {
                DataTable saved;
                using (var br = new WAL.BR.CF())
                {
                    saved = br.EQueryP("spUTL_PIP_T_Inspection_ApprovalBatch_ApproveByEmailLink",
                        new SqlParameter[] { new SqlParameter("@p_ApprovalToken", approvalToken) }, true, true);
                }
                int count = saved != null && saved.Rows.Count > 0 ? Convert.ToInt32(saved.Rows[0]["InspectionCount"]) : 0;
                string profitCenter = saved != null && saved.Rows.Count > 0 ? Convert.ToString(saved.Rows[0]["ProfitCenterNo"]) : "";
                string approvedBy = saved != null && saved.Rows.Count > 0 ? Convert.ToString(saved.Rows[0]["ApprovedBy"]) : "";
                WritePublicChiefActionPage("Approval berhasil",
                    "Semua " + count.ToString("N0", CultureInfo.InvariantCulture) +
                    " inspection pada ProfitCenter " + profitCenter +
                    " sudah di-approve oleh NIK " + approvedBy +
                    ". Link approval ini sekarang tidak dapat digunakan lagi.");
            }
            catch (Exception ex)
            {
                string msg = ex.GetBaseException().Message ?? "";
                string userMessage =
                    msg.IndexOf("not available", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    msg.IndexOf("changed by another request", StringComparison.OrdinalIgnoreCase) >= 0
                    ? "Batch ini sudah di-approve oleh Chief lain. Link approval Anda sekarang tidak valid."
                    : (msg.IndexOf("token", StringComparison.OrdinalIgnoreCase) >= 0
                        ? "Link approval sudah tidak valid, kedaluwarsa, atau sudah pernah digunakan."
                        : "Approval tidak dapat diproses. Batch mungkin sudah berubah atau akses NIK Chief sudah tidak valid.");
                System.Diagnostics.Trace.TraceWarning("ApproveScheduledChiefBatch: " + ex);
                WritePublicChiefActionPage("Approval tidak dapat diproses", userMessage);
            }
        }

        private sealed class StandardBatchProcessResult
        {
            public bool success { get; set; }
            public long approvalBatchId { get; set; }
            public string batchNo { get; set; }
            public int inspectionCount { get; set; }
            public string emailStatus { get; set; }
            public string emailMessage { get; set; }
            public string emailError { get; set; }
        }

        private static string GetStandardBatchUserMessage(Exception error)
        {
            string diagnostic = "";
            try
            {
                diagnostic = error == null || error.GetBaseException() == null
                    ? "" : error.GetBaseException().Message ?? "";
            }
            catch { }
            string normalized = diagnostic.ToLowerInvariant();

            if (normalized.Contains("workflow comval") ||
                normalized.Contains("description must contain") ||
                (normalized.Contains("[spv]") && normalized.Contains("[chief]")))
                return "Pengaturan persetujuan belum lengkap. Data belum dapat dikirim ke Chief. Silakan hubungi Admin.";

            if (normalized.Contains("employee is not the configured spv"))
                return "Akun Anda belum terdaftar sebagai SPV untuk bagian ini. Silakan hubungi Admin.";

            if (normalized.Contains("no chief role is mapped") ||
                normalized.Contains("chief approver configuration is missing") ||
                normalized.Contains("configured chief approvers are inactive"))
                return "Penerima persetujuan Chief untuk bagian ini belum diatur dengan benar. Silakan hubungi Admin.";

            if (normalized.Contains("manual batches require one company") ||
                normalized.Contains("all inspections in one batch must have the same"))
                return "Batch manual harus berasal dari satu Section dan satu SPV Approved Date. Inspection Date boleh berbeda.";

            if (normalized.Contains("must include all eligible inspections"))
                return "Pilih seluruh inspeksi yang memenuhi syarat pada Section dan SPV Approved Date tersebut (gunakan Select All), lalu kirim kembali.";

            if (normalized.Contains("every selected inspection must be active"))
                return "Sebagian inspeksi yang dipilih sudah berubah atau belum memenuhi syarat untuk dikirim. Muat ulang daftar, lalu coba lagi.";

            if (normalized.Contains("daftar inspeksi tidak valid"))
                return "Pilihan inspeksi tidak valid. Muat ulang daftar inspeksi, lalu coba lagi.";

            return "Data belum berhasil dikirim ke Chief. Silakan coba kembali. Jika masalah tetap muncul, hubungi Admin.";
        }

        [WebMethod]
        public static object ValidateChiefApprovalBatchConfiguration(long[] inspectionIds,
            string employeeId, string companyId, string locationId)
        {
            RequireSameOriginPost();
            employeeId = GFC.CurrentEmployeeID();
            if (!IsInspectionAdministrator(employeeId))
                employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);

            if (inspectionIds == null || inspectionIds.Length == 0)
                return new { success = false, message = "Pilih inspeksi terlebih dahulu." };

            long[] ids = inspectionIds.Where(id => id > 0).Distinct().ToArray();
            if (ids.Length != inspectionIds.Length)
                return new { success = false, message = "Daftar inspeksi tidak valid atau mengandung duplikasi." };

            DataTable rows;
            using (var br = new WAL.BR.CF())
            {
                rows = br.EQueryP(@"
;WITH SelectedInspection AS
(
    SELECT DISTINCT CONVERT(BIGINT,LTRIM(RTRIM(X.val))) InspectionID
    FROM dbo.SplitStringConvertToTable(@InspectionIDs,',') X
    WHERE ISNULL(LTRIM(RTRIM(X.val)),'')<>''
),
SelectedProfitCenter AS
(
    SELECT DISTINCT I.SectionID,ISNULL(S.ProfitCenterNo,'') ProfitCenterNo,
           CASE UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,''))))
             WHEN 'PENG' THEN 'CHIEF_ENG'
             WHEN 'PSEC' THEN 'CHIEF_SEC'
             WHEN 'PHKP' THEN 'CHIEF_HK'
             ELSE '' END ChiefRole
    FROM SelectedInspection X
    JOIN dbo.PIP_T_Inspection I ON I.InspectionID=X.InspectionID
    JOIN dbo.PIP_M_Section S ON S.SectionID=I.SectionID
    WHERE I.CompanyID=@CompanyID AND I.LocationID=@LocationID
)
SELECT P.SectionID,P.ProfitCenterNo,P.ChiefRole,C.ID CommonValueID,
       ISNULL(C.Description,'') ChiefNIKs,
       LTRIM(RTRIM(ISNULL(N.val,''))) ChiefNIK,
       E.EmployeeID ValidEmployeeID
FROM SelectedProfitCenter P
LEFT JOIN dbo.SysWebCommonValue C
  ON C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
 AND C.ID=CONVERT(VARCHAR(30),@CompanyID)+CONVERT(VARCHAR(30),@LocationID)+';'+P.ChiefRole
OUTER APPLY dbo.SplitStringConvertToTable(ISNULL(C.Description,''),';') N
LEFT JOIN dbo.M_HRD_Employee E
  ON E.EmployeeID=LTRIM(RTRIM(ISNULL(N.val,'')))
ORDER BY P.ProfitCenterNo,P.SectionID,ChiefNIK",
                    new SqlParameter[] {
                        new SqlParameter("@InspectionIDs", String.Join(",", ids.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToArray())),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
            }

            var issues = new List<string>();
            var checkedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (rows == null || rows.Rows.Count == 0)
                issues.Add("Profit Center tidak dapat ditentukan dari inspeksi yang dipilih.");

            if (rows != null)
            {
                foreach (DataRow row in rows.Rows)
                {
                    string profitCenter = Convert.ToString(row["ProfitCenterNo"]).Trim();
                    string chiefRole = Convert.ToString(row["ChiefRole"]).Trim();
                    string section = Convert.ToString(row["SectionID"]).Trim();
                    string key = profitCenter + "|" + chiefRole;
                    if (!checkedKeys.Add(key)) continue;

                    string label = "Profit Center " + (String.IsNullOrWhiteSpace(profitCenter) ? "(kosong)" : profitCenter) +
                        (String.IsNullOrWhiteSpace(section) ? "" : " / Section " + section);

                    if (String.IsNullOrWhiteSpace(chiefRole))
                    {
                        issues.Add(label + ": ProfitCenterNo belum memiliki mapping Chief.");
                        continue;
                    }
                    if (row["CommonValueID"] == DBNull.Value)
                    {
                        issues.Add(label + ": COMVAL " + chiefRole + " tidak ditemukan.");
                        continue;
                    }

                    string configuredNiks = Convert.ToString(row["ChiefNIKs"]);
                    if (String.IsNullOrWhiteSpace(configuredNiks))
                    {
                        issues.Add(label + ": field Description COMVAL " + chiefRole + " masih kosong (NIK Chief belum diisi).");
                        continue;
                    }

                    var nikRows = rows.Select("ProfitCenterNo = '" + profitCenter.Replace("'", "''") +
                        "' AND ChiefRole = '" + chiefRole.Replace("'", "''") + "'");
                    bool hasValidNik = false;
                    foreach (DataRow nikRow in nikRows)
                    {
                        string nik = Convert.ToString(nikRow["ChiefNIK"]).Trim();
                        if (nik.Length == 0) continue;
                        if (nikRow["ValidEmployeeID"] == DBNull.Value)
                            issues.Add(label + ": NIK " + nik + " pada COMVAL " + chiefRole + " tidak ditemukan di M_HRD_Employee.");
                        else
                            hasValidNik = true;
                    }
                    if (!hasValidNik && !issues.Any(x => x.StartsWith(label + ":", StringComparison.OrdinalIgnoreCase)))
                        issues.Add(label + ": tidak ada NIK Chief yang valid pada COMVAL " + chiefRole + ".");
                }
            }

            return new
            {
                success = issues.Count == 0,
                message = issues.Count == 0 ? "" :
                    "Pengiriman dibatalkan. Konfigurasi Chief belum lengkap: " + String.Join(" ", issues.ToArray()),
                issues = issues
            };
        }

        [WebMethod]
        public static object CreateStandardApprovalBatch(long[] inspectionIds, string employeeId,
            string companyId, string locationId)
        {
            RequireSameOriginPost();
            if (!IsInspectionSyncUploadEnabled())
                throw new HttpException(503, InspectionSyncMaintenanceMessage);
            employeeId = GFC.CurrentEmployeeID();
            if (!IsInspectionAdministrator(employeeId))
                employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);

            StandardBatchProcessResult result;
            try
            {
                result = CreateStandardApprovalBatchCore(
                    inspectionIds, employeeId, companyId, locationId, false);
            }
            catch (Exception ex)
            {
                SqlParameter[] diagnosticParameters = new SqlParameter[] {
                    new SqlParameter("@p_InspectionIDs", inspectionIds == null ? "" :
                        String.Join(",", inspectionIds.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToArray())),
                    new SqlParameter("@p_EmployeeID", employeeId ?? ""),
                    new SqlParameter("@p_CompanyID", companyId ?? ""),
                    new SqlParameter("@p_LocationID", locationId ?? ""),
                    new SqlParameter("@p_IsScheduled", false)
                };
                WriteInspectionSyncError("Send Approval Batch to CHIEF", "", employeeId, null, ex,
                    "spUTL_PIP_T_Inspection_ApprovalBatch_Create", diagnosticParameters, "FAILED");
                System.Diagnostics.Trace.TraceError("CreateStandardApprovalBatch failed: " + ex);
                throw new HttpException(400, GetStandardBatchUserMessage(ex));
            }

            // Preserve the exact public WebMethod response shape used by inspection.js.
            return new
            {
                success = result.success,
                approvalBatchId = result.approvalBatchId,
                batchNo = result.batchNo,
                inspectionCount = result.inspectionCount,
                emailStatus = result.emailStatus,
                emailMessage = result.emailMessage
            };
        }

        // The manual SPV action and daily 06:00 scheduler share this single batch processor.
        private static StandardBatchProcessResult CreateStandardApprovalBatchCore(
            long[] inspectionIds, string employeeId, string companyId, string locationId, bool isScheduled,
            IList<ScheduledChiefFailure> reportFailureCollector = null,
            IDictionary<string, ReportFileResult[]> dailyLogReportCache = null)
        {
            if (!IsInspectionSyncUploadEnabled())
                throw new InvalidOperationException(InspectionSyncMaintenanceMessage);

            if (isScheduled &&
                (!String.Equals(employeeId, "sa", StringComparison.OrdinalIgnoreCase) || !IsInspectionAdministrator(employeeId)))
                throw new UnauthorizedAccessException("Scheduled batch requires the INSPEC administrator identity sa.");
            if (inspectionIds == null || inspectionIds.Length == 0)
                throw new HttpException(400, "Pilih minimal satu inspeksi untuk dibuatkan batch.");
            long[] ids = inspectionIds.Where(id => id > 0).Distinct().ToArray();
            if (ids.Length != inspectionIds.Length)
                throw new HttpException(400, "Daftar inspeksi tidak valid atau mengandung duplikasi.");

            // Existing CHIEF-batch records may be selected for report preview,
            // but must never be submitted to CHIEF a second time.
            using (var validationBr = new WAL.BR.CF())
            {
                DataTable alreadyBatched = validationBr.EQueryP(@"
SELECT I.InspectionID, I.InspectionNo, I.ApprovalBatchID
FROM dbo.PIP_T_Inspection I
WHERE I.InspectionID IN
(
    SELECT CONVERT(BIGINT, LTRIM(RTRIM(X.val)))
    FROM dbo.SplitStringConvertToTable(@InspectionIDs, ',') X
    WHERE ISNULL(LTRIM(RTRIM(X.val)), '') <> ''
)
AND ISNULL(I.ApprovalBatchID, 0) > 0",
                    new SqlParameter[] {
                        new SqlParameter("@InspectionIDs", String.Join(",", ids.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToArray()))
                    }, false, true);
                if (alreadyBatched != null && alreadyBatched.Rows.Count > 0)
                {
                    string batchInspectionList = String.Join(", ", alreadyBatched.AsEnumerable()
                        .Select(row => Convert.ToString(row["InspectionNo"]))
                        .Where(value => !String.IsNullOrWhiteSpace(value)).Take(5).ToArray());
                    throw new InvalidOperationException(
                        "Pengiriman ke CHIEF dibatalkan. Terdapat " +
                        alreadyBatched.Rows.Count.ToString(CultureInfo.InvariantCulture) +
                        " inspeksi yang sudah masuk CHIEF batch" +
                        (String.IsNullOrWhiteSpace(batchInspectionList) ? "." : ": " + batchInspectionList + ".") +
                        " Hapus inspeksi tersebut dari pilihan, lalu coba kembali.");
                }
            }

            if (!isScheduled)
                CleanupInspectionReportStorage(0);

            DataTable created;
            using (var br = new WAL.BR.CF())
            {
                if (isScheduled)
                {
                    created = br.EQueryP("spUTL_PIP_T_Inspection_ApprovalBatch_CreateScheduledProfitCenter",
                        new SqlParameter[] {
                            new SqlParameter("@p_InspectionIDs", SqlDbType.VarChar, -1) { Value = String.Join(",", ids.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToArray()) },
                            new SqlParameter("@p_EmployeeID", employeeId),
                            new SqlParameter("@p_CompanyID", companyId),
                            new SqlParameter("@p_LocationID", locationId)
                        }, true, true);
                }
                else
                {
                    created = br.EQueryP("spUTL_PIP_T_Inspection_ApprovalBatch_Create",
                        new SqlParameter[] {
                            new SqlParameter("@p_InspectionIDs", SqlDbType.VarChar, -1) { Value = String.Join(",", ids.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToArray()) },
                            new SqlParameter("@p_EmployeeID", employeeId),
                            new SqlParameter("@p_CompanyID", companyId),
                            new SqlParameter("@p_LocationID", locationId),
                            new SqlParameter("@p_IsScheduled", isScheduled)
                        }, true, true);
                }
            }
            if (created == null || created.Rows.Count == 0)
                throw new InvalidOperationException("Batch berhasil diproses tetapi header batch tidak dikembalikan.");

            long batchId = Convert.ToInt64(created.Rows[0]["ApprovalBatchID"]);
            string batchNo = Convert.ToString(created.Rows[0]["BatchNo"]);
            int reportTypeCount = Convert.ToInt32(created.Rows[0]["ReportTypeCount"]);
            bool emailEnabled = created.Rows[0]["EmailEnabled"] != DBNull.Value && Convert.ToBoolean(created.Rows[0]["EmailEnabled"]);
            string emailStatus = emailEnabled ? "FAILED" : "NOT_REQUIRED";
            string emailMessage = "";
            string emailFailureDetail = "";
            if (emailEnabled)
            {
                try
                {
                    // Use one timestamp in the email and persist that same value as SentDate
                    // only after the SMTP dispatch completes successfully.
                    DateTime batchSentAt = DateTime.Now;
                    string emailTo = SendStandardBatchEmail(batchId, employeeId, companyId, locationId,
                        created.Rows[0], reportTypeCount, isScheduled, batchSentAt, reportFailureCollector,
                        dailyLogReportCache);
                    emailStatus = "SENT";
                    using (var br = new WAL.BR.CF())
                    {
                        br.EQueryP(@"
UPDATE dbo.PIP_T_Inspection_ApprovalBatch
SET EmailStatus='SENT',EmailError=N'',EmailTo=@EmailTo,EmailAttemptCount=EmailAttemptCount+1,
    LastEmailAttemptDate=GETDATE(),SentDate=ISNULL(SentDate,@SentDate)
WHERE ApprovalBatchID=@BatchID",
                            new SqlParameter[] {
                                new SqlParameter("@EmailTo", emailTo),
                                new SqlParameter("@SentDate", SqlDbType.DateTime) { Value = batchSentAt },
                                new SqlParameter("@BatchID", batchId)
                            }, false, true);
                    }
                }
                catch (Exception emailError)
                {
                    string technicalEmailMessage = emailError.GetBaseException().Message;
                    emailFailureDetail = technicalEmailMessage;
                    emailMessage = "Batch sudah dibuat, tetapi email ke Chief belum berhasil dikirim. Silakan hubungi Admin.";
                    WriteInspectionSyncError("CreateStandardApprovalBatch email dispatch", "",
                        employeeId, null, emailError, "SendStandardBatchEmail", null, "BATCH_CREATED_EMAIL_FAILED");
                    System.Diagnostics.Trace.TraceError("CreateStandardApprovalBatch email: " + emailError);
                    using (var br = new WAL.BR.CF())
                    {
                        br.EQueryP(@"
UPDATE dbo.PIP_T_Inspection_ApprovalBatch
SET EmailStatus='FAILED',EmailError=@Error,EmailAttemptCount=EmailAttemptCount+1,
    LastEmailAttemptDate=GETDATE(),SentDate=NULL
WHERE ApprovalBatchID=@BatchID",
                            new SqlParameter[] {
                                new SqlParameter("@Error", technicalEmailMessage),
                                new SqlParameter("@BatchID", batchId)
                            }, false, true);
                    }
                }
            }
            return new StandardBatchProcessResult
            {
                success = true,
                approvalBatchId = batchId,
                batchNo = batchNo,
                inspectionCount = Convert.ToInt32(created.Rows[0]["InspectionCount"]),
                emailStatus = emailStatus,
                emailMessage = emailMessage,
                emailError = emailFailureDetail
            };
        }


        private sealed class ScheduledChiefFailure
        {
            public string CompanyID { get; set; }
            public string LocationID { get; set; }
            public string ProfitCenterNo { get; set; }
            public string SectionIDs { get; set; }
            public string InspectionDate { get; set; }
            public long ApprovalBatchID { get; set; }
            public string BatchNo { get; set; }
            public string FailureStage { get; set; }
            public string ErrorMessage { get; set; }
            public string InspectionTypeCode { get; set; }
            public string InspectionTypeName { get; set; }
            public string TemplateNo { get; set; }
            public string TemplateName { get; set; }
        }

        // One consolidated notice is sent to the NIK list configured in COMVAL:
        // AppID=INSPEC, CommonGroup=Scheduler, ID=CHIEF_BATCH_FAILURE_NOTIFY.
        // Description contains one or more EmployeeID values separated by semicolons.
        private static string CreateScheduledChiefFailureDownloadToken(Guid runId, DateTime expiresUtc)
        {
            string payload = runId.ToString("N") + "|FAILURE-DOWNLOAD|" +
                expiresUtc.Ticks.ToString(CultureInfo.InvariantCulture);
            byte[] protectedBytes = System.Web.Security.MachineKey.Protect(
                Encoding.UTF8.GetBytes(payload), "INSPEC", "ScheduledChiefFailureDownload", "v1");
            return HttpServerUtility.UrlTokenEncode(protectedBytes);
        }

        private static bool TryReadScheduledChiefFailureDownloadToken(string token, out Guid runId)
        {
            runId = Guid.Empty;
            try
            {
                if (String.IsNullOrWhiteSpace(token)) return false;
                byte[] protectedBytes = HttpServerUtility.UrlTokenDecode(token);
                if (protectedBytes == null || protectedBytes.Length == 0) return false;
                byte[] raw = System.Web.Security.MachineKey.Unprotect(
                    protectedBytes, "INSPEC", "ScheduledChiefFailureDownload", "v1");
                string[] parts = Encoding.UTF8.GetString(raw ?? new byte[0]).Split('|');
                Guid parsedRunId;
                long expiresTicks;
                if (parts.Length != 3 ||
                    !Guid.TryParseExact(parts[0], "N", out parsedRunId) ||
                    !String.Equals(parts[1], "FAILURE-DOWNLOAD", StringComparison.Ordinal) ||
                    !Int64.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out expiresTicks) ||
                    DateTime.UtcNow > new DateTime(expiresTicks, DateTimeKind.Utc))
                    return false;
                runId = parsedRunId;
                return true;
            }
            catch { return false; }
        }

        private static string GetScheduledChiefFailureXlsxFolder(Guid runId, DateTime reportDate)
        {
            return Path.Combine(GetInspectionApprovalBatchRoot(), "XLSX", "Failure",
                reportDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture), runId.ToString("N"));
        }

        private static void DownloadScheduledChiefFailureReport(string token)
        {
            Guid runId;
            if (!TryReadScheduledChiefFailureDownloadToken(token, out runId))
            {
                WritePublicChiefActionPage("Link tidak valid", "Link download failure report sudah tidak valid atau sudah kedaluwarsa.");
                return;
            }

            // Resolve by run ID under the dedicated Failure folder so a link remains
            // valid across midnight and server time zones.
            string failureRoot = Path.Combine(GetInspectionApprovalBatchRoot(), "XLSX", "Failure");
            string[] runFolders = Directory.Exists(failureRoot)
                ? Directory.GetDirectories(failureRoot, runId.ToString("N"), SearchOption.AllDirectories)
                : new string[0];
            if (runFolders.Length != 1)
            {
                WritePublicChiefActionPage("Report tidak tersedia", "File failure report sudah tidak tersedia.");
                return;
            }
            string xlsxFolder = runFolders[0];
            string[] reports = Directory.GetFiles(xlsxFolder, "*.xlsx", SearchOption.TopDirectoryOnly);
            if (reports.Length != 1)
            {
                WritePublicChiefActionPage("Report tidak tersedia", "File XLSX failure report tidak ditemukan.");
                return;
            }

            string zipFolder = GetScheduledChiefZipFolder();
            string zipPath = Path.Combine(zipFolder,
                "INSPEC_CHIEF_FAILURE_" + runId.ToString("N") + "_" + Guid.NewGuid().ToString("N") + ".zip");
            string zipLockPath = zipPath + ".lock";
            FileStream zipLease = null;
            try
            {
                CleanupScheduledChiefZipFiles();
                if (!Directory.Exists(zipFolder)) Directory.CreateDirectory(zipFolder);
                zipLease = new FileStream(zipLockPath, FileMode.OpenOrCreate,
                    FileAccess.ReadWrite, FileShare.None);
                ZipFile.CreateFromDirectory(xlsxFolder, zipPath, CompressionLevel.Fastest, false);

                HttpResponse response = HttpContext.Current.Response;
                response.Clear();
                response.ClearHeaders();
                response.BufferOutput = false;
                response.ContentType = "application/zip";
                response.AddHeader("Content-Disposition",
                    "attachment; filename=\"" + Path.GetFileNameWithoutExtension(reports[0]) + ".zip\"");
                response.AddHeader("Content-Length",
                    new FileInfo(zipPath).Length.ToString(CultureInfo.InvariantCulture));
                response.TransmitFile(zipPath);
                response.Flush();
                response.SuppressContent = true;
                HttpContext.Current.ApplicationInstance.CompleteRequest();
            }
            catch (Exception ex)
            {
                try { if (File.Exists(zipPath)) File.Delete(zipPath); } catch { }
                System.Diagnostics.Trace.TraceError("DownloadScheduledChiefFailureReport: " + ex);
                WritePublicChiefActionPage("Gagal download report", "Failure report tidak dapat dipaketkan. Silakan hubungi Admin.");
            }
            finally
            {
                if (zipLease != null) zipLease.Dispose();
                try { if (File.Exists(zipLockPath)) File.Delete(zipLockPath); }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceWarning("Scheduled Chief failure ZIP lock cleanup skipped: " + ex.Message);
                }
            }
        }

        // Resolve SectionID from the template master assignment, not from the
        // ApprovalBatch header. Scheduled batches intentionally have an empty header SectionID
        // because a ProfitCenter batch can contain multiple Sections.
        private static string ResolveScheduledChiefFailureTemplateSections(
            string templateNos, string inspectionTypeCode, string companyId, string locationId)
        {
            if (String.IsNullOrWhiteSpace(templateNos) ||
                String.IsNullOrWhiteSpace(inspectionTypeCode))
                return "";

            DataTable rows;
            using (var br = new WAL.BR.CF())
            {
                rows = br.EQueryP(@"
SELECT DISTINCT LTRIM(RTRIM(T.SectionID)) AS SectionID
FROM dbo.PIP_M_CheckListWOPM T
WHERE T.TemplateType='I'
  AND UPPER(LTRIM(RTRIM(ISNULL(T.InspectionTypeCode,''))))=
      UPPER(LTRIM(RTRIM(@InspectionTypeCode)))
  AND EXISTS
  (
      SELECT 1
      FROM dbo.SplitStringConvertToTable(@TemplateNos,',') X
      WHERE UPPER(LTRIM(RTRIM(X.val)))=
            UPPER(LTRIM(RTRIM(ISNULL(T.TemplateNo,''))))
  )
  AND
  (
      ISNULL(T.CompanyScope,'S')='A'
      OR
      (
          ';' + ISNULL(T.CompanyLocationList,'') + ';'
          LIKE '%;' + @CompanyID + @LocationID + ';%'
      )
  )
  AND ISNULL(LTRIM(RTRIM(T.SectionID)),'')<>''
ORDER BY SectionID",
                    new SqlParameter[] {
                        new SqlParameter("@TemplateNos", SqlDbType.VarChar, -1) {
                            Value = templateNos
                        },
                        new SqlParameter("@InspectionTypeCode", inspectionTypeCode ?? ""),
                        new SqlParameter("@CompanyID", companyId ?? ""),
                        new SqlParameter("@LocationID", locationId ?? "")
                    });
            }

            if (rows == null || rows.Rows.Count == 0)
                return "";

            return String.Join(", ", rows.AsEnumerable()
                .Select(row => Convert.ToString(row["SectionID"]).Trim())
                .Where(section => section.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(section => section, StringComparer.OrdinalIgnoreCase)
                .ToArray());
        }

        private static void SendScheduledChiefFailureNotification(
            Guid runId, DateTime inspectionDate, IList<ScheduledChiefFailure> failures)
        {
            if (failures == null || failures.Count == 0) return;

            string configuredNiks = "";
            using (var br = new WAL.BR.CF())
            {
                DataTable config = br.EQueryP(@"
SELECT LTRIM(RTRIM(ISNULL(Description,''))) RecipientNIKs
FROM dbo.SysWebCommonValue
WHERE AppID='INSPEC' AND CommonGroup='Scheduler'
  AND ID='CHIEF_BATCH_FAILURE_NOTIFY' AND IsDelete=0",
                    new SqlParameter[] { });

                // No active COMVAL (missing or IsDelete=1) means this notification
                // is disabled entirely. An active row with empty Description is
                // intentionally different: send the failure email to global BCC only.
                if (config == null || config.Rows.Count == 0)
                {
                    System.Diagnostics.Trace.TraceInformation(
                        "Scheduled Chief batch-failure notification skipped: CHIEF_BATCH_FAILURE_NOTIFY is missing or inactive.");
                    return;
                }
                if (config.Rows.Count != 1)
                    throw new InvalidOperationException(
                        "COMVAL INSPEC/Scheduler/CHIEF_BATCH_FAILURE_NOTIFY harus memiliki tepat satu record aktif.");

                configuredNiks = Convert.ToString(config.Rows[0]["RecipientNIKs"]).Trim();
            }

            string[] recipientNiks = configuredNiks.Split(';')
                .Select(nik => nik.Trim())
                .Where(nik => nik.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            string[] emailAddresses = new string[0];
            if (recipientNiks.Length > 0)
            {
                DataTable recipientRows;
                using (var br = new WAL.BR.CF())
                {
                    recipientRows = br.EQueryP(@"
SELECT DISTINCT LTRIM(RTRIM(E.EmployeeID)) EmployeeID,
       LTRIM(RTRIM(ISNULL(E.emailaddress,''))) EmailAddress
FROM dbo.M_HRD_Employee E
WHERE ISNULL(E.TerminationDate,'')=''
  AND EXISTS
  (
      SELECT 1 FROM dbo.SplitStringConvertToTable(@RecipientNIKs,';') X
      WHERE LTRIM(RTRIM(X.val))=E.EmployeeID
  )",
                        new SqlParameter[] { new SqlParameter("@RecipientNIKs", String.Join(";", recipientNiks)) });
                }

                var missingNiks = recipientNiks.Where(nik => recipientRows == null ||
                    !recipientRows.AsEnumerable().Any(row =>
                        String.Equals(Convert.ToString(row["EmployeeID"]).Trim(), nik,
                            StringComparison.OrdinalIgnoreCase) &&
                        !String.IsNullOrWhiteSpace(Convert.ToString(row["EmailAddress"]).Trim())))
                    .ToArray();
                if (missingNiks.Length > 0)
                    throw new InvalidOperationException(
                        "Email penerima notifikasi tidak ditemukan atau NIK tidak aktif: " +
                        String.Join(", ", missingNiks) + ".");

                emailAddresses = recipientRows.AsEnumerable()
                    .Select(row => Convert.ToString(row["EmailAddress"]).Trim())
                    .Where(address => address.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }

            // Always resolve the application-wide BCC independently of the NIK list.
            // When Description is empty, this is the sole recipient channel.
            List<string> failureBccAddresses =
                GetInspectionGlobalBccAddresses(String.Join(";", emailAddresses));
            if (emailAddresses.Length == 0 && failureBccAddresses.Count == 0)
            {
                System.Diagnostics.Trace.TraceWarning(
                    "Scheduled Chief batch-failure notification not sent: no NIK recipients and no active pip/bcc address.");
                return;
            }

            string fromAddress = "", fromName = "";
            using (var br = new WAL.BR.CF())
            {
                DataTable sender = br.EQueryP(@"
SELECT LTRIM(RTRIM(ISNULL(Description,''))) EmailAddress,
       LTRIM(RTRIM(ISNULL(GroupDescription,''))) EmployeeName
FROM dbo.SysWebCommonValue
WHERE AppID='pip' AND CommonGroup='AutoEmail' AND IsDelete=0
  AND ISNULL(LTRIM(RTRIM(Description)),'')<>''
  AND ISNULL(LTRIM(RTRIM(GroupDescription)),'')<>''",
                    new SqlParameter[] { });
                if (sender == null || sender.Rows.Count != 1)
                    throw new InvalidOperationException(
                        "AutoEmail harus memiliki tepat satu konfigurasi aktif untuk pengirim notifikasi.");
                fromAddress = Convert.ToString(sender.Rows[0]["EmailAddress"]).Trim();
                fromName = Convert.ToString(sender.Rows[0]["EmployeeName"]).Trim();
            }

            string host = ConfigurationManager.AppSettings["smtpHost"];
            int port;
            if (String.IsNullOrWhiteSpace(fromAddress) || String.IsNullOrWhiteSpace(fromName))
                throw new InvalidOperationException("Sender AutoEmail belum dikonfigurasi.");
            if (String.IsNullOrWhiteSpace(host) ||
                !Int32.TryParse(ConfigurationManager.AppSettings["smtpPort"], out port) || port <= 0)
                throw new InvalidOperationException("Konfigurasi SMTP aplikasi belum lengkap.");

            DateTime reportGeneratedAt = TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.UtcNow,
                TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"));
            string reportDate = reportGeneratedAt.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            string reportBaseName = "INSPEC_ChiefBatchReportErrors_" + reportDate;
            string xlsxFolder = GetScheduledChiefFailureXlsxFolder(runId, reportGeneratedAt.Date);
            if (!Directory.Exists(xlsxFolder))
                Directory.CreateDirectory(xlsxFolder);
            string excelPath = Path.Combine(xlsxFolder, reportBaseName + ".xlsx");
            try
            {
                using (var package = new OfficeOpenXml.ExcelPackage())
                {
                    OfficeOpenXml.ExcelWorksheet sheet =
                        package.Workbook.Worksheets.Add("Failure Details");
                    string[] headers = {
                        "Company", "Location", "Profit Center", "Section", "Inspection Date",
                        "Approval Batch ID", "Batch No", "Inspection Type Code",
                        "Inspection Type Name", "Template No", "Template Name",
                        "Failure Stage", "Technical Error"
                    };
                    for (int col = 0; col < headers.Length; col++)
                    {
                        sheet.Cells[1, col + 1].Value = headers[col];
                        sheet.Cells[1, col + 1].Style.Font.Bold = true;
                    }

                    int rowNo = 2;
                    var sectionMappingCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (ScheduledChiefFailure failure in failures)
                    {
                        string sectionSource = failure.SectionIDs ?? "";
                        if (!String.IsNullOrWhiteSpace(failure.TemplateNo) &&
                            !String.IsNullOrWhiteSpace(failure.InspectionTypeCode))
                        {
                            // One report row can represent several TemplateNo values.
                            // Resolve them against the master for this exact Company/Location/InspectionType.
                            string mappingKey = String.Join("|", new[] {
                                failure.CompanyID ?? "",
                                failure.LocationID ?? "",
                                failure.InspectionTypeCode ?? "",
                                failure.TemplateNo ?? ""
                            });
                            if (!sectionMappingCache.TryGetValue(mappingKey, out sectionSource))
                            {
                                sectionSource = ResolveScheduledChiefFailureTemplateSections(
                                    failure.TemplateNo, failure.InspectionTypeCode,
                                    failure.CompanyID, failure.LocationID);
                                sectionMappingCache[mappingKey] = sectionSource;
                            }
                        }

                        string[] sections = (sectionSource ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(section => section.Trim())
                            .Where(section => section.Length > 0)
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToArray();
                        if (sections.Length == 0)
                            sections = new[] { "(tidak teridentifikasi)" };

                        foreach (string section in sections)
                        {
                            object[] values = {
                                failure.CompanyID, failure.LocationID, failure.ProfitCenterNo, section,
                                failure.InspectionDate, failure.ApprovalBatchID > 0
                                    ? (object)failure.ApprovalBatchID : "",
                                String.IsNullOrWhiteSpace(failure.BatchNo) ? "-" : failure.BatchNo,
                                failure.InspectionTypeCode, failure.InspectionTypeName,
                                failure.TemplateNo, failure.TemplateName, failure.FailureStage,
                                failure.ErrorMessage
                            };
                            for (int col = 0; col < values.Length; col++)
                                sheet.Cells[rowNo, col + 1].Value = values[col];
                            rowNo++;
                        }
                    }

                    sheet.View.FreezePanes(2, 1);
                    sheet.Cells[1, 1, Math.Max(1, rowNo - 1), headers.Length].AutoFilter = true;
                    sheet.Cells[1, 1, Math.Max(1, rowNo - 1), headers.Length].AutoFitColumns();
                    sheet.Column(13).Width = 80;
                    sheet.Column(13).Style.WrapText = true;
                    package.SaveAs(new FileInfo(excelPath));
                }

                DateTime tokenExpiresUtc = DateTime.UtcNow.AddDays(30);
                string downloadToken = CreateScheduledChiefFailureDownloadToken(runId, tokenExpiresUtc);
                string appRoot = VirtualPathUtility.ToAbsolute("~/");
                string downloadUrl = HttpContext.Current.Request.Url.GetLeftPart(UriPartial.Authority) +
                    appRoot.TrimEnd('/') + "/Secure/inspection.aspx?chiefAction=failure-download&token=" +
                    HttpUtility.UrlEncode(downloadToken);

                var body = new StringBuilder();
                body.Append("<p>Scheduled Chief Batch INSPEC menemukan ")
                    .Append("<b>").Append(failures.Count.ToString(CultureInfo.InvariantCulture))
                    .Append("</b> kegagalan.</p>")
                    .Append("<p><b>Job Run ID:</b> ").Append(HttpUtility.HtmlEncode(runId.ToString("D")))
                    .Append("<br/><b>Approved Date:</b> ")
                    .Append(HttpUtility.HtmlEncode(inspectionDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture)))
                    .Append("</p><p>Rincian kegagalan tersedia dalam file Excel melalui link berikut:</p>")
                    .Append("<p><a href=\"").Append(HttpUtility.HtmlAttributeEncode(downloadUrl))
                    .Append("\"><b>Download Failure Report (XLSX)</b></a></p>")
                    .Append("<p>Link download berlaku selama 30 hari.</p>")
                    .Append("<p>Best Regards,<br/>IT Software</p>");

                string smtpPort = ConfigurationManager.AppSettings["smtpPort"];
                string smtpUseSSL = ConfigurationManager.AppSettings["smtpUseSSL"];
                string smtpHost = ConfigurationManager.AppSettings["smtpHost"];
                string smtpUser = ConfigurationManager.AppSettings["smtpUser"];
                string smtpPassword = ConfigurationManager.AppSettings["smtpPassword"];

                if (!GF.SendEmail(
                        fromAddress,
                        fromName,
                        String.Join(";", emailAddresses),
                        "INSPEC - Scheduled Chief Batch Failure - " +
                            inspectionDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
                        body.ToString(),
                        "",
                        String.Join(";", failureBccAddresses),
                        "",
                        "",
                        MailPriority.Normal,
                        smtpPort,
                        smtpUseSSL,
                        smtpHost,
                        smtpUser,
                        smtpPassword))
                    throw new InvalidOperationException("GF.SendEmail returned false.");
            }
            catch
            {
                try
                {
                    if (Directory.Exists(xlsxFolder))
                        Directory.Delete(xlsxFolder, true);
                }
                catch (Exception cleanupError)
                {
                    System.Diagnostics.Trace.TraceWarning(
                        "Unable to clean failed Chief failure XLSX notification folder {0}: {1}",
                        xlsxFolder, cleanupError.Message);
                }
                throw;
            }
        }

        // Sends a monitoring-only Chief email when a ProfitCenter has active Inspection (TemplateType I)
        // templates and active versions, but has no SPV-approved inspection for the target date.
        // No approval batch, XLSX report, download token, or approval token is created for this case.
        private static void SendScheduledZeroInspectionChiefEmail(
            string companyId, string locationId, string profitCenterNo,
            DateTime approvedDate, DataTable templateRows)
        {
            if (templateRows == null || templateRows.Rows.Count == 0)
                throw new InvalidOperationException("Tidak ada template Inspection aktif untuk zero-inspection notification.");

            string chiefRole = String.Equals(profitCenterNo, "PENG", StringComparison.OrdinalIgnoreCase)
                ? "CHIEF_ENG"
                : (String.Equals(profitCenterNo, "PSEC", StringComparison.OrdinalIgnoreCase)
                    ? "CHIEF_SEC"
                    : (String.Equals(profitCenterNo, "PHKP", StringComparison.OrdinalIgnoreCase)
                        ? "CHIEF_HK" : ""));

            if (chiefRole == "")
                throw new InvalidOperationException("ProfitCenter tidak memiliki mapping CHIEF role: " + profitCenterNo);

            string chiefConfigId = (companyId ?? "").Trim() + (locationId ?? "").Trim() + ";" + chiefRole;
            string configuredNiks = "";
            using (var br = new WAL.BR.CF())
            {
                DataTable config = br.EQueryP(@"
SELECT TOP 1 LTRIM(RTRIM(ISNULL(Description,''))) RecipientNIKs
FROM dbo.SysWebCommonValue
WHERE AppID='INSPEC' AND CommonGroup='EmailApproval'
  AND ID=@ConfigID AND IsDelete=0",
                    new SqlParameter[] { new SqlParameter("@ConfigID", chiefConfigId) });
                if (config == null || config.Rows.Count != 1)
                    throw new InvalidOperationException("Konfigurasi CHIEF tidak ditemukan untuk " + profitCenterNo + ".");
                configuredNiks = Convert.ToString(config.Rows[0]["RecipientNIKs"]).Trim();
            }

            string[] recipientNiks = configuredNiks.Split(';')
                .Select(nik => nik.Trim())
                .Where(nik => nik.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (recipientNiks.Length == 0)
                throw new InvalidOperationException("Daftar NIK CHIEF kosong untuk " + profitCenterNo + ".");

            DataTable recipientRows;
            using (var br = new WAL.BR.CF())
            {
                recipientRows = br.EQueryP(@"
SELECT DISTINCT LTRIM(RTRIM(E.EmployeeID)) EmployeeID,
       LTRIM(RTRIM(ISNULL(E.emailaddress,''))) EmailAddress,
       LTRIM(RTRIM(ISNULL(E.Name,''))) EmployeeName
FROM dbo.SplitStringConvertToTable(@RecipientNIKs,';') X
JOIN dbo.M_HRD_Employee E ON E.EmployeeID=LTRIM(RTRIM(X.val))
WHERE E.CompanyID=@CompanyID
  AND ISNULL(E.TerminationDate,'')=''
  AND ISNULL(LTRIM(RTRIM(E.emailaddress)),'')<>''
  AND EXISTS
  (
      SELECT 1 FROM dbo.SysWebUser SU
      WHERE SU.EmployeeID=E.EmployeeID AND SU.IsActive=1
        AND EXISTS
        (
            SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo',SU.EmployeeID,'') M
            WHERE M.MenuID='20022'
        )
  )
  AND
  (
      EXISTS
      (
          SELECT 1 FROM dbo.SysWebUserCompanyLocation CL
          WHERE CL.UserID=E.EmployeeID AND CL.AppID='pip'
            AND CL.CompanyID=@CompanyID AND CL.LocationID=@LocationID
      )
      OR EXISTS
      (
          SELECT 1 FROM dbo.F_SelectOneLogin('pip',E.EmployeeID,'') L
          WHERE L.CompanyID=@CompanyID AND L.LocationID=@LocationID
      )
  )",
                    new SqlParameter[] {
                        new SqlParameter("@RecipientNIKs", String.Join(";", recipientNiks)),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
            }

            string[] missingNiks = recipientNiks.Where(nik => recipientRows == null ||
                !recipientRows.AsEnumerable().Any(row =>
                    String.Equals(Convert.ToString(row["EmployeeID"]).Trim(), nik,
                        StringComparison.OrdinalIgnoreCase) &&
                    !String.IsNullOrWhiteSpace(Convert.ToString(row["EmailAddress"]).Trim())))
                .ToArray();
            if (missingNiks.Length > 0)
                throw new InvalidOperationException(
                    "CHIEF tidak aktif, tidak memiliki email, atau tidak memiliki akses approval Company/Location: " +
                    String.Join(", ", missingNiks) + ".");

            string emailTo = String.Join(";", recipientRows.AsEnumerable()
                .Select(row => Convert.ToString(row["EmailAddress"]).Trim())
                .Where(address => address.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray());

            var chiefBccAddresses = new List<string>();
            using (var br = new WAL.BR.CF())
            {
                DataTable bccRows = br.EQueryP(@"
SELECT DISTINCT LTRIM(RTRIM(E.emailaddress)) EmailAddress
FROM dbo.SysWebCommonValue C
CROSS APPLY dbo.SplitStringConvertToTable(ISNULL(C.Description,''),';') X
INNER JOIN dbo.M_HRD_Employee E ON E.EmployeeID=LTRIM(RTRIM(X.val))
WHERE C.AppID='INSPEC' AND C.CommonGroup='Scheduler'
  AND C.ID=@BccConfigID AND C.IsDelete=0
  AND LTRIM(RTRIM(ISNULL(X.val,'')))<>''
  AND LTRIM(RTRIM(ISNULL(E.emailaddress,'')))<>''
  AND ISNULL(E.TerminationDate,'')=''
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.SplitStringConvertToTable(@ChiefEmails,';') T
      WHERE LTRIM(RTRIM(T.val))=LTRIM(RTRIM(E.emailaddress))
  )",
                    new SqlParameter[] {
                        new SqlParameter("@BccConfigID", (companyId ?? "").Trim() + (locationId ?? "").Trim() + "_CHIEFBCC"),
                        new SqlParameter("@ChiefEmails", emailTo)
                    });
                if (bccRows != null)
                    chiefBccAddresses = bccRows.AsEnumerable()
                        .Select(row => Convert.ToString(row["EmailAddress"]).Trim())
                        .Where(address => address.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            }

            chiefBccAddresses = MergeInspectionBccAddresses(
                chiefBccAddresses, GetInspectionGlobalBccAddresses(
                    String.Join(";", recipientRows.AsEnumerable()
                        .Select(row => Convert.ToString(row["EmailAddress"]).Trim())
                        .Where(address => address.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray())));

            string fromAddress = "";
            using (var br = new WAL.BR.CF())
            {
                DataTable sender = br.EQueryP(@"
SELECT LTRIM(RTRIM(ISNULL(Description,''))) EmailAddress,
       LTRIM(RTRIM(ISNULL(GroupDescription,''))) EmployeeName
FROM dbo.SysWebCommonValue
WHERE AppID='pip' AND CommonGroup='AutoEmail' AND IsDelete=0
  AND ISNULL(LTRIM(RTRIM(Description)),'')<>''
  AND ISNULL(LTRIM(RTRIM(GroupDescription)),'')<>''",
                    new SqlParameter[] { });
                if (sender == null || sender.Rows.Count != 1)
                    throw new InvalidOperationException("AutoEmail harus memiliki tepat satu konfigurasi aktif untuk pengirim email Chief.");
                fromAddress = Convert.ToString(sender.Rows[0]["EmailAddress"]).Trim();
            }
            if (String.IsNullOrWhiteSpace(fromAddress))
                throw new InvalidOperationException("Sender AutoEmail belum dikonfigurasi.");

            string smtpPort = ConfigurationManager.AppSettings["smtpPort"];
            string smtpUseSSL = ConfigurationManager.AppSettings["smtpUseSSL"];
            string smtpHost = ConfigurationManager.AppSettings["smtpHost"];
            string smtpUser = ConfigurationManager.AppSettings["smtpUser"];
            string smtpPassword = ConfigurationManager.AppSettings["smtpPassword"];
            int parsedPort;
            if (String.IsNullOrWhiteSpace(smtpHost) ||
                !Int32.TryParse(smtpPort, out parsedPort) || parsedPort <= 0)
                throw new InvalidOperationException("Konfigurasi SMTP aplikasi belum lengkap.");

            int pendingSpvTemplateCount = templateRows.AsEnumerable()
                .Count(row => Convert.ToInt32(row["PendingSPVInspectionCount"]) > 0);
            int noInspectionTemplateCount = Math.Max(0, templateRows.Rows.Count - pendingSpvTemplateCount);
            int pendingSpvInspectionCount = templateRows.AsEnumerable()
                .Sum(row => Convert.ToInt32(row["PendingSPVInspectionCount"]));
            string dateText = approvedDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);

            foreach (DataRow recipient in recipientRows.Rows)
            {
                string recipientEmployeeId = Convert.ToString(recipient["EmployeeID"]).Trim();
                string recipientEmail = Convert.ToString(recipient["EmailAddress"]).Trim();
                string recipientName = Convert.ToString(recipient["EmployeeName"]).Trim();
                var body = new StringBuilder();
                body.Append("<p>Dear Mr/Mrs ")
                    .Append(HttpUtility.HtmlEncode(String.IsNullOrWhiteSpace(recipientName) ? "Chief" : recipientName))
                    .Append(",</p>")
                    .Append("<p>Monitoring INSPEC untuk Profit Center ")
                    .Append(HttpUtility.HtmlEncode(profitCenterNo))
                    .Append(" menunjukkan tidak ada inspeksi yang di-approve SPV pada tanggal ")
                    .Append(HttpUtility.HtmlEncode(dateText)).Append(".</p>")
                    .Append("<p><b>Profit Center:</b> ").Append(HttpUtility.HtmlEncode(profitCenterNo))
                    .Append("<br/><b>Tanggal monitoring:</b> ").Append(HttpUtility.HtmlEncode(dateText))
                    .Append("<br/><b>SPV-approved inspections:</b> 0")
                    .Append("<br/><b>Inspeksi menunggu approval SPV:</b> ")
                    .Append(pendingSpvInspectionCount.ToString(CultureInfo.InvariantCulture))
                    .Append("<br/><b>XLSX report files:</b> 0</p>")
                    .Append("<h3>Monitoring Template Inspeksi</h3>")
                    .Append("<p><b>Belum ada inspeksi:</b> ")
                    .Append(noInspectionTemplateCount.ToString(CultureInfo.InvariantCulture))
                    .Append("<br/><b>Ada inspeksi, menunggu approval SPV:</b> ")
                    .Append(pendingSpvTemplateCount.ToString(CultureInfo.InvariantCulture))
                    .Append("</p>")
                    .Append("<table border=\"1\" cellpadding=\"5\" cellspacing=\"0\" style=\"border-collapse:collapse;width:100%\">")
                    .Append("<tr><th>No.</th><th>Section</th><th>Type Code</th><th>Inspection Type Name</th><th>Template No</th><th>Template Name</th><th>Status</th><th>Pending SPV</th></tr>");

                int rowNo = 0;
                foreach (DataRow templateRow in templateRows.Rows)
                {
                    rowNo++;
                    int pendingCount = Convert.ToInt32(templateRow["PendingSPVInspectionCount"]);
                    string statusText = String.Equals(Convert.ToString(templateRow["MonitoringStatus"]), "PENDING_SPV", StringComparison.OrdinalIgnoreCase)
                        ? "PENDING SPV" : "BELUM ADA INSPEKSI";
                    body.Append("<tr><td>").Append(rowNo.ToString(CultureInfo.InvariantCulture))
                        .Append("</td><td>").Append(HttpUtility.HtmlEncode(Convert.ToString(templateRow["SectionID"])))
                        .Append("</td><td>").Append(HttpUtility.HtmlEncode(Convert.ToString(templateRow["InspectionTypeCode"])))
                        .Append("</td><td>").Append(HttpUtility.HtmlEncode(Convert.ToString(templateRow["InspectionTypeName"])))
                        .Append("</td><td>").Append(HttpUtility.HtmlEncode(Convert.ToString(templateRow["TemplateNo"])))
                        .Append("</td><td>").Append(HttpUtility.HtmlEncode(Convert.ToString(templateRow["TemplateName"])))
                        .Append("</td><td><b>").Append(HttpUtility.HtmlEncode(statusText)).Append("</b></td>")
                        .Append("<td>").Append(pendingCount.ToString(CultureInfo.InvariantCulture)).Append("</td></tr>");
                }
                body.Append("</table>")
                    .Append("<p>Best Regards,<br/>IT Software</p>");

                if (!GF.SendEmail(
                        fromAddress,
                        "IT Software",
                        recipientEmail,
                        "INSPEC - Zero Inspection Monitoring - " + profitCenterNo + " - " + dateText,
                        body.ToString(),
                        "",
                        String.Join(";", chiefBccAddresses),
                        "",
                        "",
                        MailPriority.Normal,
                        smtpPort,
                        smtpUseSSL,
                        smtpHost,
                        smtpUser,
                        smtpPassword))
                    throw new InvalidOperationException(
                        "GF.SendEmail returned false untuk Chief NIK " + recipientEmployeeId + ".");
            }
        }

        // Called only after Login.aspx has validated the scheduler HMAC and one-time nonce.
        // Scheduled batches are grouped by Company + Location + ProfitCenter + ApprovedDate,
        // so each configured Chief receives one individualized email per ProfitCenter even when it contains multiple Sections.
        public static object RunScheduledChiefBatch()
        {
            if (!IsInspectionSyncUploadEnabled())
                throw new InvalidOperationException(InspectionSyncMaintenanceMessage);
            const string systemEmployeeId = "sa";
            if (!IsInspectionAdministrator(systemEmployeeId))
                throw new UnauthorizedAccessException("NIK sa belum terdaftar sebagai INSPEC administrator.");

            DateTime? approvedDateOverride = null;
            using (var br = new WAL.BR.CF())
            {
                DataTable testDateConfig = br.EQueryP(@"
SELECT TOP 1 LTRIM(RTRIM(ISNULL(Description,''))) ApprovedDate
FROM dbo.SysWebCommonValue
WHERE AppID='INSPEC' AND CommonGroup='Scheduler'
  AND ID='CHIEF_BATCH_TEST_APPROVED_DATE' AND IsDelete=0",
                    new SqlParameter[] { });

                if (testDateConfig != null && testDateConfig.Rows.Count > 0)
                {
                    string configuredApprovedDate = Convert.ToString(testDateConfig.Rows[0]["ApprovedDate"]).Trim();
                    if (!String.IsNullOrWhiteSpace(configuredApprovedDate))
                    {
                        DateTime parsedApprovedDate;
                        if (!DateTime.TryParseExact(configuredApprovedDate, "yyyy-MM-dd",
                            CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedApprovedDate))
                            throw new ConfigurationErrorsException(
                                "COMVAL CHIEF_BATCH_TEST_APPROVED_DATE harus menggunakan format yyyy-MM-dd.");

                        string configuredDatabase = (ConfigurationManager.AppSettings["DB_Name"] ?? "").Trim();
                        if (String.Equals(configuredDatabase, "MULIA", StringComparison.OrdinalIgnoreCase))
                            throw new ConfigurationErrorsException(
                                "CHIEF_BATCH_TEST_APPROVED_DATE hanya boleh digunakan pada database testing.");

                        approvedDateOverride = parsedApprovedDate.Date;
                    }
                }
            }

            Guid runId = Guid.NewGuid();
            int groupsProcessed = 0, groupsFailed = 0, batchesCreated = 0;
            int inspectionsBatched = 0, emailsSent = 0, emailsFailed = 0;
            var failureNotifications = new List<ScheduledChiefFailure>();
            var reportGenerationFailures = new List<ScheduledChiefFailure>();
            var scheduledDailyLogReportCache =
                new Dictionary<string, ReportFileResult[]>(StringComparer.OrdinalIgnoreCase);
            string failureNotificationStatus = "NOT_REQUIRED";
            string reportFailureNotificationStatus = "NOT_REQUIRED";
            DataTable lockResult;
            using (var br = new WAL.BR.CF())
            {
                lockResult = br.EQueryP("spUTL_INSPEC_Scheduler_AcquireLock",
                    new SqlParameter[] { new SqlParameter("@p_RunID", runId) }, true, true);
            }
            bool lockAcquired = lockResult != null && lockResult.Rows.Count > 0 &&
                Convert.ToInt32(lockResult.Rows[0]["Acquired"]) == 1;
            if (!lockAcquired)
                throw new HttpException(409, "Scheduled Chief Batch sedang berjalan pada instance lain.");

            try
            {
                // Keep Chief download ZIPs for 24 hours and failure XLSX reports for 30 days.
                CleanupScheduledChiefZipFiles();
                CleanupExpiredScheduledChiefFailureReports();

                using (var br = new WAL.BR.CF())
                {
                    br.EQueryP(@"
INSERT dbo.INSPEC_SchedulerRunLog
(JobRunID,StartedDate,RunStatus,SectionsProcessed,SectionsFailed,BatchesCreated,InspectionsBatched,EmailsSent,EmailsFailed,Summary,ErrorMessage)
VALUES (@RunID,GETDATE(),'RUNNING',0,0,0,0,0,0,N'',N'')",
                        new SqlParameter[] { new SqlParameter("@RunID", runId) }, false, true);
                }

                // Pick up previously failed scheduler emails whose failure notice has not yet been sent.
                DataTable previousEmailFailures;
                using (var br = new WAL.BR.CF())
                {
                    previousEmailFailures = br.EQueryP(@"
SELECT B.ApprovalBatchID,B.BatchNo,B.CompanyID,B.LocationID,B.ProfitCenterNo,
       B.InspectionDate,B.EmailError,I.SectionID
FROM dbo.PIP_T_Inspection_ApprovalBatch B
LEFT JOIN dbo.PIP_T_Inspection I ON I.ApprovalBatchID=B.ApprovalBatchID
WHERE B.CreatedBy='sa' AND B.BatchStatus='PENDING' AND B.EmailStatus='FAILED'
  AND B.FailureNoticeSentDate IS NULL
ORDER BY B.CreatedDate,B.ApprovalBatchID,I.SectionID",
                        new SqlParameter[] { });
                }
                if (previousEmailFailures != null && previousEmailFailures.Rows.Count > 0)
                {
                    foreach (var failedBatch in previousEmailFailures.AsEnumerable()
                        .GroupBy(row => Convert.ToInt64(row["ApprovalBatchID"])))
                    {
                        DataRow failed = failedBatch.First();
                        string failedSections = String.Join(", ", failedBatch
                            .Select(row => Convert.ToString(row["SectionID"]).Trim())
                            .Where(section => section.Length > 0)
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .OrderBy(section => section, StringComparer.OrdinalIgnoreCase).ToArray());
                        failureNotifications.Add(new ScheduledChiefFailure
                        {
                            CompanyID = Convert.ToString(failed["CompanyID"]).Trim(),
                            LocationID = Convert.ToString(failed["LocationID"]).Trim(),
                            ProfitCenterNo = Convert.ToString(failed["ProfitCenterNo"]).Trim(),
                            SectionIDs = String.IsNullOrWhiteSpace(failedSections) ? "(tidak teridentifikasi)" : failedSections,
                            InspectionDate = Convert.ToDateTime(failed["InspectionDate"]).ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
                            ApprovalBatchID = Convert.ToInt64(failed["ApprovalBatchID"]),
                            BatchNo = Convert.ToString(failed["BatchNo"]).Trim(),
                            FailureStage = "Kegagalan email/report tersimpan dari proses sebelumnya",
                            ErrorMessage = Convert.ToString(failed["EmailError"])
                        });
                    }
                }

                CleanupInspectionReportStorage(0);

                DataTable groups;
                using (var br = new WAL.BR.CF())
                {
                    groups = br.EQueryP(@"
DECLARE @TargetApprovedDate DATETIME;
SET @TargetApprovedDate=ISNULL(@ApprovedDate,DATEADD(DAY,DATEDIFF(DAY,0,GETDATE())-1,0));
SELECT DISTINCT I.CompanyID,I.LocationID,
       UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,'')))) ProfitCenterNo,
       @TargetApprovedDate InspectionDate
FROM dbo.PIP_T_Inspection I
JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
JOIN dbo.PIP_M_Section S ON S.SectionID=I.SectionID
WHERE ISNULL(I.IsActive,1)=1 AND I.Status='DONE'
  AND ISNULL(I.IsSubmitted,0)=1 AND ISNULL(I.IsApproved,0)=1
  AND I.ApprovedDate>=@TargetApprovedDate
  AND I.ApprovedDate<DATEADD(DAY,1,@TargetApprovedDate)
  AND I.ApprovalBatchID IS NULL
  AND NOT (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')
  AND ((ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='STANDARD' AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD')
       OR (ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH' AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
           AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM' AND ISNULL(I.IsApproved1,0)=0))
  AND ISNULL(LTRIM(RTRIM(I.InspectionTypeCode)),'')<>''
  AND ISNULL(LTRIM(RTRIM(S.ProfitCenterNo)),'') IN ('PENG','PSEC','PHKP')
ORDER BY I.CompanyID,I.LocationID,ProfitCenterNo",
                        new SqlParameter[] {
                            new SqlParameter("@ApprovedDate", SqlDbType.DateTime) {
                                Value = approvedDateOverride.HasValue ? (object)approvedDateOverride.Value : DBNull.Value
                            }
                        });
                }

                if (groups != null)
                {
                    foreach (DataRow group in groups.Rows)
                    {
                        string companyId = Convert.ToString(group["CompanyID"]).Trim();
                        string locationId = Convert.ToString(group["LocationID"]).Trim();
                        string profitCenterNo = Convert.ToString(group["ProfitCenterNo"]).Trim();
                        string groupLogKey = "PC:" + profitCenterNo;
                        DateTime batchDate = Convert.ToDateTime(group["InspectionDate"]);
                        int groupBatches = 0, groupInspections = 0;
                        int groupEmails = 0, groupEmailFailed = 0;
                        string groupStatus = "SUCCESS", groupError = "";
                        string groupSections = "", groupBatchNo = "";
                        long groupBatchId = 0;
                        groupsProcessed++;
                        try
                        {
                            using (var br = new WAL.BR.CF())
                            {
                                br.EQueryP("spUTL_INSPEC_Scheduler_RenewLock",
                                    new SqlParameter[] { new SqlParameter("@p_RunID", runId) }, true, true);
                            }

                            DataTable queued;
                            using (var br = new WAL.BR.CF())
                            {
                                queued = br.EQueryP(@"
DECLARE @TargetApprovedDate DATETIME;
SET @TargetApprovedDate=ISNULL(@ApprovedDate,DATEADD(DAY,DATEDIFF(DAY,0,GETDATE())-1,0));
SELECT I.InspectionID,I.SectionID
FROM dbo.PIP_T_Inspection I
JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
JOIN dbo.PIP_M_Section S ON S.SectionID=I.SectionID
WHERE I.CompanyID=@CompanyID AND I.LocationID=@LocationID
  AND UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,''))))=@ProfitCenterNo
  AND ISNULL(I.IsActive,1)=1 AND I.Status='DONE'
  AND ISNULL(I.IsSubmitted,0)=1 AND ISNULL(I.IsApproved,0)=1
  AND I.ApprovedDate>=@TargetApprovedDate
  AND I.ApprovedDate<DATEADD(DAY,1,@TargetApprovedDate)
  AND I.ApprovalBatchID IS NULL
  AND NOT (ISNULL(I.ReasonVoid,'')<>'' OR ISNULL(I.ReasonVoid1,'')<>'' OR ISNULL(I.ReasonVoid2,'')<>'')
  AND ((ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='STANDARD' AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='STANDARD')
       OR (ISNULL(NULLIF(I.InspectionMode,''),'STANDARD')='BATCH' AND ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')='BATCH'
           AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')='PARAM' AND ISNULL(I.IsApproved1,0)=0))
  AND ISNULL(LTRIM(RTRIM(I.InspectionTypeCode)),'')<>''
ORDER BY I.InspectionID",
                                    new SqlParameter[] {
                                        new SqlParameter("@CompanyID", companyId),
                                        new SqlParameter("@LocationID", locationId),
                                        new SqlParameter("@ProfitCenterNo", profitCenterNo),
                                        new SqlParameter("@ApprovedDate", SqlDbType.DateTime) {
                                            Value = approvedDateOverride.HasValue ? (object)approvedDateOverride.Value : DBNull.Value
                                        }
                                    });
                            }

                            if (queued != null && queued.Rows.Count > 0)
                            {
                                groupSections = String.Join(", ", queued.AsEnumerable()
                                    .Select(row => Convert.ToString(row["SectionID"]).Trim())
                                    .Where(section => section.Length > 0)
                                    .Distinct(StringComparer.OrdinalIgnoreCase)
                                    .OrderBy(section => section, StringComparer.OrdinalIgnoreCase).ToArray());
                                long[] ids = queued.AsEnumerable()
                                    .Select(row => Convert.ToInt64(row["InspectionID"])).ToArray();
                                StandardBatchProcessResult result = CreateStandardApprovalBatchCore(
                                    ids, systemEmployeeId, companyId, locationId, true,
                                    reportGenerationFailures, scheduledDailyLogReportCache);
                                groupBatches = 1;
                                groupInspections = result.inspectionCount;
                                groupBatchId = result.approvalBatchId;
                                groupBatchNo = result.batchNo;
                                batchesCreated++;
                                inspectionsBatched += result.inspectionCount;
                                if (String.Equals(result.emailStatus, "SENT", StringComparison.OrdinalIgnoreCase))
                                {
                                    groupEmails = 1;
                                    emailsSent++;
                                }
                                else if (String.Equals(result.emailStatus, "FAILED", StringComparison.OrdinalIgnoreCase))
                                {
                                    groupEmailFailed = 1;
                                    emailsFailed++;
                                    groupError = Limit(String.IsNullOrWhiteSpace(result.emailError)
                                        ? result.emailMessage : result.emailError, 3900);
                                    failureNotifications.Add(new ScheduledChiefFailure
                                    {
                                        CompanyID = companyId,
                                        LocationID = locationId,
                                        ProfitCenterNo = profitCenterNo,
                                        SectionIDs = String.IsNullOrWhiteSpace(groupSections) ? "(tidak teridentifikasi)" : groupSections,
                                        InspectionDate = batchDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
                                        ApprovalBatchID = result.approvalBatchId,
                                        BatchNo = result.batchNo,
                                        FailureStage = "Pembuatan report / pengiriman email Chief",
                                        ErrorMessage = groupError
                                    });
                                }
                            }
                        }
                        catch (Exception groupException)
                        {
                            groupStatus = "FAILED";
                            groupError = Limit(groupException.GetBaseException().Message, 3900);
                            groupsFailed++;
                            failureNotifications.Add(new ScheduledChiefFailure
                            {
                                CompanyID = companyId,
                                LocationID = locationId,
                                ProfitCenterNo = profitCenterNo,
                                SectionIDs = String.IsNullOrWhiteSpace(groupSections) ? "(tidak teridentifikasi)" : groupSections,
                                InspectionDate = batchDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
                                ApprovalBatchID = groupBatchId,
                                BatchNo = groupBatchNo,
                                FailureStage = "Pembuatan batch / pemrosesan scheduler",
                                ErrorMessage = groupError
                            });
                            WriteInspectionSyncError(
                                "Scheduled Send to Chief; CompanyID=" + companyId + "; LocationID=" + locationId + "; ProfitCenterNo=" + profitCenterNo,
                                "", systemEmployeeId, null, groupException, "RunScheduledChiefBatch",
                                null, "PROFITCENTER_FAILED");
                            System.Diagnostics.Trace.TraceError("RunScheduledChiefBatch " +
                                companyId + "/" + locationId + "/" + profitCenterNo + ": " + groupException);
                        }

                        if (groupStatus == "SUCCESS" && groupEmailFailed > 0)
                            groupStatus = "EMAIL_FAILED";
                        using (var br = new WAL.BR.CF())
                        {
                            br.EQueryP(@"
INSERT dbo.INSPEC_SchedulerSectionLog
(ID,JobRunID,CompanyID,LocationID,SectionID,InspectionDate,WorkflowKey,RunStatus,BatchesCreated,InspectionsBatched,EmailsSent,EmailsFailed,ErrorMessage,LoggedDate)
SELECT ISNULL(MAX(ID),0)+1,@RunID,@CompanyID,@LocationID,@SectionID,@InspectionDate,@WorkflowKey,@RunStatus,@BatchesCreated,@InspectionsBatched,@EmailsSent,@EmailsFailed,@ErrorMessage,GETDATE()
FROM dbo.INSPEC_SchedulerSectionLog WITH (TABLOCKX,HOLDLOCK)",
                                new SqlParameter[] {
                                    new SqlParameter("@RunID", runId),
                                    new SqlParameter("@CompanyID", companyId),
                                    new SqlParameter("@LocationID", locationId),
                                    new SqlParameter("@SectionID", groupLogKey),
                                    new SqlParameter("@InspectionDate", batchDate),
                                    new SqlParameter("@WorkflowKey", "PROFITCENTER"),
                                    new SqlParameter("@RunStatus", groupStatus),
                                    new SqlParameter("@BatchesCreated", groupBatches),
                                    new SqlParameter("@InspectionsBatched", groupInspections),
                                    new SqlParameter("@EmailsSent", groupEmails),
                                    new SqlParameter("@EmailsFailed", groupEmailFailed),
                                    new SqlParameter("@ErrorMessage", groupError)
                                }, false, true);
                        }
                    }
                }

                // Supplement the transaction-driven groups with ProfitCenters that have active
                // Inspection templates (TemplateType='I') and active versions, but no SPV-approved
                // inspection at all on H-1. CompanyScope='A' expands to every Company/Location.
                DataTable zeroInspectionGroups;
                using (var br = new WAL.BR.CF())
                {
                    zeroInspectionGroups = br.EQueryP(@"
DECLARE @TargetApprovedDate DATETIME;
SET @TargetApprovedDate=ISNULL(@ApprovedDate,DATEADD(DAY,DATEDIFF(DAY,0,GETDATE())-1,0));
SELECT DISTINCT
       C.CompanyID,
       L.LocationID,
       UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,'')))) ProfitCenterNo,
       @TargetApprovedDate InspectionDate,
       T.SectionID,
       T.TemplateNo,
       T.TemplateName,
       T.InspectionTypeCode,
       ISNULL(IT.InspectionTypeName,'') InspectionTypeName,
       ISNULL(PendingSPV.PendingSPVInspectionCount,0) PendingSPVInspectionCount,
       CASE WHEN ISNULL(PendingSPV.PendingSPVInspectionCount,0)>0
            THEN 'PENDING_SPV' ELSE 'MISSING' END MonitoringStatus
FROM dbo.SysWebCompany C
JOIN dbo.SysWebLocation L ON L.CompanyID=C.CompanyID
JOIN dbo.PIP_M_CheckListWOPM T ON T.TemplateType='I' AND T.IsActive=1
JOIN dbo.PIP_M_CheckListWOPM_Version V
  ON V.IDTemplate=T.IDTemplate AND V.[Status]='Active'
JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=T.InspectionTypeCode
JOIN dbo.PIP_M_Section S ON S.SectionID=T.SectionID
OUTER APPLY
(
    SELECT COUNT(1) PendingSPVInspectionCount
    FROM dbo.PIP_T_Inspection PI
    WHERE PI.IDTemplate=T.IDTemplate
      AND PI.IDVersion=V.IDVersion
      AND PI.InspectionTypeCode=T.InspectionTypeCode
      AND PI.CompanyID=C.CompanyID
      AND PI.LocationID=L.LocationID
      AND PI.SectionID=T.SectionID
      AND PI.InspectionDate>=@TargetApprovedDate
      AND PI.InspectionDate<DATEADD(DAY,1,@TargetApprovedDate)
      AND ISNULL(PI.IsActive,1)=1
      AND PI.Status='DONE'
      AND ISNULL(PI.IsSubmitted,0)=1
      AND ISNULL(PI.IsApproved,0)=0
      AND ISNULL(PI.ReasonVoid,'')=''
      AND ISNULL(PI.ReasonVoid1,'')=''
      AND ISNULL(PI.ReasonVoid2,'')=''
) PendingSPV
WHERE UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,'')))) IN ('PENG','PSEC','PHKP')
  AND
  (
      ISNULL(T.CompanyScope,'S')='A'
      OR
      (
          ISNULL(T.CompanyScope,'S')='S'
          AND (';' + ISNULL(T.CompanyLocationList,'') + ';')
              LIKE '%;' + CONVERT(VARCHAR(10),C.CompanyID) + CONVERT(VARCHAR(10),L.LocationID) + ';%'
      )
  )
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.PIP_T_Inspection I
      JOIN dbo.PIP_M_CheckListWOPM TI
        ON TI.IDTemplate=I.IDTemplate
       AND TI.TemplateType='I'
       AND TI.IsActive=1
       AND TI.SectionID=I.SectionID
       AND TI.InspectionTypeCode=I.InspectionTypeCode
      JOIN dbo.PIP_M_CheckListWOPM_Version VI
        ON VI.IDTemplate=TI.IDTemplate
       AND VI.IDVersion=I.IDVersion
       AND VI.[Status]='Active'
      JOIN dbo.PIP_M_Section SI ON SI.SectionID=I.SectionID
      WHERE I.CompanyID=C.CompanyID
        AND I.LocationID=L.LocationID
        AND UPPER(LTRIM(RTRIM(ISNULL(SI.ProfitCenterNo,''))))
            = UPPER(LTRIM(RTRIM(ISNULL(S.ProfitCenterNo,''))))
        AND
        (
            ISNULL(TI.CompanyScope,'S')='A'
            OR
            (
                ISNULL(TI.CompanyScope,'S')='S'
                AND (';' + ISNULL(TI.CompanyLocationList,'') + ';')
                    LIKE '%;' + CONVERT(VARCHAR(10),C.CompanyID) + CONVERT(VARCHAR(10),L.LocationID) + ';%'
            )
        )
        AND ISNULL(I.IsActive,1)=1
        AND I.Status='DONE'
        AND ISNULL(I.IsSubmitted,0)=1
        AND ISNULL(I.IsApproved,0)=1
        AND I.ApprovedDate>=@TargetApprovedDate
        AND I.ApprovedDate<DATEADD(DAY,1,@TargetApprovedDate)
        AND ISNULL(I.ReasonVoid,'')=''
        AND ISNULL(I.ReasonVoid1,'')=''
        AND ISNULL(I.ReasonVoid2,'')=''
  )
ORDER BY C.CompanyID,L.LocationID,ProfitCenterNo,T.InspectionTypeCode,T.TemplateNo,T.TemplateName,T.SectionID",
                        new SqlParameter[] {
                            new SqlParameter("@ApprovedDate", SqlDbType.DateTime) {
                                Value = approvedDateOverride.HasValue ? (object)approvedDateOverride.Value : DBNull.Value
                            }
                        });
                }

                if (zeroInspectionGroups != null && zeroInspectionGroups.Rows.Count > 0)
                {
                    var zeroTemplateGroups = zeroInspectionGroups.AsEnumerable().GroupBy(row => new
                    {
                        CompanyID = Convert.ToString(row["CompanyID"]).Trim(),
                        LocationID = Convert.ToString(row["LocationID"]).Trim(),
                        ProfitCenterNo = Convert.ToString(row["ProfitCenterNo"]).Trim(),
                        InspectionDate = Convert.ToDateTime(row["InspectionDate"])
                    });

                    foreach (var zeroTemplateGroup in zeroTemplateGroups)
                    {
                        string zeroCompanyId = zeroTemplateGroup.Key.CompanyID;
                        string zeroLocationId = zeroTemplateGroup.Key.LocationID;
                        string zeroProfitCenterNo = zeroTemplateGroup.Key.ProfitCenterNo;
                        DateTime zeroApprovedDate = zeroTemplateGroup.Key.InspectionDate;
                        DataTable zeroTemplateRows = zeroInspectionGroups.Clone();
                        foreach (DataRow templateRow in zeroTemplateGroup)
                            zeroTemplateRows.ImportRow(templateRow);
                        string zeroGroupLogKey = "PC:" + zeroProfitCenterNo;
                        string zeroSections = "";
                        int zeroGroupEmailSent = 0, zeroGroupEmailFailed = 0;
                        string zeroGroupStatus = "SUCCESS", zeroGroupError = "";
                        groupsProcessed++;

                        try
                        {
                            if (zeroTemplateRows.Rows.Count == 0)
                                throw new InvalidOperationException("Template Inspection aktif tidak ditemukan saat menyiapkan zero-inspection email.");

                            zeroSections = String.Join(", ", zeroTemplateRows.AsEnumerable()
                                .Select(row => Convert.ToString(row["SectionID"]).Trim())
                                .Where(section => section.Length > 0)
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .OrderBy(section => section, StringComparer.OrdinalIgnoreCase).ToArray());

                            SendScheduledZeroInspectionChiefEmail(
                                zeroCompanyId, zeroLocationId, zeroProfitCenterNo,
                                zeroApprovedDate, zeroTemplateRows);
                            zeroGroupEmailSent = 1;
                            emailsSent++;
                        }
                        catch (Exception zeroEmailException)
                        {
                            zeroGroupStatus = "EMAIL_FAILED";
                            zeroGroupEmailFailed = 1;
                            emailsFailed++;
                            zeroGroupError = Limit(zeroEmailException.GetBaseException().Message, 3900);
                            failureNotifications.Add(new ScheduledChiefFailure
                            {
                                CompanyID = zeroCompanyId,
                                LocationID = zeroLocationId,
                                ProfitCenterNo = zeroProfitCenterNo,
                                SectionIDs = String.IsNullOrWhiteSpace(zeroSections) ? "(tidak teridentifikasi)" : zeroSections,
                                InspectionDate = zeroApprovedDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
                                ApprovalBatchID = 0,
                                BatchNo = "",
                                FailureStage = "Zero inspection monitoring email",
                                ErrorMessage = zeroGroupError
                            });
                            System.Diagnostics.Trace.TraceError(
                                "Scheduled zero-inspection Chief email {0}/{1}/{2}: {3}",
                                zeroCompanyId, zeroLocationId, zeroProfitCenterNo, zeroEmailException);
                        }

                        using (var br = new WAL.BR.CF())
                        {
                            br.EQueryP(@"
INSERT dbo.INSPEC_SchedulerSectionLog
(ID,JobRunID,CompanyID,LocationID,SectionID,InspectionDate,WorkflowKey,RunStatus,BatchesCreated,InspectionsBatched,EmailsSent,EmailsFailed,ErrorMessage,LoggedDate)
SELECT ISNULL(MAX(ID),0)+1,@RunID,@CompanyID,@LocationID,@SectionID,@InspectionDate,@WorkflowKey,@RunStatus,0,0,@EmailsSent,@EmailsFailed,@ErrorMessage,GETDATE()
FROM dbo.INSPEC_SchedulerSectionLog WITH (TABLOCKX,HOLDLOCK)",
                                new SqlParameter[] {
                                    new SqlParameter("@RunID", runId),
                                    new SqlParameter("@CompanyID", zeroCompanyId),
                                    new SqlParameter("@LocationID", zeroLocationId),
                                    new SqlParameter("@SectionID", zeroGroupLogKey),
                                    new SqlParameter("@InspectionDate", zeroApprovedDate),
                                    new SqlParameter("@WorkflowKey", "PROFITCENTER"),
                                    new SqlParameter("@RunStatus", zeroGroupStatus),
                                    new SqlParameter("@EmailsSent", zeroGroupEmailSent),
                                    new SqlParameter("@EmailsFailed", zeroGroupEmailFailed),
                                    new SqlParameter("@ErrorMessage", zeroGroupError)
                                }, false, true);
                        }
                    }
                }

                // Report-generation failures are sent separately from department-level
                // Chief delivery/scheduler failures, but only once for the entire run.
                if (reportGenerationFailures.Count > 0)
                {
                    try
                    {
                        DateTime reportNotificationDate = approvedDateOverride.HasValue
                            ? approvedDateOverride.Value
                            : DateTime.Today.AddDays(-1);
                        SendScheduledChiefFailureNotification(runId,
                            reportNotificationDate, reportGenerationFailures);
                        reportFailureNotificationStatus = "SENT";
                    }
                    catch (Exception reportNotifyException)
                    {
                        reportFailureNotificationStatus = "FAILED";
                        System.Diagnostics.Trace.TraceError(
                            "Scheduled Chief report-generation failure notification: " + reportNotifyException);
                        try
                        {
                            WriteInspectionSyncError("Scheduled Chief report-generation failure notification", "",
                                systemEmployeeId, null, reportNotifyException,
                                "SendScheduledChiefFailureNotification", null,
                                "REPORT_FAILURE_NOTIFICATION_FAILED");
                        }
                        catch { }
                    }
                }

                if (failureNotifications.Count > 0)
                {
                    try
                    {
                        DateTime notificationDate = approvedDateOverride.HasValue
                            ? approvedDateOverride.Value
                            : DateTime.Today.AddDays(-1);
                        SendScheduledChiefFailureNotification(runId, notificationDate, failureNotifications);
                        failureNotificationStatus = "SENT";

                        long[] notifiedBatchIds = failureNotifications
                            .Where(failure => failure.ApprovalBatchID > 0)
                            .Select(failure => failure.ApprovalBatchID)
                            .Distinct()
                            .ToArray();
                        if (notifiedBatchIds.Length > 0)
                        {
                            try
                            {
                                using (var br = new WAL.BR.CF())
                                {
                                    br.EQueryP(@"
UPDATE B
SET FailureNoticeSentDate=GETDATE()
FROM dbo.PIP_T_Inspection_ApprovalBatch B
JOIN dbo.SplitStringConvertToTable(@BatchIDs,',') X
  ON B.ApprovalBatchID=CONVERT(BIGINT,LTRIM(RTRIM(X.val)))
WHERE B.EmailStatus='FAILED' AND B.FailureNoticeSentDate IS NULL",
                                        new SqlParameter[] {
                                            new SqlParameter("@BatchIDs", String.Join(",", notifiedBatchIds))
                                        }, false, true);
                                }
                            }
                            catch (Exception markException)
                            {
                                failureNotificationStatus = "SENT_MARK_FAILED";
                                System.Diagnostics.Trace.TraceError("Mark Scheduled Chief failure notices: " + markException);
                                try
                                {
                                    WriteInspectionSyncError("Mark Scheduled Chief failure notices", "", systemEmployeeId,
                                        null, markException, "RunScheduledChiefBatch", null,
                                        "FAILURE_NOTIFICATION_MARK_FAILED");
                                }
                                catch { }
                            }
                        }
                    }
                    catch (Exception notificationException)
                    {
                        failureNotificationStatus = "FAILED";
                        System.Diagnostics.Trace.TraceError("Scheduled Chief failure notification: " + notificationException);
                        try
                        {
                            WriteInspectionSyncError("Scheduled Chief failure notification", "", systemEmployeeId,
                                null, notificationException, "SendScheduledChiefFailureNotification", null,
                                "FAILURE_NOTIFICATION_FAILED");
                        }
                        catch { }
                    }
                }

                string runStatus = groupsFailed == 0 && emailsFailed == 0 ? "SUCCESS" : "PARTIAL";
                string summary = "ProfitCenters=" + groupsProcessed.ToString(CultureInfo.InvariantCulture) +
                    "; Batches=" + batchesCreated.ToString(CultureInfo.InvariantCulture) +
                    "; Inspections=" + inspectionsBatched.ToString(CultureInfo.InvariantCulture) +
                    "; EmailsSent=" + emailsSent.ToString(CultureInfo.InvariantCulture) +
                    "; EmailsFailed=" + emailsFailed.ToString(CultureInfo.InvariantCulture) +
                    "; ProfitCentersFailed=" + groupsFailed.ToString(CultureInfo.InvariantCulture) +
                    "; FailureNotification=" + failureNotificationStatus +
                    "; ReportFailureNotification=" + reportFailureNotificationStatus;
                using (var br = new WAL.BR.CF())
                {
                    br.EQueryP(@"
UPDATE dbo.INSPEC_SchedulerRunLog
SET CompletedDate=GETDATE(),RunStatus=@RunStatus,SectionsProcessed=@SectionsProcessed,SectionsFailed=@SectionsFailed,
    BatchesCreated=@BatchesCreated,InspectionsBatched=@InspectionsBatched,EmailsSent=@EmailsSent,EmailsFailed=@EmailsFailed,
    Summary=@Summary,ErrorMessage=N'' WHERE JobRunID=@RunID",
                        new SqlParameter[] {
                            new SqlParameter("@RunStatus", runStatus),
                            new SqlParameter("@SectionsProcessed", groupsProcessed),
                            new SqlParameter("@SectionsFailed", groupsFailed),
                            new SqlParameter("@BatchesCreated", batchesCreated),
                            new SqlParameter("@InspectionsBatched", inspectionsBatched),
                            new SqlParameter("@EmailsSent", emailsSent),
                            new SqlParameter("@EmailsFailed", emailsFailed),
                            new SqlParameter("@Summary", summary),
                            new SqlParameter("@RunID", runId)
                        }, false, true);
                }
                return new
                {
                    jobRunId = runId.ToString("D"),
                    status = runStatus,
                    profitCentersProcessed = groupsProcessed,
                    profitCentersFailed = groupsFailed,
                    batchesCreated = batchesCreated,
                    inspectionsBatched = inspectionsBatched,
                    emailsSent = emailsSent,
                    emailsFailed = emailsFailed,
                    failureNotificationStatus = failureNotificationStatus,
                    reportFailureNotificationStatus = reportFailureNotificationStatus,
                    summary = summary
                };
            }
            catch (Exception runException)
            {
                WriteInspectionSyncError("Scheduled Send to Chief run", "", systemEmployeeId, null,
                    runException, "RunScheduledChiefBatch", null, "FAILED");
                System.Diagnostics.Trace.TraceError("RunScheduledChiefBatch: " + runException);
                using (var br = new WAL.BR.CF())
                {
                    br.EQueryP(@"UPDATE dbo.INSPEC_SchedulerRunLog SET CompletedDate=GETDATE(),RunStatus='FAILED',ErrorMessage=@Error WHERE JobRunID=@RunID",
                        new SqlParameter[] {
                            new SqlParameter("@Error", Limit(runException.GetBaseException().Message, 3900)),
                            new SqlParameter("@RunID", runId)
                        }, false, true);
                }
                throw;
            }
            finally
            {
                using (var br = new WAL.BR.CF())
                {
                    br.EQueryP("spUTL_INSPEC_Scheduler_ReleaseLock",
                        new SqlParameter[] { new SqlParameter("@p_RunID", runId) }, true, true);
                }
            }
        }

        [WebMethod(EnableSession = true)]
        public static object GetPreviewProfitCenters(string companyId, string locationId)
        {
            RequireSameOriginPost();
            string employeeId = GFC.CurrentEmployeeID();
            if (!IsInspectionAdministrator(employeeId))
                return new { success = true, isAdministrator = false, profitCenters = new string[0] };

            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            DataTable rows;
            using (var br = new WAL.BR.CF())
            {
                rows = br.EQueryP(@"
SELECT DISTINCT LTRIM(RTRIM(S.ProfitCenterNo)) AS ProfitCenterNo
FROM dbo.PIP_T_Inspection I
INNER JOIN dbo.PIP_M_Section S ON S.SectionID=I.SectionID
WHERE NULLIF(LTRIM(RTRIM(S.ProfitCenterNo)), '') IS NOT NULL
  AND UPPER(LTRIM(RTRIM(S.ProfitCenterNo)))<>'ALL'
ORDER BY LTRIM(RTRIM(S.ProfitCenterNo))",
                    new SqlParameter[] {
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
            }

            string[] profitCenters = rows == null ? new string[0] :
                rows.AsEnumerable()
                    .Select(row => Convert.ToString(row["ProfitCenterNo"]).Trim())
                    .Where(value => value.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            return new { success = true, isAdministrator = true, profitCenters = profitCenters };
        }

        [WebMethod(EnableSession = true)]
        public static object GenerateStaffInspectionReport(
            long inspectionId, string employeeId, string companyId, string locationId)
        {
            string storagePath = "";
            string inspectionTypeCode = "";
            try
            {
                RequireSameOriginPost();

                // Staff may preview only a single submitted transaction owned by the logged-in employee.
                employeeId = GFC.RequireMenuEmployee("20021");
                GFC.RequireCompanyLocation(employeeId, companyId, locationId);
                if (inspectionId <= 0)
                    throw new HttpException(400, "Inspection ID tidak valid.");

                DataTable authorized;
                using (var br = new WAL.BR.CF())
                {
                    authorized = br.EQueryP(@"
SELECT I.InspectionID, I.InspectionNo, I.CompanyID, I.LocationID,
       I.InspectionTypeCode, I.InspectionTypeName, I.InspectionTypeDetailCode,
       I.InspectionTypeDetailName, I.OwnerEmployeeID, I.Status, I.IsSubmitted
FROM dbo.PIP_T_Inspection I
INNER JOIN dbo.SysWebUser SU
    ON SU.EmployeeID=@EmployeeID AND SU.IsActive=1
LEFT JOIN dbo.PIP_M_InspectionType IT
    ON IT.InspectionTypeCode=I.InspectionTypeCode
WHERE I.InspectionID=@InspectionID
  AND I.CompanyID=@CompanyID AND I.LocationID=@LocationID
  AND I.OwnerEmployeeID=@EmployeeID
  AND ISNULL(I.IsActive,1)=1
  AND I.Status='DONE' AND ISNULL(I.IsSubmitted,0)=1
  AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')<>'INSPECT'
  AND EXISTS
      (SELECT 1 FROM dbo.PIP_M_CheckListWOPM T
       WHERE T.IDTemplate=I.IDTemplate AND T.SectionID=I.SectionID
         AND ISNULL(T.TemplateType,'W')='I'
         AND (ISNULL(T.CompanyScope,'S')='A'
              OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + I.CompanyID + I.LocationID + ';%'))
         AND (ISNULL(T.EmployeeList,'')=''
              OR (';' + ISNULL(T.EmployeeList,'') + ';' LIKE '%;' + I.OwnerEmployeeID + ';%')))
  AND
      (
          EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(@LegacySectionList,';') L
                  WHERE L.val=I.SectionID)
          OR
          (
              ISNULL(NULLIF(I.InspectionMode,''),ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD'))='STANDARD'
              AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(@SectionList,';') S WHERE S.val=I.SectionID)
              AND EXISTS (SELECT 1 FROM dbo.M_HRD_Employee HE
                          WHERE HE.EmployeeID=@EmployeeID AND ISNULL(HE.TerminationDate,'')=''
                            AND (HE.SectionID=I.SectionID OR EXISTS (SELECT 1 FROM dbo.PIP_M_Section PS WHERE PS.SectionID=I.SectionID AND LTRIM(RTRIM(ISNULL(PS.ProfitCenterNo,'')))=LTRIM(RTRIM(ISNULL(HE.ProfitCenterNo,'')))))
                            AND EXISTS (SELECT 1 FROM dbo.PIP_M_CheckListWOPM HT
                                        WHERE HT.IDTemplate=I.IDTemplate AND HT.SectionID=I.SectionID
                                          AND (ISNULL(HT.CompanyScope,'S')='A' OR HE.CompanyID=I.CompanyID))
                         )
          )
      )
  AND (
       EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
               WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                 AND C.CompanyID=I.CompanyID AND C.LocationID=I.LocationID)
       OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip', SU.EmployeeID, '') L
                  WHERE L.CompanyID=I.CompanyID AND L.LocationID=I.LocationID)
  )",
                        new SqlParameter[] {
                            new SqlParameter("@EmployeeID", employeeId),
                            new SqlParameter("@InspectionID", inspectionId),
                            new SqlParameter("@CompanyID", companyId),
                            new SqlParameter("@LocationID", locationId),
                            new SqlParameter("@SectionList", GetInspectionEmployeeSectionList(employeeId)),
                            new SqlParameter("@LegacySectionList", GFC.GetEmployeeSection(employeeId))
                        });
                }

                if (authorized == null || authorized.Rows.Count != 1)
                    throw new HttpException(403,
                        "Report hanya dapat dibuat untuk inspeksi Submitted milik akun ini yang sudah tersinkron ke server.");

                inspectionTypeCode = Convert.ToString(authorized.Rows[0]["InspectionTypeCode"]).Trim();
                if (String.IsNullOrWhiteSpace(inspectionTypeCode))
                    throw new InvalidOperationException("Inspection Type Code tidak tersedia pada transaksi ini.");

                CleanupInspectionReportStorage(0);
                ClearInspectionPreviewFilesForEmployee(employeeId);

                DataTable selectedInspection = new DataTable();
                selectedInspection.Columns.Add("InspectionID", typeof(long));
                selectedInspection.Rows.Add(inspectionId);

                var report = R_Report.GenerateInspectionXlsx(
                    selectedInspection, companyId, locationId, employeeId);
                storagePath = report == null ? "" : report.StoragePath;

                if (report == null || !report.Success ||
                    String.IsNullOrWhiteSpace(report.StoragePath) ||
                    !File.Exists(report.StoragePath))
                {
                    string failureMessage = report != null &&
                        !String.IsNullOrWhiteSpace(report.Message)
                            ? report.Message
                            : "Gagal membuat file Excel untuk inspeksi ini.";
                    string technicalMessage = report == null
                        ? "ReportFileResult is null."
                        : "Generator=R_Report.GenerateInspectionXlsx" + Environment.NewLine +
                          "InspectionTypeCode=" + inspectionTypeCode + Environment.NewLine +
                          "Status=" + Convert.ToString(report.Status) + Environment.NewLine +
                          "Success=" + report.Success.ToString() + Environment.NewLine +
                          "FileName=" + Convert.ToString(report.FileName) + Environment.NewLine +
                          "StoragePath=" + Convert.ToString(report.StoragePath) + Environment.NewLine +
                          "Message=" + Convert.ToString(report.Message) + Environment.NewLine +
                          "TechnicalMessage:" + Environment.NewLine +
                          Convert.ToString(report.TechnicalMessage);
                    throw new InvalidOperationException(
                        failureMessage + Environment.NewLine + Environment.NewLine +
                        "----- R_Report Technical Diagnostics -----" + Environment.NewLine +
                        technicalMessage);
                }

                string sourceName = String.IsNullOrWhiteSpace(report.FileName)
                    ? "Inspection_Report.xlsx"
                    : Path.GetFileName(report.FileName);
                string typeFilePart = new string(inspectionTypeCode
                    .Where(character => Char.IsLetterOrDigit(character) || character == '-' || character == '_')
                    .ToArray());
                if (String.IsNullOrWhiteSpace(typeFilePart)) typeFilePart = "TYPE";
                string extension = Path.GetExtension(sourceName);
                if (String.IsNullOrWhiteSpace(extension)) extension = ".xlsx";
                string fileName = Path.GetFileNameWithoutExtension(sourceName) +
                    "_" + typeFilePart + extension;
                string downloadUrl = RegisterInspectionReportDownload(storagePath, fileName, false);

                return new
                {
                    success = true,
                    status = "SUCCESS",
                    inspectionId = inspectionId,
                    inspectionTypeCode = inspectionTypeCode,
                    inspectionCount = 1,
                    fileName = fileName,
                    filePath = downloadUrl,
                    message = "Inspection Report berhasil dibuat."
                };
            }
            catch (Exception ex)
            {
                try
                {
                    if (!String.IsNullOrWhiteSpace(storagePath) && File.Exists(storagePath))
                    {
                        File.Delete(storagePath);
                        TryDeleteEmptyInspectionExportFolder(storagePath);
                    }
                }
                catch { }

                WriteReportErrorsLog(
                    "STAFF_MANUAL_REPORT_PREVIEW", 0, "", inspectionTypeCode,
                    inspectionId.ToString(CultureInfo.InvariantCulture), ex);
                System.Diagnostics.Trace.TraceError("GenerateStaffInspectionReport: " + ex);
                return new
                {
                    success = false,
                    status = "FAILED",
                    fileName = "",
                    filePath = "",
                    message = HttpContext.Current != null &&
                              HttpContext.Current.IsDebuggingEnabled
                        ? ex.GetBaseException().Message
                        : "Gagal membuat preview report."
                };
            }
        }

        [WebMethod(EnableSession = true)]
        public static object GenerateReport(
            long[] inspectionIds,
            string employeeId,
            string companyId,
            string locationId,
            string profitCenterNo)
        {
            List<string> generatedPaths = new List<string>();
            try
            {
                RequireSameOriginPost();

                // Never trust the employee identity supplied by the browser.
                employeeId = GFC.CurrentEmployeeID();
                bool isAdministrator = IsInspectionAdministrator(employeeId);
                if (!isAdministrator) employeeId = GFC.RequireMenuEmployee("20022");
                profitCenterNo = (profitCenterNo ?? "ALL").Trim();
                if (profitCenterNo.Length == 0) profitCenterNo = "ALL";
                if (!isAdministrator && !String.Equals(profitCenterNo, "ALL", StringComparison.OrdinalIgnoreCase))
                    throw new UnauthorizedAccessException("Profit Center filter hanya tersedia untuk SA/Admin.");

                // Keep the global retention sweep, then validate the new request before replacing this user's Preview.
                CleanupInspectionReportStorage(0);

                // Validate every selected transaction, but allow several Inspection Type Codes.
                DataTable authorized = GetAuthorizedInspectionSelection(
                    inspectionIds, companyId, locationId, false);

                if (authorized == null || authorized.Rows.Count == 0)
                    throw new InvalidOperationException(
                        "Tidak ada inspeksi yang dapat dibuatkan report.");

                var typeGroups = authorized.AsEnumerable()
                    .GroupBy(row => Convert.ToString(row["InspectionTypeCode"]).Trim(),
                        StringComparer.OrdinalIgnoreCase)
                    .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (typeGroups.Any(group => String.IsNullOrWhiteSpace(group.Key)))
                    throw new InvalidOperationException(
                        "Inspection Type Code wajib tersedia pada setiap transaksi terpilih.");

                // A new Preview replaces the previous Preview set for this logged-in NIK.
                ClearInspectionPreviewFilesForEmployee(employeeId);

                var generatedNames = new List<string>();
                var generatedTypes = new List<string>();
                var generatedCounts = new List<int>();

                foreach (var typeGroup in typeGroups)
                {
                    DataTable selectedInspections = new DataTable();
                    selectedInspections.Columns.Add("InspectionID", typeof(long));
                    foreach (DataRow row in typeGroup)
                        selectedInspections.Rows.Add(Convert.ToInt64(row["InspectionID"]));

                    // Each generator call receives only one InspectionTypeCode.
                    var report = R_Report.GenerateInspectionXlsx(
                        selectedInspections, companyId, locationId, employeeId);

                    if (report == null ||
                        !report.Success ||
                        String.IsNullOrWhiteSpace(report.StoragePath) ||
                        !File.Exists(report.StoragePath))
                    {
                        string failureMessage = report != null &&
                            !String.IsNullOrWhiteSpace(report.Message)
                                ? report.Message
                                : "Gagal membuat file Excel untuk Inspection Type " + typeGroup.Key + ".";
                        string technicalMessage = report == null
                            ? "ReportFileResult is null."
                            : "Generator=R_Report.GenerateInspectionXlsx" + Environment.NewLine +
                              "InspectionTypeCode=" + typeGroup.Key + Environment.NewLine +
                              "Status=" + Convert.ToString(report.Status) + Environment.NewLine +
                              "Success=" + report.Success.ToString() + Environment.NewLine +
                              "FileName=" + Convert.ToString(report.FileName) + Environment.NewLine +
                              "StoragePath=" + Convert.ToString(report.StoragePath) + Environment.NewLine +
                              "FileExists=" + (!String.IsNullOrWhiteSpace(report.StoragePath) &&
                                  File.Exists(report.StoragePath)).ToString() + Environment.NewLine +
                              "Message=" + Convert.ToString(report.Message) + Environment.NewLine +
                              "TechnicalMessage:" + Environment.NewLine +
                              Convert.ToString(report.TechnicalMessage);

                        throw new InvalidOperationException(
                            failureMessage + Environment.NewLine + Environment.NewLine +
                            "----- R_Report Technical Diagnostics -----" + Environment.NewLine +
                            technicalMessage);
                    }

                    generatedPaths.Add(report.StoragePath);
                    string sourceName = String.IsNullOrWhiteSpace(report.FileName)
                        ? "Inspection_Report.xlsx"
                        : Path.GetFileName(report.FileName);
                    string typeFilePart = new string(typeGroup.Key
                        .Where(character => Char.IsLetterOrDigit(character) || character == '-' || character == '_')
                        .ToArray());
                    if (String.IsNullOrWhiteSpace(typeFilePart)) typeFilePart = "TYPE";
                    string extension = Path.GetExtension(sourceName);
                    if (String.IsNullOrWhiteSpace(extension)) extension = ".xlsx";
                    string fileName = Path.GetFileNameWithoutExtension(sourceName) +
                        "_" + typeFilePart + extension;

                    generatedNames.Add(fileName);
                    generatedTypes.Add(typeGroup.Key);
                    generatedCounts.Add(typeGroup.Count());
                }

                // SPV Approve > Preview is inspection-report-only. Do not call
                // AddScheduledDailyLogSnapshot here: it invokes R_Report.GenerateDailyLogXlsx.
                // Daily Log generation remains in the batch send/scheduler/recovery flows.
                const int dailyLogCount = 0;

                // Package generated inspection workbooks together when required.

                List<object> reports = new List<object>();
                bool isZip = generatedPaths.Count > 1;
                if (isZip)
                {
                    string zipName = "INSPEC_SPV_Reports_" +
                        DateTime.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".zip";
                    string zipPath = CreateInspectionReportZip(
                        generatedPaths, GetInspectionPreviewFolderPath(employeeId), zipName);
                    string downloadUrl = RegisterInspectionReportDownload(zipPath, zipName, true);
                    reports.Add(new
                    {
                        inspectionTypeCode = "ALL",
                        inspectionCount = authorized.Rows.Count,
                        fileName = zipName,
                        filePath = downloadUrl
                    });

                    // The ZIP now owns the report content; remove the separate XLSX source files.
                    foreach (string generatedPath in generatedPaths)
                    {
                        try
                        {
                            if (File.Exists(generatedPath)) File.Delete(generatedPath);
                            TryDeleteEmptyInspectionExportFolder(generatedPath);
                        }
                        catch (Exception cleanupError)
                        {
                            System.Diagnostics.Trace.TraceWarning(
                                "SPV report source cleanup skipped after ZIP creation: " + cleanupError.Message);
                        }
                    }
                }
                else
                {
                    string downloadUrl = RegisterInspectionReportDownload(
                        generatedPaths[0], generatedNames[0], false);
                    reports.Add(new
                    {
                        inspectionTypeCode = generatedTypes[0],
                        inspectionCount = generatedCounts[0],
                        fileName = generatedNames[0],
                        filePath = downloadUrl
                    });
                }

                return new
                {
                    success = true,
                    status = "SUCCESS",
                    isZip = isZip,
                    reportCount = generatedPaths.Count,
                    dailyLogCount = dailyLogCount,
                    reports = reports,
                    message = isZip
                        ? "Inspection Report berhasil digabung ke satu file ZIP."
                        : "Report berhasil dibuat."
                };
            }
            catch (Exception ex)
            {
                foreach (string generatedPath in generatedPaths)
                {
                    try
                    {
                        if (File.Exists(generatedPath)) File.Delete(generatedPath);
                        TryDeleteEmptyInspectionExportFolder(generatedPath);
                    }
                    catch { }
                }

                WriteReportErrorsLog(
                    "SPV_MANUAL_REPORT_PREVIEW", 0, "",
                    "", String.Join(",", (inspectionIds ?? new long[0]).Select(id =>
                        id.ToString(CultureInfo.InvariantCulture)).ToArray()), ex);
                System.Diagnostics.Trace.TraceError("GenerateReport: " + ex);
                return new
                {
                    success = false,
                    status = "FAILED",
                    reportCount = 0,
                    reports = new object[0],
                    message = HttpContext.Current != null &&
                              HttpContext.Current.IsDebuggingEnabled
                        ? ex.GetBaseException().Message
                        : "Gagal membuat preview report."
                };
            }
        }

        private void DownloadInspectionReport(string token)
        {
            if (token.Length != 32 || !token.All(Uri.IsHexDigit))
                throw new HttpException(400, "Invalid download token.");

            string pathKey = "InspectionReport_" + token;
            string nameKey = "InspectionReportName_" + token;
            string deleteKey = "InspectionReportDeleteAfterDownload_" + token;
            string filePath = Convert.ToString(Session[pathKey]);
            string fileName = Convert.ToString(Session[nameKey]);
            bool deleteAfterDownload = Session[deleteKey] != null &&
                Convert.ToBoolean(Session[deleteKey]);

            if (String.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new HttpException(404,
                    "File report tidak ditemukan atau session download sudah berakhir.");

            fileName = String.IsNullOrWhiteSpace(fileName)
                ? "Inspection_Report.xlsx"
                : Path.GetFileName(fileName);
            bool isZip = String.Equals(Path.GetExtension(filePath), ".zip", StringComparison.OrdinalIgnoreCase);
            string zipLockPath = null;
            FileStream zipLease = null;

            try
            {
                // ZIP files share the scheduled-report retention folder. Hold an exclusive
                // lease while streaming so cleanup cannot remove an active download.
                if (isZip)
                {
                    zipLockPath = filePath + ".lock";
                    zipLease = new FileStream(zipLockPath, FileMode.OpenOrCreate,
                        FileAccess.ReadWrite, FileShare.None);
                }

                long fileLength = new FileInfo(filePath).Length;
                Response.Clear();
                Response.BufferOutput = false;
                Response.ContentType = isZip
                    ? "application/zip"
                    : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                Response.AddHeader("Content-Disposition",
                    "attachment; filename=\"" + fileName.Replace("\"", "") + "\"");
                Response.AddHeader("Content-Length",
                    fileLength.ToString(CultureInfo.InvariantCulture));

                // Stream in bounded chunks so large report files do not need to be loaded into RAM.
                using (FileStream input = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    byte[] buffer = new byte[64 * 1024];
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                        Response.OutputStream.Write(buffer, 0, read);
                }
                Response.Flush();

                // ZIP downloads are one-time; the single-type SPV XLSX remains available
                // until the next Preview replaces it, matching the existing SPV behavior.
                if (deleteAfterDownload)
                {
                    Session.Remove(pathKey);
                    Session.Remove(nameKey);
                    Session.Remove(deleteKey);

                    try
                    {
                        if (File.Exists(filePath)) File.Delete(filePath);
                        if (!isZip) TryDeleteEmptyInspectionExportFolder(filePath);
                    }
                    catch (Exception cleanupError)
                    {
                        System.Diagnostics.Trace.TraceWarning(
                            "Downloaded Inspection report cleanup skipped: " + cleanupError.Message);
                    }
                }

                HttpContext.Current.ApplicationInstance.CompleteRequest();
            }
            finally
            {
                if (zipLease != null)
                    zipLease.Dispose();
                if (!String.IsNullOrWhiteSpace(zipLockPath))
                    TryDeleteScheduledChiefZipLock(zipLockPath);
            }
        }

        // Existing callers (batch approval and legacy report page) retain one-type validation.
        public static DataTable GetAuthorizedInspectionSelection(long[] inspectionIds, string companyId, string locationId)
        {
            return GetAuthorizedInspectionSelection(inspectionIds, companyId, locationId, true, false);
        }

        // Preview may contain multiple types; every requested transaction is still authorized individually.
        public static DataTable GetAuthorizedInspectionSelection(long[] inspectionIds, string companyId,
            string locationId, bool requireSingleInspectionType)
        {
            return GetAuthorizedInspectionSelection(inspectionIds, companyId, locationId, requireSingleInspectionType, false);
        }

        private static DataTable GetAuthorizedInspectionSelection(long[] inspectionIds, string companyId,
            string locationId, bool requireSingleInspectionType, bool allowExactSpvComval)
        {
            string employeeId = GFC.CurrentEmployeeID();
            bool isAdministrator = IsInspectionAdministrator(employeeId);
            if (!isAdministrator) employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            if (inspectionIds == null || inspectionIds.Length == 0)
                throw new HttpException(400, "Pilih minimal satu transaksi inspeksi.");
            inspectionIds = inspectionIds.Where(id => id > 0).Distinct().ToArray();
            if (inspectionIds.Length == 0 || inspectionIds.Length > 1000)
                throw new HttpException(400, "Jumlah transaksi tidak valid. Maksimal 1.000 transaksi.");

            List<SqlParameter> parameters = new List<SqlParameter>();
            parameters.Add(new SqlParameter("@EmployeeID", employeeId));
            parameters.Add(new SqlParameter("@IsAdministrator", isAdministrator ? 1 : 0));
            parameters.Add(new SqlParameter("@AllowExactSpvComval", allowExactSpvComval ? 1 : 0));
            parameters.Add(new SqlParameter("@SectionList", GFC.GetEmployeeSection(employeeId)));
            parameters.Add(new SqlParameter("@CompanyID", companyId));
            parameters.Add(new SqlParameter("@LocationID", locationId));
            List<string> idParameters = new List<string>();
            for (int i = 0; i < inspectionIds.Length; i++)
            {
                string name = "@InspectionID" + i.ToString(CultureInfo.InvariantCulture);
                idParameters.Add(name);
                parameters.Add(new SqlParameter(name, inspectionIds[i]));
            }

            string sql = @"
SELECT I.InspectionID, I.InspectionNo, I.CompanyID, I.LocationID,
       I.InspectionTypeCode, I.InspectionTypeName, I.InspectionTypeDetailCode,
       I.InspectionTypeDetailName, I.InspectionDate, I.TemplateNo, I.TemplateName,
       I.OwnerEmployeeID, I.Status, I.IsApproved
FROM dbo.PIP_T_Inspection I
JOIN dbo.SysWebUser SU ON SU.EmployeeID=@EmployeeID AND SU.IsActive=1
LEFT JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
JOIN dbo.PIP_M_CheckListWOPM T ON T.IDTemplate=I.IDTemplate AND T.SectionID=I.SectionID
WHERE I.InspectionID IN (" + String.Join(",", idParameters.ToArray()) + @")
  AND I.CompanyID=@CompanyID AND I.LocationID=@LocationID
  AND ISNULL(I.IsActive,1)=1
  AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')<>'INSPECT'
  AND ISNULL(T.TemplateType,'W')='I'
  AND (ISNULL(T.CompanyScope,'S')='A'
       OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + I.CompanyID + I.LocationID + ';%'))
  AND (ISNULL(T.EmployeeList,'')=''
       OR (';' + ISNULL(T.EmployeeList,'') + ';' LIKE '%;' + I.OwnerEmployeeID + ';%'))
  AND
      (
          @IsAdministrator=1
          OR EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(@SectionList,';') S WHERE S.val=I.SectionID)
          OR (@AllowExactSpvComval=1 AND EXISTS
              (
                  SELECT 1 FROM dbo.SysWebCommonValue C
                  WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
                    AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';SPV;'+I.SectionID
                    AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(C.Description,';') X
                                WHERE LTRIM(RTRIM(X.val))=@EmployeeID)
              ))
      )
  AND (@IsAdministrator=1 OR EXISTS (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo', @EmployeeID, '') M WHERE M.MenuID='20022'))
  AND (
       EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation C
               WHERE C.UserID=SU.EmployeeID AND C.AppID='pip'
                 AND C.CompanyID=I.CompanyID AND C.LocationID=I.LocationID)
       OR EXISTS (SELECT 1 FROM dbo.F_SelectOneLogin('pip', SU.EmployeeID, '') L
                  WHERE L.CompanyID=I.CompanyID AND L.LocationID=I.LocationID)
  )
ORDER BY I.InspectionID";
            using (var br = new WAL.BR.CF())
            {
                DataTable rows = br.EQueryP(sql, parameters.ToArray());
                if (rows == null || rows.Rows.Count != inspectionIds.Length)
                    throw new HttpException(403, "Satu atau lebih transaksi tidak ditemukan atau berada di luar hak akses Supervisor.");
                if (rows.AsEnumerable().Any(row =>
                    String.IsNullOrWhiteSpace(Convert.ToString(row["InspectionTypeCode"]).Trim())))
                    throw new HttpException(400, "Inspection Type Code tidak tersedia pada satu atau lebih transaksi.");

                List<string> types = rows.AsEnumerable()
                    .Select(row => Convert.ToString(row["InspectionTypeCode"]).Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (requireSingleInspectionType && types.Count != 1)
                    throw new HttpException(400, "Inspection Type berbeda. Pilih transaksi dengan Inspection Type yang sama saja.");
                return rows;
            }
        }

        [WebMethod]
        public static object ProcessInspectionApprovalBatch(long[] inspectionIds, string action,
            string employeeId, string companyId, string locationId, string remark)
        {
            RequireSameOriginPost();
            if (!IsInspectionSyncUploadEnabled())
                return InspectionSyncMaintenanceResponse();
            employeeId = GFC.CurrentEmployeeID();
            bool isAdministrator = IsInspectionAdministrator(employeeId);
            if (!isAdministrator) employeeId = GFC.RequireMenuEmployee("20022");
            if (!String.Equals(action, "APPROVE", StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(action, "VOID", StringComparison.OrdinalIgnoreCase))
                throw new HttpException(400, "Invalid inspection action.");
            if (String.Equals(action, "VOID", StringComparison.OrdinalIgnoreCase) &&
                String.IsNullOrWhiteSpace(remark))
                throw new HttpException(400, "Reason for void is required.");

            DataTable selected = GetAuthorizedInspectionSelection(inspectionIds, companyId, locationId, true, true);
            List<object> results = new List<object>();
            foreach (DataRow row in selected.Rows)
                results.Add(ProcessInspectionApproval(Convert.ToInt64(row["InspectionID"]),
                    action, employeeId, companyId, locationId, remark));
            return new { success = true, count = results.Count, results = results };
        }

        [WebMethod]
        public static object ProcessInspectionApproval(long inspectionId, string action, string employeeId,
            string companyId, string locationId, string remark)
        {
            RequireSameOriginPost();
            if (!IsInspectionSyncUploadEnabled())
                return InspectionSyncMaintenanceResponse();
            employeeId = GFC.CurrentEmployeeID();
            bool isAdministrator = IsInspectionAdministrator(employeeId);
            if (!isAdministrator) employeeId = GFC.RequireMenuEmployee("20022");
            GFC.RequireCompanyLocation(employeeId, companyId, locationId);
            if (String.IsNullOrWhiteSpace(employeeId))
                throw new HttpException(403, "Supervisor identity is required.");
            if (!String.Equals(action, "APPROVE", StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(action, "VOID", StringComparison.OrdinalIgnoreCase))
                throw new HttpException(400, "Invalid inspection action.");
            if (String.Equals(action, "VOID", StringComparison.OrdinalIgnoreCase) &&
                String.IsNullOrWhiteSpace(remark))
                throw new HttpException(400, "Reason for void is required.");

            using (var br = new WAL.BR.CF())
            {
                DataTable authorized = br.EQueryP(@"
SELECT TOP 1 1
FROM dbo.PIP_T_Inspection I
JOIN dbo.SysWebUser SU ON SU.EmployeeID=@EmployeeID AND SU.IsActive=1
LEFT JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
JOIN dbo.PIP_M_CheckListWOPM T ON T.IDTemplate=I.IDTemplate AND T.SectionID=I.SectionID
WHERE I.InspectionID=@InspectionID
  AND I.CompanyID=@CompanyID AND I.LocationID=@LocationID
  AND ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM')<>'INSPECT'
  AND ISNULL(T.TemplateType,'W')='I' 
  AND (ISNULL(T.CompanyScope,'S')='A'
       OR (';' + ISNULL(T.CompanyLocationList,'') + ';' LIKE '%;' + I.CompanyID + I.LocationID + ';%'))
  AND (ISNULL(T.EmployeeList,'')=''
       OR (';' + ISNULL(T.EmployeeList,'') + ';' LIKE '%;' + I.OwnerEmployeeID + ';%'))
  AND ISNULL(I.IsSubmitted,0)=1
  AND
  (
      (ISNULL(I.IsApproved,0)=0 AND
       (@IsAdministrator=1 OR EXISTS (
          SELECT 1 FROM dbo.SysWebCommonValue C
          WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
            AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';SPV;'+I.SectionID
            AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(C.Description,';') X WHERE LTRIM(RTRIM(X.val))=@EmployeeID)
       )))
      OR
      (ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='PARAM'
       AND ISNULL(I.IsApproved,0)=1 AND ISNULL(I.IsApproved1,0)=0
       AND (@IsAdministrator=1 OR EXISTS (
          SELECT 1 FROM dbo.SysWebCommonValue C
          WHERE C.AppID='INSPEC' AND C.CommonGroup='EmailApproval' AND C.IsDelete=0
            AND C.ID=CONVERT(VARCHAR(30),I.CompanyID)+CONVERT(VARCHAR(30),I.LocationID)+';'+dbo.fnINSPEC_ChiefRoleForSection(I.SectionID)
            AND EXISTS (SELECT 1 FROM dbo.SplitStringConvertToTable(C.Description,';') X WHERE LTRIM(RTRIM(X.val))=@EmployeeID)
       )))
  )
  AND (@IsAdministrator=1 OR EXISTS (SELECT 1 FROM dbo.F_SelectALLMenuAuthorization('inspecfo', @EmployeeID, '') M WHERE M.MenuID='20022'))
",
                    new SqlParameter[] {
                        new SqlParameter("@InspectionID", inspectionId),
                        new SqlParameter("@EmployeeID", employeeId),
                        new SqlParameter("@IsAdministrator", isAdministrator ? 1 : 0),
                        new SqlParameter("@SectionList", GFC.GetEmployeeSection(employeeId)),
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    });
                if (authorized == null || authorized.Rows.Count == 0)
                    throw new HttpException(403, "Inspection is outside the supervisor's authorized section, template, or company/location scope.");

                string appRoot = (HttpContext.Current.Request.ApplicationPath ?? "").TrimEnd('/');
                string origin = HttpContext.Current.Request.Url.GetLeftPart(UriPartial.Authority);
                string correctionUrl = origin + appRoot + "/Secure/inspection.aspx?type=entry&inspectionId=" +
                    inspectionId.ToString(CultureInfo.InvariantCulture);
                DataTable saved = br.EQueryP("spUTL_PIP_T_Inspection_Approval_Execute", new SqlParameter[] {
                    new SqlParameter("@p_InspectionID", inspectionId),
                    new SqlParameter("@p_Action", action.ToUpperInvariant()),
                    new SqlParameter("@p_EmployeeID", employeeId),
                    new SqlParameter("@p_CompanyID", companyId),
                    new SqlParameter("@p_LocationID", locationId),
                    new SqlParameter("@p_Remark", String.IsNullOrWhiteSpace(remark) ? "" : remark),
                    new SqlParameter("@p_CorrectionUrl", correctionUrl)
                }, true, true);
                string followUpWONo = saved != null && saved.Rows.Count > 0 && saved.Columns.Contains("FollowUpWONo") && saved.Rows[0]["FollowUpWONo"] != DBNull.Value
                    ? Convert.ToString(saved.Rows[0]["FollowUpWONo"]) : "";
                object emailDispatch;
                try { emailDispatch = DispatchInspectionEmailOutbox(20, employeeId, companyId); }
                catch (Exception emailError) { emailDispatch = new { configured = false, error = emailError.Message }; }
                return new
                {
                    success = true,
                    action = action.ToUpperInvariant(),
                    inspectionId = inspectionId,
                    followUpWONo = followUpWONo,
                    emailDispatch = emailDispatch
                };
            }
        }

        private static AlternateView CreateInspectionEmailView(long inspectionId, string baseHtml)
        {
            var html = new StringBuilder();
            var linkedResources = new List<LinkedResource>();
            var linkedContentIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var br = new WAL.BR.CF())
                {
                    DataTable header = br.EQueryP(@"
SELECT I.CompanyID,I.LocationID,I.InspectionDate,I.InspectionNo,I.InspectionTypeName,I.InspectionTypeDetailName,
       I.OwnerEmployeeID,I.ScheduledTime,I.Summary,ISNULL(NULLIF(I.InspectionMode,''),ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD')) InspectionMode,
       ISNULL(NULLIF(IT.ScheduleSelectionMode,''),'PARAM') ScheduleSelectionMode
FROM dbo.PIP_T_Inspection I
LEFT JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
WHERE I.InspectionID=@InspectionID",
                        new SqlParameter[] { new SqlParameter("@InspectionID", inspectionId) });
                    if (header.Rows.Count == 0)
                    {
                        html.Append(baseHtml ?? "");
                        return AlternateView.CreateAlternateViewFromString(html.ToString(), Encoding.UTF8, "text/html");
                    }
                    string companyId = GF.GetString(header.Rows[0]["CompanyID"]);
                    string locationId = GF.GetString(header.Rows[0]["LocationID"]);
                    string inspectionNo = GF.GetString(header.Rows[0]["InspectionNo"]);
                    DateTime inspectionDate = Convert.ToDateTime(header.Rows[0]["InspectionDate"]);

                    string inspectionMode = GF.GetString(header.Rows[0]["InspectionMode"]).ToUpperInvariant();
                    bool isLightning = inspectionMode == "BATCH" && String.Equals(GF.GetString(header.Rows[0]["ScheduleSelectionMode"]), "INSPECT", StringComparison.OrdinalIgnoreCase);
                    DataTable schedules;
                    if (isLightning)
                        schedules = br.EQueryP(@"
SELECT DISTINCT D.ScheduleTime FROM dbo.PIP_T_Inspection I
JOIN dbo.PIP_M_InspectionTypeDetail D ON D.InspectionTypeCode=I.InspectionTypeCode
 AND D.InspectionTypeDetailCode=I.InspectionTypeDetailCode
WHERE I.InspectionID=@InspectionID ORDER BY D.ScheduleTime",
                            new SqlParameter[] { new SqlParameter("@InspectionID", inspectionId) });
                    else
                    {
                        schedules = new DataTable();
                        schedules.Columns.Add("ScheduleTime", typeof(string));
                        schedules.Rows.Add("");
                    }
                    DataTable points = br.EQueryP(@"
SELECT TP.ScheduleTime,TP.SeqNo AS InspectionPointTransactionID,TP.Status,TP.AbnormalRemark,
       ISNULL(NULLIF(TP.PointCode,''),P.PointCode) PointCode,
       ISNULL(NULLIF(TP.PointName,''),P.PointName) PointName,
       P.MapID,P.MapX,P.MapY,P.DisplayOrder,
       M.MapCode,M.MapName,M.ImagePath,M.MapGroupID,G.GroupName,G.DisplayOrder GroupSequence
FROM dbo.PIP_T_InspectionPoint TP
LEFT JOIN dbo.PIP_M_InspectionPoint P ON P.InspectionPointID=TP.InspectionPointID
LEFT JOIN dbo.PIP_M_InspectionMap M ON M.MapID=P.MapID
LEFT JOIN dbo.PIP_M_InspectionMapGroup G ON G.MapGroupID=M.MapGroupID
WHERE TP.InspectionID=@InspectionID
ORDER BY TP.ScheduleTime,ISNULL(G.DisplayOrder,0),M.MapGroupID,M.MapID,ISNULL(P.DisplayOrder,0),TP.PointCode",
                        new SqlParameter[] { new SqlParameter("@InspectionID", inspectionId) });
                    DataTable results = br.EQueryP(@"
SELECT R.SeqNo AS InspectionResultID,R.InspectionPointSeqNo AS InspectionPointTransactionID,R.ItemLabel,R.Value,R.Remark1,R.Remark2,R.IsAnomali,R.DisplayOrder
FROM dbo.PIP_T_InspectionResult R
WHERE R.InspectionID=@InspectionID
ORDER BY R.InspectionPointSeqNo,R.DisplayOrder",
                        new SqlParameter[] { new SqlParameter("@InspectionID", inspectionId) });
                    DataTable resultValues = br.EQueryP(@"
SELECT R.SeqNo AS InspectionResultID,R.InspectionPointSeqNo AS InspectionPointTransactionID,R.ItemLabel,
       V.ObjectIndex,V.FieldName,ISNULL(F.FieldLabel,V.FieldName) FieldLabel,V.Value FieldValue
FROM dbo.PIP_T_InspectionResult R
JOIN dbo.PIP_T_InspectionResultValue V ON V.InspectionID=R.InspectionID AND V.InspectionResultSeqNo=R.SeqNo
LEFT JOIN dbo.PIP_M_CheckListWOPM_ItemRepeatField F
  ON F.IDItem=R.IDItem
 AND F.IDRepeat=CASE WHEN V.FieldName<>'' AND LEN(V.FieldName)<=10 AND V.FieldName NOT LIKE '%[^0-9]%'
                     THEN CAST(V.FieldName AS INT) ELSE 0 END
WHERE R.InspectionID=@InspectionID
ORDER BY R.SeqNo,V.ObjectIndex,V.FieldName",
                        new SqlParameter[] { new SqlParameter("@InspectionID", inspectionId) });
                    DataTable photos = br.EQueryP(@"
SELECT InspectionPointSeqNo AS InspectionPointTransactionID,PhotoType,FileName,FileType,SeqNo
FROM dbo.PIP_T_InspectionPhoto
WHERE InspectionID=@InspectionID
ORDER BY InspectionPointSeqNo,PhotoType,SeqNo",
                        new SqlParameter[] { new SqlParameter("@InspectionID", inspectionId) });

                    html.Append(baseHtml ?? "");
                    html.Append("<hr/><h2>").Append(HttpUtility.HtmlEncode(isLightning ? "LIGHTNING DAILY INSPECTION REVIEW" :
                        (inspectionMode == "BATCH" ? "BATCH INSPECTION REVIEW" : "STANDARD INSPECTION REVIEW"))).Append("</h2>");
                    html.Append("<p><strong>").Append(HttpUtility.HtmlEncode(inspectionNo))
                        .Append("</strong> · ").Append(HttpUtility.HtmlEncode(GF.GetString(header.Rows[0]["InspectionTypeName"])))
                        .Append(" · ").Append(HttpUtility.HtmlEncode(GF.GetString(header.Rows[0]["InspectionTypeDetailName"])))
                        .Append(" · ").Append(inspectionDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture)).Append("</p>");

                    string inspectionSummary = GF.GetString(header.Rows[0]["Summary"]);
                    if (inspectionSummary != "")
                        html.Append("<p><strong>Summary:</strong> ").Append(HttpUtility.HtmlEncode(inspectionSummary)).Append("</p>");

                    if (inspectionMode == "STANDARD")
                    {
                        html.Append("<h3>Checklist / Findings</h3><table cellpadding='5' cellspacing='0' style='width:100%;border-collapse:collapse'>");
                        foreach (DataRow result in results.Select("InspectionPointTransactionID IS NULL"))
                        {
                            html.Append("<tr><td style='border-bottom:1px solid #eee'><strong>")
                                .Append(HttpUtility.HtmlEncode(GF.GetString(result["ItemLabel"]))).Append("</strong></td><td style='border-bottom:1px solid #eee'>")
                                .Append(HttpUtility.HtmlEncode(GF.GetString(result["Value"])));
                            long resultId = Convert.ToInt64(result["InspectionResultID"]);
                            foreach (DataRow child in resultValues.Select("InspectionResultID=" + resultId.ToString(CultureInfo.InvariantCulture)))
                                html.Append("<br/><small>").Append(HttpUtility.HtmlEncode(GF.GetString(child["FieldLabel"])))
                                    .Append(" #").Append(Convert.ToString(child["ObjectIndex"])).Append(": ")
                                    .Append(HttpUtility.HtmlEncode(GF.GetString(child["FieldValue"]))).Append("</small>");
                            string remark1 = GF.GetString(result["Remark1"]);
                            string remark2 = GF.GetString(result["Remark2"]);
                            if (remark1 != "") html.Append("<br/>").Append(HttpUtility.HtmlEncode(remark1));
                            if (remark2 != "") html.Append("<br/>").Append(HttpUtility.HtmlEncode(remark2));
                            html.Append("</td></tr>");
                        }
                        html.Append("</table>");
                        foreach (DataRow photo in photos.Select("InspectionPointTransactionID IS NULL"))
                        {
                            string fileName = GF.GetString(photo["FileName"]);
                            string fileType = GF.GetString(photo["FileType"]);
                            string photoPath = "";
                            try { photoPath = GetInspectionPhotoPath(companyId, locationId, inspectionDate, inspectionNo, fileName, fileType); }
                            catch { }
                            if (photoPath == "" || !File.Exists(photoPath)) continue;
                            string cid = "inspection-photo-standard-" + Convert.ToString(photo["PhotoType"]).ToLowerInvariant() + "-" + Convert.ToString(photo["SeqNo"]);
                            var linkedPhoto = new LinkedResource(photoPath, GetInspectionEmailMimeType(fileName + "." + fileType));
                            linkedPhoto.ContentId = cid;
                            linkedPhoto.TransferEncoding = System.Net.Mime.TransferEncoding.Base64;
                            linkedResources.Add(linkedPhoto);
                            html.Append("<br/><img src='cid:").Append(cid).Append("' alt='")
                                .Append(HttpUtility.HtmlEncode(GF.GetString(photo["PhotoType"])))
                                .Append("' style='max-width:240px;height:auto;margin:4px;border:1px solid #ddd'/>");
                        }
                    }

                    foreach (DataRow schedule in schedules.Rows)
                    {
                        string scheduleTime = GF.GetString(schedule["ScheduleTime"]);
                        string scheduleLabel = scheduleTime == "" ? GF.GetString(header.Rows[0]["ScheduledTime"]) : scheduleTime;
                        DataRow[] schedulePoints = points.Select("ScheduleTime='" + scheduleTime.Replace("'", "''") + "'");
                        if (inspectionMode == "STANDARD") continue;
                        html.Append("<section style='margin:18px 0;padding:12px;border:1px solid #ddd;border-radius:8px'>")
                            .Append("<h3>").Append(isLightning ? "Schedule " : "Batch · ")
                            .Append(HttpUtility.HtmlEncode(scheduleLabel)).Append("</h3>");

                        var mapGroups = schedulePoints.Where(row => row["MapID"] != DBNull.Value)
                            .GroupBy(row => Convert.ToInt64(row["MapID"]));
                        if (!mapGroups.Any())
                            html.Append("<p>No floor plan assigned. Point results are listed below.</p>");

                        var renderedGroupNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (var mapGroup in mapGroups)
                        {
                            DataRow map = mapGroup.First();
                            string groupName = GF.GetString(map["GroupName"]);
                            string mapName = GF.GetString(map["MapName"]);
                            if (groupName != "" && renderedGroupNames.Add(groupName))
                                html.Append("<h4>Group Map: ").Append(HttpUtility.HtmlEncode(groupName)).Append("</h4>");
                            html.Append("<div style='margin:10px 0;padding:10px;border:1px solid #eee'>")
                                .Append("<h4>").Append(HttpUtility.HtmlEncode(GF.GetString(map["MapCode"])))
                                .Append(" - ").Append(HttpUtility.HtmlEncode(mapName)).Append("</h4>");

                            string mapPath = "";
                            string mapFile = Path.GetFileName(GF.GetString(map["ImagePath"]).Replace('/', '\\'));
                            string webRoot = (PB.Path_WebFolder1 ?? "").Trim();
                            string appPath = HttpContext.Current.Request.ApplicationPath ?? "";
                            string mapRoot = appPath.Trim('/').ToUpperInvariant().Replace("INSPEC", "PIP");
                            if (mapRoot == "") mapRoot = "PIP";
                            if (mapFile != "" && webRoot != "")
                                mapPath = Path.Combine(webRoot, mapRoot, "PIP_M_InspectionMap",
                                    SafeInspectionMapPathPart(companyId) + "_" + SafeInspectionMapPathPart(locationId), mapFile);
                            string mapCid = "lightning-map-" + Convert.ToInt64(map["MapID"]).ToString(CultureInfo.InvariantCulture);
                            html.Append("<div style='position:relative;display:block;width:100%;margin:6px 0'>");
                            if (mapPath != "" && File.Exists(mapPath))
                            {
                                if (linkedContentIds.Add(mapCid))
                                {
                                    var linkedMap = new LinkedResource(mapPath, GetInspectionEmailMimeType(mapFile));
                                    linkedMap.ContentId = mapCid;
                                    linkedMap.TransferEncoding = System.Net.Mime.TransferEncoding.Base64;
                                    linkedResources.Add(linkedMap);
                                }
                                html.Append("<img src='cid:").Append(mapCid).Append("' alt='")
                                    .Append(HttpUtility.HtmlEncode(mapName))
                                    .Append("' style='display:block;width:100%;height:auto;border:1px solid #ddd'/>");
                            }
                            else if (!String.IsNullOrWhiteSpace(GF.GetString(map["ImagePath"])))
                            {
                                string mapUrl = ResolveInspectionMapUrl(GF.GetString(map["ImagePath"]), companyId, locationId);
                                html.Append("<img src='").Append(HttpUtility.HtmlAttributeEncode(mapUrl))
                                    .Append("' alt='").Append(HttpUtility.HtmlEncode(mapName))
                                    .Append("' style='display:block;width:100%;height:auto;border:1px solid #ddd'/>");
                            }
                            foreach (DataRow markerPoint in mapGroup)
                            {
                                if (markerPoint["MapX"] == DBNull.Value || markerPoint["MapY"] == DBNull.Value) continue;
                                decimal mapX, mapY;
                                if (!Decimal.TryParse(Convert.ToString(markerPoint["MapX"]), NumberStyles.Any, CultureInfo.InvariantCulture, out mapX) ||
                                    !Decimal.TryParse(Convert.ToString(markerPoint["MapY"]), NumberStyles.Any, CultureInfo.InvariantCulture, out mapY)) continue;
                                mapX = Math.Max(0, Math.Min(100, mapX));
                                mapY = Math.Max(0, Math.Min(100, mapY));
                                html.Append("<span style='position:absolute;left:").Append(mapX.ToString(CultureInfo.InvariantCulture))
                                    .Append("%;top:").Append(mapY.ToString(CultureInfo.InvariantCulture))
                                    .Append("%;transform:translate(-50%,-50%);display:inline-block;padding:2px 5px;border-radius:10px;background:#c62828;color:#fff;font-size:10px;font-weight:bold'>")
                                    .Append(HttpUtility.HtmlEncode(GF.GetString(markerPoint["PointCode"])))
                                    .Append("</span>");
                            }
                            html.Append("</div>");

                            html.Append("<table cellpadding='5' cellspacing='0' style='width:100%;border-collapse:collapse'>")
                                .Append("<tr><th align='left' style='border-bottom:1px solid #ddd'>Point</th>")
                                .Append("<th align='left' style='border-bottom:1px solid #ddd'>Status / Finding</th></tr>");
                            foreach (DataRow point in mapGroup)
                            {
                                long pointTransactionId = Convert.ToInt64(point["InspectionPointTransactionID"]);
                                string status = GF.GetString(point["Status"]);
                                string remark = GF.GetString(point["AbnormalRemark"]);
                                html.Append("<tr><td style='border-bottom:1px solid #eee'><strong>")
                                    .Append(HttpUtility.HtmlEncode(GF.GetString(point["PointCode"]))).Append("</strong><br/>")
                                    .Append(HttpUtility.HtmlEncode(GF.GetString(point["PointName"]))).Append("</td><td style='border-bottom:1px solid #eee'>")
                                    .Append(HttpUtility.HtmlEncode(status));
                                if (remark != "") html.Append("<br/>").Append(HttpUtility.HtmlEncode(remark));

                                foreach (DataRow result in results.Select("InspectionPointTransactionID=" + pointTransactionId.ToString(CultureInfo.InvariantCulture)))
                                {
                                    string label = GF.GetString(result["ItemLabel"]);
                                    long resultId = Convert.ToInt64(result["InspectionResultID"]);
                                    foreach (DataRow child in resultValues.Select("InspectionResultID=" + resultId.ToString(CultureInfo.InvariantCulture)))
                                        html.Append("<br/><small>").Append(HttpUtility.HtmlEncode(label)).Append(" · ")
                                            .Append(HttpUtility.HtmlEncode(GF.GetString(child["FieldName"])))
                                            .Append(" #").Append(Convert.ToString(child["ObjectIndex"])).Append(": ")
                                            .Append(HttpUtility.HtmlEncode(GF.GetString(child["FieldValue"]))).Append("</small>");
                                    string value = GF.GetString(result["Value"]);
                                    string remark1 = GF.GetString(result["Remark1"]);
                                    string remark2 = GF.GetString(result["Remark2"]);
                                    if (value != "" || remark1 != "" || remark2 != "")
                                        html.Append("<br/><small>").Append(HttpUtility.HtmlEncode(label)).Append(": ")
                                            .Append(HttpUtility.HtmlEncode(value))
                                            .Append(remark1 != "" ? " · " + HttpUtility.HtmlEncode(remark1) : "")
                                            .Append(remark2 != "" ? " · " + HttpUtility.HtmlEncode(remark2) : "")
                                            .Append("</small>");
                                }

                                foreach (DataRow photo in photos.Select("InspectionPointTransactionID=" + pointTransactionId.ToString(CultureInfo.InvariantCulture)))
                                {
                                    string fileName = GF.GetString(photo["FileName"]);
                                    string fileType = GF.GetString(photo["FileType"]);
                                    string photoPath = "";
                                    try { photoPath = GetInspectionPhotoPath(companyId, locationId, inspectionDate, inspectionNo, fileName, fileType); }
                                    catch { }
                                    if (photoPath == "" || !File.Exists(photoPath)) continue;
                                    string cid = "lightning-photo-" + pointTransactionId.ToString(CultureInfo.InvariantCulture) + "-" +
                                        Convert.ToString(photo["PhotoType"]).ToLowerInvariant() + "-" +
                                        Convert.ToString(photo["SeqNo"]);
                                    var linkedPhoto = new LinkedResource(photoPath, GetInspectionEmailMimeType(fileName + "." + fileType));
                                    linkedPhoto.ContentId = cid;
                                    linkedPhoto.TransferEncoding = System.Net.Mime.TransferEncoding.Base64;
                                    linkedResources.Add(linkedPhoto);
                                    html.Append("<br/><img src='cid:").Append(cid)
                                        .Append("' alt='").Append(HttpUtility.HtmlEncode(GF.GetString(photo["PhotoType"])))
                                        .Append("' style='max-width:220px;height:auto;margin:4px;border:1px solid #ddd'/>");
                                }
                                html.Append("</td></tr>");
                            }
                            html.Append("</table></div>");
                        }
                        html.Append("</section>");
                    }
                }
                AlternateView finalView = AlternateView.CreateAlternateViewFromString(html.ToString(), Encoding.UTF8, "text/html");
                foreach (LinkedResource resource in linkedResources) finalView.LinkedResources.Add(resource);
                return finalView;
            }
            catch
            {
                foreach (LinkedResource resource in linkedResources) { try { resource.Dispose(); } catch { } }
                return AlternateView.CreateAlternateViewFromString(baseHtml ?? "", Encoding.UTF8, "text/html");
            }
        }

        private static string GetInspectionEmailMimeType(string fileName)
        {
            string extension = Path.GetExtension(fileName ?? "").ToLowerInvariant();
            switch (extension)
            {
                case ".png": return "image/png";
                case ".gif": return "image/gif";
                case ".webp": return "image/webp";
                case ".bmp": return "image/bmp";
                case ".jpg":
                case ".jpeg": return "image/jpeg";
                default: return "application/octet-stream";
            }
        }

        private static void RequireSameOriginPost()
        {
            HttpRequest request = HttpContext.Current == null ? null : HttpContext.Current.Request;
            if (request == null || !String.Equals(request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
                throw new HttpException(405, "Approval actions require POST.");

            string origin = (request.Headers["Origin"] ?? "").Trim();
            Uri source = null;
            if (origin != "" && !Uri.TryCreate(origin, UriKind.Absolute, out source))
                throw new HttpException(403, "Invalid request origin.");
            if (source == null && request.UrlReferrer != null) source = request.UrlReferrer;
            if (source == null || !String.Equals(source.Scheme, request.Url.Scheme, StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(source.Authority, request.Url.Authority, StringComparison.OrdinalIgnoreCase))
                throw new HttpException(403, "Cross-origin approval requests are not allowed.");
        }

        private static object DispatchInspectionEmailOutbox(int batchSize, string senderEmployeeId, string companyId)
        {
            // Read/queue endpoints may invoke dispatch as a side effect. Keep those
            // endpoints readable during maintenance, but never claim or send outbox rows.
            if (!IsInspectionSyncUploadEnabled())
                return new { configured = false, maintenance = true, message = InspectionSyncMaintenanceMessage };

            /* Email is optional. Eligible rows are materialized once, then reused for the
               UPDLOCK/READPAST claim so the expensive approval-email function is not
               repeated inside the claim subquery. */
            using (var br = new WAL.BR.CF())
            {
                DataTable queue = br.EQueryP(@"
SET NOCOUNT ON;
IF OBJECT_ID('tempdb..#EligibleOutbox') IS NOT NULL DROP TABLE #EligibleOutbox;
IF OBJECT_ID('tempdb..#ClaimedOutbox') IS NOT NULL DROP TABLE #ClaimedOutbox;

SELECT DISTINCT O.EmailOutboxID,I.CompanyID
INTO #EligibleOutbox
FROM dbo.PIP_T_InspectionEmailOutbox O
JOIN dbo.PIP_T_Inspection I ON I.InspectionID=O.InspectionID
LEFT JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
LEFT JOIN dbo.PIP_T_InspectionApprovalHistory H ON H.InspectionID=O.InspectionID AND H.SeqNo=O.ApprovalSeqNo
WHERE O.EntityType IN ('INSPECTION','LIGHTNING')
  AND O.DeliveryStatus IN ('PENDING','FAILED')
  AND O.AttemptCount<5
  AND O.NextAttemptDate<=GETDATE()
  AND dbo.fnINSPEC_ApprovalEmailEnabled
  (
      I.CompanyID,I.LocationID,
      CASE WHEN O.EntityType='LIGHTNING'
                 OR (ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='INSPECT')
           THEN 'BATCH;INSPECT'
           WHEN ISNULL(NULLIF(I.InspectionMode,''),ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD'))='STANDARD'
           THEN 'STANDARD' ELSE 'BATCH;PARAM' END,
      CASE
          WHEN O.RecipientType='APPROVER' AND CHARINDEX(':SPV:',O.NotificationKey)>0 THEN 'SPV'
          WHEN O.RecipientType='APPROVER' AND CHARINDEX(':CHIEF:',O.NotificationKey)>0 THEN 'CHIEF'
          WHEN O.RecipientType='APPROVER' AND CHARINDEX(':CHIEF_SEC:',O.NotificationKey)>0 THEN 'CHIEF_SEC'
          WHEN O.RecipientType='APPROVER' AND CHARINDEX(':CHIEF_ENG:',O.NotificationKey)>0
               THEN CASE WHEN O.EntityType='LIGHTNING' THEN 'CHIEF_ENG' ELSE 'CHIEF' END
          WHEN O.RecipientType='TECHNICIAN' AND H.StageCode IN ('TECHNICIAN','SPV') THEN 'SPV'
          WHEN O.RecipientType='TECHNICIAN' AND O.EntityType='INSPECTION' AND H.StageCode IN ('CHIEF_ENG','CHIEF_SEC','CHIEF_HK') THEN 'CHIEF'
          WHEN O.RecipientType='TECHNICIAN' THEN H.StageCode
          ELSE '' END
  )=1;

CREATE UNIQUE CLUSTERED INDEX IX_EligibleOutbox ON #EligibleOutbox(EmailOutboxID);

DECLARE @EmailConfigured BIT;
SET @EmailConfigured=CASE WHEN EXISTS
(
    SELECT 1 FROM #EligibleOutbox E WHERE E.CompanyID=@C
) THEN 1 ELSE 0 END;

SELECT TOP 0
       CAST(N.EmailOutboxID AS BIGINT) EmailOutboxID,
       N.EntityType,N.InspectionID AS EntityID,N.RecipientEmail,N.EmailSubject,N.HtmlBody,N.PlainBody,
       CAST(0 AS INT) AttemptCount,
       CAST(NULL AS BIT) IsConfigured
INTO #ClaimedOutbox
FROM dbo.PIP_T_InspectionEmailOutbox O
LEFT JOIN dbo.PIP_T_InspectionEmailOutbox N ON 1=0;

SELECT TOP 0
       ISNULL(LTRIM(RTRIM(E.emailaddress)),'') EmailAddress,
       ISNULL(LTRIM(RTRIM(E.Name)),'') EmployeeName
INTO #SenderDetails
FROM dbo.M_HRD_Employee E;

IF @EmailConfigured=1
BEGIN
    /* Sender lookup remains behind the feature gate and happens before any claim,
       so a sender lookup failure cannot leave rows stranded in SENDING. */
    INSERT INTO #SenderDetails(EmailAddress,EmployeeName)
    SELECT TOP 1
           ISNULL(LTRIM(RTRIM(E.emailaddress)),''),
           ISNULL(LTRIM(RTRIM(E.Name)),'')
    FROM dbo.M_HRD_Employee E
    WHERE E.EmployeeID=@SenderEmployeeID AND E.CompanyID=@C
      AND ISNULL(E.TerminationDate,'')=''
      AND ISNULL(LTRIM(RTRIM(E.emailaddress)),'')<>'';

    /* Keep the existing gate: do not clean or claim outbox rows when the requested
       company has no notification eligible for delivery. */
    UPDATE O
    SET DeliveryStatus='FAILED',
        AttemptCount=5,
        LastError=N'SKIPPED: recipient employee is terminated or no longer exists; notification was not sent.',
        NextAttemptDate=GETDATE()
    FROM dbo.PIP_T_InspectionEmailOutbox O
    JOIN dbo.PIP_T_Inspection I ON I.InspectionID=O.InspectionID
    LEFT JOIN dbo.M_HRD_Employee E
      ON E.EmployeeID=O.RecipientEmployeeID AND E.CompanyID=I.CompanyID
    WHERE O.EntityType IN ('INSPECTION','LIGHTNING')
      AND O.RecipientType='APPROVER'
      AND O.DeliveryStatus IN ('PENDING','FAILED')
      AND O.AttemptCount<5
      AND I.CompanyID=@C
      AND (E.EmployeeID IS NULL OR ISNULL(E.TerminationDate,'')<>'');

    ;WITH EmailQueue AS
    (
        SELECT TOP (@BatchSize) O.*
        FROM dbo.PIP_T_InspectionEmailOutbox O WITH (UPDLOCK,READPAST,ROWLOCK)
        INNER JOIN #EligibleOutbox E ON E.EmailOutboxID=O.EmailOutboxID
        WHERE O.DeliveryStatus IN ('PENDING','FAILED')
          AND O.NextAttemptDate<=GETDATE()
          AND O.AttemptCount<5
        ORDER BY O.EmailOutboxID
    )
    UPDATE EmailQueue
    SET DeliveryStatus='SENDING',AttemptCount=AttemptCount+1,LastAttemptDate=GETDATE()
    OUTPUT inserted.EmailOutboxID,inserted.EntityType,inserted.InspectionID,
           inserted.RecipientEmail,inserted.EmailSubject,inserted.HtmlBody,inserted.PlainBody,inserted.AttemptCount
    INTO #ClaimedOutbox
    (
        EmailOutboxID,EntityType,EntityID,RecipientEmail,EmailSubject,HtmlBody,PlainBody,AttemptCount
    );
END;

IF NOT EXISTS (SELECT 1 FROM #ClaimedOutbox)
    INSERT INTO #ClaimedOutbox
        (EmailOutboxID,EntityType,EntityID,RecipientEmail,EmailSubject,HtmlBody,PlainBody,AttemptCount,IsConfigured)
    VALUES (NULL,NULL,NULL,NULL,NULL,NULL,NULL,0,@EmailConfigured);
ELSE
    UPDATE #ClaimedOutbox SET IsConfigured=@EmailConfigured;

SELECT C.EmailOutboxID,C.EntityType,C.EntityID,C.RecipientEmail,C.EmailSubject,
       C.HtmlBody,C.PlainBody,C.AttemptCount,C.IsConfigured,
       S.EmailAddress,S.EmployeeName
FROM #ClaimedOutbox C
OUTER APPLY (SELECT TOP 1 EmailAddress,EmployeeName FROM #SenderDetails) S
ORDER BY C.EmailOutboxID;",
                    new SqlParameter[] {
                        new SqlParameter("@C", companyId ?? ""),
                        new SqlParameter("@SenderEmployeeID", senderEmployeeId ?? ""),
                        new SqlParameter("@BatchSize", Math.Max(1, Math.Min(batchSize, 50)))
                    }, false, true);

                bool emailConfigured = queue != null && queue.Rows.Count > 0 &&
                    queue.Rows[0]["IsConfigured"] != DBNull.Value &&
                    Convert.ToBoolean(queue.Rows[0]["IsConfigured"]);
                if (!emailConfigured)
                    return new { attempted = 0, sent = 0, failed = 0, pending = 0, configured = false };

                string fromAddress = queue.Rows[0]["EmailAddress"] == DBNull.Value
                    ? "" : Convert.ToString(queue.Rows[0]["EmailAddress"]).Trim();
                string fromName = queue.Rows[0]["EmployeeName"] == DBNull.Value
                    ? "" : Convert.ToString(queue.Rows[0]["EmployeeName"]).Trim();

                int sent = 0, failed = 0, attempted = 0;
                foreach (DataRow row in queue.Rows)
                {
                    if (row["EmailOutboxID"] == DBNull.Value) continue;
                    attempted++;
                    long outboxId = Convert.ToInt64(row["EmailOutboxID"]);
                    try
                    {
                        string toAddress = Convert.ToString(row["RecipientEmail"]).Trim();
                        string subject = Convert.ToString(row["EmailSubject"]);
                        string htmlBody = Convert.ToString(row["HtmlBody"]);

                        if (String.IsNullOrWhiteSpace(toAddress))
                            throw new InvalidOperationException("Recipient email is empty.");
                        if (String.IsNullOrWhiteSpace(fromAddress))
                            throw new InvalidOperationException("Email address login employee tidak ditemukan di M_HRD_Employee.");

                        if (!GF.SendEmail(
                                fromAddress,
                                fromName,
                                toAddress,
                                subject,
                                htmlBody,
                                "",
                                "",
                                "",
                                ""))
                            throw new InvalidOperationException("GF.SendEmail returned false.");

                        br.EQueryP(@"UPDATE dbo.PIP_T_InspectionEmailOutbox
SET DeliveryStatus='SENT',SentDate=GETDATE(),LastError=NULL
WHERE EmailOutboxID=@ID AND DeliveryStatus='SENDING'",
                            new SqlParameter[] { new SqlParameter("@ID", outboxId) });
                        sent++;
                    }
                    catch (Exception ex)
                    {
                        string error = ex.Message ?? "Email send failed.";
                        if (error.Length > 1900) error = error.Substring(0, 1900);
                        br.EQueryP(@"
UPDATE dbo.PIP_T_InspectionEmailOutbox
SET DeliveryStatus='FAILED',LastError=@Error,
    NextAttemptDate=DATEADD(MINUTE,
        CASE WHEN AttemptCount=1 THEN 5 WHEN AttemptCount=2 THEN 10
             WHEN AttemptCount=3 THEN 20 WHEN AttemptCount=4 THEN 40 ELSE 60 END,GETDATE())
WHERE EmailOutboxID=@ID AND DeliveryStatus='SENDING'",
                            new SqlParameter[] {
                                new SqlParameter("@Error", error),
                                new SqlParameter("@ID", outboxId)
                            });
                        failed++;
                    }
                }

                DataTable pending = br.EQuery(@"
SELECT COUNT(1) PendingCount
FROM dbo.PIP_T_InspectionEmailOutbox O
WHERE O.DeliveryStatus IN ('PENDING','FAILED','SENDING')
  AND EXISTS
  (
      SELECT 1
      FROM dbo.PIP_T_Inspection I
      LEFT JOIN dbo.PIP_M_InspectionType IT ON IT.InspectionTypeCode=I.InspectionTypeCode
      LEFT JOIN dbo.PIP_T_InspectionApprovalHistory H ON H.InspectionID=O.InspectionID AND H.SeqNo=O.ApprovalSeqNo
      WHERE I.InspectionID=O.InspectionID
        AND dbo.fnINSPEC_ApprovalEmailEnabled
        (
            I.CompanyID,I.LocationID,
            CASE WHEN O.EntityType='LIGHTNING'
                       OR (ISNULL(IT.InspectionMode,'STANDARD')='BATCH' AND ISNULL(IT.ScheduleSelectionMode,'PARAM')='INSPECT')
                 THEN 'BATCH;INSPECT'
                 WHEN ISNULL(NULLIF(I.InspectionMode,''),ISNULL(NULLIF(IT.InspectionMode,''),'STANDARD'))='STANDARD'
                 THEN 'STANDARD' ELSE 'BATCH;PARAM' END,
            CASE
                WHEN O.RecipientType='APPROVER' AND CHARINDEX(':SPV:',O.NotificationKey)>0 THEN 'SPV'
                WHEN O.RecipientType='APPROVER' AND CHARINDEX(':CHIEF:',O.NotificationKey)>0 THEN 'CHIEF'
          WHEN O.RecipientType='APPROVER' AND CHARINDEX(':CHIEF_SEC:',O.NotificationKey)>0 THEN 'CHIEF_SEC'
                WHEN O.RecipientType='APPROVER' AND CHARINDEX(':CHIEF_ENG:',O.NotificationKey)>0
                     THEN CASE WHEN O.EntityType='LIGHTNING' THEN 'CHIEF_ENG' ELSE 'CHIEF' END
                WHEN O.RecipientType='TECHNICIAN' AND H.StageCode IN ('TECHNICIAN','SPV') THEN 'SPV'
                WHEN O.RecipientType='TECHNICIAN' AND O.EntityType='INSPECTION' AND H.StageCode IN ('CHIEF_ENG','CHIEF_SEC','CHIEF_HK') THEN 'CHIEF'
                WHEN O.RecipientType='TECHNICIAN' THEN H.StageCode
                ELSE '' END
        )=1
  )");
                return new
                {
                    attempted = attempted,
                    sent = sent,
                    failed = failed,
                    pending = pending.Rows.Count > 0 ? Convert.ToInt32(pending.Rows[0]["PendingCount"]) : 0,
                    configured = true
                };
            }
        }

        private static string TokenString(JObject obj, string name)
        {
            JToken token = obj == null ? null : obj[name];
            return token == null || token.Type == JTokenType.Null ? "" : token.ToString();
        }

        private static int TokenInt(JObject obj, string name)
        {
            int value;
            return Int32.TryParse(TokenString(obj, name), out value) ? value : 0;
        }

        private static long TokenLong(JObject obj, string name)
        {
            long value;
            return Int64.TryParse(TokenString(obj, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : 0L;
        }

        private static bool TokenBool(JObject obj, string name)
        {
            bool value;
            return Boolean.TryParse(TokenString(obj, name), out value) && value;
        }

        private static string ResolveInspectionMapUrl(string storedPath, string companyId, string locationId)
        {
            string path = (storedPath ?? "").Trim();
            if (path == "") return "";

            // Accept legacy absolute URLs/relative paths, but always rebuild
            // the target from this request's host and deployed INSPEC app name.
            Uri oldUrl;
            if (Uri.TryCreate(path, UriKind.Absolute, out oldUrl) &&
                (oldUrl.Scheme == Uri.UriSchemeHttp || oldUrl.Scheme == Uri.UriSchemeHttps))
                path = oldUrl.AbsolutePath;

            path = path.Replace('\\', '/');
            int query = path.IndexOf('?');
            if (query >= 0) path = path.Substring(0, query);
            int fragment = path.IndexOf('#');
            if (fragment >= 0) path = path.Substring(0, fragment);
            path = path.Trim('/');

            string companyLocation = SafeInspectionMapPathPart(companyId) + "_" +
                SafeInspectionMapPathPart(locationId);

            // ImagePath is allowed to contain subfolders, e.g. Lighting/file.png
            // or Parking/file.png. For legacy absolute URLs, remove the known
            // storage root and company/location folder before rebuilding the URL.
            const string mapFolder = "PIP_M_InspectionMap/";
            int mapFolderIndex = path.IndexOf(mapFolder, StringComparison.OrdinalIgnoreCase);
            if (mapFolderIndex >= 0)
                path = path.Substring(mapFolderIndex + mapFolder.Length);

            string[] storedSegments = path.Split(new char[] { '/' },
                StringSplitOptions.RemoveEmptyEntries);
            int firstSegment = 0;
            if (storedSegments.Length > 0 &&
                String.Equals(storedSegments[0], companyLocation, StringComparison.OrdinalIgnoreCase))
                firstSegment = 1;

            var encodedSegments = new List<string>();
            for (int i = firstSegment; i < storedSegments.Length; i++)
            {
                string segment;
                try
                {
                    segment = Uri.UnescapeDataString(storedSegments[i]).Trim();
                }
                catch
                {
                    return "";
                }

                if (segment == "" || segment == ".") continue;
                if (segment == ".." || segment.IndexOf(':') >= 0 ||
                    segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    return "";

                encodedSegments.Add(Uri.EscapeDataString(segment));
            }

            if (encodedSegments.Count == 0) return "";

            string appPath = HttpContext.Current.Request.ApplicationPath ?? "";
            string root = appPath.Trim('/').ToUpperInvariant().Replace("INSPEC", "PIP");
            if (root == "") root = "PIP";
            string relativeUrl = "/ToolsLib/" + root + "/PIP_M_InspectionMap/" +
                companyLocation + "/" + String.Join("/", encodedSegments.ToArray());
            return HttpContext.Current.Request.Url.GetLeftPart(UriPartial.Authority) + relativeUrl;
        }

        private static string SafeInspectionMapPathPart(string value)
        {
            string result = new string((value ?? "").Where(
                c => Char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray());
            return result == "" ? "_" : result;
        }

        private static object DbString(string value)
        {
            return value ?? "";
        }

        private static string Limit(string value, int maxLength)
        {
            value = value ?? "";
            return value.Length <= maxLength ? value : value.Substring(0, maxLength);
        }

        private static DateTime ParseDate(string value, DateTime fallback)
        {
            DateTime parsed;
            return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out parsed)
                ? parsed : fallback;
        }

        private static object ParseNullableDate(string value)
        {
            if (String.IsNullOrWhiteSpace(value)) return new DateTime(1900, 1, 1);
            DateTime parsed;
            if (!DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out parsed))
                return new DateTime(1900, 1, 1);
            return parsed;
        }

        private static SqlParameter CreateInspectionGpsDecimalParameter(string name, string value, byte precision, byte scale)
        {
            SqlParameter parameter = new SqlParameter(name, SqlDbType.Decimal);
            parameter.Precision = precision;
            parameter.Scale = scale;
            decimal parsed;
            parameter.Value = Decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out parsed)
                ? (object)parsed
                : DBNull.Value;
            return parameter;
        }

        private static SqlParameter CreateInspectionGpsDateParameter(string name, string value)
        {
            SqlParameter parameter = new SqlParameter(name, SqlDbType.DateTime);
            parameter.Value = String.IsNullOrWhiteSpace(value)
                ? (object)DBNull.Value
                : ParseNullableDate(value);
            return parameter;
        }
    }
}
