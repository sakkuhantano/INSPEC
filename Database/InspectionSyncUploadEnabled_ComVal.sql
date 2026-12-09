/*
  INSPEC inspection pending-sync upload enable/maintenance switch.

  Key:
    AppID       = INSPEC
    CommonGroup = Scheduler
    ID          = INSPECTION_SYNC_UPLOAD_ENABLED
    Description = TRUE  -> allow pending inspection uploads
                  FALSE -> block inspection sync, approval/void writes, and guarded procedures

  Missing/inactive COMVAL or an unreadable COMVAL fails closed (disabled).
  There is no IP exception: FALSE blocks all clients and guarded direct stored-procedure calls.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID('dbo.SysWebCommonValue','U') IS NULL
BEGIN
    RAISERROR('dbo.SysWebCommonValue is required for INSPEC inspection sync upload configuration.',16,1);
    RETURN;
END;
GO

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.SysWebCommonValue
    WHERE AppID='INSPEC'
      AND CommonGroup='Scheduler'
      AND ID='INSPECTION_SYNC_UPLOAD_ENABLED'
)
BEGIN
    INSERT dbo.SysWebCommonValue
    (
        AppID,ID,Description,CommonGroup,GroupDescription,IsDelete,IsSystem,
        EntryUser,EntryDate,UpdateUser,UpdateDate
    )
    VALUES
    (
        'INSPEC','INSPECTION_SYNC_UPLOAD_ENABLED','FALSE',
        'Scheduler','INSPEC Inspection Sync Upload Enable Switch',
        0,0,'SYSTEM',GETDATE(),'SYSTEM',GETDATE()
    );
END;
GO

/*
  Enable uploads:
  UPDATE dbo.SysWebCommonValue
     SET Description='TRUE',
         IsDelete=0,
         UpdateUser='SYSTEM',
         UpdateDate=GETDATE()
   WHERE AppID='INSPEC'
     AND CommonGroup='Scheduler'
     AND ID='INSPECTION_SYNC_UPLOAD_ENABLED';

  Disable inspection writes for maintenance:
  UPDATE dbo.SysWebCommonValue
     SET Description='FALSE',
         IsDelete=0,
         UpdateUser='SYSTEM',
         UpdateDate=GETDATE()
   WHERE AppID='INSPEC'
     AND CommonGroup='Scheduler'
     AND ID='INSPECTION_SYNC_UPLOAD_ENABLED';
*/
