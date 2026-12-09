// R2D-01: NEW module-local gateway. C# 5 / .NET Framework 4.5.
// Add to INSPEC BRC project. Pass the EXISTING WAL/INSPEC connection string
// from the caller. Does NOT modify global connection infrastructure.
using System;
using System.Data;
using System.Data.SqlClient;

namespace INSPEC.BRC
{
    public sealed class ParkingShiftGateway
    {
        private readonly string _connectionString;

        public ParkingShiftGateway(string connectionString)
        {
            if (String.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("A valid existing INSPEC connection string is required.", "connectionString");
            _connectionString = connectionString;
        }

        public static string RequireShift(string shiftCode)
        {
            if (shiftCode != "SHIFT1" && shiftCode != "SHIFT2")
                throw new ArgumentException("Parking requires explicit SHIFT1 or SHIFT2.", "shiftCode");
            return shiftCode;
        }

        private static void RequireScope(string companyID, string locationID, DateTime date)
        {
            if (String.IsNullOrWhiteSpace(companyID) || String.IsNullOrWhiteSpace(locationID))
                throw new ArgumentException("Missing company/location context.");
            if (date.Date > DateTime.Today)
                throw new ArgumentException("Future Parking inspection date is not allowed.");
        }

        private static SqlParameter Param(string name, SqlDbType type, int size, object value)
        {
            var p = new SqlParameter(name, type);
            if (size > 0) p.Size = size;
            p.Value = value ?? DBNull.Value;
            return p;
        }

        private static void Scope(SqlCommand cmd, string company, string location, DateTime date)
        {
            cmd.Parameters.Add(Param("@CompanyID", SqlDbType.VarChar, 20, company));
            cmd.Parameters.Add(Param("@LocationID", SqlDbType.VarChar, 20, location));
            cmd.Parameters.Add(Param("@InspectionDate", SqlDbType.Date, 0, date.Date));
        }

        // Resultsets are in this exact order: template, item definitions,
        // maps, slots, shapes. The returned slot records are shift-scoped.
        public DataSet Get(string company, string location, DateTime date, string shift)
        {
            RequireScope(company, location, date);
            RequireShift(shift);
            using (var connection = new SqlConnection(_connectionString))
            using (var cmd = new SqlCommand("dbo.spINSPEC_GetParkingInspection", connection))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.CommandTimeout = 60;
                Scope(cmd, company, location, date);
                cmd.Parameters.Add(Param("@ShiftCode", SqlDbType.VarChar, 10, shift));
                var ds = new DataSet();
                using (var adapter = new SqlDataAdapter(cmd)) adapter.Fill(ds);
                if (ds.Tables.Count != 5)
                    throw new DataException("Parking Get must return five result sets.");
                return ds;
            }
        }

        public DataTable Save(string company, string location, DateTime date,
            string shift, int mapID, int slotID, string plate, string jenis,
            string pintu, string body, string roda, string notes, string actor)
        {
            RequireScope(company, location, date);
            RequireShift(shift);
            if (mapID <= 0 || slotID <= 0 || String.IsNullOrWhiteSpace(actor) || actor.Length > 50)
                throw new ArgumentException("Invalid Parking map/slot/actor.");
            using (var connection = new SqlConnection(_connectionString))
            {
                connection.Open();
                // Initialize the daily header outside the Save stored procedure transaction.
                using (var ensure = new SqlCommand("dbo.spINSPEC_EnsureParkingDailyDraft", connection))
                {
                    ensure.CommandType = CommandType.StoredProcedure;
                    ensure.CommandTimeout = 60;
                    Scope(ensure, company, location, date);
                    ensure.Parameters.Add(Param("@ActorUserID", SqlDbType.VarChar, 50, actor));
                    ensure.ExecuteNonQuery();
                }
                using (var cmd = new SqlCommand("dbo.spINSPEC_SaveParkingInspection", connection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 60;
                    Scope(cmd, company, location, date);
                    cmd.Parameters.Add(Param("@MapID", SqlDbType.Int, 0, mapID));
                    cmd.Parameters.Add(Param("@SlotID", SqlDbType.Int, 0, slotID));
                    cmd.Parameters.Add(Param("@NoPolisi", SqlDbType.NVarChar, 40, plate));
                    cmd.Parameters.Add(Param("@Jenis", SqlDbType.NVarChar, 100, jenis));
                    cmd.Parameters.Add(Param("@Pintu", SqlDbType.NVarChar, 50, pintu));
                    cmd.Parameters.Add(Param("@Body", SqlDbType.NVarChar, 50, body));
                    cmd.Parameters.Add(Param("@Roda", SqlDbType.NVarChar, 50, roda));
                    cmd.Parameters.Add(Param("@Notes", SqlDbType.NVarChar, 2000, notes));
                    cmd.Parameters.Add(Param("@UpdatedBy", SqlDbType.NVarChar, 200, actor));
                    cmd.Parameters.Add(Param("@ShiftCode", SqlDbType.VarChar, 10, shift));
                    var result = new DataTable();
                    using (var adapter = new SqlDataAdapter(cmd)) adapter.Fill(result);
                    return result;
                }
            }
        }

        public DataTable CheckFloor(string company, string location, DateTime date,
            string shift, int mapID, string actor, bool confirmNoVehicles, string remarks)
        {
            RequireScope(company, location, date);
            RequireShift(shift);
            if (mapID <= 0) throw new ArgumentException("MapID is required.");
            return Approve("dbo.spINSPEC_CheckParkingFloor", company, location, date,
                shift, mapID, actor, confirmNoVehicles, remarks, null);
        }

        public DataTable VerifyShift(string company, string location, DateTime date,
            string shift, string actor, string remarks)
        {
            RequireScope(company, location, date);
            RequireShift(shift);
            return Approve("dbo.spINSPEC_VerifyParkingShift", company, location, date,
                shift, null, actor, false, remarks, null);
        }

        public DataTable AcknowledgeDay(string company, string location, DateTime date,
            string actor, byte[] expectedRowVer, string remarks)
        {
            RequireScope(company, location, date);
            if (expectedRowVer == null || expectedRowVer.Length != 8)
                throw new ArgumentException("ExpectedRowVer must be the current 8-byte daily rowversion.");
            return Approve("dbo.spINSPEC_AcknowledgeParkingDay", company, location, date,
                null, null, actor, false, remarks, expectedRowVer);
        }

        private DataTable Approve(string procedure, string company, string location,
            DateTime date, string shift, int? mapID, string actor,
            bool confirmNoVehicles, string remarks, byte[] expectedRowVer)
        {
            if (String.IsNullOrWhiteSpace(actor))
                throw new ArgumentException("Authenticated WAL actor is required.");
            using (var connection = new SqlConnection(_connectionString))
            using (var cmd = new SqlCommand(procedure, connection))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.CommandTimeout = 60;
                Scope(cmd, company, location, date);
                cmd.Parameters.Add(Param("@ActorUserID", SqlDbType.VarChar, 50, actor));
                cmd.Parameters.Add(Param("@Remarks", SqlDbType.NVarChar, 2000, remarks));
                if (shift != null) cmd.Parameters.Add(Param("@ShiftCode", SqlDbType.VarChar, 10, shift));
                if (mapID.HasValue) cmd.Parameters.Add(Param("@MapID", SqlDbType.Int, 0, mapID.Value));
                if (mapID.HasValue) cmd.Parameters.Add(Param("@ConfirmNoVehicles", SqlDbType.Bit, 0, confirmNoVehicles));
                if (expectedRowVer != null) cmd.Parameters.Add(Param("@ExpectedRowVer", SqlDbType.Binary, 8, expectedRowVer));
                var result = new DataTable();
                using (var adapter = new SqlDataAdapter(cmd)) adapter.Fill(result);
                return result;
            }
        }
    }
}
