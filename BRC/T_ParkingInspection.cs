using System;
using System.Data;
using System.Data.SqlClient;
namespace INSPEC.BRC
{
    public class T_ParkingInspection : WAL.BR.BRInteractionBase
    {
        // Compatibility: older email dispatcher still calls 3-argument Get.
        // Fail closed instead of silently choosing SHIFT1 and losing SHIFT2.
        [Obsolete("Gunakan Get(companyID, locationID, date, shiftCode).")]
        public DataSet Get(string companyID, string locationID, DateTime date)
        {
            throw new NotSupportedException("Dispatcher lama belum mendukung Parking dua shift. " +
                "Nonaktifkan email sampai R2E selesai.");
        }

        public DataSet Get(string companyID, string locationID, DateTime date, string shiftCode)
        {
            DataSet ds = new DataSet();
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand("dbo.spINSPEC_GetParkingInspection", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add("@CompanyID", SqlDbType.VarChar, 20).Value = companyID;
                    cmd.Parameters.Add("@LocationID", SqlDbType.VarChar, 20).Value = locationID;
                    cmd.Parameters.Add("@InspectionDate", SqlDbType.Date).Value = date.Date;
                    cmd.Parameters.Add("@ShiftCode", SqlDbType.VarChar, 10).Value = RequiredShift(shiftCode);
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd)) da.Fill(ds);
                }
                return ds;
            }
            finally { if (_mainConnection.State != ConnectionState.Closed)_mainConnection.Close(); }
        }
        public int Save(string companyID, string locationID, int mapID, DateTime date, int slotID,
         string plate, string jenis, string pintu, string body, string roda, string notes, string user, string shiftCode)
        {
            RequiredShift(shiftCode);
            if (String.IsNullOrWhiteSpace(companyID) || String.IsNullOrWhiteSpace(locationID) ||
                String.IsNullOrWhiteSpace(user) || user.Length > 50 || date.Date > DateTime.Today ||
                mapID <= 0 || slotID <= 0)
                throw new ArgumentException("Invalid Parking save scope, actor, date, map, or slot.");

            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();

                // Initialize daily DRAFT before Save starts its own SQL transaction.
                // The existing write guard requires this header on a new inspection date.
                using (SqlCommand ensure = new SqlCommand("dbo.spINSPEC_EnsureParkingDailyDraft", _mainConnection))
                {
                    ensure.CommandType = CommandType.StoredProcedure;
                    ensure.CommandTimeout = 60;
                    ensure.Parameters.Add("@CompanyID", SqlDbType.VarChar, 20).Value = companyID;
                    ensure.Parameters.Add("@LocationID", SqlDbType.VarChar, 20).Value = locationID;
                    ensure.Parameters.Add("@InspectionDate", SqlDbType.Date).Value = date.Date;
                    ensure.Parameters.Add("@ActorUserID", SqlDbType.VarChar, 50).Value = user;
                    ensure.ExecuteNonQuery();
                }

                using (SqlCommand cmd = new SqlCommand("dbo.spINSPEC_SaveParkingInspection", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add("@CompanyID", SqlDbType.VarChar, 20).Value = companyID;
                    cmd.Parameters.Add("@LocationID", SqlDbType.VarChar, 20).Value = locationID;
                    cmd.Parameters.Add("@MapID", SqlDbType.Int).Value = mapID;
                    cmd.Parameters.Add("@InspectionDate", SqlDbType.Date).Value = date.Date;
                    cmd.Parameters.Add("@SlotID", SqlDbType.Int).Value = slotID;
                    cmd.Parameters.Add("@NoPolisi", SqlDbType.NVarChar, 40).Value = plate;
                    cmd.Parameters.Add("@Jenis", SqlDbType.NVarChar, 100).Value = jenis;
                    cmd.Parameters.Add("@Pintu", SqlDbType.NVarChar, 50).Value = (object)pintu ?? DBNull.Value;
                    cmd.Parameters.Add("@Body", SqlDbType.NVarChar, 50).Value = (object)body ?? DBNull.Value;
                    cmd.Parameters.Add("@Roda", SqlDbType.NVarChar, 50).Value = (object)roda ?? DBNull.Value;
                    cmd.Parameters.Add("@Notes", SqlDbType.NVarChar, 2000).Value = (object)notes ?? DBNull.Value;
                    cmd.Parameters.Add("@UpdatedBy", SqlDbType.NVarChar, 200).Value = user;
                    cmd.Parameters.Add("@ShiftCode", SqlDbType.VarChar, 10).Value = RequiredShift(shiftCode);
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read() || !reader.HasRows ||
                            !HasColumn(reader, "InspectionID") ||
                            !HasColumn(reader, "ShiftCode") ||
                            !HasColumn(reader, "SaveStatus"))
                            throw new DataException("Save Parking tidak mengembalikan kontrak R2B yang diharapkan.");
                        string status = Convert.ToString(reader["SaveStatus"]);
                        if (!String.Equals(status, "SUCCESS", StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("Save Parking gagal: " + status);
                        if (Convert.ToString(reader["ShiftCode"]) != shiftCode)
                            throw new DataException("Save Parking mengembalikan shift berbeda.");
                        int inspectionID = Convert.ToInt32(reader["InspectionID"]);
                        if (inspectionID <= 0) throw new DataException("InspectionID invalid.");
                        return inspectionID;
                    }
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed)_mainConnection.Close(); }
        }
        private static bool HasColumn(SqlDataReader reader, string name)
        {
            for (int i = 0; i < reader.FieldCount; i++)
                if (String.Equals(reader.GetName(i), name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }


        private static string RequiredShift(string shiftCode)
        {
            if (shiftCode != "SHIFT1" && shiftCode != "SHIFT2")
                throw new ArgumentException("ShiftCode wajib SHIFT1 atau SHIFT2.");
            return shiftCode;
        }

        // R2D-02: metadata status untuk UI. Semua action tetap read-only pada tahap ini.
        // FloorScope = tanggal+shift+map; VerifyScope = tanggal+shift; FinalScope = tanggal.
        public DataSet GetShiftOverview(string companyID, string locationID, DateTime date)
        {
            var ds = new DataSet();
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                const string sql = @"
SELECT H.MapID,H.ShiftCode,H.WorkflowStatus,H.InspectionID
FROM dbo.INSPEC_T_H_ParkingInspection H
INNER JOIN dbo.INSPEC_M_ParkingMap M ON M.CompanyID=H.CompanyID
 AND M.LocationID=H.LocationID AND M.MapID=H.MapID
WHERE H.CompanyID=@C AND H.LocationID=@L AND H.InspectionDate=@D
 AND H.ShiftCode IN ('SHIFT1','SHIFT2')
 AND M.IsActive=1 AND M.IsCurrentVersion=1;
SELECT A.ActionCode,A.ShiftCode,A.MapID,A.ActionBy,A.ActionDate,
 CONVERT(VARCHAR(19),A.ActionDate,120) AS ActionDateText
FROM dbo.INSPEC_T_ParkingApprovalHistory A
WHERE A.CompanyID=@C AND A.LocationID=@L AND A.InspectionDate=@D
 AND A.ActionCode IN ('CHECKED','VERIFIED','ACKNOWLEDGED');
SELECT D.ParkingDailyID,D.WorkflowStatus,D.RowVer
FROM dbo.INSPEC_T_H_ParkingInspectionDaily D
WHERE D.CompanyID=@C AND D.LocationID=@L AND D.InspectionDate=@D;";
                using (var cmd = new SqlCommand(sql, _mainConnection))
                {
                    cmd.Parameters.Add("@C", SqlDbType.VarChar, 20).Value = companyID;
                    cmd.Parameters.Add("@L", SqlDbType.VarChar, 20).Value = locationID;
                    cmd.Parameters.Add("@D", SqlDbType.Date).Value = date.Date;
                    using (var da = new SqlDataAdapter(cmd)) da.Fill(ds);
                }
                return ds;
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }


        // R2D-04: DB procedure remains sole authority for WAL permissions.
        public bool CanApprove(string companyID, string locationID, string actorUserID, string approvalCode)
        {
            string roleCode;
            if (approvalCode == "CHECKED") roleCode = "INSPEC_PARKING";
            else if (approvalCode == "VERIFIED") roleCode = "INSPEC_PARKING_SUPERVISOR";
            else if (approvalCode == "ACKNOWLEDGED") roleCode = "INSPEC_Acknowledger1";
            else throw new ArgumentException("Unknown Parking approval action.");
            if (String.IsNullOrWhiteSpace(actorUserID)) return false;
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (var cmd = new SqlCommand("dbo.spINSPEC_AssertParkingApprovalAccess", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add("@ActorUserID", SqlDbType.VarChar, 50).Value = actorUserID;
                    cmd.Parameters.Add("@CompanyID", SqlDbType.VarChar, 20).Value = companyID;
                    cmd.Parameters.Add("@LocationID", SqlDbType.VarChar, 20).Value = locationID;
                    cmd.Parameters.Add("@RequiredUserGroupID", SqlDbType.VarChar, 50).Value = roleCode;
                    try { cmd.ExecuteNonQuery(); return true; }
                    catch (SqlException) { return false; } // Preview only: mutation validates again.
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }

        public void EnsureDailyDraft(string companyID, string locationID, DateTime date, string actorUserID)
        {
            ExecuteApproval("dbo.spINSPEC_EnsureParkingDailyDraft", companyID, locationID, date,
                null, null, actorUserID, false, null, null);
        }

        // R2D-04A: create a DRAFT header with no vehicle details only after
        // the user explicitly confirms the selected floor is empty.
        // CHECKED itself still goes through spINSPEC_CheckParkingFloor.
        public void EnsureEmptyFloorDraft(string companyID, string locationID,
            DateTime date, int mapID, string shiftCode, string actorUserID, bool confirmedEmpty)
        {
            if (!confirmedEmpty) throw new InvalidOperationException("Konfirmasi lantai kosong diperlukan.");
            ExecuteApproval("dbo.spINSPEC_EnsureParkingEmptyFloorDraft", companyID,
                locationID, date, mapID, RequiredShift(shiftCode), actorUserID,
                true, null, null);
        }

        public void CheckFloor(string companyID, string locationID, DateTime date, int mapID,
            string shiftCode, string actorUserID, bool confirmNoVehicles)
        {
            ExecuteApproval("dbo.spINSPEC_CheckParkingFloor", companyID, locationID, date,
                mapID, RequiredShift(shiftCode), actorUserID, confirmNoVehicles, null, null);
        }

        public void VerifyShift(string companyID, string locationID, DateTime date,
            string shiftCode, string actorUserID)
        {
            ExecuteApproval("dbo.spINSPEC_VerifyParkingShift", companyID, locationID, date,
                null, RequiredShift(shiftCode), actorUserID, false, null, null);
        }

        public void AcknowledgeDay(string companyID, string locationID, DateTime date,
            string actorUserID, byte[] expectedRowVer)
        {
            if (expectedRowVer == null || expectedRowVer.Length != 8)
                throw new ArgumentException("RowVer final harus 8 byte.");
            ExecuteApproval("dbo.spINSPEC_AcknowledgeParkingDay", companyID, locationID, date,
                null, null, actorUserID, false, expectedRowVer, null);
        }

        private void ExecuteApproval(string procedure, string companyID, string locationID, DateTime date,
            int? mapID, string shiftCode, string actor, bool noVehicles, byte[] rowVer, string remarks)
        {
            if (String.IsNullOrWhiteSpace(companyID) || String.IsNullOrWhiteSpace(locationID) ||
                String.IsNullOrWhiteSpace(actor) || actor.Length > 50 || date.Date > DateTime.Today)
                throw new InvalidOperationException("Invalid Parking approval actor, scope, or date.");
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (var cmd = new SqlCommand(procedure, _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 120;
                    cmd.Parameters.Add("@CompanyID", SqlDbType.VarChar, 20).Value = companyID;
                    cmd.Parameters.Add("@LocationID", SqlDbType.VarChar, 20).Value = locationID;
                    cmd.Parameters.Add("@InspectionDate", SqlDbType.Date).Value = date.Date;
                    if (mapID.HasValue) cmd.Parameters.Add("@MapID", SqlDbType.Int).Value = mapID.Value;
                    if (shiftCode != null) cmd.Parameters.Add("@ShiftCode", SqlDbType.VarChar, 10).Value = shiftCode;
                    cmd.Parameters.Add("@ActorUserID", SqlDbType.VarChar, 50).Value = actor;
                    if (procedure == "dbo.spINSPEC_CheckParkingFloor" ||
                        procedure == "dbo.spINSPEC_EnsureParkingEmptyFloorDraft")
                        cmd.Parameters.Add("@ConfirmNoVehicles", SqlDbType.Bit).Value = noVehicles;
                    if (rowVer != null) cmd.Parameters.Add("@ExpectedRowVer", SqlDbType.Binary, 8).Value = rowVer;
                    if (procedure != "dbo.spINSPEC_EnsureParkingDailyDraft" &&
                        procedure != "dbo.spINSPEC_EnsureParkingEmptyFloorDraft")
                        cmd.Parameters.Add("@Remarks", SqlDbType.NVarChar, 1000).Value = (object)remarks ?? DBNull.Value;
                    cmd.ExecuteNonQuery();
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }

        // PARKING-04C: LEGACY ONLY; DO NOT invoke for shift-specific dates.
        public DataSet GetDailyApproval(string companyID, string locationID, DateTime inspectionDate, string userID)
        {
            if (String.IsNullOrWhiteSpace(companyID) || String.IsNullOrWhiteSpace(locationID))
                throw new ArgumentException("CompanyID/LocationID tidak tersedia.");
            DataSet ds = new DataSet();
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand(@"
SELECT ParkingDailyID, WorkflowStatus, ConfirmedNoVehicles, RowVer
FROM dbo.INSPEC_T_H_ParkingInspectionDaily
WHERE CompanyID=@C AND LocationID=@L AND InspectionDate=@D;
SELECT H.ActionCode, H.ActionBy, H.ActionDate, H.Remarks, R.ApprovalOrder
FROM dbo.INSPEC_T_ParkingApprovalHistory H
INNER JOIN dbo.INSPEC_M_ParkingApprovalRole R
 ON R.ApprovalRoleID=H.ApprovalRoleID
 AND R.CompanyID=H.CompanyID AND R.LocationID=H.LocationID
WHERE H.CompanyID=@C AND H.LocationID=@L AND H.InspectionDate=@D
ORDER BY R.ApprovalOrder, H.ActionDate;
SELECT R.ApprovalCode,
 CAST(CASE WHEN EXISTS (
    SELECT 1 FROM dbo.SysWebUser U
    INNER JOIN dbo.SysWebUserUserGroup UG ON UG.UserID=U.UserID
    INNER JOIN dbo.SysWebUserGroup G ON G.UserGroupID=UG.UserGroupID
    WHERE U.UserID=@U AND U.IsActive=1
      AND UG.UserGroupID=R.ExistingRoleCode AND G.isActive=1
      AND EXISTS (SELECT 1 FROM dbo.SysWebUserGroupApp A
                  WHERE A.UserGroupID=G.UserGroupID AND A.AppID='INSPECFO')
      AND EXISTS (SELECT 1 FROM dbo.SysWebUserGroupMenu GM
                  WHERE GM.UserGroupID=G.UserGroupID AND GM.MenuID=20024)
      AND EXISTS (SELECT 1 FROM dbo.SysWebUserCompanyLocation CL
                  WHERE CL.UserID=U.UserID AND CL.AppID='INSPEC'
                    AND CL.CompanyID=@C AND CL.LocationID=@L)
    ) THEN 1 ELSE 0 END AS BIT) AS CanAct
FROM dbo.INSPEC_M_ParkingApprovalRole R
WHERE R.CompanyID=@C AND R.LocationID=@L AND R.IsActive=1
ORDER BY R.ApprovalOrder;", _mainConnection))
                {
                    cmd.Parameters.Add("@C", SqlDbType.VarChar, 20).Value = companyID;
                    cmd.Parameters.Add("@L", SqlDbType.VarChar, 20).Value = locationID;
                    cmd.Parameters.Add("@D", SqlDbType.Date).Value = inspectionDate.Date;
                    cmd.Parameters.Add("@U", SqlDbType.VarChar, 50).Value = userID ?? "";
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd)) da.Fill(ds);
                }
                return ds;
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }

        public DataSet ValidateDaily(string companyID, string locationID, DateTime date)
        {
            DataSet ds = new DataSet();
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand("dbo.spINSPEC_ValidateParkingInspection", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add("@CompanyID", SqlDbType.VarChar, 20).Value = companyID;
                    cmd.Parameters.Add("@LocationID", SqlDbType.VarChar, 20).Value = locationID;
                    cmd.Parameters.Add("@InspectionDate", SqlDbType.Date).Value = date.Date;
                    cmd.Parameters.Add("@ConfirmNoVehicles", SqlDbType.Bit).Value = false;
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd)) da.Fill(ds);
                }
                return ds;
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }

        public void ApproveDaily(string companyID, string locationID, DateTime date,
            string approvalCode, string actorUserID, byte[] expectedRowVer, bool confirmNoVehicles)
        {
            if (approvalCode != "CHECKED" && approvalCode != "VERIFIED" && approvalCode != "ACKNOWLEDGED")
                throw new ArgumentException("Kode approval Parking tidak valid.");
            if (expectedRowVer == null || expectedRowVer.Length != 8)
                throw new ArgumentException("RowVer harus 8 byte.");
            if (String.IsNullOrWhiteSpace(actorUserID) || actorUserID.Length > 50)
                throw new UnauthorizedAccessException("UserID WAL tidak valid.");
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                using (SqlCommand cmd = new SqlCommand("dbo.spINSPEC_ApproveParkingInspection", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 120;
                    cmd.Parameters.Add("@CompanyID", SqlDbType.VarChar, 20).Value = companyID;
                    cmd.Parameters.Add("@LocationID", SqlDbType.VarChar, 20).Value = locationID;
                    cmd.Parameters.Add("@InspectionDate", SqlDbType.Date).Value = date.Date;
                    cmd.Parameters.Add("@ApprovalCode", SqlDbType.VarChar, 30).Value = approvalCode;
                    cmd.Parameters.Add("@ActorUserID", SqlDbType.VarChar, 50).Value = actorUserID;
                    cmd.Parameters.Add("@ExpectedRowVer", SqlDbType.Binary, 8).Value = expectedRowVer;
                    cmd.Parameters.Add("@Remarks", SqlDbType.NVarChar, 1000).Value = DBNull.Value;
                    cmd.Parameters.Add("@ConfirmNoVehicles", SqlDbType.Bit).Value = confirmNoVehicles;
                    cmd.ExecuteNonQuery();
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
        }

        // PARKING EMAIL 04D - add INSIDE existing INSPEC.BRC.T_ParkingInspection class.
        // Required usings at file top: System, System.Data, System.Data.SqlClient.
        // Does not change ApproveDaily or existing Save/Get/Photo methods.
        public void QueueCommittedParkingEmail(
            string companyID, string locationID, DateTime inspectionDate,
            string approvalCode, string actorUserID, string baseUrl)
        {
            if (approvalCode != "VERIFIED") return;

            if (String.IsNullOrWhiteSpace(companyID) ||
                String.IsNullOrWhiteSpace(locationID) ||
                String.IsNullOrWhiteSpace(actorUserID))
                throw new ArgumentException("Parking email: scope atau actor kosong.");

            Uri link;
            if (String.IsNullOrWhiteSpace(baseUrl) ||
                !Uri.TryCreate(baseUrl, UriKind.Absolute, out link) ||
                !String.IsNullOrEmpty(link.UserInfo) ||
                !String.IsNullOrEmpty(link.Fragment) ||
                (link.Scheme != Uri.UriSchemeHttps && link.Scheme != Uri.UriSchemeHttp))
                throw new InvalidOperationException("ParkingEmailBaseUrl tidak valid.");

            if (link.Scheme == Uri.UriSchemeHttp)
            {
                bool loopback = String.Equals(link.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                                String.Equals(link.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase);
                bool allowLocal = String.Equals(
                    System.Configuration.ConfigurationManager.AppSettings["ParkingEmailAllowHttpLoopback"],
                    "true", StringComparison.OrdinalIgnoreCase);
                if (!loopback || !allowLocal)
                    throw new InvalidOperationException("HTTP hanya diizinkan untuk localhost TEST.");
            }

            try
            {
                if (_mainConnection.State != ConnectionState.Open)
                    _mainConnection.Open();

                // Explicit guard: THIS patch is local TEST only.
                if (!String.Equals(_mainConnection.Database, "muliatest6", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Parking email patch 04D hanya untuk database TEST muliatest6.");

                long historyID;
                const string findHistory = @"
                    SELECT TOP (1) H.ParkingApprovalHistoryID
                    FROM dbo.INSPEC_T_ParkingApprovalHistory H
                    INNER JOIN dbo.INSPEC_T_H_ParkingInspectionDaily D
                     ON D.ParkingDailyID = H.ParkingDailyID
                     AND D.CompanyID = H.CompanyID
                     AND D.LocationID = H.LocationID
                     AND D.InspectionDate = H.InspectionDate
                    WHERE H.CompanyID = @CompanyID
                     AND H.LocationID = @LocationID
                     AND H.InspectionDate = @InspectionDate
                     AND H.ActionCode = @ActionCode
                     AND H.ActionBy = @ActorUserID
                    ORDER BY H.ActionDate DESC, H.ParkingApprovalHistoryID DESC;";

                using (SqlCommand cmd = new SqlCommand(findHistory, _mainConnection))
                {
                    cmd.Parameters.Add("@CompanyID", SqlDbType.VarChar, 20).Value = companyID;
                    cmd.Parameters.Add("@LocationID", SqlDbType.VarChar, 20).Value = locationID;
                    cmd.Parameters.Add("@InspectionDate", SqlDbType.Date).Value = inspectionDate.Date;
                    cmd.Parameters.Add("@ActionCode", SqlDbType.VarChar, 30).Value = approvalCode;
                    cmd.Parameters.Add("@ActorUserID", SqlDbType.VarChar, 50).Value = actorUserID;
                    object value = cmd.ExecuteScalar();
                    if (value == null || value == DBNull.Value)
                        throw new InvalidOperationException("History approval Parking yang committed tidak ditemukan.");
                    historyID = Convert.ToInt64(value);
                }

                using (SqlCommand cmd = new SqlCommand("dbo.spINSPEC_QueueParkingEmail", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add("@CompanyID", SqlDbType.VarChar, 20).Value = companyID;
                    cmd.Parameters.Add("@LocationID", SqlDbType.VarChar, 20).Value = locationID;
                    cmd.Parameters.Add("@ParkingApprovalHistoryID", SqlDbType.BigInt).Value = historyID;
                    cmd.Parameters.Add("@BaseUrl", SqlDbType.NVarChar, 500).Value = baseUrl;
                    cmd.ExecuteNonQuery();
                }
            }
            finally
            {
                if (_mainConnection.State != ConnectionState.Closed)
                    _mainConnection.Close();
            }
        }



    }
}
