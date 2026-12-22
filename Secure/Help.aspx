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
                <input id="helpSearch" type="search" class="form-control" placeholder="Cari dalam panduan yang sedang dibuka..." autocomplete="off" aria-label="Cari artikel Help" />
                <button type="button" id="btnHelpClear" class="btn btn-sm btn-light" aria-label="Hapus pencarian">Clear</button>
            </div>
            <div id="helpSearchSummary" class="help-search-summary" aria-live="polite">Pilih panduan di sebelah kanan untuk mulai membaca.</div>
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
            <a href="#help-basics" data-help-file="01-Getting-Started.html" data-help-category="basics"><span>01</span> Mulai menggunakan INSPEC</a>
            <a href="#help-staff" data-help-file="02-Inspection-Entry-Staff.html" data-help-category="staff"><span>02</span> Staff – Inspection Entry</a>
            <a href="#help-checklist" data-help-file="03-Checklist-Photos-Summary.html" data-help-category="staff"><span>03</span> Checklist, foto & summary</a>
            <a href="#help-offline" data-help-file="04-Offline-and-Sync.html" data-help-category="offline"><span>04</span> Draft, offline & Sync</a>
            <a href="#help-spv" data-help-file="05-SPV-Inspection-Approval.html" data-help-category="spv"><span>05</span> SPV – Inspection Approval</a>
            <a href="#help-chief" data-help-file="06-Chief-Batch-Approval.html" data-help-category="chief"><span>06</span> Chief – Batch Approval</a>
            <a href="#help-schedule" data-help-file="07-Outstanding-Inspection.html" data-help-category="schedule"><span>07</span> Outstanding Inspection</a>
            <a href="#help-workorder" data-help-file="08-Work-Orders.html" data-help-category="modules"><span>08</span> Work Orders</a>
            <a href="#help-dailylog" data-help-file="09-Daily-Log.html" data-help-category="modules"><span>09</span> Daily Log</a>
            <a href="#help-meter" data-help-file="10-Meter-Reading.html" data-help-category="modules"><span>10</span> Meter Reading</a>
            <a href="#help-motor" data-help-file="11-Motor-Inspection.html" data-help-category="staff"><span>11</span> Staff – Inspection Motor</a>
            <a href="#help-lighting-parking" data-help-file="13-Lighting-and-Parking-Inspection.html" data-help-category="modules"><span>13</span> Lighting & Parking Inspection</a>
            <a href="#help-profile" data-help-file="12-Profile-and-Settings.html" data-help-category="basics"><span>12</span> Profile & Settings</a>
            <a href="#help-faq" data-help-file="14-FAQ-Troubleshooting.html" data-help-category="basics"><span>14</span> FAQ & Troubleshooting</a>
            <div class="help-toc-note"><i class="bi bi-info-circle me-1"></i>Menu yang terlihat bergantung pada hak akses akun, Section, dan modul yang diaktifkan.</div>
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
