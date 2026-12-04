# INSPEC Chief Approval Batch — Deployment and Test Notes

## Final batch behavior

- The daily scheduler runs at 06:00 server-local time and selects eligible inspections whose `ApprovedDate` falls on the previous calendar day.
- Scheduled grouping is by `CompanyID + LocationID + ProfitCenterNo + ApprovedDate`. A ProfitCenter batch can contain multiple Sections; PENG maps to CHIEF_ENG, PSEC to CHIEF_SEC, and PHKP to CHIEF_HK. BATCH/INSPECT (Lightning) remains on its dedicated workflow.
- One ProfitCenter/date group produces one ApprovalBatch. When Chief email notification is enabled, each configured Chief receives an individual email with a different one-time approval token bound to that NIK and batch. The Download Reports link remains shared for the batch. There is no 200-transaction cap; all eligible IDs in that group are passed to the SQL procedure.
- All XLSX reports, separated by `InspectionTypeCode`, are generated and snapshotted before Chief emails are sent. Each individual scheduled Chief email contains exactly two links: Download Reports (one ZIP containing all XLSX files) and Approve All Inspection (the recipient's unique one-time token).
- From that page the Chief can preview/download the XLSX reports, approve the full batch, void selected rows, or void the full batch. Void requires a remark.
- The first valid Chief link click approves the batch and records that NIK in `PIP_T_Inspection_ApprovalBatch.ApprovedBy`; all other tokens for the batch are revoked. For `BATCH/PARAM` inspections, the same NIK is recorded in `Approved1By`. For `STANDARD` inspections, Chief approval remains recorded at the batch header as defined by the existing workflow.
- A partial Void removes only the selected inspections from the pending batch. The remaining inspections stay Pending. When all rows are voided, the batch becomes VOID.

## Chief Void audit and technician return

For every inspection voided by Chief, the Void procedure sets:

- `Status='DRAFT'`, `IsSubmitted=0`, `IsApproved=0`
- `IsApproved1=0`, while `Approved1By` stores the Chief actor and `Approved1Date` stores the Void action time for audit
- The Chief's remark in `ReasonVoid1`; `ReasonVoid` (SPV reason) is cleared
- `ApprovalBatchID=NULL`

When the technician refreshes/syncs the inspection list, the existing IndexedDB row is reconciled to DRAFT rather than being left as a stale DONE row beside a second server-only row. Checklist values and photos are retained.

## Database deployment order

Run these scripts against the INSPEC testing database, in order:

1. `Database/Inspection_Sync_TVP_Types.sql` — creates the two required TVP types only if missing.
2. `Database/InspectionApproval_ComVal_EmailHelper.sql` — email-enable and Section-to-Chief helper functions (run if not already deployed).
3. Pause all INSPEC approval, submit, sync, and void writes before step 4. Keep the maintenance window active until all five updated workflow/batch procedures have been deployed (steps 6, 7, 11, 12, and 15).
4. `Database/InspectionEmailApproval_Schema.sql` — creates/updates approval history, email outbox, constraints, and indexes. A new ApprovalEventID column is a plain BIGINT (not IDENTITY); on an existing database this script does not itself remove IDENTITY from an existing column. It also removes the unused sequence/allocator objects from the earlier patch draft.
5. `Database/InspectionApprovalHistory_NonIdentity_Migration.sql` — converts `PIP_T_InspectionApprovalHistory.ApprovalEventID` to a plain BIGINT while preserving every existing ID and row, restores the EmailOutbox foreign key, and removes any sequence/allocator objects from the earlier draft. It is a no-op for the table rebuild when the column is already non-IDENTITY.
6. `Database/InspectionApproval_Workflow_Procedures.sql` — standard workflow submit/approval procedures required by the sync path; all single-row history inserts use `MAX(ApprovalEventID)+1` while holding `TABLOCKX,HOLDLOCK` through the insert transaction.
7. `Database/LightningInspection_Approval_Workflow.sql` — dedicated BATCH/INSPECT submission and approval procedures; all single-row history inserts use the same transaction-locked `MAX+1` method.
8. `Database/spUTL_PIP_T_Inspection_Sync.sql` — standard sync procedure.
9. `Database/spUTL_PIP_T_Inspection_Batch_Sync.sql` — BATCH/PARAM sync procedure.
10. `Database/LightningInspection_Sync_Procedure.sql` — dedicated BATCH/INSPECT sync procedure.
11. `Database/StandardInspection_ApprovalBatch.sql` — batch header and Create/Approve procedures; multi-row history inserts use `MAX(ApprovalEventID)+1` and `ROW_NUMBER()` while holding an exclusive history-table lock in the existing batch transaction.
12. `Database/StandardInspection_ApprovalBatch_Void.sql` — partial/full Void procedure and VOID status; multi-row history inserts use `MAX(ApprovalEventID)+1` and `ROW_NUMBER()` while holding an exclusive history-table lock in the existing batch transaction.
13. `Database/InspectionScheduledChiefBatch.sql` — scheduler nonce, lock, and run-log objects.
14. `Database/ApprovalBatch_Scheduler_NonIdentity_Migration.sql` — converts existing ApprovalBatchID and SchedulerSectionLog.ID identity columns to non-identity columns while preserving rows. Run after the ApprovalBatch Void and scheduler tables exist.
15. `Database/StandardInspection_ApprovalBatch_ScheduledProfitCenter.sql` — scheduled ProfitCenter batch procedure, the per-Chief token table `PIP_T_Inspection_ApprovalBatchApproverToken`, and the token-based email approval procedure. Run after the ApprovalBatch non-identity migration because the token table has a foreign key to the batch header.
16. `Database/InspectionScheduledChiefBatch_FailureNotification.sql` — creates the optional failure-notification COMVAL record.
17. `Database/InspectionScheduledChiefBatch_HmacSecret.sql` — creates the HMAC secret COMVAL record.
18. `Database/InspectionScheduledChiefBatch_TestDate.sql` — creates the optional test ApprovedDate COMVAL record; it is seeded inactive (`IsDelete=1`).
19. `Database/InspectionScheduledChiefBatch_AllowedIPs.sql` — creates the optional scheduler source IP allow-list COMVAL record; it is seeded active with an empty Description (no IP restriction until populated).
20. `Database/InspectionSyncUploadEnabled_ComVal.sql` — creates the inspection pending-sync upload enable/maintenance switch; it is seeded active with Description=`FALSE`.

The three sync procedures above are adapted to the existing `InspectionResultID` / `PIP_T_InspectionResultValue.InspectionResultID` relationship used by the current `main` code. They do not deploy or migrate the newer SeqNo/composite-key table structure. Do not run the repeat-branch result composite-key migration or repeatable transaction-schema scripts against this main-branch database.

## Application and Windows Task Scheduler deployment

- Deploy the current `Login.aspx.cs`, `Secure/inspection.aspx.cs`, and `JSCus/inspection.js` from `main`.
- Merge only the required existing application settings into the live `Web.config`; do not overwrite production database or SMTP settings. Scheduler HMAC and test ApprovedDate are read from COMVAL, not Web.config. Inspection sync upload switch: AppID=`INSPEC`, CommonGroup=`Scheduler`, ID=`INSPECTION_SYNC_UPLOAD_ENABLED`, Description=`TRUE` or `FALSE`. Set `TRUE` to enable pending inspection uploads and `FALSE` (or a missing/inactive COMVAL row) to block them during maintenance. The application reads this COMVAL on every request, so changes take effect immediately. The authorized local test workstation `192.168.23.128` remains exempt when the switch is disabled. If COMVAL cannot be read, uploads are blocked for other clients. Run `Database/InspectionSyncUploadEnabled_ComVal.sql` to seed the row; it is initially seeded as `FALSE`.
- Confirm NIK `sa` is an active INSPEC administrator.
- Confirm the Section's `PIP_M_Section.ProfitCenterNo` maps to the intended Chief role: PENG → CHIEF_ENG, PSEC → CHIEF_SEC, PHKP → CHIEF_HK.
- Confirm the relevant `EmailApproval` COMVALs and the single `AutoEmail` sender configuration are active. Every configured Chief recipient must have a valid email address; the send operation fails as a whole rather than silently emailing only a subset.
- Configure failure-notification recipients in `SysWebCommonValue`: AppID=`INSPEC`, CommonGroup=`Scheduler`, ID=`CHIEF_BATCH_FAILURE_NOTIFY`, Description=`NIK` (multiple NIKs may be separated by semicolons). The new SQL script seeds this COMVAL with a blank Description; update it with the actual NIK. Failure notices use the existing `AutoEmail` sender and SMTP settings.
- Optional test-date override: AppID=`INSPEC`, CommonGroup=`Scheduler`, ID=`CHIEF_BATCH_TEST_APPROVED_DATE`, Description=`yyyy-MM-dd`. When this COMVAL is missing or `IsDelete=1`, the scheduler automatically uses yesterday (H-1). When active, it uses the configured date, but the override is rejected if `DB_Name=MULIA`. The inspection query always requires `IsApproved=1` and the other normal eligibility filters. Set `IsDelete=1` after testing to return to normal H-1 operation.
- Optional scheduler source IP allow-list: AppID=`INSPEC`, CommonGroup=`Scheduler`, ID=`CHIEF_BATCH_ALLOWED_IPS`, Description=the source IP address(es) observed by IIS, separated by comma or semicolon. Requests from other IPs are rejected. Missing row, blank Description, or `IsDelete=1` disables only IP filtering; HTTPS, HMAC signature, timestamp, and one-time nonce validation remain mandatory. Use the public/NAT egress IP actually seen by IIS, not an assumed private server IP. The value is read from COMVAL on every request.
- Configure the IIS/Windows Server that will run the daily task with `RunScheduledChiefBatch.ps1` and `Prepare_INSPEC_SchedulerSecret.ps1`. The HMAC secret is stored in COMVAL: AppID=`INSPEC`, CommonGroup=`Scheduler`, ID=`CHIEF_BATCH_HMAC_SECRET`, Description=the generated Base64 secret. The gateway reads this COMVAL on each request; `Web.config` no longer contains the HMAC secret. The optional test ApprovedDate is also stored in COMVAL, not Web.config.
- First run `Database/InspectionScheduledChiefBatch_HmacSecret.sql` against the INSPEC database to seed the COMVAL row. On the IIS server, sign in as the exact Windows account configured for Task Scheduler and open PowerShell under that account. Run:
  `powershell.exe -NoProfile -ExecutionPolicy Bypass -File "C:\INSPEC-Scheduler\Prepare_INSPEC_SchedulerSecret.ps1" -SecretFile "C:\INSPEC-Scheduler\scheduler-secret.dpapi"`
  The script creates a cryptographically random 256-bit secret, writes the DPAPI-protected file, and prints the secret once. Copy that value into the `Description` column of the COMVAL row using the UPDATE statement at the bottom of `Database/InspectionScheduledChiefBatch_HmacSecret.sql`. Do not put the value in Web.config, a script argument, source control, transcript, or log. Do not share the DPAPI file with another Windows account.
- If the HMAC secret is intentionally rotated, generate a new DPAPI file with `-Force`, update COMVAL with the newly printed value, and ensure the task uses that new file. The old secret/file pair will no longer authenticate requests after COMVAL is updated.
- In Task Scheduler, use the same Windows account that generated the DPAPI file, select **Run whether user is logged on or not**, and provide the account password so its user profile is available for DPAPI. Grant it read access to the secret file and script folder, plus Modify access to the `Logs` folder. Do not use `SYSTEM` unless the file was generated under `SYSTEM`.
- Configure Windows Task Scheduler to run daily at 06:00 server-local time. Action: `powershell.exe`; arguments: `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "C:\INSPEC-Scheduler\RunScheduledChiefBatch.ps1" -Url "https://YOUR-HOST/Login.aspx?task=scheduledChiefBatch" -SecretFile "C:\INSPEC-Scheduler\scheduler-secret.dpapi"`; Start in: `C:\INSPEC-Scheduler`. Replace the URL and paths with the actual deployment values.
- The runner automatically creates `Logs\Scheduler-yyyyMMdd.log` beside its configured log directory (default: `Logs` under the script folder). Each run records start/end time, machine/account, endpoint, HTTP status, INSPEC response, success/partial/failure status, and exception details. The HMAC secret and signature are never written to the log. A non-zero process exit code is returned for failures and PARTIAL results.
- Set the task to run whether the user is logged on or not, with an account that can read the DPAPI secret file and write to the script/log folders. Configure the task not to start a new instance if the previous run is still running.
- The scheduler gateway accepts authenticated HTTPS POST only; a browser GET is not a valid test.
- SQL Agent and SQL Server date boundaries use the database host's local clock (`GETDATE()`). Verify the SQL Server host is configured to Jakarta time (UTC+7); otherwise the 06:00 job and prior-day ApprovedDate window will not represent 06:00 WIB / yesterday WIB.
- `PIP_T_InspectionApprovalHistory.ApprovalEventID` is a non-IDENTITY `BIGINT`. New IDs use `MAX(ApprovalEventID)+1` while holding `TABLOCKX,HOLDLOCK` on the history table in the same transaction as the insert. Multi-row batch inserts reserve a contiguous range using `ROW_NUMBER()` while that lock is held. This serializes writers and prevents duplicate IDs without a separate sequence table. Existing ApprovalEventID values are preserved and the EmailOutbox foreign key remains active. The separate `PIP_T_InspectionEmailOutbox.EmailOutboxID` identity column is unchanged.
- Batch creation commits before SMTP delivery. `ApprovalBatchID` is a non-IDENTITY `BIGINT` allocated using `MAX(ApprovalBatchID)+1` under a transaction and table lock; `INSPEC_SchedulerSectionLog.ID` follows the same pattern. The transaction and `ApprovalBatchID IS NULL` guard prevent duplicate batches, while the scheduler lock prevents concurrent scheduled runs. Email/report failures are recorded as `FAILED` with the technical error and attempt count; the batch remains Pending and is not automatically re-enqueued. One consolidated failure notice is sent to the configured NIK recipient(s), with ProfitCenter, Section/departemen, batch number, failure stage, and original error message. Previously failed scheduler batches created by `sa` are also picked up once when `FailureNoticeSentDate` is still NULL; successful notice delivery stamps that field to prevent duplicate alerts. There is deliberately no automatic SMTP retry to Chief because a timeout can occur after the mail server accepted the message, and blind retry could send duplicate Chief emails.

## Testing checklist

1. Submit an ordinary STANDARD inspection, approve/void it, and verify each ApprovalHistory row receives a unique increasing ApprovalEventID and any linked EmailOutbox.ApprovalEventID resolves to that row.
2. Submit and approve a BATCH/INSPECT (Lightning) inspection, including a workflow with skipped Chief stages; verify all history events have unique ApprovalEventID values.
3. Run concurrent approval/submit operations against different inspections and verify no duplicate ApprovalEventID or FK failures occur.
4. Manual SPV Send to Chief with more than 200 approved inspections from one Section/date, including STANDARD and BATCH/PARAM. Confirm one combined batch, the existing single login-gated email to the configured Chief recipients, and no XLSX attachments.
6. Trigger the SQL Agent job manually with prior-day approved test data. For example, ApprovedDate on 1 December is selected by a run on 2 December.
7. Put more than 200 eligible rows in one ProfitCenter/date across multiple Sections, including multiple InspectionTypeCodes and both STANDARD and BATCH/PARAM. Confirm exactly one ProfitCenter batch and one separate email per configured Chief, each with the two scheduled links; Download Reports must contain all XLSX files in one ZIP.
8. Confirm a Chief mapped to multiple Sections receives one individualized email per ProfitCenter/date group, not one email per Section; each Chief NIK in the same ProfitCenter receives a different approval token.
9. Confirm every configured Chief receives a separate email and a different approval token for the same batch. Open one approval link and verify ApprovalBatch.ApprovedBy contains that link owner's NIK. Confirm the other Chief's link is rejected after the batch is approved, and a second click on the first link is also rejected. Confirm Download Reports still returns one ZIP with all XLSX files.
10. Configure a valid failure-notification NIK. Trigger a controlled report/email failure and confirm one notification email identifies ProfitCenter, Section/departemen, BatchNo, failure stage, and the original error message.
11. Confirm a previously failed scheduler batch with `FailureNoticeSentDate IS NULL` is included on the next scheduler run, and that successful notice delivery stamps `FailureNoticeSentDate` so the same batch is not notified again.
12. In another Pending batch, Void one selected inspection and then Void the remaining rows. Confirm partial Void leaves the remaining rows Pending and full Void changes the batch to VOID; the fully voided batch remains visible in history with zero inspections and no empty report-preview action.
13. Verify each voided row has `Status='DRAFT'`, `IsApproved1=0`, the Chief actor/time in `Approved1By` and `Approved1Date`, and the Chief remark in `ReasonVoid1`.
14. Sync/refresh as the technician. Confirm the returned inspection appears once as DRAFT, retains its checklist/photos, and can be corrected and submitted again.
15. Review `INSPEC_SchedulerRunLog` and `INSPEC_SchedulerSectionLog` for counts and failed ProfitCenter/email. Each scheduler log row represents one ProfitCenter/date group; its `SectionID` field contains the `PC:<ProfitCenterNo>` key.
