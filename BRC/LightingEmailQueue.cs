// INSPEC LIGHTING-07C - .NET Framework 4.5 / C# 5
using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using WAL;

namespace INSPEC.BRC
{
    public class LightingEmailQueue : WAL.BR.BRInteractionBase
    {
        public void Queue(string company, string location, long inspectionId, string eventCode)
        {
            if (eventCode != "CHECKED" && eventCode != "VERIFIED" &&
                eventCode != "ACKNOWLEDGED_1")
                throw new ArgumentException("Unsupported lighting notification event.", "eventCode");

            string url = ConfigurationManager.AppSettings["INSPECLightingBaseUrl"];
            if (String.IsNullOrWhiteSpace(url))
                throw new InvalidOperationException("INSPECLightingBaseUrl is missing.");
            try
            {
                _mainConnection.Open();
                using (var cmd = new SqlCommand("dbo.spINSPEC_QueueLightingEmail", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add("@CompanyID", SqlDbType.VarChar, 20).Value = company;
                    cmd.Parameters.Add("@LocationID", SqlDbType.VarChar, 20).Value = location;
                    cmd.Parameters.Add("@InspectionID", SqlDbType.BigInt).Value = inspectionId;
                    cmd.Parameters.Add("@EventCode", SqlDbType.VarChar, 30).Value = eventCode;
                    cmd.Parameters.Add("@BaseUrl", SqlDbType.NVarChar, 500).Value = url;
                    cmd.ExecuteNonQuery();
                }
            }
            finally { Dispose(); }
        }

        // Historical method name retained for compatibility with existing dispatchers.
        // The atomic claim SP prevents multiple workers claiming the same email.
        public bool SendOneChecked(long emailId)
        {
            DataTable claim = new DataTable();
            try
            {
                _mainConnection.Open();
                using (var cmd = new SqlCommand("dbo.spINSPEC_ClaimLightingEmail", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add("@EmailID", SqlDbType.BigInt).Value = emailId;
                    using (var da = new SqlDataAdapter(cmd)) da.Fill(claim);
                }
                if (claim.Rows.Count == 0) return false;

                DataRow row = claim.Rows[0];

                string eventCode =
                    Convert.ToString(row["EventCode"]).Trim();

                if (eventCode != "CHECKED" &&
                    eventCode != "VERIFIED" &&
                    eventCode != "ACKNOWLEDGED_1")
                {
                    Complete(
                        emailId,
                        false,
                        "Unsupported lighting event: " + eventCode);

                    return false;
                }

                // Verify that the queued recipient is STILL authorized for this event/scope.
                using (var cmd = new SqlCommand("dbo.spINSPEC_GetLightingEmailRecipients", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add("@CompanyID", SqlDbType.VarChar, 20).Value = row["CompanyID"];
                    cmd.Parameters.Add("@LocationID", SqlDbType.VarChar, 20).Value = row["LocationID"];
                    cmd.Parameters.Add("@EventCode", SqlDbType.VarChar, 30).Value = eventCode;
                    var authorized = new DataTable();
                    using (var da = new SqlDataAdapter(cmd)) da.Fill(authorized);
                    bool found = false;
                    foreach (DataRow r in authorized.Rows)
                    {
                        if (String.Equals(Convert.ToString(r["UserID"]), Convert.ToString(row["RecipientUserID"]), StringComparison.OrdinalIgnoreCase) &&
                            String.Equals(Convert.ToString(r["EmailAddress"]), Convert.ToString(row["RecipientEmail"]), StringComparison.OrdinalIgnoreCase))
                        {
                            found = true;
                            break;
                        }
                    }
                    if (!found)
                    {
                        Complete(emailId, false, "Recipient no longer authorized for company/location/event.");
                        return false;
                    }
                }

                string from = ConfigurationManager.AppSettings["INSPECLightingMailFrom"];
                if (String.IsNullOrWhiteSpace(from))
                    throw new InvalidOperationException("INSPECLightingMailFrom missing.");

                bool sent;
                if (eventCode == "CHECKED")
                {
                    sent = GF.SendEmail(
                        from, "INSPEC Lighting Inspection",
                        Convert.ToString(row["RecipientEmail"]),
                        Convert.ToString(row["Subject"]),
                        Convert.ToString(row["BodyHtml"]), "", "", "", "");
                }
                else if (eventCode == "VERIFIED" || eventCode == "ACKNOWLEDGED_1")
                {
                    // Pastikan InspectionID tersedia dari claim procedure.
                    if (!claim.Columns.Contains("InspectionID") ||
                        row["InspectionID"] == DBNull.Value)
                    {
                        throw new DataException(
                            "Claim result lacks InspectionID.");
                    }

                    long inspectionId =
                        Convert.ToInt64(row["InspectionID"]);

                    if (inspectionId <= 0)
                    {
                        throw new DataException(
                            "Invalid Lighting InspectionID.");
                    }

                    // VERIFIED       -> Acknowledger 1
                    // ACKNOWLEDGED_1 -> Acknowledger 2
                    //
                    // Recipient sudah ditentukan oleh SQL.
                    // Subject mengikuti outbox; body dibuat oleh report sender.
                    sent = LightingVerifiedEmailReport.Send(
                        Convert.ToString(row["CompanyID"]),
                        Convert.ToString(row["LocationID"]),
                        inspectionId,
                        from,
                        Convert.ToString(row["RecipientEmail"]),
                        Convert.ToString(row["Subject"]),
                        eventCode);
                }
                else
                {
                    Complete(emailId, false, "Unsupported lighting email event: " + eventCode);
                    return false;
                }

                Complete(emailId, sent, sent ? null : "GF.SendEmail/report sender returned false; inspect SMTP diagnostics.");
                return sent;
            }
            catch (Exception ex)
            {
                Trace.TraceError("INSPEC lighting email ID=" + emailId + ": " + ex);
                try
                {
                    if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                    Complete(emailId, false, ex.Message);
                }
                catch (Exception secondary)
                {
                    Trace.TraceError("Outbox completion failed: " + secondary);
                }
                return false;
            }
            finally { Dispose(); }
        }

        private void Complete(long emailId, bool success, string error)
        {
            using (var cmd = new SqlCommand("dbo.spINSPEC_CompleteLightingEmail", _mainConnection))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.Add("@EmailID", SqlDbType.BigInt).Value = emailId;
                cmd.Parameters.Add("@Success", SqlDbType.Bit).Value = success;
                cmd.Parameters.Add("@Error", SqlDbType.NVarChar, 1000).Value = (object)error ?? DBNull.Value;
                cmd.ExecuteNonQuery();
            }
        }
    }
}
