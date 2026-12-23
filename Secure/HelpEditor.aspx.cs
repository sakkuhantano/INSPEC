using System;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using WAL;

namespace INSPEC.Secure
{
    public partial class HelpEditor : WAL.PB
    {
        #region Variables
        private const string _MenuID = "10018";
        private const string _MediaInsertionMarker = "<!--HELP_MEDIA_INSERT-->";
        #endregion
        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack)
            {
                // 0 : cache null   1 : otorisasi menu (true)   2 : otorisasi menu (false)
                if (base.AllowRead(_MenuID) == 2)
                    throw new Exception(WAL.GF.MSG_ACCESS_DENIED);
                BindDocuments(0);
                if (ddlDocuments.Items.Count > 0)
                    LoadDocument(Convert.ToInt32(ddlDocuments.SelectedValue));
                else
                    ClearEditor();
            }

        }

        //private void EnsureAdministrator()
        //{
        //    string employeeId = Convert.ToString(Master.Mn_EmployeeID).Trim();
        //    if (employeeId.Length == 0)
        //        throw new HttpException(403, "Access denied.");

        //    using (var br = new WAL.BR.CF())
        //    {
        //        DataTable d = br.EQueryP(
        //            @"SELECT CASE WHEN EXISTS(SELECT 1 FROM dbo.SysWebUserUserGroup WHERE UserID=@U AND UserGroupID='administrator') THEN 1 ELSE 0 END AS IsAdmin",
        //            new SqlParameter[] { new SqlParameter("@U", employeeId) }
        //        );
        //        if (d.Rows.Count == 0 || Convert.ToInt32(d.Rows[0]["IsAdmin"]) != 1)
        //            throw new HttpException(403, "Only INSPEC administrators can edit Help Center articles.");
        //    }
        //}

        private void BindDocuments(int selectedId)
        {
            using (var br = new WAL.BR.CF())
            {
                DataTable d = br.EQueryP(
                    @"SELECT HelpDocumentID,
                             RIGHT('00'+CONVERT(VARCHAR(10),DisplayOrder),2) + '. ' + Title + CASE
                                 WHEN IsPublished=0 THEN ' (Draft)'
                                 WHEN UpdatedDate>PublishedDate THEN ' (Draft changes)'
                                 ELSE ' (Published)' END AS DocumentLabel
                      FROM dbo.INSPEC_M_HelpDocument
                      WHERE IsActive=1
                      ORDER BY DisplayOrder,HelpDocumentID",
                    new SqlParameter[0]
                );
                ddlDocuments.DataSource = d;
                ddlDocuments.DataTextField = "DocumentLabel";
                ddlDocuments.DataValueField = "HelpDocumentID";
                ddlDocuments.DataBind();
            }
            if (selectedId > 0 && ddlDocuments.Items.FindByValue(selectedId.ToString()) != null)
                ddlDocuments.SelectedValue = selectedId.ToString();
        }

        private void BindVersions(int documentId)
        {
            ddlVersions.Items.Clear();
            using (var br = new WAL.BR.CF())
            {
                DataTable d = br.EQueryP(
                    @"SELECT HelpDocumentVersionID,
                             'v' + CONVERT(VARCHAR(10),VersionNo) + ' - ' + VersionStatus + ' - ' +
                             CONVERT(VARCHAR(16),CreatedDate,120) AS VersionLabel
                      FROM dbo.INSPEC_M_HelpDocumentVersion
                      WHERE HelpDocumentID=@ID
                      ORDER BY VersionNo DESC",
                    new SqlParameter[] { new SqlParameter("@ID", documentId) }
                );
                ddlVersions.DataSource = d;
                ddlVersions.DataTextField = "VersionLabel";
                ddlVersions.DataValueField = "HelpDocumentVersionID";
                ddlVersions.DataBind();
            }
        }

        private void LoadDocument(int documentId)
        {
            using (var br = new WAL.BR.CF())
            {
                DataTable d = br.EQueryP(
                    @"SELECT HelpDocumentID,Title,Category,DisplayOrder,ContentHTML
                      FROM dbo.INSPEC_M_HelpDocument
                      WHERE HelpDocumentID=@ID AND IsActive=1",
                    new SqlParameter[] { new SqlParameter("@ID", documentId) }
                );
                if (d.Rows.Count == 0) { ClearEditor(); return; }
                DataRow row = d.Rows[0];
                hfDocumentID.Value = Convert.ToString(row["HelpDocumentID"]);
                txtTitle.Text = Convert.ToString(row["Title"]);
                string category = Convert.ToString(row["Category"]);
                if (ddlCategory.Items.FindByValue(category) != null)
                    ddlCategory.SelectedValue = category;
                txtDisplayOrder.Text = Convert.ToString(row["DisplayOrder"]);
                hfContentHtml.Value = Convert.ToString(row["ContentHTML"]);
            }
            BindVersions(documentId);
        }

        private void ClearEditor()
        {
            hfDocumentID.Value = "0";
            txtTitle.Text = String.Empty;
            ddlCategory.SelectedValue = "basics";
            txtDisplayOrder.Text = "1";
            hfContentHtml.Value = "<article class=\"help-article\"><h2>Artikel Baru</h2><p>Mulai tulis panduan di sini.</p></article>";
            ddlVersions.Items.Clear();
        }

        protected void ddlDocuments_SelectedIndexChanged(object sender, EventArgs e)
        {
            int id;
            if (Int32.TryParse(ddlDocuments.SelectedValue, out id))
                LoadDocument(id);
        }

        protected void btnNewDocument_Click(object sender, EventArgs e)
        {
            string employeeId = Convert.ToString(Master.Mn_EmployeeID).Trim();
            string key = "help-" + Guid.NewGuid().ToString("N");
            string content = "<article class=\"help-article\"><div class=\"help-article-kicker\">PANDUAN INSPEC</div><h2>Artikel Baru</h2><p>Mulai tulis panduan di sini.</p></article>";
            using (var br = new WAL.BR.CF())
            {
                DataTable d = br.EQueryP(
                    @"BEGIN TRANSACTION;
                      DECLARE @ID INT,@Order INT;
                      SELECT @ID=ISNULL(MAX(HelpDocumentID),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (TABLOCKX,HOLDLOCK);
                      SELECT @Order=ISNULL(MAX(DisplayOrder),0)+1 FROM dbo.INSPEC_M_HelpDocument WITH (UPDLOCK,HOLDLOCK);
                      INSERT dbo.INSPEC_M_HelpDocument
                        (HelpDocumentID,DocumentKey,Title,Category,DisplayOrder,ContentHTML,IsPublished,IsActive,CreatedBy,CreatedDate)
                      VALUES(@ID,@Key,N'Artikel Baru','basics',@Order,@Html,0,1,@UserID,GETDATE());
                      COMMIT TRANSACTION;
                      SELECT @ID AS HelpDocumentID;",
                    new SqlParameter[] {
                        new SqlParameter("@Key", key),
                        new SqlParameter("@Html", content),
                        new SqlParameter("@UserID", employeeId)
                    }
                );
                int newId = Convert.ToInt32(d.Rows[0]["HelpDocumentID"]);
                BindDocuments(newId);
                LoadDocument(newId);
            }
            GF.MsgBox(this, "Artikel baru dibuat. Lengkapi isinya, lalu simpan sebagai draft.", "BS-5.3.0");
        }

        protected void btnSaveDraft_Click(object sender, EventArgs e)
        {
            SaveDocument(false);
            GF.MsgBox(this, "Draft berhasil disimpan. Versi yang sedang tampil di Help Center tidak berubah.", "BS-5.3.0");
        }

        protected void btnPublish_Click(object sender, EventArgs e)
        {
            SaveDocument(true);
            GF.MsgBox(this, "Artikel berhasil dipublikasikan. Help Center sekarang menampilkan versi ini.", "BS-5.3.0");
        }

        private void SaveDocument(bool publish)
        {
            int documentId;
            if (!Int32.TryParse(hfDocumentID.Value, out documentId) || documentId <= 0)
                throw new InvalidOperationException("Pilih atau buat artikel terlebih dahulu.");

            string title = (txtTitle.Text ?? String.Empty).Trim();
            if (title.Length == 0)
                throw new InvalidOperationException("Judul artikel wajib diisi.");
            if (title.Length > 250) title = title.Substring(0, 250);

            string category = (ddlCategory.SelectedValue ?? "basics").Trim();
            int displayOrder;
            if (!Int32.TryParse(txtDisplayOrder.Text, out displayOrder) || displayOrder < 1)
                throw new InvalidOperationException("Urutan artikel harus berupa angka lebih besar dari 0.");

            string html = SanitizeEditorHtml(hfContentHtml.Value ?? String.Empty);
            if (String.IsNullOrWhiteSpace(html))
                throw new InvalidOperationException("Isi artikel belum diisi.");

            string userId = Convert.ToString(Master.Mn_EmployeeID).Trim();
            string status = publish ? "PUBLISHED" : "DRAFT";
            string remark = (txtChangeRemark.Text ?? String.Empty).Trim();

            using (var br = new WAL.BR.CF())
            {
                br.EQueryP(
                    @"BEGIN TRY
                        BEGIN TRANSACTION;
                        DECLARE @VersionNo INT,@VersionID INT;
                        SELECT @VersionNo=ISNULL(MAX(VersionNo),0)+1
                          FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX,HOLDLOCK)
                          WHERE HelpDocumentID=@ID;
                        SELECT @VersionID=ISNULL(MAX(HelpDocumentVersionID),0)+1
                          FROM dbo.INSPEC_M_HelpDocumentVersion WITH (TABLOCKX,HOLDLOCK);

                        UPDATE dbo.INSPEC_M_HelpDocument
                           SET Title=@Title,Category=@Category,DisplayOrder=@DisplayOrder,
                               ContentHTML=@Html,UpdatedBy=@UserID,UpdatedDate=GETDATE()
                         WHERE HelpDocumentID=@ID AND IsActive=1;

                        IF @@ROWCOUNT=0 RAISERROR('Artikel tidak ditemukan.',16,1);

                        IF @Publish=1
                            UPDATE dbo.INSPEC_M_HelpDocument
                               SET PublishedTitle=@Title,PublishedCategory=@Category,
                                   PublishedDisplayOrder=@DisplayOrder,PublishedContentHTML=@Html,
                                   PublishedVersionNo=@VersionNo,IsPublished=1,
                                   PublishedBy=@UserID,PublishedDate=GETDATE()
                             WHERE HelpDocumentID=@ID;

                        INSERT dbo.INSPEC_M_HelpDocumentVersion
                            (HelpDocumentVersionID,HelpDocumentID,VersionNo,Title,Category,DisplayOrder,ContentHTML,VersionStatus,ChangeRemark,CreatedBy,CreatedDate)
                        VALUES(@VersionID,@ID,@VersionNo,@Title,@Category,@DisplayOrder,@Html,@Status,NULLIF(@Remark,''),@UserID,GETDATE());

                        COMMIT TRANSACTION;
                      END TRY
                      BEGIN CATCH
                        IF @@TRANCOUNT>0 ROLLBACK TRANSACTION;
                        DECLARE @Err NVARCHAR(4000);
                        SET @Err=ERROR_MESSAGE();
                        RAISERROR(@Err,16,1);
                      END CATCH;",
                    new SqlParameter[] {
                        new SqlParameter("@ID", documentId),
                        new SqlParameter("@Title", title),
                        new SqlParameter("@Category", category),
                        new SqlParameter("@DisplayOrder", displayOrder),
                        new SqlParameter("@Html", html),
                        new SqlParameter("@UserID", userId),
                        new SqlParameter("@Publish", publish ? 1 : 0),
                        new SqlParameter("@Status", status),
                        new SqlParameter("@Remark", remark)
                    }
                );
            }
            txtChangeRemark.Text = String.Empty;
            BindDocuments(documentId);
            LoadDocument(documentId);
        }

        protected void btnRestoreVersion_Click(object sender, EventArgs e)
        {
            int versionId, documentId;
            if (!Int32.TryParse(ddlVersions.SelectedValue, out versionId) ||
                !Int32.TryParse(hfDocumentID.Value, out documentId))
                throw new InvalidOperationException("Pilih versi yang akan dipulihkan.");

            using (var br = new WAL.BR.CF())
            {
                DataTable d = br.EQueryP(
                    @"SELECT TOP 1 Title,Category,DisplayOrder,ContentHTML
                      FROM dbo.INSPEC_M_HelpDocumentVersion
                      WHERE HelpDocumentVersionID=@VersionID AND HelpDocumentID=@DocumentID",
                    new SqlParameter[] {
                        new SqlParameter("@VersionID", versionId),
                        new SqlParameter("@DocumentID", documentId)
                    }
                );
                if (d.Rows.Count == 0)
                    throw new InvalidOperationException("Versi artikel tidak ditemukan.");
                DataRow row = d.Rows[0];
                txtTitle.Text = Convert.ToString(row["Title"]);
                string category = Convert.ToString(row["Category"]);
                if (ddlCategory.Items.FindByValue(category) != null)
                    ddlCategory.SelectedValue = category;
                txtDisplayOrder.Text = Convert.ToString(row["DisplayOrder"]);
                hfContentHtml.Value = Convert.ToString(row["ContentHTML"]);
            }
            SaveDocument(false);
            GF.MsgBox(this, "Versi dipulihkan sebagai draft baru. Publish jika sudah siap ditampilkan.", "BS-5.3.0");
        }

        protected void btnUploadMedia_Click(object sender, EventArgs e)
        {
            EnsureSelectedDocument();
            if (!fuMedia.HasFile)
                throw new InvalidOperationException("Pilih file gambar atau video terlebih dahulu.");
            if (fuMedia.PostedFile.ContentLength > 300 * 1024 * 1024)
                throw new InvalidOperationException("Ukuran media maksimal 300 MB.");

            string extension = Path.GetExtension(fuMedia.FileName).ToLowerInvariant();
            string mediaType;
            string contentType;
            if (new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".svg" }.Contains(extension))
            {
                mediaType = "IMAGE";
                contentType = extension == ".svg" ? "image/svg+xml" :
                    (extension == ".jpg" || extension == ".jpeg" ? "image/jpeg" :
                    (extension == ".png" ? "image/png" : (extension == ".gif" ? "image/gif" : "image/webp")));
            }
            else if (new[] { ".mp4", ".webm", ".ogg" }.Contains(extension))
            {
                mediaType = "VIDEO";
                contentType = extension == ".mp4" ? "video/mp4" : (extension == ".webm" ? "video/webm" : "video/ogg");
            }
            else
                throw new InvalidOperationException("Format yang didukung: JPG, PNG, GIF, WEBP, SVG, MP4, WEBM, atau OGG.");

            byte[] hash;
            using (SHA256 sha = SHA256.Create())
            {
                fuMedia.PostedFile.InputStream.Position = 0;
                hash = sha.ComputeHash(fuMedia.PostedFile.InputStream);
                fuMedia.PostedFile.InputStream.Position = 0;
            }

            string mediaName = Path.GetFileNameWithoutExtension(fuMedia.FileName);
            int mediaId;
            string mediaUrl = GetOrCreateUploadedMedia(mediaType, mediaName, extension, contentType, fuMedia.PostedFile, hash, out mediaId);

            string html = hfContentHtml.Value ?? String.Empty;
            string mediaHtml;

            if (mediaType == "IMAGE")
            {
                string altText = (txtImageAlt.Text ?? String.Empty).Trim();
                if (altText.Length == 0)
                    altText = mediaName;

                string caption = (txtImageCaption.Text ?? String.Empty).Trim();
                string imageUrl = HttpUtility.HtmlAttributeEncode(mediaUrl);
                string encodedAlt = HttpUtility.HtmlAttributeEncode(altText);

                if (String.Equals(ddlImageFigureType.SelectedValue, "help-ui-figure", StringComparison.OrdinalIgnoreCase))
                {
                    string imageTitle = (txtImageTitle.Text ?? String.Empty).Trim();
                    if (imageTitle.Length == 0)
                        imageTitle = mediaName;

                    string deviceClass = String.Equals(ddlImageDevice.SelectedValue, "desktop", StringComparison.OrdinalIgnoreCase)
                        ? "help-ui-desktop" : "help-ui-mobile";

                    StringBuilder figure = new StringBuilder();
                    figure.Append("<figure class=\"help-ui-figure\">");
                    figure.Append("<div class=\"help-ui-title\">")
                          .Append(HttpUtility.HtmlEncode(imageTitle))
                          .Append("</div>");
                    figure.Append("<img class=\"img-fluid ")
                          .Append(deviceClass)
                          .Append("\" data-document-media-id=\"")
                          .Append(mediaId)
                          .Append("\" src=\"")
                          .Append(imageUrl)
                          .Append("\" alt=\"")
                          .Append(encodedAlt)
                          .Append("\" loading=\"lazy\" />");

                    if (caption.Length > 0)
                    {
                        figure.Append("<figcaption class=\"help-ui-caption\">")
                              .Append(HttpUtility.HtmlEncode(caption))
                              .Append("</figcaption>");
                    }

                    figure.Append("</figure>");
                    mediaHtml = figure.ToString();
                }
                else
                {
                    StringBuilder figure = new StringBuilder();
                    figure.Append("<figure class=\"help-figure\">");
                    figure.Append("<img class=\"img-fluid\" data-document-media-id=\"")
                          .Append(mediaId)
                          .Append("\" src=\"")
                          .Append(imageUrl)
                          .Append("\" alt=\"")
                          .Append(encodedAlt)
                          .Append("\" loading=\"lazy\" />");

                    if (caption.Length > 0)
                    {
                        figure.Append("<figcaption>")
                              .Append(HttpUtility.HtmlEncode(caption))
                              .Append("</figcaption>");
                    }

                    figure.Append("</figure>");
                    mediaHtml = figure.ToString();
                }
            }
            else
            {
                mediaHtml = "<div class=\"help-video-wrap\"><video controls playsinline preload=\"metadata\" data-document-media-id=\"" + mediaId + "\" src=\"" + HttpUtility.HtmlAttributeEncode(mediaUrl) + "\"></video></div>";
            }

            hfContentHtml.Value = InsertAtMediaAnchor(html, mediaHtml);
            GF.MsgBox(this, "Media berhasil ditambahkan. Simpan draft untuk menyimpan perubahan artikel.", "BS-5.3.0");
        }

        private string GetOrCreateUploadedMedia(string mediaType, string mediaName, string extension, string contentType, HttpPostedFile postedFile, byte[] hash, out int mediaId)
        {
            using (var br = new WAL.BR.CF())
            {
                DataTable existing = br.EQueryP(
                    @"SELECT TOP 1 DocumentMediaID,MediaURL,MediaPath
                      FROM dbo.INSPEC_M_HelpDocumentMedia
                      WHERE MediaType=@Type AND MediaHash=@Hash AND IsActive=1",
                    new SqlParameter[] {
                        new SqlParameter("@Type", mediaType),
                        new SqlParameter("@Hash", SqlDbType.VarBinary, 32) { Value = hash }
                    }
                );
                if (existing.Rows.Count > 0)
                {
                    mediaId = Convert.ToInt32(existing.Rows[0]["DocumentMediaID"]);
                    string existingPath = Convert.ToString(existing.Rows[0]["MediaPath"]);
                    string existingMediaBaseUrl = (PB.Url_WebFolder1 ?? String.Empty).Trim();
                    if (!String.IsNullOrWhiteSpace(existingPath) && !String.IsNullOrWhiteSpace(existingMediaBaseUrl))
                        return existingMediaBaseUrl.TrimEnd('/') + "/" + existingPath.Replace('\\', '/').TrimStart('/');
                    return Convert.ToString(existing.Rows[0]["MediaURL"]);
                }
            }

            string webFolder = (PB.Path_WebFolder1 ?? String.Empty).Trim();
            if (String.IsNullOrWhiteSpace(webFolder))
                throw new InvalidOperationException("Folder media INSPEC belum dikonfigurasi.");

            string mediaFolder = Path.Combine(webFolder, "INSPEC", "Help", "Media");
            if (!Directory.Exists(mediaFolder))
                Directory.CreateDirectory(mediaFolder);

            string fileName = BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant() + extension;
            string physicalPath = Path.Combine(mediaFolder, fileName);
            if (!File.Exists(physicalPath))
            {
                postedFile.InputStream.Position = 0;
                using (FileStream output = File.Create(physicalPath))
                    postedFile.InputStream.CopyTo(output);
            }

            string relativePath = Path.Combine("INSPEC", "Help", "Media", fileName);
            string mediaBaseUrl = (PB.Url_WebFolder1 ?? String.Empty).Trim();
            if (String.IsNullOrWhiteSpace(mediaBaseUrl))
                throw new InvalidOperationException("URL WebFolder INSPEC belum dikonfigurasi.");
            string mediaUrl = mediaBaseUrl.TrimEnd('/') + "/INSPEC/Help/Media/" + fileName;
            using (var br = new WAL.BR.CF())
            {
                DataTable d = br.EQueryP(
                    @"BEGIN TRANSACTION;
                      DECLARE @ID INT;
                      SELECT TOP 1 @ID=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK,HOLDLOCK)
                       WHERE MediaType=@Type AND MediaHash=@Hash;
                      IF @ID IS NULL
                      BEGIN
                        SELECT @ID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX,HOLDLOCK);
                        INSERT dbo.INSPEC_M_HelpDocumentMedia
                          (DocumentMediaID,MediaType,MediaName,MediaFileName,MediaPath,MediaURL,ContentType,FileSize,MediaHash,IsActive,CreatedBy,CreatedDate)
                        VALUES(@ID,@Type,@Name,@FileName,@Path,@URL,@ContentType,@FileSize,@Hash,1,@UserID,GETDATE());
                      END;
                      COMMIT TRANSACTION;
                      SELECT TOP 1 DocumentMediaID,MediaURL FROM dbo.INSPEC_M_HelpDocumentMedia WHERE MediaType=@Type AND MediaHash=@Hash;",
                    new SqlParameter[] {
                        new SqlParameter("@Type", mediaType),
                        new SqlParameter("@Hash", SqlDbType.VarBinary, 32) { Value = hash },
                        new SqlParameter("@Name", mediaName),
                        new SqlParameter("@FileName", fileName),
                        new SqlParameter("@Path", relativePath),
                        new SqlParameter("@URL", mediaUrl),
                        new SqlParameter("@ContentType", contentType),
                        new SqlParameter("@FileSize", postedFile.ContentLength),
                        new SqlParameter("@UserID", Convert.ToString(Master.Mn_EmployeeID).Trim())
                    }
                );
                mediaId = Convert.ToInt32(d.Rows[0]["DocumentMediaID"]);
                return Convert.ToString(d.Rows[0]["MediaURL"]);
            }
        }

        protected void btnInsertVideo_Click(object sender, EventArgs e)
        {
            EnsureSelectedDocument();
            string rawUrl = (txtVideoUrl.Text ?? String.Empty).Trim();
            Uri uri;
            if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out uri) || uri.Scheme != Uri.UriSchemeHttps)
                throw new InvalidOperationException("Masukkan URL video HTTPS yang valid.");

            string embedUrl = rawUrl;
            string host = uri.Host.ToLowerInvariant();
            string videoId = String.Empty;
            if (host == "youtu.be" || host.EndsWith(".youtube.com") || host == "youtube.com")
            {
                if (host == "youtu.be")
                    videoId = uri.AbsolutePath.Trim('/');
                else if (uri.AbsolutePath.StartsWith("/embed/", StringComparison.OrdinalIgnoreCase))
                    videoId = uri.AbsolutePath.Substring(7).Trim('/');
                else
                    videoId = HttpUtility.ParseQueryString(uri.Query)["v"] ?? String.Empty;
                if (videoId.Length == 0)
                    throw new InvalidOperationException("URL YouTube tidak berisi ID video yang valid.");
                embedUrl = "https://www.youtube-nocookie.com/embed/" + Uri.EscapeDataString(videoId);
            }
            else
            {
                string videoExtension = Path.GetExtension(uri.AbsolutePath).ToLowerInvariant();
                if (!(videoExtension == ".mp4" || videoExtension == ".webm" || videoExtension == ".ogg"))
                    throw new InvalidOperationException("Gunakan URL YouTube atau tautan langsung MP4, WEBM, atau OGG.");
            }

            string mediaName = (txtTitle.Text ?? String.Empty).Trim();
            if (mediaName.Length == 0) mediaName = "Video Tutorial";
            int mediaId = GetOrCreateExternalVideo(mediaName, embedUrl);
            string html = hfContentHtml.Value ?? String.Empty;
            string videoHtml = embedUrl.Contains("youtube-nocookie.com/embed/")
                ? "<div class=\"help-video-wrap\"><iframe data-document-media-id=\"" + mediaId + "\" src=\"" + HttpUtility.HtmlAttributeEncode(embedUrl) + "\" title=\"" + HttpUtility.HtmlAttributeEncode(mediaName) + "\" loading=\"lazy\" allow=\"accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture; web-share\" allowfullscreen></iframe></div>"
                : "<div class=\"help-video-wrap\"><video controls playsinline data-document-media-id=\"" + mediaId + "\" src=\"" + HttpUtility.HtmlAttributeEncode(embedUrl) + "\"></video></div>";
            hfContentHtml.Value = InsertAtMediaAnchor(html, videoHtml);
            txtVideoUrl.Text = String.Empty;
            GF.MsgBox(this, "Video berhasil ditambahkan. Simpan draft untuk menyimpan perubahan artikel.", "BS-5.3.0");
        }

        private int GetOrCreateExternalVideo(string name, string url)
        {
            using (var br = new WAL.BR.CF())
            {
                DataTable d = br.EQueryP(
                    @"BEGIN TRANSACTION;
                      DECLARE @ID INT;
                      SELECT TOP 1 @ID=DocumentMediaID FROM dbo.INSPEC_M_HelpDocumentMedia WITH (UPDLOCK,HOLDLOCK)
                       WHERE MediaType='VIDEO' AND MediaURL=@URL;
                      IF @ID IS NULL
                      BEGIN
                        SELECT @ID=ISNULL(MAX(DocumentMediaID),0)+1 FROM dbo.INSPEC_M_HelpDocumentMedia WITH (TABLOCKX,HOLDLOCK);
                        INSERT dbo.INSPEC_M_HelpDocumentMedia
                          (DocumentMediaID,MediaType,MediaName,MediaURL,ContentType,IsActive,CreatedBy,CreatedDate)
                        VALUES(@ID,'VIDEO',@Name,@URL,N'text/html',1,@UserID,GETDATE());
                      END;
                      COMMIT TRANSACTION;
                      SELECT @ID AS DocumentMediaID;",
                    new SqlParameter[] {
                        new SqlParameter("@URL", url),
                        new SqlParameter("@Name", name),
                        new SqlParameter("@UserID", Convert.ToString(Master.Mn_EmployeeID).Trim())
                    }
                );
                return Convert.ToInt32(d.Rows[0]["DocumentMediaID"]);
            }
        }

        private void EnsureSelectedDocument()
        {
            int documentId;
            if (!Int32.TryParse(hfDocumentID.Value, out documentId) || documentId <= 0)
                throw new InvalidOperationException("Pilih atau buat artikel terlebih dahulu.");
        }


        private static string SanitizeEditorHtml(string html)
        {
            html = Regex.Replace(html ?? String.Empty, @"<script\b[^>]*>[\s\S]*?</script\s*>", String.Empty, RegexOptions.IgnoreCase);
            html = Regex.Replace(html, @"\s+on[a-z]+\s*=\s*(""[^""]*""|'[^']*')", String.Empty, RegexOptions.IgnoreCase);
            html = Regex.Replace(html, @"(href|src)\s*=\s*(""|')\s*javascript:[\s\S]*?\2", "$1=\"#\"", RegexOptions.IgnoreCase);

            // Only YouTube's privacy-enhanced player is accepted as an iframe source.
            html = Regex.Replace(html, @"<iframe\b(?:(?!youtube-nocookie\.com)[\s\S])*?</iframe\s*>", String.Empty, RegexOptions.IgnoreCase);
            return html;
        }

        private static string InsertAtMediaAnchor(string html, string fragment)
        {
            html = html ?? String.Empty;
            int marker = html.IndexOf(_MediaInsertionMarker, StringComparison.Ordinal);
            if (marker >= 0)
                return html.Remove(marker, _MediaInsertionMarker.Length).Insert(marker, fragment);

            // Keep end-of-article behavior as a fallback when no cursor position exists.
            int close = html.LastIndexOf("</article>", StringComparison.OrdinalIgnoreCase);
            if (close >= 0)
                return html.Insert(close, fragment);
            return html + fragment;
        }
    }
}