<%@ Page Title="" Language="C#" MasterPageFile="~/MasterPages/Site1.Master" AutoEventWireup="true" CodeBehind="meterreading.aspx.cs" Inherits="INSPEC.Secure.meterreading" %>
<%@ MasterType VirtualPath="~/MasterPages/Site1.Master" %>
<asp:Content ID="Content1" ContentPlaceHolderID="head" runat="server">
<link rel="Stylesheet" type="text/css" href="../CSSCus/meterreading.css" />
<link rel="Stylesheet" type="text/css" href="../CSSCus/meterreading-experience.css" />
</asp:Content>
<asp:Content ID="Content3" ContentPlaceHolderID="stickybar" runat="server">
<div class="meter-modern-shell" style="font-size:14px;">
<div class="sticky-bar-wrapper w-100">
    <div class="d-flex align-items-center gap-2 w-100 p-2 shadow-sm overflow-hidden meter-title-strip">
        <div class="d-flex align-items-center gap-2 gap-sm-3 flex-grow-1 overflow-hidden">
            <h1 class="h4 mb-0 fw-bold d-flex align-items-center gap-2">
                <span id="pageTitle">Meter Reading</span>
				<span id="lblTotalMeter" class="badge bg-primary">0</span>
            </h1>
        </div>
    </div>
</div>
<div class="card meter-filter-panel mb-2 border-0 shadow-sm">
<div class="card-body">
<div class="row g-3 align-items-end meter-filter-row">
<div class="col-md-3">
<label class="form-label small text-muted text-uppercase fw-bold mb-1">Period</label>
<select class="form-select form-select-sm" id="ddlPeriod">
</select>
</div>
<div class="col-md-9 meter-search-controls">
<div class="meter-search-main">
    <div class="input-group input-group-sm">
        <span class="input-group-text bg-white border-end-0">
            <i class="bi bi-search text-muted"></i>
        </span>
        <input class="form-control border-start-0 ps-0" placeholder="Search by Tenant or Meter No..." type="text" id="txtSearch"/>
    </div>
    <button type="button" class="btn btn-primary btn-sm meter-scan-action" id="btnScanBarcode" aria-label="Scan meter barcode" title="Scan meter barcode">
        <i class="bi bi-qr-code-scan" aria-hidden="true"></i><span class="d-none d-sm-inline ms-1">Scan meter</span>
    </button>
</div>
<div class="meter-status-native" aria-hidden="true">
    <select id="ddlStatusFilter" class="form-select form-select-sm" tabindex="-1" aria-label="Filter meter status">
        <option value="">ALL</option>
        <option value="NEW">NEW</option>
        <option value="DRAFT">DRAFT</option>
        <option value="SYNCED">SYNCED</option>
        <option value="ERROR">ERROR</option>
    </select>
</div>

</div>
</div>
<div class="d-flex justify-content-between align-items-center mt-2 meter-filter-summary-row" id="divRecordInfo">
<div id="divRecordSummary" class="d-flex flex-wrap gap-2">
    <span id="lblRecordCount"
          class="badge bg-secondary">
        0 Records
    </span>

    <span id="lblNewCount"
          class="badge bg-primary">
        NEW 0
    </span>

    <span id="lblDraftCount"
          class="badge bg-warning text-dark">
        DRAFT 0
    </span>

    <span id="lblSyncedCount"
          class="badge bg-success">
        SYNCED 0
    </span>

    <span id="lblErrorCount"
          class="badge bg-danger">
        ERROR 0
    </span>
</div>
<div class="meter-status-shortcuts" role="group" aria-label="Quick status filter">
    <button type="button" class="meter-status-chip active" data-meter-status="" aria-pressed="true">All</button>
    <button type="button" class="meter-status-chip" data-meter-status="NEW" aria-pressed="false">New</button>
    <button type="button" class="meter-status-chip" data-meter-status="DRAFT" aria-pressed="false">Draft</button>
    <button type="button" class="meter-status-chip" data-meter-status="SYNCED" aria-pressed="false">Synced</button>
    <button type="button" class="meter-status-chip" data-meter-status="ERROR" aria-pressed="false">Error</button>
</div>
</div>
</div>
</div>
</div>
</asp:Content>

<asp:Content ID="Content2" ContentPlaceHolderID="ContentPlaceHolder1" runat="server">
<div id="pnlMeterList" class="meter-modern-content">
<div class="main-content flex-grow-1 d-flex flex-column">

<div class="container-fluid p-2">
<div class="card border-0 shadow-sm">
<div class="card-body p-0">
<div class="meter-pagination-toolbar meter-pagination-toolbar-top mb-2">
    <div id="pagerInfoTop" class="meter-pagination-info"></div>
    <div class="meter-pagination-navigation">
        <div class="meter-go-to-page">
            <label for="txtMeterGoToPageTop">Go to page</label>
            <input type="number" id="txtMeterGoToPageTop" class="form-control form-control-sm" min="1" step="1" inputmode="numeric" aria-label="Go to page" />
            <span id="meterPageCountTop" class="meter-page-count"></span>
            <button type="button" id="btnMeterGoToPageTop" class="btn btn-sm btn-outline-primary">Go</button>
        </div>
        <ul id="meterPagerTop" class="pagination pagination-sm mb-0"></ul>
    </div>
</div>
<div id="mobileMeterCards" class="mobile-meter-list d-md-none" aria-live="polite"></div>
<div class="table-responsive d-none d-md-block">
<table class="table table-hover align-middle mb-0" id="tblMeter">
<thead class="table-light">
<tr>
<th style="width:50px">#</th>
<th id="thMeterNo" style="cursor:pointer">
    Meter No
    <i class="bi bi-arrow-down-up"></i>
</th>
<th style="width:120px">Rate Group</th>
<th id="thTenant" style="cursor:pointer">
    Tenant
    <i class="bi bi-arrow-down-up"></i>
</th>
<th style="width:100px">Status</th>
</tr>
</thead>
<tbody id="tblMeterBody">
</tbody>
</table>
</div>

<div id="divLoadingMeter" class="text-center py-5" style="display:none;">
    <div class="spinner-border text-primary"></div>
    <div class="small text-muted mt-2">
        Loading meter...
    </div>
</div>
<div id="divNoMeter" class="text-center py-5" style="display:none;">
    <i class="bi bi-inbox fs-1 text-muted"></i>
    <div class="mt-2 fw-semibold">
        No meter found
    </div>
    <small class="text-muted">
        Try another keyword.
    </small>
</div>

<div class="meter-pagination-toolbar meter-pagination-toolbar-bottom border-top">
    <div id="pagerInfo" class="meter-pagination-info"></div>
    <div class="meter-pagination-navigation">
        <div class="meter-go-to-page">
            <label for="txtMeterGoToPageBottom">Go to page</label>
            <input type="number" id="txtMeterGoToPageBottom" class="form-control form-control-sm" min="1" step="1" inputmode="numeric" aria-label="Go to page" />
            <span id="meterPageCountBottom" class="meter-page-count"></span>
            <button type="button" id="btnMeterGoToPageBottom" class="btn btn-sm btn-outline-primary">Go</button>
        </div>
        <ul id="meterPager" class="pagination pagination-sm mb-0"></ul>
    </div>
</div>

</div>
</div>
</div>
</div>
</div>

<div id="pnlMeterDetail" class="meter-detail-page meter-modern-detail" style="display:none;">
<div class="meter-detail-toolbar">
    <button type="button" class="btn btn-outline-secondary btn-sm" id="btnBackToList">
        <i class="bi bi-arrow-left" aria-hidden="true"></i><span>Back to List</span>
    </button>
    <span class="meter-detail-toolbar-label">Meter Reading Detail</span>
</div>
<div class="row g-2">
<div class="col-xl-8 d-flex flex-column gap-2">
<!-- Meter Information Card -->
<div class="card border-0 shadow-sm">
<div class="card-header bg-light d-flex justify-content-between align-items-center py-2">
<h6 class="mb-0 fw-bold d-flex align-items-center gap-2">
<i class="bi bi-info-circle text-primary"></i> Meter Information
</h6>
<span id="lblStatus" class="badge bg-secondary text-uppercase">NO METER</span>
</div>
<div class="card-body">
<div class="row g-4">
<div class="col-6 col-md-4">
<small class="text-muted text-uppercase fw-bold d-block mb-1">Meter Number</small>
<span class="fw-semibold" id="lblMeterNo">-</span>
</div>
<div class="col-6 col-md-4">
<small class="text-muted text-uppercase fw-bold d-block mb-1">Tenant ID</small>
<span id="lblTenantId">-</span>
</div>
<div class="col-6 col-md-4">
	<small class="text-muted text-uppercase fw-bold d-block mb-1">Rate Group</small>
	<span id="lblRateGroup">-</span>

</div>
<div class="col-6 col-md-4">
	<small class="text-muted text-uppercase fw-bold d-block mb-1">Suite</small>
	<span id="lblSuite">-</span>
</div>
<div class="col-6 col-md-4">
	<small class="text-muted text-uppercase fw-bold d-block mb-1">Tenant Name</small>
	<span class="text-truncate d-block" id="lblTenantName">-</span>
</div>
<div class="col-6 col-md-4">
	<small class="text-muted text-uppercase fw-bold d-block mb-1">Multiplier / Factor</small>
	<span data-factor="1" id="lblFactor">-</span>
</div>
</div>
</div>
</div>
<!-- Reading Information Card -->
<div class="card border-0 shadow-sm">
<div class="card-header bg-light py-3">
<h6 class="mb-0 fw-bold d-flex align-items-center gap-2">
<i class="bi bi-pencil-square text-primary"></i> Reading Entry
                        </h6>
</div>

<div class="card-body">
<!-- LWBP Section -->
<div id="div_lwbp">
<div class="mb-4">
<div class="d-flex align-items-center mb-3">
<span class="badge bg-primary me-2">LWBP</span>
<h6 class="mb-0 fw-bold">Luar Waktu Beban Puncak</h6>
</div>
</div>
<!-- LWBP Rollover Alert -->
<div class="alert alert-danger d-none align-items-start gap-3 py-3 mb-3" id="alertRolloverLWBP">
<i class="bi bi-exclamation-triangle-fill mt-1"></i>
<div class="flex-grow-1">
<h6 class="alert-heading fw-bold mb-1">Possible Rollover (LWBP)</h6>
<p class="mb-0 small">Current reading is lower than previous. Verify if the meter rolled over.</p>
</div>
<button type="button" class="btn btn-danger btn-sm text-uppercase fw-bold" onclick="triggerRolloverModal('LWBP')">Verify</button>
</div>
<div class="row g-3">
<div class="col-md-6">
<div class="bg-light p-3 rounded border">
<label class="form-label small text-muted text-uppercase fw-bold mb-1">Previous Reading (KWh)</label>
<input class="form-control-plaintext fs-5 font-monospace p-0" id="txtPrevReadingLWBP" readonly="" type="text" value=""/>
<small class="text-muted mt-1 d-block">Recorded: <span class="recordLastUpdated"></span></small>
</div>
</div>
<div class="col-md-6">
<div class="p-3 rounded border border-primary border-2 position-relative h-100">
<label class="form-label small text-primary text-uppercase fw-bold mb-1">Current Reading (KWh) *</label>
<input class="form-control form-control-lg border-0 shadow-none p-0 fs-5 font-monospace bg-transparent" id="txtCurrentReadingLWBP" placeholder="Enter LWBP..." type="number" value=""/>
<i class="bi bi-keyboard position-absolute top-50 end-0 translate-middle-y me-3 text-muted"></i>
</div>
</div>
<div class="col-md-6">
<div class="bg-light p-3 rounded border h-100">
<label class="form-label small text-muted text-uppercase fw-bold mb-1">Raw Usage</label>
<div class="d-flex align-items-baseline gap-1">
<span class="fs-5 fw-bold font-monospace" id="lblUsageLWBP">-</span>
<small class="text-muted">KWh</small>
</div>
</div>
</div>
<div class="col-md-6">
<div class="bg-light p-3 rounded border h-100">
<label class="form-label small text-muted text-uppercase fw-bold mb-1">Actual Usage (x Factor)</label>
<div class="d-flex align-items-baseline gap-1 text-primary">
<span class="fs-5 fw-bold font-monospace" id="lblActualUsageLWBP">-</span>
<small>KWh</small>
</div>
</div>
</div>
</div>
</div>
<hr class="my-4"/>

<!-- WBP Section -->
<div id="div_wbp">
<div class="mb-4">
<div class="d-flex align-items-center mb-3">
<span class="badge bg-warning text-dark me-2">WBP</span>
<h6 class="mb-0 fw-bold">Waktu Beban Puncak</h6>
</div>
<!-- WBP Rollover Alert -->
<div class="alert alert-danger d-none align-items-start gap-3 py-3 mb-3" id="alertRolloverWBP">
<i class="bi bi-exclamation-triangle-fill mt-1"></i>
<div class="flex-grow-1">
<h6 class="alert-heading fw-bold mb-1">Possible Rollover (WBP)</h6>
<p class="mb-0 small">Current reading is lower than previous. Verify if the meter rolled over.</p>
</div>
<button type="button" class="btn btn-danger btn-sm text-uppercase fw-bold" onclick="triggerRolloverModal('WBP')">Verify</button>
</div>
<div class="row g-3">
<div class="col-md-6">
<div class="bg-light p-3 rounded border">
<label class="form-label small text-muted text-uppercase fw-bold mb-1">Previous Reading (KWh)</label>
<input class="form-control-plaintext fs-5 font-monospace p-0" id="txtPrevReadingWBP" readonly="" type="text" value=""/>
<small class="text-muted mt-1 d-block">Recorded: <span class="recordLastUpdated"></span></small>
</div>
</div>
<div class="col-md-6">
<div class="p-3 rounded border border-primary border-2 position-relative h-100">
<label class="form-label small text-primary text-uppercase fw-bold mb-1">Current Reading (KWh) *</label>
<input class="form-control form-control-lg border-0 shadow-none p-0 fs-5 font-monospace bg-transparent" id="txtCurrentReadingWBP" placeholder="Enter WBP..." type="number" value=""/>
<i class="bi bi-keyboard position-absolute top-50 end-0 translate-middle-y me-3 text-muted"></i>
</div>
</div>
<div class="col-md-6">
<div class="bg-light p-3 rounded border h-100">
<label class="form-label small text-muted text-uppercase fw-bold mb-1">Raw Usage</label>
<div class="d-flex align-items-baseline gap-1">
<span class="fs-5 fw-bold font-monospace" id="lblUsageWBP">-</span>
<small class="text-muted">KWh</small>
</div>
</div>
</div>
<div class="col-md-6">
<div class="bg-light p-3 rounded border h-100">
<label class="form-label small text-muted text-uppercase fw-bold mb-1">Actual Usage (x Factor)</label>
<div class="d-flex align-items-baseline gap-1 text-primary">
<span class="fs-5 fw-bold font-monospace" id="lblActualUsageWBP">-</span>
<small>KWh</small>
</div>
</div>
</div>
</div>
</div>
</div>

<div id="div_singleMeter" style="display:none;">
<div class="mb-4">
<!-- LWBP Rollover Alert -->
<div class="alert alert-danger d-none align-items-start gap-3 py-3 mb-3" id="alertRollover">
<i class="bi bi-exclamation-triangle-fill mt-1"></i>
<div class="flex-grow-1">
<h6 class="alert-heading fw-bold mb-1">Possible Rollover</h6>
<p class="mb-0 small">Current reading is lower than previous. Verify if the meter rolled over.</p>
</div>
<button type="button" class="btn btn-danger btn-sm text-uppercase fw-bold" onclick="triggerRolloverModal('REG')">Verify</button>
</div>
<div class="row g-3">
<div class="col-md-6">
<div class="bg-light p-3 rounded border">
<label class="form-label small text-muted text-uppercase fw-bold mb-1">Previous Reading</label>
<input class="form-control-plaintext fs-5 font-monospace p-0" id="txtPrevReading" readonly="" type="text" value=""/>
<small class="text-muted mt-1 d-block">Recorded: <span class="recordLastUpdated"></span></small>
</div>
</div>
<div class="col-md-6">
<div class="p-3 rounded border border-primary border-2 position-relative h-100">
<label class="form-label small text-primary text-uppercase fw-bold mb-1">Current Reading *</label>
<input class="form-control form-control-lg border-0 shadow-none p-0 fs-5 font-monospace bg-transparent" id="txtCurrentReading" placeholder="Enter ..." type="number" value=""/>
<i class="bi bi-keyboard position-absolute top-50 end-0 translate-middle-y me-3 text-muted"></i>
</div>
</div>
<div class="col-md-6">
<div class="bg-light p-3 rounded border h-100">
<label class="form-label small text-muted text-uppercase fw-bold mb-1">Raw Usage</label>
<div class="d-flex align-items-baseline gap-1">
<span class="fs-5 fw-bold font-monospace" id="lblUsage">-</span>
</div>
</div>
</div>
<div class="col-md-6">
<div class="bg-light p-3 rounded border h-100">
<label class="form-label small text-muted text-uppercase fw-bold mb-1">Actual Usage (x Factor)</label>
<div class="d-flex align-items-baseline gap-1 text-primary">
<span class="fs-5 fw-bold font-monospace" id="lblActualUsage">-</span>
</div>
</div>
</div>
</div>
</div>
</div>
<!--<div class="mb-4">
<div class="d-flex align-items-center mb-3">
<h6 class="mb-0 fw-bold">Remark & Photo Evidence</h6>
</div>
</div>-->
<div class="row g-3 align-items-stretch">
<div class="col-lg-4 d-flex"><div class="bg-light p-2 rounded border w-100">
<label class="form-label small text-primary text-uppercase fw-bold mb-1">Remark</label>
<textarea id="txtRemarks" class="form-control" rows="5" maxlength="500" placeholder="Optional remark..."></textarea>
</div></div>
<div class="col-lg-8"><div class="row g-2">
<div class="col-sm-6"><div class="bg-light p-2 rounded border h-100">
<label class="form-label small text-primary text-uppercase fw-bold mb-2">Before Photo <span class="text-muted fw-normal">(Optional)</span></label>
<div id="photoPlaceholderBefore" class="photo-placeholder w-100 p-2 rounded"><img id="imgMeterPhotoBefore" class="rounded" style="display:none;" alt="Before meter photo"><i class="bi bi-camera fs-1 text-muted"></i><span class="text-muted small">Tap to capture BEFORE</span><button id="btnRetakePhotoBefore" type="button" class="btn btn-sm btn-primary photo-retake" title="Retake Before Photo"><i class="bi bi-camera-fill"></i></button></div>
<input type="file" id="fileCameraBefore" accept="image/*" capture="environment">
</div></div>
<div class="col-sm-6"><div class="bg-light p-2 rounded border h-100">
<label class="form-label small text-primary text-uppercase fw-bold mb-2">After Photo <span class="text-muted fw-normal">(Optional)</span></label>
<div id="photoPlaceholderAfter" class="photo-placeholder w-100 p-2 rounded"><img id="imgMeterPhotoAfter" class="rounded" style="display:none;" alt="After meter photo"><i class="bi bi-camera fs-1 text-muted"></i><span class="text-muted small">Tap to capture AFTER</span><button id="btnRetakePhotoAfter" type="button" class="btn btn-sm btn-primary photo-retake" title="Retake After Photo"><i class="bi bi-camera-fill"></i></button></div>
<input type="file" id="fileCameraAfter" accept="image/*" capture="environment">
</div></div></div></div></div>

<%--<div class="mt-4">
<label class="form-label small text-muted text-uppercase fw-bold mb-1">Remarks / Notes</label>
<textarea class="form-control" id="txtRemarks" placeholder="Add any observations about meter condition..." rows="2" maxlength="500"></textarea>
</div>--%>

</div>
</div>
</div>
<%--<div class="col-xl-4 d-flex flex-column gap-4">
<!-- Photo Evidence Card -->
<div class="card border-0 shadow-sm h-100">
<div class="card-header bg-light d-flex justify-content-between align-items-center py-2">
<h6 class="mb-0 fw-bold d-flex align-items-center gap-2">
<i class="bi bi-camera text-primary"></i> Evidence
                        </h6>
<span class="text-danger small text-uppercase fw-bold">* Required</span>
</div>
<div class="card-body d-flex flex-column align-items-center justify-content-center min-vh-25">
<!-- Placeholder state -->
<div id="photoContainer" class="text-center">
<div class="photo-placeholder w-100 p-2 rounded d-flex flex-column align-items-center justify-content-center bg-light mb-3" id="photoPlaceholder">
<img id="imgMeterPhoto" style="display:none;" class="img-fluid rounded"/>
<i class="bi bi-camera fs-1 text-muted mb-2"></i>
<input type="file" id="fileCamera" accept="image/*" capture="environment" style="display:none;">
<span class="text-muted small text-center">Tap to capture meter reading</span>
</div>
</div>
<!-- Actions -->
<div class="w-100 d-flex gap-2 mt-auto">
<button type="button" class="btn btn-primary flex-grow-1 fw-bold d-flex align-items-center justify-content-center gap-2" id="btnTakePhoto">
	<i class="bi bi-camera-fill"></i> Take Photo
</button>
<button type="button" class="btn btn-outline-secondary d-flex align-items-center justify-content-center" disabled id="btnPreviewPhoto">
	<i class="bi bi-eye"></i>
</button>
</div>
</div>
</div>
</div>--%>

</div>


<!-- Desktop Sticky Footer Actions -->
<div class="desktop-footer d-none d-md-flex position-fixed bottom-0 right-0 bg-white border-top shadow-sm w-100 py-3 px-4 justify-content-end gap-2" style="right: 0; width: auto;">
<button type="button" class="btn btn-outline-secondary px-3 fw-semibold d-flex align-items-center gap-2" id="btnBackToListBottom">
    <i class="bi bi-arrow-left" aria-hidden="true"></i><span>Back to List</span>
</button>
<button type="button" class="btn btn-outline-danger px-3 fw-semibold d-flex align-items-center gap-2 d-none" id="btnDeleteMeterDraft">
    <i class="bi bi-trash3" aria-hidden="true"></i><span>Delete Draft</span>
</button>
<button type="button" class="btn btn-primary px-4 fw-semibold d-flex align-items-center gap-2" id="btnSaveBottom" disabled>
<i class="bi bi-save"></i> Save Draft
    </button>
</div>

</div>
<div class="modal fade" id="modalPhoto" tabindex="-1">
    <div class="modal-dialog modal-dialog-centered">
        <div class="modal-content">
            <div class="modal-header">
                <h5 class="modal-title">Meter Photo</h5>
                <button type="button" class="btn-close" data-bs-dismiss="modal"></button>
            </div>
            <div class="modal-body text-center p-3">
                <img id="imgPreviewPhoto" class="img-fluid rounded preview-photo-fit"/>
            </div>
        </div>
    </div>
</div>
<div class="modal fade" id="pnlBarcodeScan" tabindex="-1">
    <div class="modal-dialog modal-dialog-centered modal-fullscreen-sm-down meter-scanner-dialog">
        <div class="modal-content meter-scanner-content">
            <div class="modal-header">
                <div><div class="modal-title fw-bold">Scan Meter Barcode</div><small class="text-muted">Arahkan kamera ke barcode meter</small></div>
                <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button>
            </div>
            <div class="modal-body meter-scanner-body">
                <div id="barcodeReader" class="meter-barcode-reader" style="width:100%;min-height:320px;"></div>
                <div class="small text-muted text-center mt-3" id="barcodeScanHint">Menyiapkan kamera belakang...</div>
            </div>
        </div>
    </div>
</div>

<!-- Rollover Confirmation Modal -->
<div class="modal" id="modalRollover" style="background-color: rgba(0,0,0,0.5);" tabindex="-1">
<div class="modal-dialog modal-dialog-centered">
<div class="modal-content border-0 shadow">
<div class="modal-header bg-danger text-white border-bottom-0">
<h5 class="modal-title d-flex align-items-center gap-2 fw-bold">
<i class="bi bi-exclamation-triangle-fill"></i> Confirm Rollover
                </h5>
</div>
<div class="modal-body p-4">
<p class="mb-3">You entered <strong class="text-primary" id="modalEnding">0</strong> which is lower than the previous reading <strong id="modalBeginning">0</strong>.</p>
<p class="mb-4">Has this meter completed its cycle and rolled back to zero?</p>
<div class="bg-light p-3 rounded border mb-4">
<div class="d-flex justify-content-between mb-2">
<span class="text-muted small">Max Meter Digits:</span>
<span class="font-monospace" id="modalMaxVal">99999</span>
</div>
<div class="d-flex justify-content-between border-top pt-2">
<span class="fw-bold small">Calculated Rollover Usage:</span>
<span class="fw-bold text-primary font-monospace" id="modalCalcUsage">0</span>
</div>
</div>
<div class="d-flex justify-content-end gap-2">
<button class="btn btn-light border" onclick="closeRolloverModal(false)" type="button">No, Fix Entry</button>
<button class="btn btn-danger" onclick="closeRolloverModal(true)" type="button">Yes, Confirm Rollover</button>
</div>
</div>
</div>
</div>
</div>

<input type="hidden" id="hdnMeterNo"/>
<input type="hidden" id="hdnType"/>
<input type="hidden" id="hdnFlag"/>
<input type="hidden" id="hdnPeriod"/>
<input type="hidden" id="hdnStatus"/>

<!-- Floating list navigation: visible only while the meter grid is active. -->
<div id="meterScrollTools" style="z-index:999; position:fixed; display:none;">
    <a id="meter-lbtn_BackToTop"
       href="#"
       class="btn CUS-btn-PColor-3 CUS-lbtnBackTo shadow"
       role="button"
       aria-label="Scroll to top"
       title="Scroll to top"
       style="border-radius:25px;padding:9px 13px;opacity:0.8;bottom:72px;display:none;">
        <svg xmlns="http://www.w3.org/2000/svg" style="font-weight:bold;margin-bottom:3px;" width="18" height="18" fill="currentColor" class="bi bi-chevron-up" viewBox="0 0 16 16" aria-hidden="true">
            <path fill-rule="evenodd" d="M7.646 4.646a.5.5 0 0 1 .708 0l6 6a.5.5 0 0 1-.708.708L8 5.707l-5.646 5.647a.5.5 0 0 1-.708-.708l6-6z"/>
        </svg>
    </a>
    <a id="meter-lbtn_BackToBottom"
       href="#"
       class="btn CUS-btn-PColor-3 CUS-lbtnBackTo shadow"
       role="button"
       aria-label="Scroll to bottom"
       title="Scroll to bottom"
       style="border-radius:25px;padding:9px 13px;opacity:0.8;bottom:25px;display:none;">
        <svg xmlns="http://www.w3.org/2000/svg" style="font-weight:bold;margin-bottom:3px;" width="18" height="18" fill="currentColor" class="bi bi-chevron-down" viewBox="0 0 16 16" aria-hidden="true">
            <path fill-rule="evenodd" d="M1.646 4.646a.5.5 0 0 1 .708 0L8 10.293l5.646-5.647a.5.5 0 0 1 .708.708l-6 6a.5.5 0 0 1-.708 0l-6-6a.5.5 0 0 1 0-.708z"/>
        </svg>
    </a>
</div>

<asp:ScriptManager ID="ScriptManager1" runat="server" EnablePageMethods="true" />
<script type="text/javascript" src="../JSCus/meterreading.js"></script>
<script type="text/javascript" src="../JSCus/html5-qrcode.min.js"></script>
</asp:Content>
