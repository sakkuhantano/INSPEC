/*
  Optional recipient configuration for Scheduled Chief Batch failure notices.

  COMVAL key:
    AppID        = INSPEC
    CommonGroup  = Scheduler
    ID           = CHIEF_BATCH_FAILURE_NOTIFY
    Description  = EmployeeID list separated by semicolons

  Example after deployment:
    UPDATE dbo.SysWebCommonValue
       SET Description='xxxxx', IsDelete=0,
           UpdateUser='SYSTEM', UpdateDate=GETDATE()
     WHERE AppID='INSPEC'
       AND CommonGroup='Scheduler'
       AND ID='CHIEF_BATCH_FAILURE_NOTIFY';

  Multiple recipients can be entered as: xxxxx;yyyyy
  The record is seeded with an empty Description so no placeholder NIK is emailed.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID('dbo.SysWebCommonValue','U') IS NULL
BEGIN
    RAISERROR('dbo.SysWebCommonValue is required for Scheduled Chief failure notification configuration.',16,1);
    RETURN;
END;
GO

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.SysWebCommonValue
    WHERE AppID='INSPEC'
      AND CommonGroup='Scheduler'
      AND ID='CHIEF_BATCH_FAILURE_NOTIFY'
)
BEGIN
    INSERT dbo.SysWebCommonValue
    (
        AppID,ID,Description,CommonGroup,GroupDescription,IsDelete,IsSystem,
        EntryUser,EntryDate,UpdateUser,UpdateDate
    )
    VALUES
    (
        'INSPEC','CHIEF_BATCH_FAILURE_NOTIFY','',
        'Scheduler','INSPEC Scheduled Chief Batch Failure Notification',
        0,0,'SYSTEM',GETDATE(),'SYSTEM',GETDATE()
    );
END;
GO
