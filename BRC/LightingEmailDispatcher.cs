// LIGHTING-07B - .NET Framework 4.5 / C# 5
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using WAL;

namespace INSPEC.BRC
{
    public sealed class LightingEmailDispatchResult
    {
        public int Selected { get; set; }
        public int Sent { get; set; }
        public int Failed { get; set; }
    }

    public static class LightingEmailDispatcher
    {
        public static LightingEmailDispatchResult RunChecked(int maxItems)
        {
            return Run(maxItems, "CHECKED");
        }

        public static LightingEmailDispatchResult RunVerified(int maxItems)
        {
            return Run(maxItems, "VERIFIED");
        }

        // This event is emitted after Acknowledger 1's approval is committed.
        public static LightingEmailDispatchResult RunAcknowledged1(int maxItems)
        {
            return Run(maxItems, "ACKNOWLEDGED_1");
        }

        // For a trusted scheduled worker only.
        public static LightingEmailDispatchResult RunPending(int maxItems)
        {
            return Run(maxItems, null);
        }

        private static bool IsNotificationEvent(string eventCode)
        {
            return eventCode == "CHECKED" || eventCode == "VERIFIED" ||
                   eventCode == "ACKNOWLEDGED_1";
        }

        private static LightingEmailDispatchResult DispatchIds(List<long> ids)
        {
            var result = new LightingEmailDispatchResult { Selected = ids.Count };
            foreach (long emailID in ids)
            {
                try
                {
                    using (var queue = new LightingEmailQueue())
                    {
                        // Legacy method name: verify underlying SendOneChecked()
                        // supports ACKNOWLEDGED_1 attachment and SMTP handling.
                        if (queue.SendOneChecked(emailID)) result.Sent++;
                        else result.Failed++;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceError(
                        "INSPEC Lighting email dispatch EmailID=" + emailID + ": " + ex);
                    result.Failed++;
                }
            }
            return result;
        }

        private static LightingEmailDispatchResult Run(int maxItems, string eventCode)
        {
            if (maxItems < 1 || maxItems > 20)
                throw new ArgumentOutOfRangeException("maxItems", "Allowed: 1..20");
            if (eventCode != null && !IsNotificationEvent(eventCode))
                throw new ArgumentException("EventCode tidak valid.", "eventCode");

            var ids = new List<long>();
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQueryP(
                    @"SELECT TOP (@N) EmailID
                      FROM dbo.INSPEC_T_LightingEmailOutbox
                      WHERE EventCode IN ('VERIFIED', 'ACKNOWLEDGED_1')
                      AND (@EventCode IS NULL OR EventCode = @EventCode)
                      AND DeliveryStatus IN ('PENDING', 'FAILED')
                      AND Attempts < 5
                      ORDER BY CreatedDate, EmailID",
                    new SqlParameter[] {
                        new SqlParameter("@N", SqlDbType.Int) { Value = maxItems },
                        new SqlParameter("@EventCode", SqlDbType.VarChar, 30) {
                            Value = eventCode == null ? (object)DBNull.Value : eventCode
                        }
                    });
                foreach (DataRow row in dt.Rows)
                    ids.Add(Convert.ToInt64(row["EmailID"]));
            }
            return DispatchIds(ids);
        }

        public static LightingEmailDispatchResult RunForInspection(
            string companyID, string locationID, long inspectionID, string eventCode)
        {
            if (String.IsNullOrWhiteSpace(companyID) ||
                String.IsNullOrWhiteSpace(locationID))
                throw new ArgumentException("CompanyID/LocationID tidak valid.");
            if (inspectionID <= 0)
                throw new ArgumentException("InspectionID tidak valid.");
            if (!IsNotificationEvent(eventCode))
                throw new ArgumentException("EventCode tidak valid.", "eventCode");

            var ids = new List<long>();
            using (var br = new WAL.BR.CF())
            {
                DataTable dt = br.EQueryP(
                    @"SELECT EmailID
                      FROM dbo.INSPEC_T_LightingEmailOutbox
                      WHERE CompanyID = @CompanyID AND LocationID = @LocationID
                        AND InspectionID = @InspectionID AND EventCode = @EventCode
                        AND DeliveryStatus IN ('PENDING', 'FAILED') AND Attempts < 5
                      ORDER BY CreatedDate, EmailID",
                    new SqlParameter[] {
                        new SqlParameter("@CompanyID", SqlDbType.VarChar, 20) { Value = companyID },
                        new SqlParameter("@LocationID", SqlDbType.VarChar, 20) { Value = locationID },
                        new SqlParameter("@InspectionID", SqlDbType.BigInt) { Value = inspectionID },
                        new SqlParameter("@EventCode", SqlDbType.VarChar, 30) { Value = eventCode }
                    });
                foreach (DataRow row in dt.Rows)
                    ids.Add(Convert.ToInt64(row["EmailID"]));
            }
            return DispatchIds(ids);
        }
    }
}
