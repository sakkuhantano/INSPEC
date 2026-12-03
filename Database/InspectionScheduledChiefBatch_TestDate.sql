/*
  Optional TEST ONLY ApprovedDate override for Scheduled Chief Batch.

  COMVAL key:
    AppID       = INSPEC
    CommonGroup = Scheduler
    ID          = CHIEF_BATCH_TEST_APPROVED_DATE
    Description = yyyy-MM-dd

  If the COMVAL row does not exist, or IsDelete=1, scheduler uses the
  previous calendar date (H-1). IsApproved=1 remains mandatory in both modes.
  This override is rejected when Web.config DB_Name is MULIA.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID('dbo.SysWebCommonValue','U') IS NULL
BEGIN
    RAISERROR('dbo.SysWebCommonValue is required for scheduler test-date configuration.',16,1);
    RETURN;
END;
GO

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.SysWebCommonValue
    WHERE AppID='INSPEC'
      AND CommonGroup='Scheduler'
      AND ID='CHIEF_BATCH_TEST_APPROVED_DATE'
)
BEGIN
    INSERT dbo.SysWebCommonValue
    (
        AppID,ID,Description,CommonGroup,GroupDescription,IsDelete,IsSystem,
        EntryUser,EntryDate,UpdateUser,UpdateDate
    )
    VALUES
    (
        'INSPEC','CHIEF_BATCH_TEST_APPROVED_DATE','',
        'Scheduler','INSPEC Scheduled Chief Batch Test ApprovedDate',
        1,0,'SYSTEM',GETDATE(),'SYSTEM',GETDATE()
    );
END;
GO

/*
  Enable a test date (testing database only):
  UPDATE dbo.SysWebCommonValue
     SET Description='2026-12-01',
         IsDelete=0,
         UpdateUser='SYSTEM',
         UpdateDate=GETDATE()
   WHERE AppID='INSPEC'
     AND CommonGroup='Scheduler'
     AND ID='CHIEF_BATCH_TEST_APPROVED_DATE';

  Return to normal H-1 behavior:
  UPDATE dbo.SysWebCommonValue
     SET IsDelete=1,
         UpdateUser='SYSTEM',
         UpdateDate=GETDATE()
   WHERE AppID='INSPEC'
     AND CommonGroup='Scheduler'
     AND ID='CHIEF_BATCH_TEST_APPROVED_DATE';
*/
