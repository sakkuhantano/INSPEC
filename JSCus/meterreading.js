// let lblFactor = null;
// const lblMaxDigits = document.getElementById('lblMaxDigits');
let companyId = "";
let locationId = "";
let currentType = "";
let currentMeter = null;
let currentMeterFormSnapshot = null;
let currentMeterIndex = -1;
let currentSort = "MeterNo";
let formDirty = false;
//====================================================
// GLOBAL STATE
//====================================================
let meterList = [];
let filteredMeter = [];
let currentPage = 1;
const pageSize = 20;
let currentKeyword = "";
let currentStatus = "";
let currentPhotoBeforeBlob = null;
let currentPhotoBeforeFileName = "";
let currentPhotoAfterBlob = null;
let currentPhotoAfterFileName = "";
let currentPhotoBeforeUrl = null;
let currentPhotoAfterUrl = null;
let isDetailMode = false;
let highlightedMeter=-1;
let sortAsc=true;
let lastOpenedMeter=null;
let isProcessingBarcode = false;
let scannerSession = 0;
let isScannerActive = false;
let meterScrollToolsScheduled = false;
// let html5QrCode=null;

function getMeterListItem(meterNo) {
    const target = String(meterNo == null ? "" : meterNo).trim();
    if (!target)
        return $();

    const matchesMeter = function () {
        return String($(this).attr("data-meter") || "").trim() === target;
    };

    // Desktop table rows and mobile cards are rendered separately. Prefer the
    // currently visible representation, but retain a fallback during transitions.
    const matches = $("#tblMeterBody .meter-row, #mobileMeterCards .mobile-meter-card")
        .filter(matchesMeter);
    const visibleMatch = matches.filter(":visible").first();
    return visibleMatch.length ? visibleMatch : matches.first();
}
let meterHighlightTimer = null;
function highlightMeterListItem(item) {
    if (!item || !item.length)
        return;

    $("#tblMeterBody .meter-row, #mobileMeterCards .mobile-meter-card")
        .removeClass("table-primary flash-row meter-return-highlight");

    if (meterHighlightTimer)
        clearTimeout(meterHighlightTimer);

    item.addClass("table-primary flash-row meter-return-highlight meter-return-blink");

    // Use an inline tint as a reliable fallback against Bootstrap table styles.
    if (item.is("tr"))
        item.children("td").css("background-color", "rgba(8,127,128,.22)");
    else
        item.css("background-color", "rgba(8,127,128,.16)");

    meterHighlightTimer = setTimeout(function () {
        item.removeClass("table-primary flash-row meter-return-highlight meter-return-blink");
        if (item.is("tr"))
            item.children("td").css("background-color", "");
        else
            item.css("background-color", "");
        meterHighlightTimer = null;
    }, 5000);
}
function alignReturnedMeterRow(item) {
    const element = item && item.jquery ? item[0] : item;
    if (!element || !document.documentElement.contains(element))
        return;

    const topPager = $("#pnlMeterList .meter-pagination-toolbar-top:visible").first();
    const scrollRoot = document.scrollingElement || document.documentElement;

    const getTargetViewportTop = function () {
        const navigationBottom = getVisibleStickyTopInset();
        if (!topPager.length)
            return navigationBottom + 8;

        const pagerElement = topPager[0];
        const pagerRect = pagerElement.getBoundingClientRect();
        const pagerStyle = window.getComputedStyle(pagerElement);
        const stickyTop = parseFloat(pagerStyle.top);
        const configuredStickyTop = isFinite(stickyTop)
            ? Math.max(navigationBottom, stickyTop)
            : navigationBottom;
        const isPinned = pagerStyle.position === "sticky" &&
            isFinite(stickyTop) && pagerRect.top <= stickyTop + 3;

        // Once pinned, use the actual bottom edge. Before it pins, calculate
        // where that edge will be after the page scrolls to the selected row.
        return isPinned
            ? Math.ceil(pagerRect.bottom + 8)
            : Math.ceil(configuredStickyTop + topPager.outerHeight(true) + 8);
    };

    const align = function () {
        if (!document.documentElement.contains(element))
            return;

        const rowTop = element.getBoundingClientRect().top;
        const targetTop = getTargetViewportTop();
        const delta = rowTop - targetTop;
        if (Math.abs(delta) < 2)
            return;

        // Scroll the document itself, rather than scrollIntoView(). The latter
        // can choose the table-responsive ancestor and leave the row underneath
        // the sticky pager on some desktop/mobile browser layouts.
        const currentTop = window.pageYOffset ||
            scrollRoot.scrollTop ||
            document.body.scrollTop || 0;
        const viewportHeight = window.innerHeight ||
            document.documentElement.clientHeight || 0;
        const maxTop = Math.max(0, scrollRoot.scrollHeight - viewportHeight);
        const nextTop = Math.min(maxTop, Math.max(0, currentTop + delta));

        scrollRoot.scrollTop = nextTop;
        if (document.body)
            document.body.scrollTop = nextTop;
        window.scrollTo(window.pageXOffset || 0, nextTop);
    };

    // The first pass moves the row below the pager's final sticky position.
    // The following frames correct against its actual pinned viewport position.
    align();
    if (window.requestAnimationFrame) {
        window.requestAnimationFrame(function () {
            align();
            window.requestAnimationFrame(align);
        });
    } else {
        window.setTimeout(align, 80);
    }
}
function highlightLastOpenedMeter() {
    if (!lastOpenedMeter)
        return;

    const item = getMeterListItem(lastOpenedMeter);
    if (!item.length || !item.is(":visible"))
        return;

    // Keep the selected meter below both the sticky navigation and the sticky top pager.
    alignReturnedMeterRow(item);
    highlightMeterListItem(item);
}
function resetMeterListViewport() {
    // The filters and record badges are located above the grid. Returning from
    // the detail form must restore the page to that header area, not the last
    // scroll position used inside the form.
    const scrollRoot = document.scrollingElement || document.documentElement;

    $(scrollRoot).stop(true);
    if (document.body)
        $(document.body).stop(true);

    scrollRoot.scrollTop = 0;
    document.documentElement.scrollTop = 0;
    if (document.body)
        document.body.scrollTop = 0;

    // Keep the legacy scroll API for older Android/Chrome WebViews.
    window.scrollTo(0, 0);
    scheduleMeterScrollToolsUpdate();
}

function showListMode() {
    isDetailMode = false;
    document.body.classList.remove("meter-detail-active");
    $("#pnlMeterList").show();
    $("#pnlMeterDetail").hide();
    showPageSticky(true);

    if (!lastOpenedMeter)
        return;

    // Let the list and sticky master header finish their visibility/layout
    // updates before measuring the selected row.
    const restoreSelectedMeter = function () {
        // Recalculate after the sticky page shell has been made visible.
        syncMeterStickyHeaderOffset();
        window.requestAnimationFrame(function () {
            window.requestAnimationFrame(highlightLastOpenedMeter);
        });
    };
    if (window.requestAnimationFrame)
        restoreSelectedMeter();
    else
        window.setTimeout(restoreSelectedMeter, 60);
}

function showDetailMode() {
    isDetailMode = true;
    document.body.classList.add("meter-detail-active");
    $("#pnlMeterList").hide();
    $("#pnlMeterDetail").show();
    showPageSticky(false);
    $("#meterScrollTools").hide();
}

function parseMeterPeriod(value) {
    if (value === null || value === undefined || value === "")
        return null;

    if (value instanceof Date)
        return isNaN(value.getTime()) ? null : value;

    if (typeof value === "number") {
        const numericDate = new Date(value);
        return isNaN(numericDate.getTime()) ? null : numericDate;
    }

    const raw = String(value).trim();
    if (!raw)
        return null;

    // ASP.NET JSON date: /Date(1764547200000)/
    const msMatch = raw.match(/^\\?\/?Date\((-?\d+)(?:[+-]\d+)?\)\\?\/?$/i);
    if (msMatch) {
        const msDate = new Date(Number(msMatch[1]));
        return isNaN(msDate.getTime()) ? null : msDate;
    }

    // The server's ActivePeriod is yyyy-MM-dd. Parse the calendar date
    // directly so it is not mistaken for a millisecond timestamp.
    const isoDateMatch = raw.match(/^(\d{4})[-/](\d{1,2})[-/](\d{1,2})(?:$|[T\s])/);
    if (isoDateMatch) {
        const calendarDate = new Date(
            Number(isoDateMatch[1]),
            Number(isoDateMatch[2]) - 1,
            Number(isoDateMatch[3])
        );
        return isNaN(calendarDate.getTime()) ? null : calendarDate;
    }

    if (/^-?\d{10,13}$/.test(raw)) {
        const numericValue = Number(raw);
        const timestamp = raw.replace("-", "").length <= 10
            ? numericValue * 1000
            : numericValue;
        const timestampDate = new Date(timestamp);
        return isNaN(timestampDate.getTime()) ? null : timestampDate;
    }

    const parsedDate = new Date(raw);
    return isNaN(parsedDate.getTime()) ? null : parsedDate;
}
function meterPeriodIsoDate(date) {
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, "0");
    const day = String(date.getDate()).padStart(2, "0");
    return year + "-" + month + "-" + day;
}
function meterPeriodLabel(date) {
    const months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
    return String(date.getDate()).padStart(2, "0") + "-" +
        months[date.getMonth()] + "-" + date.getFullYear();
}
function refreshMeterPeriodDisplay(rows) {
    const loginData = getLoginData() || {};
    let bestDate = parseMeterPeriod(loginData.lastMeterPeriod);
    let bestFromLocal = false;

    (rows || []).forEach(function (meter) {
        const localDate = parseMeterPeriod(meter && meter.Period);
        if (localDate && (!bestDate || localDate.getTime() > bestDate.getTime())) {
            bestDate = localDate;
            bestFromLocal = true;
        }
    });

    ddlPeriod.innerHTML = "";
    const option = document.createElement("option");
    if (!bestDate) {
        option.value = "";
        option.textContent = "Period unavailable";
    } else {
        option.value = meterPeriodIsoDate(bestDate);
        option.textContent = meterPeriodLabel(bestDate);

        // Restore a missing/stale login cache from the period already stored
        // with the local meter records. Do not overwrite a newer server value.
        if (bestFromLocal && typeof setLoginData === "function") {
            loginData.lastMeterPeriod = option.value;
            setLoginData(loginData);
        }
    }
    ddlPeriod.appendChild(option);
}

// State management for multiple inputs
const readingState = {
    'LWBP': {
        txtPrev: document.getElementById('txtPrevReadingLWBP'),
        txtCurr: document.getElementById('txtCurrentReadingLWBP'),
        lblUsage: document.getElementById('lblUsageLWBP'),
        lblActual: document.getElementById('lblActualUsageLWBP'),
        alert: document.getElementById('alertRolloverLWBP'),
        isRolloverConfirmed: false
    },
    'WBP': {
        txtPrev: document.getElementById('txtPrevReadingWBP'),
        txtCurr: document.getElementById('txtCurrentReadingWBP'),
        lblUsage: document.getElementById('lblUsageWBP'),
        lblActual: document.getElementById('lblActualUsageWBP'),
        alert: document.getElementById('alertRolloverWBP'),
        isRolloverConfirmed: false
    },
    'REG': {
        txtPrev: document.getElementById('txtPrevReading'),
        txtCurr: document.getElementById('txtCurrentReading'),
        lblUsage: document.getElementById('lblUsage'),
        lblActual: document.getElementById('lblActualUsage'),
        alert: document.getElementById('alertRollover'),
        isRolloverConfirmed: false
    },
};

// Modal elements
const modal = document.getElementById('modalRollover');
const modalBeginning = document.getElementById('modalBeginning');
const modalEnding = document.getElementById('modalEnding');
const modalCalcUsage = document.getElementById('modalCalcUsage');
const modalMaxVal = document.getElementById('modalMaxVal');

let activeType = null;

document.addEventListener("DOMContentLoaded",function () {
    currentType = getQueryString("type");
    if(!validatePageAccess(currentType))
        return;
    if (currentType === "WTR")
        currentType = "AIR";
    document.addEventListener("dbReady", async function () {
        // const dataMeter = await getOneByCompanyLocation(companyId, locationId);
        // if (dataMeter && dataMeter.Period) {
        //     ddlPeriod.innerHTML = `<option value="${formatPeriodeTeks(dataMeter.Period)}" selected>${formatPeriodeTeks(dataMeter.Period)}</option>`;
        // } else {
        //     ddlPeriod.innerHTML = `<option value=""></option>`;
        // }
        const loginData = getLoginData() || {};
        [companyId, locationId] = String(loginData.curcompany || "").split(";");
        ddlPeriod.disabled = true;
        syncMeterStickyHeaderOffset();
        await loadMeterList();
    }, { once:true });
    // Add event listeners for both inputs
    readingState['LWBP'].txtCurr.addEventListener('input', () => calculateUsage('LWBP'));
    readingState['WBP'].txtCurr.addEventListener('input', () => calculateUsage('WBP'));
    readingState['REG'].txtCurr.addEventListener('input', () => calculateUsage('REG'));
    refreshPageTitle();
    resetForm();
    // showListMode();
});
function syncMeterStickyHeaderOffset() {
    const header = document.getElementById("masterHeader");
    const topNavigation = header ? header.firstElementChild : null;
    const navigationHeight = topNavigation && topNavigation.getClientRects().length
        ? topNavigation.getBoundingClientRect().height
        : 0;
    const stickyHeaderHeight = header && header.getClientRects().length
        ? header.getBoundingClientRect().height
        : navigationHeight;

    // Keep the legacy navigation-only variable unchanged for other page styles.
    document.documentElement.style.setProperty(
        "--meter-master-header-height",
        Math.ceil(navigationHeight) + "px"
    );

    // The complete master header is sticky and contains #pageStickyBar,
    // including Meter Reading's .meter-modern-shell title and filter controls.
    // The list pagination must stick below that entire visible shell.
    document.documentElement.style.setProperty(
        "--meter-list-pager-sticky-top",
        Math.ceil(stickyHeaderHeight) + "px"
    );
    return Math.ceil(stickyHeaderHeight);
}
function getVisibleStickyTopInset() {
    const masterHeader = document.getElementById("masterHeader");
    if (!masterHeader || !masterHeader.getClientRects().length)
        return 0;

    // #masterHeader itself is position:sticky. Its bottom edge therefore
    // includes the visible Meter modern shell inside #pageStickyBar.
    const rect = masterHeader.getBoundingClientRect();
    if (rect.height <= 0 || rect.bottom <= 0 || rect.top > 2)
        return 0;

    return Math.ceil(rect.bottom);
}
function scrollToMeterRow(row, duration) {
    const element = row && row.jquery ? row[0] : row;
    if (!element || !document.documentElement.contains(element))
        return;

    const rect = element.getBoundingClientRect();
    const targetViewportTop = getVisibleStickyTopInset() + 12;
    const delta = rect.top - targetViewportTop;

    // Avoid tiny corrective animations while preserving an exact top alignment.
    if (Math.abs(delta) < 4)
        return;

    const scrollRoot = document.scrollingElement || document.documentElement;
    const currentTop = window.pageYOffset ||
        document.documentElement.scrollTop ||
        document.body.scrollTop || 0;
    const maxTop = Math.max(0, scrollRoot.scrollHeight - window.innerHeight);
    const targetTop = Math.min(maxTop, Math.max(0, currentTop + delta));

    $("html, body").stop(true).animate({
        scrollTop: targetTop
    }, duration == null ? 260 : duration);
}
function scrollToListTop(duration) {
    // The pagination toolbar sits above the grid. Align it below the sticky
    // master header when returning from detail so its page buttons stay visible.
    const topPager = $("#pnlMeterList .meter-pagination-toolbar-top:visible").first();
    if (topPager.length) {
        scrollToMeterRow(topPager, duration == null ? 220 : duration);
        return;
    }

    const desktopFirst = $("#tblMeterBody .meter-row:visible").first();
    if (desktopFirst.length) {
        scrollToMeterRow(desktopFirst, duration);
        return;
    }

    const mobileFirst = $("#mobileMeterCards .mobile-meter-card:visible").first();
    if (mobileFirst.length) {
        scrollToMeterRow(mobileFirst, duration);
        return;
    }

    const emptyState = $("#divNoMeter:visible");
    if (emptyState.length)
        scrollToMeterRow(emptyState, duration);
}
function updateMeterScrollTools() {
    const tools = document.getElementById("meterScrollTools");
    if (!tools)
        return;

    if (isDetailMode || !$("#pnlMeterList").is(":visible")) {
        tools.style.display = "none";
        return;
    }

    tools.style.display = "block";

    const scrollRoot = document.scrollingElement || document.documentElement;
    const scrollTop = Math.max(0, scrollRoot.scrollTop || window.pageYOffset || 0);
    const viewportHeight = window.innerHeight || document.documentElement.clientHeight || 0;
    const documentHeight = Math.max(
        scrollRoot.scrollHeight || 0,
        document.documentElement.scrollHeight || 0,
        document.body ? document.body.scrollHeight : 0
    );

    const topButton = document.getElementById("meter-lbtn_BackToTop");
    const bottomButton = document.getElementById("meter-lbtn_BackToBottom");

    if (topButton) {
        const showTop = scrollTop > 50;
        topButton.style.display = showTop ? "flex" : "none";
        topButton.setAttribute("aria-hidden", showTop ? "false" : "true");
        topButton.tabIndex = showTop ? 0 : -1;
    }

    if (bottomButton) {
        const canScrollDown = documentHeight > viewportHeight + 50;
        const isNearBottom = scrollTop + viewportHeight >= documentHeight - 50;
        const showBottom = canScrollDown && !isNearBottom;
        bottomButton.style.display = showBottom ? "flex" : "none";
        bottomButton.setAttribute("aria-hidden", showBottom ? "false" : "true");
        bottomButton.tabIndex = showBottom ? 0 : -1;
    }
}
function scheduleMeterScrollToolsUpdate() {
    if (meterScrollToolsScheduled)
        return;

    meterScrollToolsScheduled = true;
    const update = function () {
        meterScrollToolsScheduled = false;
        updateMeterScrollTools();
    };

    if (window.requestAnimationFrame)
        window.requestAnimationFrame(update);
    else
        window.setTimeout(update, 40);
}
function scrollMeterListTo(edge) {
    const scrollRoot = document.scrollingElement || document.documentElement;
    const viewportHeight = window.innerHeight || document.documentElement.clientHeight || 0;
    const maxScroll = Math.max(0, scrollRoot.scrollHeight - viewportHeight);
    const target = edge === "bottom" ? maxScroll : 0;

    $(scrollRoot).stop(true).animate({ scrollTop: target }, 240, scheduleMeterScrollToolsUpdate);
}
$(window)
    .off("scroll.meterScrollTools resize.meterScrollTools")
    .on("scroll.meterScrollTools resize.meterScrollTools", scheduleMeterScrollToolsUpdate);

$("#meter-lbtn_BackToTop")
    .off("click.meterScrollTools")
    .on("click.meterScrollTools", function (e) {
        e.preventDefault();
        scrollMeterListTo("top");
    });
$("#meter-lbtn_BackToBottom")
    .off("click.meterScrollTools")
    .on("click.meterScrollTools", function (e) {
        e.preventDefault();
        scrollMeterListTo("bottom");
    });
function highlightCurrentRow() {
    if (highlightedMeter < 0)
        return;

    const meter = filteredMeter[highlightedMeter];
    if (!meter)
        return;

    const item = getMeterListItem(meter.MeterNo);
    if (!item.length || !item.is(":visible"))
        return;

    scrollToMeterRow(item);
    highlightMeterListItem(item);
}
function refreshMeterStatusBadge(status) {

    let css = "bg-secondary";
    let icon = "bi-question-circle";
    let text = status || "-";

    switch (status) {

        case "NEW":

            css = "bg-primary";
            icon = "bi-plus-circle";
            break;

        case "REOPENED":

            css = "bg-info text-dark";
            icon = "bi-arrow-counterclockwise";
            break;

        case "DRAFT":

            css = "bg-warning text-dark";
            icon = "bi-pencil-square";
            break;


        case "SYNCED":

            css = "bg-success";
            icon = "bi-cloud-check";
            break;

        case "ERROR":

            css = "bg-danger";
            icon = "bi-exclamation-triangle";
            break;

    }

    $("#lblStatus")
        .removeClass()
        .addClass("badge " + css)
        .html(
            '<i class="bi ' +
            icon +
            ' me-1"></i>' +
            text
        );

}
// function showScannerMode(){
//     $("#pnlMeterList").hide();
//     $("#pnlMeterDetail").hide();
//     $("#pnlBarcodeScan").show();
//     showPageSticky(false);
// }

function hideScannerMode(){
    isScannerActive = false;
    // invalidate semua callback scanner yang masih tertinggal
    scannerSession++;    
    $("#pnlBarcodeScan").hide();
    $("#pnlMeterList").show();
    showPageSticky(true);
    // await stopBarcode();
}
function renderMeterList() {
    const tbody = $("#tblMeterBody");

    tbody.empty();
    $("#mobileMeterCards").empty();
    highlightedMeter = -1;

    $("#lblRecordCount").text(filteredMeter.length + " Records");
    $("#lblTotalMeter").text(filteredMeter.length);

    if (filteredMeter.length == 0) {

        $("#divNoMeter").show();
        renderPager();
        scheduleMeterScrollToolsUpdate();
        return;

    }

    $("#divNoMeter").hide();

    //------------------------------------------------
    // paging
    //------------------------------------------------

    const start = (currentPage - 1) * pageSize;
    const end = Math.min(start + pageSize, filteredMeter.length);

    const mobileCards = $("#mobileMeterCards");
    mobileCards.empty();
    for (let i = start; i < end; i++) {
        const m = filteredMeter[i];
        tbody.append(buildMeterRow(m, i));
        mobileCards.append(buildMobileMeterCard(m, i));
    }
    renderPager();
    scheduleMeterScrollToolsUpdate();
    highlightedMeter=
        filteredMeter.length
            ?0
            :-1;

    // highlightCurrentRow();    
}
function renderPager() {
    const totalPage = Math.ceil(filteredMeter.length / pageSize);
    const pager = $("#meterPagerTop");

    pager.empty();
    $("#meterStickyPagination").toggle(totalPage > 1);
    $("#txtMeterGoToPageTop")
        .attr("min", 1)
        .attr("max", totalPage)
        .val(totalPage > 0 ? currentPage : "")
        .removeClass("is-invalid")
        .attr("aria-invalid", "false");
    $("#meterPageCountTop").text(totalPage > 1 ? "of " + totalPage : "");
    $(".meter-go-to-page").toggle(totalPage > 1);

    if (totalPage <= 1)
        return;

    function add(page, text, active, disabled) {
        pager.append(`
<li class="page-item ${active ? "active" : ""} ${disabled ? "disabled" : ""}">
    <a href="#"
       class="page-link meter-page"
       data-page="${page}">
        ${text}
    </a>
</li>`);
    }

    add(1, "«", false, currentPage === 1);
    add(currentPage - 1, "‹", false, currentPage === 1);

    const windowSize = 2;
    const startPage = Math.max(1, currentPage - windowSize);
    const endPage = Math.min(totalPage, currentPage + windowSize);

    if (startPage > 1) {
        add(1, "1", currentPage === 1, false);
        if (startPage > 2) {
            pager.append(`
<li class="page-item disabled">
    <span class="page-link">...</span>
</li>`);
        }
    }

    for (let i = startPage; i <= endPage; i++)
        add(i, i, i === currentPage, false);

    if (endPage < totalPage) {
        if (endPage < totalPage - 1) {
            pager.append(`
<li class="page-item disabled">
    <span class="page-link">...</span>
</li>`);
        }
        add(totalPage, totalPage, currentPage === totalPage, false);
    }

    add(currentPage + 1, "›", false, currentPage === totalPage);
    add(totalPage, "»", false, currentPage === totalPage);
}
function sortMeter(){
    meterList.sort(function(a,b){

        let x=a[currentSort]||"";
        let y=b[currentSort]||"";

        x=x.toString();
        y=y.toString();

        let r=x.localeCompare(y);

        return sortAsc ? r : -r;

    });
}

function buildMeterRow(m, index) {
const rowNo =
    (currentPage-1)*pageSize
    + index
    + 1;    
return `
<tr
    id="row_${m.MeterNo}"
    data-meter="${m.MeterNo}"
    class="meter-row">

<td class="text-center">

${rowNo}

</td>

<td>

<div class="fw-semibold">
${markKeyword(m.MeterNo)}
</div>

<div class="small text-muted">
${getReadingHtml(m)}
</div>

</td>

<td>

${m.RateGroup||"-"}

</td>

<td>

<div>${markKeyword(m.TenantName)}</div>

<div class="small text-muted">
${m.TenantID + ' ' + m.SuiteNo}
</div>

</td>

<td class="meter-status">

${getStatusBadgeHtml(m)}

</td>

</tr>
`;
}
function buildMobileMeterCard(m, index) {
    var tenantMeta = [m.TenantID, m.SuiteNo].filter(function (x) {
        return x != null && String(x).trim() !== "";
    }).join(" • ");
    var reading = getReadingHtml(m);
    return `
<div class="mobile-meter-card" data-meter="${m.MeterNo}" role="button" tabindex="0" aria-label="Open meter ${m.MeterNo}">
    <div class="mobile-meter-card-top">
        <div class="mobile-meter-identity">
            <span class="mobile-meter-kicker">METER ${index + 1}</span>
            <div class="mobile-meter-number">${markKeyword(m.MeterNo)}</div>
        </div>
        <div class="mobile-meter-status">${getStatusBadgeHtml(m)}</div>
    </div>
    <div class="mobile-meter-tenant">
        <div class="mobile-meter-tenant-name">${markKeyword(m.TenantName || "-")}</div>
        <div class="mobile-meter-tenant-meta">${tenantMeta || "Tenant / Suite not set"}</div>
    </div>
    <div class="mobile-meter-card-meta">
        <div><span>RATE GROUP</span><strong>${m.RateGroup || "-"}</strong></div>
        <div><span>READING</span><strong>${reading || "-"}</strong></div>
    </div>
    <div class="mobile-meter-card-foot"><span>Tap to enter reading</span><i class="bi bi-arrow-up-right-circle"></i></div>
</div>`;
}
function getStatusBadgeHtml(m){
    switch(m.Status){

        case "NEW":

            return `<span class="badge bg-primary">NEW</span>`;

        case "REOPENED":

            return `<span class="badge bg-info">REOPENED</span>`;

        case "DRAFT":

            return '<span class="badge bg-warning text-dark">DRAFT</span>';

        case "SYNCED":

            return '<span class="badge bg-success">SYNCED</span>';

        case "ERROR":
            return `
            <span
            class="badge bg-danger"
            title="${m.SyncErrorMessage||''}">
            ERROR
            </span>`;

        default:

            return '<span class="badge bg-secondary">-</span>';

    }
}
function getReadingHtml(m){

    if(m.Flag=="Y"){

        return `
LWBP : ${m.Ending1||"-"}<br>
WBP : ${m.Ending2||"-"}
`;

    }

    return m.Ending1 || "-";

}
function getSyncIconHtml(m){

    switch(m.Status){

        case "DRAFT":

            return '<i class="bi bi-cloud-upload text-warning"></i>';

        case "SYNCED":

            return '<i class="bi bi-cloud-check text-success"></i>';

        case "ERROR":

            return '<i class="bi bi-exclamation-triangle text-danger"></i>';

        default:

            return "";

    }

}
function refreshPageTitle() {
    let title="Meter Reading";
    switch(currentType){
        case "ELC":
            title="Electric Meter Reading";
            break;
        case "AIR":
            title="Water Meter Reading";
            break;
        case "GAS":
            title="Gas Meter Reading";
            break;
    }
    $("#pageTitle").text(title);
}
function getMeterMaxValue(beginning){
    const digits = Math.max(beginning.toString().length,1);
    return parseInt("9".repeat(digits));
}
function calculateUsage(type) {
    const state = readingState[type];

    const beginning =
        Number(state.txtPrev.value) || 0;

    // const ending =
    //     Number(state.txtCurr.value);
    const ending =
        state.txtCurr.value.trim()===""
            ? NaN
            : Number(state.txtCurr.value);

    const factor =
        Number(lblFactor.getAttribute("data-factor")) || 1;

    if(isNaN(ending)){

        state.lblUsage.textContent="0";
        state.lblActual.textContent="0";

        state.alert.classList.add("d-none");
        state.alert.classList.remove("d-flex");
        state.lblUsage.classList.remove("text-danger");

        state.isRolloverConfirmed=false;

        return;

    }

    //----------------------------------------
    // rollover belum confirm
    //----------------------------------------

    if(
        ending<beginning &&
        !state.isRolloverConfirmed
    ){

        state.alert.classList.remove("d-none");
        state.alert.classList.add("d-flex");

        state.lblUsage.textContent="???";
        state.lblActual.textContent="???";

        state.lblUsage.classList.add("text-danger");

        return;

    }

    state.alert.classList.add("d-none");
    state.alert.classList.remove("d-flex");

    const usage =
        calculateMeterUsage(
            beginning,
            ending
        );

    updateDisplay(
        state,
        usage,
        factor
    );
}

function updateDisplay(state, usage, factor) {
    state.lblUsage.classList.remove('text-danger');
    state.lblUsage.textContent = usage.toFixed(0);
    state.lblActual.textContent = (usage * factor).toFixed(2);
}

function triggerRolloverModal(type) {
    activeType = type;
    const state = readingState[type];
    const beginning = parseFloat(state.txtPrev.value) || 0;
    const ending = parseFloat(state.txtCurr.value) || 0;
    //const maxVal = parseFloat(lblMaxDigits.getAttribute('data-max')) || 99999;
    const maxVal = getMeterMaxValue(beginning);
        
    modalBeginning.textContent = beginning;
    modalEnding.textContent = ending;
    modalMaxVal.textContent = maxVal;
        
    const calcUsage = (maxVal - beginning + 1) + ending;
    modalCalcUsage.textContent = calcUsage;
        
    modal.style.display = 'block';
}

function closeRolloverModal(confirmed) {
    modal.style.display = 'none';
    if (activeType) {
        if (confirmed) {
            readingState[activeType].isRolloverConfirmed = true;
            calculateUsage(activeType);
        } else {
            readingState[activeType].txtCurr.value = '';
            readingState[activeType].txtCurr.focus();
            calculateUsage(activeType);
        }
    }
}


function validatePageAccess(type) {
    if (
        (type === "ELC" && !hasAuthorizedMenu(20041)) ||
        (type === "WTR" && !hasAuthorizedMenu(20042)) ||
        (type === "GAS" && !hasAuthorizedMenu(20043)) ||
        !["ELC", "WTR", "GAS"].includes(type)
       ) {
        showToast(
            "Invalid page mode.",
            "warning"
        );
        setTimeout(function () {
            window.location.href =
                "dashboard.aspx";
        }, 1000);
        return false;
    }
    return true;
}

function resetForm() {
    clearDirty(); currentMeter = null;
    refreshDeleteMeterDraftButton();
    currentPhotoBeforeBlob = null; currentPhotoBeforeFileName = "";
    currentPhotoAfterBlob = null; currentPhotoAfterFileName = "";
    currentMeterIndex = -1;
    ["Before", "After"].forEach(function(slot) {
        $("#imgMeterPhoto" + slot).hide().attr("src", "");
        $("#photoPlaceholder" + slot).find("i,span").show();
        $("#btnRetakePhoto" + slot).hide();
    });
    refreshPhotoUI();
    $("#btnPreviewPhoto").prop("disabled", true);
    hdnMeterNo.value = ""; hdnFlag.value = ""; hdnType.value = "";
    lblMeterNo.textContent = "-"; lblTenantId.textContent = "-"; lblTenantName.textContent = "-";
    lblSuite.textContent = "-"; lblFactor.textContent = "-"; lblRateGroup.textContent = "-";
    $(".recordLastUpdated").text("-"); refreshMeterStatusBadge();
    txtPrevReadingLWBP.value = ""; txtCurrentReadingLWBP.value = "";
    txtPrevReadingWBP.value = ""; txtCurrentReadingWBP.value = "";
    txtPrevReading.value = ""; txtCurrentReading.value = "";
    lblUsageLWBP.textContent = "-"; lblActualUsageLWBP.textContent = "-";
    lblUsageWBP.textContent = "-"; lblActualUsageWBP.textContent = "-";
    lblUsage.textContent = "-"; lblActualUsage.textContent = "-";
    txtRemarks.value = "";
    readingState.LWBP.isRolloverConfirmed = false; readingState.WBP.isRolloverConfirmed = false;
    btnSaveBottom.disabled = true;
    currentMeterFormSnapshot = null;
    if (currentPhotoBeforeUrl) { URL.revokeObjectURL(currentPhotoBeforeUrl); currentPhotoBeforeUrl = null; }
    if (currentPhotoAfterUrl) { URL.revokeObjectURL(currentPhotoAfterUrl); currentPhotoAfterUrl = null; }
    setDetailReadOnly(false);
}
async function loadMeterList(resetPage = true) {
    $("#divLoadingMeter").show();
    $("#divNoMeter").hide();
    try {
        meterList = await getMeterList();
        refreshMeterPeriodDisplay(meterList);
        if (resetPage)
            currentPage = 1;

        // Reapply the active search/status filters after returning from detail.
        // Keep the selected page when possible so the last-opened item remains
        // in the rendered grid instead of silently jumping back to page one.
        applyFilter(!resetPage);
    }
    finally {
        $("#divLoadingMeter").hide();
    }
}
function applyFilter(preservePage) {

    const keyword =
        currentKeyword.trim().toLowerCase();

    filteredMeter = meterList.filter(function (m) {

        //---------------------------------
        // TYPE
        //---------------------------------

        if (m.Type != currentType)
            return false;

        //---------------------------------
        // STATUS
        //---------------------------------

        if (currentStatus != "") {

            if (m.Status != currentStatus)
                return false;

        }

        //---------------------------------
        // KEYWORD
        //---------------------------------

        if (keyword == "")
            return true;

        return (

            String(m.MeterNo == null ? "" : m.MeterNo)
                .toLowerCase()
                .indexOf(keyword) >= 0

            ||

            String(m.TenantID == null ? "" : m.TenantID)
                .toLowerCase()
                .indexOf(keyword) >= 0

            ||

            String(m.TenantName == null ? "" : m.TenantName)
                .toLowerCase()
                .indexOf(keyword) >= 0

            ||

            String(m.SuiteNo == null ? "" : m.SuiteNo)
                .toLowerCase()
                .indexOf(keyword) >= 0

        );

    });

    if (preservePage) {
        const totalPages = Math.ceil(filteredMeter.length / pageSize);
        currentPage = Math.min(
            Math.max(currentPage, 1),
            Math.max(totalPages, 1)
        );
    } else {
        currentPage = 1;
    }

    renderMeterList();
    refreshSummary();

}
async function getMeterList() {
    return new Promise((resolve, reject) => {
        let tx = db.transaction(["meter"], "readonly");
        let store = tx.objectStore("meter");
        let index = store.index("by_period");
        let range = IDBKeyRange.bound(
            [companyId, locationId],
            [companyId, locationId, []]
        );
        let req = index.getAll(range);
        req.onsuccess = function (e) {
            let rows = e.target.result || [];
            rows = rows.filter(function (x) {
                return x.Type == currentType;
            });            
            rows.sort(function (a, b) {
                return a.MeterNo.localeCompare(b.MeterNo);
            });
            resolve(rows);
        };
        req.onerror = function (e) {
            reject(e.target.error);
        };
    });
}
function refreshPhotoUI() {
    ["Before", "After"].forEach(function(slot) {
        const blob = slot === "Before" ? currentPhotoBeforeBlob : currentPhotoAfterBlob;
        const readOnly = isMeterReadOnly(currentMeter);
        $("#photoPlaceholder" + slot).toggleClass("clickable", !readOnly).css("cursor", readOnly ? "default" : "pointer");
        $("#btnRetakePhoto" + slot).toggle(!!blob && !readOnly);
    });
}
function openMeter(meterNo, fallbackMeter) {

    const meter = meterList.find(function (x) {

        return x.Type == currentType &&
               String(x.MeterNo).trim() ==
               String(meterNo).trim();

    }) || (fallbackMeter &&
        fallbackMeter.Type == currentType &&
        String(fallbackMeter.MeterNo).trim() == String(meterNo).trim()
            ? fallbackMeter
            : null);

    if (!meter)
        return false;

    resetForm();

    currentMeter = meter;
    lastOpenedMeter = String(meter.MeterNo);
    currentMeterFormSnapshot = {
        Remark: meter.Remark,
        Ending1: meter.Ending1,
        Ending2: meter.Ending2
    };

    bindMeterToForm(currentMeter);

    //------------------------------------
    // Meter status
    //------------------------------------

    const readOnly =
        isMeterReadOnly(currentMeter);

    if (
        currentMeter.Terminated === true ||
        String(currentMeter.Terminated || "")
            .trim()
            .toUpperCase() === "Y"
    ) {

        $("#btnSaveBottom").hide();

        showToast(
            "Meter has been terminated.",
            "warning"
        );

    }
    else {

        $("#btnSaveBottom").show();

    }

    //------------------------------------
    // Photo
    //------------------------------------

    refreshPhotoUI();

    //------------------------------------
    // Detail mode
    //------------------------------------

    showDetailMode();

    //------------------------------------
    // Apply readonly + save state
    //------------------------------------

    setDetailReadOnly(readOnly);

    refreshSaveButton();

    return true;
}
function focusAndSelect(ctrl, scrollViewportToTop) {
    if (!ctrl)
        return;

    setTimeout(function () {
        // Focus the input first. Some older browsers silently ignore the
        // preventScroll option, so use the same proven scroll-to-top routine
        // as the floating Scroll to Top button after focus has completed.
        ctrl.focus();

        if (ctrl.select)
            ctrl.select();

        if (scrollViewportToTop)
            scrollMeterListTo("top");

    }, 50);
}
function bindMeterToForm(meter) {
    lblMeterNo.textContent = meter.MeterNo;
    lblTenantId.textContent = meter.TenantID;
    lblTenantName.textContent = meter.TenantName;
    lblSuite.textContent = meter.SuiteNo;
    $('.recordLastUpdated').text(formatMsDate(meter.LastUpdate));
    // lblUpdateDate.textContent = formatMsDate(meter.LastUpdate);

    lblFactor.textContent = meter.MeterFactor;
    lblFactor.setAttribute("data-factor", meter.MeterFactor);

    lblRateGroup.textContent = meter.RateGroup;

    hdnMeterNo.value = meter.MeterNo;
    hdnType.value = meter.Type;
    hdnFlag.value = meter.Flag;

    txtRemarks.value = meter.Remark || "";
    txtRemarks.disabled = (currentMeter.Status === "SYNCED" ||
                           currentMeter.Terminated === "Y" ||
                           currentMeter.Terminated === true);

    //------------------------------------
    // STATUS
    //------------------------------------

    refreshMeterStatusBadge(meter.Status);
    refreshDeleteMeterDraftButton();

    //------------------------------------
    // PHOTO
    //------------------------------------

    // Backward compatibility: legacy single photo is mapped to BEFORE.
    currentPhotoBeforeBlob = meter.BlobBefore || meter.Blob || null;
    currentPhotoBeforeFileName = meter.FileNameBefore || meter.FileName || "";
    currentPhotoAfterBlob = meter.BlobAfter || null;
    currentPhotoAfterFileName = meter.FileNameAfter || "";
    if (currentPhotoBeforeBlob) setPhotoPreview(currentPhotoBeforeBlob, "Before");
    if (currentPhotoAfterBlob) setPhotoPreview(currentPhotoAfterBlob, "After");
    refreshPhotoUI();

    if (meter.Type === "ELC") {

        $("#div_lwbp").show();
        $("#div_singleMeter").hide();

        if (meter.Flag === "Y") {

            $("#div_wbp").show();

        }
        else {

            $("#div_wbp").hide();

        }
        txtPrevReadingLWBP.value = meter.Beginning1 || "";
        txtCurrentReadingLWBP.value = meter.Ending1 || "";

        txtPrevReadingWBP.value = meter.Beginning2 || "";
        txtCurrentReadingWBP.value = meter.Ending2 || "";

        calculateUsage("LWBP");
        calculateUsage("WBP");

    }
    else {

        $("#div_lwbp").hide();
        $("#div_wbp").hide();
        $("#div_singleMeter").show();

        txtPrevReading.value = meter.Beginning1 || "";
        txtCurrentReading.value = meter.Ending1 || "";

        calculateUsage("REG");
    }
    setTimeout(function () {
        if (meter.Type == "ELC") {
            focusAndSelect(txtCurrentReadingLWBP, true);
        }
        else {
            focusAndSelect(txtCurrentReading, true);
        }
    },100);
}
function refreshSaveButton() {
    refreshDeleteMeterDraftButton();

    if (!currentMeter) {

        btnSaveBottom.disabled = true;

        setDetailReadOnly(true);

        return;
    }

    //------------------------------------
    // Check readonly state
    //------------------------------------

    const readOnly =
        isMeterReadOnly(currentMeter);

    setDetailReadOnly(readOnly);

    //------------------------------------
    // Meter sudah tidak boleh diedit
    //------------------------------------

    if (readOnly) {

        btnSaveBottom.disabled = true;

        return;
    }

    //------------------------------------
    // Validasi input lengkap
    //------------------------------------

    let complete = false;

    if (currentMeter.Type === "ELC") {

        if (currentMeter.Flag === "Y") {

            complete =
                txtCurrentReadingLWBP.value.trim() !== "" &&
                txtCurrentReadingWBP.value.trim() !== "";

        }
        else {

            complete =
                txtCurrentReadingLWBP.value.trim() !== "";

        }

    }
    else {

        complete =
            txtCurrentReading.value.trim() !== "";

    }

    //------------------------------------
    // Enable Save
    //------------------------------------

    if (currentMeter.Status !== "NEW") {

        btnSaveBottom.disabled = false;

    }
    else {

        btnSaveBottom.disabled =
            !(formDirty && complete);

    }
}
function isMeterReadOnly(meter) {

    if (!meter)
        return true;

    const status =
        String(meter.Status || "")
            .trim()
            .toUpperCase();

    const terminated =
        meter.Terminated === true ||
        String(meter.Terminated || "")
            .trim()
            .toUpperCase() === "Y";

    return (
        status === "SYNCED" ||
        terminated
    );
}
function canDeleteLocalMeterDraft(meter) {
    if (!meter) return false;
    const status = String(meter.Status || "").trim().toUpperCase();
    return status === "DRAFT" ||
        (status === "ERROR" &&
         (meter.Terminated === true ||
          String(meter.SyncErrorCode || "").trim().toUpperCase() === "TERMINATED"));
}
function refreshDeleteMeterDraftButton() {
    const canDelete = canDeleteLocalMeterDraft(currentMeter);
    $("#btnDeleteMeterDraft").toggleClass("d-none", !canDelete);
    $("#pnlMeterDetail .meter-detail-actions").toggleClass("has-delete-draft", canDelete);
}
async function deleteLocalMeterDraft() {
    if (!canDeleteLocalMeterDraft(currentMeter)) {
        showToast("Delete Draft hanya tersedia untuk meter yang belum berhasil di-Sync.", "warning");
        return;
    }

    const record = currentMeter;
    const meterLabel = String(record.MeterNo || "");
    const message = "Hapus draft meter " + meterLabel +
        " beserta foto BEFORE/AFTER dari perangkat? Data ini belum tersimpan sebagai transaksi di server.";

    let confirmed = false;
    if (typeof showConfirmation === "function") {
        confirmed = await showConfirmation({
            title: "Hapus Draft Meter Reading",
            message: message,
            yesText: "Hapus Draft",
            noText: "Batal"
        });
    } else {
        confirmed = window.confirm(message);
    }
    if (!confirmed) return;

    const key = [
        record.CompanyID,
        record.LocationID,
        record.Type,
        record.MeterNo
    ];

    await new Promise((resolve, reject) => {
        const tx = db.transaction(["meter"], "readwrite");
        tx.objectStore("meter").delete(key);
        tx.oncomplete = resolve;
        tx.onerror = () => reject(tx.error || new Error("Gagal menghapus draft meter."));
        tx.onabort = () => reject(tx.error || new Error("Penghapusan draft meter dibatalkan."));
    });

    const isSameRecord = function (item) {
        return item &&
            String(item.CompanyID) === String(record.CompanyID) &&
            String(item.LocationID) === String(record.LocationID) &&
            String(item.Type) === String(record.Type) &&
            String(item.MeterNo) === String(record.MeterNo);
    };
    meterList = meterList.filter(item => !isSameRecord(item));
    filteredMeter = filteredMeter.filter(item => !isSameRecord(item));

    lastOpenedMeter = null;
    resetForm();
    showListMode();
    applyFilter();

    try {
        if (typeof updateTotalPendingSync === "function")
            await updateTotalPendingSync();
    } catch (error) {
        console.warn("Unable to refresh pending meter count after local delete:", error);
    }

    showToast("Draft meter " + meterLabel + " beserta fotonya sudah dihapus dari perangkat.", "success");
}
function updateCurrentMeter() {
    currentMeter.Remark = txtRemarks.value.trim();
    currentMeter.BlobBefore = currentPhotoBeforeBlob;
    currentMeter.FileNameBefore = currentPhotoBeforeFileName;
    currentMeter.BlobAfter = currentPhotoAfterBlob;
    currentMeter.FileNameAfter = currentPhotoAfterFileName;
    // Keep legacy single-photo fields aligned with BEFORE for older cached drafts.
    currentMeter.Blob = currentPhotoBeforeBlob;
    currentMeter.FileName = currentPhotoBeforeFileName;

    if (currentMeter.Type == "ELC") {
        currentMeter.Ending1 =
            txtCurrentReadingLWBP.value===""
                ? null
                : Number(txtCurrentReadingLWBP.value);
        if (currentMeter.Flag == "Y") {
            currentMeter.Ending2 =
                txtCurrentReadingWBP.value===""
                    ? null
                    : Number(txtCurrentReadingWBP.value);
            currentMeter.Usage2 =
                calculateMeterUsage(
                    currentMeter.Beginning2,
                    currentMeter.Ending2
                );
        }
        else {
            currentMeter.Usage2 = 0;
        }
    }
    else {
        currentMeter.Ending1 =
            txtCurrentReading.value===""
                ? null
                : Number(txtCurrentReading.value);
        currentMeter.Usage2 = 0;
    }
    currentMeter.Usage1 =
        calculateMeterUsage(
            currentMeter.Beginning1,
            currentMeter.Ending1
        );
}
function validateMeter() {

    if (!currentMeter) {
        showToast("No meter selected.", "warning");
        return false;
    }

    //------------------------------------------------
    // PHOTO
    //------------------------------------------------

    // if (!currentPhotoBeforeBlob) {
    //     showToast("Please capture meter photo.", "warning");
    //     document.getElementById("photoPlaceholder")
    //         .scrollIntoView({
    //             behavior:"smooth",
    //             block:"center"
    //         });        
    //     $("#photoPlaceholder").addClass("shake");
    //     setTimeout(function(){
    //         $("#photoPlaceholder").removeClass("shake");
    //     },2000);
    //     $("#photoPlaceholder").removeClass("shake");
    //     return false;
    // }

    //------------------------------------------------
    // READING
    //------------------------------------------------
    if (currentMeter.Type == "ELC") {

        if ($("#txtCurrentReadingLWBP").val().trim() == "") {

            showToast(
                "Please enter LWBP reading.",
                "warning"
            );

            focusAndSelect(txtCurrentReadingLWBP);

            return false;

        }

        if (
            currentMeter.Flag == "Y" &&
            $("#txtCurrentReadingWBP").val().trim() == ""
        ) {

            showToast(
                "Please enter WBP reading.",
                "warning"
            );

            focusAndSelect(txtCurrentReadingWBP);

            return false;

        }

        if(
            txtCurrentReadingLWBP.value <
            txtPrevReadingLWBP.value &&
            !readingState.LWBP.isRolloverConfirmed
        ){

            showToast(
                "Please confirm LWBP rollover.",
                "warning"
            );

            triggerRolloverModal("LWBP");

            return false;

        }        

        if(
            txtCurrentReadingWBP.value <
            txtPrevReadingWBP.value &&
            !readingState.WBP.isRolloverConfirmed
        ){

            showToast(
                "Please confirm WBP rollover.",
                "warning"
            );

            triggerRolloverModal("WBP");

            return false;

        }        

    }
    else {

        if ($("#txtCurrentReading").val().trim() == "") {

            showToast(
                "Please enter meter reading.",
                "warning"
            );

            focusAndSelect(txtCurrentReading);

            return false;

        }
        if(
            txtCurrentReading.value <
            txtPrevReading.value &&
            !readingState.REG.isRolloverConfirmed
        ){

            showToast(
                "Please confirm rollover.",
                "warning"
            );

            triggerRolloverModal("REG");

            return false;

        }

    }
    if(
        (txtRemarks || '').length >
        500
    ){
        showToast(
            "Remark max length is 500",
            "warning"
        );

        focusAndSelect(txtRemarks);

        return false;
    }
    return true;

}
function prepareStatusBeforeSave() {

    switch (currentMeter.Status) {

        case "NEW":
        case "REOPENED":
        case "SYNCED":
        case "ERROR":

            currentMeter.Status = "DRAFT";
            break;

        case "DRAFT":
            break;
    }

}
function updateListCache(meter) {

    const idx = meterList.findIndex(function (x) {

        return x.CompanyID == meter.CompanyID &&
               x.LocationID == meter.LocationID &&
               x.Type == meter.Type &&
               x.Period == meter.Period &&
               x.MeterNo == meter.MeterNo;

    });

    if (idx >= 0) {

        meterList[idx] = meter;

    }

}
function refreshCurrentRow(meter){
    const idx=filteredMeter.findIndex(function(x){
        return x.Type==meter.Type &&
               String(x.MeterNo).trim()==String(meter.MeterNo).trim();
    });    

    row.replaceWith(
        buildMeterRow(
            meter,
            idx
        )
    );
}
function markDirty() {
    if (!currentMeter)
        return;
    formDirty = true;
    refreshSaveButton();
    refreshDirtyIndicator();
}
function clearDirty() {
    formDirty = false;
    refreshDirtyIndicator();
}

function setPhotoPreview(blob, slot) {
    if (slot === "After") {
        if (currentPhotoAfterUrl) URL.revokeObjectURL(currentPhotoAfterUrl);
        currentPhotoAfterUrl = URL.createObjectURL(blob);
        $("#imgMeterPhotoAfter").attr("src", currentPhotoAfterUrl).show();
        $("#photoPlaceholderAfter").find("i,span").hide();
    } else {
        if (currentPhotoBeforeUrl) URL.revokeObjectURL(currentPhotoBeforeUrl);
        currentPhotoBeforeUrl = URL.createObjectURL(blob);
        $("#imgMeterPhotoBefore").attr("src", currentPhotoBeforeUrl).show();
        $("#photoPlaceholderBefore").find("i,span").hide();
    }
}
function refreshDirtyIndicator(){

    let title;

    switch(currentType){

        case "ELC":
            title="Electric Meter Reading";
            break;

        case "AIR":
            title="Water Meter Reading";
            break;

        case "GAS":
            title="Gas Meter Reading";
            break;

        default:
            title="Meter Reading";

    }

    if(formDirty)
        title+=" *";

    $("#pageTitle").text(title);

}
function refreshSummary(){

    let n=0;
    let d=0;
    let s=0;
    let e=0;

    filteredMeter.forEach(function(x){

        switch(x.Status){

            case "NEW":
                n++;
                break;

            case "DRAFT":
                d++;
                break;

            case "SYNCED":
                s++;
                break;

            case "ERROR":
                e++;
                break;

        }

    });

    $("#lblRecordCount").text(filteredMeter.length+" Records");
    $("#lblNewCount").text("NEW "+n);
    $("#lblDraftCount").text("DRAFT "+d);
    $("#lblSyncedCount").text("SYNCED "+s);
    $("#lblErrorCount").text("ERROR "+e);

}
function calculateMeterUsage(beginning, ending){
    beginning = Number(beginning) || 0;
    ending    = Number(ending) || 0;
    if(ending >= beginning){
        return ending - beginning;
    }
    const maxVal = getMeterMaxValue(beginning);
    return (maxVal - beginning + 1) + ending;
}
function setDetailReadOnly(readOnly) {

    $("#txtCurrentReading")
        .prop("readonly", readOnly);

    $("#txtCurrentReadingLWBP")
        .prop("readonly", readOnly);

    $("#txtCurrentReadingWBP")
        .prop("readonly", readOnly);

    $("#txtRemarks")
        .prop("readonly", readOnly);

    // Optional: photo tidak boleh diubah jika sudah SYNCED
    $('input[id^="fileCamera"]').prop("disabled", readOnly);
    $('[id^="btnRetakePhoto"]').prop("disabled", readOnly);
}
async function saveMeter() {
    if (!currentMeter)
        return;
    const latest = await getMeterByKey(
        currentMeter.CompanyID,
        currentMeter.LocationID,
        currentMeter.Type,
        currentMeter.MeterNo
    );
    if(
        latest &&
        latest.Status === "SYNCED"
    ){

        showToast(
            "Meter reading has already been synchronized.",
            "warning"
        );

        currentMeter.Status = "SYNCED";

        refreshMeterStatusBadge();

        refreshPhotoUI();

        refreshSaveButton();

        return;

    }    
    if(latest.Terminated){
        showToast(
            "This meter has been terminated.",
            "danger"
        );
        return;
    }

    btnSaveBottom.disabled = true;
    btnSaveBottom.innerHTML=
    `
    <span class="spinner-border spinner-border-sm"></span>
    Saving...
    `;
    try {

        //------------------------------------------------
        // VALIDASI
        //------------------------------------------------

        if (!validateMeter())
            return;

        //------------------------------------------------
        // COPY FORM -> OBJECT
        //------------------------------------------------

        const isRestoredAfterUTLDelete =
            String(currentMeter.SyncAction || "").toUpperCase() === "UTL1_DELETED";
        const originalEnding1 = currentMeter.Ending1;
        const originalEnding2 = currentMeter.Ending2;

        updateCurrentMeter();

        if (isRestoredAfterUTLDelete) {
            const normalizeReading = function (value) {
                if (value === null || value === undefined || String(value).trim() === "")
                    return "";
                const numeric = Number(value);
                return isNaN(numeric) ? String(value).trim() : String(numeric);
            };
            const ending1Changed =
                normalizeReading(currentMeter.Ending1) !== normalizeReading(originalEnding1);
            const ending2Changed =
                String(currentMeter.Flag || "").toUpperCase() === "Y" &&
                normalizeReading(currentMeter.Ending2) !== normalizeReading(originalEnding2);

            if (!ending1Changed && !ending2Changed) {
                showToast("Meter ini sudah dihapus dari UTL1. Ubah minimal satu angka ending, lalu Save Draft sebelum Sync ulang.", "warning");
                return;
            }

            // Explicitly saved correction is now allowed to enter the next upload cycle.
            currentMeter.SyncAction = "";
        }

        //------------------------------------------------
        // PREPARE STATUS
        //------------------------------------------------

        prepareStatusBeforeSave();

        //------------------------------------------------
        // UPDATE DATE
        //------------------------------------------------

        // currentMeter.UpdateDate =
        //     new Date().toISOString();

        //------------------------------------------------
        // SAVE INDEXEDDB
        //------------------------------------------------

        await putMeter(currentMeter);

        //------------------------------------------------
        // UPDATE CACHE
        //------------------------------------------------

        updateListCache(currentMeter);
        applyFilter();
        // filteredMeter = meterList.slice();
        // refreshCurrentRow(currentMeter);

        //------------------------------------------------
        // REFRESH DASHBOARD
        //------------------------------------------------

        // await refreshDashboardCounts();

        //------------------------------------------------
        // REFRESH SYNC BADGE
        //------------------------------------------------

        await updateTotalPendingSync();

        //------------------------------------------------
        // SUCCESS
        //------------------------------------------------

        showToast(
            "Meter reading saved.",
            "success"
        );

        //------------------------------------------------
        // RESET
        //------------------------------------------------

        resetForm();
        clearDirty();
        showListMode();

    }
    catch (ex) {

        console.error(ex);

        showToast(
            "Failed to save meter.",
            "danger"
        );

    }
    finally {

        btnSaveBottom.disabled = false;
        btnSaveBottom.innerHTML=`<i class="bi bi-save"></i> Save Draft`;
    }
}
function findAndOpenMeter(keyword){
    currentKeyword=keyword;
    $("#txtSearch").val(keyword);
    applyFilter();
}
function markKeyword(text){
    if(!currentKeyword)
        return text;

    return text.replace(

        new RegExp(

            currentKeyword.replace(/[.*+?^${}()|[\]\\]/g,"\\$&"),

            "ig"

        ),

        "<mark>$&</mark>"

    );
}
function getMetersByCompanyLocationType(
    companyId,
    locationId,
    type
) {
    return new Promise(function (resolve, reject) {
        const tx = db.transaction(
            ["meter"],
            "readonly"
        );
        const store =
            tx.objectStore("meter");
        const index =
            store.index("by_company_location_type");
        const range =
            IDBKeyRange.bound(
                [companyId, locationId, type],
                [companyId, locationId, type, []]
            );
        const req =
            index.getAll(range);
        req.onsuccess = function () {
            resolve(req.result || []);
        };
        req.onerror = function (e) {
            reject(e.target.error);
        };
    });
}
async function findMeterFromBarcode(code) {
    try {
        code = normalizeBarcode(code);
        if (!code) {
            hideScannerMode();
            return;
        }

        // Keep the list hidden while the scanned value is resolved. The old
        // flow showed the list before the IndexedDB lookup completed, allowing
        // the modal's hidden event to reveal it again after openMeter().
        $("#pnlMeterList").hide();
        $("#pnlMeterDetail").hide();
        showPageSticky(false);
        $("#meterScrollTools").hide();

        const type = currentType;
        const meters =
            await getMetersByCompanyLocationType(
                companyId,
                locationId,
                type
            );
        const meter =
            meters.find(function (x) {
                return getBarcodeNo(x.MeterNo)
                    .toUpperCase()
                    === code.toUpperCase();
            });
        if (!meter) {
            hideScannerMode();
            showToast(
                "Meter not found.",
                "warning"
            );
            return;
        }

        if (!openMeter(meter.MeterNo, meter)) {
            hideScannerMode();
            showToast(
                "Meter barcode was read, but its record could not be opened.",
                "warning"
            );
        }
    }
    catch (err) {
        hideScannerMode();
        console.error(
            "findMeterFromBarcode error:",
            err
        );
        showToast(
            "Failed to find meter.",
            "danger"
        );
    }
}
function normalizeBarcode(code){
    code=$.trim(code);
    if(code.indexOf("|")>0){
        return code.split("|").pop();
    }
    if(code.indexOf("=")>0){
        return code.split("=").pop();
    }
    return code;
}
async function processPhoto(file, slot) {
    try {
        const blob = await compressImage(file);
        const fileName = String(file.name || "meter-photo.jpg").replace(/\.\w+$/, ".jpg");
        if (slot === "After") { currentPhotoAfterBlob = blob; currentPhotoAfterFileName = fileName; }
        else { currentPhotoBeforeBlob = blob; currentPhotoBeforeFileName = fileName; }
        setPhotoPreview(blob, slot); refreshPhotoUI(); markDirty(); refreshSaveButton();
    } catch (ex) {
        console.error(ex);
        if (ex !== "Photo too large") showToast("Failed to process image.", "danger");
    }
}
// ------------------------------------
// EVENTS
// ------------------------------------
$("#ddlStatusFilter").off("change.meterStatus").on("change.meterStatus", function () {
    currentStatus = String($(this).val() || "");
    currentPage = 1;
    applyFilter(false);
});
function backToMeterList() {
    function returnToList() {
        resetForm();
        loadMeterList(false).then(function () {
            showListMode();
        }).catch(function (err) {
            console.error("backToMeterList error:", err);
            showToast("Failed to load meter list.", "danger");
        });
    }

    if (!formDirty) {
        returnToList();
        return;
    }

    showConfirmation({
        title: "Unsave changes",
        message: "Discard unsaved changes and return to the meter list?",
        yesText: "Discard & Back"
    }).then(function (ok) {
        if (ok)
            returnToList();
    }).catch(function (err) {
        console.error("backToMeterList confirmation error:", err);
    });
}
$("#btnBackToList, #btnBackToListBottom")
    .off("click.meterBack")
    .on("click.meterBack", backToMeterList);
$("#tblMeterBody").off("click",".meter-row").on("click",".meter-row",function(){
    openMeter($(this).data("meter"));
});
$("#mobileMeterCards").off("click", ".mobile-meter-card").on("click", ".mobile-meter-card", function () {
    openMeter($(this).data("meter"));
});
$("#mobileMeterCards").off("keydown", ".mobile-meter-card").on("keydown", ".mobile-meter-card", function (e) {
    if (e.key === "Enter" || e.key === " ") { e.preventDefault(); openMeter($(this).data("meter")); }
});

$("#txtCurrentReadingLWBP").on("input",function(){
    refreshSaveButton();
    markDirty();
});
$("#txtCurrentReadingWBP").on("input",function(){
    refreshSaveButton();
    markDirty();
});
$("#txtRemarks").on("input", function () {
    if (!currentMeter)
        return;
    currentMeter.Remark = this.value;
    markDirty();
});
$("#txtCurrentReading").on("input", function () {
    if (!currentMeter)
        return;
    currentMeter.Ending1 = this.value;
    calculateUsage("REG");
    markDirty();
});
$("#txtCurrentReadingLWBP").on("input", function () {
    if (!currentMeter)
        return;
    currentMeter.Ending1 = this.value;
    calculateUsage("LWBP");
    markDirty();
});
$("#txtCurrentReadingWBP").on("input", function () {
    if (!currentMeter)
        return;
    currentMeter.Ending2 = this.value;
    calculateUsage("WBP");
    markDirty();
});
$("#btnSaveBottom").on("click", async function () {
    await saveMeter();
});
$("#btnDeleteMeterDraft").off("click.meterDeleteDraft").on("click.meterDeleteDraft", async function () {
    await deleteLocalMeterDraft();
});

let searchTimer = null;
$("#txtSearch").on("input", function () {
    clearTimeout(searchTimer);
    searchTimer = setTimeout(function () {
        currentKeyword =
            $("#txtSearch").val();

        applyFilter();

        // Keep the first live search result aligned just below the visible
        // sticky header; ArrowUp/ArrowDown then moves this same anchor.
        syncMeterStickyHeaderOffset();
        if (filteredMeter.length > 0)
            highlightCurrentRow();

    },180);
});

$("#btnResetSearch").off("click.meterSearchReset").on("click.meterSearchReset", function () {
    clearTimeout(searchTimer);
    searchTimer = null;

    $("#txtSearch").val("");
    currentKeyword = "";
    currentPage = 1;
    highlightedMeter = -1;

    // Reload the local IndexedDB meter records, then reapply the current
    // status filter with an empty keyword.
    loadMeterList(true).catch(function (error) {
        console.error("Reset meter search failed:", error);
        showToast("Failed to refresh meter list.", "danger");
    });

    $("#txtSearch").trigger("blur");
});
function goToMeterPage(inputId) {
    const input = document.getElementById(inputId);
    if (!input) return;

    const totalPage = Math.ceil(filteredMeter.length / pageSize);
    const requestedPage = Number(input.value);

    if (!Number.isInteger(requestedPage) || requestedPage < 1 || requestedPage > totalPage) {
        input.classList.add("is-invalid");
        input.setAttribute("aria-invalid", "true");
        showToast("Masukkan nomor halaman antara 1 dan " + totalPage + ".", "warning");
        input.focus();
        return;
    }

    input.classList.remove("is-invalid");
    input.setAttribute("aria-invalid", "false");
    currentPage = requestedPage;
    // Keep the viewport at the Go button the user just clicked.
    renderMeterList();
}

$("#btnMeterGoToPageTop").off("click.meterGoToPage").on("click.meterGoToPage", function () {
    goToMeterPage("txtMeterGoToPageTop");
});
$("#txtMeterGoToPageTop").off("keydown.meterGoToPage").on("keydown.meterGoToPage", function (e) {
    if (e.key === "Enter") {
        e.preventDefault();
        goToMeterPage(this.id);
    }
});

$("#meterPagerTop").off("click.meterPager", ".meter-page").on("click.meterPager", ".meter-page", function(e){
    e.preventDefault();

    const page=
        Number(
            $(this).data("page")
        );

    const totalPage=
        Math.ceil(
            filteredMeter.length/pageSize
        );

    if(page<1)
        return;

    if(page>totalPage)
        return;

    currentPage=page;

    // Do not auto-scroll the first meter row into the sticky header. Keeping
    // the current viewport leaves the pagination control just clicked visible.
    renderMeterList();
});
// $("#btnTakePhoto").on("click", function () {
//     $("#fileCamera").click();
// });
["Before", "After"].forEach(function(slot) {
    $("#photoPlaceholder" + slot).on("click", function() {
        if (!isMeterReadOnly(currentMeter)) {
            const blob = slot === "Before" ? currentPhotoBeforeBlob : currentPhotoAfterBlob;
            if (!blob) $("#fileCamera" + slot)[0].click();
        }
    });
    $("#btnRetakePhoto" + slot).on("click", function(e) {
        e.preventDefault(); e.stopPropagation();
        if (!isMeterReadOnly(currentMeter)) $("#fileCamera" + slot)[0].click();
    });
    $("#fileCamera" + slot).on("change", async function() {
        if (this.files && this.files.length) await processPhoto(this.files[0], slot);
        this.value = "";
    });
});
// $("#btnPreviewPhoto").on("click", function () {
//     if (!currentPhotoBeforeBlob)
//         return;

//     $("#imgPreviewPhoto")
//         .attr(
//             "src",
//             $("#imgMeterPhoto").attr("src")
//         );

//     new bootstrap.Modal(
//         document.getElementById("modalPhoto")
//     ).show();
// });
// $("#photoPlaceholder").on("click", function () {
//     if (!currentPhotoBeforeBlob)
//         return;

//     $("#btnPreviewPhoto").trigger("click");
// });
$("#imgMeterPhotoBefore, #imgMeterPhotoAfter").on("click", function (e) {
    // console.log("IMAGE");
    e.stopPropagation();
    if (!this.src)
        return;
    $("#imgPreviewPhoto").attr(
        "src",
        this.src
    );
    new bootstrap.Modal(
        document.getElementById("modalPhoto")
    ).show();
});
$(document).keydown(function(e){
    if(e.ctrlKey && e.key=="s"){
        e.preventDefault();
        if(!btnSaveBottom.disabled)
            saveMeter();
    }
});
$("#txtSearch").keydown(function(e){

    if(e.key=="ArrowDown"){

        e.preventDefault();

        if(highlightedMeter<filteredMeter.length-1){

            highlightedMeter++;

            highlightCurrentRow();

        }

    }

    else if(e.key=="ArrowUp"){

        e.preventDefault();

        if(highlightedMeter>0){

            highlightedMeter--;

            highlightCurrentRow();

        }

    }

    else if(e.key=="Enter"){

        e.preventDefault();

        // Apply the latest typed value before opening a result.
        // This avoids using the previous filter when Enter is pressed
        // before the 180ms input debounce has completed.
        const searchValue = $("#txtSearch").val() || "";
        if(searchValue !== currentKeyword){
            clearTimeout(searchTimer);
            currentKeyword = searchValue;
            applyFilter();
        }

        if(
            highlightedMeter >= 0 &&
            filteredMeter[highlightedMeter]
        ){
            openMeter(
                filteredMeter[
                    highlightedMeter
                ].MeterNo
            );
        }

    }

});
$("#txtCurrentReadingLWBP").on("keydown", function (e) {
    if (e.key !== "Enter")
        return;
    e.preventDefault();
    //----------------------------------------
    // Kalau ada WBP
    //----------------------------------------
    if (
        currentType === "ELC" &&
        currentMeter.Flag === "Y"
    ) {
        focusAndSelect(txtCurrentReadingWBP);
    }
    else {
        focusAndSelect(txtRemarks);
    }
});
$("#txtCurrentReadingWBP").on("keydown", function (e) {
    if (e.key !== "Enter")
        return;
    e.preventDefault();
    focusAndSelect(txtRemarks);
});
$("#txtCurrentReading").on("keydown", function (e) {
    if (e.key !== "Enter")
        return;
    e.preventDefault();
    focusAndSelect(txtRemarks);
});
$("#txtRemarks").on("keydown", function (e) {
    if (!(e.ctrlKey && e.key === "Enter"))
        return;
    e.preventDefault();
    if (!btnSaveBottom.disabled)
        btnSaveBottom.click();
});
$("#thMeterNo").click(function(){
    if(currentSort=="MeterNo")
        sortAsc=!sortAsc;
    else{

        currentSort="MeterNo";
        sortAsc=true;

    }

    sortMeter();
    applyFilter();
});
$("#thTenant").click(function(){
    if(currentSort=="TenantName")
        sortAsc=!sortAsc;
    else{

        currentSort="TenantName";
        sortAsc=true;

    }

    sortMeter();
    applyFilter();
});
async function handleBarcodeResult(code, session) {

    // callback dari scanner lama → abaikan
    if (!isScannerActive)
        return;

    if (session !== scannerSession)
        return;

    // langsung matikan session
    isScannerActive = false;

    await findMeterFromBarcode(code);
}
var meterScannerModal = document.getElementById("pnlBarcodeScan");
var meterScannerInstance = meterScannerModal ? bootstrap.Modal.getOrCreateInstance(meterScannerModal) : null;
var meterScannerStartPending = false;
var pendingMeterBarcode = null;
function getMeterBarcodeReaderConfig() {
    // html5-qrcode.min.js is loaded after meterreading.js in the ASPX page.
    // Resolve its format enum lazily, when the user taps Scan.
    if (typeof Html5QrcodeSupportedFormats === "undefined")
        return null;

    var meterFormats = Html5QrcodeSupportedFormats;
    var meterFormatsToSupport = [
        meterFormats.QR_CODE,
        meterFormats.CODE_128,
        meterFormats.CODE_39,
        meterFormats.CODE_93,
        meterFormats.CODABAR,
        meterFormats.EAN_13,
        meterFormats.EAN_8,
        meterFormats.ITF,
        meterFormats.UPC_A,
        meterFormats.UPC_E,
        meterFormats.UPC_EAN_EXTENSION,
        meterFormats.DATA_MATRIX,
        meterFormats.PDF_417
    ].filter(function (format) {
        return typeof format === "number";
    });

    return meterFormatsToSupport.length ? {
        formatsToSupport: meterFormatsToSupport,
        experimentalFeatures: {
            // Use the browser's native detector on supported devices;
            // html5-qrcode keeps its decoder fallback for other browsers.
            useBarCodeDetectorIfSupported: true
        }
    } : null;
}
$("#btnScanBarcode").off("click").on("click", function () {
    if (isScannerActive || window.__inspecBarcodeScanning || meterScannerStartPending) return;
    if (!window.isSecureContext || !navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
        showToast("Akses kamera membutuhkan HTTPS dan izin kamera pada browser.", "warning"); return;
    }
    if (typeof Html5Qrcode === "undefined") {
        showToast("Library barcode scanner belum berhasil dimuat. Muat ulang halaman dan coba kembali.", "danger"); return;
    }
    pendingMeterBarcode = null;
    scannerSession++; isScannerActive = true; meterScannerStartPending = true;
    if (meterScannerInstance) meterScannerInstance.show();
});
$("#pnlBarcodeScan").off("shown.bs.modal.meterScanner").on("shown.bs.modal.meterScanner", function () {
    if (!isScannerActive || !meterScannerStartPending) return;
    meterScannerStartPending = false;
    var session = scannerSession;
    $("#barcodeScanHint").text("Kamera aktif. Posisikan barcode di dalam bingkai.");
    scanBarcode("barcodeReader", async function (code) {
        if (!isScannerActive || session !== scannerSession) return;

        // Do not start the IndexedDB lookup until Bootstrap has fully closed
        // the scanner modal. Its hidden event is the single hand-off point.
        isScannerActive = false;
        pendingMeterBarcode = String(code == null ? "" : code);
        $("#barcodeScanHint").text("Barcode terbaca. Membuka meter...");
        if (meterScannerInstance)
            meterScannerInstance.hide();
    }, function (err) {
        if (!isScannerActive || session !== scannerSession) return;
        isScannerActive = false; meterScannerStartPending = false;
        $("#barcodeScanHint").text("Kamera tidak dapat dibuka. Periksa izin kamera browser.");
        meterScannerInstance.hide();
        showToast(err && err.message ? err.message : String(err || "Camera could not be started."), "danger");
    }, function (viewfinderWidth, viewfinderHeight) {
        // Wide horizontal scan window: supports long 1D meter barcodes
        // while still allowing QR codes to be detected inside the same area.
        var width = Math.max(200, Math.min(640, Math.floor(viewfinderWidth * 0.96)));
        var height = Math.max(130, Math.min(260, Math.floor(viewfinderHeight * 0.68)));
        return { width: width, height: height };
    }, getMeterBarcodeReaderConfig());
});
$("#pnlBarcodeScan").off("hidden.bs.modal.meterScanner").on("hidden.bs.modal.meterScanner", function () {
    var scannedCode = pendingMeterBarcode;
    pendingMeterBarcode = null;
    scannerSession++;
    isScannerActive = false;
    meterScannerStartPending = false;

    // The camera is already stopped by scanBarcode after a successful decode.
    // Keep this cleanup as a safe path for manual close and camera errors too.
    stopBarcode().then(function () {
        if (scannedCode !== null && String(scannedCode).trim() !== "") {
            // Successful scan: resolve/open the meter without re-showing the grid.
            findMeterFromBarcode(scannedCode);
        } else {
            // Manual Back or camera failure: return to the meter grid.
            hideScannerMode();
        }
    }).catch(function (err) {
        console.warn("Barcode scanner cleanup:", err);
        if (scannedCode !== null && String(scannedCode).trim() !== "")
            findMeterFromBarcode(scannedCode);
        else
            hideScannerMode();
    });

    $("#barcodeScanHint").text("Menyiapkan kamera belakang...");
});
$("#btnCloseScanner").off("click.meterScannerClose").on("click.meterScannerClose", function () {
    if (meterScannerInstance)
        meterScannerInstance.hide();
});
document.addEventListener(
    "meterSyncCompleted",
    function(e){
        //--------------------------------
        // pastikan company/location sama
        //--------------------------------
        if(
            companyId != e.detail.companyId ||
            locationId != e.detail.locationId
        ){
            return;
        }
        const synced =
            new Set(
                e.detail.syncedMeterNos || []
            );
        if(!synced.size)
            return;
        //--------------------------------
        // update cache
        //--------------------------------
        meterList.forEach(function(m){
            if(
                m.Type == currentType &&
                synced.has(m.MeterNo)
            ){
                m.Status = "SYNCED";
                m.SyncErrorCode = "";
                m.SyncErrorMessage = "";
            }
        });
        //--------------------------------
        // jika meter yg sedang dibuka ikut sync
        //--------------------------------
        if(
            currentMeter &&
            currentMeter.Type == currentType &&
            synced.has(currentMeter.MeterNo)
        ){
            currentMeter.Status = "SYNCED";
            currentMeter.SyncErrorCode = "";
            currentMeter.SyncErrorMessage = "";
            refreshMeterStatusBadge("SYNCED");
            refreshPhotoUI();
            refreshSaveButton();
            setDetailReadOnly(true);
            showToast(
                "Meter berhasil disinkronkan.",
                "success"
            );
        }
        //--------------------------------
        // refresh list
        //--------------------------------
        applyFilter();
    }
);
document.addEventListener(
    "meterDownloadCompleted",
    async function (e) {

        if (
            companyId != e.detail.companyId ||
            locationId != e.detail.locationId
        ) {
            return;
        }

        // hanya refresh jika sedang di halaman list
        if (isDetailMode)
            return;

        await loadMeterList();

    }
);
document.addEventListener("meterLocalStateChanged", function (e) {
    if (!e.detail ||
        companyId != e.detail.companyId ||
        locationId != e.detail.locationId) return;

    const changes = e.detail.meters || [];
    if (!changes.length) return;

    let currentWasRemoved = false;
    let currentWasUpdated = false;

    changes.forEach(function (change) {
        const sameKey = function (item) {
            return item &&
                String(item.CompanyID) === String(companyId) &&
                String(item.LocationID) === String(locationId) &&
                String(item.Type).trim().toUpperCase() === String(change.Type).trim().toUpperCase() &&
                String(item.MeterNo).trim() === String(change.MeterNo).trim();
        };

        if (change.Status === "REMOVED") {
            meterList = meterList.filter(item => !sameKey(item));
            if (currentMeter && sameKey(currentMeter))
                currentWasRemoved = true;
            return;
        }

        meterList.forEach(function (item) {
            if (sameKey(item)) Object.assign(item, change);
        });
        if (currentMeter && sameKey(currentMeter)) {
            Object.assign(currentMeter, change);
            currentWasUpdated = true;
        }
    });

    if (currentWasRemoved) {
        lastOpenedMeter = null;
        resetForm();
        showListMode();
    } else if (currentWasUpdated && currentMeter) {
        txtRemarks.disabled = isMeterReadOnly(currentMeter);
        refreshMeterStatusBadge(currentMeter.Status);
        refreshPhotoUI();
        refreshSaveButton();
    }

    applyFilter();
});
