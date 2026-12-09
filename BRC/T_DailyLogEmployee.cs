using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Net;

namespace INSPEC.BRC
{
    public class T_DailyLogEmployee : WAL.BR.BRInteractionBase
    {
        #region Main Functions
        public bool InsertUpdateData(bool editing, string EmployeeID, string LoginUser,
    DateTime StartDateTime, DateTime EndDateTime, string Actvity, string typecode,
    int DetailId, DateTime OriginalStart, DateTime OriginalEnd,
    string OriginalActivity, string OriginalLogType, DateTime PeriodDate,
    string StatusText, string OriginalStatus, string CompanyID,
    string LocationID, string ProfitCenterNo, string SectionID, DateTime allowedFrom, DateTime calendarDate, string policyStamp)
        {
            return InsertUpdateData(editing, EmployeeID, LoginUser, StartDateTime, EndDateTime, Actvity, typecode,
                DetailId, OriginalStart, OriginalEnd, OriginalActivity, OriginalLogType, PeriodDate, StatusText, OriginalStatus,
                CompanyID, LocationID, ProfitCenterNo, SectionID, allowedFrom, calendarDate, policyStamp, false, null);
        }
        public bool InsertUpdateData(bool editing, string EmployeeID, string LoginUser,
            DateTime StartDateTime, DateTime EndDateTime, string Actvity, string typecode,
            int DetailId, DateTime OriginalStart, DateTime OriginalEnd,
            string OriginalActivity, string OriginalLogType, DateTime PeriodDate,
            string StatusText, string OriginalStatus, string CompanyID,
            string LocationID, string ProfitCenterNo, string SectionID, DateTime allowedFrom, DateTime calendarDate, string policyStamp,
            bool ignoreLocation, string memberLocationID)
        {
            bool transactionStarted = false;

            try
            {
                if (String.IsNullOrWhiteSpace(LoginUser) || LoginUser.Length > 10)
                    throw new InvalidOperationException("EmployeeID login tidak valid.");
                if (String.IsNullOrEmpty(policyStamp))
                    throw new InvalidOperationException("Konfigurasi Daily Log belum tersedia.");

                if (!editing && (String.IsNullOrWhiteSpace(SectionID) || SectionID.Length > 10))
                    throw new InvalidOperationException("SectionID karyawan tidak valid.");

                _mainConnection.Open();
                Begintrans();
                transactionStarted = true;

                using (var ocf = new WAL.BR.CF())
                {
                    var parameters = new List<SqlParameter>
            {
                new SqlParameter("@EmployeeID", EmployeeID),
                new SqlParameter("@LoginUser", LoginUser),
                new SqlParameter("@CompanyID", CompanyID),
                new SqlParameter("@LocationID", LocationID),
                new SqlParameter("@ProfitCenterNo", SqlDbType.VarChar, 20) { Value = ProfitCenterNo },
                new SqlParameter("@StartDateTime", StartDateTime),
                new SqlParameter("@EndDateTime", EndDateTime),
                new SqlParameter("@Activity", Actvity),
                new SqlParameter("@LogType", typecode),
                new SqlParameter("@Status", (object)StatusText ?? DBNull.Value),
                new SqlParameter("@AllowedFrom", SqlDbType.Date) { Value = allowedFrom.Date },
                new SqlParameter("@CalendarDate", SqlDbType.Date) { Value = calendarDate.Date },
                new SqlParameter("@ExpectedPolicyStamp", SqlDbType.NVarChar, -1) { Value = policyStamp },
                    new SqlParameter("@IgnoreLocation", SqlDbType.Bit) { Value = ignoreLocation },
                    new SqlParameter("@MemberLocationID", SqlDbType.VarChar, 3) { Value = (object)memberLocationID ?? DBNull.Value }
            };

                    string procedureName;
                    if (editing)
                    {
                        procedureName = "sp_Inspec_DailyLog_Update";
                        parameters.AddRange(new SqlParameter[]
                {
                    new SqlParameter("@DetailId", DetailId),
                    new SqlParameter("@OriginalStart", OriginalStart),
                    new SqlParameter("@OriginalEnd", OriginalEnd),
                    new SqlParameter("@OriginalActivity", OriginalActivity),
                    new SqlParameter("@OriginalLogType", OriginalLogType),
                    new SqlParameter("@OriginalStatus", (object)OriginalStatus ?? DBNull.Value)
                });
                    }
                    else
                    {
                        procedureName = "sp_Inspec_DailyLog_Insert";
                        parameters.Add(new SqlParameter("@PeriodDate", PeriodDate));
                        parameters.Add(new SqlParameter("@SectionID", SqlDbType.VarChar, 10)
                        {
                            Value = SectionID
                        });

                        SqlParameter outputId = new SqlParameter("@NewDetailId", SqlDbType.Int);
                        outputId.Direction = ParameterDirection.Output;
                        parameters.Add(outputId);
                    }

                    ocf.EQueryP(procedureName, parameters.ToArray(), true,
                        ref _mainConnection, ref _transaction);
                }

                CommitTrans();
                return true;
            }
            catch
            {
                if (transactionStarted)
                {
                    try
                    {
                        RollBackTrans();
                    }
                    catch (Exception rollbackEx)
                    {
                        System.Diagnostics.Trace.TraceError(
                            "Rollback DailyLog gagal: " + rollbackEx);
                    }
                }
                throw;
            }
            finally
            {
                Dispose();
            }
        }

        public bool DeleteData(int DetailId, string EmployeeID, string LoginUser,
            string CompanyID, string LocationID, string ProfitCenterNo,
            DateTime OriginalStart, DateTime OriginalEnd, string OriginalActivity,
            string OriginalStatus, string OriginalLogType,
            DateTime allowedFrom, DateTime calendarDate, string policyStamp)
        {
            return DeleteData(DetailId, EmployeeID, LoginUser, CompanyID, LocationID, ProfitCenterNo,
                OriginalStart, OriginalEnd, OriginalActivity, OriginalStatus, OriginalLogType,
                allowedFrom, calendarDate, policyStamp, false, null);
        }
        public bool DeleteData(int DetailId, string EmployeeID, string LoginUser,
            string CompanyID, string LocationID, string ProfitCenterNo,
            DateTime OriginalStart, DateTime OriginalEnd, string OriginalActivity,
            string OriginalStatus, string OriginalLogType,
            DateTime allowedFrom, DateTime calendarDate, string policyStamp,
            bool ignoreLocation, string memberLocationID)
        {
            bool transactionStarted = false;

            try
            {
                if (String.IsNullOrWhiteSpace(LoginUser) || LoginUser.Length > 10)
                    throw new InvalidOperationException("EmployeeID login tidak valid.");
                if (String.IsNullOrEmpty(policyStamp))
                    throw new InvalidOperationException("Konfigurasi Daily Log belum tersedia.");

                _mainConnection.Open();
                Begintrans();
                transactionStarted = true;

                using (var ocf = new WAL.BR.CF())
                {
                    ocf.EQueryP("sp_Inspec_DailyLog_Delete",
                        new SqlParameter[]
                {
                    new SqlParameter("@DetailId", DetailId),
                    new SqlParameter("@EmployeeID", EmployeeID),
                    new SqlParameter("@LoginUser", LoginUser),
                    new SqlParameter("@CompanyID", SqlDbType.VarChar, 10) { Value = CompanyID },
                    new SqlParameter("@LocationID", SqlDbType.VarChar, 3) { Value = LocationID },
                    new SqlParameter("@ProfitCenterNo", SqlDbType.VarChar, 20) { Value = ProfitCenterNo },
                    new SqlParameter("@OriginalStart", OriginalStart),
                    new SqlParameter("@OriginalEnd", OriginalEnd),
                    new SqlParameter("@OriginalActivity", OriginalActivity),
                    new SqlParameter("@OriginalStatus", (object)OriginalStatus ?? DBNull.Value),
                    new SqlParameter("@OriginalLogType", OriginalLogType),
                    new SqlParameter("@AllowedFrom", SqlDbType.Date) { Value = allowedFrom.Date },
                    new SqlParameter("@CalendarDate", SqlDbType.Date) { Value = calendarDate.Date },
                    new SqlParameter("@ExpectedPolicyStamp", SqlDbType.NVarChar, -1) { Value = policyStamp },
                    new SqlParameter("@IgnoreLocation", SqlDbType.Bit) { Value = ignoreLocation },
                    new SqlParameter("@MemberLocationID", SqlDbType.VarChar, 3) { Value = (object)memberLocationID ?? DBNull.Value }
                }, true, ref _mainConnection, ref _transaction);
                }

                CommitTrans();
                return true;
            }
            catch
            {
                if (transactionStarted)
                {
                    try
                    {
                        RollBackTrans();
                    }
                    catch (Exception rollbackEx)
                    {
                        System.Diagnostics.Trace.TraceError(
                            "Rollback DailyLog gagal: " + rollbackEx);
                    }
                }
                throw;
            }
            finally
            {
                Dispose();
            }
        }


        // Add ResolveConfig INSIDE existing BRC.T_DailyLogEmployee class.
        // Uses the same WAL.BR.CF.EQueryP transaction overload as existing CRUD.
        public DataTable ResolveConfig(string employeeId, string companyId, string locationId, string profitCenterNo, string sectionId = null)
        {
            return ResolveConfig(employeeId, companyId, locationId, profitCenterNo, sectionId, false);
        }

        // Read-only page initialization may receive an empty result for unavailable data.
        // Existing callers retain the strict five-argument contract.
        public DataTable ResolveConfig(string employeeId, string companyId, string locationId, string profitCenterNo, string sectionId, bool allowUnavailable)
        {
            return ResolveConfig(employeeId, companyId, locationId, profitCenterNo, sectionId, allowUnavailable, false);
        }
        public DataTable ResolveConfig(string employeeId, string companyId, string locationId, string profitCenterNo, string sectionId, bool allowUnavailable, bool ignoreLocation)
        {
            employeeId = (employeeId ?? "").Trim();
            companyId = (companyId ?? "").Trim();
            locationId = (locationId ?? "").Trim();
            profitCenterNo = (profitCenterNo ?? "").Trim();
            sectionId = String.IsNullOrWhiteSpace(sectionId) ? null : sectionId.Trim();
            if (String.IsNullOrWhiteSpace(employeeId) || employeeId.Length > 10)
                throw new InvalidOperationException("EmployeeID login tidak valid.");

            if (sectionId != null && (sectionId.Length > 50 || String.Equals(sectionId, "ALL", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("ResolveConfig memerlukan SectionID aktual; ALL harus diproses per Section di halaman transaksi.");

            if (companyId.Length == 0 || companyId.Length > 10 ||
                locationId.Length == 0 || locationId.Length > 3 ||
                profitCenterNo.Length == 0 || profitCenterNo.Length > 20)
            {
                // Never execute SQL with missing/invalid organization parameters.
                if (allowUnavailable) return new DataTable();
                throw new InvalidOperationException("Company, Location atau Profit Center login tidak valid.");
            }

            bool transactionStarted = false;
            try
            {
                _mainConnection.Open();
                Begintrans();
                transactionStarted = true;
                DataTable rows;
                using (var ocf = new WAL.BR.CF())
                {
                    rows = ocf.EQueryP("sp_Inspec_DailyLog_ResolveConfig",
                        new SqlParameter[] {
                    new SqlParameter("@EmployeeID", SqlDbType.VarChar, 50) { Value = employeeId },
                    new SqlParameter("@CompanyID", SqlDbType.VarChar, 10) { Value = companyId },
                    new SqlParameter("@LocationID", SqlDbType.VarChar, 3) { Value = locationId },
                    new SqlParameter("@ProfitCenterNo", SqlDbType.VarChar, 20) { Value = profitCenterNo },
                    new SqlParameter("@SectionID", SqlDbType.VarChar, 50) { Value = (object)sectionId ?? DBNull.Value },
                    new SqlParameter("@ReturnRows", SqlDbType.Bit) { Value = true },
                    new SqlParameter("@AllowUnavailable", SqlDbType.Bit) { Value = allowUnavailable },
                    new SqlParameter("@IgnoreLocation", SqlDbType.Bit) { Value = ignoreLocation }
                }, true, ref _mainConnection, ref _transaction);
                }
                // Read-only missing-config status from SQL; never treat it as a policy.
                if (allowUnavailable && rows != null && rows.Columns.Count == 1 &&
                    rows.Columns.Contains("ConfigurationUnavailable") && rows.Rows.Count == 1 &&
                    rows.Rows[0]["ConfigurationUnavailable"] is bool &&
                    (bool)rows.Rows[0]["ConfigurationUnavailable"])
                    rows = new DataTable();
                // An explicit empty table is an unavailable read result. A null result
                // is not a confirmed empty table under the WAL contract.
                if (rows == null || (!allowUnavailable && rows.Rows.Count == 0))
                    throw new InvalidOperationException("ResolveConfig tidak mengembalikan data untuk " + companyId + "/" + locationId + "/" + profitCenterNo + "/" + (sectionId ?? "login") + ". Periksa hasil EXEC stored procedure di database ERP.");
                CommitTrans();
                transactionStarted = false;
                return rows;
            }
            catch (Exception error)
            {
                System.Diagnostics.Trace.TraceError("ResolveConfig (Section=" + (sectionId ?? "login") + "): " + error.ToString());
                bool rollbackOk = true;
                if (transactionStarted)
                {
                    try { RollBackTrans(); }
                    catch (Exception ex)
                    {
                        rollbackOk = false;
                        System.Diagnostics.Trace.TraceError("Rollback konfigurasi: " + ex);
                    }
                }
                // Only known missing-data messages from the existing resolver are recoverable.
                // Do not suppress permission failures, invalid rules, SQL failures or rollback failures.
                if (allowUnavailable && rollbackOk && IsResolveDataUnavailable(error))
                    return new DataTable();
                throw;
            }
            finally { Dispose(); }
        }

        private static bool IsResolveDataUnavailable(Exception error)
        {
            for (Exception current = error; current != null; current = current.InnerException)
            {
                SqlException sql = current as SqlException;
                if (sql == null) continue;
                if (sql.Errors.Count == 0) return false;
                foreach (SqlError item in sql.Errors)
                {
                    string message = item.Message ?? String.Empty;
                    if (item.Number != 50000 ||
                        !(message.StartsWith("Konfigurasi Daily Log aktif tidak ditemukan (", StringComparison.Ordinal) ||
                          message.StartsWith("Organisasi aktif login tidak ditemukan atau tidak unik pada Company=", StringComparison.Ordinal)))
                        return false;
                }
                return true;
            }
            return false;
        }

        // Add both methods and private helper inside existing BRC.T_DailyLogEmployee.
        // Required imports: System, System.Data, System.Data.SqlClient.
        private DataTable RunDailyLogConfig(string procedure, SqlParameter[] parameters)
        {
            bool started = false;
            try
            {
                _mainConnection.Open(); Begintrans(); started = true;
                DataTable rows;
                using (var cf = new WAL.BR.CF()) rows = cf.EQueryP(procedure, parameters, true, ref _mainConnection, ref _transaction);
                if (rows == null) throw new InvalidOperationException("Hasil konfigurasi tidak tersedia.");
                if ((procedure == "sp_Inspec_DailyLog_ConfigSave" || procedure == "sp_Inspec_DailyLog_ConfigDelete") && (rows.Rows.Count != 1 || Convert.ToInt32(rows.Rows[0]["ID"]) <= 0))
                    throw new InvalidOperationException("Hasil penyimpanan tidak dapat dikonfirmasi.");
                CommitTrans(); started = false; return rows;
            }
            catch
            {
                if (started) try { RollBackTrans(); }
                    catch (Exception ex) { System.Diagnostics.Trace.TraceError("Rollback DailyLogConfig: " + ex); }
                throw;
            }
            finally { Dispose(); }
        }
        public DataTable DailyLogConfigRead(string employeeId, string mode, int id, string company, string location, string pc = null, string section = null)
        {
            return RunDailyLogConfig("sp_Inspec_DailyLog_ConfigRead", new SqlParameter[] {
        new SqlParameter("@EmployeeID",SqlDbType.VarChar,50){Value=employeeId},
        new SqlParameter("@Mode",SqlDbType.VarChar,10){Value=mode},
        new SqlParameter("@ID",SqlDbType.Int){Value=id},
        new SqlParameter("@CompanyID",SqlDbType.VarChar,10){Value=(object)company??DBNull.Value},
        new SqlParameter("@LocationID",SqlDbType.VarChar,3){Value=(object)location??DBNull.Value},
        new SqlParameter("@ProfitCenterNo",SqlDbType.VarChar,20){Value=(object)pc??DBNull.Value},
        new SqlParameter("@SectionID",SqlDbType.VarChar,50){Value=(object)section??DBNull.Value}
    });
        }
        public void DailyLogConfigSave(string employeeId, int id, DateTime? expectedDate, string company, string location, string pc, string section,
            bool weekend, bool holiday, bool mass, TimeSpan? cutoff, int duration, bool status, bool overlap, bool active, DataTable logs)
        {
            DataTable rows = RunDailyLogConfig("sp_Inspec_DailyLog_ConfigSave", new SqlParameter[] {
        new SqlParameter("@EmployeeID",SqlDbType.VarChar,50){Value=employeeId},
        new SqlParameter("@ID",SqlDbType.Int){Value=id},
        new SqlParameter("@ExpectedUpdateDate",SqlDbType.DateTime){Value=(object)expectedDate??DBNull.Value},
        new SqlParameter("@CompanyID",SqlDbType.VarChar,10){Value=(object)company??DBNull.Value},
        new SqlParameter("@LocationID",SqlDbType.VarChar,3){Value=(object)location??DBNull.Value},
        new SqlParameter("@ProfitCenterNo",SqlDbType.VarChar,20){Value=(object)pc??DBNull.Value},
        new SqlParameter("@SectionID",SqlDbType.VarChar,50){Value=(object)section??DBNull.Value},
        new SqlParameter("@Weekend",SqlDbType.Bit){Value=weekend},
        new SqlParameter("@Holiday",SqlDbType.Bit){Value=holiday},
        new SqlParameter("@MassLeave",SqlDbType.Bit){Value=mass},
        new SqlParameter("@Cutoff",SqlDbType.Time){Scale=0,Value=(object)cutoff??DBNull.Value},
        new SqlParameter("@Duration",SqlDbType.Int){Value=duration},
        new SqlParameter("@StatusRequired",SqlDbType.Bit){Value=status},
        new SqlParameter("@Overlap",SqlDbType.Bit){Value=overlap},
        new SqlParameter("@Active",SqlDbType.Bit){Value=active},
        new SqlParameter("@Logs",SqlDbType.Structured){TypeName="dbo.DailyLogSelectedType",Value=logs}
    });
            if (rows.Rows.Count != 1 || Convert.ToInt32(rows.Rows[0]["ID"]) <= 0)
                throw new InvalidOperationException("Hasil penyimpanan belum dapat dikonfirmasi. Muat ulang daftar.");
        }

        public void DailyLogConfigDelete(string employeeId, int id, DateTime expectedDate)
        {
            RunDailyLogConfig("sp_Inspec_DailyLog_ConfigDelete", new SqlParameter[] {
                new SqlParameter("@EmployeeID", SqlDbType.VarChar, 50) { Value = employeeId },
                new SqlParameter("@ID", SqlDbType.Int) { Value = id },
                new SqlParameter("@ExpectedUpdateDate", SqlDbType.DateTime) { Value = expectedDate }
            });
        }

        #endregion
    }
}