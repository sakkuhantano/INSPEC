INSPEC HELP CENTER - IMAGE DEPLOYMENT

The HelpDocs articles reference image URLs under:
/ToolsLib/INSPEC/Help/Images/

Copy the four JPEG files from the supplied INSPEC-Help-Images.zip into this physical IIS folder:
D:\WEB\ToolsLib\INSPEC\Help\Images\

Create the Images folder if it does not exist. The expected files are:
- hvac-inspection.jpg
- electrical-inspection.jpg
- pump-inspection.jpg
- spv-field-review.jpg

IIS must expose D:\WEB\ToolsLib as the /ToolsLib virtual path (or equivalent static-content mapping), and the application-pool identity must have Read permission on the Images folder. Verify each image URL in a browser. If the site's virtual path differs, update the /ToolsLib/INSPEC/Help/Images/ prefix in the HelpDocs HTML files.

Images are AI-generated photorealistic illustrations, not actual photographs of INSPEC employees or site records.
