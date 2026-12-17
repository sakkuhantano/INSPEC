var inspectionDashboardInitialized = false;
var inspectionDashboardSummaryPromise = null;
var inspectionDashboardPendingSyncInProgress = false;
const INSPECTION_DASHBOARD_SUMMARY_CACHE_PREFIX = "INSPEC.DashboardSummary.v2.";
const INSPECTION_DASHBOARD_SUMMARY_CACHE_TTL = 5 * 60 * 1000;

// Keep the last confirmed dashboard count during refresh; never flash a false zero.
function setDashboardCount(id, value) {
    var el = document.getElementById(id);
    if (!el || value === undefined || value === null) return;
    var next = String(value);
    if (el.textContent.trim() === next) return;
    el.textContent = next;
    el.classList.remove("dashboard-count-updated");
    window.requestAnimationFrame(function () { el.classList.add("dashboard-count-updated"); });
    window.setTimeout(function () { el.classList.remove("dashboard-count-updated"); }, 700);
}

function isDashboardDatabaseReady() {
    return typeof db !== "undefined" && db && db.objectStoreNames;
}

function getInspectionDashboardDate() {
    var now = new Date();
    return now.getFullYear() + "-" +
        String(now.getMonth() + 1).padStart(2, "0") + "-" +
        String(now.getDate()).padStart(2, "0");
}

function getInspectionDashboardSummaryStorageKey(loginData, scope, today) {
    return INSPECTION_DASHBOARD_SUMMARY_CACHE_PREFIX + encodeURIComponent([
        loginData.employeeid || "",
        scope[0] || "",
        scope[1] || "",
        today
    ].join("|"));
}

function applyInspectionDashboardSummary(result) {
    if (!result) return;
    setDashboardCount("inspectionPendingApproval", result.pendingApproval != null ? result.pendingApproval : 0);
    setDashboardCount("inspectionApprovedToday", result.approvedToday != null ? result.approvedToday : 0);
    setDashboardCount("inspectionVoidCount", result.voidCount != null ? result.voidCount : 0);
}

function applyCachedInspectionDashboardSummary(loginData) {
    if (!loginData) return;
    var scope = (loginData.curcompany || "").split(";");
    var today = getInspectionDashboardDate();
    var key = getInspectionDashboardSummaryStorageKey(loginData, scope, today);
    try {
        var cached = JSON.parse(localStorage.getItem(key) || "null");
        if (!cached || !cached.result || !cached.updatedAt ||
            (Date.now() - cached.updatedAt) >= INSPECTION_DASHBOARD_SUMMARY_CACHE_TTL) {
            if (cached) localStorage.removeItem(key);
            return;
        }
        applyInspectionDashboardSummary(cached.result);
    } catch (e) {
        // Storage may be disabled; the live request still supplies the counts.
    }
}

function refreshInspectionDashboardSummary(loginData) {
    if (!loginData || !navigator.onLine) return Promise.resolve();
    if (inspectionDashboardSummaryPromise) return inspectionDashboardSummaryPromise;

    var scope = (loginData.curcompany || "").split(";");
    var today = getInspectionDashboardDate();
    var key = getInspectionDashboardSummaryStorageKey(loginData, scope, today);
    var request = fetch("inspection.aspx/GetInspectionDashboardSummary", {
        method: "POST",
        headers: { "Content-Type": "application/json; charset=utf-8" },
        body: JSON.stringify({
            employeeId: loginData.employeeid,
            companyId: scope[0] || "",
            locationId: scope[1] || "",
            today: today
        })
    }).then(function (response) {
        return response.json().then(function (payload) {
            if (!response.ok) throw new Error("Inspection dashboard summary request failed");
            return payload && Object.prototype.hasOwnProperty.call(payload, "d") ? payload.d : payload;
        });
    }).then(function (result) {
        applyInspectionDashboardSummary(result);
        try {
            localStorage.setItem(key, JSON.stringify({ updatedAt: Date.now(), result: result }));
        } catch (e) {
            // Live values have already been applied; ignore unavailable storage.
        }
    }).catch(function (err) {
        console.warn("Unable to load Inspection dashboard summary:", err);
    }).finally(function () {
        inspectionDashboardSummaryPromise = null;
    });

    inspectionDashboardSummaryPromise = request;
    return request;
}

function refreshInspectionDashboardPendingSync(loginData) {
    if (inspectionDashboardPendingSyncInProgress || !loginData || !isDashboardDatabaseReady() ||
        !db.objectStoreNames.contains("inspection_records")) return;

    inspectionDashboardPendingSyncInProgress = true;
    try {
        var scope = (loginData.curcompany || "").split(";");
        var allowedSectionIds = new Set(
            String(loginData.section || "").split(";")
                .map(function (section) { return section.trim().toUpperCase(); })
                .filter(Boolean)
        );
        var pending = 0;
        var tx = db.transaction("inspection_records", "readonly");
        var store = tx.objectStore("inspection_records");
        var accept = function (record) {
            return record.OwnerEmployeeID === loginData.employeeid &&
                allowedSectionIds.has(String(record.SectionID || "").trim().toUpperCase()) &&
                record.CompanyID === (scope[0] || "") &&
                record.LocationID === (scope[1] || "") &&
                record.Status === "DONE" &&
                record.SyncStatus !== "SYNCED" &&
                record.SyncStatus !== "CONFLICT" &&
                record.SyncStatus !== "DELETE_PENDING";
        };
        var index = store.indexNames.contains("by_owner_status") ? store.index("by_owner_status") : null;
        var indexKeyPath = index ? index.keyPath : null;
        var hasExpectedOwnerStatusIndex = index && Array.isArray(indexKeyPath) &&
            indexKeyPath.length === 2 &&
            indexKeyPath[0] === "OwnerEmployeeID" &&
            indexKeyPath[1] === "Status";
        var request = hasExpectedOwnerStatusIndex && window.IDBKeyRange
            ? index.openCursor(IDBKeyRange.only([loginData.employeeid, "DONE"]))
            : store.openCursor();

        request.onsuccess = function (event) {
            var cursor = event.target.result;
            if (!cursor) {
                setDashboardCount("inspectionPendingSync", pending);
                inspectionDashboardPendingSyncInProgress = false;
                return;
            }
            if (accept(cursor.value)) pending++;
            cursor.continue();
        };
        request.onerror = function (event) {
            console.warn("Unable to count local inspection sync queue:", event.target.error);
            inspectionDashboardPendingSyncInProgress = false;
        };
        tx.onerror = function () {
            inspectionDashboardPendingSyncInProgress = false;
        };
    } catch (err) {
        inspectionDashboardPendingSyncInProgress = false;
        console.warn("Unable to count local inspection sync queue:", err);
    }
}

function refreshDashboardMasterCounters() {
    if (!navigator.onLine || !isDashboardDatabaseReady() ||
        typeof refreshDashboardCounts !== "function" ||
        window.dashboardCardsRefreshInProgress) return;

    window.dashboardCardsRefreshInProgress = true;
    Promise.resolve().then(function () {
        return refreshDashboardCounts();
    }).catch(function (err) {
        console.warn("Unable to refresh dashboard counters:", err);
    }).finally(function () {
        window.dashboardCardsRefreshInProgress = false;
    });
}

function runDashboardRefresh() {
    if (!navigator.onLine) return;
    var loginData = getLoginData() || {};
    renderInspectionDashboardCards();
    refreshInspectionDashboardSummary(loginData);
    refreshInspectionDashboardPendingSync(loginData);
    refreshDashboardMasterCounters();
}

function initializeDashboardPage() {
    if (inspectionDashboardInitialized) return;
    inspectionDashboardInitialized = true;

    var data = getLoginData();
    if (data) {
        var userLabel = document.getElementById("lblUserNameDashboard");
        if (userLabel) userLabel.innerText = data.username;
    }

    updateDashboardConnectionState();

    // Render the visible cards immediately. Neither IndexedDB nor the server
    // summary request is allowed to delay the first dashboard paint.
    renderCards();
    renderInspectionDashboardCards();

    // Existing meter/work-order counters still depend on IndexedDB, but run
    // independently from the visible Inspection card shell.
    refreshDashboardMasterCounters();

    setInterval(function () {
        if (!navigator.onLine || window.dashboardCardsRefreshInProgress) return;
        runDashboardRefresh();
    }, 15000);
}

function handleDashboardDatabaseReady() {
    if (!inspectionDashboardInitialized) {
        initializeDashboardPage();
        return;
    }

    var loginData = getLoginData() || {};
    refreshInspectionDashboardPendingSync(loginData);
    refreshDashboardMasterCounters();
}

document.addEventListener("DOMContentLoaded", initializeDashboardPage);
document.addEventListener("dbReady", handleDashboardDatabaseReady);

if (document.readyState !== "loading") {
    initializeDashboardPage();
    if (isDashboardDatabaseReady()) handleDashboardDatabaseReady();
}
function updateDashboardConnectionState() {
    var online = navigator.onLine;
    var label = document.getElementById("lblConnection");
    var footer = document.getElementById("footerConnection");
    var icon = document.querySelector("#connectionStatus i");
    if (label) label.textContent = online ? "Online" : "Offline · local data available";
    if (footer) footer.textContent = online ? "Online" : "Offline";
    if (icon) icon.className = online ? "bi bi-circle-fill text-success me-1" : "bi bi-circle-fill text-warning me-1";
}

window.addEventListener("online", function () {
    updateDashboardConnectionState();
    runDashboardRefresh();
});
window.addEventListener("offline", updateDashboardConnectionState);

function renderCards() {
	let _cardsHTML = "";
	const login = getAuthorizedAppFeatures();
	// WATER
	if (!login.WTR) {
		document.getElementById("cardWater").remove();
	}
	// ELECTRIC
	if (!login.ELC) {
		document.getElementById("cardElectric").remove();
	}
	// GAS
	if (!login.GAS) {
		document.getElementById("cardGas").remove();
	}
	// SECTION METER
	if (
		!login.WTR &&
		!login.ELC &&
		!login.GAS
	) {
		document.getElementById("sectionMeter").remove();
	}
	// SECTION WORK ORDER
	if (!login.canMyWorkOrder && !login.canApproveWorkOrder) {
		document.getElementById("sectionWO").remove();
	}
	else {
		if (login.canMyWorkOrder) {
		_cardsHTML += 
		`
			<div class="col-12 col-md-6">
				<div class="dashboard-card" id="div_pendingWO" style="cursor:pointer;">
					<div class="dashboard-icon">
						<i class="bi bi-clipboard-check"></i>
					</div>
					<div class="dashboard-content">
						<div class="dashboard-title">
							Pending Work
						</div>
						<div class="dashboard-value"
							 id="pendingWO">—</div>
					</div>
				</div>
			</div>
			<div class="col-12 col-md-6">
				<div class="dashboard-card">
					<div class="dashboard-icon">
						<i class="bi bi-arrow-repeat"></i>
					</div>
					<div class="dashboard-content">
						<div class="dashboard-title">
							Pending Sync
						</div>
						<div class="dashboard-value"
							 id="syncWO">—</div>
					</div>
				</div>
			</div>
		`;
		}
		if (login.canApproveWorkOrder) {
		_cardsHTML +=     
		`
			<div class="col-12 col-md-4">
				<div class="dashboard-card card-pending" id="div_pendingAppr" style="cursor:pointer;">
					<div class="dashboard-icon">
						<i class="bi bi-hourglass-split"></i>
					</div>
					<div class="dashboard-content">
						<div class="dashboard-title">
							Pending Approval
						</div>
						<div class="dashboard-value"
							 id="lblPendingApproval">—</div>
					</div>
				</div>
			</div>
			<div class="col-12 col-md-4">
				<div class="dashboard-card card-approved">
					<div class="dashboard-icon">
						<i class="bi bi-check-circle-fill"></i>
					</div>
					<div class="dashboard-content">
						<div class="dashboard-title">
							Approved Today
						</div>
						<div class="dashboard-value"
							 id="lblApprovedToday">—</div>
					</div>
				</div>
			</div>
			<div class="col-12 col-md-4">
				<div class="dashboard-card card-void">
					<div class="dashboard-icon">
						<i class="bi bi-x-octagon-fill"></i>
					</div>
					<div class="dashboard-content">
						<div class="dashboard-title">
							Void
						</div>
						<div class="dashboard-value"
							 id="lblVoid">—</div>
					</div>
				</div>
			</div>
		`;
		}
		var dashboardCardsHost = document.getElementById("dashboardCards");
		dashboardCardsHost.innerHTML = _cardsHTML;
		// Keep the Work Order layout responsive to the cards granted to this user.
		dashboardCardsHost.setAttribute("data-card-count", String(dashboardCardsHost.children.length));
	}
    
}


function renderInspectionDashboardCards() {
    const loginData = getLoginData() || {};
    const role = getAuthorizedAppFeatures();
    const authorizedMenus = Array.isArray(loginData.menus) ? loginData.menus : [];
    const hasApprovalMenu = authorizedMenus.some(function (menu) {
        if (!menu) return false;
        const menuId = menu.MenuID != null ? menu.MenuID :
            (menu.menuId != null ? menu.menuId :
            (menu.menuid != null ? menu.menuid : menu.MenuId));
        return String(menuId || "").trim() === "20022";
    });
    const canViewApprovalDashboard = role.canViewInspectionApprovalDashboard === true ||
        role.canApproveInspection === true || hasApprovalMenu ||
        loginData.isInspectionAdministrator === true;
    const section = document.getElementById("sectionInspectionDashboard");
    const host = document.getElementById("inspectionDashboardCards");
    if (!section || !host) return;

    const cards = [];
    if (role.canInputInspection) {
        cards.push(
            '<div class="col-12 col-sm-6 col-lg-3"><a href="inspection.aspx?type=entry" class="dashboard-card text-reset text-decoration-none h-100">' +
            '<div class="dashboard-icon"><i class="bi bi-arrow-repeat"></i></div>' +
            '<div class="dashboard-content"><div class="dashboard-title">Pending Sync</div>' +
            '<div class="dashboard-value" id="inspectionPendingSync">—</div></div></a></div>'
        );
    }
    if (canViewApprovalDashboard) {
        cards.push(
            '<div class="col-12 col-sm-6 col-lg-3"><a href="inspection.aspx?type=approval" id="inspectionPendingApprovalCard" class="dashboard-card card-pending text-reset text-decoration-none h-100">' +
            '<div class="dashboard-icon"><i class="bi bi-hourglass-split"></i></div>' +
            '<div class="dashboard-content"><div class="dashboard-title">Pending Approval</div>' +
            '<div class="dashboard-value" id="inspectionPendingApproval">—</div></div></a></div>' +
            '<div class="col-12 col-sm-6 col-lg-3"><div class="dashboard-card card-approved h-100" id="inspectionApprovedTodayCard">' +
            '<div class="dashboard-icon"><i class="bi bi-check-circle-fill"></i></div>' +
            '<div class="dashboard-content"><div class="dashboard-title">Approved Today</div>' +
            '<div class="dashboard-value" id="inspectionApprovedToday">—</div></div></div></div>' +
            '<div class="col-12 col-sm-6 col-lg-3"><div class="dashboard-card card-void h-100" id="inspectionVoidCard">' +
            '<div class="dashboard-icon"><i class="bi bi-x-octagon-fill"></i></div>' +
            '<div class="dashboard-content"><div class="dashboard-title">Void</div>' +
            '<div class="dashboard-value" id="inspectionVoidCount">—</div></div></div></div>'
        );
    }

    if (!cards.length) {
        section.classList.add("d-none");
        return;
    }

    section.classList.remove("d-none");
    if (host.dataset.cardsRendered !== "true") {
        host.innerHTML = cards.join("");
        host.dataset.cardsRendered = "true";
        if (canViewApprovalDashboard)
            applyCachedInspectionDashboardSummary(loginData);
    }

    // Both refreshes are intentionally fire-and-forget: render the card shell
    // first, then update local/server values as soon as each source is ready.
    if (role.canInputInspection)
        refreshInspectionDashboardPendingSync(loginData);
    if (canViewApprovalDashboard)
        refreshInspectionDashboardSummary(loginData);
}
