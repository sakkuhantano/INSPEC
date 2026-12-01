# INSPEC Inspection Result Composite Key and Approval Batch Number

## Database deployment order

This change is SQL Server 2008 compatible.

1. Take a database backup and pause inspection sync traffic while changing the result-table keys.
2. Ensure the current repeatable-inspection schema is deployed. `Database/repeatable_inspection_schema.sql` supports both the legacy result key and the new composite key.
3. Run `Database/InspectionResult_CompositeKey_Migration.sql`. It:
   - Ensures the point-transaction relationship exists for point-based BATCH results.
   - Assigns a contiguous `SeqNo` within each `InspectionID`.
   - Copies the parent `InspectionID/SeqNo` relationship to existing result-value rows.
   - Verifies parent uniqueness and child-value references.
   - Replaces the surrogate-key primary/foreign keys with composite keys.
   - Removes `InspectionResultID` from both transaction tables.
   - Stops rather than dropping the legacy key if an unrecognized table still references it.
4. If the BATCH transaction migration has not previously been deployed, run `database/inspection_batch_transaction_migration.sql` after the composite-key migration. Then deploy/reapply the current sync procedures:
   - `Database/spUTL_PIP_T_Inspection_Sync.sql`
   - `Database/spUTL_PIP_T_Inspection_Batch_Sync.sql`
   - `Database/LightningInspection_Sync_Procedure.sql`
5. Run `Database/StandardInspection_ApprovalBatch.sql`. It adds/backfills `BatchNo`, enforces uniqueness, and updates batch creation to allocate the next monthly number.
6. Publish `Secure/inspection.aspx.cs` and `JSCus/inspection.js`.
7. Resume sync traffic and test one STANDARD inspection, one BATCH/PARAM Motor inspection with multiple points, and one REPEAT/OBJECTS checklist before normal operation.

## New inspection result keys

- `PIP_T_InspectionResult`: primary key `(InspectionID, SeqNo)`.
- `PIP_T_InspectionResultValue`: primary key `(InspectionID, SeqNo, ObjectIndex, FieldName)`.
- The value table has a composite foreign key to the result table.
- `SeqNo` is generated from 1 for each synchronized inspection. For point-based inspections, ordering is by submitted client point and checklist item.

## Approval BatchNo

- Format: `YYYYMMxxxx` (10 digits), e.g. `2026120001`.
- The month comes from SQL Server `GETDATE()` when the batch is created.
- The next four-digit suffix is allocated from the latest number in that month.
- A unique index plus `UPDLOCK,HOLDLOCK` on the BatchNo index protects concurrent batch creation.
- `ApprovalBatchID` remains the internal identity key and foreign-key target; `BatchNo` is the human-readable business number.
- No `SysWebAutoNum` or `sp_GetGenerateAutoNumID` is used for Approval BatchNo.
