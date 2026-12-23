<%@ Page Title="INSPEC Help Center" Language="C#" MasterPageFile="~/MasterPages/Site1.Master" AutoEventWireup="true" CodeBehind="Help.aspx.cs" Inherits="INSPEC.Secure.Help" %>
<%@ MasterType VirtualPath="~/MasterPages/Site1.Master" %>
<asp:Content ID="Content1" ContentPlaceHolderID="head" runat="server">
    <link rel="stylesheet" type="text/css" href="../CSSCus/help.css" />
</asp:Content>
<asp:Content ID="Content2" ContentPlaceHolderID="ContentPlaceHolder1" runat="server">
<main class="help-page">
    <section class="help-hero">
        <div class="help-hero-copy">
            <div class="help-eyebrow"><i class="bi bi-life-preserver me-2"></i>USER GUIDE</div>
            <h1>INSPEC Help Center</h1>
            <p>Panduan penggunaan INSPEC untuk inspeksi lapangan, approval, pemantauan jadwal, dan modul operasional lainnya.</p>
            <div class="help-search-wrap">
                <i class="bi bi-search" aria-hidden="true"></i>
                <input id="helpSearch" type="search" class="form-control" placeholder="Cari dalam panduan yang sedang dibuka..." autocomplete="off" aria-label="Cari artikel Help" />
                <button type="button" id="btnHelpClear" class="btn btn-sm btn-light" aria-label="Hapus pencarian">Clear</button>
            </div>
            <div id="helpSearchSummary" class="help-search-summary" aria-live="polite">Pilih panduan di sebelah kanan untuk mulai membaca.</div>
        </div>
        <div class="help-hero-actions">
            <asp:HyperLink ID="lnkHelpEditor" runat="server" NavigateUrl="HelpEditor.aspx" CssClass="btn btn-outline-light me-2" Visible="false"><i class="bi bi-pencil-square me-2"></i>Kelola Panduan</asp:HyperLink>
            <button type="button" id="btnHelpPrint" class="btn btn-light"><i class="bi bi-printer me-2"></i>Print / Save PDF</button>
        </div>
    </section>

    <div id="helpCategoryFilters" class="help-category-bar" role="group" aria-label="Filter kategori panduan">
        <button type="button" class="help-category active" data-help-category="all">Semua</button>
        <button type="button" class="help-category" data-help-category="basics">Dasar</button>
        <button type="button" class="help-category" data-help-category="staff">Staff</button>
        <button type="button" class="help-category" data-help-category="spv">SPV</button>
        <button type="button" class="help-category" data-help-category="chief">Chief</button>
        <button type="button" class="help-category" data-help-category="schedule">Jadwal</button>
        <button type="button" class="help-category" data-help-category="offline">Offline & Sync</button>
        
        <button type="button" class="help-category" data-help-category="modules">Modul Lain</button>
    </div>

    <div class="help-layout">
        <aside class="help-toc">
            <div class="help-toc-title">DAFTAR PANDUAN</div>
            <asp:Repeater ID="rptHelpDocuments" runat="server">
                <ItemTemplate>
                    <a href="#help-document" data-help-file='<%#: Eval("DocumentKey") %>' data-help-category='<%#: Eval("Category") %>'><span><%#: Eval("DisplayNo") %></span> <%#: Eval("Title") %></a>
                </ItemTemplate>
            </asp:Repeater>
            <div class="help-toc-note"><i class="bi bi-info-circle me-1"></i>Menu panduan menampilkan artikel yang sudah diterbitkan.</div>
        </aside>

        <div class="help-articles" id="helpArticles">
            <div id="helpArticleContent" aria-live="polite"><div class="help-loading"><span class="spinner-border spinner-border-sm me-2" role="status" aria-hidden="true"></span>Memuat panduan...</div></div>
            <div id="helpNoResults" class="help-empty d-none">
                <i class="bi bi-search"></i>
                <h3>Panduan tidak ditemukan</h3>
                <p>Coba kata kunci lain atau pilih kategori Semua.</p>
            </div>
            <div class="help-endnote"><i class="bi bi-journal-check me-1"></i>Panduan ini menjelaskan alur umum. Hak akses, field, dan tindakan yang tersedia tetap mengikuti konfigurasi Company / Location dan akun yang digunakan.</div>
        </div>
    </div>
</main>
<div id="helpScrollTools" aria-label="Kontrol gulir panduan">
    <button type="button" id="helpScrollUp" class="btn" title="Ke bagian atas" aria-label="Ke bagian atas" aria-disabled="true">
        <i class="bi bi-chevron-up" aria-hidden="true"></i>
    </button>
    <button type="button" id="helpScrollDown" class="btn" title="Ke bagian bawah" aria-label="Ke bagian bawah" aria-disabled="true">
        <i class="bi bi-chevron-down" aria-hidden="true"></i>
    </button>
</div>
<script type="text/javascript" src="../JSCus/help.js"></script>
</asp:Content>
