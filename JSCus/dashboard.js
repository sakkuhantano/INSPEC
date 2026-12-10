var inspectionDashboardInitialized = false;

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

async function initializeDashboardPage() {
    if (inspectionDashboardInitialized) return;
    inspectionDashboardInitialized = true;
    var data = getLoginData();
    if (data) {
        var userLabel = document.getElementById("lblUserNameDashboard");
        if (userLabel) userLabel.innerText = data.username;
    }
    updateDashboardConnectionState();
    renderCards();
    renderDashboardQuickActions();
    await renderInspectionDashboardCards();
    syncDashboardWorkspaceNav();

    // renderCards() creates the WO counters with a temporary zero.
    // Populate them immediately after IndexedDB is ready instead of waiting
    // for the first 15-second polling interval (which made F5 show 0).
    // Dashboard server counters are refreshed only while the device reports
    // an active network connection. Local IndexedDB counters remain available
    // offline and must not trigger server fetches.
    if (navigator.onLine && typeof refreshDashboardCounts === "function") {
        try {
            await refreshDashboardCounts();
        } catch (err) {
            console.warn("Unable to initialize dashboard counters:", err);
        }
    }

    setInterval(function () {
        if (!navigator.onLine) return;

        // Avoid overlapping refreshes if a previous request is still running.
        if (window.dashboardCardsRefreshInProgress) return;
        window.dashboardCardsRefreshInProgress = true;

        Promise.allSettled([
            typeof refreshDashboardCounts === "function"
                ? refreshDashboardCounts()
                : Promise.resolve(),
            renderInspectionDashboardCards()
        ]).finally(function () {
            window.dashboardCardsRefreshInProgress = false;
        });
    }, 15000);

    // Resume polling promptly when connectivity returns; no polling is done
    // while offline. The normal interval remains the fallback.
    window.addEventListener("online", function () {
        updateDashboardConnectionState();
        if (window.dashboardCardsRefreshInProgress) return;
        window.dashboardCardsRefreshInProgress = true;
        Promise.allSettled([
            typeof refreshDashboardCounts === "function"
                ? refreshDashboardCounts()
                : Promise.resolve(),
            renderInspectionDashboardCards()
        ]).finally(function () {
            window.dashboardCardsRefreshInProgress = false;
        });
    });
}

document.addEventListener("dbReady", initializeDashboardPage);
document.addEventListener("DOMContentLoaded", function () {
    if (typeof db !== "undefined" && db && db.objectStoreNames) initializeDashboardPage();
});
if (document.readyState !== "loading" && typeof db !== "undefined" && db && db.objectStoreNames) {
    initializeDashboardPage();
}
// document.addEventListener(
    // "DOMContentLoaded",
    // async function () {
		// renderCards();
    // }
// );
function syncDashboardWorkspaceNav() {
    var nav = document.querySelector(".dashboard-workspace-nav");
    if (!nav) return;
    nav.querySelectorAll("a[data-dashboard-target]").forEach(function (link) {
        var target = document.getElementById(link.getAttribute("data-dashboard-target"));
        link.hidden = !target;
    });
}

document.addEventListener("click", function (event) {
    var link = event.target.closest(".dashboard-workspace-link");
    if (!link) return;
    var nav = link.closest(".dashboard-workspace-nav");
    if (!nav) return;
    nav.querySelectorAll(".dashboard-workspace-link").forEach(function (item) {
        item.classList.toggle("active", item === link);
    });
});

function updateDashboardConnectionState() {
    var host = document.getElementById("dashboardConnectionState");
    if (!host) return;
    var online = navigator.onLine;
    host.classList.toggle("is-online", online);
    host.classList.toggle("is-offline", !online);
    var icon = host.querySelector("i");
    var label = host.querySelector("span");
    if (icon) icon.className = online ? "bi bi-wifi" : "bi bi-wifi-off";
    if (label) label.textContent = online ? "Connection online" : "Offline · local workspace";
}

window.addEventListener("offline", updateDashboardConnectionState);

function renderDashboardQuickActions() {
    var section = document.getElementById("dashboardQuickActionsSection");
    var host = document.getElementById("dashboardQuickActions");
    if (!section || !host) return;

    var features = getAuthorizedAppFeatures() || {};
    var actions = [];
    if (features.canInputInspection) actions.push({ href: "inspection.aspx", icon: "bi-clipboard2-check", title: "New inspection", detail: "Start a field inspection", tone: "inspection" });
    if (features.canMyWorkOrder) actions.push({ href: "workorder.aspx", icon: "bi-tools", title: "My work orders", detail: "Continue assigned work", tone: "workorder" });
    if (features.WTR) actions.push({ href: "meterreading.aspx?type=WTR", icon: "bi-droplet", title: "Water reading", detail: "Capture water meter", tone: "water" });
    if (features.ELC) actions.push({ href: "meterreading.aspx?type=ELC", icon: "bi-lightning-charge", title: "Electric reading", detail: "Capture electricity meter", tone: "electric" });
    if (features.GAS) actions.push({ href: "meterreading.aspx?type=GAS", icon: "bi-fire", title: "Gas reading", detail: "Capture gas meter", tone: "gas" });

    host.innerHTML = actions.map(function (action) {
        return '<a class="dashboard-quick-action dashboard-quick-action-' + action.tone + '" href="' + action.href + '">' +
            '<span class="dashboard-quick-action-icon"><i class="bi ' + action.icon + '" aria-hidden="true"></i></span>' +
            '<span class="dashboard-quick-action-copy"><strong>' + action.title + '</strong><small>' + action.detail + '</small></span>' +
            '<i class="bi bi-arrow-up-right dashboard-quick-action-arrow" aria-hidden="true"></i></a>';
    }).join("");
    section.hidden = actions.length === 0;
}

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
		document.getElementById("dashboardCards").innerHTML = _cardsHTML;
	}
    
}


async function renderInspectionDashboardCards() {
    const loginData = getLoginData() || {};
    const role = getAuthorizedAppFeatures();
    const authorizedMenus = Array.isArray(loginData.menus) ? loginData.menus : [];
    const hasApprovalMenu = authorizedMenus.some(menu => {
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
    }

    if (role.canInputInspection && typeof db !== "undefined" && db &&
        db.objectStoreNames.contains("inspection_records")) {
        try {
            const scope = (loginData.curcompany || "").split(";");
            const allowedSectionIds = new Set(
                String(loginData.section || "").split(";")
                    .map(section => section.trim().toUpperCase())
                    .filter(Boolean)
            );
            const pending = await new Promise((resolve, reject) => {
                const tx = db.transaction("inspection_records", "readonly");
                const req = tx.objectStore("inspection_records").getAll();
                req.onsuccess = () => resolve((req.result || []).filter(x =>
                    x.OwnerEmployeeID === loginData.employeeid &&
                    allowedSectionIds.has(String(x.SectionID || "").trim().toUpperCase()) &&
                    x.CompanyID === (scope[0] || "") &&
                    x.LocationID === (scope[1] || "") &&
                    x.Status === "DONE" &&
                    x.SyncStatus !== "SYNCED" &&
                    x.SyncStatus !== "CONFLICT" &&
                    x.SyncStatus !== "DELETE_PENDING").length);
                req.onerror = () => reject(req.error);
            });
            const count = document.getElementById("inspectionPendingSync");
            if (count) setDashboardCount("inspectionPendingSync", pending);
        } catch (err) {
            console.warn("Unable to count local inspection sync queue:", err);
        }
    }

    if (canViewApprovalDashboard && navigator.onLine) {
        try {
            const scope = (loginData.curcompany || "").split(";");
            const response = await fetch("inspection.aspx/GetInspectionDashboardSummary", {
                method: "POST",
                headers: { "Content-Type": "application/json; charset=utf-8" },
                body: JSON.stringify({
                    employeeId: loginData.employeeid,
                    companyId: scope[0] || "",
                    locationId: scope[1] || ""
                })
            });
            const payload = await response.json();
            if (!response.ok) throw new Error("Inspection dashboard summary request failed");
            const result = payload && Object.prototype.hasOwnProperty.call(payload, "d") ? payload.d : payload;
            const pending = document.getElementById("inspectionPendingApproval");
            const approved = document.getElementById("inspectionApprovedToday");
            const voided = document.getElementById("inspectionVoidCount");
            if (pending) setDashboardCount("inspectionPendingApproval", result.pendingApproval != null ? result.pendingApproval : 0);
            if (approved) setDashboardCount("inspectionApprovedToday", result.approvedToday != null ? result.approvedToday : 0);
            if (voided) setDashboardCount("inspectionVoidCount", result.voidCount != null ? result.voidCount : 0);
            // Visibility is controlled by the authenticated menu above.
            // The summary endpoint only supplies counts; a transient API error
            // must not hide cards from an employee who has menu 20022.
        } catch (err) {
            console.warn("Unable to load Inspection dashboard summary:", err);
        }
    }
}
