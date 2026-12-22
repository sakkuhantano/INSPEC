INSPEC HELP CENTER - IMAGE DEPLOYMENT

The HelpDocs articles reference image URLs under:
/ToolsLib/INSPEC/Help/Images/

Copy the four JPEG illustration files and all twenty-eight SVG screen illustrations from the repository into this physical IIS folder:
D:\WEB\ToolsLib\INSPEC\Help\Images\

Create the Images folder if it does not exist. The JPEG files are:
- hvac-inspection.jpg
- electrical-inspection.jpg
- pump-inspection.jpg
- spv-field-review.jpg

The twenty-six SVG files in HelpDocs/Images/ are:
- ui-dashboard.svg
- ui-inspection-entry.svg
- ui-inspection-checklist.svg
- ui-spv-approval.svg
- ui-chief-batch.svg
- ui-sync-progress.svg
- ui-chief-outstanding.svg
- ui-workorder.svg
- ui-daily-log.svg
- ui-meter-reading.svg
- ui-profile-settings.svg
- ui-login-desktop.svg
- ui-login-mobile.svg
- ui-dashboard-sa-example.svg
- ui-inspection-records.svg
- ui-inspection-param-hksa.svg
- ui-inspection-exception-reason.svg
- ui-inspection-before-hksa.svg
- ui-inspection-checklist-hksa.svg
- ui-inspection-after-hksa.svg
- ui-inspection-followup-hksa.svg
- ui-inspection-summary-hksa.svg
- ui-spv-approval-sample.svg
- ui-spv-approval-send-chief.svg
- ui-chief-approval-email.svg
- ui-chief-batch-sample.svg
- ui-inspection-motor-desktop.svg
- ui-inspection-motor-mobile.svg

IMPORTANT - FOLLOW UP SCREEN ILLUSTRATION
The file ui-inspection-followup-hksa.svg must be copied to:
D:\WEB\ToolsLib\INSPEC\Help\Images\ui-inspection-followup-hksa.svg
Its repository source is:
HelpDocs/Images/ui-inspection-followup-hksa.svg
The Staff and Checklist articles refer to this exact filename. Copy it together with the other SVG files when updating IIS.

The new HK-SA images illustrate the inspection entry sequence using sample training data:
HK-SA (Housekeeping Service Area), HK-SA-T01 v1.0, and HK-SA-LT01 (Service Area Lantai 1). The sample assumes a template version that asks for BEFORE and AFTER photos, Final Summary, and Follow Up. Actual available types, details, templates, checklist items, and photo requirements depend on the workspace and template used at the work site.

The SPV queue and Chief batch illustrations use example names, dates, and transaction numbers for training. They are not live user or transaction data. The illustrations are drawn to match the visible application structure and controls; they are not pixel captures from a live authenticated browser session. The login desktop/mobile images are reconstructions of the published login appearance.

IIS must expose D:\WEB\ToolsLib as the /ToolsLib virtual path (or equivalent static-content mapping), and the application-pool identity must have Read permission on the Images folder. Verify each image URL in a browser. If the site's virtual path differs, update the /ToolsLib/INSPEC/Help/Images/ prefix in the HelpDocs HTML files.

The four JPEG illustrations are photorealistic generated scenes, not actual photographs of INSPEC employees or site records.

IMPORTANT - DEPLOY UPDATED GUIDE CONTENT
The Help page reads the shared folder first:
D:\WEB\ToolsLib\INSPEC\Help\
It only copies a HelpDocs HTML file from the application folder when the external file does not exist. It does NOT overwrite an existing external HTML file. Therefore, to publish the latest guide content, copy/replace the updated 01-*.html through 13-*.html files from the repository HelpDocs folder into D:\WEB\ToolsLib\INSPEC\Help\ as well as copying Images\ there. Keep a backup of the current external HTML files before replacing them.

The two Motor screen illustrations show the desktop compact vehicle list and the mobile Point Navigator. Example vehicle names and values are training data. The Motor checklist labels and controls are based on the configured items: Nomor Polisi (TEXT), Jenis (TEXT), Jumlah Helm (numeric INPUT with pcs unit), Jaket (OPTION: Ada / Tidak Ada), and Remark (TEXT).

IMPORTANT - ARTICLE LOADING
The Help Center loads the page shell first and requests only the selected HTML article when the user opens it. The previous article is replaced instead of keeping all articles in the browser. When adding or renumbering articles, keep the table of contents in Secure/Help.aspx, the filename allowlist in Secure/Help.aspx.cs, and the HelpDocs entries in INSPEC.csproj in sync.
