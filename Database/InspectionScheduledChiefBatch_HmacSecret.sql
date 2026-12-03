/*
  INSPEC Scheduled Chief Batch HMAC secret COMVAL.

  Key:
    AppID       = INSPEC
    CommonGroup = Scheduler
    ID          = CHIEF_BATCH_HMAC_SECRET
    Description = 256-bit Base64 HMAC secret generated on the IIS/Task Scheduler server.

  Run this script first to seed the configuration row. Then run
  Prepare_INSPEC_SchedulerSecret.ps1 on the IIS server and copy its one-time
  output into Description using the UPDATE statement shown at the end.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID('dbo.SysWebCommonValue','U') IS NULL
BEGIN
    RAISERROR('dbo.SysWebCommonValue is required for INSPEC scheduler HMAC configuration.',16,1);
    RETURN;
END;
GO

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.SysWebCommonValue
    WHERE AppID='INSPEC'
      AND CommonGroup='Scheduler'
      AND ID='CHIEF_BATCH_HMAC_SECRET'
)
BEGIN
    INSERT dbo.SysWebCommonValue
    (
        AppID,ID,Description,CommonGroup,GroupDescription,IsDelete,IsSystem,
        EntryUser,EntryDate,UpdateUser,UpdateDate
    )
    VALUES
    (
        'INSPEC','CHIEF_BATCH_HMAC_SECRET','',
        'Scheduler','INSPEC Scheduled Chief Batch HMAC Secret',
        0,0,'SYSTEM',GETDATE(),'SYSTEM',GETDATE()
    );
END;
GO

/*
  After generating the secret on the IIS server, replace the placeholder below
  with the one-time Base64 value printed by Prepare_INSPEC_SchedulerSecret.ps1.

  UPDATE dbo.SysWebCommonValue
     SET Description='PASTE_GENERATED_SECRET_HERE',
         IsDelete=0,
         UpdateUser='SYSTEM',
         UpdateDate=GETDATE()
   WHERE AppID='INSPEC'
     AND CommonGroup='Scheduler'
     AND ID='CHIEF_BATCH_HMAC_SECRET';
*/
