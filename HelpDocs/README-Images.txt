INSPEC HELP CENTER - IMAGE DEPLOYMENT

The HelpDocs articles reference image URLs under:
/ToolsLib/INSPEC/Help/Images/

Copy the four JPEG files from the supplied INSPEC-Help-Images.zip and all seventeen SVG files listed below from the repository into this physical IIS folder:
D:\WEB\ToolsLib\INSPEC\Help\Images\

Create the Images folder if it does not exist. The expected files are:
- hvac-inspection.jpg
- electrical-inspection.jpg
- pump-inspection.jpg
- spv-field-review.jpg

Source-derived INSPEC full-screen UI references (SVG) are stored in the repository under HelpDocs/Images/:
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
- ui-lighting-inspection.svg
- ui-parking-inspection.svg
- ui-profile-settings.svg
- ui-login-desktop.svg
- ui-login-mobile.svg
- ui-dashboard-sa-example.svg
- ui-inspection-records.svg

Copy all seventeen SVG files into the same IIS Images folder as the JPEGs above. The HelpDocs HTML pages reference them from /ToolsLib/INSPEC/Help/Images/. The SVGs reconstruct the shared MasterPage shell and page controls from Site1.Master, CSS, ASPX, and JavaScript. The Login desktop/mobile screens are reconstructed from Login.aspx and its responsive CSS. The SA dashboard is an illustrative administrator scenario with broad module authorizations; actual menus still depend on SysWeb2 authorization and server role checks. Dynamic values, menu visibility, and row data are representative examples, not live user data or pixel captures from an authenticated IIS session.

IIS must expose D:\WEB\ToolsLib as the /ToolsLib virtual path (or equivalent static-content mapping), and the application-pool identity must have Read permission on the Images folder. Verify each image URL in a browser. If the site's virtual path differs, update the /ToolsLib/INSPEC/Help/Images/ prefix in the HelpDocs HTML files.

Images are AI-generated photorealistic illustrations, not actual photographs of INSPEC employees or site records.

IMPORTANT - DEPLOY UPDATED GUIDE CONTENT
Secure/Help.aspx.cs reads the shared folder first:
D:\WEB\ToolsLib\INSPEC\Help\
It only copies a HelpDocs HTML file from the application folder when the external file does not exist. It does NOT overwrite an existing external HTML file. Therefore, to publish the latest guide content, copy/replace the updated 01-*.html through 13-*.html files from the repository HelpDocs folder into D:\WEB\ToolsLib\INSPEC\Help\ as well as copying Images\ there. Keep a backup of the current external HTML files before replacing them.
