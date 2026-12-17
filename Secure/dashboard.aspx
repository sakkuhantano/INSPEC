<%@ Page Title="" Language="C#" MasterPageFile="~/MasterPages/Site1.Master" AutoEventWireup="true" CodeBehind="dashboard.aspx.cs" Inherits="INSPEC.Secure.dashboard" %>
<%@ MasterType VirtualPath="~/MasterPages/Site1.Master" %>
<asp:Content ID="Content1" ContentPlaceHolderID="head" runat="server">
    <link rel="Stylesheet" type="text/css" href="../CSSCus/dashboard.css" />
</asp:Content>
<asp:Content ID="Content2" ContentPlaceHolderID="ContentPlaceHolder1" runat="server">
<main id="dashboardTop" class="dashboard-page">
    <div class="dashboard-welcome-strip">
        <h1 class="mb-0">Welcome back, <span id="lblUserNameDashboard"></span></h1>
    </div>
    <!-- Meter Readings -->
<section id="sectionMeter" class="mb-4">
    <div class="dashboard-section-heading mb-3">
        <h5 id="titleMeter" class="fw-bold mb-0">Meter Readings</h5>
    </div>

    <div id="meterRow" class="row g-3">
        <!-- WATER -->
        <div id="cardWater" class="col-12 col-sm-6 col-lg-4">
            <div class="dashboard-card utility-dashboard-card">
                <a href="meterreading.aspx?type=WTR" class="utility-dashboard-heading text-decoration-none">
                    <div class="dashboard-icon utility-icon-water">
                        <i class="bi bi-droplet-fill"></i>
                    </div>
                    <div class="dashboard-title">Water</div>
                </a>
                <div class="utility-dashboard-metrics">
                    <div class="utility-dashboard-metric">
                        <span>Pending Entry</span>
                        <strong id="pendingWater" class="cursor-pointer">00</strong>
                    </div>
                    <div class="utility-dashboard-metric">
                        <span>Pending Sync</span>
                        <strong id="syncWater">00</strong>
                    </div>
                </div>
            </div>
        </div>

        <!-- ELECTRIC -->
        <div id="cardElectric" class="col-12 col-sm-6 col-lg-4">
            <div class="dashboard-card utility-dashboard-card">
                <a href="meterreading.aspx?type=ELC" class="utility-dashboard-heading text-decoration-none">
                    <div class="dashboard-icon utility-icon-electric">
                        <i class="bi bi-lightning-fill"></i>
                    </div>
                    <div class="dashboard-title">Electricity</div>
                </a>
                <div class="utility-dashboard-metrics">
                    <div class="utility-dashboard-metric">
                        <span>Pending Entry</span>
                        <strong id="pendingElectric">00</strong>
                    </div>
                    <div class="utility-dashboard-metric">
                        <span>Pending Sync</span>
                        <strong id="syncElectric">00</strong>
                    </div>
                </div>
            </div>
        </div>

        <!-- GAS -->
        <div id="cardGas" class="col-12 col-sm-6 col-lg-4">
            <div class="dashboard-card utility-dashboard-card">
                <a href="meterreading.aspx?type=GAS" class="utility-dashboard-heading text-decoration-none">
                    <div class="dashboard-icon utility-icon-gas">
                        <i class="bi bi-fire"></i>
                    </div>
                    <div class="dashboard-title">Gas</div>
                </a>
                <div class="utility-dashboard-metrics">
                    <div class="utility-dashboard-metric">
                        <span>Pending Entry</span>
                        <strong id="pendingGas">00</strong>
                    </div>
                    <div class="utility-dashboard-metric">
                        <span>Pending Sync</span>
                        <strong id="syncGas">00</strong>
                    </div>
                </div>
            </div>
        </div>
    </div>
</section>



<!-- INSPECTION -->
<section id="sectionInspectionDashboard" class="mb-4">
    <div class="dashboard-section-heading mb-3">
        <div>
            <h5 class="fw-bold mb-0">Inspections</h5>
        </div>
    </div>
    <div id="inspectionDashboardCards" class="row g-3"></div>
</section>

<!-- WORK ORDER -->
<section id="sectionWO" class="mb-4">

<div class="dashboard-section-heading mb-3">
<div>
<h5 class="fw-bold mb-0">Work Orders</h5>
</div>
<%--<a class="text-decoration-none fw-bold small text-primary d-flex align-items-center gap-1" href="#" style="font-size: 12px;">
                        Manage Full Schedule <i class="bi bi-arrow-right"></i>
</a>--%>
</div>

<div class="row g-3" id="dashboardCards">

<%--<div class="col-12 col-md-6">
<a href="workorder.aspx" style="border-left: 4px solid var(--primary-container);"
class="text-decoration-none text-dark card-custom air-shadow p-3 d-flex justify-content-between align-items-center">
<div class="d-flex align-items-center gap-3 overflow-hidden">
<div class="rounded-circle bg-light d-flex align-items-center justify-content-center text-primary flex-shrink-0" style="width: 48px; height: 48px;">
<i class="bi bi-calendar-check fs-4"></i>
</div>
<div class="overflow-hidden">
<p class="fw-bold mb-0 text-truncate">Pending Work</p>
<p class="text-muted mb-0 text-truncate" style="font-size: 11px;">Scheduled for today</p>
</div>
</div>
<div class="text-end flex-shrink-0 ms-2">
<span class="h2 fw-bold text-primary mb-0 d-block" id="pendingWO">00</span>
<span class="text-uppercase text-muted fw-bold" style="font-size: 9px; letter-spacing: 0.1em;">Active</span>
</div>
</a>
</div>
<!-- Pending Sync -->
<div class="col-12 col-md-6">
<a class="text-decoration-none text-dark card-custom air-shadow p-3 d-flex justify-content-between align-items-center" href="#" style="border-left: 4px solid #7b4527;">
<div class="d-flex align-items-center gap-3 overflow-hidden">
<div class="rounded-circle bg-light d-flex align-items-center justify-content-center flex-shrink-0" style="width: 48px; height: 48px; color: #7b4527;">
<i class="bi bi-cloud-arrow-up fs-4"></i>
</div>
<div class="overflow-hidden">
<p class="fw-bold mb-0 text-truncate">Pending Sync</p>
<p class="text-muted mb-0 text-truncate" style="font-size: 11px;">Completed but not yet synced</p>
</div>
</div>
<div class="text-end flex-shrink-0 ms-2">
<span class="h2 fw-bold mb-0 d-block" style="color: #7b4527;" id="syncWO">00</span>
<span class="text-uppercase text-muted fw-bold" style="font-size: 9px; letter-spacing: 0.1em;">Queued</span>
</div>
</a>
</div>--%>

</div>

</section>
</main>
<script type="text/javascript" src="../JSCus/dashboard.js?v=20261217-countfix1"></script>
</asp:Content>
