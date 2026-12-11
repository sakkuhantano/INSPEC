<%@ Page Title="Inspection Email Setup" Language="C#" MasterPageFile="~/MasterPages/Site_BS_5.Master" AutoEventWireup="true" CodeBehind="inspectionemailsetup.aspx.cs" Inherits="INSPEC.Secure.inspectionemailsetup" %><%@ MasterType VirtualPath="~/MasterPages/Site_BS_5.Master" %> <asp:Content ID="Content1" ContentPlaceHolderID="head" runat="server">
<style>
.employee-badges{display:flex;flex-wrap:wrap;align-items:center;gap:.25rem;margin-top:.35rem;min-height:0}
.employee-badge{display:inline-flex;align-items:center;gap:.25rem;padding:.12rem .4rem;border-radius:50rem;background:var(--bs-primary-bg-subtle);color:var(--bs-primary-text-emphasis);border:1px solid var(--bs-primary-border-subtle);font-size:.72rem;line-height:1.35;white-space:nowrap}
.employee-badge button{border:0;background:transparent;color:inherit;padding:0 .05rem;line-height:1;font-size:.82rem}
.employee-search-row{display:flex;gap:.5rem;align-items:center}
.employee-search-row .form-control{flex:1;min-width:0}
</style>
<script type="text/javascript">
    (function () {
        var requestNo = {};
        function vals(h) { return (h.value || "").split(";").map(function (x) { return x.trim(); }).filter(Boolean); }
        function refreshNames(hid, nameId, role) {
            var h = document.getElementById(hid), out = document.getElementById(nameId); if (!h || !out) return;
            var ids = vals(h), token = (requestNo[hid] || 0) + 1; requestNo[hid] = token;
            if (!ids.length) { out.textContent = ""; return; }
            if (typeof (PageMethods) === "undefined" || !PageMethods.GetEmployeeNamesForBadges) return;
            var section = role === "SPV" ? (document.getElementById("<%= ddlSection.ClientID %>") || {}).value || "" : "";
  PageMethods.GetEmployeeNamesForBadges(ids.join(";"), role, section, function (result) {
      if (requestNo[hid] !== token) return;
      out.textContent = result ? "Approver: " + result : "";
  }, function () { if (requestNo[hid] === token) out.textContent = "Nama employee gagal dimuat."; });
}
    function render(iid, hid, lid, nameId, role) {
        var input = document.getElementById(iid), h = document.getElementById(hid), list = document.getElementById(lid); if (!input || !h || !list) return;
        var ids = vals(h), seen = {}; list.innerHTML = "";
        ids.forEach(function (id) {
            var k = id.toLowerCase(); if (seen[k]) return; seen[k] = 1;
            var badge = document.createElement("span"); badge.className = "employee-badge";
            var label = document.createElement("span"); label.textContent = id;
            var x = document.createElement("button"); x.type = "button"; x.setAttribute("aria-label", "Remove " + id); x.innerHTML = "&times;";
            x.addEventListener("click", function () { h.value = vals(h).filter(function (v) { return v.toLowerCase() !== k; }).join(";"); render(iid, hid, lid, nameId, role); });
            badge.appendChild(label); badge.appendChild(x); list.appendChild(badge);
        });
        h.value = ids.filter(function (id, n) { return ids.findIndex(function (v) { return v.toLowerCase() === id.toLowerCase(); }) === n; }).join(";");
        refreshNames(hid, nameId, role);
    }
    function add(iid, hid, lid, nameId, role) {
        var input = document.getElementById(iid), h = document.getElementById(hid); if (!input || !h || !input.value.trim()) return;
        var list = vals(h), seen = {}; list.forEach(function (v) { seen[v.toLowerCase()] = 1; });
        input.value.split(";").forEach(function (v) { var id = v.trim(), k = id.toLowerCase(); if (id && !seen[k]) { list.push(id); seen[k] = 1; } });
        h.value = list.join(";"); input.value = ""; render(iid, hid, lid, nameId, role);
    }
    window.addEventListener("load", function () {
        var fields = [
         ["<%= txtChiefEng.ClientID %>", "<%= hidChiefEngEmployees.ClientID %>", "<%= divChiefEngEmployees.ClientID %>", "<%= lblChiefEngName.ClientID %>", "PENG"],
   ["<%= txtChiefSec.ClientID %>", "<%= hidChiefSecEmployees.ClientID %>", "<%= divChiefSecEmployees.ClientID %>", "<%= lblChiefSecName.ClientID %>", "PSEC"],
   ["<%= txtChiefHK.ClientID %>", "<%= hidChiefHKEmployees.ClientID %>", "<%= divChiefHKEmployees.ClientID %>", "<%= lblChiefHKName.ClientID %>", "PHKP"],
   ["<%= txtSPV.ClientID %>", "<%= hidSPVEmployees.ClientID %>", "<%= divSPVEmployees.ClientID %>", "<%= lblSPVName.ClientID %>", "SPV"]
  ];
     fields.forEach(function (f) {
         var input = document.getElementById(f[0]); if (input) {
             input.addEventListener("change", function () { add(f[0], f[1], f[2], f[3], f[4]); });
             input.addEventListener("blur", function () { add(f[0], f[1], f[2], f[3], f[4]); });
             input.addEventListener("keydown", function (e) { if (e.key === "Enter") { e.preventDefault(); add(f[0], f[1], f[2], f[3], f[4]); } });
         } render(f[0], f[1], f[2], f[3], f[4]);
     });
     // SearchList_2 assigns textbox.value directly, so input/change events are not raised.
     // Poll the three target textboxes and consume each newly populated value automatically.
     window.setInterval(function () {
         fields.forEach(function (f) {
             var input = document.getElementById(f[0]);
             if (input && input.value && input.value.trim()) add(f[0], f[1], f[2], f[3], f[4]);
         });
     }, 100);
     function collectAfterPopup() { [100, 300, 700, 1200].forEach(function (delay) { window.setTimeout(function () { if (!document.hidden) { fields.forEach(function (f) { add(f[0], f[1], f[2], f[3], f[4]); }); } }, delay); }); }
     window.addEventListener("focus", collectAfterPopup);
     document.addEventListener("visibilitychange", function () { if (!document.hidden) collectAfterPopup(); });
 });
})();
</script>
</asp:Content>
<asp:Content ID="Content2" ContentPlaceHolderID="ContentPlaceHolder1" runat="server">
<asp:ScriptManager runat="server" EnablePageMethods="true" />
<asp:Panel ID="pnlSmtpWarning" runat="server" Visible="false" CssClass="alert alert-warning mb-3">SMTP belum siap. Periksa konfigurasi smtpHost.</asp:Panel>
  <div class="card border-0 shadow-sm mb-3">
    <div class="card-header bg-body-tertiary fw-semibold py-2">Email Notification per Approval Level</div>
    <div class="card-body pt-2">
      <div class="row g-3">
        <div class="col-lg-4">
          <div class="fw-semibold mb-2">STANDARD</div>
          <div class="form-check">
            <asp:CheckBox ID="chkStandardSPV" runat="server" CssClass="form-check-input" />
            <label class="form-check-label" for="<%= chkStandardSPV.ClientID %>">SPV</label>
          </div>
          <div class="form-check">
            <asp:CheckBox ID="chkStandardChief" runat="server" CssClass="form-check-input" />
            <label class="form-check-label" for="<%= chkStandardChief.ClientID %>">Chief (STANDARD Approval Batch)</label>
          </div>
          <div class="form-text">ComVal: [SPV][TRUE/FALSE];[CHIEF][TRUE/FALSE]</div>
        </div>
        <div class="col-lg-4">
          <div class="fw-semibold mb-2">BATCH / PARAM</div>
          <div class="form-check">
            <asp:CheckBox ID="chkBatchParamSPV" runat="server" CssClass="form-check-input" />
            <label class="form-check-label" for="<%= chkBatchParamSPV.ClientID %>">SPV</label>
          </div>
          <div class="form-check">
            <asp:CheckBox ID="chkBatchParamChief" runat="server" CssClass="form-check-input" />
            <label class="form-check-label" for="<%= chkBatchParamChief.ClientID %>">Chief Engineering (CHIEF)</label>
          </div>
          <div class="form-text">ComVal: [SPV][TRUE/FALSE];[CHIEF][TRUE/FALSE]</div>
        </div>
        <div class="col-lg-4">
          <div class="fw-semibold mb-2">BATCH / INSPECT</div>
          <div class="form-check">
            <asp:CheckBox ID="chkBatchInspectSPV" runat="server" CssClass="form-check-input" />
            <label class="form-check-label" for="<%= chkBatchInspectSPV.ClientID %>">SPV</label>
          </div>
          <div class="form-check">
            <asp:CheckBox ID="chkBatchInspectChiefSec" runat="server" CssClass="form-check-input" />
            <label class="form-check-label" for="<%= chkBatchInspectChiefSec.ClientID %>">Chief Security</label>
          </div>
          <div class="form-check">
            <asp:CheckBox ID="chkBatchInspectChiefEng" runat="server" CssClass="form-check-input" />
            <label class="form-check-label" for="<%= chkBatchInspectChiefEng.ClientID %>">Chief Engineering</label>
          </div>
          <div class="form-text">ComVal: [SPV][TRUE/FALSE];[CHIEF_SEC][TRUE/FALSE];[CHIEF_ENG][TRUE/FALSE]</div>
        </div>
        <div class="col-md-4">
          <asp:CheckBox ID="chkEmailWO" runat="server" CssClass="form-check-input" /> WORK ORDER
        </div>
      </div>
      <div class="form-text mt-2">Jika ComVal workflow tidak ditemukan, notifikasi email untuk seluruh level dianggap OFF. Tahap approval tetap berjalan sesuai workflow.</div>
      <div class="form-text mt-1">Auto Approve SPV diatur per Section pada SPV Mapping dan hanya berlaku untuk Motor STANDARD serta BATCH/PARAM. Lightning BATCH/INSPECT tidak terpengaruh. Jika token COMVAL tidak tersedia, approval SPV tetap manual.</div>
    </div>
  </div>
  <div class="card border-0 shadow-sm mb-3">
    <div class="card-header bg-body-tertiary fw-semibold py-2">Chief Approver</div>
    <div class="card-body pt-2">
      <div class="row g-3">
        <div class="col-lg-6">
          <label class="form-label fw-semibold">Chief Engineering <span class="badge text-bg-light">PENG</span></label>
          <div class="employee-search-row">
            <asp:TextBox ID="txtChiefEng" runat="server" CssClass="form-control" ReadOnly="false" AutoPostBack="false" placeholder="Pilih employee via Search" />
            <asp:LinkButton ID="lBtnChiefEng" runat="server" CausesValidation="false" CssClass="btn btn-sm CUS-btn-outline-PColor-1">Search</asp:LinkButton>
          </div>
          <asp:HiddenField ID="hidChiefEngEmployees" runat="server" />
          <div id="divChiefEngEmployees" runat="server" class="employee-badges"></div>
          <asp:Label ID="lblChiefEngName" runat="server" CssClass="form-text text-body-secondary" /><div class="form-text text-body-secondary">Bisa lebih dari satu NIK; boleh dikosongkan bila role ini tidak tersedia.</div>
        </div>
        <div class="col-lg-6">
          <label class="form-label fw-semibold">Chief Security <span class="badge text-bg-light">PSEC</span></label>
          <div class="employee-search-row">
            <asp:TextBox ID="txtChiefSec" runat="server" CssClass="form-control" ReadOnly="false" AutoPostBack="false" placeholder="Pilih employee via Search" />
            <asp:LinkButton ID="lBtnChiefSec" runat="server" CausesValidation="false" CssClass="btn btn-sm CUS-btn-outline-PColor-1">Search</asp:LinkButton>
          </div>
          <asp:HiddenField ID="hidChiefSecEmployees" runat="server" />
          <div id="divChiefSecEmployees" runat="server" class="employee-badges"></div>
          <asp:Label ID="lblChiefSecName" runat="server" CssClass="form-text text-body-secondary" /><div class="form-text text-body-secondary">Bisa lebih dari satu NIK; boleh dikosongkan bila role ini tidak tersedia.</div>
        </div>
        <div class="col-lg-6">
          <label class="form-label fw-semibold">Chief Housekeeping <span class="badge text-bg-light">PHKP</span></label>
          <div class="employee-search-row">
            <asp:TextBox ID="txtChiefHK" runat="server" CssClass="form-control" ReadOnly="false" AutoPostBack="false" placeholder="Pilih employee via Search" />
            <asp:LinkButton ID="lBtnChiefHK" runat="server" CausesValidation="false" CssClass="btn btn-sm CUS-btn-outline-PColor-1">Search</asp:LinkButton>
          </div>
          <asp:HiddenField ID="hidChiefHKEmployees" runat="server" />
          <div id="divChiefHKEmployees" runat="server" class="employee-badges"></div>
          <asp:Label ID="lblChiefHKName" runat="server" CssClass="form-text text-body-secondary" />
          <div class="form-text text-body-secondary">Bisa lebih dari satu NIK; boleh dikosongkan bila role ini tidak tersedia.</div>
        </div>
      </div>
    </div>
  </div>
  <div class="card border-0 shadow-sm mb-3">
    <div class="card-header bg-body-tertiary d-flex justify-content-between align-items-center py-2">
      <span>SPV Mapping per Section</span>
      <asp:Button ID="btnNewSPV" runat="server" Text="Add New Record" CssClass="btn btn-sm CUS-btn-outline-PColor-1" CausesValidation="false" OnClick="btnNewSPV_Click" />
    </div>
    <div class="card-body pt-2">
      <asp:Panel ID="pnlSPVEditor" runat="server" Visible="false">
        <asp:HiddenField ID="hidSPVOriginalSection" runat="server" />
        <div class="row mt-1">
          <div class="col-md-4">
            <label class="form-label">Section</label>
            <asp:DropDownList ID="ddlSection" runat="server" CssClass="form-select form-select-sm" AutoPostBack="true" OnSelectedIndexChanged="ddlSection_SelectedIndexChanged" />
          </div>
          <div class="col-md-5">
            <label class="form-label">SPV NIK</label>
            <div class="employee-search-row">
              <asp:TextBox ID="txtSPV" runat="server" CssClass="form-control form-control-sm" ReadOnly="false" AutoPostBack="false" placeholder="Pilih employee via Search" />
              <asp:LinkButton ID="lBtnSPV" runat="server" CausesValidation="false" CssClass="btn btn-sm CUS-btn-outline-PColor-1">Search</asp:LinkButton>
            </div>
            <asp:HiddenField ID="hidSPVEmployees" runat="server" />
            <div id="divSPVEmployees" runat="server" class="employee-badges"></div>
            <asp:Label ID="lblSPVName" runat="server" CssClass="form-text text-body-secondary" /><div class="form-text text-body-secondary">Bisa lebih dari satu NIK, pisahkan dengan titik koma (;).</div>
          </div>
          <div class="col-md-3 d-flex align-items-end">
            <div class="form-check mb-2">
              <asp:CheckBox ID="chkSPVAutoApprove" runat="server" CssClass="form-check-input" />
              <label class="form-check-label" for="<%= chkSPVAutoApprove.ClientID %>">Auto Approve SPV untuk Motor STANDARD &amp; BATCH/PARAM</label>
            </div>
          </div>
          <div class="col-12">
            <div class="form-text">Disimpan pada Description COMVAL STANDARD dan BATCH;PARAM sebagai token per Section, contoh: [SPV_AUTO_APPROVE:PHKP][TRUE]. Token yang tidak ada berarti FALSE.</div>
          </div>
        </div>
        <div class="row mt-1">
          <div class="col-md-12">
            <asp:Button ID="btnCancelSPV" runat="server" Text="Cancel" CssClass="btn btn-sm btn-outline-secondary" CausesValidation="false" OnClick="btnCancelSPV_Click" />
          </div>
        </div>
      </asp:Panel>
      <asp:GridView ID="gvSPV" runat="server" AutoGenerateColumns="false" CssClass="table-sm table-borderless mb-0 w-100" EmptyDataText="" OnRowCommand="gvSPV_RowCommand" BorderStyle="None">
          <HeaderStyle CssClass="CUS-fz-5 dtgrdhd-custom1 CUS-bg-Color-1"/>
          <RowStyle VerticalAlign="Top" CssClass="CUS-fz-5 dtgrddt-custom1" />
          <AlternatingRowStyle VerticalAlign="Top" CssClass="CUS-fz-5 dtgrddtalt-custom1"/>
        <Columns>
          <asp:TemplateField ControlStyle-Width="2%">
            <ItemTemplate>
              <asp:LinkButton runat="server" CommandName="EditMapping" CommandArgument='<%# Eval("SectionID") %>' CssClass="align-bottom text-secondary CUS-fz-5 focus-ring py-1 px-1 rounded-2 text-decoration-none" CausesValidation="false"><i class="fas fa-edit"></i></asp:LinkButton>
            </ItemTemplate>
          </asp:TemplateField>
        <asp:TemplateField ControlStyle-Width="2%">
            <ItemTemplate>
              <asp:LinkButton runat="server" CommandName="DeleteMapping" CommandArgument='<%# Eval("SectionID") %>' CssClass="align-bottom text-secondary CUS-fz-5 focus-ring py-1 px-1 rounded-2 text-decoration-none" CausesValidation="false" OnClientClick="return confirm('Hapus mapping ini?');"><i class="fas fa-trash-alt"></i></asp:LinkButton>
            </ItemTemplate>
        </asp:TemplateField>
          <asp:BoundField DataField="SectionID" HeaderText="Section" />
          <%--<asp:BoundField DataField="EmployeeID" HeaderText="NIK SPV" />--%>
          <asp:BoundField DataField="EmployeeName" HeaderText="Nama SPV" />
        </Columns>
      </asp:GridView>
    </div>
  </div>
</asp:Content>
