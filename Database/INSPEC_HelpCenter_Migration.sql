-- INSPEC Help Center: schema + initial migration from the 14 current HelpDocs articles.
-- SQL Server 2008 compatible. No IDENTITY columns; all IDs use MAX(ID)+1 under table locks.
-- Existing media files are NOT copied. This script registers their existing Help URLs only.
SET NOCOUNT ON;

-- Keep databases that already ran the earlier script compatible with the standardized table name.
IF OBJECT_ID(N'dbo.INSPEC_M_DocumentMedia', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.INSPEC_M_HelpDocumentMedia', N'U') IS NULL
BEGIN
    EXEC sp_rename N'dbo.INSPEC_M_DocumentMedia', N'INSPEC_M_HelpDocumentMedia';
END;

IF OBJECT_ID(N'dbo.INSPEC_M_HelpDocument', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.INSPEC_M_HelpDocument
    (
        HelpDocumentID INT NOT NULL CONSTRAINT PK_INSPEC_M_HelpDocument PRIMARY KEY,
        DocumentKey NVARCHAR(255) NOT NULL,
        Title NVARCHAR(250) NOT NULL,
        Category NVARCHAR(50) NOT NULL,
        DisplayOrder INT NOT NULL CONSTRAINT DF_INSPEC_M_HelpDocument_DisplayOrder DEFAULT (0),
        ContentHTML NVARCHAR(MAX) NOT NULL,
        PublishedTitle NVARCHAR(250) NULL,
        PublishedCategory NVARCHAR(50) NULL,
        PublishedDisplayOrder INT NULL,
        PublishedContentHTML NVARCHAR(MAX) NULL,
        PublishedVersionNo INT NULL,
        IsPublished BIT NOT NULL CONSTRAINT DF_INSPEC_M_HelpDocument_IsPublished DEFAULT (0),
        IsActive BIT NOT NULL CONSTRAINT DF_INSPEC_M_HelpDocument_IsActive DEFAULT (1),
        CreatedBy NVARCHAR(50) NOT NULL,
        CreatedDate DATETIME NOT NULL,
        UpdatedBy NVARCHAR(50) NULL,
        UpdatedDate DATETIME NULL,
        PublishedBy NVARCHAR(50) NULL,
        PublishedDate DATETIME NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX UX_INSPEC_M_HelpDocument_DocumentKey ON dbo.INSPEC_M_HelpDocument(DocumentKey);
END;

IF OBJECT_ID(N'dbo.INSPEC_M_HelpDocumentVersion', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.INSPEC_M_HelpDocumentVersion
    (
        HelpDocumentVersionID INT NOT NULL CONSTRAINT PK_INSPEC_M_HelpDocumentVersion PRIMARY KEY,
        HelpDocumentID INT NOT NULL,
        VersionNo INT NOT NULL,
        Title NVARCHAR(250) NOT NULL,
        Category NVARCHAR(50) NOT NULL,
        DisplayOrder INT NOT NULL,
        ContentHTML NVARCHAR(MAX) NOT NULL,
        VersionStatus VARCHAR(10) NOT NULL,
        ChangeRemark NVARCHAR(500) NULL,
        CreatedBy NVARCHAR(50) NOT NULL,
        CreatedDate DATETIME NOT NULL,
        CONSTRAINT FK_INSPEC_M_HelpDocumentVersion_Document FOREIGN KEY(HelpDocumentID) REFERENCES dbo.INSPEC_M_HelpDocument(HelpDocumentID),
        CONSTRAINT UQ_INSPEC_M_HelpDocumentVersion_Document_Version UNIQUE(HelpDocumentID, VersionNo)
    );
END;

IF OBJECT_ID(N'dbo.INSPEC_M_HelpDocumentMedia', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.INSPEC_M_HelpDocumentMedia
    (
        DocumentMediaID INT NOT NULL CONSTRAINT PK_INSPEC_M_HelpDocumentMedia PRIMARY KEY,
        MediaType VARCHAR(10) NOT NULL,
        MediaName NVARCHAR(255) NOT NULL,
        MediaFileName NVARCHAR(255) NULL,
        MediaPath NVARCHAR(1000) NULL,
        MediaURL NVARCHAR(2000) NULL,
        ContentType NVARCHAR(150) NULL,
        FileSize BIGINT NULL,
        MediaHash VARBINARY(32) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_INSPEC_M_HelpDocumentMedia_IsActive DEFAULT (1),
        CreatedBy NVARCHAR(50) NOT NULL,
        CreatedDate DATETIME NOT NULL,
        CONSTRAINT CK_INSPEC_M_HelpDocumentMedia_MediaType CHECK (MediaType IN ('IMAGE','VIDEO'))
    );
END;

BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @NextID INT, @MediaID INT, @DocumentID INT, @VersionID INT;
    DECLARE @Media_M002 INT;
    DECLARE @Media_M003 INT;
    DECLARE @Media_M004 INT;
    DECLARE @Media_M005 INT;
    DECLARE @Media_M006 INT;
    DECLARE @Media_M007 INT;
    DECLARE @Media_M008 INT;
    DECLARE @Media_M009 INT;
    DECLARE @Media_M010 INT;
    DECLARE @Media_M011 INT;
    DECLARE @Media_M012 INT;
    DECLARE @Media_M013 INT;
    DECLARE @Media_M014 INT;
    DECLARE @Media_M015 INT;
    DECLARE @Media_M016 INT;
    DECLARE @Media_M017 INT;
    DECLARE @Media_M018 INT;
    DECLARE @Media_M019 INT;
    DECLARE @Media_M020 INT;
    DECLARE @Media_M021 INT;
    DECLARE @Media_M022 INT;
    DECLARE @Media_M023 INT;
    DECLARE @Media_M024 INT;
    DECLARE @Media_M025 INT;
    DECLARE @Media_M026 INT;
    DECLARE @Media_M027 INT;
    DECLARE @Media_M028 INT;
    DECLARE @Media_M029 INT;
    DECLARE @Media_M030 INT;
    DECLARE @Media_M031 INT;
    DECLARE @Media_M032 INT;
    DECLARE @Media_M033 INT;
    DECLARE @Media_M034 INT;
    DECLARE @Media_M035 INT;
    DECLARE @Media_M036 INT;

    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-login-desktop.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-login-desktop',N'ui-login-desktop.svg',N'INSPEC\Help\Images\ui-login-desktop.svg',N'/ToolsLib/INSPEC/Help/Images/ui-login-desktop.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M002=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-login-desktop.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-login-mobile.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-login-mobile',N'ui-login-mobile.svg',N'INSPEC\Help\Images\ui-login-mobile.svg',N'/ToolsLib/INSPEC/Help/Images/ui-login-mobile.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M003=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-login-mobile.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-dashboard-sa-example.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-dashboard-sa-example',N'ui-dashboard-sa-example.svg',N'INSPEC\Help\Images\ui-dashboard-sa-example.svg',N'/ToolsLib/INSPEC/Help/Images/ui-dashboard-sa-example.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M004=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-dashboard-sa-example.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-records.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-inspection-records',N'ui-inspection-records.svg',N'INSPEC\Help\Images\ui-inspection-records.svg',N'/ToolsLib/INSPEC/Help/Images/ui-inspection-records.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M005=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-records.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-entry.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-inspection-entry',N'ui-inspection-entry.svg',N'INSPEC\Help\Images\ui-inspection-entry.svg',N'/ToolsLib/INSPEC/Help/Images/ui-inspection-entry.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M006=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-entry.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-param-hksa.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-inspection-param-hksa',N'ui-inspection-param-hksa.svg',N'INSPEC\Help\Images\ui-inspection-param-hksa.svg',N'/ToolsLib/INSPEC/Help/Images/ui-inspection-param-hksa.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M007=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-param-hksa.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-exception-reason.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-inspection-exception-reason',N'ui-inspection-exception-reason.svg',N'INSPEC\Help\Images\ui-inspection-exception-reason.svg',N'/ToolsLib/INSPEC/Help/Images/ui-inspection-exception-reason.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M008=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-exception-reason.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-before-hksa.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-inspection-before-hksa',N'ui-inspection-before-hksa.svg',N'INSPEC\Help\Images\ui-inspection-before-hksa.svg',N'/ToolsLib/INSPEC/Help/Images/ui-inspection-before-hksa.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M009=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-before-hksa.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-checklist-hksa.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-inspection-checklist-hksa',N'ui-inspection-checklist-hksa.svg',N'INSPEC\Help\Images\ui-inspection-checklist-hksa.svg',N'/ToolsLib/INSPEC/Help/Images/ui-inspection-checklist-hksa.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M010=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-checklist-hksa.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-after-hksa.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-inspection-after-hksa',N'ui-inspection-after-hksa.svg',N'INSPEC\Help\Images\ui-inspection-after-hksa.svg',N'/ToolsLib/INSPEC/Help/Images/ui-inspection-after-hksa.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M011=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-after-hksa.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-followup-hksa.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-inspection-followup-hksa',N'ui-inspection-followup-hksa.svg',N'INSPEC\Help\Images\ui-inspection-followup-hksa.svg',N'/ToolsLib/INSPEC/Help/Images/ui-inspection-followup-hksa.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M012=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-followup-hksa.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-summary-hksa.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-inspection-summary-hksa',N'ui-inspection-summary-hksa.svg',N'INSPEC\Help\Images\ui-inspection-summary-hksa.svg',N'/ToolsLib/INSPEC/Help/Images/ui-inspection-summary-hksa.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M013=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-summary-hksa.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/hvac-inspection.jpg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'hvac-inspection',N'hvac-inspection.jpg',N'INSPEC\Help\Images\hvac-inspection.jpg',N'/ToolsLib/INSPEC/Help/Images/hvac-inspection.jpg',N'image/jpeg',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M014=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/hvac-inspection.jpg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/electrical-inspection.jpg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'electrical-inspection',N'electrical-inspection.jpg',N'INSPEC\Help\Images\electrical-inspection.jpg',N'/ToolsLib/INSPEC/Help/Images/electrical-inspection.jpg',N'image/jpeg',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M015=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/electrical-inspection.jpg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-sync-progress.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-sync-progress',N'ui-sync-progress.svg',N'INSPEC\Help\Images\ui-sync-progress.svg',N'/ToolsLib/INSPEC/Help/Images/ui-sync-progress.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M016=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-sync-progress.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-spv-approval-sample.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-spv-approval-sample',N'ui-spv-approval-sample.svg',N'INSPEC\Help\Images\ui-spv-approval-sample.svg',N'/ToolsLib/INSPEC/Help/Images/ui-spv-approval-sample.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M017=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-spv-approval-sample.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-spv-approval.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-spv-approval',N'ui-spv-approval.svg',N'INSPEC\Help\Images\ui-spv-approval.svg',N'/ToolsLib/INSPEC/Help/Images/ui-spv-approval.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M018=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-spv-approval.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/spv-field-review.jpg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'spv-field-review',N'spv-field-review.jpg',N'INSPEC\Help\Images\spv-field-review.jpg',N'/ToolsLib/INSPEC/Help/Images/spv-field-review.jpg',N'image/jpeg',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M019=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/spv-field-review.jpg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-spv-approval-send-chief.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-spv-approval-send-chief',N'ui-spv-approval-send-chief.svg',N'INSPEC\Help\Images\ui-spv-approval-send-chief.svg',N'/ToolsLib/INSPEC/Help/Images/ui-spv-approval-send-chief.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M020=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-spv-approval-send-chief.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-chief-approval-email.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-chief-approval-email',N'ui-chief-approval-email.svg',N'INSPEC\Help\Images\ui-chief-approval-email.svg',N'/ToolsLib/INSPEC/Help/Images/ui-chief-approval-email.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M021=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-chief-approval-email.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-chief-batch-sample.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-chief-batch-sample',N'ui-chief-batch-sample.svg',N'INSPEC\Help\Images\ui-chief-batch-sample.svg',N'/ToolsLib/INSPEC/Help/Images/ui-chief-batch-sample.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M022=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-chief-batch-sample.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-chief-batch.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-chief-batch',N'ui-chief-batch.svg',N'INSPEC\Help\Images\ui-chief-batch.svg',N'/ToolsLib/INSPEC/Help/Images/ui-chief-batch.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M023=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-chief-batch.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-chief-outstanding.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-chief-outstanding',N'ui-chief-outstanding.svg',N'INSPEC\Help\Images\ui-chief-outstanding.svg',N'/ToolsLib/INSPEC/Help/Images/ui-chief-outstanding.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M024=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-chief-outstanding.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-workorder.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-workorder',N'ui-workorder.svg',N'INSPEC\Help\Images\ui-workorder.svg',N'/ToolsLib/INSPEC/Help/Images/ui-workorder.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M025=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-workorder.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/pump-inspection.jpg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'pump-inspection',N'pump-inspection.jpg',N'INSPEC\Help\Images\pump-inspection.jpg',N'/ToolsLib/INSPEC/Help/Images/pump-inspection.jpg',N'image/jpeg',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M026=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/pump-inspection.jpg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-daily-log.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-daily-log',N'ui-daily-log.svg',N'INSPEC\Help\Images\ui-daily-log.svg',N'/ToolsLib/INSPEC/Help/Images/ui-daily-log.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M027=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-daily-log.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-meter-reading.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-meter-reading',N'ui-meter-reading.svg',N'INSPEC\Help\Images\ui-meter-reading.svg',N'/ToolsLib/INSPEC/Help/Images/ui-meter-reading.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M028=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-meter-reading.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-motor-desktop.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-inspection-motor-desktop',N'ui-inspection-motor-desktop.svg',N'INSPEC\Help\Images\ui-inspection-motor-desktop.svg',N'/ToolsLib/INSPEC/Help/Images/ui-inspection-motor-desktop.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M029=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-motor-desktop.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-motor-mobile.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-inspection-motor-mobile',N'ui-inspection-motor-mobile.svg',N'INSPEC\Help\Images\ui-inspection-motor-mobile.svg',N'/ToolsLib/INSPEC/Help/Images/ui-inspection-motor-mobile.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M030=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-motor-mobile.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-lighting-inspection.jpg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-lighting-inspection',N'ui-lighting-inspection.jpg',N'INSPEC\Help\Images\ui-lighting-inspection.jpg',N'/ToolsLib/INSPEC/Help/Images/ui-lighting-inspection.jpg',N'image/jpeg',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M031=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-lighting-inspection.jpg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-lighting-status-evidence.jpg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-lighting-status-evidence',N'ui-lighting-status-evidence.jpg',N'INSPEC\Help\Images\ui-lighting-status-evidence.jpg',N'/ToolsLib/INSPEC/Help/Images/ui-lighting-status-evidence.jpg',N'image/jpeg',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M032=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-lighting-status-evidence.jpg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-parking-inspection.jpg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-parking-inspection',N'ui-parking-inspection.jpg',N'INSPEC\Help\Images\ui-parking-inspection.jpg',N'/ToolsLib/INSPEC/Help/Images/ui-parking-inspection.jpg',N'image/jpeg',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M033=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-parking-inspection.jpg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-parking-vehicle-damage.jpg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-parking-vehicle-damage',N'ui-parking-vehicle-damage.jpg',N'INSPEC\Help\Images\ui-parking-vehicle-damage.jpg',N'/ToolsLib/INSPEC/Help/Images/ui-parking-vehicle-damage.jpg',N'image/jpeg',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M034=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-parking-vehicle-damage.jpg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-profile-settings.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-profile-settings',N'ui-profile-settings.svg',N'INSPEC\Help\Images\ui-profile-settings.svg',N'/ToolsLib/INSPEC/Help/Images/ui-profile-settings.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M035=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-profile-settings.svg';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK, HOLDLOCK) WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-checklist.svg')
    BEGIN
        SELECT @NextID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentMedia(DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
        VALUES(@NextID,'IMAGE',N'ui-inspection-checklist',N'ui-inspection-checklist.svg',N'INSPEC\Help\Images\ui-inspection-checklist.svg',N'/ToolsLib/INSPEC/Help/Images/ui-inspection-checklist.svg',N'image/svg+xml',NULL,NULL,1,N'MIGRATION',GETDATE());
    END;
    SELECT @Media_M036=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaURL=N'/ToolsLib/INSPEC/Help/Images/ui-inspection-checklist.svg';

    DECLARE @Html_01 NVARCHAR(MAX);
    SET @Html_01 = CAST(N'<article class="help-article" id="help-basics" data-help-category="basics">
                <div class="help-article-kicker">01 · DASAR</div>
                <h2>Mulai menggunakan INSPEC</h2>
                <p class="help-lead">INSPEC membantu petugas melakukan pemeriksaan, memeriksa hasil pekerjaan, memantau jadwal, dan mengirim hasil pemeriksaan.</p>
                <figure class="help-reconstruction" style="margin:1rem 0 1.2rem;padding:.75rem;border:1px solid var(--bs-border-color);border-radius:.75rem;background:var(--bs-tertiary-bg);overflow:hidden">
  <div style="display:flex;align-items:center;gap:.5rem;flex-wrap:wrap;margin-bottom:.55rem"><span style="font-size:.62rem;font-weight:850;letter-spacing:.1em;color:var(--bs-primary)">ILUSTRASI PENDUKUNG</span><strong style="font-size:.78rem">Teknisi melakukan inspeksi fasilitas gedung</strong><span style="font-size:.65rem;color:var(--bs-secondary-color)">Ilustrasi konseptual</span></div>
  <div style="overflow-x:auto"><svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1120 300" role="img" aria-label="Ilustrasi teknisi inspeksi gedung" style="display:block;width:100%;height:auto;min-width:540px">
<defs><linearGradient id="sky" x2="0" y2="1"><stop stop-color="#e7f2f6"/><stop offset="1" stop-color="#f7fafb"/></linearGradient></defs>
<rect width="1120" height="300" rx="10" fill="url(#sky)"/><rect y="244" width="1120" height="56" fill="#dce6e9"/>
<rect x="620" y="35" width="450" height="210" rx="8" fill="#c8d8df" stroke="#8ca5b2" stroke-width="3"/><rect x="650" y="58" width="390" height="150" fill="#eaf4f7" stroke="#a7bbc4"/>
<rect x="665" y="72" width="48" height="52" rx="3" fill="#8bb6c6"/><rect x="665" y="136" width="48" height="55" rx="3" fill="#8bb6c6"/><rect x="739" y="72" width="48" height="52" rx="3" fill="#8bb6c6"/><rect x="739" y="136" width="48" height="55" rx="3" fill="#8bb6c6"/><rect x="813" y="72" width="48" height="52" rx="3" fill="#8bb6c6"/><rect x="813" y="136" width="48" height="55" rx="3" fill="#8bb6c6"/><rect x="887" y="72" width="48" height="52" rx="3" fill="#8bb6c6"/><rect x="887" y="136" width="48" height="55" rx="3" fill="#8bb6c6"/><rect x="961" y="72" width="48" height="52" rx="3" fill="#8bb6c6"/><rect x="961" y="136" width="48" height="55" rx="3" fill="#8bb6c6"/>
<rect x="50" y="72" width="360" height="172" rx="7" fill="#d0dde2" stroke="#9cb0ba" stroke-width="3"/><rect x="75" y="96" width="310" height="118" fill="#edf4f6" stroke="#afc1c8"/>
<rect x="90" y="110" width="54" height="88" fill="#91b9c8"/><rect x="162" y="110" width="54" height="88" fill="#91b9c8"/><rect x="234" y="110" width="54" height="88" fill="#91b9c8"/><rect x="306" y="110" width="54" height="88" fill="#91b9c8"/>
<rect x="460" y="118" width="118" height="126" rx="6" fill="#839ba6"/><rect x="474" y="132" widt' AS NVARCHAR(MAX)) +
    N'h="90" height="96" rx="3" fill="#d7e2e6"/><circle cx="493" cy="150" r="5" fill="#22a879"/><circle cx="512" cy="150" r="5" fill="#e2ad44"/><path d="M483 177h72M483 190h72M483 203h72" stroke="#879da7" stroke-width="5"/>
<circle cx="548" cy="82" r="25" fill="#f3c99c"/><path d="M522 78q3-35 30-33q23 1 24 30h-54" fill="#f0c84f" stroke="#b38c2e" stroke-width="3"/><path d="M524 81h49" stroke="#fff" stroke-width="5"/>
<path d="M519 112q30-18 58 0l28 96h-112z" fill="#1b4c68"/><path d="M526 126l-16 75M571 126l18 75" stroke="#b7e05b" stroke-width="13"/><path d="M523 140l-25 50 18 10 28-42M574 141l36 37-13 14-43-28" fill="none" stroke="#1b4c68" stroke-width="17" stroke-linecap="round"/>
<rect x="596" y="158" width="66" height="46" rx="5" fill="#263c4b" stroke="#fff" stroke-width="3" transform="rotate(-8 596 158)"/><rect x="604" y="165" width="49" height="31" rx="2" fill="#9ad1dc" transform="rotate(-8 604 165)"/>
<path d="M532 205l-8 39M578 205l20 39" stroke="#193d55" stroke-width="22" stroke-linecap="round"/><path d="M516 244h34M588 244h32" stroke="#263b48" stroke-width="9" stroke-linecap="round"/>
<text x="42" y="32" font-size="15" font-weight="700" fill="#31576a">FACILITY INSPECTION</text><text x="42" y="52" font-size="10" fill="#6e8997">Building systems · Safety · Equipment condition</text>
</svg></div>
  <figcaption style="font-size:.7rem;line-height:1.5;color:var(--bs-secondary-color);margin-top:.55rem">Ilustrasi suasana inspeksi fasilitas: teknisi menggunakan tablet untuk memeriksa panel listrik, HVAC, pompa, dan utilitas gedung. Ini gambar pendukung, bukan tampilan aplikasi.</figcaption>
</figure>
                <div class="help-callout help-callout-info"><i class="bi bi-info-circle-fill"></i><div><strong>Akses berbasis hak pengguna.</strong><br />Tidak semua pengguna melihat menu yang sama. Menu dan data yang dapat dilihat mengikuti hak akses, Company, Location, Section, serta tanggung jawab pengguna.</div></div>
                <h3>Kenali bagian utama layar</h3>
                <ul>
                    <li><strong>Menu samping:</strong> buka melalui tombol bergambar tiga garis di bagian atas layar. Menu yang tersedia mengikuti hak akses akun. Bagian nama Company di atas menu digunakan untuk memilih Company / Location.</li>
                    <li><strong>Pemilihan Company / Location:</strong> gunakan pilihan pada bagian nama Company di menu samping. Pastikan Company dan Location yang aktif sesuai dengan area pekerjaan sebelum membuat atau memeriksa inspeksi.</li>
                    <li><strong>Status koneksi:</strong> keterangan Online atau Offline di bagian atas layar menunjukkan apakah perangkat sedang terhubung ke INSPEC.</li>
                    <li><strong>Sync:</strong> tombol bergambar panah melingkar di bagian atas layar digunakan untuk mengir' +
    N'im hasil pemeriksaan. Angka merah menunjukkan jumlah hasil yang masih menunggu pengiriman. Tanda seru merah berarti ada hasil yang perlu diperiksa.</li>
                    <li><strong>Profile:</strong> ikon pengguna di bagian atas layar menampilkan nama, NIK, Company aktif, dan pilihan Profile Settings.</li>
                </ul>
                
                <p class="help-callout help-callout-info"><strong>Catatan:</strong> gambar pada panduan merupakan contoh tampilan INSPEC. Di komputer maupun HP, gunakan tombol bergambar tiga garis untuk membuka menu samping. Bagian atas layar menampilkan status koneksi, Sync, dan Profile.</p>
                <h3>Dashboard</h3>
                
                <h3>Peran yang umum digunakan</h3>
                <div class="help-role-grid">
                    <div><span class="help-role-label">STAFF / TECHNICIAN</span><p>Membuat inspeksi, mengisi checklist dan bukti, menyimpan draft, lalu mengirim data melalui Sync.</p></div>
                    <div><span class="help-role-label">SPV</span><p>Memeriksa hasil inspeksi dari Section yang menjadi tanggung jawab dan melakukan approval atau void.</p></div>
                    <div><span class="help-role-label">CHIEF</span><p>Meninjau approval batch dari SPV dan memantau jadwal inspeksi yang belum selesai.</p></div>
                    <div><span class="help-role-label">ADMINISTRATOR</span><p>Mengelola daftar acuan, template pemeriksaan, peta lokasi inspeksi, serta pengaturan email sesuai hak akses.</p></div>
                </div>
            

<section class="help-procedure" id="how-to-start-mobile-inspection">
<h3>Memulai INSPEC melalui HP atau komputer</h3>
<p>Bagian ini menjelaskan langkah pertama membuka INSPEC melalui HP atau komputer. Susunan tampilannya menyesuaikan ukuran layar, tetapi langkah masuk tetap sama.</p>
<figure class="help-ui-figure"><div class="help-ui-title">Login INSPEC — tampilan komputer</div><img data-document-media-id="__M002__" src="/ToolsLib/INSPEC/Help/Images/ui-login-desktop.svg" alt="INSPEC pada komputer: Mobile Inspection, Username, Password, dan Sign In" loading="lazy"/></figure>
<figure class="help-ui-figure"><div class="help-ui-title">Login INSPEC — tampilan HP</div><img class="help-ui-mobile" data-document-media-id="__M003__" src="/ToolsLib/INSPEC/Help/Images/ui-login-mobile.svg" alt="INSPEC pada HP dengan logo, Username, Password, dan tombol Sign In" loading="lazy"/><figcaption class="help-ui-caption">Pada lebar layar HP, panel promosi kiri disembunyikan; logo Global Utility Services dan Mobile Inspection tampil di atas form. Langkah masuk tetap sama seperti pada komputer.</figcaption></figure>
<ol class="help-steps">
<li><strong>Buka INSPEC.</strong> Gunakan alamat aplikasi yang diberikan perusahaan. Pastikan alamat yang dibu' +
    N'ka benar dan perangkat terhubung ke internet saat pertama kali masuk.</li>

<li><strong>Isi Password.</strong> Masukkan password akun. Ikon mata di sisi kanan kolom Password dapat dipakai untuk melihat atau menyembunyikan karakter password sebelum menekan Sign In.</li>
<li><strong>Tekan Sign In.</strong> Tunggu sampai proses masuk selesai. Jangan menekan berkali-kali. Bila muncul pesan password salah, akun tidak ditemukan, atau akun belum memiliki akses, periksa ID login atau hubungi administrator. Halaman Login tidak menyediakan tautan Forgot Password.</li>


</ol>
<div class="help-callout help-callout-warning"><i class="bi bi-shield-exclamation"></i><div><strong>Jangan menggunakan akun orang lain.</strong> Menu, Company / Location, Section, dan tindakan yang tersedia bergantung pada hak akses akun yang login. Jangan membagikan password atau menyimpan password di perangkat bersama.</div></div>
<h3>Contoh setelah login sebagai administrator</h3>
<figure class="help-ui-figure"><div class="help-ui-title">Contoh Dashboard untuk akun administrator dengan akses ke berbagai menu</div><img data-document-media-id="__M004__" src="/ToolsLib/INSPEC/Help/Images/ui-dashboard-sa-example.svg" alt="Contoh dashboard Mobile Inspection setelah login sebagai administrator dengan hak akses modul luas" loading="lazy"/></figure>
<h3>Pastikan Company dan Location aktif</h3>
<ol class="help-steps">
<li>Di HP atau komputer, tekan tombol bergambar tiga garis di bagian atas layar untuk membuka menu samping.</li>
<li>Ketuk atau klik nama Company di bagian atas menu samping. Pilihan <strong>Select Company</strong> menampilkan Company / Location yang dapat digunakan oleh akun.</li>
<li>Pilih Company / Location yang sesuai dengan area pekerjaan. Yang aktif ditandai sebagai <strong>ACTIVE</strong>; setelah dipilih aplikasi kembali ke Dashboard dengan Company / Location tersebut.</li>
<li>Jika pilihan Company lain tidak dapat dipilih, pastikan perangkat sudah Online dan tidak ada hasil yang masih menunggu Sync. Kirim hasil yang tertunda terlebih dahulu sebelum berpindah Company / Location.</li>
</ol>
<h3>Mulai membuat Inspection Entry</h3>
<figure class="help-ui-figure"><div class="help-ui-title">Inspection Records — tombol New untuk memulai</div><img data-document-media-id="__M005__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-records.svg" alt="Halaman Inspection Records dengan tab Draft, Submitted, dan tombol New" loading="lazy"/></figure>
<figure class="help-ui-figure"><div class="help-ui-title">Informasi awal sebelum Start Checklist</div><img data-document-media-id="__M006__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-entry.svg" alt="Informasi awal pemeriksaan untuk memilih Type, Template, Detail, Tenant, Suite, dan Schedule Time" loading="lazy"/></figure>
<ol class="hel' +
    N'p-steps">

<li><strong>Buka daftar Inspection Records.</strong> Daftar inspeksi Staff menampilkan tab DRAFT dan SUBMITTED. Draft adalah pekerjaan yang masih dapat dilanjutkan; Submitted berisi hasil pemeriksaan yang sudah diselesaikan. Pastikan Sync juga dilakukan agar hasilnya terkirim.</li>
<li><strong>Tekan New.</strong> Tombol New di kanan atas daftar membuka formulir informasi awal untuk pemeriksaan baru. Jika ingin melanjutkan pekerjaan yang sudah dibuat, pilih hasil pemeriksaan pada tab DRAFT, bukan membuat inspeksi baru.</li>
<li><strong>Pilih Inspection Type.</strong> Pilihan dibatasi oleh Section dan akses akun yang aktif.</li>
<li><strong>Pilih Inspection Template.</strong> Daftar template mengikuti Type dan Section. Template menentukan checklist, jenis jawaban, kebutuhan foto, remark, summary, dan Follow Up.</li>
<li><strong>Pilih Inspection Detail.</strong> Cari nama lokasi atau objek yang sesuai. Pilihan Detail mengikuti Inspection Type.</li>
<li><strong>Periksa Inspection Availability.</strong> Pilih Available bila inspeksi dapat dikerjakan. Jika memang tidak dapat dilakukan, pilih Exception dan wajib tentukan Exception Reason yang sesuai; jangan gunakan Exception hanya untuk melewati checklist.</li>

<li><strong>Pilih Schedule Time bila detail memiliki jadwal.</strong> Pilih slot yang sesuai dengan jadwal kerja dan pastikan tanggal inspeksi yang tampil benar. Jika Detail memang tidak memiliki Schedule Time, aplikasi mencatatnya sebagai Tanpa Jadwal.</li>
<li><strong>Tekan Start Checklist.</strong> Tombol akan aktif setelah seluruh pilihan wajib diisi dengan benar, termasuk Tenant/Suite, jadwal, atau alasan Exception bila diminta.</li>
</ol>
<p>Setelah checklist terbuka, lanjutkan ke panduan <strong>02 — Inspection Entry</strong>, <strong>03 — Checklist, Photos & Summary</strong>, dan <strong>04 — Offline & Sync</strong> untuk mengisi pekerjaan, menyimpan draft, Submit, lalu memastikan data berhasil tersinkron.</p>
</section>

<section class="help-procedure">
<h3>Siapa melakukan apa?</h3>
<p>Staff membuat bukti pemeriksaan. SPV memeriksa mutu hasil inspeksi dan memutuskan approve atau void. Chief memeriksa batch yang dikirim SPV dan memberikan keputusan akhir pada batch. Satu tahap tidak menggantikan tahap lainnya.</p>
</section>


</article>';
    SET @Html_01=REPLACE(@Html_01,N'__M002__',CONVERT(NVARCHAR(20),@Media_M002));
    SET @Html_01=REPLACE(@Html_01,N'__M003__',CONVERT(NVARCHAR(20),@Media_M003));
    SET @Html_01=REPLACE(@Html_01,N'__M004__',CONVERT(NVARCHAR(20),@Media_M004));
    SET @Html_01=REPLACE(@Html_01,N'__M005__',CONVERT(NVARCHAR(20),@Media_M005));
    SET @Html_01=REPLACE(@Html_01,N'__M006__',CONVERT(NVARCHAR(20),@Media_M006));
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK, HOLDLOCK) WHERE DocumentKey=N'01-Getting-Started.html')
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocument(HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,PublishedTitle,PublishedCategory,PublishedDisplayOrder,PublishedContentHTML,PublishedVersionNo,IsPublished,IsActive,CreatedBy,CreatedDate,UpdatedBy,UpdatedDate,PublishedBy,PublishedDate)
        VALUES(@NextID,N'01-Getting-Started.html',N'Mulai menggunakan INSPEC',N'basics',1,@Html_01,N'Mulai menggunakan INSPEC',N'basics',1,@Html_01,1,1,1,N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE());
    END;
    SELECT @DocumentID=HelpDocumentID FROM dbo.INSPEC_M_HelpDocument WHERE DocumentKey=N'01-Getting-Started.html';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentVersion WHERE HelpDocumentID=@DocumentID AND VersionNo=1)
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentVersionID),0)+1 FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentVersion(HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
        SELECT @NextID,@DocumentID,1,Title,Category,DisplayOrder,ContentHTML,'PUBLISHED',N'Migrasi awal dari file HTML Help Center',N'MIGRATION',GETDATE() FROM dbo.INSPEC_M_HelpDocument WHERE HelpDocumentID=@DocumentID;
    END;

    DECLARE @Html_02 NVARCHAR(MAX);
    SET @Html_02 = CAST(N'<article class="help-article" id="help-staff" data-help-category="staff">
    <div class="help-article-kicker">02 · STAFF / TECHNICIAN</div>
    <h2>Melakukan Inspection Entry</h2>
    <p class="help-lead">Ikuti contoh ini dari memilih lokasi, mengisi checklist, mengambil foto, membuat rekomendasi perbaikan, sampai mengirim hasil inspeksi. Nama lokasi, nomor template, tanggal, dan jawaban di bawah merupakan <strong>contoh latihan</strong> agar langkah-langkahnya mudah dipahami.</p>

    <div class="help-callout help-callout-info">
      <i class="bi bi-lightbulb-fill"></i>
      <div><strong>Contoh yang akan kita kerjakan</strong><br>
        Pemeriksaan kebersihan <strong>Housekeeping Service Area</strong> di <strong>Lantai 1</strong>. Saat pemeriksaan, ditemukan satu bagian list dinding yang kurang bersih dan sebuah lampu yang berkedip. Pemeriksaan kebersihan tetap dicatat, sedangkan perbaikan lampu direkomendasikan kepada tim Electrical.
      </div>
    </div>

    <h3>1. Buka daftar Inspection dan tekan New</h3>
    <p>Pada halaman Inspection Records, terdapat dua daftar utama:</p>
    <ul>
      <li><strong>DRAFT</strong> berisi pekerjaan yang sudah mulai dibuat tetapi belum diselesaikan. Pilih kembali draft yang ingin dilanjutkan.</li>
      <li><strong>SUBMITTED</strong> berisi inspeksi yang sudah diselesaikan pada perangkat. Pastikan proses Sync juga dilakukan agar hasilnya terkirim.</li>
    </ul>
    <p>Untuk membuat pemeriksaan baru, tekan tombol <strong>New</strong>. Halaman akan menampilkan tab <strong>PARAM</strong> untuk mengisi informasi awal inspeksi.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Inspection Records — mulai pemeriksaan baru</div>
      <img data-document-media-id="__M005__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-records.svg" alt="Daftar Inspection Records dengan tab Draft dan Submitted serta tombol New" loading="lazy">
      <figcaption class="help-ui-caption">Pilih New untuk membuat pemeriksaan baru. Bila pekerjaan sudah pernah disimpan sebagai Draft, buka draft tersebut agar tidak membuat pemeriksaan ganda.</figcaption>
    </figure>

    <h3>2. Isi tab PARAM</h3>
    <p>Tab PARAM meminta jenis pekerjaan, template, lokasi, ketersediaan area, dan jam inspeksi. Untuk contoh latihan ini, isi pilihan seperti berikut.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Contoh pengisian PARAM — Housekeeping Service Area</div>
      <img data-document-media-id="__M007__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-param-hksa.svg" alt="Contoh tab PARAM dengan HK-SA, HK-SA-T01 versi 1.0, HK-SA-LT01, Availability Available, dan jadwal 06:00" loading="lazy">
      <figcaption class="help-ui-caption">Tampilan dibuat mengikuti susunan pilihan pada aplikasi. Data HK-SA' AS NVARCHAR(MAX)) +
    N' di gambar merupakan contoh latihan, bukan jaminan bahwa pilihan tersebut sudah tersedia pada setiap lokasi.</figcaption>
    </figure>

    <div class="help-role-grid">
      <div><span class="help-role-label">INSPECTION TYPE</span><p><strong>HK-SA — Housekeeping Service Area.</strong> Pilih jenis pemeriksaan yang sesuai dengan pekerjaan yang ditugaskan. Daftar pilihan dapat berbeda sesuai tanggung jawab pengguna.</p></div>
      <div><span class="help-role-label">INSPECTION TEMPLATE</span><p><strong>HK-SA-T01 — versi 1.0.</strong> Template berisi susunan bagian, item pemeriksaan, pilihan jawaban, dan kebutuhan foto yang akan digunakan.</p></div>
      <div><span class="help-role-label">INSPECTION DETAIL</span><p><strong>HK-SA-LT01 — Service Area Lantai 1.</strong> Pilih lokasi atau objek yang benar. Jangan hanya mengandalkan nama yang mirip.</p></div>
      <div><span class="help-role-label">SCHEDULE TIME</span><p><strong>06:00.</strong> Pilih slot waktu yang sesuai dengan jadwal pekerjaan. Bila lokasi memang tidak memiliki jadwal, aplikasi dapat menampilkan pilihan Tanpa Jadwal.</p></div>
    </div>

    <h3>3. Pilih Inspection Availability</h3>
    <p>Pilihan ini menjelaskan apakah pemeriksaan benar-benar dapat dilakukan pada saat petugas datang.</p>
    <ul>
      <li><strong>Dapat dilakukan inspeksi (Available)</strong> — pilih ketika area atau equipment dapat diperiksa. Ini pilihan normal untuk contoh Housekeeping Service Area.</li>
      <li><strong>Tidak dapat dilakukan inspeksi (Exception)</strong> — pilih hanya bila pemeriksaan tidak dapat dilakukan karena kondisi nyata di lapangan. Setelah memilihnya, alasan Exception wajib dipilih.</li>
    </ul>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Pilihan Exception Reason</div>
      <img data-document-media-id="__M008__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-exception-reason.svg" alt="Contoh pilihan Inspection Availability Exception dan alasan Under Repair, Out of Service, Access Restricted, Other" loading="lazy">
      <figcaption class="help-ui-caption">Alasan yang tersedia adalah Under Repair, Out of Service, Access Restricted, dan Other. Pilih alasan yang benar-benar menggambarkan situasi di lapangan.</figcaption>
    </figure>
    <div class="help-callout help-callout-warning">
      <i class="bi bi-exclamation-triangle-fill"></i>
      <div><strong>Jangan gunakan Exception untuk melewati pemeriksaan.</strong><br>
        Contoh: bila area sedang ditutup untuk perbaikan dan petugas tidak diizinkan masuk, pilih Exception lalu alasan yang sesuai. Bila area dapat dimasuki dan diperiksa, gunakan Available dan kerjakan checklist seperti biasa.
      </div>
    </div>

    <h3>4. Periksa jadwal dan tanggal inspeksi</h3>
    <p>Pilih <strong>06:00</strong> pada ' +
    N'Schedule Time untuk contoh ini. Pastikan jam tersebut sesuai penugasan, karena jam yang salah dapat membuat hasil pemantauan jadwal tidak cocok dengan pekerjaan yang dilakukan. Tanggal inspeksi ditampilkan otomatis dan hanya untuk dibaca.</p>
    <p>Tombol <strong>Start Checklist</strong> akan aktif setelah pilihan wajib sudah lengkap dan saling sesuai. Jika tombol belum aktif, periksa kembali Inspection Type, Template, Detail, jadwal, serta Exception Reason apabila memilih Exception.</p>

    <h3>5. Tekan Start Checklist dan ambil foto BEFORE</h3>
    <p>Setelah Start Checklist ditekan, aplikasi membuka tab <strong>CHECKLIST</strong>. Pada contoh latihan ini, Template HK-SA-T01 versi 1.0 diasumsikan meminta foto <strong>BEFORE dan AFTER</strong>. Karena itu, ambil minimal satu foto BEFORE terlebih dahulu untuk mendokumentasikan kondisi area sebelum pemeriksaan.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">FOTO SEBELUM PEMERIKSAAN</div>
      <img data-document-media-id="__M009__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-before-hksa.svg" alt="Layar pengambilan foto sebelum inspeksi pada tab Checklist" loading="lazy">
      <figcaption class="help-ui-caption">Foto BEFORE harus menunjukkan lokasi dan kondisi awal yang benar. Gunakan kamera perangkat, periksa hasilnya, lalu pastikan foto tersimpan sebelum mulai mengisi checklist.</figcaption>
    </figure>
    <p>Tanggal dan jam pengambilan foto ditempelkan secara otomatis. Ambil gambar yang cukup jelas agar area dapat dikenali. Untuk area luas, ambil satu foto yang menunjukkan keseluruhan area dan foto tambahan bila ada temuan khusus.</p>

    <h3>6. Isi checklist sesuai kondisi sebenarnya</h3>
    <p>Checklist dibagi menjadi beberapa bagian. Pada contoh ini ada dua bagian, yaitu <strong>Service Area</strong> dan <strong>Pantry Area</strong>. Setiap item memiliki dua pilihan jawaban berbentuk tombol:</p>
    <ul>
      <li><strong>BERSIH</strong> — pilih bila bagian tersebut sudah bersih sesuai standar pemeriksaan.</li>
      <li><strong>KURANG BERSIH</strong> — pilih bila masih ada debu, noda, kotoran, atau kondisi lain yang belum memenuhi standar. Berikan keterangan tambahan bila diminta atau bila temuan perlu dijelaskan.</li>
    </ul>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Contoh checklist HK-SA — Service Area dan Pantry Area</div>
      <img data-document-media-id="__M010__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-checklist-hksa.svg" alt="Checklist Housekeeping dengan enam item dan pilihan tombol Bersih atau Kurang Bersih" loading="lazy">
      <figcaption class="help-ui-caption">Contoh jawaban: Ceiling, Walls, Floor, Pantry Ceiling, dan Pantry Walls dipilih BERSIH. Wall Skirting dipilih KURANG BERSIH; karena pilihan tersebut' +
    N' diatur mewajibkan Remark pada template, kolom Keterangan Temuan muncul tepat di bawah pilihan jawaban dan tetap berada di dalam panel Wall Skirting yang sama; bukan panel checklist tersendiri.</figcaption>
    </figure>

    <div class="help-notification-group">
      <h4>Contoh susunan item pemeriksaan</h4>
      <ul>
        <li><strong>Service Area</strong>
          <ul>
            <li>Ceiling / Langit-langit — BERSIH atau KURANG BERSIH</li>
            <li>Walls / Dinding — BERSIH atau KURANG BERSIH</li>
            <li>Floor / Lantai — BERSIH atau KURANG BERSIH</li>
            <li>Wall Skirting / List Dinding — BERSIH atau KURANG BERSIH</li>
          </ul>
        </li>
        <li><strong>Pantry Area</strong>
          <ul>
            <li>Ceiling / Langit-langit — BERSIH atau KURANG BERSIH</li>
            <li>Walls / Dinding — BERSIH atau KURANG BERSIH</li>
          </ul>
        </li>
      </ul>
      <p>Nama bagian dan item pada pekerjaan sebenarnya mengikuti template yang diberikan untuk lokasi tersebut. Susunan di atas adalah contoh sederhana untuk membantu memahami cara memilih jawaban.</p>
    </div>

    <div class="help-callout help-callout-info">
      <i class="bi bi-info-circle-fill"></i>
      <div><strong>Mengapa kolom Remark muncul?</strong><br>
        Pada contoh HK-SA-T01 versi 1.0, pilihan <strong>KURANG BERSIH</strong> ditetapkan sebagai jawaban yang memerlukan keterangan. Setelah pilihan itu dipilih, aplikasi menampilkan kolom Remark di dalam panel item Wall Skirting yang sama, tepat setelah pilihan jawaban. Kolom tersebut bukan panel checklist baru. Petugas wajib menjelaskan temuan, misalnya lokasi noda atau bagian yang masih berdebu. Daftar jawaban yang memerlukan remark mengikuti pengaturan template yang digunakan.
      </div>
    </div>

    <h3>7. Ambil foto AFTER</h3>
    <p>Setelah pemeriksaan dan tindakan kebersihan yang menjadi tanggung jawab petugas selesai, ambil foto <strong>AFTER</strong>. Foto ini memperlihatkan kondisi akhir area. Usahakan sudut pengambilan gambar serupa dengan foto BEFORE supaya perbandingan kondisi lebih mudah dilakukan.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">FOTO SETELAH PEMERIKSAAN</div>
      <img data-document-media-id="__M011__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-after-hksa.svg" alt="Layar pengambilan foto setelah inspeksi selesai" loading="lazy">
      <figcaption class="help-ui-caption">Foto AFTER harus menggambarkan area yang sama dengan foto BEFORE. Jangan menggunakan foto lama atau foto area lain sebagai bukti.</figcaption>
    </figure>
    <p><strong>Catatan:</strong> kebutuhan foto mengikuti template. Template dapat meminta NONE, BEFORE, AFTER, atau BOTH. Untuk contoh HK-SA ini kita menggunakan BOTH agar kedua tahap terlih' +
    N'at dalam panduan.</p>

    <h3>8. Gunakan Follow Up Work Order Recommendation bila ada perbaikan</h3>
    <p>Bagian Follow Up digunakan ketika petugas inspeksi menemukan kerusakan atau pekerjaan lain yang harus ditangani oleh tim berbeda. Rekomendasi ini membantu meneruskan temuan ke bagian yang tepat, tanpa membuat petugas inspeksi harus meninggalkan tugas pemeriksaannya.</p>
    <p>Contoh pada inspeksi ini: saat memeriksa Service Area Lantai 1, petugas melihat sebuah lampu berkedip. Pemeriksaan kebersihan tetap diselesaikan, tetapi perbaikan lampu merupakan pekerjaan tim Electrical.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Contoh Follow Up — lampu berkedip diteruskan ke ELEC</div>
      <img data-document-media-id="__M012__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-followup-hksa.svg" alt="Follow Up Work Order dengan Recommend Follow Up, Responsible Section ELEC Electrical, dan uraian perbaikan lampu berkedip" loading="lazy">
      <figcaption class="help-ui-caption">Pilih Recommend Follow Up, lalu pilih ELEC — Electrical sebagai tim yang akan menangani perbaikan.</figcaption>
    </figure>
    <ol class="help-steps">
      <li>Pilih <strong>Recommend Follow Up</strong>, bukan No Follow Up.</li>
      <li>Pada Responsible Section, pilih <strong>ELEC — Electrical</strong>.</li>
      <li>Isi Follow Up Work Order Description dengan uraian yang jelas. Contoh: <strong>“Tolong cek &amp; perbaiki lampu berkedip di Service Area Lantai 1”</strong>.</li>
      <li>Periksa kembali lokasi dan jenis kerusakan. Uraian harus cukup jelas agar tim penerima mengetahui apa yang perlu diperiksa dan di mana lokasinya.</li>
    </ol>
    <div class="help-callout help-callout-info">
      <i class="bi bi-info-circle-fill"></i>
      <div><strong>Apakah Work Order langsung dibuat saat Staff menekan Submit?</strong><br>
        Tidak. Pada tahap inspeksi, Staff menyimpan rekomendasi, bagian penanggung jawab, dan uraian pekerjaannya. Work Order tindak lanjut dibuat dan dihubungkan dengan inspeksi setelah inspeksi melewati tahap persetujuan yang berlaku. Karena itu, pastikan keterangan dan bagian tujuan sudah benar sebelum Submit.
      </div>
    </div>

    <h3>9. Isi Final Inspection Summary</h3>
    <p>Final Inspection Summary adalah ringkasan hasil seluruh pemeriksaan. Tuliskan kondisi utama, bagian yang perlu perhatian, dan tindak lanjut yang direkomendasikan. Hindari hanya menulis “selesai” tanpa menjelaskan hasil pemeriksaan.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Contoh Final Inspection Summary</div>
      <img data-document-media-id="__M013__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-summary-hksa.svg" alt="Final Inspection Summary berisi rangkuman hasil Housekeeping Service Area Lantai ' +
    N'1" loading="lazy">
      <figcaption class="help-ui-caption">Ringkasan contoh menyebut bagian yang bersih, Wall Skirting yang kurang bersih, dan lampu berkedip yang direkomendasikan untuk diperbaiki oleh tim ELEC.</figcaption>
    </figure>
    <p>Untuk contoh ini, ringkasan yang dapat digunakan adalah:</p>
    <div class="help-callout help-callout-info">
      <i class="bi bi-clipboard-check-fill"></i>
      <div>“Pemeriksaan Housekeeping Service Area Lantai 1 telah selesai. Ceiling, dinding, dan lantai dalam kondisi bersih. Wall skirting ditemukan kurang bersih dan telah dicatat untuk tindak lanjut. Ditemukan lampu berkedip; permintaan perbaikan diteruskan kepada tim ELEC melalui Follow Up Work Order.”</div>
    </div>

    <h3>10. Periksa ulang, lalu Submit</h3>
    <ol class="help-steps">
      <li>Pastikan semua item checklist yang diwajibkan sudah dijawab.</li>
      <li>Periksa foto BEFORE dan AFTER sesuai kebutuhan template.</li>
      <li>Pastikan Follow Up sudah menunjuk section yang tepat dan uraian kerjanya jelas apabila rekomendasi dibuat.</li>
      <li>Baca kembali Final Inspection Summary.</li>
      <li>Tekan <strong>Save Draft</strong> bila pekerjaan belum siap diselesaikan. Pilih kembali Draft tersebut ketika akan melanjutkan.</li>
      <li>Tekan <strong>Submit</strong> bila pemeriksaan sudah lengkap. Ikuti pesan validasi yang muncul apabila masih ada data yang harus dilengkapi.</li>
      <li>Setelah Submit, lakukan <strong>Sync</strong> dan pastikan inspeksi berhasil dikirim. Submit menyelesaikan pekerjaan pada perangkat, sedangkan Sync mengirimkan hasilnya agar diterima.</li>
    </ol>
    <div class="help-callout help-callout-warning">
      <i class="bi bi-shield-exclamation"></i>
      <div><strong>Jangan menekan Submit sebelum bukti diperiksa.</strong><br>
        Pastikan jawaban, foto, Follow Up, dan Summary berasal dari inspeksi yang sama. Periksa kembali nomor lokasi agar bukti tidak tertukar dengan area lain.
      </div>
    </div>

    <figure class="help-photo">
      <img data-document-media-id="__M014__" src="/ToolsLib/INSPEC/Help/Images/hvac-inspection.jpg" alt="Teknisi memeriksa unit HVAC dan mencatat hasil pemeriksaan" loading="lazy">
      <figcaption>Contoh pemeriksaan fasilitas mekanikal. Petugas mencocokkan unit yang diperiksa, melihat kondisi fisik, dan mencatat temuan sesuai checklist. <span>Ilustrasi fotorealistis, bukan foto inspeksi aktual.</span></figcaption>
    </figure>
    <h3>Contoh penerapan pada equipment dan fasilitas lain</h3>
    <div class="help-role-grid">
      <div><span class="help-role-label">LIFT</span><p>Ikuti checklist yang berlaku untuk kondisi kabin, pintu, indikator, kebersihan, dan temuan yang terlihat. Jangan membuka ruang mesin atau panel kontrol tanpa kewenangan.</p></div>
  ' +
    N'    <div><span class="help-role-label">TOILET</span><p>Periksa kebersihan lantai, dinding, wastafel, kloset, cermin, tempat sampah, bau, dan kelengkapan fasilitas sesuai checklist lokasi.</p></div>
      <div><span class="help-role-label">HVAC / AHU</span><p>Periksa kondisi fisik, indikator, suara atau getaran yang tidak normal, kebocoran, dan angka yang memang diminta pada checklist.</p></div>
      <div><span class="help-role-label">POMPA</span><p>Periksa kebocoran, suara, getaran, pressure gauge, label unit, dan kondisi sekitar. Catat angka beserta satuannya bila diminta.</p></div>
    </div>

    <h3>Inspeksi Motor</h3>
    <p>Untuk penugasan pemeriksaan kendaraan, ikuti <a href="#help-motor"><strong>Panduan Inspeksi Motor</strong></a>. Panduan tersebut menjelaskan cara memilih area parkir, mengisi data setiap kendaraan, mengambil foto, menambahkan motor, dan mengirim seluruh hasil pemeriksaan.</p>
  </article>';
    SET @Html_02=REPLACE(@Html_02,N'__M005__',CONVERT(NVARCHAR(20),@Media_M005));
    SET @Html_02=REPLACE(@Html_02,N'__M007__',CONVERT(NVARCHAR(20),@Media_M007));
    SET @Html_02=REPLACE(@Html_02,N'__M008__',CONVERT(NVARCHAR(20),@Media_M008));
    SET @Html_02=REPLACE(@Html_02,N'__M009__',CONVERT(NVARCHAR(20),@Media_M009));
    SET @Html_02=REPLACE(@Html_02,N'__M010__',CONVERT(NVARCHAR(20),@Media_M010));
    SET @Html_02=REPLACE(@Html_02,N'__M011__',CONVERT(NVARCHAR(20),@Media_M011));
    SET @Html_02=REPLACE(@Html_02,N'__M012__',CONVERT(NVARCHAR(20),@Media_M012));
    SET @Html_02=REPLACE(@Html_02,N'__M013__',CONVERT(NVARCHAR(20),@Media_M013));
    SET @Html_02=REPLACE(@Html_02,N'__M014__',CONVERT(NVARCHAR(20),@Media_M014));
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK, HOLDLOCK) WHERE DocumentKey=N'02-Inspection-Entry-Staff.html')
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocument(HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,PublishedTitle,PublishedCategory,PublishedDisplayOrder,PublishedContentHTML,PublishedVersionNo,IsPublished,IsActive,CreatedBy,CreatedDate,UpdatedBy,UpdatedDate,PublishedBy,PublishedDate)
        VALUES(@NextID,N'02-Inspection-Entry-Staff.html',N'Melakukan Inspection Entry',N'staff',2,@Html_02,N'Melakukan Inspection Entry',N'staff',2,@Html_02,1,1,1,N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE());
    END;
    SELECT @DocumentID=HelpDocumentID FROM dbo.INSPEC_M_HelpDocument WHERE DocumentKey=N'02-Inspection-Entry-Staff.html';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentVersion WHERE HelpDocumentID=@DocumentID AND VersionNo=1)
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentVersionID),0)+1 FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentVersion(HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
        SELECT @NextID,@DocumentID,1,Title,Category,DisplayOrder,ContentHTML,'PUBLISHED',N'Migrasi awal dari file HTML Help Center',N'MIGRATION',GETDATE() FROM dbo.INSPEC_M_HelpDocument WHERE HelpDocumentID=@DocumentID;
    END;

    DECLARE @Html_03 NVARCHAR(MAX);
    SET @Html_03 = CAST(N'<article class="help-article" id="help-checklist" data-help-category="staff">
    <div class="help-article-kicker">03 · STAFF / TECHNICIAN</div>
    <h2>Checklist, foto, remark &amp; Final Summary</h2>
    <p class="help-lead">Checklist adalah bagian utama dari hasil inspeksi. Jawaban harus menggambarkan kondisi yang benar-benar ditemukan, sedangkan foto dan remark memberikan bukti atau penjelasan tambahan.</p>

    <h3>1. Memahami susunan checklist</h3>
    <p>Checklist dapat dibagi menjadi beberapa bagian, misalnya Service Area, Pantry Area, Equipment Room, atau area lain. Buka setiap bagian dan periksa seluruh item di dalamnya. Jenis jawaban mengikuti pertanyaan pada template.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Contoh checklist Housekeeping Service Area</div>
      <img data-document-media-id="__M010__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-checklist-hksa.svg" alt="Contoh checklist Housekeeping dengan pilihan Bersih dan Kurang Bersih" loading="lazy">
      <figcaption class="help-ui-caption">Untuk contoh Housekeeping, setiap item memiliki pilihan BERSIH dan KURANG BERSIH. Bila KURANG BERSIH dipilih pada Wall Skirting, kolom Remark muncul tepat di bawah pilihan jawaban dan tetap berada di dalam panel item Wall Skirting yang sama.</figcaption>
    </figure>
    <ul>
      <li><strong>Pilihan kondisi:</strong> tekan tombol yang sesuai dengan hasil pemeriksaan. Bila ada kondisi yang kurang baik, jangan memilih BERSIH hanya agar inspeksi terlihat lengkap.</li>
      <li><strong>Input angka:</strong> isi angka sesuai alat ukur dan satuan yang diminta. Jangan menebak atau mengubah satuan tanpa perhitungan yang benar.</li>
      <li><strong>Remark:</strong> isi ketika diminta atau ketika jawaban membutuhkan penjelasan. Sebutkan lokasi, gejala, dan kondisi yang ditemukan; hindari keterangan terlalu umum seperti “problem”.</li>
      <li><strong>Item wajib:</strong> item yang ditetapkan wajib oleh template harus dilengkapi sebelum inspeksi dapat diselesaikan.</li>
    </ul>

    <div class="help-callout help-callout-info">
      <i class="bi bi-pencil-square"></i>
      <div><strong>Remark yang wajib diisi</strong><br>
        Pada template yang mengatur pilihan tertentu untuk mewajibkan keterangan, kolom Remark akan muncul di dalam panel item yang bersangkutan, tepat setelah pilihan jawabannya. Contoh: bila KURANG BERSIH ditetapkan sebagai pilihan yang membutuhkan remark, kolom tersebut muncul di dalam panel Wall Skirting yang sama dan wajib diisi sebelum melanjutkan. Remark bukan panel checklist baru yang berdiri sendiri. Jelaskan lokasi, jenis noda/kotoran, atau bagian yang masih belum memenuhi standar.
      </div>
    </div>

    <h3>2. Foto BEFORE dan AFTER</h3>
    <p>Kebutuhan foto ditentukan oleh temp' AS NVARCHAR(MAX)) +
    N'late yang digunakan. Ada template yang tidak meminta foto, ada yang meminta foto sebelum atau sesudah, dan ada yang meminta keduanya.</p>
    <div class="help-requirement-grid">
      <div><strong>NONE</strong><span>Foto tidak diwajibkan oleh template.</span></div>
      <div><strong>BEFORE</strong><span>Minimal satu foto awal diperlukan sebelum checklist dapat diisi.</span></div>
      <div><strong>AFTER</strong><span>Foto kondisi akhir diperlukan sebelum inspeksi dapat diselesaikan.</span></div>
      <div><strong>BOTH</strong><span>Minimal satu foto BEFORE dan satu foto AFTER diperlukan.</span></div>
    </div>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Dokumentasi BEFORE</div>
      <img data-document-media-id="__M009__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-before-hksa.svg" alt="Contoh layar pengambilan foto sebelum inspeksi" loading="lazy">
      <figcaption class="help-ui-caption">Ambil foto sebelum mulai pemeriksaan atau pekerjaan. Bila template meminta BEFORE, checklist akan menunggu sampai foto awal tersedia.</figcaption>
    </figure>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Dokumentasi AFTER</div>
      <img data-document-media-id="__M011__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-after-hksa.svg" alt="Contoh layar pengambilan foto setelah inspeksi" loading="lazy">
      <figcaption class="help-ui-caption">Ambil foto setelah pemeriksaan atau pekerjaan selesai. Usahakan lokasi dan sudut pengambilan foto sama dengan foto BEFORE.</figcaption>
    </figure>
    <p>Gunakan kamera perangkat atau pemilih foto yang tersedia. Periksa preview sebelum melanjutkan. Tanggal dan jam pengambilan foto ditambahkan secara otomatis.</p>

    <h3>3. Standar foto lapangan</h3>
    <ul>
      <li>Ambil foto yang benar-benar berkaitan dengan item atau equipment yang diperiksa.</li>
      <li>Ambil satu foto yang menunjukkan lokasi secara luas, kemudian foto lebih dekat bila ada temuan khusus.</li>
      <li>Pastikan foto tidak blur, terlalu gelap, tertutup, atau menunjukkan objek yang berbeda.</li>
      <li>Foto BEFORE dan AFTER harus menggambarkan pekerjaan yang sama. Jangan menggunakan foto lama sebagai bukti inspeksi hari ini.</li>
      <li>Untuk panel listrik atau equipment berbahaya, ambil foto hanya dari posisi aman. Jangan membuka panel atau pelindung tanpa kewenangan dan prosedur keselamatan.</li>
    </ul>
    <figure class="help-photo">
      <img data-document-media-id="__M015__" src="/ToolsLib/INSPEC/Help/Images/electrical-inspection.jpg" alt="Teknisi melakukan pemeriksaan visual panel listrik dari posisi aman" loading="lazy">
      <figcaption>Contoh dokumentasi visual panel listrik. Foto harus membantu mengenali objek dan temuan tanpa mengharuskan petugas mengambil risiko kes' +
    N'elamatan. <span>Ilustrasi fotorealistis, bukan foto inspeksi aktual.</span></figcaption>
    </figure>

    <h3>4. Inspection Availability — Available atau Exception</h3>
    <p>Pilih Available ketika pemeriksaan dapat dilakukan. Pilih Exception hanya bila ada alasan nyata yang menghalangi pemeriksaan, misalnya area sedang diperbaiki, equipment tidak beroperasi, atau akses dibatasi.</p>
    <ul>
      <li><strong>Under Repair / Dalam Perbaikan</strong> — objek sedang dalam pekerjaan perbaikan.</li>
      <li><strong>Out of Service / Breakdown</strong> — objek tidak beroperasi atau tidak dapat digunakan.</li>
      <li><strong>Access Restricted</strong> — petugas tidak dapat masuk atau mendekati objek karena pembatasan akses.</li>
      <li><strong>Other</strong> — alasan lain yang harus diterangkan pada ringkasan inspeksi.</li>
    </ul>
    <p>Untuk Exception, pilih alasan yang benar dan isi Final Inspection Summary dengan keterangan kondisi. Jangan menggunakan Exception untuk melewati item yang sebenarnya dapat diperiksa.</p>

    <h3>5. Follow Up Work Order Recommendation</h3>
    <p>Gunakan Follow Up bila ditemukan kerusakan atau pekerjaan lanjutan yang perlu ditangani tim lain. Pilih <strong>Recommend Follow Up</strong>, tentukan Responsible Section, lalu jelaskan pekerjaan secara spesifik.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Contoh rekomendasi pekerjaan lanjutan</div>
      <img data-document-media-id="__M012__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-followup-hksa.svg" alt="Contoh Follow Up Work Order ke tim ELEC untuk memperbaiki lampu berkedip" loading="lazy">
      <figcaption class="help-ui-caption">Contoh temuan: lampu berkedip di Service Area Lantai 1. Rekomendasi ditujukan ke ELEC — Electrical dengan uraian pekerjaan yang jelas.</figcaption>
    </figure>
    <p>Contoh uraian: <strong>“Tolong cek &amp; perbaiki lampu berkedip di Service Area Lantai 1”</strong>.</p>
    <p>Rekomendasi ini dicatat pada inspeksi terlebih dahulu. Work Order tindak lanjut akan dibuat dan dihubungkan setelah inspeksi melewati tahap persetujuan yang berlaku. Jadi, jangan menganggap Work Order sudah terbit segera setelah Staff menekan Submit.</p>

    <h3>6. Final Inspection Summary</h3>
    <p>Summary menjelaskan hasil keseluruhan pemeriksaan, kondisi akhir, dan tindak lanjut yang direkomendasikan. Isilah dengan kalimat yang ringkas tetapi cukup jelas untuk dibaca SPV dan tim yang akan menangani pekerjaan berikutnya.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Contoh Final Inspection Summary</div>
      <img data-document-media-id="__M013__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-summary-hksa.svg" alt="Contoh Final Inspection Summary untuk Housekeeping Service Area" loading="laz' +
    N'y">
      <figcaption class="help-ui-caption">Ringkasan contoh menyebut bagian yang bersih, temuan Wall Skirting, dan rekomendasi perbaikan lampu kepada tim Electrical.</figcaption>
    </figure>

    <h3>7. Sebelum Submit</h3>
    <ol class="help-steps">
      <li>Periksa semua jawaban checklist dan pastikan tidak ada item wajib yang terlewat.</li>
      <li>Pastikan foto sesuai kebutuhan template dan menunjukkan objek yang benar.</li>
      <li>Periksa remark untuk setiap temuan yang membutuhkan keterangan.</li>
      <li>Pastikan Exception Reason benar bila inspeksi memakai Exception.</li>
      <li>Periksa Responsible Section dan uraian Follow Up bila ada rekomendasi.</li>
      <li>Baca kembali Final Inspection Summary.</li>
      <li>Gunakan Save Draft bila pekerjaan belum selesai. Tekan Submit bila pemeriksaan sudah lengkap.</li>
      <li>Jalankan Sync dan pastikan inspeksi berhasil dikirim.</li>
    </ol>
    <div class="help-callout help-callout-warning">
      <i class="bi bi-exclamation-circle-fill"></i>
      <div><strong>Ingat:</strong> Submit menyelesaikan inspeksi pada perangkat. Sync mengirimkan hasilnya agar dapat diterima dan ditinjau pada tahap berikutnya.</div>
    </div>
    <p>Untuk langkah pemeriksaan kendaraan secara lengkap, lihat <a href="#help-motor"><strong>Panduan Inspeksi Motor</strong></a>.</p>
  </article>';
    SET @Html_03=REPLACE(@Html_03,N'__M009__',CONVERT(NVARCHAR(20),@Media_M009));
    SET @Html_03=REPLACE(@Html_03,N'__M010__',CONVERT(NVARCHAR(20),@Media_M010));
    SET @Html_03=REPLACE(@Html_03,N'__M011__',CONVERT(NVARCHAR(20),@Media_M011));
    SET @Html_03=REPLACE(@Html_03,N'__M012__',CONVERT(NVARCHAR(20),@Media_M012));
    SET @Html_03=REPLACE(@Html_03,N'__M013__',CONVERT(NVARCHAR(20),@Media_M013));
    SET @Html_03=REPLACE(@Html_03,N'__M015__',CONVERT(NVARCHAR(20),@Media_M015));
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK, HOLDLOCK) WHERE DocumentKey=N'03-Checklist-Photos-Summary.html')
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocument(HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,PublishedTitle,PublishedCategory,PublishedDisplayOrder,PublishedContentHTML,PublishedVersionNo,IsPublished,IsActive,CreatedBy,CreatedDate,UpdatedBy,UpdatedDate,PublishedBy,PublishedDate)
        VALUES(@NextID,N'03-Checklist-Photos-Summary.html',N'Checklist, foto, remark & Final Summary',N'staff',3,@Html_03,N'Checklist, foto, remark & Final Summary',N'staff',3,@Html_03,1,1,1,N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE());
    END;
    SELECT @DocumentID=HelpDocumentID FROM dbo.INSPEC_M_HelpDocument WHERE DocumentKey=N'03-Checklist-Photos-Summary.html';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentVersion WHERE HelpDocumentID=@DocumentID AND VersionNo=1)
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentVersionID),0)+1 FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentVersion(HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
        SELECT @NextID,@DocumentID,1,Title,Category,DisplayOrder,ContentHTML,'PUBLISHED',N'Migrasi awal dari file HTML Help Center',N'MIGRATION',GETDATE() FROM dbo.INSPEC_M_HelpDocument WHERE HelpDocumentID=@DocumentID;
    END;

    DECLARE @Html_04 NVARCHAR(MAX);
    SET @Html_04 = CAST(N'<article class="help-article" id="help-offline" data-help-category="offline">
                <div class="help-article-kicker">04 · OFFLINE & SYNC</div>
                <h2>Draft, koneksi dan sinkronisasi</h2>
                <p>Beberapa pemeriksaan tetap dapat dikerjakan saat koneksi internet tidak tersedia. Hasil dan foto akan tetap tersimpan di perangkat sampai koneksi tersedia dan hasilnya dikirim melalui Sync.</p>
                <figure class="help-ui-figure"><div class="help-ui-title">Proses pengiriman hasil pemeriksaan</div><img data-document-media-id="__M016__" src="/ToolsLib/INSPEC/Help/Images/ui-sync-progress.svg" alt="Proses pengiriman hasil pemeriksaan" loading="lazy" /><figcaption class="help-ui-caption">Saat Sync berjalan, INSPEC menampilkan pemberitahuan kemajuan pengiriman. Ikuti sampai proses selesai sebelum meninggalkan halaman.</figcaption></figure>
                <h3>Perbedaan Save Draft dan Submit</h3>
                <ul>
                    <li><strong>Save Draft:</strong> menyimpan pekerjaan yang belum selesai pada perangkat. Draft dapat dilanjutkan kembali oleh akun pemiliknya.</li>
                    <li><strong>Submit / Complete:</strong> menandai inspeksi selesai dan menyiapkan hasil pemeriksaan untuk dikirim. Jika perangkat offline, inspeksi tetap menunggu Sync.</li>
                    <li><strong>Synced:</strong> inspeksi telah berhasil disinkronkan dan sudah diterima oleh sistem.</li>
                </ul>
                <h3>Memahami indikator Sync</h3>
                <ul><li>Angka merah pada tombol Sync menunjukkan jumlah hasil pemeriksaan yang masih menunggu dikirim. Angka tidak muncul bila tidak ada hasil yang tertunda.</li><li>Tanda seru merah pada tombol Sync menandakan ada hasil pemeriksaan yang perlu ditinjau. Tanda ini bukan jumlah hasil yang menunggu dikirim.</li><li>Pemberitahuan kemajuan menunjukkan proses pengiriman sedang berjalan. Notification message (pesan pemberitahuan) digunakan untuk menyampaikan informasi atau hal yang perlu diperhatikan.</li><li>Status Online hanya menunjukkan perangkat terhubung ke internet. Untuk memastikan hasil pemeriksaan sudah terkirim, periksa status Sync dan daftar pemeriksaan.</li></ul>
                <h3>Menjalankan Sync</h3>
                <ol class="help-steps">
                    <li>Pastikan perangkat mempunyai koneksi internet yang stabil.</li>
                    <li>Login menggunakan akun pemilik inspeksi.</li>
                    <li>Tekan tombol <strong>Sync</strong> di bagian atas layar.</li>
                    <li>Tunggu proses selesai dan periksa angka Pending Sync serta daftar pemeriksaan.</li>
                    <li>Jika ada pesan gagal, baca pesan tersebut dan ikuti tindakan yang disarankan. Perbaiki koneksi atau data yang diminta, lalu ulangi Syn' AS NVARCHAR(MAX)) +
    N'c.</li>
                </ol>
                <div class="help-callout help-callout-danger"><i class="bi bi-shield-exclamation"></i><div><strong>Jangan gunakan pilihan Hapus Data atau Hapus Riwayat pada perangkat sebelum semua hasil Pending Sync berhasil dikirim.</strong><br />Draft dan foto yang belum terkirim dapat hilang bila data INSPEC pada perangkat dihapus atau perangkat diganti.</div></div>
                <h3>Data milik akun</h3>
                <p>Hasil pemeriksaan hanya dapat dikirim menggunakan akun petugas yang membuatnya. Jangan berpindah akun untuk mengirim inspeksi milik teknisi lain. Bila ada konflik sinkronisasi, periksa informasi konflik dan ikuti pilihan penyelesaian yang ditampilkan aplikasi.</p>
            
<section class="help-procedure">
<h3>Alur aman saat bekerja offline</h3>
<ol class="help-steps">
<li>Sebelum menuju area tanpa sinyal, buka INSPEC saat perangkat masih terhubung ke internet.</li>
<li>Pastikan daftar pekerjaan yang diperlukan sudah tersedia dan akun petugas yang benar sedang digunakan.</li>
<li>Kerjakan inspeksi dan gunakan Save Draft bila belum selesai. Tunggu pemberitahuan bahwa penyimpanan selesai sebelum menutup halaman INSPEC.</li>
<li>Jika inspeksi sudah lengkap, tekan Submit sesuai alur aplikasi. Submit tidak otomatis berarti hasil pemeriksaan sudah terkirim.</li>
<li>Setelah kembali mendapat koneksi, login dengan akun pemilik inspeksi lalu tekan Sync.</li>
<li>Tunggu hingga proses selesai. Periksa antrean Pending Sync dan status inspeksi. Ulangi Sync bila masih ada inspeksi yang tertahan.</li>

</ol>
<h3>Bedakan empat kondisi</h3>
<ul>
<li><strong>Draft:</strong> pekerjaan belum selesai dan masih bisa dilanjutkan.</li>

<li><strong>Pending Sync:</strong> data belum berhasil dikirim ke sistem.</li>
<li><strong>Synced:</strong> sistem sudah menerima hasil pemeriksaan. Baru setelah itu data dapat diproses di antrean pemeriksaan untuk ditinjau.</li>
</ul>
<div class="help-callout help-callout-danger"><i class="bi bi-exclamation-octagon"></i><div><strong>Jangan hapus data INSPEC dari perangkat saat masih ada Draft atau Pending Sync.</strong><br>Menghapus data aplikasi dapat menghilangkan hasil pemeriksaan dan foto yang belum terkirim. Hubungi administrator sebelum menghapus data INSPEC atau mengganti perangkat.</div></div>
</section>


<section class="help-procedure">
  <h3>Kapan Sync diperlukan?</h3>
  <ul>
    <li><strong>Mobile Inspection dan Dynamic Motor:</strong> Draft, hasil Submit, dan antrean pengiriman dapat tersimpan pada perangkat. Jalankan Sync saat Online setelah Submit.</li>
    <li><strong>Work Order PM:</strong> Save Draft dan Done menyimpan pekerjaan pada perangkat. Jalankan Sync sampai pengiriman dikonfirmasi.</li>
    <li><strong>Meter Reading:</strong> Save Draft menyimpan pembacaan pa' +
    N'da perangkat. Jalankan Sync sampai status menjadi SYNCED.</li>
    <li><strong>Lighting dan Parking:</strong> penyimpanan dilakukan dari halaman masing-masing. Tunggu pesan berhasil. Tombol Load Date atau Load Date / Shift hanya memuat data pilihan, bukan menyimpan hasil.</li>
  </ul>
  <h3>Memastikan Sync selesai</h3>
  <ol class="help-steps">
    <li>Saat perangkat sudah Online, tekan <strong>Sync</strong> pada bagian atas aplikasi.</li>
    <li>Tunggu sampai muncul pesan <strong>Sync Completed</strong>. Jangan menutup halaman selama proses masih berjalan.</li>
    <li>Periksa kembali jumlah Pending Sync dan status transaksi pada modul terkait.</li>
    <li>Jika masih ada status <strong>ERROR</strong> atau <strong>CONFLICT</strong>, baca keterangannya sebelum mencoba lagi.</li>
  </ol>
  <div class="help-callout help-callout-warning"><i class="bi bi-shield-exclamation"></i><div><strong>Jangan menghapus transaksi yang berstatus CONFLICT.</strong><br>Periksa alasan yang ditampilkan terlebih dahulu. Bila belum yakin cara memperbaikinya, minta bantuan supervisor atau administrator. Jangan menghapus data situs atau cache browser selama masih ada Draft atau transaksi yang menunggu Sync.</div></div>
</section>
</article>';
    SET @Html_04=REPLACE(@Html_04,N'__M016__',CONVERT(NVARCHAR(20),@Media_M016));
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK, HOLDLOCK) WHERE DocumentKey=N'04-Offline-and-Sync.html')
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocument(HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,PublishedTitle,PublishedCategory,PublishedDisplayOrder,PublishedContentHTML,PublishedVersionNo,IsPublished,IsActive,CreatedBy,CreatedDate,UpdatedBy,UpdatedDate,PublishedBy,PublishedDate)
        VALUES(@NextID,N'04-Offline-and-Sync.html',N'Draft, koneksi dan sinkronisasi',N'offline',4,@Html_04,N'Draft, koneksi dan sinkronisasi',N'offline',4,@Html_04,1,1,1,N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE());
    END;
    SELECT @DocumentID=HelpDocumentID FROM dbo.INSPEC_M_HelpDocument WHERE DocumentKey=N'04-Offline-and-Sync.html';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentVersion WHERE HelpDocumentID=@DocumentID AND VersionNo=1)
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentVersionID),0)+1 FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentVersion(HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
        SELECT @NextID,@DocumentID,1,Title,Category,DisplayOrder,ContentHTML,'PUBLISHED',N'Migrasi awal dari file HTML Help Center',N'MIGRATION',GETDATE() FROM dbo.INSPEC_M_HelpDocument WHERE HelpDocumentID=@DocumentID;
    END;

    DECLARE @Html_05 NVARCHAR(MAX);
    SET @Html_05 = CAST(N'<article class="help-article" id="help-spv" data-help-category="spv">
    <div class="help-article-kicker">05 · SUPERVISOR</div>
    <h2>SPV – Inspection Approval</h2>
    <p class="help-lead">Halaman Inspection Approval digunakan oleh SPV untuk memeriksa hasil inspeksi yang telah diselesaikan Staff. SPV memastikan data, jawaban checklist, foto, dan tindak lanjut sudah sesuai sebelum memberikan keputusan atau mengirim hasil yang telah disetujui kepada Chief.</p>

    <h3>1. Memahami antrean Outstanding</h3>
    <p>Tab <strong>Outstanding</strong> menampilkan inspeksi yang masih menunggu keputusan SPV. Setiap baris memuat nomor hasil inspeksi, jenis pemeriksaan, tanggal, jadwal, waktu mulai sampai selesai, nama teknisi, tanggal persetujuan/pengiriman, dan status.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Contoh Inspection Approval — antrean Outstanding</div>
      <img data-document-media-id="__M017__" src="/ToolsLib/INSPEC/Help/Images/ui-spv-approval-sample.svg" alt="Contoh antrean SPV berisi inspeksi yang berstatus Pending SPV" loading="lazy">
      <figcaption class="help-ui-caption">Data dalam gambar merupakan contoh latihan. Nomor inspeksi, nama petugas, jenis pemeriksaan, dan tanggal mengikuti data contoh untuk panduan.</figcaption>
    </figure>

    <h3>2. Memahami filter dan tab</h3>
    <p>Gunakan filter untuk menemukan inspeksi berdasarkan <strong>Profitcenter</strong>, <strong>Section</strong>, <strong>Batch Status</strong>, <strong>Inspection Type Code</strong>, <strong>Inspection Detail Code</strong>, <strong>Schedule Time</strong>, dan <strong>Template</strong>. Filter tanggal membantu mempersempit hasil sesuai periode yang diperlukan.</p>
    <ul>
      <li><strong>Batch Status – Not yet sent</strong>: menampilkan inspeksi yang belum dimasukkan ke batch Chief.</li>
      <li><strong>Batch Status – In CHIEF batch</strong>: menampilkan inspeksi yang sudah dimasukkan ke batch Chief.</li>
      <li><strong>OUTSTANDING</strong>: inspeksi yang masih menunggu keputusan SPV.</li>
      <li><strong>APPROVED</strong>: inspeksi yang sudah disetujui SPV. Tab ini menjadi tempat memilih inspeksi untuk dikirim kepada Chief.</li>
      <li><strong>BATCH SUBMITTED</strong>: inspeksi yang sudah dikirim dalam batch untuk ditinjau Chief. Status ini bukan berarti Chief sudah menyetujuinya.</li>
      <li><strong>VOID</strong>: inspeksi yang sudah dibatalkan melalui proses Void.</li>
    </ul>
    <p>Jenis rentang tanggal mengikuti tab yang sedang dibuka. Pada tab Approved, gunakan <strong>Inspection Date</strong> dan <strong>Approved Date</strong>. Pada Batch Submitted, gunakan <strong>Batch Sent Date</strong>. Pada Void, gunakan <strong>Void Date</strong>.</p>

    <h3>3. Buka nomor inspeksi dan periksa hasilnya</h3>
    <ol' AS NVARCHAR(MAX)) +
    N' class="help-steps">
      <li>Pilih satu nomor inspeksi pada kolom <strong>Trans No.</strong>.</li>
      <li>Periksa informasi pemeriksaan: jenis, lokasi, template, tanggal, jadwal, dan nama teknisi.</li>
      <li>Buka bagian <strong>PARAMETERS</strong> untuk memastikan lokasi dan jadwal yang dipilih sesuai penugasan.</li>
      <li>Buka bagian <strong>CHECKLIST</strong>. Periksa jawaban setiap item, nilai, remark, dan kondisi yang ditandai tidak normal atau kurang baik.</li>
      <li>Periksa foto BEFORE dan AFTER sesuai kebutuhan template. Pastikan foto menunjukkan lokasi dan objek yang sama serta cukup jelas untuk mendukung hasil pemeriksaan.</li>
      <li>Baca Final Inspection Summary. Bila ada Follow Up, periksa Responsible Section dan uraian pekerjaan agar tindak lanjut dapat dipahami tim penerima.</li>
      <li>Bila diperlukan, baca Supervisor Remark sebagai catatan hasil pemeriksaan.</li>
    </ol>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Tampilan pemeriksaan detail oleh SPV</div>
      <img data-document-media-id="__M018__" src="/ToolsLib/INSPEC/Help/Images/ui-spv-approval.svg" alt="Tampilan detail Inspection Approval untuk memeriksa parameter dan checklist" loading="lazy">
      <figcaption class="help-ui-caption">Buka detail inspeksi sebelum memberikan keputusan. Jangan hanya mengandalkan informasi ringkas pada daftar.</figcaption>
    </figure>

    <figure class="help-photo">
      <img data-document-media-id="__M019__" src="/ToolsLib/INSPEC/Help/Images/spv-field-review.jpg" alt="Supervisor dan teknisi meninjau hasil pemeriksaan pada perangkat" loading="lazy">
      <figcaption>Contoh diskusi lapangan ketika SPV memeriksa hasil bersama teknisi. Keputusan akhir tetap dilakukan setelah bukti pada inspeksi ditinjau. <span>Ilustrasi fotorealistis, bukan foto inspeksi aktual.</span></figcaption>
    </figure>

    <h3>4. Approve atau Void</h3>
    <p>Setelah semua bukti diperiksa, pilih tindakan yang sesuai.</p>
    <ul>
      <li><strong>Approve</strong> — digunakan bila inspeksi sudah diperiksa dan hasilnya dapat diterima.</li>
      <li><strong>Void</strong> — digunakan bila inspeksi memang harus dibatalkan. Isi alasan yang jelas agar petugas memahami penyebab pembatalan.</li>
    </ul>
    <p>Kotak pilihan dapat digunakan untuk memilih beberapa inspeksi, lalu menjalankan tindakan yang tersedia. Sebelum menekan tombol, periksa jumlah dan nomor inspeksi yang terpilih. Jangan memilih semua baris hanya untuk mempercepat proses bila belum seluruhnya diperiksa.</p>

    <h3>5. Mengirim inspeksi yang sudah disetujui kepada Chief</h3>
    <p>Pengiriman dilakukan dari tab <strong>Approved</strong>. Pilih inspeksi yang sudah berstatus SPV Approved dan memenuhi ketentuan pengiriman. Untuk menjaga konsistensi pemeriks' +
    N'aan, inspeksi yang dipilih harus berasal dari alur persetujuan yang sama. Jangan mencampur inspeksi yang diproses melalui alur persetujuan berbeda dalam satu pengiriman.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Daftar Approved dengan tombol Send to CHIEF</div>
      <img data-document-media-id="__M020__" src="/ToolsLib/INSPEC/Help/Images/ui-spv-approval-send-chief.svg" alt="Tampilan daftar inspeksi Approved dengan tombol Send to CHIEF" loading="lazy">
      <figcaption class="help-ui-caption">Tombol Send to CHIEF digunakan untuk mengirim inspeksi yang dipilih setelah SPV memastikan data dan jumlah pilihannya benar.</figcaption>
    </figure>
    <ol class="help-steps">
      <li>Buka tab <strong>Approved</strong>.</li>
      <li>Atur filter Profitcenter, Section, jenis pemeriksaan, detail pemeriksaan, Template, dan periode tanggal bila diperlukan.</li>
      <li>Pilih <strong>Not yet sent</strong> pada Batch Status untuk memudahkan pencarian inspeksi yang belum dikirim.</li>
      <li>Centang inspeksi yang akan dikirim. Periksa kembali nomor inspeksi dan angka <strong>Selected</strong>.</li>
      <li>Gunakan <strong>Preview</strong> bila perlu memeriksa laporan dari inspeksi yang dipilih.</li>
      <li>Tekan <strong>Send to CHIEF</strong> untuk memasukkan inspeksi terpilih ke batch Chief.</li>
      <li>Buka tab <strong>Batch Submitted</strong> untuk memastikan inspeksi sudah tercatat sebagai bagian dari batch yang dikirim.</li>
    </ol>
    <div class="help-callout help-callout-warning">
      <i class="bi bi-exclamation-triangle"></i>
      <div><strong>Periksa pilihan sebelum menekan Send to CHIEF.</strong><br>
        Pastikan semua inspeksi sudah disetujui SPV, berasal dari alur persetujuan yang sama, dan tidak ada inspeksi yang ikut terpilih secara tidak sengaja.
      </div>
    </div>

    <h3>6. Email approval otomatis untuk Chief</h3>
    <p>Setelah batch dikirim, email pemberitahuan approval akan dikirim otomatis melalui jadwal yang berjalan di server. Pengiriman email mengikuti jadwal yang telah ditetapkan oleh pengelola sistem. SPV tidak perlu mengirim email secara manual.</p>
    <p>Email ditujukan kepada Chief yang berwenang memeriksa batch. Isinya mencakup nomor batch, Profitcenter, rentang tanggal inspeksi, tanggal persetujuan SPV, waktu batch dikirim, jumlah inspeksi, jumlah file laporan XLSX, serta ringkasan template inspeksi.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Contoh email approval yang diterima Chief</div>
      <img data-document-media-id="__M021__" src="/ToolsLib/INSPEC/Help/Images/ui-chief-approval-email.svg" alt="Contoh email approval batch INSPEC dengan informasi batch, ringkasan template, tautan Download Reports dan Approve All Inspection" loading="laz' +
    N'y">
      <figcaption class="help-ui-caption">Contoh body email sederhana seperti pesan email biasa. Tautan laporan dan approval ditampilkan sebagai teks hyperlink, bukan tombol khusus.</figcaption>
    </figure>
    <p>Di dalam email terdapat dua tautan utama:</p>
    <ul>
      <li><strong>Download Reports</strong> — membuka halaman untuk mengunduh file laporan yang tersedia pada batch tersebut. Jumlah file laporan ditampilkan pada bagian informasi batch.</li>
      <li><strong>Approve All Inspection</strong> — membuka proses persetujuan untuk seluruh inspeksi dalam batch. Tautan approval ditujukan khusus kepada NIK Chief penerima dan hanya dapat digunakan satu kali. Jika Chief lain sudah lebih dahulu melakukan approval, tautan tersebut otomatis tidak berlaku.</li>
    </ul>
    <div class="help-callout help-callout-warning">
      <i class="bi bi-shield-exclamation"></i>
      <div><strong>Jangan meneruskan tautan approval kepada orang lain.</strong><br>
        Tautan tersebut bersifat khusus untuk Chief penerima. Bila tautan sudah tidak berlaku karena batch telah disetujui Chief lain, gunakan halaman INSPEC untuk melihat status batch terbaru.
      </div>
    </div>

    <div class="help-callout help-callout-info">
      <i class="bi bi-info-circle"></i>
      <div><strong>Peran SPV dan Chief berbeda.</strong><br>
        SPV memeriksa dan menyetujui hasil inspeksi, kemudian mengirimkannya dalam batch. Chief melakukan pemeriksaan dan persetujuan tahap berikutnya melalui INSPEC atau tautan approval pada email.
      </div>
    </div>
  
<section class="help-procedure">
  <h3>Catatan penting untuk keputusan SPV</h3>
  <ul>
    <li>Proses approval Inspection umum dilakukan saat perangkat <strong>Online</strong>. Jika Offline, sambungkan perangkat ke internet dan buka kembali antrean persetujuan.</li>
    <li>Sebelum Approve atau Void, periksa bagian PARAMETERS, seluruh CHECKLIST, remark, foto, Final Inspection Summary, dan Follow Up bila tersedia.</li>
    <li>Gunakan <strong>Preview</strong> atau <strong>Preview Reports</strong> untuk membaca laporan sebelum mengambil keputusan.</li>
    <li><strong>Send to CHIEF</strong> digunakan dari daftar inspeksi yang sudah disetujui SPV, bila tombol tersebut tersedia untuk alur inspeksi yang sedang diproses. Pastikan pilihan inspeksi sudah benar sebelum mengirim.</li>
  </ul>
  <h3>Follow Up dan Work Order internal</h3>
  <p>Rekomendasi Follow Up dari Staff belum langsung menjadi Work Order. Work Order internal dibuat setelah SPV menyetujui inspeksi yang memiliki rekomendasi Follow Up yang valid. Pastikan <strong>Responsible Section</strong> dan uraian pekerjaan sudah jelas agar bagian penerima memahami lokasi serta pekerjaan yang perlu dilakukan.</p>
</section>
</article>';
    SET @Html_05=REPLACE(@Html_05,N'__M017__',CONVERT(NVARCHAR(20),@Media_M017));
    SET @Html_05=REPLACE(@Html_05,N'__M018__',CONVERT(NVARCHAR(20),@Media_M018));
    SET @Html_05=REPLACE(@Html_05,N'__M019__',CONVERT(NVARCHAR(20),@Media_M019));
    SET @Html_05=REPLACE(@Html_05,N'__M020__',CONVERT(NVARCHAR(20),@Media_M020));
    SET @Html_05=REPLACE(@Html_05,N'__M021__',CONVERT(NVARCHAR(20),@Media_M021));
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK, HOLDLOCK) WHERE DocumentKey=N'05-SPV-Inspection-Approval.html')
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocument(HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,PublishedTitle,PublishedCategory,PublishedDisplayOrder,PublishedContentHTML,PublishedVersionNo,IsPublished,IsActive,CreatedBy,CreatedDate,UpdatedBy,UpdatedDate,PublishedBy,PublishedDate)
        VALUES(@NextID,N'05-SPV-Inspection-Approval.html',N'SPV – Inspection Approval',N'spv',5,@Html_05,N'SPV – Inspection Approval',N'spv',5,@Html_05,1,1,1,N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE());
    END;
    SELECT @DocumentID=HelpDocumentID FROM dbo.INSPEC_M_HelpDocument WHERE DocumentKey=N'05-SPV-Inspection-Approval.html';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentVersion WHERE HelpDocumentID=@DocumentID AND VersionNo=1)
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentVersionID),0)+1 FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentVersion(HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
        SELECT @NextID,@DocumentID,1,Title,Category,DisplayOrder,ContentHTML,'PUBLISHED',N'Migrasi awal dari file HTML Help Center',N'MIGRATION',GETDATE() FROM dbo.INSPEC_M_HelpDocument WHERE HelpDocumentID=@DocumentID;
    END;

    DECLARE @Html_06 NVARCHAR(MAX);
    SET @Html_06 = CAST(N'<article class="help-article" id="help-chief" data-help-category="chief">
    <div class="help-article-kicker">06 · CHIEF</div>
    <h2>Chief – Batch Approval</h2>
    <p class="help-lead">Halaman Chief Batch Approval digunakan untuk meninjau kumpulan inspeksi yang telah diperiksa dan dikirim oleh SPV. Chief memeriksa daftar batch, membuka seluruh hasil pemeriksaan di dalamnya, meninjau laporan, lalu memberikan persetujuan akhir.</p>

    <h3>1. Memahami daftar Outstanding Batch</h3>
    <p>Tab Outstanding Batch berisi kumpulan inspeksi yang masih menunggu keputusan Chief. Satu batch dapat berisi inspeksi dari beberapa Section sesuai pengelompokan yang digunakan pada proses pengiriman.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Contoh Chief Batch Approval — Outstanding Batch</div>
      <img data-document-media-id="__M022__" src="/ToolsLib/INSPEC/Help/Images/ui-chief-batch-sample.svg" alt="Daftar dua batch yang menunggu persetujuan Chief" loading="lazy">
      <figcaption class="help-ui-caption">Nomor batch, Section, nama SPV, tanggal, jumlah inspeksi, dan status pada gambar merupakan contoh latihan.</figcaption>
    </figure>

    <h3>2. Arti kolom pada daftar batch</h3>
    <ul>
      <li><strong>No.</strong> — nomor urut batch pada daftar.</li>
      <li><strong>Batch</strong> — nomor kelompok inspeksi. Klik nomor ini untuk membuka isi batch.</li>
      <li><strong>Section</strong> — kelompok bagian yang tercakup dalam batch, misalnya ELEC; EPGD; MECH.</li>
      <li><strong>SPV Approved</strong> — nama supervisor yang menyetujui serta tanggal persetujuannya.</li>
      <li><strong>Chief Approved</strong> — tanggal persetujuan Chief. Tanda “-” pada contoh berarti batch belum memperoleh persetujuan Chief.</li>
      <li><strong>Inspection</strong> — jumlah inspeksi inspeksi di dalam batch.</li>
      <li><strong>Sent</strong> — waktu batch dikirim untuk ditinjau.</li>
      <li><strong>Status</strong> — <strong>PENDING</strong> berarti batch masih menunggu keputusan Chief.</li>
    </ul>

    <h3>3. Contoh membaca isi dua batch</h3>
    <div class="help-role-grid">
      <div><span class="help-role-label">BATCH 2026120027</span><p>Mencakup ELEC, EPGD, dan MECH. Persetujuan SPV tercatat atas nama Kuat Suko Pamuji, Nursidik, dan Taufik Rohman pada 12-Dec-2026 08:12. Ada 6 inspeksi dan batch dikirim 13-Dec-2026 06:00. Status masih PENDING.</p></div>
      <div><span class="help-role-label">BATCH 2026120024</span><p>Mencakup ELEC, EPGD, dan MECH. Nama SPV yang tercatat sama dengan contoh batch pertama, dengan tanggal 11-Dec-2026 04:49. Ada 5 inspeksi dan batch dikirim 12-Dec-2026 06:00. Status masih PENDING.</p></div>
    </div>

    <h3>4. Buka dan periksa seluruh isi batch</h3>
    <ol class="help-steps">
      <li>Pasti' AS NVARCHAR(MAX)) +
    N'kan Company / Location dan filter tanggal persetujuan SPV sesuai dengan batch yang ingin diperiksa.</li>
      <li>Klik nomor batch, misalnya <strong>2026120027</strong>.</li>
      <li>Periksa jumlah inspeksi di dalam batch. Pada contoh pertama, pastikan seluruh 6 inspeksi ditinjau, bukan hanya baris yang pertama terlihat.</li>
      <li>Gunakan filter Section, jenis pemeriksaan, atau detail lokasi untuk menemukan inspeksi tertentu. Kembalikan filter ke seluruh data ketika melakukan pemeriksaan akhir.</li>
      <li>Buka setiap nomor inspeksi dan periksa informasi pekerjaan, jawaban checklist, remark, foto, Final Inspection Summary, serta Follow Up bila ada.</li>
      <li>Gunakan tombol halaman berikutnya bila seluruh hasil pemeriksaan belum terlihat dalam satu halaman.</li>
      <li>Pilih <strong>Preview Reports</strong> untuk melihat laporan yang tersedia. Pastikan file dapat dibuka dan isinya sesuai dengan inspeksi pada batch.</li>
    </ol>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Chief Batch Detail — Daftar Inspeksi dalam Batch</div>
      <img data-document-media-id="__M023__" src="/ToolsLib/INSPEC/Help/Images/ui-chief-batch.svg" alt="Tampilan detail batch Chief yang menampilkan daftar inspeksi, filter, tombol persetujuan, dan navigasi halaman" loading="lazy">
      <figcaption class="help-ui-caption">Tampilan ini muncul setelah nomor batch diklik. Periksa daftar inspeksi yang tergabung dalam batch tersebut sebelum memberikan persetujuan.</figcaption>
    </figure>

    <h3>5. Mengembalikan atau membatalkan inspeksi yang bermasalah</h3>
    <p>Bila ditemukan inspeksi yang tidak layak disetujui, gunakan pilihan Void yang tersedia untuk inspeksi tersebut dan isi alasan yang dapat dipahami. Periksa nomor inspeksi yang dicentang sebelum menjalankan tindakan.</p>
    <p>Tindakan <strong>Void All</strong> memiliki dampak pada seluruh inspeksi dalam cakupan batch. Gunakan hanya setelah memastikan seluruh daftar, jumlah inspeksi, dan alasan pembatalannya benar.</p>

    <h3>6. Approve Batch</h3>
    <p>Tekan <strong>Approve Batch</strong> hanya setelah seluruh inspeksi dan laporan selesai diperiksa. Baca dialog konfirmasi dan pastikan batch yang dipilih benar. Persetujuan Chief merupakan tahap akhir pada alur persetujuan batch.</p>
    <ol class="help-steps">
      <li>Pastikan tidak ada inspeksi yang belum ditinjau.</li>
      <li>Pastikan laporan dapat dilihat dan sesuai dengan isi batch.</li>
      <li>Tangani inspeksi yang perlu dibatalkan atau dikembalikan sebelum persetujuan.</li>
      <li>Tekan Approve Batch dan konfirmasi tindakan.</li>
      <li>Kembali ke daftar batch dan periksa bahwa statusnya sudah berubah sesuai hasil persetujuan.</li>
    </ol>

    <h3>7. Perbedaan Outstanding Batch dan Outstanding Inspec' +
    N'tion</h3>
    <p><strong>Outstanding Batch</strong> adalah daftar kumpulan inspeksi yang menunggu keputusan Chief. <strong>Outstanding Inspection</strong> adalah pemantauan jadwal pekerjaan yang belum memiliki inspeksi inspeksi selesai dan cocok dengan jadwal tersebut. Keduanya memiliki tujuan yang berbeda.</p>

    <div class="help-callout help-callout-warning">
      <i class="bi bi-shield-exclamation"></i>
      <div><strong>Persetujuan batch harus dilakukan dengan teliti.</strong><br>
        Jangan menyetujui batch hanya karena jumlah inspeksi terlihat sesuai atau laporan berhasil dibuka. Pastikan seluruh inspeksi, foto, temuan, dan tindak lanjut di dalamnya sudah ditinjau.
      </div>
    </div>
  
<section class="help-procedure">
  <h3>Filter dan tindakan pada batch</h3>
  <ol class="help-steps">
    <li>Pilih <strong>Outstanding Batch</strong>, lalu gunakan filter Section dan tanggal persetujuan SPV untuk menemukan batch yang akan diperiksa.</li>
    <li>Buka nomor batch dan tinjau seluruh daftar inspeksi di dalamnya. Gunakan <strong>Preview Reports</strong> untuk membaca laporan yang tersedia.</li>
    <li>Jika hanya beberapa inspeksi yang perlu dibatalkan, pilih inspeksi tersebut lalu gunakan <strong>Void Selected</strong>. Gunakan <strong>Void All</strong> hanya bila seluruh inspeksi dalam cakupan batch memang harus dibatalkan.</li>
    <li>Isi alasan Void dengan jelas dan periksa kembali pilihan sebelum konfirmasi.</li>
    <li>Jika seluruh isi batch sudah sesuai, tekan <strong>Approve Batch</strong> dan konfirmasi.</li>
  </ol>
  <div class="help-callout help-callout-warning"><i class="bi bi-shield-exclamation"></i><div><strong>Periksa sebelum menyetujui.</strong><br>Batch yang sudah berstatus Approved tidak dapat di-Void melalui tindakan yang sama. Pastikan nomor batch, seluruh inspeksi, dan pilihan tindakan sudah benar sebelum konfirmasi.</div></div>
</section>
</article>';
    SET @Html_06=REPLACE(@Html_06,N'__M022__',CONVERT(NVARCHAR(20),@Media_M022));
    SET @Html_06=REPLACE(@Html_06,N'__M023__',CONVERT(NVARCHAR(20),@Media_M023));
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK, HOLDLOCK) WHERE DocumentKey=N'06-Chief-Batch-Approval.html')
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocument(HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,PublishedTitle,PublishedCategory,PublishedDisplayOrder,PublishedContentHTML,PublishedVersionNo,IsPublished,IsActive,CreatedBy,CreatedDate,UpdatedBy,UpdatedDate,PublishedBy,PublishedDate)
        VALUES(@NextID,N'06-Chief-Batch-Approval.html',N'Chief – Batch Approval',N'chief',6,@Html_06,N'Chief – Batch Approval',N'chief',6,@Html_06,1,1,1,N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE());
    END;
    SELECT @DocumentID=HelpDocumentID FROM dbo.INSPEC_M_HelpDocument WHERE DocumentKey=N'06-Chief-Batch-Approval.html';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentVersion WHERE HelpDocumentID=@DocumentID AND VersionNo=1)
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentVersionID),0)+1 FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentVersion(HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
        SELECT @NextID,@DocumentID,1,Title,Category,DisplayOrder,ContentHTML,'PUBLISHED',N'Migrasi awal dari file HTML Help Center',N'MIGRATION',GETDATE() FROM dbo.INSPEC_M_HelpDocument WHERE HelpDocumentID=@DocumentID;
    END;

    DECLARE @Html_07 NVARCHAR(MAX);
    SET @Html_07 = CAST(N'<article class="help-article" id="help-schedule" data-help-category="schedule">
                <div class="help-article-kicker">07 · PEMANTAUAN JADWAL</div>
                <h2>Outstanding Inspection</h2>
                <p>Tab <strong>Outstanding Inspection</strong> pada halaman Chief adalah daftar pemantauan jadwal. Tab ini berbeda dari Outstanding Batch: fungsinya menunjukkan jadwal inspeksi yang belum memiliki inspeksi Complete pada tanggal yang dipilih.</p>
                <figure class="help-ui-figure"><div class="help-ui-title">Chief — Daftar Outstanding Inspection</div><img data-document-media-id="__M024__" src="/ToolsLib/INSPEC/Help/Images/ui-chief-outstanding.svg" alt="Daftar Outstanding Inspection untuk Chief" loading="lazy" /></figure>
                <h3>Filter yang tersedia</h3>
                <ul>
                    <li><strong>Inspection Date:</strong> tanggal yang akan diperiksa. Awalnya menggunakan tanggal hari ini.</li>
                    <li><strong>Profit Center:</strong> tersedia untuk login administrator <strong>administrator</strong>.</li>
                    <li><strong>Section:</strong> membatasi jadwal berdasarkan Section yang dapat diakses.</li>
                    <li><strong>Inspection Type:</strong> memilih jenis inspeksi.</li>
                    <li><strong>Detail Type:</strong> memilih detail di bawah Inspection Type yang dipilih.</li>
                </ul>
                <h3>Membaca hasil</h3>
                <ul>
                    <li><strong>Inspection Type:</strong> gabungan nama Inspection Type dan Detail Name.</li>
                    <li><strong>Schedule Time:</strong> daftar waktu yang masih belum ditemukan sebagai inspeksi Complete untuk tanggal dan kombinasi Section, Type, serta Detail tersebut.</li>
                    <li><strong>Urutkan daftar:</strong> klik judul kolom Inspection Type untuk mengurutkan A–Z; klik kembali untuk Z–A.</li>
                    <li><strong>Pindah halaman:</strong> pilih 10, 20, 50, atau 100 baris per halaman, kemudian gunakan tombol First / Previous / Next / Last atau pilih nomor halaman.</li>
                </ul>
                <div class="help-callout help-callout-info"><i class="bi bi-lightbulb-fill"></i><div><strong>Bagaimana satu jadwal dianggap selesai?</strong><br />Daftar ini memeriksa inspeksi aktif dengan status <strong>DONE</strong> yang cocok dengan Company, Location, Section, Inspection Type, Detail, tanggal inspeksi, dan Schedule Time. Approval SPV atau Chief bukan syarat agar jadwal tersebut dihitung selesai.</div></div>
                <p>Jadwal yang belum terlihat sebagai selesai dapat tetap muncul bila hasil pemeriksaan belum berhasil dikirim melalui Sync. Pastikan juga waktu jadwal yang dipilih pada inspeksi Staff sesuai dengan jadwal yang sudah di' AS NVARCHAR(MAX)) +
    N'tetapkan.</p>
            
<section class="help-procedure">
<h3>Langkah SPV / Chief memantau jadwal</h3>
<ol class="help-steps">
<li>Buka menu Outstanding Inspection pada halaman yang menyediakan daftar pemantauan jadwal.</li>
<li>Atur Inspection Date sesuai tanggal yang ingin diawasi. Default tanggal mengikuti hari ini; ubah bila ingin memeriksa tanggal sebelumnya.</li>
<li>Untuk akun administrator, pilih Profit Center bila pilihan tersebut tersedia. Akun lain hanya melihat cakupan yang diizinkan.</li>
<li>Pilih Section, Inspection Type, lalu Detail Type. Pilihan detail mengikuti Inspection Type yang dipilih.</li>
<li>Periksa kolom Inspection Type dan Schedule Time. Slot yang muncul adalah jadwal yang belum ditemukan sebagai inspeksi DONE yang cocok.</li>

<li>Gunakan tombol halaman dan pilihan jumlah baris untuk memeriksa seluruh daftar. Jangan mengambil kesimpulan hanya dari halaman pertama.</li>
</ol>
<h3>Contoh membaca kondisi</h3>
<ul>
<li>Slot masih muncul dan teknisi belum membuat inspeksi: jadwal belum dikerjakan.</li>

<li>Slot hilang setelah Sync: hasil pemeriksaan DONE yang sesuai sudah diterima sistem; ini bukan berarti SPV / Chief sudah approve.</li>
</ul>
</section>

</article>';
    SET @Html_07=REPLACE(@Html_07,N'__M024__',CONVERT(NVARCHAR(20),@Media_M024));
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK, HOLDLOCK) WHERE DocumentKey=N'07-Outstanding-Inspection.html')
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocument(HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,PublishedTitle,PublishedCategory,PublishedDisplayOrder,PublishedContentHTML,PublishedVersionNo,IsPublished,IsActive,CreatedBy,CreatedDate,UpdatedBy,UpdatedDate,PublishedBy,PublishedDate)
        VALUES(@NextID,N'07-Outstanding-Inspection.html',N'Outstanding Inspection',N'schedule',7,@Html_07,N'Outstanding Inspection',N'schedule',7,@Html_07,1,1,1,N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE());
    END;
    SELECT @DocumentID=HelpDocumentID FROM dbo.INSPEC_M_HelpDocument WHERE DocumentKey=N'07-Outstanding-Inspection.html';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentVersion WHERE HelpDocumentID=@DocumentID AND VersionNo=1)
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentVersionID),0)+1 FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentVersion(HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
        SELECT @NextID,@DocumentID,1,Title,Category,DisplayOrder,ContentHTML,'PUBLISHED',N'Migrasi awal dari file HTML Help Center',N'MIGRATION',GETDATE() FROM dbo.INSPEC_M_HelpDocument WHERE HelpDocumentID=@DocumentID;
    END;

    DECLARE @Html_08 NVARCHAR(MAX);
    SET @Html_08 = CAST(N'<article class="help-article" id="help-workorder" data-help-category="modules">
                <div class="help-article-kicker">08 · MODUL OPERASIONAL</div>
                <h2>Work Orders</h2>
                <p>Gunakan Work Orders untuk melihat dan menjalankan pekerjaan yang ditugaskan, atau memeriksa hasil pekerjaan sesuai hak akses akun.</p>
                
                <figure class="help-ui-figure"><div class="help-ui-title">Daftar pekerjaan Work Orders</div><img data-document-media-id="__M025__" src="/ToolsLib/INSPEC/Help/Images/ui-workorder.svg" alt="Daftar pekerjaan Work Orders" loading="lazy" /></figure>
                <ul>
                    <li>Gunakan daftar Work Orders untuk menemukan nomor WO dan membuka detail pekerjaan.</li>
                    <li>Periksa informasi pekerjaan yang ditampilkan sebelum mengisi hasil.</li>
                    <li>Isi hasil pekerjaan dan catatan sesuai instruksi pada WO. Jangan mengisi hasil pengukuran berdasarkan perkiraan.</li>
                    <li>Petugas yang memberi persetujuan perlu membuka daftar approval dan memeriksa hasil sebelum mengambil tindakan.</li>
                </ul>
                <p>Daftar dan tindakan yang tersedia dapat berbeda menurut hak akses serta pengaturan Company / Location.</p>
            
<section class="help-procedure">
<h3>Alur teknisi menangani Work Order</h3>
<ol class="help-steps">
<li>Buka Work Orders dan cari nomor WO dari daftar atau gunakan pencarian atau pemindai bila tersedia.</li>
<li>Buka detail WO. Cocokkan nomor WO, peralatan / lokasi, Section penanggung jawab, due date, dan instruksi pekerjaan.</li>
<li>Baca seluruh informasi pekerjaan dan ketentuan keselamatan sebelum mulai. Pastikan izin kerja dan alat pelindung diri sudah sesuai.</li>
<li>Catat hasil pengukuran sesuai alat ukur dan satuan yang diminta. Jangan mengisi angka perkiraan.</li>
<li>Isi remark untuk kondisi abnormal, pekerjaan yang belum selesai, atau hambatan lapangan. Lampirkan foto sesuai instruksi WO.</li>
<li>Gunakan Save Draft bila pekerjaan masih berjalan. Setelah selesai, periksa kembali semua kolom lalu tekan Done sesuai alur yang tersedia.</li>
<li>Jika hasil pekerjaan belum terkirim, jalankan Sync dan pastikan pengiriman berhasil.</li>
</ol>
<h3>Alur petugas yang memberi persetujuan</h3>
<p>Petugas yang memberi persetujuan membuka daftar approval dan memeriksa detail pekerjaan, hasil yang dicatat, remark, foto, serta kelengkapannya. Approve hanya bila bukti cukup. Jika perlu perbaikan, gunakan tindakan pengembalian / void yang tersedia dan berikan alasan spesifik.</p>
</section>

<section class="help-procedure">
 <h3>Jenis pekerjaan yang perlu dibedakan</h3>
 <div class="help-role-grid">
  <div><span class="help-role-label">INTERNAL WORK ORDER / FOLLOW UP</span><p>Perinta' AS NVARCHAR(MAX)) +
    N'h kerja untuk menindaklanjuti temuan inspeksi atau rekomendasi Follow Up. Periksa lokasi, bagian penanggung jawab, uraian pekerjaan, dan bukti inspeksi sebelum mulai.</p></div>
  <div><span class="help-role-label">WO PM DARI e-PIP</span><p>Pekerjaan perawatan berkala yang diterima dari e-PIP. Gunakan nomor WO dan petunjuk pekerjaan yang tersedia. Jangan membuat pekerjaan baru untuk hal yang sama.</p></div>
 </div>
 <h3>Petugas – menyelesaikan WO Follow Up / PM</h3>
 <ol class="help-steps">
  <li>Buka daftar Work Orders dan pilih tab atau status yang sesuai, misalnya Pending atau Draft.</li>
  <li>Cari nomor WO. Untuk WO PM, cocokkan nomor referensi e-PIP. Untuk Internal WO, buka hasil inspeksi atau Follow Up asal bila tersedia.</li>
  <li>Periksa uraian pekerjaan, peralatan, lokasi, bagian penanggung jawab, batas waktu, dan tindakan yang diminta.</li>
  <li>Jika pekerjaan memerlukan koordinasi dengan bagian lain, pastikan penanggung jawab sudah jelas sebelum mulai.</li>
  <li>Lakukan pekerjaan sesuai izin kerja dan prosedur keselamatan. Catat hasil sebelum dan sesudah pekerjaan sesuai kolom yang ditampilkan.</li>
  <li>Ambil foto bukti sebelum dan sesudah sesuai instruksi. Pastikan foto menunjukkan peralatan dan kondisi yang benar.</li>
  <li>Isi remark bila pekerjaan belum dapat diselesaikan, material belum tersedia, atau ditemukan kondisi tambahan. Jangan menandai Done bila pekerjaan belum selesai.</li>
  <li>Gunakan Save Draft untuk pekerjaan yang masih berjalan. Setelah lengkap, gunakan Done / Submit sesuai tombol yang tersedia, lalu jalankan Sync bila hasil masih menunggu dikirim.</li>
 </ol>
 <h3>SPV – pemeriksaan acak di lapangan</h3>
 <ol class="help-steps">
  <li>Buka daftar pemeriksaan acak yang tersedia pada halaman SPV.</li>
  <li>Pilih periode, Section, lokasi, jenis pekerjaan, atau nomor WO sesuai instruksi.</li>
  <li>Buka hasil pekerjaan yang dipilih dan bandingkan laporan teknisi dengan keadaan sebenarnya di lapangan.</li>
  <li>Periksa identitas peralatan, pekerjaan yang dilakukan, hasil pengukuran, remark, dan foto BEFORE / AFTER.</li>
  <li>Catat hasil pemeriksaan. Bila ada perbedaan, jelaskan secara spesifik dan teruskan melalui proses koreksi atau approval yang berlaku.</li>
  <li>Jangan mengubah hasil teknisi hanya untuk menyesuaikannya dengan hasil pemeriksaan. Simpan bukti dan catatan sesuai keadaan sebenarnya.</li>
 </ol>
 <div class="help-callout help-callout-info"><i class="bi bi-info-circle"></i><div>Nama tab, pilihan penyaringan, dan tombol Work Order dapat berbeda menurut jenis pekerjaan dan hak akses akun. Ikuti tombol yang benar-benar ditampilkan aplikasi.</div></div>
 </section>
<figure class="help-photo"><img data-document-media-id="__M026__" src="/ToolsLib/INSPEC/Help/Images/pump-inspection.jpg" alt="Teknisi melaku' +
    N'kan pemeriksaan pada instalasi pompa dan pressure gauge" loading="lazy" /><figcaption>Contoh teknisi melakukan pemeriksaan instalasi pompa sebelum mencatat hasil pekerjaan Work Order. <span>Ilustrasi fotorealistis hasil generasi AI, bukan foto dokumentasi inspeksi aktual.</span></figcaption></figure>

<section class="help-procedure">
  <h3>Work Order Preventive Maintenance (WO PM) dari e-PIP</h3>
  <p>WO PM dibuat dari jadwal perawatan berkala di e-PIP. Saat Online, jalankan Sync untuk memuat WO dan checklist yang sesuai dengan Company, Location, Section, serta hak akses petugas.</p>
  <ol class="help-steps">
    <li>Buka Work Orders dan pilih tab <strong>Pending</strong>, <strong>Draft</strong>, atau <strong>Submitted</strong> sesuai pekerjaan yang dicari.</li>
    <li>Cari berdasarkan nomor WO, Equipment Code, atau deskripsi pekerjaan.</li>
    <li>Buka WO yang ditugaskan. Cocokkan equipment, lokasi, uraian pekerjaan, dan template.</li>
    <li>Isi seluruh bagian checklist dan lampirkan foto BEFORE / AFTER sesuai ketentuan template.</li>
    <li>Untuk foto WO, batas pada panduan ini adalah maksimal dua foto pada setiap slot foto yang aktif dan ukuran file maksimal 2 MB sebelum kompresi.</li>
    <li>Tekan <strong>Save Draft</strong> bila pekerjaan belum selesai. Tekan <strong>Done</strong> bila seluruh data sudah lengkap dan valid.</li>
    <li>Jalankan Sync dan pastikan pekerjaan sudah diterima. Done menandai pekerjaan selesai pada perangkat, sedangkan Sync mengirimkan hasilnya.</li>
  </ol>
  <h3>Sampling lapangan oleh SPV</h3>
  <p>Sebagian WO PM dapat ditandai sebagai <strong>SAMPLING</strong>. SPV perlu memeriksa equipment secara fisik dan membandingkan kondisi di lapangan dengan checklist serta foto yang dikirim teknisi.</p>
  <ol class="help-steps">
    <li>Buka WO sampling pada bagian persetujuan SPV dan periksa hasil teknisi.</li>
    <li>Kunjungi equipment yang bersangkutan dan lampirkan setidaknya satu <strong>Foto SAMPLING</strong>. Foto ini berbeda dari foto BEFORE / AFTER milik teknisi.</li>
    <li>Isi <strong>Supervisor Remark</strong> dengan hasil pemeriksaan lapangan.</li>
    <li>Tekan <strong>Approve</strong> bila hasil sesuai. Gunakan <strong>Void</strong> dan isi alasan bila pekerjaan perlu dikembalikan.</li>
    <li>Jika tindakan SPV tersimpan saat Offline, jalankan Sync sampai tindakan tersebut terkirim.</li>
  </ol>
</section>
</article>';
    SET @Html_08=REPLACE(@Html_08,N'__M025__',CONVERT(NVARCHAR(20),@Media_M025));
    SET @Html_08=REPLACE(@Html_08,N'__M026__',CONVERT(NVARCHAR(20),@Media_M026));
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK, HOLDLOCK) WHERE DocumentKey=N'08-Work-Orders.html')
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocument(HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,PublishedTitle,PublishedCategory,PublishedDisplayOrder,PublishedContentHTML,PublishedVersionNo,IsPublished,IsActive,CreatedBy,CreatedDate,UpdatedBy,UpdatedDate,PublishedBy,PublishedDate)
        VALUES(@NextID,N'08-Work-Orders.html',N'Work Orders',N'modules',8,@Html_08,N'Work Orders',N'modules',8,@Html_08,1,1,1,N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE());
    END;
    SELECT @DocumentID=HelpDocumentID FROM dbo.INSPEC_M_HelpDocument WHERE DocumentKey=N'08-Work-Orders.html';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentVersion WHERE HelpDocumentID=@DocumentID AND VersionNo=1)
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentVersionID),0)+1 FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentVersion(HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
        SELECT @NextID,@DocumentID,1,Title,Category,DisplayOrder,ContentHTML,'PUBLISHED',N'Migrasi awal dari file HTML Help Center',N'MIGRATION',GETDATE() FROM dbo.INSPEC_M_HelpDocument WHERE HelpDocumentID=@DocumentID;
    END;

    DECLARE @Html_09 NVARCHAR(MAX);
    SET @Html_09 = CAST(N'<article class="help-article" id="help-dailylog" data-help-category="modules">
                <div class="help-article-kicker">09 · MODUL OPERASIONAL</div>
                <h2>Daily Log Employee</h2>
                <p>Daily Log Employee digunakan untuk mencatat aktivitas atau pekerjaan karyawan.</p>
                
                <figure class="help-ui-figure"><div class="help-ui-title">Tampilan Daily Log Employee</div><img data-document-media-id="__M027__" src="/ToolsLib/INSPEC/Help/Images/ui-daily-log.svg" alt="Tampilan Daily Log Employee" loading="lazy" /></figure>
                <ol class="help-steps">
                    <li>Pilih Tanggal Mulai dan Jam Mulai.</li>
                    <li>Pilih Tanggal Selesai dan Jam Selesai.</li>
                    <li>Isi Aktivitas / Pekerjaan dengan uraian yang jelas.</li>
                    <li>Periksa Status dan simpan catatan sesuai alur pada halaman.</li>
                    <li>Jika ada kesalahan, gunakan tindakan koreksi yang tersedia dan pastikan catatan yang dihapus memang tidak diperlukan.</li>
                </ol>
                <p>Gunakan waktu aktual dan uraian yang dapat dipahami supervisor. Jangan mengisi rentang waktu yang tidak mencerminkan aktivitas sebenarnya.</p>
            
<section class="help-procedure">
<h3>Langkah mengisi Daily Log</h3>
<ol class="help-steps">
<li>Pilih tanggal / periode yang akan diisi dan pastikan Section atau cakupan tim benar.</li>
<li>Cari nama employee yang akan dicatat. Untuk akun pengguna lainnya, daftar dibatasi oleh hak akses yang berlaku.</li>
<li>Tekan Add / Edit pada employee dan tanggal yang sesuai.</li>
<li>Isi jam mulai dan jam selesai berdasarkan waktu aktual. Jangan mengisi jam kerja yang belum terjadi.</li>
<li>Tulis aktivitas dengan kata kerja dan hasil yang jelas, misalnya “memeriksa kebocoran pompa P-02 dan mengganti gasket” bukan hanya “maintenance”.</li>
<li>Periksa kembali employee, tanggal, jam, dan uraian sebelum menyimpan.</li>
<li>Gunakan Summary / Download Excel bila perlu membuat rekap. Periksa periode dan filter sebelum mengunduh.</li>
</ol>
</section>

</article>' AS NVARCHAR(MAX));
    SET @Html_09=REPLACE(@Html_09,N'__M027__',CONVERT(NVARCHAR(20),@Media_M027));
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK, HOLDLOCK) WHERE DocumentKey=N'09-Daily-Log.html')
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocument(HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,PublishedTitle,PublishedCategory,PublishedDisplayOrder,PublishedContentHTML,PublishedVersionNo,IsPublished,IsActive,CreatedBy,CreatedDate,UpdatedBy,UpdatedDate,PublishedBy,PublishedDate)
        VALUES(@NextID,N'09-Daily-Log.html',N'Daily Log Employee',N'modules',9,@Html_09,N'Daily Log Employee',N'modules',9,@Html_09,1,1,1,N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE());
    END;
    SELECT @DocumentID=HelpDocumentID FROM dbo.INSPEC_M_HelpDocument WHERE DocumentKey=N'09-Daily-Log.html';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentVersion WHERE HelpDocumentID=@DocumentID AND VersionNo=1)
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentVersionID),0)+1 FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentVersion(HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
        SELECT @NextID,@DocumentID,1,Title,Category,DisplayOrder,ContentHTML,'PUBLISHED',N'Migrasi awal dari file HTML Help Center',N'MIGRATION',GETDATE() FROM dbo.INSPEC_M_HelpDocument WHERE HelpDocumentID=@DocumentID;
    END;

    DECLARE @Html_10 NVARCHAR(MAX);
    SET @Html_10 = CAST(N'<article class="help-article" id="help-meter" data-help-category="modules">
                <div class="help-article-kicker">10 · METER READING</div>
                <h2>Meter Reading – Electricity, Water & Gas</h2>
                <p>Meter Reading menampilkan meter berdasarkan Period dan layanan yang dipilih. Jenis layanan yang tersedia dapat meliputi Electricity (ELC), Water (WTR), dan Gas (GAS).</p>
                <figure class="help-ui-figure"><div class="help-ui-title">Tampilan Meter Reading</div><img data-document-media-id="__M028__" src="/ToolsLib/INSPEC/Help/Images/ui-meter-reading.svg" alt="Tampilan Meter Reading" loading="lazy" /></figure>
                
                <h3>Melakukan pembacaan</h3>
                <ol class="help-steps">
                    <li>Pilih Period dan cari Meter Number atau Tenant.</li>
                    <li>Buka meter yang akan dibaca dan periksa Meter Information, Previous Reading, serta tanggal pencatatannya.</li>
                    <li>Masukkan Current Reading pada kolom yang tersedia. Beberapa meter memiliki input LWBP dan WBP; meter lainnya hanya meminta satu angka.</li>
                    <li>Periksa Raw Usage dan Actual Usage (setelah dikalikan Factor).</li>
                    <li>Isi Remark bila diperlukan dan ambil foto BEFORE / AFTER sebagai dokumentasi.</li>
                    <li>Simpan inspeksi dan jalankan Sync jika inspeksi masih berstatus menunggu pengiriman.</li>
                </ol>
                <h3>Possible Rollover</h3>
                <p>Jika Current Reading lebih rendah daripada Previous Reading, aplikasi dapat menampilkan peringatan Possible Rollover. Periksa angka meter secara langsung. Pilih <strong>No, Fix Entry</strong> bila input salah, atau konfirmasi rollover hanya bila memang benar terjadi rollover meter.</p>
                <h3>Status daftar</h3>
                <ul>
                    <li><strong>NEW:</strong> catatan baru.</li>
                    <li><strong>DRAFT:</strong> catatan tersimpan sebagai draft.</li>
                    <li><strong>SYNCED:</strong> catatan sudah berhasil dikirim dan diterima.</li>
                    <li><strong>ERROR:</strong> catatan mengalami kegagalan yang perlu diperiksa.</li>
                </ul>
            
<section class="help-procedure">
<h3>Contoh pembacaan meter di lapangan</h3>
<figure class="help-photo"><img data-document-media-id="__M026__" src="/ToolsLib/INSPEC/Help/Images/pump-inspection.jpg" alt="Teknisi memeriksa instalasi pompa dan pressure gauge" loading="lazy" /><figcaption>Contoh petugas memeriksa instalasi mekanikal. Untuk Meter Reading, selalu pastikan nomor meter yang dibaca sama dengan data meter pada aplikasi. <span>Ilustrasi fotorealistis hasil generasi AI, bukan foto dokumentasi inspeksi aktual.</span></fig' AS NVARCHAR(MAX)) +
    N'caption></figure>
<ol class="help-steps">
<li>Temukan meter berdasarkan Meter Number / lokasi / Tenant. Cocokkan label fisik dengan informasi di layar.</li>
<li>Catat angka pada meter dari kiri ke kanan. Perhatikan digit desimal, multiplier, dan satuan.</li>
<li>Foto tampilan meter sehingga nomor meter dan angka pembacaan dapat diverifikasi.</li>
<li>Masukkan Current Reading pada kolom yang sesuai. Jika tersedia LWBP dan WBP, isi masing-masing pada kolom yang tepat.</li>
<li>Bandingkan dengan Previous Reading. Jika angka turun, jangan langsung menganggap rollover; periksa kembali digit dan meter fisik.</li>
<li>Periksa Raw Usage, Factor, dan Actual Usage. Jika hasil tidak masuk akal, hentikan penyimpanan dan verifikasi data meter.</li>
<li>Simpan, lalu Sync. Pastikan status akhir bukan ERROR atau Pending Sync.</li>
</ol>
</section>


<section class="help-procedure">
  <h3>Memastikan pembacaan tersimpan dengan benar</h3>
  <ul>
    <li>Gunakan pencarian untuk nomor meter, Tenant, atau Suite. Bila tersedia, gunakan <strong>Scan Meter Barcode</strong> untuk menemukan meter.</li>
    <li>Periksa Period, nomor meter, Tenant / Suite, dan Previous Reading sebelum memasukkan angka.</li>
    <li>Meter listrik dengan dua tarif meminta angka <strong>LWBP</strong> dan <strong>WBP</strong>. Isi setiap kolom sesuai angka fisik pada meter.</li>
    <li>Periksa Raw Usage dan Actual Usage yang dihitung aplikasi. Bila hasil tidak masuk akal, periksa kembali angka, Factor, dan meter fisik.</li>
    <li>Remark dapat diisi untuk menjelaskan temuan dan dibatasi maksimal <strong>500 karakter</strong>.</li>
    <li>Foto BEFORE dan AFTER bersifat opsional pada form pembacaan yang dijelaskan di panduan ini.</li>
  </ul>
  <p>Tekan <strong>Save Draft</strong>, kemudian jalankan Sync sampai status menjadi <strong>SYNCED</strong>. Meter yang sudah SYNCED atau berstatus terminated bersifat hanya-baca. Jika pembacaan yang sudah terkirim perlu dikoreksi, ikuti prosedur koreksi yang berlaku; jangan mengubahnya dengan membuat pembacaan pengganti tanpa arahan.</p>
</section>
</article>';
    SET @Html_10=REPLACE(@Html_10,N'__M026__',CONVERT(NVARCHAR(20),@Media_M026));
    SET @Html_10=REPLACE(@Html_10,N'__M028__',CONVERT(NVARCHAR(20),@Media_M028));
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK, HOLDLOCK) WHERE DocumentKey=N'10-Meter-Reading.html')
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocument(HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,PublishedTitle,PublishedCategory,PublishedDisplayOrder,PublishedContentHTML,PublishedVersionNo,IsPublished,IsActive,CreatedBy,CreatedDate,UpdatedBy,UpdatedDate,PublishedBy,PublishedDate)
        VALUES(@NextID,N'10-Meter-Reading.html',N'Meter Reading – Electricity, Water & Gas',N'modules',10,@Html_10,N'Meter Reading – Electricity, Water & Gas',N'modules',10,@Html_10,1,1,1,N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE());
    END;
    SELECT @DocumentID=HelpDocumentID FROM dbo.INSPEC_M_HelpDocument WHERE DocumentKey=N'10-Meter-Reading.html';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentVersion WHERE HelpDocumentID=@DocumentID AND VersionNo=1)
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentVersionID),0)+1 FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentVersion(HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
        SELECT @NextID,@DocumentID,1,Title,Category,DisplayOrder,ContentHTML,'PUBLISHED',N'Migrasi awal dari file HTML Help Center',N'MIGRATION',GETDATE() FROM dbo.INSPEC_M_HelpDocument WHERE HelpDocumentID=@DocumentID;
    END;

    DECLARE @Html_11 NVARCHAR(MAX);
    SET @Html_11 = CAST(N'<article class="help-article" id="help-motor" data-help-category="staff">
    <div class="help-article-kicker">11 · PANDUAN PETUGAS</div>
    <h2>Panduan Inspeksi Motor</h2>
    <p class="help-lead">Panduan ini menjelaskan cara memeriksa beberapa kendaraan dalam satu pekerjaan, mulai dari memilih area parkir, mengisi data setiap motor, mengambil foto, sampai mengirim seluruh hasil pemeriksaan.</p>

    <div class="help-callout help-callout-info">
      <i class="bi bi-info-circle-fill"></i>
      <div><strong>Hal penting sebelum mulai</strong><br>
        Setiap motor mempunyai data, checklist, dan foto masing-masing. Sementara itu, Follow Up dan Final Inspection Summary digunakan untuk merangkum seluruh pekerjaan inspeksi Motor. Pastikan selalu memilih kendaraan yang benar sebelum mengisi atau mengambil foto.
      </div>
    </div>

    <h3>1. Membuka pekerjaan inspeksi Motor</h3>
    <ol class="help-steps">
      <li>Masuk ke aplikasi dan buka menu <strong>Inspection</strong>.</li>
      <li>Pada halaman daftar inspeksi, tekan <strong>New</strong> untuk membuat pemeriksaan baru. Bila sebelumnya sudah menyimpan pekerjaan sebagai Draft, buka Draft tersebut untuk melanjutkan pekerjaan yang sama.</li>
      <li>Pada pilihan jenis pemeriksaan, pilih <strong>Motor</strong>.</li>
      <li>Pilih template pemeriksaan yang sesuai dengan penugasan. Susunan pertanyaan dan kebutuhan foto mengikuti template yang dipilih.</li>
      <li>Pada pilihan lokasi pemeriksaan, pilih area parkir sesuai penugasan. Area yang dapat ditampilkan antara lain <strong>Area Tenant</strong>, <strong>Area Exxon</strong>, <strong>Area Tamu</strong>, atau <strong>Area Parkir Karyawan</strong>. Pilihan yang muncul bergantung pada lokasi dan penugasan petugas.</li>
      <li>Pilih <strong>Available</strong> bila kendaraan dapat diperiksa. Pilih <strong>Exception</strong> hanya bila pemeriksaan memang tidak dapat dilakukan, lalu pilih alasan yang sesuai.</li>
      <li>Pilih jadwal yang sesuai dengan waktu pemeriksaan. Contoh jadwal yang dapat tersedia adalah <strong>06:00</strong>, <strong>14:00</strong>, dan <strong>22:00</strong>. Ikuti jadwal pada penugasan, bukan sekadar memilih jam yang paling dekat.</li>
      <li>Periksa kembali jenis pemeriksaan, template, area, ketersediaan, dan jadwal. Setelah benar, tekan <strong>Start Checklist</strong>.</li>
    </ol>
    <div class="help-callout help-callout-warning">
      <i class="bi bi-exclamation-triangle-fill"></i>
      <div><strong>Jangan salah memilih area.</strong><br>
        Hasil pemeriksaan akan tercatat pada area dan jadwal yang dipilih di awal. Jika area atau jadwal tidak sesuai penugasan, kembali periksa pilihan sebelum mulai memasukkan data kendaraan.
      </div>
    </div>

    <h3>2. Mengenali daftar kendaraan</h3>
 ' AS NVARCHAR(MAX)) +
    N'   <p>Setelah Start Checklist ditekan, bagian <strong>DAFTAR MOTOR</strong> akan muncul. Satu baris disiapkan untuk motor pertama. Tekan baris tersebut untuk membuka data pemeriksaan kendaraan.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Daftar Motor melalui komputer</div>
      <img data-document-media-id="__M029__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-motor-desktop.svg" alt="Contoh daftar motor di komputer dengan pencarian nomor polisi, tambah motor, daftar pemeriksaan, dan foto" loading="lazy">
      <figcaption class="help-ui-caption">Setiap baris mewakili satu kendaraan. Nomor Polisi dan status membantu petugas mengenali kendaraan yang sedang diperiksa. Contoh nomor polisi dan hasil pada gambar hanya untuk latihan.</figcaption>
    </figure>
    <p>Gunakan kolom pencarian <strong>Cari Nomor Polisi / Nopol</strong> untuk menemukan kendaraan pada daftar yang panjang. Pada komputer, jumlah baris yang ditampilkan per halaman dapat diatur. Gunakan tombol halaman untuk melihat kendaraan lainnya.</p>

    <h3>3. Memilih kendaraan melalui HP</h3>
    <p>Pada HP, daftar kendaraan ditampilkan dalam bagian pemilih kendaraan. Tekan baris Nomor Polisi yang ingin diperiksa. Checklist kendaraan yang dipilih akan tampil di bawah daftar tersebut. Status pada daftar membantu membedakan kendaraan yang belum diperiksa, belum lengkap, atau sudah selesai.</p>
    <figure class="help-ui-figure">
      <div class="help-ui-title">Daftar dan checklist Motor pada HP</div>
      <img class="help-ui-mobile" data-document-media-id="__M030__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-motor-mobile.svg" alt="Contoh tampilan HP dengan daftar pemilih kendaraan dan checklist motor terpilih" loading="lazy">
      <figcaption class="help-ui-caption">Pilih satu kendaraan pada daftar, kemudian isi checklist yang tampil. Periksa kembali Nomor Polisi sebelum menambahkan foto atau menyimpan hasilnya.</figcaption>
    </figure>

    <h3>4. Mengisi lima informasi kendaraan</h3>
    <p>Setiap motor diperiksa menggunakan lima informasi berikut. Isi berdasarkan hasil pengecekan langsung pada kendaraan tersebut.</p>
    <table class="help-data-table">
      <thead>
        <tr><th>Informasi</th><th>Yang perlu dilakukan</th><th>Contoh pengisian</th></tr>
      </thead>
      <tbody>
        <tr>
          <td><strong>Nomor Polisi</strong></td>
          <td>Masukkan nomor sesuai plat kendaraan. Periksa huruf dan angka sebelum melanjutkan.</td>
          <td>B 5678 ABC</td>
        </tr>
        <tr>
          <td><strong>Jenis</strong></td>
          <td>Tuliskan jenis motor sesuai kendaraan yang diperiksa.</td>
          <td>Motor Matic atau Motor Bebek</td>
        </tr>
        <tr>
          <td><strong>Jumlah Helm</strong></td>
          <td>Ma' +
    N'sukkan jumlah helm yang benar-benar tersedia. Satuan yang digunakan adalah pcs.</td>
          <td>2 pcs</td>
        </tr>
        <tr>
          <td><strong>Jaket</strong></td>
          <td>Pilih satu jawaban sesuai hasil pengecekan.</td>
          <td>Ada atau Tidak Ada</td>
        </tr>
        <tr>
          <td><strong>Remark</strong></td>
          <td>Tuliskan catatan tambahan jika ada kondisi yang perlu dijelaskan. Batas isian adalah 1.000 karakter.</td>
          <td>Tersedia dua helm dan satu jaket. Kondisi kendaraan baik.</td>
        </tr>
      </tbody>
    </table>
    <p>Contoh di atas hanya untuk latihan. Jangan menyalin nilai contoh bila kondisi kendaraan yang sebenarnya berbeda. Nomor Polisi wajib tersedia untuk menyelesaikan pemeriksaan motor. Pastikan juga tidak ada dua kendaraan dalam daftar yang menggunakan Nomor Polisi yang sama. Jika nomor yang sama terdeteksi saat menyimpan motor, aplikasi akan meminta petugas memperbaiki Nomor Polisi tersebut.</p>

    <div class="help-callout help-callout-info">
      <i class="bi bi-clipboard-check-fill"></i>
      <div><strong>Contoh pengisian lengkap</strong><br>
        Nomor Polisi: <strong>B 5678 ABC</strong><br>
        Jenis: <strong>Motor Matic</strong><br>
        Jumlah Helm: <strong>2 pcs</strong><br>
        Jaket: <strong>Ada</strong><br>
        Remark: <strong>Kendaraan dalam kondisi baik. Tersedia dua helm dan satu jaket.</strong>
      </div>
    </div>

    <h3>5. Mengambil foto kendaraan</h3>
    <p>Bagian <strong>Foto</strong> berada di dalam detail motor yang sedang dibuka. Foto yang diambil akan menjadi dokumentasi kendaraan tersebut, bukan dokumentasi umum untuk semua motor.</p>
    <ul>
      <li>Pastikan Nomor Polisi pada checklist sesuai dengan kendaraan yang akan difoto.</li>
      <li>Ambil foto dari jarak yang cukup agar bentuk kendaraan terlihat jelas. Bila diperlukan, ambil foto tambahan yang memperlihatkan plat nomor, helm, atau jaket.</li>
      <li>Pastikan gambar cukup terang, tidak buram, dan tidak tertutup objek lain.</li>
      <li>Tombol foto BEFORE akan tersedia bila pemeriksaan meminta dokumentasi kondisi awal. Lengkapi foto tersebut sebelum menyelesaikan motor.</li>
      <li>Tombol foto AFTER dapat digunakan untuk melengkapi bukti pemeriksaan. Untuk jawaban tertentu, aplikasi dapat meminta foto AFTER sebagai bukti tambahan. Ikuti pesan yang tampil bila foto masih belum lengkap.</li>
    </ul>
    <p>Jangan menggunakan foto lama atau foto kendaraan lain. Ambil foto di lokasi yang aman dan jangan memindahkan kendaraan tanpa izin.</p>

    <h3>6. Melengkapi data kendaraan</h3>
    <p>Isi checklist dan lampirkan foto yang diminta untuk kendaraan yang sedang dibuka. Perubahan jawaban dan foto disimpan pada perangkat selama pekerjaan berlangsung. Tid' +
    N'ak ada tombol Simpan Motor terpisah pada alur Dynamic Motor ini.</p>
    <p>Pastikan Nomor Polisi benar dan tidak sama dengan kendaraan lain. Bila ada data yang belum lengkap, ikuti pesan yang muncul dan perbaiki bagian yang ditunjukkan sebelum mengirim seluruh hasil pemeriksaan.</p>

    <h3>7. Menambahkan kendaraan berikutnya</h3>
    <p>Setelah Nomor Polisi motor pertama tersimpan, tekan <strong>ADD MOTOR</strong> untuk menambahkan kendaraan berikutnya. Baris baru akan terbuka dan petugas dapat mengisi Nomor Polisi serta checklist kendaraan tersebut. Ulangi sampai seluruh kendaraan dalam penugasan selesai diperiksa.</p>
    <div class="help-callout help-callout-warning">
      <i class="bi bi-exclamation-circle-fill"></i>
      <div><strong>Jangan sampai data tertukar.</strong><br>
        Setiap kendaraan memiliki checklist dan foto sendiri. Pastikan Nomor Polisi pada kendaraan yang sedang dibuka benar sebelum berpindah ke kendaraan berikutnya. Bila masih ada jawaban atau foto yang belum lengkap, selesaikan sebelum mengirim seluruh hasil inspeksi.
      </div>
    </div>
    <p>Jika ada baris kendaraan yang tidak sengaja ditambahkan saat pekerjaan masih berupa Draft, gunakan tombol <strong>Delete Motor</strong> pada baris yang benar-benar ingin dihapus. Penghapusan juga menghapus checklist dan foto milik baris kendaraan tersebut. Periksa nomor polisi sebelum menghapus agar tidak salah memilih.</p>

    <h3>8. Mengisi Follow Up dan ringkasan pemeriksaan</h3>
    <p>Setelah daftar kendaraan selesai diperiksa, perhatikan dua bagian di bawah daftar Motor:</p>
    <ul>
      <li><strong>Follow Up Work Order Recommendation</strong> — gunakan bila ada kerusakan atau pekerjaan lanjutan yang perlu direkomendasikan kepada tim terkait. Pilih bagian penanggung jawab dan tuliskan pekerjaan yang perlu dilakukan secara jelas.</li>
      <li><strong>Final Inspection Summary</strong> — tuliskan rangkuman hasil pemeriksaan seluruh motor, termasuk kekurangan yang ditemukan dan tindak lanjut yang diperlukan.</li>
    </ul>
    <p>Kedua bagian ini berlaku untuk keseluruhan pekerjaan inspeksi Motor, bukan untuk satu kendaraan saja. Bagian yang muncul mengikuti kebutuhan pemeriksaan.</p>

    <h3>9. Submit Semua Motor</h3>
    <ol class="help-steps">
      <li>Periksa kembali semua kendaraan dalam daftar, termasuk yang berada pada halaman berikutnya.</li>
      <li>Pastikan Nomor Polisi, Jenis, Jumlah Helm, Jaket, dan Remark sudah sesuai keadaan sebenarnya.</li>
      <li>Pastikan setiap foto yang diminta sudah menjadi milik kendaraan yang benar.</li>
      <li>Buka kembali kendaraan yang masih belum lengkap dan perbaiki bagian yang ditandai.</li>
      <li>Lengkapi Follow Up dan Final Inspection Summary apabila diminta.</li>
      <li>Tekan <strong>Submit Semua Motor<' +
    N'/strong>. Aplikasi akan memeriksa seluruh daftar kendaraan, bukan hanya baris yang sedang terbuka atau terlihat di layar.</li>
      <li>Jika muncul daftar kekurangan, pilih bagian yang perlu diperbaiki, lengkapi, lalu ulangi Submit Semua Motor.</li>
      <li>Setelah konfirmasi berhasil, lakukan <strong>Sync</strong> agar seluruh hasil pemeriksaan dan foto dikirim.</li>
    </ol>
    <div class="help-callout help-callout-info">
      <i class="bi bi-info-circle-fill"></i>
      <div><strong>Perbedaan pengisian, Submit Semua Motor, dan Sync</strong><br>
        Checklist dan foto setiap kendaraan tersimpan pada perangkat selama pekerjaan berlangsung. <strong>Submit Semua Motor</strong> menyelesaikan seluruh daftar kendaraan sebagai satu pekerjaan inspeksi. Setelah itu, <strong>Sync</strong> mengirim hasilnya agar dapat diterima untuk proses berikutnya.
      </div>
    </div>
    <div class="help-callout help-callout-warning">
      <i class="bi bi-shield-exclamation"></i>
      <div><strong>Periksa semua kendaraan sebelum Submit.</strong><br>
        Setelah Submit berhasil, pekerjaan menjadi terkunci pada perangkat. Karena itu, pastikan jumlah kendaraan, checklist, foto, Follow Up, dan ringkasan sudah benar sebelum menyetujui konfirmasi.
      </div>
    </div>

    <h3>10. Contoh pemeriksaan di lapangan</h3>
    <p>Dalam pemeriksaan kendaraan, petugas dapat memulai dari memastikan identitas motor melalui plat nomor, kemudian mengecek jenis kendaraan, menghitung helm yang tersedia, memastikan ketersediaan jaket, dan menambahkan catatan bila ada ketidaksesuaian. Foto digunakan untuk memperjelas kendaraan yang diperiksa atau kondisi yang perlu ditindaklanjuti.</p>
    <p>Jangan membuat kesimpulan hanya berdasarkan foto. Periksa langsung kendaraan dan perlengkapan yang menjadi tanggung jawab pemeriksaan.</p>
  </article>';
    SET @Html_11=REPLACE(@Html_11,N'__M029__',CONVERT(NVARCHAR(20),@Media_M029));
    SET @Html_11=REPLACE(@Html_11,N'__M030__',CONVERT(NVARCHAR(20),@Media_M030));
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK, HOLDLOCK) WHERE DocumentKey=N'11-Motor-Inspection.html')
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocument(HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,PublishedTitle,PublishedCategory,PublishedDisplayOrder,PublishedContentHTML,PublishedVersionNo,IsPublished,IsActive,CreatedBy,CreatedDate,UpdatedBy,UpdatedDate,PublishedBy,PublishedDate)
        VALUES(@NextID,N'11-Motor-Inspection.html',N'Panduan Inspeksi Motor',N'staff',11,@Html_11,N'Panduan Inspeksi Motor',N'staff',11,@Html_11,1,1,1,N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE());
    END;
    SELECT @DocumentID=HelpDocumentID FROM dbo.INSPEC_M_HelpDocument WHERE DocumentKey=N'11-Motor-Inspection.html';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentVersion WHERE HelpDocumentID=@DocumentID AND VersionNo=1)
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentVersionID),0)+1 FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentVersion(HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
        SELECT @NextID,@DocumentID,1,Title,Category,DisplayOrder,ContentHTML,'PUBLISHED',N'Migrasi awal dari file HTML Help Center',N'MIGRATION',GETDATE() FROM dbo.INSPEC_M_HelpDocument WHERE HelpDocumentID=@DocumentID;
    END;

    DECLARE @Html_13 NVARCHAR(MAX);
    SET @Html_13 = CAST(N'<article class="help-article" id="help-lighting-parking" data-help-category="modules">
  <div class="help-article-kicker">13 · MODUL INSPEKSI KHUSUS</div>
  <h2>Lighting Inspection &amp; Parking Inspection</h2>
  <p class="help-lead">Gunakan panduan ini untuk memeriksa lampu dan kendaraan pada area parkir. Kedua pekerjaan memiliki cara penyimpanan dan persetujuan masing-masing. Tunggu pesan berhasil sebelum berpindah tanggal, shift, jadwal, atau lantai.</p>

  <h3>6. Lighting Inspection</h3>
  <p>Lighting Inspection digunakan untuk memeriksa kondisi setiap lampu berdasarkan tanggal, jadwal, dan denah. Setiap jadwal perlu diperiksa dan disimpan secara terpisah.</p>
  <h4>6.1 Memuat tanggal, jadwal, dan denah</h4>
  <ol class="help-steps">
    <li>Buka Lighting Inspection. Pilih <strong>Tanggal Inspeksi</strong> yang tidak melewati hari ini, kemudian tekan <strong>Load Date</strong>.</li>
    <li>Pilih tab jadwal yang sedang dikerjakan. Setiap jadwal diisi secara terpisah.</li>
    <li>Pilih denah atau lantai yang akan diperiksa.</li>
    <li>Gunakan zoom atau geser denah untuk melihat posisi lampu.</li>
  </ol>
  <p>Arti warna pada denah: <strong>hijau</strong> berarti ON, <strong>merah</strong> berarti OFF, dan <strong>abu-abu</strong> berarti belum diperiksa.</p>
  <figure class="help-figure"><img data-document-media-id="__M031__" src="/ToolsLib/INSPEC/Help/Images/ui-lighting-inspection.jpg" alt="Tampilan Lighting Inspection pada HP, termasuk tanggal, jadwal, dan denah lampu"><figcaption>Tampilan halaman Lighting Inspection dan denah lampu.</figcaption></figure>
  <h4>6.2 Mengisi kondisi lampu dan menyimpan</h4>
  <ol class="help-steps">
    <li>Ketuk lampu pada denah dan pilih <strong>ON</strong> bila menyala atau <strong>OFF</strong> bila mati atau rusak.</li>
    <li>Isi Catatan bila ada kondisi yang perlu dijelaskan.</li>
    <li>Jika memilih OFF, ambil <strong>Foto Bukti</strong>. Foto wajib berupa JPG atau PNG dengan ukuran maksimal 5 MB. Foto untuk status ON bersifat opsional.</li>
    <li>Tekan <strong>Terapkan</strong> dan tunggu pesan berhasil. Isian yang disertai foto dikirim saat itu juga.</li>
    <li>Untuk status ON tanpa foto, simpan perubahan melalui <strong>Save Changes</strong>.</li>
    <li>Periksa angka <strong>Belum diperiksa</strong>. Gunakan <strong>Lihat di Map</strong> untuk menemukan lampu yang masih terlewat.</li>
    <li>Tekan Save Changes bila masih ada perubahan yang belum tersimpan. Ulangi pada seluruh jadwal.</li>
  </ol>
  <figure class="help-figure"><img data-document-media-id="__M032__" src="/ToolsLib/INSPEC/Help/Images/ui-lighting-status-evidence.jpg" alt="Form status ON atau OFF dan foto bukti lampu"><figcaption>Form pengisian status lampu dan foto bukti.</figcaption></figure>
  <h4>6.3 Menyelesaikan dan menyetuj' AS NVARCHAR(MAX)) +
    N'ui Lighting</h4>
  <p>Setelah seluruh lampu pada semua jadwal sudah berstatus ON atau OFF dan tidak ada perubahan yang tertunda, tekan <strong>Selesaikan Inspeksi</strong>, lalu <strong>Konfirmasi</strong>. Status menjadi CHECKED dan isian petugas terkunci.</p>
  <p>Tahap berikutnya adalah VERIFIED oleh verifier, kemudian ACKNOWLEDGED 1, dan ACKNOWLEDGED 2 sebagai tahap akhir. Kartu Approval Workflow menampilkan status, nama, dan waktu setiap tindakan.</p>

  <h3>7. Parking Inspection</h3>
  <p>Parking Inspection digunakan untuk mencatat kendaraan berdasarkan slot, lantai, dan shift. Slot yang kosong tidak perlu diisi. Foto kendaraan atau overview bersifat opsional, sedangkan foto kerusakan wajib untuk kondisi tertentu.</p>
  <h4>7.1 Memuat tanggal, shift, dan lantai</h4>
  <ol class="help-steps">
    <li>Buka Parking Inspection. Pilih Tanggal Inspeksi yang tidak melewati hari ini.</li>
    <li>Pilih shift yang sedang diperiksa: <strong>SHIFT1</strong>, <strong>SHIFT2</strong>, atau <strong>SHIFT3</strong>.</li>
    <li>Tekan <strong>Load Date / Shift</strong> setiap kali tanggal atau shift berubah.</li>
    <li>Pilih lantai, misalnya B1, B2, atau B3.</li>
    <li>Pada denah, hijau berarti sudah diperiksa, abu-abu berarti belum diperiksa, dan biru berarti slot sedang dipilih.</li>
  </ol>
  <figure class="help-figure"><img data-document-media-id="__M033__" src="/ToolsLib/INSPEC/Help/Images/ui-parking-inspection.jpg" alt="Tampilan Parking Inspection pada HP, termasuk tanggal, shift, lantai, dan denah slot"><figcaption>Tampilan halaman Parking Inspection dan denah slot parkir.</figcaption></figure>
  <h4>7.2 Mengisi dan menyimpan data kendaraan</h4>
  <ol class="help-steps">
    <li>Ketuk slot yang berisi kendaraan. Cocokkan nomor slot dengan posisi kendaraan di lapangan.</li>
    <li>Isi <strong>No Polisi</strong>, <strong>Jenis</strong>, <strong>Pintu</strong>, <strong>Body</strong>, dan <strong>Roda</strong>.</li>
    <li>Catatan boleh dikosongkan bila tidak ada hal khusus yang perlu dijelaskan.</li>
    <li>Ambil Foto Kerusakan bila Body dipilih <strong>Baret</strong> atau Roda dipilih <strong>Kempes</strong>.</li>
    <li>Foto Kendaraan / Overview boleh dikosongkan. Gunakan JPG atau PNG dengan ukuran maksimal 5 MB per foto.</li>
    <li>Tekan <strong>Save Inspection</strong> dan tunggu pesan berhasil. Bila data tersimpan tetapi foto gagal, buka kembali slot yang sama dan unggah ulang fotonya.</li>
    <li>Ulangi untuk kendaraan lain pada lantai tersebut. Gunakan Cari Slot / No Polisi atau Lihat di Map untuk menemukan slot.</li>
  </ol>
  <figure class="help-figure"><img data-document-media-id="__M034__" src="/ToolsLib/INSPEC/Help/Images/ui-parking-vehicle-damage.jpg" alt="Form kendaraan parkir dan foto bukti kerusakan"><figcaption>Form data kendar' +
    N'aan dan foto bukti kerusakan.</figcaption></figure>
  <h4>7.3 Submit lantai dan approval</h4>
  <ol class="help-steps">
    <li>Pastikan seluruh kendaraan pada lantai dan shift aktif sudah tersimpan.</li>
    <li>Tekan <strong>Submit</strong> pada Approval Workflow.</li>
    <li>Jika lantai benar-benar tidak memiliki kendaraan, centang konfirmasi lantai kosong sebelum melanjutkan.</li>
    <li>Tekan <strong>Konfirmasi</strong>. Lantai berubah menjadi CHECKED dan terkunci.</li>
    <li>Ulangi sampai seluruh lantai pada shift tersebut CHECKED.</li>
  </ol>
  <p>Supervisor memberikan status VERIFIED setelah seluruh lantai dalam shift selesai. Setelah SHIFT1, SHIFT2, dan SHIFT3 berstatus VERIFIED, Acknowledger memberikan ACKNOWLEDGED sebagai persetujuan akhir harian. Status, nama, dan waktu tindakan dapat dilihat pada Approval Workflow.</p>
  <h3>8. Masalah umum dan pemeriksaan akhir</h3>
  <h4>Checklist sebelum pulang</h4>
  <ul class="help-steps">
    <li>Pastikan Company/Location, tanggal, shift, lantai, detail, equipment, atau nomor meter sesuai pekerjaan.</li>
    <li>Pastikan seluruh foto wajib dan jawaban tersimpan. Jangan tutup halaman saat tulisan Menyimpan masih terlihat.</li>
    <li>Untuk Inspection umum, Work Order, dan Meter Reading, jalankan Sync sampai selesai dan periksa pending/error.</li>
    <li>Untuk Lighting dan Parking, periksa pesan simpan berhasil serta status workflow yang sesuai.</li>
    <li>Jangan hapus data browser jika ada transaksi yang belum terkirim.</li>
  </ul>
  <h4>Masalah umum</h4>
  <table class="help-table">
    <thead><tr><th>Kondisi</th><th>Yang perlu dilakukan</th></tr></thead>
    <tbody>
      <tr><td>Tanggal atau shift berubah</td><td>Tekan Load Date atau Load Date / Shift lagi sebelum mengisi atau menyetujui.</td></tr>
      <tr><td>Lighting: OFF tanpa foto</td><td>Ambil Foto Bukti, lalu Terapkan.</td></tr>
      <tr><td>Lighting: tidak bisa diselesaikan</td><td>Periksa Belum diperiksa di semua jadwal dan tekan Save Changes untuk perubahan yang belum tersimpan.</td></tr>
      <tr><td>Parking: kolom wajib kosong</td><td>Lengkapi No Polisi, Jenis, Pintu, Body, dan Roda.</td></tr>
      <tr><td>Parking: kerusakan tanpa foto</td><td>Ambil Foto Kerusakan, lalu simpan ulang slot.</td></tr>
      <tr><td>Parking: lantai kosong</td><td>Centang konfirmasi bahwa tidak ada kendaraan sebelum Submit.</td></tr>
      <tr><td>Inspection umum: Submit ditolak</td><td>Perbaiki item, remark, foto, Follow Up, atau Summary yang ditandai.</td></tr>
      <tr><td>Inspection umum: CONFLICT</td><td>Baca alasan konflik. Jangan hapus transaksi lokal bila belum yakin.</td></tr>
      <tr><td>Work Order tidak muncul atau checklist kosong</td><td>Periksa Company/Location dan section, lalu Sync saat Online. Jika tetap kosong, hubungi IT' +
    N'.</td></tr>
      <tr><td>Meter berstatus ERROR</td><td>Buka pesan error pada transaksi, perbaiki penyebabnya, lalu Sync ulang.</td></tr>
      <tr><td>Sync gagal</td><td>Pertahankan data lokal. Catat nomor transaksi dan pesan error; hubungi IT bila berulang.</td></tr>
    </tbody>
  </table>
  <div class="help-callout help-callout-warning"><i class="bi bi-shield-exclamation"></i><div><strong>Periksa kembali sebelum menyelesaikan.</strong><br>Pastikan tanggal, shift, lantai, slot kendaraan, kondisi lampu, dan foto wajib sudah benar. Setelah status CHECKED, isian petugas terkunci.</div></div>
</article>';
    SET @Html_13=REPLACE(@Html_13,N'__M031__',CONVERT(NVARCHAR(20),@Media_M031));
    SET @Html_13=REPLACE(@Html_13,N'__M032__',CONVERT(NVARCHAR(20),@Media_M032));
    SET @Html_13=REPLACE(@Html_13,N'__M033__',CONVERT(NVARCHAR(20),@Media_M033));
    SET @Html_13=REPLACE(@Html_13,N'__M034__',CONVERT(NVARCHAR(20),@Media_M034));
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK, HOLDLOCK) WHERE DocumentKey=N'13-Lighting-and-Parking-Inspection.html')
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocument(HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,PublishedTitle,PublishedCategory,PublishedDisplayOrder,PublishedContentHTML,PublishedVersionNo,IsPublished,IsActive,CreatedBy,CreatedDate,UpdatedBy,UpdatedDate,PublishedBy,PublishedDate)
        VALUES(@NextID,N'13-Lighting-and-Parking-Inspection.html',N'Lighting Inspection & Parking Inspection',N'modules',12,@Html_13,N'Lighting Inspection & Parking Inspection',N'modules',12,@Html_13,1,1,1,N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE());
    END;
    SELECT @DocumentID=HelpDocumentID FROM dbo.INSPEC_M_HelpDocument WHERE DocumentKey=N'13-Lighting-and-Parking-Inspection.html';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentVersion WHERE HelpDocumentID=@DocumentID AND VersionNo=1)
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentVersionID),0)+1 FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentVersion(HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
        SELECT @NextID,@DocumentID,1,Title,Category,DisplayOrder,ContentHTML,'PUBLISHED',N'Migrasi awal dari file HTML Help Center',N'MIGRATION',GETDATE() FROM dbo.INSPEC_M_HelpDocument WHERE HelpDocumentID=@DocumentID;
    END;

    DECLARE @Html_12 NVARCHAR(MAX);
    SET @Html_12 = CAST(N'<article class="help-article" id="help-profile" data-help-category="basics">
    <div class="help-article-kicker">12 · PENGATURAN AKUN</div>
    <h2>Profile & Settings</h2>
    <p class="help-lead">Gunakan Profile Settings untuk melihat informasi akun, mengganti foto profil, mengubah password, dan memilih tema terang atau gelap.</p>

    <figure class="help-ui-figure">
        <div class="help-ui-title">Tampilan halaman Profile Settings</div>
        <img data-document-media-id="__M035__" src="/ToolsLib/INSPEC/Help/Images/ui-profile-settings.svg" alt="Profile Settings dengan Personal Information, Change Password, Theme Appearance, Cancel, dan Save Changes" loading="lazy"/>
        
    </figure>

    <h3>Membuka Profile Settings</h3>
    <ol class="help-steps">
        <li>Pastikan sudah login ke INSPEC.</li>
        <li>Tekan ikon pengguna di bagian atas layar.</li>
        <li>Dropdown menampilkan nama pengguna, NIK, dan Company aktif. Tekan <strong>Profile Settings</strong>.</li>
        <li>Halaman Profile Settings menampilkan foto profil, Personal Information, Change Password, dan pengaturan aplikasi.</li>
    </ol>

    <h3>Memahami Personal Information</h3>
    <ul>
        <li><strong>Full Name:</strong> nama lengkap akun yang sedang login. Informasi ini hanya dapat dilihat.</li>
        <li><strong>Email Address:</strong> email akun. Informasi ini hanya dapat dilihat.</li>
        <li><strong>Job Title:</strong> ditampilkan di bagian header profil.</li>
        <li><strong>Section ID dan ProfitCenter:</strong> berasal dari penempatan organisasi / master employee dan ditampilkan sebagai informasi yang hanya dapat dilihat.</li>
    </ul>
    <p>Nama, email, Section, dan ProfitCenter tidak dapat diedit dari halaman ini. Bila salah, hubungi administrator agar data karyawan atau hak akses diperbaiki. Jangan mengubah data organisasi dengan memakai akun orang lain.</p>

    <h3>Mengganti foto profil</h3>
    <ol class="help-steps">
        <li>Tekan ikon kamera kecil pada foto profil.</li>
        <li>Pilih foto dengan format <strong>JPG, PNG, atau BMP</strong>.</li>
        <li>Ukuran foto maksimum <strong>3 MB</strong>. Pastikan foto dapat dibuka dan terlihat jelas.</li>
        <li>Setelah dipilih, foto akan diperbarui. Tunggu notifikasi berhasil sebelum meninggalkan halaman.</li>
    </ol>

    <h3>Mengganti password</h3>
    <ol class="help-steps">
        <li>Pada bagian <strong>Change Password</strong>, isi <strong>Current Password</strong> dengan password yang sedang digunakan.</li>
        <li>Isi <strong>New Password</strong> dengan password baru.</li>
        <li>Isi <strong>Confirm New Password</strong> dengan password baru yang sama persis.</li>
        <li>Gunakan ikon mata di sebelah kanan kolom untuk memeriksa pengetikan bila perlu.' AS NVARCHAR(MAX)) +
    N' Sembunyikan kembali setelah selesai.</li>
        <li>Tekan <strong>Save Changes</strong>. Jika kedua password baru tidak sama, aplikasi menampilkan pesan bahwa pengetikan ulang berbeda. Jika Current Password salah, perubahan tidak dapat disimpan dan aplikasi akan meminta pemeriksaan kembali.</li>
        <li>Tunggu notifikasi sukses sebelum meninggalkan halaman. Simpan password baru secara aman dan jangan membagikannya.</li>
    </ol>
    <div class="help-callout help-callout-warning"><i class="bi bi-shield-exclamation"></i><div><strong>Current Password wajib benar saat mengganti password.</strong> Jangan mengosongkan Current Password bila New Password diisi. Halaman ini tidak memiliki tombol Forgot Password; bila password lama sudah lupa dan tidak dapat login, ikuti prosedur reset resmi perusahaan melalui administrator.</div></div>

    <h3>Mengubah tema Light / Dark saja</h3>
    <p>Theme dapat diubah tanpa mengganti password. Ini skenario yang berbeda dari prosedur ganti password di atas.</p>
    <ol class="help-steps">
        <li>Buka bagian <strong>App Settings → Theme Appearance</strong>.</li>
        <li>Pilih <strong>Light</strong> untuk tema terang atau <strong>Dark</strong> untuk tema gelap. Tampilan halaman langsung berubah sebagai contoh.</li>
        <li><strong>Biarkan Current Password, New Password, dan Confirm New Password kosong.</strong> Ketiganya tidak perlu diisi bila hanya ingin mengganti theme.</li>
        <li>Tekan <strong>Save Changes</strong> agar pilihan theme tersimpan ke profil akun.</li>
        <li>Tunggu notifikasi sukses. Pilihan tema tersimpan dan akan digunakan kembali saat INSPEC dibuka kembali.</li>
    </ol>
    <div class="help-callout help-callout-info"><i class="bi bi-info-circle-fill"></i><div><strong>Jangan tekan Cancel bila ingin menyimpan theme.</strong> Cancel langsung kembali ke Dashboard. Pilihan tema yang belum disimpan akan hilang; tekan Save Changes untuk menyimpannya.</div></div>

    <h3>Menyimpan atau membatalkan perubahan</h3>
    <ul>
        <li><strong>Save Changes:</strong> menyimpan pilihan theme dan, bila diisi dengan valid, perubahan password.</li>
        <li><strong>Cancel:</strong> kembali ke Dashboard tanpa menjalankan proses penyimpanan.</li>
    </ul>
    <p>Theme hanya mengubah tampilan aplikasi. Theme tidak mengubah hak akses, Company / Location, Section, atau data inspeksi.</p>
</article>';
    SET @Html_12=REPLACE(@Html_12,N'__M035__',CONVERT(NVARCHAR(20),@Media_M035));
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK, HOLDLOCK) WHERE DocumentKey=N'12-Profile-and-Settings.html')
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocument(HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,PublishedTitle,PublishedCategory,PublishedDisplayOrder,PublishedContentHTML,PublishedVersionNo,IsPublished,IsActive,CreatedBy,CreatedDate,UpdatedBy,UpdatedDate,PublishedBy,PublishedDate)
        VALUES(@NextID,N'12-Profile-and-Settings.html',N'Profile & Settings',N'basics',13,@Html_12,N'Profile & Settings',N'basics',13,@Html_12,1,1,1,N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE());
    END;
    SELECT @DocumentID=HelpDocumentID FROM dbo.INSPEC_M_HelpDocument WHERE DocumentKey=N'12-Profile-and-Settings.html';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentVersion WHERE HelpDocumentID=@DocumentID AND VersionNo=1)
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentVersionID),0)+1 FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentVersion(HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
        SELECT @NextID,@DocumentID,1,Title,Category,DisplayOrder,ContentHTML,'PUBLISHED',N'Migrasi awal dari file HTML Help Center',N'MIGRATION',GETDATE() FROM dbo.INSPEC_M_HelpDocument WHERE HelpDocumentID=@DocumentID;
    END;

    DECLARE @Html_14 NVARCHAR(MAX);
    SET @Html_14 = CAST(N'<article class="help-article" id="help-faq" data-help-category="basics">
    <div class="help-article-kicker">14 · PANDUAN UMUM</div>
    <h2>Pertanyaan umum dan cara mengatasi kendala</h2>
    <p class="help-lead">Bagian ini membantu pengguna memahami pesan yang muncul dan langkah sederhana yang dapat dilakukan ketika mengalami kendala saat menggunakan INSPEC.</p>

    <h3>Memahami Notification Message</h3>
    <p><strong>Notification message</strong> adalah pesan pemberitahuan yang membantu pengguna memahami hasil tindakan atau hal yang perlu diperhatikan.</p>
    <ul>
        <li><strong>Berhasil</strong> — tindakan sudah selesai. Periksa kembali hasilnya pada daftar atau bagian terkait.</li>
        <li><strong>Informasi</strong> — pesan yang menjelaskan keadaan atau langkah berikutnya. Baca sebelum melanjutkan.</li>
        <li><strong>Perhatian</strong> — ada hal yang perlu diperiksa. Ikuti petunjuk pada pesan dan pastikan hasil pekerjaan tetap tersimpan.</li>
        <li><strong>Gagal</strong> — tindakan belum berhasil. Periksa keterangan yang diberikan sebelum mencoba kembali.</li>
    </ul>
    <div class="help-callout help-callout-info">
        <i class="bi bi-info-circle-fill"></i>
        <div><strong>Perhatikan setiap pesan.</strong><br>
            Notification message tetap tampil sampai ditutup melalui tombol <strong>×</strong>. Saat menggunakan komputer, pesan juga dapat ditutup dengan tombol <strong>Esc</strong>. Kemajuan pengiriman hasil melalui Sync ditampilkan secara terpisah.
        </div>
    </div>
    <figure class="help-ui-figure">
        <div class="help-ui-title">Contoh pesan ketika foto wajib belum tersedia</div>
        <img data-document-media-id="__M036__" src="/ToolsLib/INSPEC/Help/Images/ui-inspection-checklist.svg" alt="Contoh layar pemeriksaan yang menampilkan pesan bahwa foto wajib belum tersedia" loading="lazy"/>
        <figcaption class="help-ui-caption">Contoh ini menunjukkan pesan yang muncul ketika bukti pemeriksaan belum lengkap. Lengkapi foto yang diminta sebelum menyimpan hasil.</figcaption>
    </figure>

    <h3>Pertanyaan yang sering muncul</h3>
    <details class="help-faq" open>
        <summary>Inspection Type atau Detail tidak muncul?</summary>
        <p>Pastikan Company / Location yang dipilih sudah benar dan pekerjaan tersebut memang termasuk tanggung jawab akun Anda. Bila pilihan tetap tidak tersedia, minta administrator memeriksa daftar jenis pemeriksaan dan lokasi yang ditugaskan.</p>
    </details>
    <details class="help-faq">
        <summary>Tombol Start Checklist belum aktif?</summary>
        <p>Periksa kembali semua pilihan wajib, seperti jenis pemeriksaan, template, lokasi, jadwal, dan alasan Exception bila pemeriksaan tidak dapat dilakukan. Lengkapi pilihan yang masih kosong sebe' AS NVARCHAR(MAX)) +
    N'lum menekan Start Checklist.</p>
    </details>
    <details class="help-faq">
        <summary>Checklist tidak bisa disimpan atau Submit ditolak?</summary>
        <p>Baca pesan yang muncul dan periksa item yang belum dijawab, keterangan yang wajib diisi, serta foto yang diminta. Lengkapi bagian tersebut, kemudian simpan atau Submit kembali.</p>
    </details>
    <details class="help-faq">
        <summary>Mengapa hasil masih berstatus Pending Sync setelah Submit?</summary>
        <p>Submit menandai pemeriksaan selesai pada perangkat. Hasilnya masih perlu dikirim melalui Sync. Pastikan koneksi internet tersedia, gunakan akun petugas yang membuat pemeriksaan, lalu tekan Sync dan periksa kembali statusnya.</p>
    </details>
    <details class="help-faq">
        <summary>Mengapa ada tanda seru merah pada tombol Sync?</summary>
        <p>Tanda tersebut menunjukkan ada hasil pemeriksaan yang perlu ditinjau sebelum dikirim. Buka daftar Inspection, pilih Draft yang ditandai, baca keterangan masalah, dan ikuti petunjuk penyelesaiannya. Jangan membuat pemeriksaan baru untuk menggantikan hasil yang masih perlu diperiksa.</p>
    </details>
    <details class="help-faq">
        <summary>Mengapa SPV tidak dapat melakukan approval saat Offline?</summary>
        <p>Persetujuan SPV memerlukan koneksi internet. Sambungkan perangkat ke internet, buka kembali daftar persetujuan, lalu lanjutkan pemeriksaan.</p>
    </details>
    <details class="help-faq">
        <summary>Mengapa Chief belum melihat batch dari SPV?</summary>
        <p>Pastikan Company / Location, Section, dan tanggal yang dipilih sudah benar. Pastikan SPV telah mengirim kumpulan inspeksi tersebut untuk ditinjau Chief, lalu buka kembali daftar batch.</p>
    </details>
    <details class="help-faq">
        <summary>Mengapa angka pada tab berbeda dengan jumlah baris yang terlihat?</summary>
        <p>Angka pada tab dapat menunjukkan jumlah seluruh hasil yang sesuai dengan pilihan penyaringan, sedangkan layar hanya menampilkan sebagian baris dalam satu halaman. Periksa pilihan penyaringan dan gunakan tombol halaman untuk melihat seluruh daftar.</p>
    </details>
    <details class="help-faq">
        <summary>Mengapa laporan tidak dapat dibuka atau email belum diterima?</summary>
        <p>Pastikan koneksi internet tersedia dan laporan yang dipilih sudah benar. Coba buka kembali laporan tersebut. Jika kendala berlanjut, catat nomor batch atau pekerjaan dan minta administrator memeriksanya.</p>
    </details>
    <details class="help-faq">
        <summary>Bagaimana menyimpan panduan ini menjadi PDF?</summary>
        <p>Tekan <strong>Print / Save PDF</strong> di bagian atas Help, lalu pilih <strong>Save as PDF</strong> pada pilihan cetak.</p>
    </details>

    <h3>Langkah aman sebelum memi' +
    N'nta bantuan</h3>
    <ol class="help-steps">
        <li>Jangan menekan Submit, Approve, Void, Save, atau Sync berulang kali bila belum ada tanggapan.</li>
        <li>Catat pesan yang muncul, nomor inspeksi / batch / Work Order / meter, tanggal dan jam, Company / Location, serta langkah terakhir yang dilakukan.</li>
        <li>Ambil gambar layar yang menunjukkan pesan dan bagian pekerjaan terkait. Jangan sertakan password atau informasi pribadi yang tidak diperlukan.</li>
        <li>Sampaikan informasi tersebut kepada administrator. Jelaskan apakah kendala terjadi pada satu pekerjaan atau pada beberapa pengguna.</li>
    </ol>

    <h3>Istilah yang sering digunakan</h3>
    <ul>
        <li><strong>Draft:</strong> pemeriksaan yang belum selesai dan masih dapat dilanjutkan.</li>
        <li><strong>Submitted:</strong> pemeriksaan sudah diselesaikan pada perangkat. Pastikan Sync juga berhasil agar hasilnya terkirim.</li>
        <li><strong>Pending Sync:</strong> hasil pemeriksaan masih menunggu untuk dikirim.</li>
        <li><strong>Synced:</strong> hasil pemeriksaan sudah berhasil dikirim dan diterima.</li>
        <li><strong>Conflict:</strong> ada ketidaksesuaian yang perlu diperiksa sebelum hasil dapat dikirim.</li>
        <li><strong>Void:</strong> pemeriksaan dibatalkan melalui tindakan yang tersedia dan disertai alasan.</li>
        <li><strong>Batch:</strong> kumpulan hasil pemeriksaan yang dikirim SPV untuk ditinjau Chief.</li>
    </ul>

    <details class="help-faq">
        <summary>Lighting tidak dapat diselesaikan karena masih ada lampu yang belum diperiksa?</summary>
        <p>Periksa angka Belum diperiksa pada seluruh jadwal. Buka lampu yang terlewat melalui Lihat di Map, isi status ON atau OFF, lalu simpan perubahan yang masih tertunda dengan Save Changes. Lampu berstatus OFF wajib disertai Foto Bukti sebelum menekan Terapkan.</p>
    </details>
    <details class="help-faq">
        <summary>Foto bukti Lighting wajib untuk kondisi apa?</summary>
        <p>Foto Bukti wajib bila lampu dipilih OFF. Untuk status ON, foto bersifat opsional. Setelah mengisi OFF, ambil foto JPG atau PNG maksimal 5 MB, lalu tekan Terapkan dan tunggu pesan berhasil.</p>
    </details>
    <details class="help-faq">
        <summary>Parking tidak bisa menyimpan kendaraan?</summary>
        <p>Pastikan No Polisi, Jenis, Pintu, Body, dan Roda sudah diisi. Jika Body dipilih Baret atau Roda dipilih Kempes, Foto Kerusakan wajib dilampirkan. Foto Kendaraan / Overview boleh dikosongkan. Jika data kendaraan tersimpan tetapi foto gagal, buka kembali slot yang sama dan unggah ulang foto.</p>
    </details>
    <details class="help-faq">
        <summary>Bagaimana mengirim lantai Parking yang tidak memiliki kendaraan?</summary>
        <p>Pada Approval Workflow, c' +
    N'entang konfirmasi bahwa lantai benar-benar kosong sebelum menekan Submit. Lanjutkan dengan Konfirmasi. Jangan mengisi slot kendaraan bila slot memang kosong.</p>
    </details>
    <details class="help-faq">
        <summary>Mengapa data Lighting atau Parking tidak berubah setelah memilih tanggal atau shift?</summary>
        <p>Setelah tanggal atau shift berubah, tekan Load Date atau Load Date / Shift untuk memuat data yang sesuai. Tombol tersebut hanya memuat data, bukan menyimpan hasil pemeriksaan.</p>
    </details>
    <details class="help-faq">
        <summary>Mengapa meter berstatus ERROR atau tidak dapat diubah?</summary>
        <p>Buka pesan error dan periksa penyebabnya sebelum mencoba Sync kembali. Meter yang sudah SYNCED atau terminated bersifat hanya-baca. Koreksi pembacaan yang sudah terkirim harus mengikuti prosedur yang berlaku.</p>
    </details>
    <details class="help-faq">
        <summary>WO PM tidak muncul atau checklist belum tersedia?</summary>
        <p>Pastikan Company / Location dan Section sudah benar, lalu jalankan Sync saat Online untuk memuat WO serta checklist. Jika tetap tidak tersedia, minta bantuan administrator.</p>
    </details>
</article>';
    SET @Html_14=REPLACE(@Html_14,N'__M036__',CONVERT(NVARCHAR(20),@Media_M036));
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK, HOLDLOCK) WHERE DocumentKey=N'14-FAQ-Troubleshooting.html')
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocument(HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,PublishedTitle,PublishedCategory,PublishedDisplayOrder,PublishedContentHTML,PublishedVersionNo,IsPublished,IsActive,CreatedBy,CreatedDate,UpdatedBy,UpdatedDate,PublishedBy,PublishedDate)
        VALUES(@NextID,N'14-FAQ-Troubleshooting.html',N'Pertanyaan umum dan cara mengatasi kendala',N'basics',14,@Html_14,N'Pertanyaan umum dan cara mengatasi kendala',N'basics',14,@Html_14,1,1,1,N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE(),N'MIGRATION',GETDATE());
    END;
    SELECT @DocumentID=HelpDocumentID FROM dbo.INSPEC_M_HelpDocument WHERE DocumentKey=N'14-FAQ-Troubleshooting.html';
    IF NOT EXISTS (SELECT 1 FROM dbo.INSPEC_M_HelpDocumentVersion WHERE HelpDocumentID=@DocumentID AND VersionNo=1)
    BEGIN
        SELECT @NextID=ISNULL(MAX(HelpDocumentVersionID),0)+1 FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX, HOLDLOCK);
        INSERT dbo.INSPEC_M_HelpDocumentVersion(HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
        SELECT @NextID,@DocumentID,1,Title,Category,DisplayOrder,ContentHTML,'PUBLISHED',N'Migrasi awal dari file HTML Help Center',N'MIGRATION',GETDATE() FROM dbo.INSPEC_M_HelpDocument WHERE HelpDocumentID=@DocumentID;
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT>0 ROLLBACK TRANSACTION;
    DECLARE @ErrorMessage NVARCHAR(4000);
    SET @ErrorMessage=ERROR_MESSAGE();
    RAISERROR(@ErrorMessage,16,1);
END CATCH;

-- Verification
SELECT COUNT(*) AS HelpDocumentCount FROM dbo.INSPEC_M_HelpDocument;
SELECT COUNT(*) AS InitialVersionCount FROM dbo.INSPEC_M_HelpDocumentVersion WHERE VersionNo=1;
SELECT MediaType,COUNT(*) AS MediaCount FROM dbo.INSPEC_M_HelpDocumentMedia GROUP BY MediaType;