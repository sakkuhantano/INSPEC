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
        .help-editor-preview-modal .help-editor-preview{min-height:0;max-height:none;overflow:visible;border:0;border-radius:0;padding:0;background:var(--bs-body-bg)}
        .help-editor-toolbar{display:flex;flex-direction:column;flex-wrap:nowrap;gap:.4rem;padding:.5rem;border:1px solid var(--bs-border-color);border-radius:.65rem;background:var(--bs-tertiary-bg)}
        .help-editor-toolbar-row{display:flex;flex-wrap:nowrap;align-items:center;gap:.22rem;width:100%;min-width:0;overflow:visible;white-space:nowrap;padding:0}
        .help-editor-toolbar-row>*{flex:0 1 auto;min-width:0}
        .help-editor-toolbar-row-actions{justify-content:flex-end;gap:.4rem;padding-top:.4rem;border-top:1px solid var(--bs-border-color)}
        .help-editor-toolbar-row-actions .btn{min-width:105px}
        .help-editor-toolbar .btn{min-width:27px;padding:.25rem .35rem;white-space:nowrap}
        .help-editor-toolbar-row-primary select{width:100px!important;min-width:0!important;flex:0 1 100px}
        .help-editor-toolbar-row-primary input[type=color]{width:30px;height:30px;flex:0 0 30px;padding:2px}
        .help-editor-toolbar-row-secondary .help-editor-choice-menu{position:fixed;z-index:2000}
        .help-editor-choice{position:relative;display:inline-flex;flex:0 1 140px;min-width:0}
        .help-editor-choice-trigger{display:inline-flex;align-items:center;gap:.3rem;min-width:0;width:100%;padding:.25rem .35rem;justify-content:space-between;font-size:.78rem}
        .help-editor-choice-trigger .help-editor-choice-current{display:inline-flex;align-items:center;gap:.3rem;min-width:0;overflow:hidden}
        .help-editor-choice-trigger .help-editor-choice-current span:last-child{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
        .help-editor-toolbar-row-secondary .help-editor-choice:first-of-type{flex-basis:125px}
        .help-editor-toolbar-row-secondary .help-editor-choice:nth-of-type(2){flex-basis:145px}
        .help-editor-color-picker{width:32px;height:32px;flex:0 0 32px;padding:2px}
        @media(max-width:767.98px){
            .help-editor-toolbar{gap:.3rem;padding:.35rem}
            .help-editor-toolbar-row{gap:.15rem}
            .help-editor-toolbar .btn{min-width:24px;padding:.2rem .28rem;font-size:.75rem}
            .help-editor-toolbar-row-primary select{width:78px!important;flex-basis:78px}
            .help-editor-toolbar-row-primary input[type=color]{width:27px;height:27px;flex-basis:27px}
            .help-editor-toolbar-row-secondary .help-editor-choice{flex:1 1 0}
            .help-editor-toolbar-row-secondary .help-editor-choice-trigger{font-size:.72rem;padding:.2rem .25rem}
            .help-editor-toolbar-row-secondary .help-editor-choice-trigger .bi-chevron-down{font-size:.65rem}
            .help-editor-toolbar-row-secondary .d-inline-flex .btn{font-size:0;min-width:27px;padding:.2rem .3rem}
            .help-editor-toolbar-row-secondary .d-inline-flex .btn i{font-size:.9rem;margin:0!important}
        }
        @media(max-width:430px){
            .help-editor-toolbar-row-primary select{width:65px!important;flex-basis:65px}
            .help-editor-toolbar-row-primary .btn[onclick="HelpEditor.insertHelpSteps()"]{font-size:0;min-width:25px}
            .help-editor-toolbar-row-primary .btn[onclick="HelpEditor.insertHelpSteps()"] i{font-size:.9rem;margin:0!important}
        }
        .help-editor-choice-menu{position:absolute;z-index:1060;top:calc(100% + .25rem);left:0;min-width:190px;max-height:280px;overflow:auto;padding:.3rem;background:var(--bs-body-bg);border:1px solid var(--bs-border-color);border-radius:.55rem;box-shadow:0 .5rem 1rem rgba(0,0,0,.14)}
        .help-editor-choice-item{display:flex;width:100%;align-items:center;gap:.55rem;padding:.42rem .55rem;border:0;border-radius:.35rem;background:transparent;color:var(--bs-body-color);text-align:left;font-size:.82rem}
        .help-editor-choice-item:hover,.help-editor-choice-item:focus{background:var(--bs-tertiary-bg);outline:none}
        .help-editor-choice-item i{width:1.2rem;text-align:center;font-size:1rem}
        .help-editor-color-swatch{display:inline-block;flex:0 0 1rem;width:1rem;height:1rem;border:1px solid rgba(0,0,0,.2);border-radius:.25rem}
        .help-editor-color-picker{align-self:center}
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
            function closeChoicePickers() {
                var menus = ["helpCardIconMenu", "helpCardBackgroundMenu"];
                var buttons = ["helpCardIconButton", "helpCardBackgroundButton"];
                for (var i = 0; i < menus.length; i++) {
                    var menu = document.getElementById(menus[i]);
                    var button = document.getElementById(buttons[i]);
                    if (menu) menu.classList.add("d-none");
                    if (button) button.setAttribute("aria-expanded", "false");
                }
            }

            function toggleChoicePicker(menuId, buttonId) {
                var menu = document.getElementById(menuId);
                var button = document.getElementById(buttonId);
                if (!menu || !button) return;
                var shouldOpen = menu.classList.contains("d-none");
                closeChoicePickers();
                if (shouldOpen) {
                    menu.classList.remove("d-none");
                    var rect = button.getBoundingClientRect();
                    menu.style.position = "fixed";
                    menu.style.top = Math.min(rect.bottom + 4, window.innerHeight - 300) + "px";
                    menu.style.left = Math.max(8, Math.min(rect.left, window.innerWidth - 210)) + "px";
                    button.setAttribute("aria-expanded", "true");
                }
            }

            function chooseCardIcon(value, label) {
                if (!/^bi-[a-z0-9-]+$/.test(value || ""))
                    return;
                var picker = document.getElementById("helpCardIcon");
                var preview = document.getElementById("helpCardIconPreview");
                var text = document.getElementById("helpCardIconLabel");
                if (picker) picker.value = value;
                if (preview) preview.className = "bi " + value;
                if (text) text.textContent = label || "Ikon";
                closeChoicePickers();
            }

            function setCardBackground(value, label) {
                if (!/^#[0-9a-f]{6}$/i.test(value || ""))
                    return;
                var picker = document.getElementById("helpCardBackground");
                var preset = document.getElementById("helpCardBackgroundPreset");
                var swatch = document.getElementById("helpCardBackgroundSwatch");
                var text = document.getElementById("helpCardBackgroundLabel");
                if (picker) picker.value = value;
                if (preset) preset.value = value;
                if (swatch) swatch.style.backgroundColor = value;
                if (text) text.textContent = label || "Custom RGB";
                closeChoicePickers();
            }

            function syncCardBackgroundPreset() {
                var picker = document.getElementById("helpCardBackground");
                var preset = document.getElementById("helpCardBackgroundPreset");
                if (!picker || !preset) return;
                preset.value = picker.value;
                var swatch = document.getElementById("helpCardBackgroundSwatch");
                var text = document.getElementById("helpCardBackgroundLabel");
                if (swatch) swatch.style.backgroundColor = picker.value;
                if (text) {
                    var names = {
                        "#eef5ff":"Biru lembut",
                        "#fff3cd":"Kuning lembut",
                        "#e7f5ec":"Hijau lembut",
                        "#fce8e8":"Merah muda",
                        "#f1ebff":"Ungu lembut",
                        "#fce7f3":"Pink lembut",
                        "#e6f7fb":"Cyan lembut",
                        "#fff0e0":"Oranye lembut",
                        "#f1f3f5":"Abu-abu",
                        "#f5f5dc":"Beige",
                        "#f0fff0":"Honeydew",
                        "#f0f8ff":"Alice blue",
                        "#e6e6fa":"Lavender",
                        "#ffffff":"Putih"
                    };
                    text.textContent = names[picker.value.toLowerCase()] || "Custom RGB";
                }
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
            function toggleImageOptions() {
                var type = document.getElementById("ddlImageFigureType");
                var options = document.getElementById("helpUiImageOptions");
                if (!type || !options) return;
                if (type.value === "help-ui-figure")
                    options.classList.remove("d-none");
                else
                    options.classList.add("d-none");
            }

            function removeMediaInsertionMarkers(node) {
                var isRoot = !node;
                node = node || editor();
                if (!node) return;

                var child = node.firstChild;
                while (child) {
                    var next = child.nextSibling;
                    if (child.nodeType === 8 && child.nodeValue === "HELP_MEDIA_INSERT") {
                        node.removeChild(child);
                    } else if (child.nodeType === 1) {
                        removeMediaInsertionMarkers(child);
                    }
                    child = next;
                }

                if (isRoot)
                    syncContent();
            }

            function openMediaDialog() {
                var modalElement = document.getElementById("helpMediaModal");
                if (!modalElement || !window.bootstrap || !window.bootstrap.Modal) {
                    window.alert("Dialog media tidak dapat dibuka. Muat ulang halaman dan coba lagi.");
                    return false;
                }

                // Remove a pending marker left by a previously cancelled dialog,
                // then capture the current editor position before focus moves to the modal.
                removeMediaInsertionMarkers();
                prepareMediaInsertion();
                window.bootstrap.Modal.getOrCreateInstance(modalElement).show();
                return false;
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

                var e = editor();
                var p = preview();
                var modalElement = document.getElementById("helpPreviewModal");

                if (!e || !p || !modalElement)
                    return false;

                // Refresh the preview every time the dialog opens.
                p.innerHTML = e.innerHTML;
                p.scrollTop = 0;

                if (!window.bootstrap || !window.bootstrap.Modal) {
                    window.alert("Preview tidak dapat dibuka. Muat ulang halaman dan coba lagi.");
                    return false;
                }

                window.bootstrap.Modal.getOrCreateInstance(modalElement).show();
                return false;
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

                syncCardBackgroundPreset();
                toggleImageOptions();

                var mediaModal = document.getElementById("helpMediaModal");
                if (mediaModal) {
                    mediaModal.addEventListener("hidden.bs.modal", function () {
                        // Closing without submitting cancels the pending insertion.
                        removeMediaInsertionMarkers();
                        savedRange = null;
                    });
                }

                document.addEventListener("click", function (event) {
                    var node = event.target;
                    while (node && node !== document) {
                        if (node.classList && node.classList.contains("help-editor-choice"))
                            return;
                        node = node.parentNode;
                    }
                    closeChoicePickers();
                });
            }
            return {
                syncContent:syncContent, command:command, heading:heading,
                insertLink:insertLink, insertTable:insertTable, insertHelpSteps:insertHelpSteps,
                insertCustomCallout:insertCustomCallout,
                toggleChoicePicker:toggleChoicePicker, chooseCardIcon:chooseCardIcon,
                setCardBackground:setCardBackground, syncCardBackgroundPreset:syncCardBackgroundPreset,
                prepareMediaInsertion:prepareMediaInsertion, openMediaDialog:openMediaDialog,
                removeMediaInsertionMarkers:removeMediaInsertionMarkers, toggleImageOptions:toggleImageOptions,
                togglePreview:togglePreview, init:init
            };
        })();
        document.addEventListener("DOMContentLoaded", HelpEditor.init);
    </script>
</asp:Content>
<asp:Content ID="Content2" ContentPlaceHolderID="ContentPlaceHolder1" runat="server">
<div class="help-editor-page container-fluid">
<%--    <div class="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-3">
        <div>
            <h1 class="h4 fw-bold mb-1">Help Center Editor</h1>
            <div class="small text-muted">Kelola artikel, gambar, video, dan riwayat revisi panduan.</div>
        </div>
        <a href="Help.aspx" class="btn btn-outline-secondary btn-sm"><i class="bi bi-arrow-left me-1"></i>Kembali ke Help Center</a>
    </div>--%>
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
                <div class="help-editor-toolbar-row help-editor-toolbar-row-primary">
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
                <button type="button" class="btn btn-sm btn-light border" title="Sisipkan gambar atau video" aria-label="Sisipkan gambar atau video" onclick="HelpEditor.openMediaDialog()"><i class="bi bi-images"></i></button>
                </div>
                <div class="help-editor-toolbar-row help-editor-toolbar-row-secondary">
                <input type="hidden" id="helpCardIcon" value="bi-lightbulb-fill" />
                <div class="help-editor-choice">
                    <button type="button" id="helpCardIconButton" class="btn btn-sm btn-light border help-editor-choice-trigger" title="Pilih ikon card" aria-label="Pilih ikon card" aria-haspopup="true" aria-expanded="false" onclick="HelpEditor.toggleChoicePicker('helpCardIconMenu','helpCardIconButton')">
                        <span class="help-editor-choice-current"><i id="helpCardIconPreview" class="bi bi-lightbulb-fill"></i><span id="helpCardIconLabel">Lampu</span></span><i class="bi bi-chevron-down small"></i>
                    </button>
                    <div id="helpCardIconMenu" class="help-editor-choice-menu d-none" role="menu" aria-label="Pilihan ikon card">
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.chooseCardIcon('bi-lightbulb-fill','Lampu')"><i class="bi bi-lightbulb-fill"></i><span>Lampu</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.chooseCardIcon('bi-question-circle-fill','Pertanyaan')"><i class="bi bi-question-circle-fill"></i><span>Pertanyaan</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.chooseCardIcon('bi-info-circle-fill','Informasi')"><i class="bi bi-info-circle-fill"></i><span>Informasi</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.chooseCardIcon('bi-exclamation-triangle-fill','Peringatan')"><i class="bi bi-exclamation-triangle-fill"></i><span>Peringatan</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.chooseCardIcon('bi-check-circle-fill','Selesai / Tips')"><i class="bi bi-check-circle-fill"></i><span>Selesai / Tips</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.chooseCardIcon('bi-shield-check','Keamanan')"><i class="bi bi-shield-check"></i><span>Keamanan</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.chooseCardIcon('bi-clipboard-check-fill','Checklist')"><i class="bi bi-clipboard-check-fill"></i><span>Checklist</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.chooseCardIcon('bi-chat-square-text-fill','Catatan')"><i class="bi bi-chat-square-text-fill"></i><span>Catatan</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.chooseCardIcon('bi-star-fill','Penting')"><i class="bi bi-star-fill"></i><span>Penting</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.chooseCardIcon('bi-gear-fill','Pengaturan')"><i class="bi bi-gear-fill"></i><span>Pengaturan</span></button>
                    </div>
                </div>
                <input type="hidden" id="helpCardBackgroundPreset" value="#eef5ff" />
                <div class="help-editor-choice">
                    <button type="button" id="helpCardBackgroundButton" class="btn btn-sm btn-light border help-editor-choice-trigger" title="Pilih warna background card" aria-label="Pilih warna background card" aria-haspopup="true" aria-expanded="false" onclick="HelpEditor.toggleChoicePicker('helpCardBackgroundMenu','helpCardBackgroundButton')">
                        <span class="help-editor-choice-current"><span id="helpCardBackgroundSwatch" class="help-editor-color-swatch" style="background-color:#eef5ff"></span><span id="helpCardBackgroundLabel">Biru lembut</span></span><i class="bi bi-chevron-down small"></i>
                    </button>
                    <div id="helpCardBackgroundMenu" class="help-editor-choice-menu d-none" role="menu" aria-label="Pilihan warna background card">
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.setCardBackground('#eef5ff','Biru lembut')"><span class="help-editor-color-swatch" style="background-color:#eef5ff"></span><span>Biru lembut</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.setCardBackground('#fff3cd','Kuning lembut')"><span class="help-editor-color-swatch" style="background-color:#fff3cd"></span><span>Kuning lembut</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.setCardBackground('#e7f5ec','Hijau lembut')"><span class="help-editor-color-swatch" style="background-color:#e7f5ec"></span><span>Hijau lembut</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.setCardBackground('#fce8e8','Merah muda')"><span class="help-editor-color-swatch" style="background-color:#fce8e8"></span><span>Merah muda</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.setCardBackground('#f1ebff','Ungu lembut')"><span class="help-editor-color-swatch" style="background-color:#f1ebff"></span><span>Ungu lembut</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.setCardBackground('#fce7f3','Pink lembut')"><span class="help-editor-color-swatch" style="background-color:#fce7f3"></span><span>Pink lembut</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.setCardBackground('#e6f7fb','Cyan lembut')"><span class="help-editor-color-swatch" style="background-color:#e6f7fb"></span><span>Cyan lembut</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.setCardBackground('#fff0e0','Oranye lembut')"><span class="help-editor-color-swatch" style="background-color:#fff0e0"></span><span>Oranye lembut</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.setCardBackground('#f1f3f5','Abu-abu')"><span class="help-editor-color-swatch" style="background-color:#f1f3f5"></span><span>Abu-abu</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.setCardBackground('#f5f5dc','Beige')"><span class="help-editor-color-swatch" style="background-color:#f5f5dc"></span><span>Beige</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.setCardBackground('#f0fff0','Honeydew')"><span class="help-editor-color-swatch" style="background-color:#f0fff0"></span><span>Honeydew</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.setCardBackground('#f0f8ff','Alice blue')"><span class="help-editor-color-swatch" style="background-color:#f0f8ff"></span><span>Alice blue</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.setCardBackground('#e6e6fa','Lavender')"><span class="help-editor-color-swatch" style="background-color:#e6e6fa"></span><span>Lavender</span></button>
                        <button type="button" class="help-editor-choice-item" role="menuitem" onclick="HelpEditor.setCardBackground('#ffffff','Putih')"><span class="help-editor-color-swatch" style="background-color:#ffffff"></span><span>Putih</span></button>
                    </div>
                </div>
                <input type="color" id="helpCardBackground" class="form-control form-control-color help-editor-color-picker" value="#eef5ff" title="Warna custom RGB" aria-label="Warna custom RGB" oninput="HelpEditor.syncCardBackgroundPreset()" />
                <span class="d-inline-flex align-items-center gap-1">
                    <button type="button" class="btn btn-sm btn-light border" title="Sisipkan card dengan ikon dan warna terpilih" onclick="HelpEditor.insertCustomCallout()"><i class="bi bi-card-text me-1"></i></button>
                </span>
                </div>
                <div class="help-editor-toolbar-row help-editor-toolbar-row-actions">
                    <button type="button" id="btnHelpPreview" class="btn btn-sm btn-outline-primary" onclick="HelpEditor.togglePreview()"><i class="bi bi-eye me-1"></i>Preview</button>
                    <asp:Button ID="btnSaveDraft" runat="server" Text="Save Draft" CssClass="btn btn-sm btn-outline-primary" OnClick="btnSaveDraft_Click" OnClientClick="return HelpEditor.syncContent();" />
                    <asp:Button ID="btnPublish" runat="server" Text="Publish" CssClass="btn btn-sm btn-primary" OnClick="btnPublish_Click" OnClientClick="return HelpEditor.syncContent();" />
                </div>
            </div>
            <div id="helpEditorCanvas" class="help-editor-canvas" contenteditable="true" spellcheck="true"></div>

            <div class="modal fade" id="helpMediaModal" tabindex="-1" aria-labelledby="helpMediaModalTitle" aria-hidden="true">
                <div class="modal-dialog modal-lg modal-dialog-centered modal-dialog-scrollable">
                    <div class="modal-content">
                        <div class="modal-header">
                            <h5 class="modal-title fs-6 fw-bold" id="helpMediaModalTitle"><i class="bi bi-images me-2 text-primary"></i>Tambahkan Gambar atau Video</h5>
                            <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Tutup"></button>
                        </div>
                        <div class="modal-body">
                            <div class="mb-3">
                                <label class="form-label small fw-semibold">Upload gambar / video</label>
                                <asp:FileUpload ID="fuMedia" runat="server" CssClass="form-control form-control-sm" />
                            </div>
                            <div class="row g-2 mb-3">
                                <div class="col-12 col-md-4">
                                    <label class="form-label small fw-semibold">Format gambar</label>
                                    <asp:DropDownList ID="ddlImageFigureType" runat="server" ClientIDMode="Static" CssClass="form-select form-select-sm" onchange="HelpEditor.toggleImageOptions();">
                                        <asp:ListItem Value="help-figure" Selected="True">Gambar biasa</asp:ListItem>
                                        <asp:ListItem Value="help-ui-figure">Screenshot UI INSPEC</asp:ListItem>
                                    </asp:DropDownList>
                                </div>
                                <div class="col-12 col-md-8">
                                    <div id="helpUiImageOptions" class="row g-2 d-none">
                                        <div class="col-12 col-md-7">
                                            <label class="form-label small">Judul screenshot UI</label>
                                            <asp:TextBox ID="txtImageTitle" runat="server" CssClass="form-control form-control-sm" MaxLength="180" />
                                        </div>
                                        <div class="col-12 col-md-5">
                                            <label class="form-label small">Tampilan</label>
                                            <asp:DropDownList ID="ddlImageDevice" runat="server" CssClass="form-select form-select-sm">
                                                <asp:ListItem Value="mobile" Selected="True">HP</asp:ListItem>
                                                <asp:ListItem Value="desktop">Desktop</asp:ListItem>
                                            </asp:DropDownList>
                                        </div>
                                    </div>
                                </div>
                                <div class="col-12 col-md-6">
                                    <label class="form-label small">Alt text / deskripsi gambar</label>
                                    <asp:TextBox ID="txtImageAlt" runat="server" CssClass="form-control form-control-sm" MaxLength="500" placeholder="Deskripsikan isi gambar..." />
                                </div>
                                <div class="col-12 col-md-6">
                                    <label class="form-label small">Caption / keterangan gambar</label>
                                    <asp:TextBox ID="txtImageCaption" runat="server" CssClass="form-control form-control-sm" MaxLength="500" placeholder="Keterangan gambar (opsional)" />
                                </div>
                            </div>
                            <hr class="my-3" />
                            <div>
                                <label class="form-label small fw-semibold">Atau masukkan URL video YouTube / MP4</label>
                                <div class="input-group">
                                    <asp:TextBox ID="txtVideoUrl" runat="server" CssClass="form-control form-control-sm" placeholder="https://..." />
                                    <asp:Button ID="btnInsertVideo" runat="server" Text="Sisipkan Video" CssClass="btn btn-outline-secondary btn-sm" OnClick="btnInsertVideo_Click" />
                                </div>
                            </div>
                            <div class="form-text mt-3">Media akan disisipkan pada posisi kursor terakhir di artikel. File yang sama hanya disimpan satu kali dan dapat digunakan kembali.</div>
                        </div>
                        <div class="modal-footer">
                            <button type="button" class="btn btn-outline-secondary btn-sm" data-bs-dismiss="modal">Batal</button>
                            <asp:Button ID="btnUploadMedia" runat="server" Text="Upload & Sisipkan" CssClass="btn btn-primary btn-sm" OnClick="btnUploadMedia_Click" />
                        </div>
                    </div>
                </div>
            </div>
            <div class="modal fade" id="helpPreviewModal" tabindex="-1" aria-labelledby="helpPreviewModalTitle" aria-hidden="true">
                <div class="modal-dialog modal-xl modal-dialog-centered modal-dialog-scrollable">
                    <div class="modal-content">
                        <div class="modal-header">
                            <h5 class="modal-title fs-6 fw-bold" id="helpPreviewModalTitle"><i class="bi bi-eye me-2 text-primary"></i>Preview Artikel</h5>
                            <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Tutup"></button>
                        </div>
                        <div class="modal-body help-editor-preview-modal">
                            <div id="helpEditorPreview" class="help-editor-preview"></div>
                        </div>
                        <div class="modal-footer">
                            <button type="button" class="btn btn-outline-secondary btn-sm" data-bs-dismiss="modal">Tutup Preview</button>
                        </div>
                    </div>
                </div>
            </div>
            <div class="row g-2 mt-3">
                <div class="col-12">
                    <label class="form-label small">Catatan perubahan</label>
                    <asp:TextBox ID="txtChangeRemark" runat="server" CssClass="form-control form-control-sm" MaxLength="500" placeholder="Contoh: Menambahkan langkah pemeriksaan..." />
                </div>
            </div>
        </section>
    </div>
</div>
</asp:Content>