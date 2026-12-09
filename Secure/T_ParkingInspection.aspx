<%@ Page Language="C#" MasterPageFile="~/MasterPages/Site1.Master" AutoEventWireup="true" CodeBehind="T_ParkingInspection.aspx.cs" Inherits="INSPEC.Secure.T_ParkingInspection" %>
<%@ MasterType VirtualPath="~/MasterPages/Site1.Master" %>
<asp:Content ID="headParking" ContentPlaceHolderID="head" runat="server">
<style>
.pi{font:13px Arial,sans-serif;color:#243b50;background:#f5f7fa;padding:14px}.pi *{box-sizing:border-box}.pi-card{background:#fff;border:1px solid #dbe3eb;border-radius:8px;padding:15px;margin-bottom:12px}.pi h2{font-size:20px;margin:0}.pi .muted{color:#687d90}.pi button,.pi input,.pi select,.pi textarea{font:inherit;padding:8px;border:1px solid #cad6e1;border-radius:5px}.pi button{cursor:pointer;background:#fff}.pi button.primary{background:#137e9e;color:white;border-color:#137e9e}.pi button:disabled{opacity:.5;cursor:not-allowed}.pi .toolbar{display:flex;flex-wrap:wrap;gap:10px;align-items:end}.pi label{display:block;font-size:12px;font-weight:bold;margin:6px 0}.pi .layout{display:grid;grid-template-columns:minmax(0,1.3fr) minmax(320px,1fr);gap:12px}.pi .map{height:460px;overflow:auto;background:#edf2f6;border:1px solid #dce4ec;display:flex;align-items:center;justify-content:center}.pi svg{width:100%;max-height:100%;touch-action:none;user-select:none}.pi .map{overflow:hidden;touch-action:none;user-select:none;cursor:grab}.pi .map.pi-dragging{cursor:grabbing}.pi .slot{cursor:pointer;stroke-width:2}.pi .slot:hover{stroke:#0b5c9d;stroke-width:4}.pi .field{margin-bottom:10px}.pi .field input,.pi .field select,.pi .field textarea{width:100%}.pi .list{max-height:520px;overflow:auto;border:1px solid #e3eaf0}.pi .item{display:flex;justify-content:space-between;padding:8px 10px;border-bottom:1px solid #e9edf1;cursor:pointer}.pi .item.active{background:#e5f4fa}.pi .stats{display:flex;gap:16px;flex-wrap:wrap}.pi .stats strong{font-size:18px}.pi .pill{background:#eaf0f5;border-radius:10px;padding:4px 8px}.pi .hidden{display:none}@media(max-width:900px){.pi .layout{grid-template-columns:1fr}.pi .map{height:340px}.pi{padding:6px}}

.pi-dialog-backdrop{position:fixed;inset:0;z-index:2147483000;background:rgba(15,23,42,.62);display:none;align-items:center;justify-content:center;padding:14px}
.pi-dialog-backdrop.pi-open{display:flex}
.pi-dialog{width:100%;max-width:470px;max-height:calc(100vh - 28px);overflow:auto;background:#fff;border-radius:12px;padding:20px;box-shadow:0 20px 60px rgba(0,0,0,.25)}
.pi-dialog h3{margin:0 0 5px;font-size:19px}.pi-dialog .pi-actions{display:flex;justify-content:flex-end;gap:8px;margin-top:14px}
.pi-dialog .pi-actions button{min-height:42px}.pi .map svg .slot:focus{outline:none;stroke:#2563eb;stroke-width:5}
@media(max-width:600px){.pi-dialog-backdrop{align-items:flex-end;padding:0}.pi-dialog{max-width:none;max-height:90vh;border-radius:16px 16px 0 0;padding-bottom:calc(18px + env(safe-area-inset-bottom))}}
.pi #piPlate,.pi #piJenis{text-transform:uppercase}
.pi .map svg{transform-origin:center center}
.pi .map,.pi .map svg{touch-action:none;-webkit-user-select:none;user-select:none}
.pi-approval-grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:10px;margin:12px 0}
.pi-approval-step{border:1px solid #dbe3eb;border-radius:7px;padding:12px;min-width:0;background:#f8fafc}
.pi-approval-step.done{background:#f3fbf5;border-color:#a9d9ba}
.pi-approval-step strong{display:block;margin-bottom:6px}
.pi-approval-step .muted{overflow-wrap:anywhere}
#parkingInspection .pi-approval-audit{margin-top:8px;font-size:12px;line-height:1.5;overflow-wrap:anywhere}
#parkingInspection .pi-approval-audit .pi-audit-actor{font-weight:bold;color:#243b50}
#parkingInspection .pi-approval-audit .pi-audit-date{display:block;color:#53687b}
#parkingInspection .pi-approval-summary{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:10px;margin:10px 0 14px}
@media(max-width:700px){#parkingInspection .pi-approval-summary{grid-template-columns:1fr}}
.pi-approval-actions{display:flex;align-items:center;flex-wrap:wrap;gap:10px}
.pi-approval-actions .muted{flex:1}
@media(max-width:700px){.pi-approval-grid{grid-template-columns:1fr}}
/* PARKING-LOC-01: scoped locator, no Site1.Master changes */
#parkingInspection .pi-search-item{gap:8px;align-items:center;cursor:default}
#parkingInspection .pi-search-info{min-width:0;flex:1;cursor:pointer}
#parkingInspection .pi-search-info small{display:block;color:#687d90;margin-top:3px}
#parkingInspection .pi-locate-btn{flex-shrink:0;background:#eaf6fb;border-color:#91c8db;color:#075d79;font-weight:bold;white-space:nowrap}
#parkingInspection .pi-locate-btn:hover{background:#d4edf6}
#parkingInspection .pi-search-actions{display:flex;align-items:end;gap:8px;flex-wrap:wrap}
#parkingInspection .pi-search-actions > div{min-width:220px;flex:1}
#parkingInspection #piLocateSearch{min-height:35px;background:#eaf6fb;color:#075d79;border-color:#91c8db;font-weight:bold}
#parkingInspection #piDownloadExcel{min-height:38px;display:inline-flex;align-items:center;justify-content:center;gap:7px;background:#15803d;border-color:#166534;color:#fff;font-weight:bold;white-space:nowrap}
#parkingInspection #piDownloadExcel:hover:not(:disabled){background:#166534}
#parkingInspection #piDownloadExcel:focus-visible{outline:2px solid #14532d;outline-offset:2px}
#parkingInspection #piDownloadExcel .bi{font-size:17px}
#parkingInspection .pi-map-summary{font-size:12px;color:#53687b;display:inline-block;margin:8px 0}
#parkingInspection .pi-search-count{color:#53687b;font-size:11px;margin-top:3px;min-height:14px}
#parkingInspection .pi-search-choice{max-width:230px;min-height:35px}
@media(max-width:900px){#parkingInspection .pi-slot-panel{display:none}#parkingInspection .pi-search-actions{flex:1 1 100%}#parkingInspection .pi-search-actions input{width:100%}#parkingInspection .pi-search-choice{max-width:100%;width:100%}}
@media(max-width:900px){#parkingInspection .pi-search-actions{width:100%}#parkingInspection .pi-search-actions > div{min-width:0}}
#parkingInspection .pi-locator-shape{stroke:#ef8b00!important;stroke-width:5!important;stroke-opacity:1!important;vector-effect:non-scaling-stroke;animation:pi-locator-flash .7s ease-in-out 6}
#parkingInspection .pi-locator-ring{fill:rgba(255,193,7,.14);stroke:#f59e0b;stroke-width:3;stroke-dasharray:6 4;pointer-events:none;vector-effect:non-scaling-stroke;animation:pi-locator-pulse 1s ease-in-out 5;transform-box:fill-box;transform-origin:center}
#parkingInspection .pi-locator-dot{fill:#f59e0b;stroke:white;stroke-width:2;pointer-events:none;vector-effect:non-scaling-stroke}
@keyframes pi-locator-flash{0%,100%{stroke-opacity:1}50%{stroke-opacity:.16}}
@keyframes pi-locator-pulse{0%,100%{opacity:1;transform:scale(1)}50%{opacity:.5;transform:scale(1.25)}}
@media(prefers-reduced-motion:reduce){#parkingInspection .pi-locator-shape,#parkingInspection .pi-locator-ring{animation:none}}
#parkingInspection .pi-workflow-field{display:flex;flex-direction:column;align-items:flex-start;justify-content:flex-end;min-height:48px;white-space:nowrap}
#parkingInspection .pi-workflow-field .pill{display:inline-block;min-height:26px;line-height:18px}

/* PARKING-UI-05B: search takes a complete, comfortable row on narrow screens. */
@media (max-width:900px){
 #parkingInspection .pi-search-actions{
   flex:0 0 100%;width:100%;min-width:0;
   display:grid;grid-template-columns:minmax(0,1fr);
   gap:9px;align-items:stretch;
 }
 #parkingInspection .pi-search-actions > div:first-child{min-width:0;width:100%;}
 #parkingInspection .pi-search-actions label{margin:0 0 6px;white-space:normal;}
 #parkingInspection #piSearch{display:block;width:100%;min-width:0;min-height:44px;font-size:16px;}
 #parkingInspection #piLocateSearch{width:100%;min-height:44px;white-space:normal;}
 #parkingInspection #piSearchChoice{max-width:none;width:100%;min-height:44px;}
 #parkingInspection .pi-search-count{margin:0;min-height:0;grid-column:1;}
 #parkingInspection .pi-search-count:empty{display:none;}
}
@media (max-width:480px){
 #parkingInspection .pi-card{padding:12px;}
 #parkingInspection .toolbar{column-gap:8px;}
}


/* PARKING-UI-05D: full-width top controls on mobile, desktop ordering unchanged. */
@media (max-width:767px){
 #parkingInspection .pi-top-toolbar{display:flex;flex-direction:column;align-items:stretch;gap:10px;}
 #parkingInspection .pi-top-toolbar > .pi-date-field,
 #parkingInspection .pi-top-toolbar > #piLoad,
 #parkingInspection .pi-top-toolbar > .pi-workflow-field,
   #parkingInspection .pi-top-toolbar > .pi-floor-field,
  #parkingInspection .pi-top-toolbar > .pi-shift-field,
 #parkingInspection .pi-top-toolbar > .pi-search-actions{flex:0 0 auto;width:100%;min-width:0;max-width:none;}
 #parkingInspection .pi-date-field input,
   #parkingInspection .pi-floor-field select,
  #parkingInspection .pi-shift-field select{display:block;width:100%;min-width:0;min-height:44px;font-size:16px;}
 #parkingInspection .pi-top-toolbar > #piLoad{min-height:44px;}
 #parkingInspection .pi-workflow-field{min-height:0;align-items:flex-start;white-space:normal;}
 #parkingInspection .pi-top-toolbar label{margin:0 0 6px;line-height:1.4;white-space:normal;}
 #parkingInspection .pi-workflow-field .pill{min-height:28px;}
}

/* R2D-04B6: dua baris stabil; pencarian + tombol + hasil pada baris kedua. */
#parkingInspection .pi-top-toolbar > * { box-sizing:border-box; min-width:0; }
#parkingInspection .pi-top-toolbar label { display:block; margin:0 0 7px; line-height:17px; }
#parkingInspection .pi-top-toolbar .pi-workflow-field {
 min-height:0; white-space:normal; justify-content:flex-end;
}
#parkingInspection .pi-top-toolbar .pi-workflow-field .pill {
 display:flex; align-items:center; width:100%; min-height:38px;
 padding:8px 10px; line-height:1.3; overflow-wrap:anywhere;
}
#parkingInspection .pi-top-toolbar #piLoad,
#parkingInspection .pi-top-toolbar #piLocateSearch { white-space:nowrap; }
@media (min-width:768px) {
 #parkingInspection .pi-top-toolbar {
  display:grid; width:100%; align-items:end;
  grid-template-columns:minmax(140px,1fr) minmax(105px,.72fr) 126px
                        minmax(210px,1.45fr) minmax(175px,1.12fr);
  column-gap:12px; row-gap:14px;
 }
 #parkingInspection .pi-top-toolbar .pi-search-actions {
  grid-column:1 / -1;
  display:grid; width:100%; min-width:0; max-width:none;
  grid-template-columns:minmax(220px,440px) 112px minmax(0,max-content) minmax(120px,1fr);
  column-gap:10px; row-gap:7px; align-items:end;
 }
 #parkingInspection .pi-top-toolbar .pi-search-actions > div:first-child {
  grid-column:1; grid-row:1; width:100%; min-width:0; flex:none;
 }
 #parkingInspection .pi-top-toolbar #piLocateSearch {
  grid-column:2; grid-row:1; width:112px; height:38px; min-height:38px;
 }
 #parkingInspection .pi-top-toolbar #piDownloadExcel {
  grid-column:3; grid-row:1; height:38px;
 }
 #parkingInspection .pi-top-toolbar #piSearchCount {
  grid-column:4; grid-row:1; align-self:end; min-height:38px;
  display:flex; align-items:center; margin:0; width:auto;
 }
 #parkingInspection .pi-top-toolbar #piSearchCount:empty { display:none; }
 #parkingInspection .pi-top-toolbar #piSearchChoice:not(.hidden) {
  grid-column:1 / 4; grid-row:2; width:100%; max-width:730px;
 }
 #parkingInspection .pi-top-toolbar #piSearchChoice.hidden { display:none; }
 #parkingInspection .pi-top-toolbar .pi-date-field input,
 #parkingInspection .pi-top-toolbar .pi-shift-field select,
 #parkingInspection .pi-top-toolbar .pi-floor-field select,
 #parkingInspection .pi-top-toolbar #piSearch {
  display:block; width:100%; min-width:0; height:38px;
 }
 #parkingInspection .pi-top-toolbar #piLoad { height:38px; min-height:38px; }
}
@media (max-width:767px) {
 #parkingInspection .pi-top-toolbar {
  display:flex; flex-direction:column; align-items:stretch; gap:10px;
 }
 #parkingInspection .pi-top-toolbar > * { width:100%; min-width:0; max-width:100%; }
 #parkingInspection .pi-top-toolbar .pi-search-actions {
  display:grid; grid-template-columns:minmax(0,1fr);
  gap:8px; align-items:stretch;
 }
 #parkingInspection .pi-top-toolbar .pi-search-actions > div:first-child { width:100%; min-width:0; }
 #parkingInspection .pi-top-toolbar #piLocateSearch { width:100%; }
 #parkingInspection .pi-top-toolbar #piDownloadExcel { width:100%; min-height:44px; }
 #parkingInspection .pi-top-toolbar #piSearchCount { min-height:0; margin:0; }
 #parkingInspection .pi-top-toolbar #piSearchCount:empty,
 #parkingInspection .pi-top-toolbar #piSearchChoice.hidden { display:none; }
 #parkingInspection .pi-top-toolbar .pi-workflow-field .pill { min-height:44px; }
}


/* INSPEC PARKING COMPASS: fixed to viewport, no influence on SVG viewBox */
#parkingInspection #piMap, #mapEditor #meCanvas { position:relative; }
.inspec-compass-overlay { position:absolute;z-index:10;transform:translate(-50%,-50%);width:48px;height:48px;pointer-events:none;user-select:none;filter:drop-shadow(0 1px 2px rgba(0,0,0,.22)); }
.inspec-compass-overlay svg { width:100%!important;height:100%!important;max-height:none!important;display:block;transform:none!important;touch-action:auto!important; }
@media(max-width:600px){.inspec-compass-overlay{width:36px;height:36px}}

</style>
</asp:Content>
<asp:Content ID="bodyParking" ContentPlaceHolderID="ContentPlaceHolder1" runat="server">
<asp:ScriptManager ID="smParking" runat="server" />
<div class="pi" id="parkingInspection">
 <div class="pi-card"><h2>PARKING INSPECTION</h2><div class="muted">CAR PARK · HK.03 · SHIFT1 / SHIFT2 Inspection</div></div>
 <div class="pi-card"><div class="toolbar pi-top-toolbar"><div class="pi-date-field"><label for="piDate">Tanggal Inspeksi</label><input id="piDate" type="date" value="<%= Server.HtmlEncode(SelectedDateIso) %>" /></div><div class="pi-shift-field"><label for="piShift">Shift</label><select id="piShift"><option value="SHIFT1">SHIFT1</option><option value="SHIFT2">SHIFT2</option></select></div><button type="button" id="piLoad">Load Date / Shift</button><div class="pi-workflow-field"><label for="piWorkflow">Workflow</label><span class="pill" id="piWorkflow">DRAFT / NOT CREATED</span></div><div class="pi-floor-field"><label for="piFloor">Lantai</label><select id="piFloor"></select></div><div class="pi-search-actions"><div><label for="piSearch">Cari Slot / No Polisi</label><input id="piSearch" placeholder="Cari..." /></div><button type="button" id="piLocateSearch">Lihat di Map</button><button type="button" id="piDownloadExcel" style="display:none"><i class="bi bi-file-earmark-excel-fill" aria-hidden="true"></i><span>Generate Excel</span></button><select id="piSearchChoice" class="pi-search-choice hidden" aria-label="Pilih hasil pencarian"></select><div id="piSearchCount" class="pi-search-count" role="status" aria-live="polite"></div></div></div><div class="stats" id="piStats" style="margin-top:12px"></div></div>
  <div class="pi-card" id="piApprovalPanel" aria-label="Approval workflow">
   <strong>Approval Workflow</strong>
   <div class="muted" id="piApprovalCaption">Memuat status...</div>
   <div class="pi-approval-grid" id="piApprovalSteps"></div>
   <div class="pi-approval-summary" id="piApprovalSummary" aria-label="Riwayat verifikasi dan acknowledgement"></div>
   <div class="pi-approval-actions"><span class="muted" id="piApprovalHint"></span><button type="button" class="primary" id="piApprovalAction" style="display:none" disabled></button></div>
  </div>
  <div class="layout"><div class="pi-card"><strong>Denah Interaktif</strong><div id="piMapSummary" class="pi-map-summary"></div><div class="toolbar" style="margin:10px 0"><button type="button" id="piZoomIn">+</button><button type="button" id="piZoomOut">−</button><button type="button" id="piZoomReset">Reset</button><span class="muted" id="piZoomCaption">100%</span><span class="muted">Hijau: diperiksa · Abu: belum diperiksa · Biru: dipilih</span></div><div id="piMap" class="map"></div></div>
 <div class="pi-card pi-slot-panel"><h3 style="margin-top:0">Daftar Slot</h3><div class="muted" style="margin-bottom:10px">Klik slot untuk membuka inspeksi. Tombol Lihat di Map tersedia di samping field search agar tetap bisa dipakai di mobile.</div><div id="piSlots" class="list"></div></div></div>
 <div class="pi-dialog-backdrop" id="piDialogBackdrop" aria-hidden="true"><div class="pi-dialog" role="dialog" aria-modal="true" aria-labelledby="piTitle"><h3 id="piTitle">Pilih slot parkir</h3><div class="muted" id="piHint">Klik slot pada peta atau daftar.</div><div id="piForm" class="hidden">
 <div class="field"><label for="piPlate">No Polisi *</label><input id="piPlate" maxlength="40" /></div>
 <div class="field"><label for="piJenis">Jenis *</label><input id="piJenis" maxlength="100" placeholder="Contoh: Sedan / SUV / Motor" /></div>
 <div class="field"><label for="piPintu">Pintu *</label><select id="piPintu"><option value="">Belum diisi</option><option>Terkunci</option><option>Tidak terkunci</option></select></div>
 <div class="field"><label for="piBody">Body *</label><select id="piBody"><option value="">Belum diisi</option><option>Bagus</option><option>Baret</option></select></div>
 <div class="field"><label for="piRoda">Roda *</label><select id="piRoda"><option value="">Belum diisi</option><option>Bagus</option><option>Kempes</option></select></div>
 <div class="field"><label for="piNotes">Catatan</label><textarea id="piNotes" maxlength="2000" rows="3"></textarea></div>
 <div class="field">
  <label for="<%= fuParkingPhoto.ClientID %>">Foto Kendaraan / Overview (opsional)</label>
  <asp:FileUpload ID="fuParkingPhoto" runat="server" accept="image/jpeg,image/png" />
  <div class="muted">Ketuk untuk mengambil foto kendaraan menggunakan kamera belakang HP (JPG/PNG, maksimal 5 MB).</div>
</div>
<div class="field">
  <label for="<%= fuParkingDamagePhoto.ClientID %>">Foto Kerusakan (wajib untuk Body Baret / Roda Kempes)</label>
  <asp:FileUpload ID="fuParkingDamagePhoto" runat="server" accept="image/jpeg,image/png" />
  <div class="muted">Ketuk untuk mengambil foto kerusakan menggunakan kamera belakang HP. Maksimal 5 MB per foto; simpan melalui Save Inspection.</div>
</div>
 <div class="field"><label>Foto tersimpan (InspectionID dan shift aktif)</label><div id="piPhotoGallery" style="display:flex;flex-wrap:wrap;gap:8px"></div></div>
 <div class="pi-actions"><button type="button" id="piCancel">Batal</button><button type="button" class="primary" id="piSave">Save Inspection</button></div><div class="muted" style="margin-top:10px">* Seluruh parameter kendaraan wajib diisi. Slot kosong tidak perlu disimpan.</div>
 </div></div></div>
  <div id="piApprovalBackdrop" class="pi-dialog-backdrop" aria-hidden="true">
   <div class="pi-dialog" role="dialog" aria-modal="true" aria-labelledby="piApprovalTitle">
    <h3 id="piApprovalTitle">Konfirmasi Approval</h3>
    <p id="piApprovalText"></p>
    <p class="muted" id="piApprovalWarning">Pastikan semua data kendaraan tersimpan. Submit mengunci lantai yang dipilih pada shift aktif.</p>
    <label id="piNoVehiclesLabel" class="hidden"><input type="checkbox" id="piNoVehiclesConfirm" /> Konfirmasi: tidak ada kendaraan di lantai dan shift yang dipilih</label>
    <div class="pi-actions"><button type="button" id="piApprovalCancel">Batal</button><button type="button" class="primary" id="piApprovalConfirm">Konfirmasi</button></div>
   </div>
  </div>
  <asp:HiddenField ID="hfParkingApprovalAction" runat="server" />
  <asp:HiddenField ID="hfParkingApprovalMapID" runat="server" />
  <asp:HiddenField ID="hfParkingApprovalRowVer" runat="server" />
  <asp:HiddenField ID="hfParkingConfirmNoVehicles" runat="server" />
  <asp:HiddenField ID="hfParkingActiveFloor" runat="server" />
  <asp:LinkButton ID="btnParkingApprove" runat="server" OnClick="btnParkingApprove_Click" Style="display:none" CausesValidation="false" />
  <asp:HiddenField ID="hfParkingPayload" runat="server"/><asp:HiddenField ID="hfParkingDate" runat="server"/><asp:HiddenField ID="hfParkingShift" runat="server"/>
 <asp:LinkButton ID="btnParkingSave" runat="server" OnClick="btnParkingSave_Click" Style="display:none" CausesValidation="false" />
 <asp:LinkButton ID="btnParkingLoad" runat="server" OnClick="btnParkingLoad_Click" Style="display:none" CausesValidation="false" />
 <asp:LinkButton ID="btnParkingExcel" runat="server" OnClick="btnParkingExcel_Click" Style="display:none" CausesValidation="false" />
</div>
<script type="text/javascript">
window.inspecParkingInspectionConfig = {
    initial: <%= InitialJson %>,
    dateIso: '<%= SelectedDateIso %>',
    autoLoadLinkedDate: <%= !IsPostBack && !String.IsNullOrWhiteSpace(Request.QueryString["date"]) ? "true" : "false" %>,
    ids: {
        hfParkingActiveFloor: '<%= hfParkingActiveFloor.ClientID %>',
        fuParkingPhoto: '<%= fuParkingPhoto.ClientID %>',
        fuParkingDamagePhoto: '<%= fuParkingDamagePhoto.ClientID %>',
        hfParkingDate: '<%= hfParkingDate.ClientID %>',
        hfParkingShift: '<%= hfParkingShift.ClientID %>',
        hfParkingPayload: '<%= hfParkingPayload.ClientID %>',
        hfParkingApprovalAction: '<%= hfParkingApprovalAction.ClientID %>',
        hfParkingApprovalMapID: '<%= hfParkingApprovalMapID.ClientID %>',
        hfParkingApprovalRowVer: '<%= hfParkingApprovalRowVer.ClientID %>',
        hfParkingConfirmNoVehicles: '<%= hfParkingConfirmNoVehicles.ClientID %>',
        btnParkingLoad: '<%= btnParkingLoad.ClientID %>',
        btnParkingSave: '<%= btnParkingSave.ClientID %>',
        btnParkingExcel: '<%= btnParkingExcel.ClientID %>'
    },
    postbacks: {
        btnParkingSave: '<%= btnParkingSave.UniqueID %>',
        btnParkingApprove: '<%= btnParkingApprove.UniqueID %>'
    }
};
</script>
<script type="text/javascript" src="<%= ResolveUrl("~/JSCus/T_ParkingInspection.js") %>"></script>
</asp:Content>
