<%@ Page Title="Help Editor" Language="C#" ValidateRequest="false" MasterPageFile="~/MasterPages/Site_BS_5.Master" AutoEventWireup="true" CodeBehind="HelpEditor.aspx.cs" Inherits="INSPEC.Secure.HelpEditor" %>
<%@ MasterType VirtualPath="~/MasterPages/Site_BS_5.Master" %>
<asp:Content ID="Content1" ContentPlaceHolderID="head" runat="server">
    <link rel="stylesheet" type="text/css" href="../CSSCus/help.css" />
    <style>
        .help-editor-page{max-width:1500px;margin:0 auto;padding:1rem 0 2rem}
        .help-editor-workspace{display:grid;grid-template-columns:260px minmax(0,1fr);gap:1rem}
        .help-editor-sidebar,.help-editor-main{background:var(--bs-body-bg);border:1px solid var(--bs-border-color);border-radius:.85rem;padding:1rem;min-width:0}
        .help-editor-canvas{min-height:480px;max-height:70vh;overflow:auto;border:1px solid var(--bs-border-color);border-radius:.65rem;padding:1.25rem;background:var(--bs-body-bg);outline:none}
        .help-editor-canvas:focus{border-color:var(--bs-primary);box-shadow:0 0 0 .2rem rgba(var(--bs-primary-rgb),.12)}
        .help-editor-preview{min-height:480px;max-height:70vh;overflow:auto;border:1px solid var(--bs-border-color);border-radius:.65rem;padding:1.25rem}
        .help-editor-toolbar{display:flex;flex-wrap:wrap;gap:.35rem;padding:.55rem;border:1px solid var(--bs-border-color);border-radius:.65rem;background:var(--bs-tertiary-bg)}
        .help-editor-toolbar .btn{min-width:36px}
        .help-editor-document-list{max-height:65vh;overflow:auto}
        .help-editor-document-list .form-select{font-size:.82rem}
        .help-editor-status{min-height:1.5rem}
        .help-editor-canvas img,.help-editor-preview img{max-width:100%;height:auto}\n        .help-editor-canvas > .help-article,.help-editor-preview > .help-article{border:0;box-shadow:none;padding:0;margin:0}
        .help-editor-canvas video,.help-editor-preview video,.help-editor-canvas iframe,.help-editor-preview iframe{max-width:100%;width:min(100%,760px);aspect-ratio:16/9}
        @media(max-width:767.98px){.help-editor-workspace{grid-template-columns:1fr}.help-editor-document-list{max-height:220px}.help-editor-canvas,.help-editor-preview{min-height:380px}}
    </style>
    <script type="text/javascript">
        window.HelpEditor = (function () {
            var savedRange = null;
            function editor() { return document.getElementById("helpEditorCanvas"); }
            function preview() { return document.getElementById("helpEditorPreview"); }
            function hidden() { return document.getElementById("<%= hfContentHtml.ClientID %>"); }
            function syncContent() {
                var e = editor();
                if (e && hidden()) hidden().value = e.innerHTML;
                return true;
            }
            function rangeIsInsideEditor(range, e) {
                if (!range || !e) return false;
                var node = range.commonAncestorContainer;
                if (node && node.nodeType === 3) node = node.parentNode;
                return node === e || e.contains(node);
            }
            function rememberSelection() {
                var e = editor(), selection = window.getSelection();
                if (!e || !selection || selection.rangeCount === 0) return;
                var range = selection.getRangeAt(0);
                if (rangeIsInsideEditor(range, e)) savedRange = range.cloneRange();
            }
            function restoreSelection() {
                var e = editor(), selection = window.getSelection();
                if (!e || !selection || !savedRange || !rangeIsInsideEditor(savedRange, e)) return false;
                e.focus();
                selection.removeAllRanges();
                selection.addRange(savedRange);
                return true;
            }
            function command(name, value) {
                var e = editor(); if (!e) return;
                if (!restoreSelection()) e.focus();
                document.execCommand(name, false, value || null);
                rememberSelection();
                syncContent();
            }
            function heading(tag) {
                var e = editor(); if (!e) return;
                if (!restoreSelection()) e.focus();
                document.execCommand("formatBlock", false, tag);
                rememberSelection();
                syncContent();
            }
            function insertLink() {
                var url = window.prompt("Masukkan alamat tautan:");
                if (!url) return;
                command("createLink", url);
            }
            function insertTable() {
                command("insertHTML", '<table class="table table-bordered"><thead><tr><th>Kolom 1</th><th>Kolom 2</th></tr></thead><tbody><tr><td>Isi</td><td>Isi</td></tr></tbody></table><p></p>');
            }
            function insertHelpSteps() {
                var e = editor();
                if (!e) return;

                if (!restoreSelection())
                    e.focus();

                function findOrderedList(node) {
                    if (node && node.nodeType === 3)
                        node = node.parentNode;
                    while (node && node !== e) {
                        if (node.nodeType === 1 && node.tagName === "OL")
                            return node;
                        node = node.parentNode;
                    }
                    return null;
                }

                var selection = window.getSelection();
                var list = null;
                if (selection && selection.rangeCount > 0) {
                    list = findOrderedList(selection.getRangeAt(0).commonAncestorContainer);
                    if (!list)
                        list = findOrderedList(selection.anchorNode);
                }

                if (!list) {
                    document.execCommand("insertOrderedList", false, null);
                    selection = window.getSelection();
                    if (selection && selection.rangeCount > 0) {
                        list = findOrderedList(selection.getRangeAt(0).commonAncestorContainer);
                        if (!list)
                            list = findOrderedList(selection.anchorNode);
                    }
                }

                if (list) {
                    list.classList.add("help-steps");
                }

                rememberSelection();
                syncContent();
            }
            function setCardBackground(value) {
                var picker = document.getElementById("helpCardBackground");
                if (picker && /^#[0-9a-f]{6}$/i.test(value || ""))
                    picker.value = value;
            }

            function syncCardBackgroundPreset() {
                var picker = document.getElementById("helpCardBackground");
                var preset = document.getElementById("helpCardBackgroundPreset");
                if (!picker || !preset) return;
                var matched = false;
                for (var i = 0; i < preset.options.length; i++) {
                    if (preset.options[i].value &&
                        preset.options[i].value.toLowerCase() === picker.value.toLowerCase()) {
                        preset.selectedIndex = i;
                        matched = true;
                        break;
                    }
                }
                if (!matched) preset.value = "";
            }

            function insertCustomCallout() {
                var e = editor();
                if (!e) return;

                var iconPicker = document.getElementById("helpCardIcon");
                var backgroundPicker = document.getElementById("helpCardBackground");
                var iconClass = iconPicker ? iconPicker.value : "bi-lightbulb-fill";
                var backgroundColor = backgroundPicker ? backgroundPicker.value : "#eef5ff";

                if (!/^bi-[a-z0-9-]+$/.test(iconClass))
                    iconClass = "bi-lightbulb-fill";
                if (!/^#[0-9a-f]{6}$/i.test(backgroundColor))
                    backgroundColor = "#eef5ff";

                restoreSelection();
                var selection = window.getSelection();
                var range;
                if (selection && selection.rangeCount > 0 && rangeIsInsideEditor(selection.getRangeAt(0), e)) {
                    range = selection.getRangeAt(0).cloneRange();
                } else {
                    range = document.createRange();
                    range.selectNodeContents(e);
                    range.collapse(false);
                }

                var selectedContent = null;
                if (!range.collapsed)
                    selectedContent = range.extractContents();

                var card = document.createElement("div");
                card.className = "help-callout help-callout-custom";
                card.style.backgroundColor = backgroundColor;

                var icon = document.createElement("i");
                icon.className = "bi " + iconClass;
                icon.setAttribute("aria-hidden", "true");

                var body = document.createElement("div");
                var heading = document.createElement("strong");
                heading.textContent = "Judul card";
                body.appendChild(heading);
                body.appendChild(document.createElement("br"));

                if (selectedContent && selectedContent.childNodes.length) {
                    body.appendChild(selectedContent);
                } else {
                    body.appendChild(document.createTextNode("Tulis isi card di sini."));
                }

                card.appendChild(icon);
                card.appendChild(body);

                // Put the card between paragraphs and keep the text after the cursor.
                var paragraph = range.startContainer;
                if (paragraph && paragraph.nodeType === 3)
                    paragraph = paragraph.parentNode;
                while (paragraph && paragraph !== e &&
                       !(paragraph.nodeType === 1 && paragraph.tagName === "P"))
                    paragraph = paragraph.parentNode;

                if (paragraph && paragraph !== e && paragraph.parentNode) {
                    var tailRange = document.createRange();
                    tailRange.setStart(range.startContainer, range.startOffset);
                    tailRange.setEnd(paragraph, paragraph.childNodes.length);
                    var tailContent = tailRange.extractContents();

                    var afterParagraph = paragraph.cloneNode(false);
                    afterParagraph.appendChild(tailContent);

                    var parent = paragraph.parentNode;
                    parent.insertBefore(card, paragraph.nextSibling);

                    if (afterParagraph.textContent || afterParagraph.querySelector("img,video,iframe,table"))
                        parent.insertBefore(afterParagraph, card.nextSibling);

                    if (!paragraph.textContent && !paragraph.querySelector("img,video,iframe,table"))
                        parent.removeChild(paragraph);
                } else {
                    range.insertNode(card);
                }

                // Place the caret inside the card body for immediate editing.
                var endRange = document.createRange();
                endRange.selectNodeContents(body);
                endRange.collapse(false);
                selection = window.getSelection();
                selection.removeAllRanges();
                selection.addRange(endRange);
                rememberSelection();
                syncContent();
            }
            function prepareMediaInsertion() {
                var e = editor();
                if (!e) return true;
                restoreSelection();
                var selection = window.getSelection();
                var range = null;
                if (selection && selection.rangeCount > 0 && rangeIsInsideEditor(selection.getRangeAt(0), e)) {
                    range = selection.getRangeAt(0).cloneRange();
                } else {
                    range = document.createRange();
                    range.selectNodeContents(e);
                    range.collapse(false);
                }
                // Keep selected text and place the media immediately after it.
                range.collapse(false);
                var marker = document.createComment("HELP_MEDIA_INSERT");
                range.insertNode(marker);

                // Split a paragraph at the marker so a block image/video is inserted
                // between paragraphs instead of becoming invalid nested paragraph content.
                var block = marker.parentNode;
                while (block && block !== e && !(block.nodeType === 1 && block.tagName === "P"))
                    block = block.parentNode;
                if (block && block !== e && block.parentNode) {
                    var afterRange = document.createRange();
                    afterRange.setStartAfter(marker);
                    afterRange.setEnd(block, block.childNodes.length);
                    var afterContent = afterRange.extractContents();
                    var afterParagraph = block.cloneNode(false);
                    afterParagraph.appendChild(afterContent);
                    var parent = block.parentNode;
                    parent.insertBefore(marker, block.nextSibling);
                    if (afterParagraph.childNodes.length)
                        parent.insertBefore(afterParagraph, marker.nextSibling);
                }

                savedRange = null;
                return syncContent();
            }
            function togglePreview() {
                syncContent();
                var e = editor(), p = preview();
                if (!e || !p) return;
                var show = p.classList.contains("d-none");
                if (show) {
                    p.innerHTML = e.innerHTML;
                    p.classList.remove("d-none"); e.classList.add("d-none");
                    document.getElementById("btnHelpPreview").innerHTML = '<i class="bi bi-pencil me-1"></i>Kembali ke Editor';
                } else {
                    e.classList.remove("d-none"); p.classList.add("d-none");
                    document.getElementById("btnHelpPreview").innerHTML = '<i class="bi bi-eye me-1"></i>Preview';
                }
            }
            function init() {
                var e = editor(), h = hidden();
                if (e && h && h.value) e.innerHTML = h.value;
                if (e) {
                    e.addEventListener("input", function () { rememberSelection(); syncContent(); });
                    e.addEventListener("keyup", rememberSelection);
                    e.addEventListener("mouseup", rememberSelection);
                    e.addEventListener("blur", syncContent);
                    document.addEventListener("selectionchange", function () {
                        if (document.activeElement === e) rememberSelection();
                    });
                }
                // Do not post the previous article's HTML when switching the article dropdown.
                var documents = document.getElementById("<%= ddlDocuments.ClientID %>");
                if (documents && h) documents.addEventListener("change", function () { h.value = ""; }, true);
            }
            return {
                syncContent:syncContent, command:command, heading:heading,
                insertLink:insertLink, insertTable:insertTable, insertHelpSteps:insertHelpSteps,
                insertCustomCallout:insertCustomCallout,
                setCardBackground:setCardBackground, syncCardBackgroundPreset:syncCardBackgroundPreset,
                prepareMediaInsertion:prepareMediaInsertion, togglePreview:togglePreview, init:init
            };
        })();
        document.addEventListener("DOMContentLoaded", HelpEditor.init);
    </script>
</asp:Content>
<asp:Content ID="Content2" ContentPlaceHolderID="ContentPlaceHolder1" runat="server">
<div class="help-editor-page container-fluid">
    <div class="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-3">
        <div>
            <h1 class="h4 fw-bold mb-1">Help Center Editor</h1>
            <div class="small text-muted">Kelola artikel, gambar, video, dan riwayat revisi panduan.</div>
        </div>
        <a href="Help.aspx" class="btn btn-outline-secondary btn-sm"><i class="bi bi-arrow-left me-1"></i>Kembali ke Help Center</a>
    </div>
    <asp:Label ID="lblStatus" runat="server" CssClass="help-editor-status small text-muted d-block mb-2" />
    <div class="help-editor-workspace">
        <aside class="help-editor-sidebar">
            <label class="form-label fw-semibold small" for="<%= ddlDocuments.ClientID %>">Daftar Artikel</label>
            <asp:DropDownList ID="ddlDocuments" runat="server" CssClass="form-select form-select-sm mb-2" AutoPostBack="true" OnSelectedIndexChanged="ddlDocuments_SelectedIndexChanged" />
            <asp:Button ID="btnNewDocument" runat="server" Text="Artikel Baru" CssClass="btn btn-outline-primary btn-sm w-100 mb-3" OnClick="btnNewDocument_Click" />
            <hr />
            <label class="form-label fw-semibold small" for="<%= ddlVersions.ClientID %>">Riwayat Versi</label>
            <asp:DropDownList ID="ddlVersions" runat="server" CssClass="form-select form-select-sm mb-2" />
            <asp:Button ID="btnRestoreVersion" runat="server" Text="Pulihkan Versi" CssClass="btn btn-outline-secondary btn-sm w-100" OnClick="btnRestoreVersion_Click" OnClientClick="return HelpEditor.syncContent();" />
            <div class="form-text mt-3">Pemulihan membuat revisi baru. Versi lama tetap tersimpan.</div>
        </aside>
        <section class="help-editor-main">
            <asp:HiddenField ID="hfDocumentID" runat="server" />
            <asp:HiddenField ID="hfContentHtml" runat="server" ClientIDMode="Static" ValidateRequestMode="Disabled" />
            <div class="row g-2 mb-3">
                <div class="col-12 col-lg-7">
                    <label class="form-label small fw-semibold">Judul Artikel</label>
                    <asp:TextBox ID="txtTitle" runat="server" CssClass="form-control" MaxLength="250" />
                </div>
                <div class="col-6 col-lg-3">
                    <label class="form-label small fw-semibold">Kategori</label>
                    <asp:DropDownList ID="ddlCategory" runat="server" CssClass="form-select">
                        <asp:ListItem Value="basics">Dasar</asp:ListItem>
                        <asp:ListItem Value="staff">Staff</asp:ListItem>
                        <asp:ListItem Value="spv">SPV</asp:ListItem>
                        <asp:ListItem Value="chief">Chief</asp:ListItem>
                        <asp:ListItem Value="schedule">Jadwal</asp:ListItem>
                        <asp:ListItem Value="offline">Offline &amp; Sync</asp:ListItem>
                        <asp:ListItem Value="modules">Modul Lain</asp:ListItem>
                    </asp:DropDownList>
                </div>
                <div class="col-6 col-lg-2">
                    <label class="form-label small fw-semibold">Urutan</label>
                    <asp:TextBox ID="txtDisplayOrder" runat="server" CssClass="form-control" TextMode="Number" />
                </div>
            </div>
            <div class="help-editor-toolbar mb-2" role="toolbar" aria-label="Format artikel">
                <button type="button" class="btn btn-sm btn-light border" title="Undo" aria-label="Undo" onclick="HelpEditor.command('undo')"><i class="bi bi-arrow-counterclockwise"></i></button>
                <button type="button" class="btn btn-sm btn-light border" title="Redo" aria-label="Redo" onclick="HelpEditor.command('redo')"><i class="bi bi-arrow-clockwise"></i></button>
                <button type="button" class="btn btn-sm btn-light border" title="Tebal" onclick="HelpEditor.command('bold')"><i class="bi bi-type-bold"></i></button>
                <button type="button" class="btn btn-sm btn-light border" title="Miring" onclick="HelpEditor.command('italic')"><i class="bi bi-type-italic"></i></button>
                <button type="button" class="btn btn-sm btn-light border" title="Garis bawah" onclick="HelpEditor.command('underline')"><i class="bi bi-type-underline"></i></button>
                <input type="color" class="form-control form-control-color" value="#212529" title="Warna teks" aria-label="Warna teks" onchange="HelpEditor.command('foreColor',this.value)" />
                <select class="form-select form-select-sm" style="width:auto;min-width:125px" title="Jenis huruf" aria-label="Jenis huruf" onchange="HelpEditor.command('fontName',this.value);this.selectedIndex=0;">
                    <option value="">Jenis huruf</option>
                    <option value="Arial">Arial</option>
                    <option value="Georgia">Georgia</option>
                    <option value="Tahoma">Tahoma</option>
                    <option value="Verdana">Verdana</option>
                    <option value="Times New Roman">Times New Roman</option>
                    <option value="Courier New">Courier New</option>
                </select>
                <button type="button" class="btn btn-sm btn-light border" title="Judul bagian" onclick="HelpEditor.heading('h3')">H3</button>
                <button type="button" class="btn btn-sm btn-light border" title="Subjudul" onclick="HelpEditor.heading('h4')">H4</button>
                <button type="button" class="btn btn-sm btn-light border" title="Daftar" onclick="HelpEditor.command('insertUnorderedList')"><i class="bi bi-list-ul"></i></button>
                <button type="button" class="btn btn-sm btn-light border" title="Daftar bernomor" onclick="HelpEditor.command('insertOrderedList')"><i class="bi bi-list-ol"></i></button>
                <button type="button" class="btn btn-sm btn-light border" title="Daftar langkah dengan nomor bulat biru" onclick="HelpEditor.insertHelpSteps()"><i class="bi bi-list-ol text-primary me-1"></i>Langkah</button>
                <button type="button" class="btn btn-sm btn-light border" title="Tautan" onclick="HelpEditor.insertLink()"><i class="bi bi-link-45deg"></i></button>
                <button type="button" class="btn btn-sm btn-light border" title="Tabel" onclick="HelpEditor.insertTable()"><i class="bi bi-table"></i></button>
                <select id="helpCardIcon" class="form-select form-select-sm" style="width:auto;min-width:145px" title="Pilih ikon card" aria-label="Ikon card">
                    <option value="bi-lightbulb-fill">Lampu</option>
                    <option value="bi-question-circle-fill">Pertanyaan</option>
                    <option value="bi-info-circle-fill">Informasi</option>
                    <option value="bi-exclamation-triangle-fill">Peringatan</option>
                    <option value="bi-check-circle-fill">Selesai / Tips</option>
                    <option value="bi-shield-check">Keamanan</option>
                    <option value="bi-clipboard-check-fill">Checklist</option>
                    <option value="bi-chat-square-text-fill">Catatan</option>
                    <option value="bi-star-fill">Penting</option>
                    <option value="bi-gear-fill">Pengaturan</option>
                </select>
                <select id="helpCardBackgroundPreset" class="form-select form-select-sm" style="width:auto;min-width:155px" title="Pilihan warna background card" aria-label="Pilihan warna background card" onchange="HelpEditor.setCardBackground(this.value)">
                    <option value="#eef5ff" selected>Biru lembut</option>
                    <option value="#fff3cd">Kuning lembut</option>
                    <option value="#e7f5ec">Hijau lembut</option>
                    <option value="#fce8e8">Merah muda</option>
                    <option value="#f1ebff">Ungu lembut</option>
                    <option value="#fce7f3">Pink lembut</option>
                    <option value="#e6f7fb">Cyan lembut</option>
                    <option value="#fff0e0">Oranye lembut</option>
                    <option value="#f1f3f5">Abu-abu</option>
                    <option value="#f5f5dc">Beige</option>
                    <option value="#f0fff0">Honeydew</option>
                    <option value="#f0f8ff">Alice blue</option>
                    <option value="#e6e6fa">Lavender</option>
                    <option value="#ffffff">Putih</option>
                    <option value="">Custom RGB</option>
                </select>
                <input type="color" id="helpCardBackground" class="form-control form-control-color" value="#eef5ff" title="Warna custom RGB" aria-label="Warna custom RGB" oninput="HelpEditor.syncCardBackgroundPreset()" />
                <button type="button" class="btn btn-sm btn-outline-primary" title="Sisipkan card dengan ikon dan warna terpilih" onclick="HelpEditor.insertCustomCallout()"><i class="bi bi-card-text me-1"></i>Sisipkan Card</button>
                <button type="button" id="btnHelpPreview" class="btn btn-sm btn-outline-primary ms-auto" onclick="HelpEditor.togglePreview()"><i class="bi bi-eye me-1"></i>Preview</button>
            </div>
            <div id="helpEditorCanvas" class="help-editor-canvas" contenteditable="true" spellcheck="true"></div>
            <div id="helpEditorPreview" class="help-editor-preview d-none"></div>
            <div class="border rounded-3 p-3 mt-3">
                <div class="fw-semibold small mb-2">Tambahkan Gambar atau Video</div>
                <div class="row g-2 align-items-end">
                    <div class="col-12 col-md-7">
                        <label class="form-label small">Upload gambar / video</label>
                        <asp:FileUpload ID="fuMedia" runat="server" CssClass="form-control form-control-sm" />
                    </div>
                    <div class="col-12 col-md-5">
                        <asp:Button ID="btnUploadMedia" runat="server" Text="Upload & Sisipkan" CssClass="btn btn-outline-primary btn-sm w-100" OnClick="btnUploadMedia_Click" OnClientClick="return HelpEditor.prepareMediaInsertion();" />
                    </div>
                    <div class="col-12">
                        <label class="form-label small">Atau masukkan URL video YouTube / MP4</label>
                        <div class="input-group">
                            <asp:TextBox ID="txtVideoUrl" runat="server" CssClass="form-control form-control-sm" placeholder="https://..." />
                            <asp:Button ID="btnInsertVideo" runat="server" Text="Sisipkan Video" CssClass="btn btn-outline-secondary btn-sm" OnClick="btnInsertVideo_Click" OnClientClick="return HelpEditor.prepareMediaInsertion();" />
                        </div>
                    </div>
                </div>
                <div class="form-text">Letakkan kursor pada posisi gambar atau video yang diinginkan sebelum menekan tombol sisipkan. File media disimpan satu kali dan dapat dipakai kembali di artikel atau revisi lain.</div>
            </div>
            <div class="row g-2 mt-3 align-items-end">
                <div class="col-12 col-lg-8">
                    <label class="form-label small">Catatan perubahan</label>
                    <asp:TextBox ID="txtChangeRemark" runat="server" CssClass="form-control form-control-sm" MaxLength="500" placeholder="Contoh: Menambahkan langkah pemeriksaan..." />
                </div>
                <div class="col-12 col-lg-4 d-flex gap-2">
                    <asp:Button ID="btnSaveDraft" runat="server" Text="Save Draft" CssClass="btn btn-outline-primary flex-fill" OnClick="btnSaveDraft_Click" OnClientClick="return HelpEditor.syncContent();" />
                    <asp:Button ID="btnPublish" runat="server" Text="Publish" CssClass="btn btn-primary flex-fill" OnClick="btnPublish_Click" OnClientClick="return HelpEditor.syncContent();" />
                </div>
            </div>
        </section>
    </div>
</div>
</asp:Content>