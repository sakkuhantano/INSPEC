<%@ Page Title="" Language="C#" MasterPageFile="~/MasterPages/Site_BS_5.Master" AutoEventWireup="true" CodeBehind="M_InspectionSectionSchedule.aspx.cs" Inherits="INSPEC.Secure.M_InspectionSectionSchedule" %>
<%@ MasterType VirtualPath="~/MasterPages/Site_BS_5.Master" %>
<asp:Content ID="Content1" ContentPlaceHolderID="head" runat="server">
<style>
.section-schedule-card{border:1px solid var(--bs-border-color);border-radius:.5rem;padding:.75rem;margin-bottom:.6rem}
.section-schedule-items{font-size:.82rem;color:var(--bs-secondary-color);padding-left:1.8rem;margin:.4rem 0}
.section-schedule-editor{display:flex;flex-wrap:wrap;gap:.4rem;align-items:center}
.section-schedule-chips{display:flex;flex-wrap:wrap;gap:.35rem;min-height:1.8rem}
.section-schedule-chip{display:inline-flex;align-items:center;gap:.35rem;padding:.2rem .5rem;border:1px solid var(--bs-info-border-subtle);border-radius:99px;background:var(--bs-info-bg-subtle);color:var(--bs-info-text-emphasis);font-size:.82rem}
.section-schedule-chip button{border:0;background:transparent;color:inherit;padding:0;line-height:1;cursor:pointer}
.section-schedule-empty{font-size:.8rem;color:var(--bs-secondary-color)}
</style>
<script type="text/javascript">
(function () {
    function getRow(button) {
        var row = button;
        while (row && !(row.classList && row.classList.contains("section-schedule-card"))) row = row.parentNode;
        return row;
    }
    function getTimes(row) {
        var field = row.querySelector('[id$="hidScheduleTimes"]');
        return (field && field.value ? field.value.split(";") : [])
            .map(function (x) { return x.trim(); })
            .filter(function (x) { return /^([01]\d|2[0-3]):[0-5]\d$/.test(x); })
            .filter(function (x, i, all) { return all.indexOf(x) === i; })
            .sort();
    }
    function render(row) {
        var field = row.querySelector('[id$="hidScheduleTimes"]');
        var host = row.querySelector(".section-schedule-chips");
        var check = row.querySelector('input[type="checkbox"]');
        var input = row.querySelector("[data-section-time-input]");
        var add = row.querySelector("[data-add-section-time]");
        var enabled = !!(check && check.checked);
        if (input) input.disabled = !enabled;
        if (add) add.disabled = !enabled;
        if (!field || !host) return;
        var list = getTimes(row);
        field.value = list.join(";");
        host.innerHTML = "";
        if (!list.length) {
            var empty = document.createElement("span");
            empty.className = "section-schedule-empty";
            empty.textContent = enabled ? "Belum ada jadwal khusus. Tambahkan jam di atas." : "Aktifkan checkbox untuk mengatur jadwal khusus.";
            host.appendChild(empty);
            return;
        }
        list.forEach(function (time) {
            var chip = document.createElement("span");
            chip.className = "section-schedule-chip";
            var label = document.createElement("span");
            label.textContent = time;
            chip.appendChild(label);
            if (enabled) {
                var remove = document.createElement("button");
                remove.type = "button";
                remove.textContent = "×";
                remove.title = "Hapus " + time;
                remove.addEventListener("click", function () {
                    field.value = getTimes(row).filter(function (x) { return x !== time; }).join(";");
                    render(row);
                });
                chip.appendChild(remove);
            }
            host.appendChild(chip);
        });
    }
    window.addSectionScheduleTime = function (button) {
        var row = getRow(button);
        if (!row) return false;
        var check = row.querySelector('input[type="checkbox"]');
        var input = row.querySelector("[data-section-time-input]");
        var field = row.querySelector('[id$="hidScheduleTimes"]');
        if (!check || !check.checked || !input || !field) return false;
        var time = input.value || "";
        if (!/^([01]\d|2[0-3]):[0-5]\d$/.test(time)) {
            input.focus();
            return false;
        }
        var list = getTimes(row);
        if (list.indexOf(time) < 0) list.push(time);
        field.value = list.sort().join(";");
        input.value = "";
        render(row);
        input.focus();
        return false;
    };
    function initialize() {
        var cards = document.querySelectorAll(".section-schedule-card");
        Array.prototype.forEach.call(cards, function (row) {
            render(row);
            var check = row.querySelector('input[type="checkbox"]');
            var input = row.querySelector("[data-section-time-input]");
            if (check) check.addEventListener("change", function () { render(row); });
            if (input) input.addEventListener("keydown", function (event) {
                if (event.key === "Enter") {
                    event.preventDefault();
                    var add = row.querySelector("[data-add-section-time]");
                    if (add) window.addSectionScheduleTime(add);
                }
            });
        });
    }
    if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", initialize);
    else initialize();
})();
</script>
</asp:Content>
<asp:Content ID="Content2" ContentPlaceHolderID="ContentPlaceHolder1" runat="server">
<div class="container-fluid px-1">
    <asp:TextBox ID="txtConfirmAction" runat="server" AutoPostBack="true" OnTextChanged="TextBox_TextChanged" Style="display:none" />
    <div class="row border rounded shadow-sm mx-0 p-2">
        <div class="col-12">
            <div class="row g-2 align-items-end">
                <div class="col-md-6">
                    <label class="form-label small mb-1">Inspection Template</label>
                    <asp:DropDownList ID="ddlTemplate" runat="server" CssClass="form-select form-select-sm" AutoPostBack="true" OnSelectedIndexChanged="ddlTemplate_SelectedIndexChanged" />
                </div>
                <div class="col-md-3">
                    <label class="form-label small mb-1">Published Version</label>
                    <asp:DropDownList ID="ddlVersion" runat="server" CssClass="form-select form-select-sm" AutoPostBack="true" OnSelectedIndexChanged="ddlVersion_SelectedIndexChanged" />
                </div>
                <div class="col-md-3">
                    <label class="form-label small mb-1">Effective From</label>
                    <asp:TextBox ID="txtEffectiveFrom" runat="server" TextMode="Date" CssClass="form-control form-control-sm" />
                </div>
            </div>
            <div class="small text-muted mt-2">
                Company: <asp:Label ID="lblCompany" runat="server" /> &nbsp;|&nbsp;
                Location: <asp:Label ID="lblLocation" runat="server" />
            </div>
            <hr />
            <div class="d-flex flex-wrap justify-content-between align-items-center mb-2">
                <div>
                    <strong>Checklist Sections</strong>
                    <div class="small text-muted">Centang section untuk memakai jadwal khusus. Jika tidak dicentang, jadwal mengikuti Inspection Detail Type Code.</div>
                </div>
                <asp:Label ID="lblSectionCount" runat="server" CssClass="small text-muted" />
            </div>
            <asp:Panel ID="pnlSections" runat="server">
                <asp:Repeater ID="rptSections" runat="server">
                    <ItemTemplate>
                        <div class="section-schedule-card" data-section-schedule="1">
                            <div class="d-flex flex-wrap justify-content-between align-items-center gap-2">
                                <div class="d-flex align-items-center gap-2">
                                    <asp:HiddenField ID="hidIDSection" runat="server" Value='<%# Eval("IDSection") %>' />
                                    <asp:CheckBox ID="chkEnabled" runat="server" Text='<%# Eval("SectionName") %>' Checked='<%# Convert.ToBoolean(Eval("IsScheduled")) %>' />
                                    <span class="small text-muted">ID: <%# Eval("IDSection") %></span>
                                </div>
                                <div class="section-schedule-editor">
                                    <input type="time" class="form-control form-control-sm" style="width:125px" data-section-time-input aria-label="Tambah waktu jadwal section" />
                                    <button type="button" class="btn btn-sm btn-outline-primary" data-add-section-time onclick="return addSectionScheduleTime(this);" title="Tambah waktu"><i class="fas fa-plus"></i> Tambah</button>
                                </div>
                            </div>
                            <asp:HiddenField ID="hidScheduleTimes" runat="server" Value='<%# Eval("ScheduleTimes") %>' />
                            <div class="section-schedule-chips mt-2" aria-live="polite"></div>
                            <div class="section-schedule-items"><%# Eval("ItemSummary") %></div>
                        </div>
                    </ItemTemplate>
                </asp:Repeater>
                <asp:Label ID="lblNoSections" runat="server" CssClass="text-muted small" Visible="false" Text="Template version ini belum memiliki checklist section dengan item." />
            </asp:Panel>
        </div>
    </div>
</div>
</asp:Content>