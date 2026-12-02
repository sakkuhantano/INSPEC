# INSPEC Chief Approval Batch — Deployment and Test Notes

## Final batch behavior

- The daily scheduler runs at 06:00 server-local time and selects eligible inspections whose `ApprovedDate` falls on the previous calendar day.
- Grouping is by `CompanyID + LocationID + SectionID + ApprovedDate` only. A Section's eligible STANDARD and BATCH/PARAM inspections are combined into one ApprovalBatch; BATCH/INSPECT (Lightning) remains on its dedicated workflow.
- One Section/date group produces one ApprovalBatch and, when Chief email notification is enabled for either included workflow, one email. There is no 200-transaction cap; all eligible IDs in that group are passed to the SQL procedure.
- XLSX reports remain separated by `InspectionTypeCode` and are generated on demand from the Chief page, so report generation does not block the notification email. The email has no attachments and contains one deep link to the Chief batch detail page. Snapshot filenames include a signature of current batch membership, so a partial Void causes the next preview to generate XLSX for the remaining inspections rather than reusing a stale pre-Void report.
- From that page the Chief can preview/download the XLSX reports, approve the full batch, void selected rows, or void the full batch. Void requires a remark.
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
2. `Database/spUTL_PIP_T_Inspection_Sync.sql` — standard sync procedure.
3. `Database/spUTL_PIP_T_Inspection_Batch_Sync.sql` — BATCH/PARAM sync procedure.
4. `Database/InspectionApproval_Workflow_Procedures.sql` — workflow submit/approval procedures required by the sync path (run if not already deployed).
5. `Database/LightningInspection_Sync_Procedure.sql` — dedicated BATCH/INSPECT sync procedure.
6. `Database/InspectionApproval_ComVal_EmailHelper.sql` — required email-enable and Section-to-Chief helper functions (run if not already deployed).
7. `Database/StandardInspection_ApprovalBatch.sql` — batch header and Create/Approve procedures.
8. `Database/StandardInspection_ApprovalBatch_Void.sql` — partial/full Void procedure and VOID status.
9. `Database/InspectionScheduledChiefBatch.sql` — scheduler nonce, lock, and run-log objects.

The three sync procedures above are adapted to the existing `InspectionResultID` / `PIP_T_InspectionResultValue.InspectionResultID` relationship used by the current `main` code. They do not deploy or migrate the newer SeqNo/composite-key table structure. Do not run the repeat-branch result composite-key migration or repeatable transaction-schema scripts against this main-branch database.

## Application and SQL Agent deployment

- Deploy the current `Login.aspx.cs`, `Secure/inspection.aspx.cs`, and `JSCus/inspection.js` from `main`.
- Merge only the scheduler appSettings into the live `Web.config`; do not overwrite production database or SMTP settings. Set `InspectionSyncUploadEnabled=true` in the testing environment before manual/scheduled batch tests. Both send paths now honor this switch; keep it disabled on production if that is the intended safeguard.
- Confirm NIK `sa` is an active INSPEC administrator.
- Confirm the Section's `PIP_M_Section.ProfitCenterNo` maps to the intended Chief role: PENG → CHIEF_ENG, PSEC → CHIEF_SEC, PHKP → CHIEF_HK.
- Confirm the relevant `EmailApproval` COMVALs and the single `AutoEmail` sender configuration are active. Every configured Chief recipient must have a valid email address; the send operation fails as a whole rather than silently emailing only a subset.
- Configure the SQL Agent host with `RunScheduledChiefBatch.ps1` and `Prepare_INSPEC_SchedulerSecret.ps1`. Run secret preparation under the SQL Agent service/proxy account that will execute the CmdExec step.
- Edit the HTTPS endpoint and local file paths in `Create_INSPEC_ScheduledChiefBatch_AgentJob.sql`, then execute it in `msdb`. The job is configured for daily 06:00 server-local time.
- The scheduler gateway accepts authenticated HTTPS POST only; a browser GET is not a valid test.
- SQL Agent and SQL Server date boundaries use the database host's local clock (`GETDATE()`). Verify the SQL Server host is configured to Jakarta time (UTC+7); otherwise the 06:00 job and prior-day ApprovedDate window will not represent 06:00 WIB / yesterday WIB.
- Batch creation commits before SMTP delivery. The transaction and `ApprovalBatchID IS NULL` guard prevent duplicate batches, while the scheduler lock prevents concurrent scheduled runs. Email failures are recorded as `FAILED` with the technical error and attempt count; the batch remains Pending and is not automatically re-enqueued. There is deliberately no automatic SMTP retry because a timeout can occur after the mail server accepted the message, and blind retry could send duplicate emails. Review failed batches in the Chief batch queue and handle notification recovery explicitly.

## Testing checklist

1. Manual SPV Send to Chief with more than 200 approved inspections from one Section/date, including STANDARD and BATCH/PARAM. Confirm one combined batch, one email, no XLSX attachments, and one email link.
2. Trigger the SQL Agent job manually with prior-day approved test data. For example, ApprovedDate on 1 December is selected by a run on 2 December.
3. Put more than 200 eligible rows in one Section/date, including multiple InspectionTypeCodes and both STANDARD and BATCH/PARAM. Confirm exactly one combined batch and one email for that Section/date.
4. Confirm a Chief mapped to multiple Sections receives one email per Section, not one email per batch chunk.
5. Open the email link as the mapped Chief. Confirm the link opens the correct batch detail; preview/download reports; approve one test batch.
6. In another Pending batch, Void one selected inspection and then Void the remaining rows. Confirm partial Void leaves the remaining rows Pending and full Void changes the batch to VOID; the fully voided batch remains visible in history with zero inspections and no empty report-preview action.
7. Verify each voided row has `Status='DRAFT'`, `IsApproved1=0`, the Chief actor/time in `Approved1By` and `Approved1Date`, and the Chief remark in `ReasonVoid1`.
8. Sync/refresh as the technician. Confirm the returned inspection appears once as DRAFT, retains its checklist/photos, and can be corrected and submitted again.
9. Review `INSPEC_SchedulerRunLog` and `INSPEC_SchedulerSectionLog` for counts and any failed Section/email. Each section log row represents one combined Section/date batch.
