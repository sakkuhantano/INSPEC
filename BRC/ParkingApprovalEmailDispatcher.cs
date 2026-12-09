// INSPEC PARKING-EMAIL R2E-FINAL TEST + guarded LIVE path; C#5/.NET4.5/VS2013.
// Delivers an immutable Excel report and PDF filled map from the committed Parking approval event.
// Call AFTER approval + enqueue have committed. Does not change workflow.
using System;
using System.Configuration;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using INSPEC.BRC;

namespace INSPEC.BRC
{
    public sealed class ParkingApprovalEmailDispatcher : WAL.BR.BRInteractionBase
    {
        private sealed class QueueItem
        {
            public long EmailID, HistoryID;
            public string Company, Location, Event, Shift, Actor, Recipient, Subject, Body;
            public string VerifiedByShift1, VerifiedByShift2;
            public DateTime Date;
        }

        // R2E-01B: Legacy signature is ambiguous when an actor verifies both shifts.
        // Fail closed if enabled; replace the caller with the HistoryID + ShiftCode overload.
        [Obsolete("Use RunForCommittedEvent with ParkingApprovalHistoryID and ShiftCode.")]
        public int RunForCommittedEvent(string companyID, string locationID, DateTime date,
            string eventCode, string actor, string storageRoot, string attachmentRoot)
        {
            if (!Enabled("ParkingEmailDispatchEnabled")) return 0;
            throw new InvalidOperationException(
                "Parking email dispatch requires exact ParkingApprovalHistoryID and ShiftCode; legacy signature blocked.");
        }

        // Invoke only AFTER the committed shift VERIFIED event is queued.
        // TEST: sends at most one redirected TEST copy, leaves real outbox PENDING.
        // LIVE: claims each actual recipient, marks SENT only after SMTP accepts it.
        // SMTP failure during Send leaves SENDING for manual reconciliation: no unsafe auto-retry.
        public int RunForCommittedEvent(string companyID, string locationID, DateTime date,
            long parkingApprovalHistoryID, string shiftCode, string actor,
            string storageRoot, string attachmentRoot)
        {
            if (!Enabled("ParkingEmailDispatchEnabled")) return 0;
            if (!Enabled("ParkingEmailSmtpEnabled")) return 0;
            CheckMode();
            if (String.IsNullOrWhiteSpace(companyID) || String.IsNullOrWhiteSpace(locationID)
                || String.IsNullOrWhiteSpace(actor) || parkingApprovalHistoryID <= 0
                || (shiftCode != "SHIFT1" && shiftCode != "SHIFT2")
                || String.IsNullOrWhiteSpace(storageRoot) || String.IsNullOrWhiteSpace(attachmentRoot)
                || !Path.IsPathRooted(storageRoot) || !Path.IsPathRooted(attachmentRoot))
                throw new InvalidOperationException("Invalid Parking dispatch event/scope/configuration.");
            long trigger = ResolveCompletedDayTrigger(companyID, locationID, date, shiftCode, actor);
            if (trigger == 0 || trigger != parkingApprovalHistoryID) return 0;
            List<QueueItem> items = LoadPending(companyID, locationID, date, trigger, shiftCode, actor);
            if (items.Count == 0) return 0;
            var verifiers = LoadVerifiedActors(companyID, locationID, date);
            foreach (QueueItem item in items)
            {
                item.VerifiedByShift1 = verifiers["SHIFT1"];
                item.VerifiedByShift2 = verifiers["SHIFT2"];
            }
            if (IsLiveMode() && items.Exists(x => (x.Subject ?? "").IndexOf("YOUR-ACTUAL", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (x.Body ?? "").IndexOf("YOUR-ACTUAL", StringComparison.OrdinalIgnoreCase) >= 0))
                throw new InvalidOperationException("Outbox contains placeholder URL; correct in TEST before delivery.");
            string[] files = EnsureAttachments(items[0], storageRoot, attachmentRoot);
            if (IsTestMode())
            {
                // All operational recipient rows remain pending; a TEST redirect must never
                // falsely mark a message addressed to a colleague as SENT.
                SendTestCopyOnce(items[0], files, attachmentRoot);
                return 1;
            }
            int accepted = 0;
            foreach (QueueItem item in items)
            {
                try
                {
                    // The durable marker is created before claim/send, so an uncertain
                    // SMTP timeout cannot cause an accidental second attempt.
                    string marker = DeliveryMarker(item, attachmentRoot);
                    if (File.Exists(marker)) continue;
                    QueueItem claimed = Claim(item.EmailID);
                    if (claimed == null) continue;
                    // Claim changed the DB state; mismatched data must remain SENDING.
                    if (claimed.HistoryID != item.HistoryID ||
                        !String.Equals(claimed.Recipient, item.Recipient, StringComparison.OrdinalIgnoreCase) ||
                        claimed.Event != "VERIFIED")
                        throw new DataException("Claimed row differs from approved VERIFIED outbox row.");
                    claimed.VerifiedByShift1 = item.VerifiedByShift1;
                    claimed.VerifiedByShift2 = item.VerifiedByShift2;
                    CreateMarker(marker, "LIVE SMTP delivery; EmailID=" + item.EmailID);
                    // Once Send starts, any thrown exception has an uncertain delivery outcome.
                    // DO NOT Complete(false) and automatically retry it.
                    SendMail(claimed, files, claimed.Recipient, false);
                    Complete(item.EmailID, true, null);
                    File.AppendAllText(marker, Environment.NewLine + "SMTP accepted " + DateTime.UtcNow.ToString("o"));
                    accepted++;
                }
                catch (Exception ex)
                {
                    Trace.TraceError("[INSPEC Parking FINAL] Delivery requires reconciliation, EmailID=" + item.EmailID + ": " + ex);
                }
            }
            return accepted;
        }

        // One entrypoint to call only AFTER VerifyShift has committed.
        // Caller should log exceptions and must not roll back the completed approval.
        public long QueueAndDispatchCommitted(string companyID, string locationID, DateTime date,
            string shiftCode, string actor, string baseUrl,
            string photoRoot, string attachmentRoot)
        {
            long historyID = QueueForVerifiedShift(companyID, locationID, date, shiftCode, actor, baseUrl);
            if (historyID == 0) return 0;
            if (Enabled("ParkingEmailDispatchEnabled") && Enabled("ParkingEmailSmtpEnabled"))
                RunForCommittedEvent(companyID, locationID, date, historyID, shiftCode,
                    actor, photoRoot, attachmentRoot);
            return historyID;
        }
        // One daily notification, keyed to the LAST committed VERIFIED event.
        // The earlier shift has no complete day report and must NOT be queued.
        // No claims and no SMTP here; SQL outbox deduplicates by history/recipient.
        // Returns 0 until both shifts are verified or when the supplied event is not the last.
        public long QueueForVerifiedShift(string companyID, string locationID,
            DateTime inspectionDate, string shiftCode, string actorUserID, string baseUrl)
        {
            if (!Enabled("ParkingEmailQueueEnabled")) return 0;
            long triggerHistoryID = ResolveCompletedDayTrigger(companyID, locationID,
                inspectionDate, shiftCode, actorUserID);
            if (triggerHistoryID == 0) return 0;
            Uri parsed;
            if ((baseUrl ?? "").IndexOf("YOUR-ACTUAL", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new InvalidOperationException("Placeholder ParkingEmailBaseUrl is forbidden.");
            if (String.IsNullOrWhiteSpace(baseUrl) ||
                !Uri.TryCreate(baseUrl, UriKind.Absolute, out parsed) ||
                (parsed.Scheme != Uri.UriSchemeHttps && parsed.Scheme != Uri.UriSchemeHttp) ||
                !String.IsNullOrEmpty(parsed.UserInfo) || !String.IsNullOrEmpty(parsed.Fragment))
                throw new InvalidOperationException("Invalid Parking email base URL.");
            if (parsed.Scheme == Uri.UriSchemeHttp &&
                !(parsed.IsLoopback && Enabled("ParkingEmailAllowHttpLoopback")))
                throw new InvalidOperationException("HTTP only permitted on opted-in loopback TEST.");
            var datedLink = new UriBuilder(parsed);
            var query = HttpUtility.ParseQueryString(datedLink.Query);
            query.Remove("date");
            query["date"] = inspectionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            datedLink.Query = query.ToString();
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                RequireAllowedDatabase();
                using (var cmd = new SqlCommand("dbo.spINSPEC_QueueParkingEmail", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add("@CompanyID", SqlDbType.VarChar, 20).Value = companyID;
                    cmd.Parameters.Add("@LocationID", SqlDbType.VarChar, 20).Value = locationID;
                    cmd.Parameters.Add("@ParkingApprovalHistoryID", SqlDbType.BigInt).Value = triggerHistoryID;
                    cmd.Parameters.Add("@BaseUrl", SqlDbType.NVarChar, 500).Value = datedLink.Uri.AbsoluteUri;
                    cmd.ExecuteNonQuery();
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
            return triggerHistoryID;
        }

        // Safe dry-run from VS2013 Immediate Window. Performs NO queue writes.
        // The shift/actor must match the committed last VERIFIED event.
        public long PreviewCompletedDayTrigger(string companyID, string locationID,
            DateTime inspectionDate, string shiftCode, string actorUserID)
        {
            if (!Debugger.IsAttached || !Enabled("ParkingEmailPreviewEnabled") ||
                Enabled("ParkingEmailQueueEnabled") || Enabled("ParkingEmailDispatchEnabled") ||
                Enabled("ParkingEmailSmtpEnabled"))
                throw new InvalidOperationException("Read-only trigger preview requires TEST debugger and email switches OFF.");
            return ResolveCompletedDayTrigger(companyID, locationID, inspectionDate, shiftCode, actorUserID);
        }

        private sealed class VerifiedEvent
        {
            public long HistoryID;
            public string Shift, Actor;
            public DateTime ActionDate;
        }

        private static bool IsTestMode()
        { return String.Equals(ConfigurationManager.AppSettings["ParkingEmailMode"], "TEST", StringComparison.OrdinalIgnoreCase); }
        private static bool IsLiveMode()
        { return String.Equals(ConfigurationManager.AppSettings["ParkingEmailMode"], "LIVE", StringComparison.OrdinalIgnoreCase); }
        private static void CheckMode()
        {
            if (IsTestMode())
            {
                if (!Debugger.IsAttached || !Enabled("ParkingEmailTestRedirectEnabled") ||
                    !String.Equals(ConfigurationManager.AppSettings["ParkingEmailTestRedirectTo"],
                      "josua.kevin@mulialand.co.id", StringComparison.OrdinalIgnoreCase))
                    throw new UnauthorizedAccessException("TEST requires debugger and exact recipient allowlist.");
            }
            else if (IsLiveMode())
            {
                if (Enabled("ParkingEmailTestRedirectEnabled"))
                    throw new UnauthorizedAccessException("TEST redirect is prohibited in LIVE mode.");
            }
            else throw new InvalidOperationException("ParkingEmailMode must be TEST or LIVE.");
        }
        private void RequireAllowedDatabase()
        {
            CheckMode();
            string current = _mainConnection.Database;
            if (String.IsNullOrWhiteSpace(current) ||
                String.Equals(current, "master", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(current, "model", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(current, "msdb", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(current, "tempdb", StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("Parking email cannot use a system database: " + current);
            using (var cmd = new SqlCommand("SELECT DB_NAME()", _mainConnection))
                if (!String.Equals(Convert.ToString(cmd.ExecuteScalar()), current, StringComparison.OrdinalIgnoreCase))
                    throw new UnauthorizedAccessException("Active database identity mismatch.");
        }
        private long ResolveCompletedDayTrigger(string companyID, string locationID,
            DateTime inspectionDate, string shiftCode, string actorUserID)
        {
            if (String.IsNullOrWhiteSpace(companyID) || String.IsNullOrWhiteSpace(locationID) ||
                String.IsNullOrWhiteSpace(actorUserID) ||
                (shiftCode != "SHIFT1" && shiftCode != "SHIFT2"))
                throw new ArgumentException("Invalid scoped VERIFIED event.");
            // Require exactly two distinct, valid shift VERIFIED events, each joined to
            // the same daily header. Fail closed on duplicates / legacy NULL shift.
            const string sql = @"SELECT H.ParkingApprovalHistoryID, H.ShiftCode, H.ActionBy, H.ActionDate
FROM dbo.INSPEC_T_ParkingApprovalHistory H
JOIN dbo.INSPEC_T_H_ParkingInspectionDaily D
  ON D.ParkingDailyID=H.ParkingDailyID
 AND D.CompanyID=H.CompanyID AND D.LocationID=H.LocationID
 AND D.InspectionDate=H.InspectionDate
WHERE H.CompanyID=@C AND H.LocationID=@L AND H.InspectionDate=@D
  AND H.ActionCode='VERIFIED' AND H.MapID IS NULL
ORDER BY H.ActionDate ASC, H.ParkingApprovalHistoryID ASC";
            var events = new List<VerifiedEvent>();
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                RequireAllowedDatabase();
                using (var cmd = new SqlCommand(sql, _mainConnection))
                {
                    cmd.Parameters.Add("@C", SqlDbType.VarChar, 20).Value = companyID;
                    cmd.Parameters.Add("@L", SqlDbType.VarChar, 20).Value = locationID;
                    cmd.Parameters.Add("@D", SqlDbType.Date).Value = inspectionDate.Date;
                    using (var reader = cmd.ExecuteReader())
                        while (reader.Read())
                            events.Add(new VerifiedEvent
                            {
                                HistoryID = Convert.ToInt64(reader[0]),
                                Shift = Convert.ToString(reader[1]),
                                Actor = Convert.ToString(reader[2]),
                                ActionDate = Convert.ToDateTime(reader[3])
                            });
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
            if (events.Count < 2) return 0;
            if (events.Count != 2 ||
                !events.Exists(x => x.Shift == "SHIFT1") ||
                !events.Exists(x => x.Shift == "SHIFT2"))
                throw new DataException("Invalid/duplicate verified Parking shift histories.");
            VerifiedEvent last = events[events.Count - 1];
            if (last.Shift != shiftCode || last.Actor != actorUserID) return 0;
            return last.HistoryID;
        }

        private static bool Enabled(string key)
        { return String.Equals(ConfigurationManager.AppSettings[key], "true", StringComparison.OrdinalIgnoreCase); }
        private static Dictionary<string, string> LoadVerifiedActors(string company, string location, DateTime date)
        {
            DataSet overview;
            using (var inspection = new T_ParkingInspection())
                overview = inspection.GetShiftOverview(company, location, date);
            if (overview == null || overview.Tables.Count < 2)
                throw new DataException("Parking approval history is unavailable.");
            var actors = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (DataRow row in overview.Tables[1].Rows)
            {
                if (Convert.ToString(row["ActionCode"]) != "VERIFIED") continue;
                string shift = Convert.ToString(row["ShiftCode"]);
                string actor = Convert.ToString(row["ActionBy"]);
                if ((shift != "SHIFT1" && shift != "SHIFT2") ||
                    String.IsNullOrWhiteSpace(actor) || actors.ContainsKey(shift))
                    throw new DataException("Parking verifier history is invalid.");
                actors.Add(shift, actor);
            }
            if (actors.Count != 2)
                throw new DataException("Parking requires both shift verifiers for email.");
            return actors;
        }
        private List<QueueItem> LoadPending(string c, string l, DateTime d, long historyID, string shift, string actor)
        {
            var items = new List<QueueItem>();
            const string sql = @"SELECT Q.EmailID,Q.ParkingApprovalHistoryID,Q.CompanyID,Q.LocationID,
 Q.InspectionDate,Q.EventCode,Q.RecipientEmail,Q.Subject,Q.BodyHtml,H.ShiftCode,H.ActionBy
 FROM dbo.INSPEC_T_ParkingEmailOutbox Q
 INNER JOIN dbo.INSPEC_T_ParkingApprovalHistory H
   ON H.ParkingApprovalHistoryID=Q.ParkingApprovalHistoryID
   AND H.CompanyID=Q.CompanyID AND H.LocationID=Q.LocationID
   AND H.InspectionDate=Q.InspectionDate AND H.ActionCode=Q.EventCode
 WHERE Q.CompanyID=@C AND Q.LocationID=@L AND Q.InspectionDate=@D
   AND Q.ParkingApprovalHistoryID=@HistoryID
   AND Q.EventCode='VERIFIED' AND H.ActionCode='VERIFIED'
   AND H.ShiftCode=@Shift AND H.MapID IS NULL AND H.ActionBy=@Actor
   AND Q.DeliveryStatus IN ('PENDING','FAILED') AND Q.Attempts<5
 ORDER BY Q.EmailID;";
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                // Only the explicitly approved database and event can be loaded.
                RequireAllowedDatabase();
                using (var cmd = new SqlCommand(sql, _mainConnection))
                {
                    cmd.Parameters.Add("@C", SqlDbType.VarChar, 20).Value = c;
                    cmd.Parameters.Add("@L", SqlDbType.VarChar, 20).Value = l;
                    cmd.Parameters.Add("@D", SqlDbType.Date).Value = d.Date;
                    cmd.Parameters.Add("@HistoryID", SqlDbType.BigInt).Value = historyID;
                    cmd.Parameters.Add("@Shift", SqlDbType.VarChar, 10).Value = shift;
                    cmd.Parameters.Add("@Actor", SqlDbType.VarChar, 50).Value = actor;
                    using (var r = cmd.ExecuteReader()) while (r.Read()) items.Add(new QueueItem
                    {
                        EmailID = r.GetInt64(0),
                        HistoryID = r.GetInt64(1),
                        Company = r.GetString(2),
                        Location = r.GetString(3),
                        Date = r.GetDateTime(4),
                        Event = r.GetString(5),
                        Recipient = r.GetString(6),
                        Subject = r.GetString(7),
                        Body = r.GetString(8),
                        Shift = r.GetString(9),
                        Actor = r.GetString(10)
                    });
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed)_mainConnection.Close(); }
            return items;
        }
        private QueueItem Claim(long id)
        {
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                RequireAllowedDatabase();
                using (var cmd = new SqlCommand("dbo.spINSPEC_ClaimParkingEmail", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add("@EmailID", SqlDbType.BigInt).Value = id;
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return null;
                        return new QueueItem
                        {
                            EmailID = r.GetInt64(r.GetOrdinal("EmailID")),
                            HistoryID = r.GetInt64(r.GetOrdinal("ParkingApprovalHistoryID")),
                            Company = r.GetString(r.GetOrdinal("CompanyID")),
                            Location = r.GetString(r.GetOrdinal("LocationID")),
                            Date = r.GetDateTime(r.GetOrdinal("InspectionDate")),
                            Event = r.GetString(r.GetOrdinal("EventCode")),
                            Recipient = r.GetString(r.GetOrdinal("RecipientEmail")),
                            Subject = r.GetString(r.GetOrdinal("Subject")),
                            Body = r.GetString(r.GetOrdinal("BodyHtml"))
                        };
                    }
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed)_mainConnection.Close(); }
        }
        private void Complete(long id, bool success, string error)
        {
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                RequireAllowedDatabase();
                using (var cmd = new SqlCommand("dbo.spINSPEC_CompleteParkingEmail", _mainConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.Add("@EmailID", SqlDbType.BigInt).Value = id;
                    cmd.Parameters.Add("@Success", SqlDbType.Bit).Value = success;
                    cmd.Parameters.Add("@Error", SqlDbType.NVarChar, 1000).Value = (object)error ?? DBNull.Value;
                    cmd.ExecuteNonQuery();
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed)_mainConnection.Close(); }
        }
        private static readonly object SnapshotLock = new object();
        private const long MaxAttachmentFileBytes = 2000000L;

        // Debug-only preview for an EXISTING VERIFIED event. No outbox inserts,
        // claim/complete calls, SMTP, or approval mutations.
        public string PreviewVerifiedSnapshot(string companyID, string locationID,
            DateTime inspectionDate, long historyID, string shiftCode,
            string photoRoot, string attachmentRoot)
        {
            if (!Debugger.IsAttached || !Enabled("ParkingEmailPreviewEnabled") ||
                Enabled("ParkingEmailQueueEnabled") || Enabled("ParkingEmailDispatchEnabled") ||
                Enabled("ParkingEmailSmtpEnabled"))
                throw new InvalidOperationException("Preview requires debugger, explicit opt-in and all email switches OFF.");
            if (String.IsNullOrWhiteSpace(companyID) || String.IsNullOrWhiteSpace(locationID) ||
                historyID <= 0 || (shiftCode != "SHIFT1" && shiftCode != "SHIFT2"))
                throw new ArgumentException("Invalid Parking event scope.");
            if (String.IsNullOrWhiteSpace(photoRoot) || String.IsNullOrWhiteSpace(attachmentRoot) ||
                !Path.IsPathRooted(photoRoot) || !Path.IsPathRooted(attachmentRoot))
                throw new ArgumentException("Physical attachment/photo roots required.");
            const string sql = @"SELECT H.ParkingApprovalHistoryID, H.ActionBy
FROM dbo.INSPEC_T_ParkingApprovalHistory H
INNER JOIN dbo.INSPEC_T_H_ParkingInspectionDaily D
 ON D.ParkingDailyID=H.ParkingDailyID AND D.CompanyID=H.CompanyID
 AND D.LocationID=H.LocationID AND D.InspectionDate=H.InspectionDate
WHERE H.ParkingApprovalHistoryID=@ID AND H.CompanyID=@C AND H.LocationID=@L
 AND H.InspectionDate=@Date AND H.ActionCode='VERIFIED'
 AND H.ShiftCode=@Shift AND H.MapID IS NULL";
            QueueItem item = new QueueItem();
            try
            {
                if (_mainConnection.State != ConnectionState.Open) _mainConnection.Open();
                RequireAllowedDatabase();
                using (var cmd = new SqlCommand(sql, _mainConnection))
                {
                    cmd.Parameters.Add("@ID", SqlDbType.BigInt).Value = historyID;
                    cmd.Parameters.Add("@C", SqlDbType.VarChar, 20).Value = companyID;
                    cmd.Parameters.Add("@L", SqlDbType.VarChar, 20).Value = locationID;
                    cmd.Parameters.Add("@Date", SqlDbType.Date).Value = inspectionDate.Date;
                    cmd.Parameters.Add("@Shift", SqlDbType.VarChar, 10).Value = shiftCode;
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read()) throw new InvalidOperationException("VERIFIED approval event not found for exact shift.");
                        item.Actor = Convert.ToString(reader[1]);
                        if (reader.Read()) throw new DataException("Duplicate VERIFIED history ID.");
                    }
                }
            }
            finally { if (_mainConnection.State != ConnectionState.Closed) _mainConnection.Close(); }
            item.HistoryID = historyID;
            item.Company = companyID;
            item.Location = locationID;
            item.Date = inspectionDate.Date;
            item.Event = "VERIFIED";
            item.Shift = shiftCode;
            var files = EnsureAttachments(item, photoRoot, attachmentRoot);
            return files[0] + Environment.NewLine + files[1];
        }

        // Snapshot of the VERIFIED DAY, not the historical state at a particular
        // approval timestamp. Both shifts must have VERIFIED before generation.
        // One immutable pair per approval HistoryID, shared across recipients.
        private static string[] EnsureAttachments(QueueItem q, string storageRoot, string attachmentRoot)
        {
            if (q == null || q.HistoryID <= 0 || q.Event != "VERIFIED" ||
                (q.Shift != "SHIFT1" && q.Shift != "SHIFT2") ||
                !System.Text.RegularExpressions.Regex.IsMatch(q.Company ?? "", @"^[A-Za-z0-9_-]{1,20}$") ||
                !System.Text.RegularExpressions.Regex.IsMatch(q.Location ?? "", @"^[A-Za-z0-9_-]{1,20}$"))
                throw new InvalidOperationException("Invalid immutable Parking event identifiers.");
            if (String.IsNullOrWhiteSpace(storageRoot) || String.IsNullOrWhiteSpace(attachmentRoot) ||
                !Path.IsPathRooted(storageRoot) || !Path.IsPathRooted(attachmentRoot))
                throw new ArgumentException("Absolute report storage roots required.");
            string outputRoot = Path.GetFullPath(attachmentRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string webRoot = System.Web.HttpRuntime.AppDomainAppPath;
            if (!String.IsNullOrWhiteSpace(webRoot))
            {
                string canonicalWebRoot = Path.GetFullPath(webRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (outputRoot.StartsWith(canonicalWebRoot, StringComparison.OrdinalIgnoreCase))
                    throw new UnauthorizedAccessException("Attachments must be stored outside the web root.");
            }
            string dir = Path.Combine(outputRoot, "ParkingEmail", q.Company, q.Location,
                q.Date.ToString("yyyyMMdd"), "H" + q.HistoryID.ToString() + "_" + q.Shift);
            string xlsx = Path.Combine(dir, "ParkingInspection_" + q.Date.ToString("yyyyMMdd") + "_SHIFT1_SHIFT2.xlsx");
            string pdf = Path.Combine(dir, "ParkingFilledMaps_" + q.Date.ToString("yyyyMMdd") + "_SHIFT1_SHIFT2.pdf");
            lock (SnapshotLock)
            {
                if (File.Exists(xlsx) != File.Exists(pdf))
                    throw new InvalidOperationException("Partial Parking attachment snapshot. Reconcile manually; no overwrite.");
                if (File.Exists(xlsx)) { ValidatePair(xlsx, pdf); return new[] { xlsx, pdf }; }
                // Build before writing files, fail closed when an input photo/map is missing.
                var report = ParkingTwoShiftReportService.BuildVerifiedDay(q.Company, q.Location, q.Date,
                    storageRoot, attachmentRoot);
                ValidateBytes(report.Excel, report.FilledMapPdf);
                Directory.CreateDirectory(dir);
                string tempX = xlsx + "." + Guid.NewGuid().ToString("N") + ".tmp";
                string tempP = pdf + "." + Guid.NewGuid().ToString("N") + ".tmp";
                bool installedX = false;
                try
                {
                    using (var fs = new FileStream(tempX, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        fs.Write(report.Excel, 0, report.Excel.Length);
                    using (var fs = new FileStream(tempP, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        fs.Write(report.FilledMapPdf, 0, report.FilledMapPdf.Length);
                    File.Move(tempX, xlsx); installedX = true;
                    File.Move(tempP, pdf);
                }
                catch
                {
                    if (installedX && !File.Exists(pdf)) try { File.Delete(xlsx); }
                        catch (IOException) { }
                    throw;
                }
                finally
                {
                    try { if (File.Exists(tempX)) File.Delete(tempX); }
                    catch (IOException) { }
                    try { if (File.Exists(tempP)) File.Delete(tempP); }
                    catch (IOException) { }
                }
                ValidatePair(xlsx, pdf);
                return new[] { xlsx, pdf };
            }
        }

        private static void ValidateBytes(byte[] excel, byte[] pdf)
        {
            if (excel == null || pdf == null || excel.Length < 100 || pdf.Length < 100 ||
                excel.Length > MaxAttachmentFileBytes || pdf.Length > MaxAttachmentFileBytes ||
                excel[0] != 0x50 || excel[1] != 0x4B ||
                pdf[0] != 0x25 || pdf[1] != 0x50 || pdf[2] != 0x44 || pdf[3] != 0x46)
                throw new InvalidOperationException("Invalid Parking Excel/PDF contents or an attachment exceeds 2 MB.");
        }
        private static void ValidatePair(string excelPath, string pdfPath)
        {
            var a = new FileInfo(excelPath); var b = new FileInfo(pdfPath);
            if (!a.Exists || !b.Exists || a.Length < 100 || b.Length < 100 ||
                a.Length > MaxAttachmentFileBytes || b.Length > MaxAttachmentFileBytes)
                throw new InvalidOperationException("Invalid existing Parking attachment snapshot or a file exceeds 2 MB; reconcile the snapshot before retrying.");
            using (var x = File.OpenRead(excelPath))
            using (var p = File.OpenRead(pdfPath))
            {
                if (x.ReadByte() != 0x50 || x.ReadByte() != 0x4B ||
                    p.ReadByte() != 0x25 || p.ReadByte() != 0x50 || p.ReadByte() != 0x44 || p.ReadByte() != 0x46)
                    throw new InvalidOperationException("Existing Parking attachment signature invalid.");
            }
        }

        private static string DeliveryMarker(QueueItem item, string root)
        {
            string directory = Path.Combine(Path.GetFullPath(root), "ParkingEmailMarkers",
                item.Company, item.Location, item.Date.ToString("yyyyMMdd"));
            Directory.CreateDirectory(directory);
            return Path.Combine(directory, "EmailID_" + item.EmailID + ".attempted");
        }
        private static void CreateMarker(string path, string text)
        {
            using (var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(fs))
                writer.WriteLine(DateTime.UtcNow.ToString("o") + " UTC " + text);
        }
        private static void SendTestCopyOnce(QueueItem item, string[] files, string root)
        {
            string marker = Path.Combine(Path.GetDirectoryName(DeliveryMarker(item, root)),
                "TEST_H" + item.HistoryID + ".attempted");
            CreateMarker(marker, "TEST redirected copy; operational outbox remains PENDING");
            try
            {
                SendMail(item, files, ConfigurationManager.AppSettings["ParkingEmailTestRedirectTo"], true);
                File.AppendAllText(marker, Environment.NewLine + "SMTP accepted " + DateTime.UtcNow.ToString("o"));
            }
            catch (Exception ex)
            {
                Trace.TraceError("[INSPEC Parking FINAL] TEST SMTP uncertain: " + ex);
                throw; // Never remove marker and resend blindly.
            }
        }
        private static void SendMail(QueueItem item, string[] files, string recipient, bool testCopy)
        {
            string host = ConfigurationManager.AppSettings["smtpHost"];
            string from = ConfigurationManager.AppSettings["INSPECLightingMailFrom"];
            string portText = ConfigurationManager.AppSettings["smtpPort"];
            string sslText = ConfigurationManager.AppSettings["smtpUseSSL"];
            string user = ConfigurationManager.AppSettings["smtpUser"];
            string password = ConfigurationManager.AppSettings["smtpPassword"];
            int port; bool ssl;
            if (String.IsNullOrWhiteSpace(host) || String.IsNullOrWhiteSpace(from) ||
                !Int32.TryParse(portText, out port) || port < 1 || port > 65535 ||
                !Boolean.TryParse(sslText, out ssl))
                throw new InvalidOperationException("Invalid existing Lighting SMTP settings.");
            // Explicit opt-in required for unencrypted relay on private LAN.
            if (!ssl && !Enabled("ParkingEmailAllowPlainSmtp"))
                throw new UnauthorizedAccessException("Non-TLS SMTP requires explicit ParkingEmailAllowPlainSmtp opt-in.");
            using (var msg = new MailMessage())
            {
                msg.From = new MailAddress(from);
                msg.To.Add(new MailAddress(recipient));
                msg.Subject = testCopy ? "[TEST ONLY] INSPEC Parking " + item.Date.ToString("yyyy-MM-dd") + " SHIFT1 + SHIFT2" : item.Subject;
                msg.Body = testCopy ? "TEST ONLY. Redirection from Parking VERIFIED daily event H" + item.HistoryID +
                    ". No operational approval email has been delivered." : WithoutCompanyLocation(WithVerifiedActors(item));
                msg.IsBodyHtml = !testCopy;
                msg.Attachments.Add(new Attachment(files[0], "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"));
                msg.Attachments.Add(new Attachment(files[1], "application/pdf"));
                using (var smtp = new SmtpClient(host, port))
                {
                    smtp.DeliveryMethod = SmtpDeliveryMethod.Network;
                    smtp.EnableSsl = ssl;
                    smtp.UseDefaultCredentials = false;
                    smtp.Credentials = String.IsNullOrWhiteSpace(user) ? null :
                        new NetworkCredential(user, password ?? String.Empty);
                    smtp.Timeout = 30000;
                    smtp.Send(msg);
                }
            }
        }
        private static string WithVerifiedActors(QueueItem item)
        {
            if (String.IsNullOrWhiteSpace(item.VerifiedByShift1) ||
                String.IsNullOrWhiteSpace(item.VerifiedByShift2))
                throw new DataException("Parking verifier names are unavailable.");
            string details = "<p>Verified by:<br/>SHIFT1: " +
                WebUtility.HtmlEncode(item.VerifiedByShift1) + "<br/>SHIFT2: " +
                WebUtility.HtmlEncode(item.VerifiedByShift2) + "</p>";
            string body = item.Body ?? String.Empty;
            int closingBody = body.IndexOf("</body>", StringComparison.OrdinalIgnoreCase);
            return closingBody < 0 ? body + details : body.Insert(closingBody, details);
        }
        private static string WithoutCompanyLocation(string body)
        {
            int start = body.IndexOf("<p>Company / Location:", StringComparison.OrdinalIgnoreCase);
            if (start < 0) return body;
            int end = body.IndexOf("</p>", start, StringComparison.OrdinalIgnoreCase);
            return end < 0 ? body : body.Remove(start, end + 4 - start);
        }
    }
}
