/*
    INSPEC Scheduler source IP allow-list COMVAL.

    Description:
      Comma- or semicolon-separated source IP addresses allowed to call
      Login.aspx?task=scheduledChiefBatch.

    Empty Description, missing row, or IsDelete=1 disables IP filtering
    (same optional behavior as the former blank Web.config setting).

    Example:
      203.0.113.10
      203.0.113.10;203.0.113.11
*/
IF NOT EXISTS (
    SELECT 1
    FROM dbo.SysWebCommonValue
    WHERE AppID = 'INSPEC'
      AND CommonGroup = 'Scheduler'
      AND ID = 'CHIEF_BATCH_ALLOWED_IPS'
)
BEGIN
    INSERT dbo.SysWebCommonValue
        (AppID, CommonGroup, ID, Description, IsDelete, CreateUser, CreateDate, UpdateUser, UpdateDate)
    VALUES
        ('INSPEC', 'Scheduler', 'CHIEF_BATCH_ALLOWED_IPS', '', 0, 'SYSTEM', GETDATE(), 'SYSTEM', GETDATE());
END
GO

-- Configure the actual public source IP seen by IIS.
-- Multiple IPs may be separated by comma or semicolon.
UPDATE dbo.SysWebCommonValue
SET Description = '203.0.113.10',
    IsDelete = 0,
    UpdateUser = 'SYSTEM',
    UpdateDate = GETDATE()
WHERE AppID = 'INSPEC'
  AND CommonGroup = 'Scheduler'
  AND ID = 'CHIEF_BATCH_ALLOWED_IPS';

-- To disable IP filtering temporarily:
-- UPDATE dbo.SysWebCommonValue
-- SET IsDelete = 1, UpdateUser = 'SYSTEM', UpdateDate = GETDATE()
-- WHERE AppID = 'INSPEC' AND CommonGroup = 'Scheduler'
--   AND ID = 'CHIEF_BATCH_ALLOWED_IPS';
