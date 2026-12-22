<%@ Page Title="INSPEC Help Center" Language="C#" MasterPageFile="~/MasterPages/Site1.Master" AutoEventWireup="true" CodeBehind="Help.aspx.cs" Inherits="INSPEC.Secure.Help" %>
<asp:Content ID="HelpHead" ContentPlaceHolderID="head" runat="server">
    <link rel="stylesheet" type="text/css" href="../CSSCus/help.css" />
</asp:Content>
<asp:Content ID="HelpBody" ContentPlaceHolderID="ContentPlaceHolder1" runat="server">
<main class="help-page">
    <section class="help-hero">
        <div class="help-hero-copy">
            <div class="help-eyebrow"><i class="bi bi-life-preserver me-2"></i>USER GUIDE</div>
            <h1>INSPEC Help Center</h1>
            <p>Panduan penggunaan INSPEC untuk inspeksi lapangan, approval, pemantauan jadwal, dan modul operasional lainnya.</p>
            <div class="help-search-wrap">
                <i class="bi bi-search" aria-hidden="true"></i>
                <input id="helpSearch" type="search" class="form-control" placeholder="Cari panduan, menu, atau masalah..." autocomplete="off" aria-label="Cari artikel Help" />
                <button type="button" id="btnHelpClear" class="btn btn-sm btn-light" aria-label="Hapus pencarian">Clear</button>
            </div>
            <div id="helpSearchSummary" class="help-search-summary" aria-live="polite">Menampilkan semua panduan.</div>
        </div>
        <div class="help-hero-actions">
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
            <a href="#help-basics"><span>01</span> Mulai menggunakan INSPEC</a>
            <a href="#help-staff"><span>02</span> Staff – Inspection Entry</a>
            <a href="#help-checklist"><span>03</span> Checklist, foto & summary</a>
            <a href="#help-offline"><span>04</span> Draft, offline & Sync</a>
            <a href="#help-spv"><span>05</span> SPV – Inspection Approval</a>
            <a href="#help-chief"><span>06</span> Chief – Batch Approval</a>
            <a href="#help-schedule"><span>07</span> Outstanding Inspection</a>
            <a href="#help-workorder"><span>08</span> Work Orders</a>
            <a href="#help-dailylog"><span>09</span> Daily Log</a>
            <a href="#help-meter"><span>10</span> Meter Reading</a>
            <a href="#help-special"><span>11</span> Lighting & Parking</a>
            <a href="#help-profile"><span>12</span> Profile & Settings</a>
            <a href="#help-faq"><span>13</span> FAQ & Troubleshooting</a>
            <a href="#help-motor"><span>14</span> Staff – Inspection Motor</a>
            <div class="help-toc-note"><i class="bi bi-info-circle me-1"></i>Menu yang terlihat bergantung pada hak akses akun, Section, dan modul yang diaktifkan.</div>
        </aside>

        <div class="help-articles" id="helpArticles">
            <asp:Literal ID="litHelpDocuments" runat="server" />
            <div id="helpNoResults" class="help-empty d-none">
                <i class="bi bi-search"></i>
                <h3>Panduan tidak ditemukan</h3>
                <p>Coba kata kunci lain atau pilih kategori Semua.</p>
            </div>
            <div class="help-endnote"><i class="bi bi-journal-check me-1"></i>Panduan ini menjelaskan alur umum. Hak akses, field, dan tindakan yang tersedia tetap mengikuti konfigurasi Company / Location dan akun yang digunakan.</div>
        </div>
    </div>
</main>
<script type="text/javascript" src="../JSCus/help.js"></script>
</asp:Content>
