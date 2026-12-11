using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using System.Web.Services;
using System.Data.SqlClient;
using System.Data;
using System.Text;
//using System.Web.Script.Serialization; 
using System.Text.RegularExpressions;
using INSPEC.Json;
using WAL;
using UTL1;

namespace INSPEC.Secure
{
    public partial class meterreading : System.Web.UI.Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            string type = Convert.ToString(Request.QueryString["type"]).Trim().ToUpperInvariant();
            string menuID = type == "ELC" ? "20041" : type == "WTR" ? "20042" : type == "GAS" ? "20043" : "";
            if (menuID == "")
                throw new HttpException(400, "Invalid Meter Reading type.");
            GFC.RequireMenuEmployee(menuID);
        }
        [WebMethod]
        public static Dictionary<string, object> uploadMeter(object meterList, string companyId, string locationId, string userId)
        {
            userId = GFC.RequireAnyMenuEmployee("20041", "20042", "20043");
            GFC.RequireCompanyLocation(userId, companyId, locationId);
            var result = new Dictionary<string, object>();
            var failed = new List<Dictionary<object, object>>();
            var items = new List<object>();
            //result["Success"] = false;
            result["Message"] = "";
            //result["Items"] = items;

            try
            {
                // WebMethod object parameters are already deserialized by ASP.NET.
                // Normalize through the .NET 4.5 built-in serializer so this page does
                // not depend on the unavailable INSPEC.Json / Newtonsoft JArray types.
                var serializer = new JavaScriptSerializer();
                object parsedMeters = serializer.DeserializeObject(serializer.Serialize(meterList));
                var meterRows = parsedMeters as IEnumerable;
                if (meterRows == null || parsedMeters is string)
                    throw new HttpException(400, "Invalid meter upload data.");

                DataTable dtMeter = new DataTable();
                var rowDictionaries = new List<IDictionary>();
                foreach (object rowObject in meterRows)
                {
                    IDictionary rowDictionary = rowObject as IDictionary;
                    if (rowDictionary == null)
                        throw new HttpException(400, "Invalid meter upload row.");

                    rowDictionaries.Add(rowDictionary);
                    foreach (object keyObject in rowDictionary.Keys)
                    {
                        string columnName = Convert.ToString(keyObject);
                        if (!dtMeter.Columns.Contains(columnName))
                            dtMeter.Columns.Add(columnName, typeof(object));
                    }
                }

                foreach (IDictionary rowDictionary in rowDictionaries)
                {
                    DataRow dataRow = dtMeter.NewRow();
                    foreach (object keyObject in rowDictionary.Keys)
                    {
                        string columnName = Convert.ToString(keyObject);
                        if (dtMeter.Columns.Contains(columnName))
                            dataRow[columnName] = rowDictionary[keyObject] ?? DBNull.Value;
                    }
                    dtMeter.Rows.Add(dataRow);
                }
                if (!dtMeter.Columns.Contains("Type"))
                    throw new HttpException(400, "Meter type is required for authorization.");
                if (dtMeter.Columns.Contains("Type"))
                {
                    foreach (DataRow meter in dtMeter.Rows)
                    {
                        string type = Convert.ToString(meter["Type"]).Trim().ToUpperInvariant();
                        string menuID = type == "ELC" ? "20041" : (type == "WTR" || type == "AIR") ? "20042" : type == "GAS" ? "20043" : "";
                        if (menuID == "" || !GFC.HasMenu(userId, menuID))
                            throw new HttpException(403, "Meter type is not authorized.");
                    }
                }

                using (var br=new BRC.PIP_T_H_Billing())
                {
                    br.UpdateUser = userId;
                    br.CompanyID = companyId;
                    br.LocationID = locationId;
                    DataSet ds = br.SyncConsumption(dtMeter);
                    // DataTable dtFailed = br.SyncConsumption(dtMeter);
                    DataTable dtFailed = ds.Tables[1];
                    foreach (DataRow row in dtFailed.Rows)
                    {
                        var dict = new Dictionary<object, object>();
                        dict["MeterNo"] = row["MeterNo"];
                        dict["Type"] = row["Type"];
                        dict["ErrorMessage"] = row["ErrMsg"];
                        failed.Add(dict);
                    }
                    DataTable dtSuccess = ds.Tables[0];
                    //foreach (DataRow row in dtSuccess.Rows)
                    //{
                    //    items.Add(row["MeterNo"]);
                    //}
                }

                result["Success"] = true;
                //result["successIds"] = items;
                result["FailedItems"] = failed;
            }
            catch (Exception ex)
            {
                result["Success"] = false;
                result["Message"] = ex.Message;
            }

            return result;
        }
        [WebMethod]
        public static object getMeter(string companyId, string locationId, string lastSync, string lastPeriod, bool isELC, bool isWTR, bool isGAS)
        {            string employeeID = GFC.RequireAnyMenuEmployee("20041", "20042", "20043");
            GFC.RequireCompanyLocation(employeeID, companyId, locationId);
            isELC = GFC.HasMenu(employeeID, "20041");
            isWTR = GFC.HasMenu(employeeID, "20042");
            isGAS = GFC.HasMenu(employeeID, "20043");
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQueryP("sp_UTL_UploadConsumption1",
                    new SqlParameter[] 
                    {
                        new SqlParameter("@companyid", companyId),
                        new SqlParameter("@locationid", locationId),
                        new SqlParameter("@LastSync", lastSync),
                        new SqlParameter("@typeELC", (isELC ? "1" : "0")),
                        new SqlParameter("@typeWTR", (isWTR ? "1" : "0")),
                        new SqlParameter("@typeGAS", (isGAS ? "1" : "0")),
                        new SqlParameter("@period", lastPeriod)
                    }, true);
                string _activePeriod = "";
                if (dt.Rows.Count > 0)
                    _activePeriod = Convert.ToDateTime(dt.Rows[0]["ActivePeriod"]).ToString("yyyy-MM-dd");

                var dict = new Dictionary<object, object>();
                var inserted = new List<Dictionary<object, object>>();
                var updated = new List<Dictionary<object, object>>();
                var deleted = new List<Dictionary<object, object>>();

                foreach (DataRow row in dt.Rows)
                {
                    var dict1 = new Dictionary<object, object>();
                    dict1["CompanyID"] = row["CompanyID"];
                    dict1["LocationID"] = row["LocationID"];
                    dict1["Type"] = row["IDGrup"];
                    dict1["Period"] = row["ActivePeriod"];
                    dict1["MeterNo"] = row["MeterNo1"];
                    dict1["RateGroup"] = row["Golongan"];
                    dict1["TenantID"] = row["TenantID"];
                    dict1["TenantName"] = row["TenantName"];
                    dict1["SuiteNo"] = row["SuiteNo"];
                    dict1["MeterFactor"] = row["MeterFactor"];
                    dict1["Beginning1"] = row["Awal1"];
                    dict1["Beginning2"] = row["Awal2"];
                    dict1["Ending1"] = row["Akhir1"];
                    dict1["Ending2"] = row["Akhir2"];
                    dict1["Usage1"] = 0;
                    dict1["Usage2"] = 0;
                    dict1["Flag"] = row["flag"];
                    dict1["LastUpdate"] = row["LastUpdate"];
                    // NEW, UPDATED, DELETED, SYNCED, REOPENED
                    if (row["Status"].ToString() != "SYNCED" && row["Status"].ToString() != "REOPENED")
                        dict1["Status"] = "NEW";
                    else
                        dict1["Status"] = row["Status"].ToString();
                    dict1["Wattage"] = row["Wattage"];
                    dict1["PipeSize"] = row["PipeSize"];
                    dict1["Remark"] = "";
                    dict1["Blob"] = "";
                    dict1["FileName"] = "";
                    dict1["Terminated"] = (row["Status"].ToString() == "DELETED");
                    dict1["SyncDate"] = GF.DBSDatetime().ToString(GF.FormatDateTime4);
                    dict1["SyncAction"] = row["Status"];
                    dict1["SyncErrorCode"] = "";
                    dict1["SyncErrorMessage"] = "";
                    if (row["Status"].ToString() == "NEW" || row["Status"].ToString() == "SYNCED")
                        inserted.Add(dict1);
                    else if (row["Status"].ToString() == "UPDATED" || row["Status"].ToString() == "REOPENED")
                        updated.Add(dict1);
                    else
                        deleted.Add(dict1);
                }
                dict["Insert"] = inserted;
                dict["Update"] = updated;
                dict["Delete"] = deleted;
                dict["ActivePeriod"] = _activePeriod;
                dict["ServerTime"] = GF.DBSDatetime().ToString(GF.FormatDateTime4);
                if (dt.Rows.Count > 0)
                    dict["FullDownload"] = Convert.ToBoolean(dt.Rows[0]["FullDownload"]);
                else
                    dict["FullDownload"] = "";

                return dict;

            }
        }

        [WebMethod]
        public static object getMeterSyncState(string companyId, string locationId)
        {
            string employeeID = GFC.RequireAnyMenuEmployee("20041", "20042", "20043");
            GFC.RequireCompanyLocation(employeeID, companyId, locationId);

            bool isELC = GFC.HasMenu(employeeID, "20041");
            bool isWTR = GFC.HasMenu(employeeID, "20042");
            bool isGAS = GFC.HasMenu(employeeID, "20043");

            using (var br = new WAL.BR.CF())
            {
                DataTable dtPeriod = br.EQueryP(
                    "SELECT ActivePeriod FROM M_Active_Period WHERE AutoNum=@AutoNum",
                    new SqlParameter[]
                    {
                        new SqlParameter("@AutoNum", "UTL" + companyId + locationId)
                    },
                    false);

                if (dtPeriod.Rows.Count == 0 || dtPeriod.Rows[0]["ActivePeriod"] == DBNull.Value)
                    throw new InvalidOperationException("Active Period UTL belum tersedia untuk company/location ini.");

                DateTime activePeriod = Convert.ToDateTime(dtPeriod.Rows[0]["ActivePeriod"]);

                List<string> consumptionQueries = new List<string>();
                List<string> terminatedQueries = new List<string>();

                if (isELC)
                {
                    consumptionQueries.Add(
                        "SELECT 'ELC' AS [Type], MeterNo FROM dbo.UTL_T_ELC_Consumption " +
                        "WHERE CompanyID=@CompanyID AND LocationID=@LocationID AND [Period]=@Period");
                    terminatedQueries.Add(
                        "SELECT 'ELC' AS [Type], a.MeterNo FROM dbo.UTL_M_ELC_Meter a " +
                        "WHERE a.CompanyID=@CompanyID AND a.LocationID=@LocationID AND a.Terminated='Y' " +
                        "AND NOT EXISTS (SELECT 1 FROM dbo.UTL_M_ELC_Meter x " +
                        "WHERE x.CompanyID=a.CompanyID AND x.LocationID=a.LocationID " +
                        "AND x.MeterNo=a.MeterNo AND x.Terminated='N')");
                }
                if (isWTR)
                {
                    consumptionQueries.Add(
                        "SELECT 'AIR' AS [Type], MeterNo FROM dbo.UTL_T_WTR_Consumption " +
                        "WHERE CompanyID=@CompanyID AND LocationID=@LocationID AND [Period]=@Period");
                    terminatedQueries.Add(
                        "SELECT 'AIR' AS [Type], a.MeterNo FROM dbo.UTL_M_WTR_Meter a " +
                        "WHERE a.CompanyID=@CompanyID AND a.LocationID=@LocationID AND a.Terminated='Y' " +
                        "AND NOT EXISTS (SELECT 1 FROM dbo.UTL_M_WTR_Meter x " +
                        "WHERE x.CompanyID=a.CompanyID AND x.LocationID=a.LocationID " +
                        "AND x.MeterNo=a.MeterNo AND x.Terminated='N')");
                }
                if (isGAS)
                {
                    consumptionQueries.Add(
                        "SELECT 'GAS' AS [Type], MeterNo FROM dbo.UTL_T_GAS_Consumption " +
                        "WHERE CompanyID=@CompanyID AND LocationID=@LocationID AND [Period]=@Period");
                    terminatedQueries.Add(
                        "SELECT 'GAS' AS [Type], a.MeterNo FROM dbo.UTL_M_GAS_Meter a " +
                        "WHERE a.CompanyID=@CompanyID AND a.LocationID=@LocationID AND a.Terminated='Y' " +
                        "AND NOT EXISTS (SELECT 1 FROM dbo.UTL_M_GAS_Meter x " +
                        "WHERE x.CompanyID=a.CompanyID AND x.LocationID=a.LocationID " +
                        "AND x.MeterNo=a.MeterNo AND x.Terminated='N')");
                }

                SqlParameter[] stateParams = new SqlParameter[]
                {
                    new SqlParameter("@CompanyID", companyId),
                    new SqlParameter("@LocationID", locationId),
                    new SqlParameter("@Period", activePeriod)
                };

                DataTable dtSynced = br.EQueryP(
                    String.Join(" UNION ALL ", consumptionQueries.ToArray()),
                    stateParams,
                    false);

                DataTable dtTerminated = br.EQueryP(
                    String.Join(" UNION ALL ", terminatedQueries.ToArray()),
                    new SqlParameter[]
                    {
                        new SqlParameter("@CompanyID", companyId),
                        new SqlParameter("@LocationID", locationId)
                    },
                    false);

                List<Dictionary<string, string>> syncedMeters = new List<Dictionary<string, string>>();
                foreach (DataRow row in dtSynced.Rows)
                {
                    syncedMeters.Add(new Dictionary<string, string>
                    {
                        { "Type", Convert.ToString(row["Type"]) },
                        { "MeterNo", Convert.ToString(row["MeterNo"]) }
                    });
                }

                List<Dictionary<string, string>> terminatedMeters = new List<Dictionary<string, string>>();
                foreach (DataRow row in dtTerminated.Rows)
                {
                    terminatedMeters.Add(new Dictionary<string, string>
                    {
                        { "Type", Convert.ToString(row["Type"]) },
                        { "MeterNo", Convert.ToString(row["MeterNo"]) }
                    });
                }

                return new Dictionary<string, object>
                {
                    { "ActivePeriod", activePeriod.ToString("yyyy-MM-dd") },
                    { "ServerSyncedMeters", syncedMeters },
                    { "TerminatedMeters", terminatedMeters }
                };
            }
        }
    }
}