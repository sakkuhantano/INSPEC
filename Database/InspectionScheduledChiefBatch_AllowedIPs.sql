/*
  INSPEC Scheduler source IP allow-list COMVAL.

  Key:
    AppID       = INSPEC
    CommonGroup = Scheduler
    ID          = CHIEF_BATCH_ALLOWED_IPS
    Description = Comma- or semicolon-separated source IP addresses allowed
                  to call Login.aspx?task=scheduledChiefBatch.

  Empty Description, missing row, or IsDelete=1 disables IP filtering,
  preserving the previous optional allow-list behavior.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID('dbo.SysWebCommonValue','U') IS NULL
BEGIN
    RAISERROR('dbo.SysWebCommonValue is required for scheduler IP allow-list configuration.',16,1);
    RETURN;
END;
GO

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.SysWebCommonValue
    WHERE AppID='INSPEC'
      AND CommonGroup='Scheduler'
      AND ID='CHIEF_BATCH_ALLOWED_IPS'
)
BEGIN
    INSERT dbo.SysWebCommonValue
    (
        AppID,ID,Description,CommonGroup,GroupDescription,IsDelete,IsSystem,
        EntryUser,EntryDate,UpdateUser,UpdateDate
    )
    VALUES
    (
        'INSPEC','CHIEF_BATCH_ALLOWED_IPS','',
        'Scheduler','INSPEC Scheduled Chief Batch Allowed Source IPs',
        0,0,'SYSTEM',GETDATE(),'SYSTEM',GETDATE()
    );
END;
GO

/*
  Configure the actual source IP address that IIS sees for the scheduler POST.
  Use comma or semicolon to separate multiple IPs.

  UPDATE dbo.SysWebCommonValue
     SET Description='203.0.113.10;203.0.113.11',
         IsDelete=0,
         UpdateUser='SYSTEM',
         UpdateDate=GETDATE()
   WHERE AppID='INSPEC'
     AND CommonGroup='Scheduler'
     AND ID='CHIEF_BATCH_ALLOWED_IPS';

  Disable IP filtering (HMAC authentication and HTTPS remain mandatory):
  UPDATE dbo.SysWebCommonValue
     SET IsDelete=1,
         UpdateUser='SYSTEM',
         UpdateDate=GETDATE()
   WHERE AppID='INSPEC'
     AND CommonGroup='Scheduler'
     AND ID='CHIEF_BATCH_ALLOWED_IPS';
*/
