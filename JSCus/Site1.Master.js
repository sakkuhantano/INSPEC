const sidebarCollapse = document.getElementById('sidebarCollapse');
const sidebar = document.getElementById('sidebar');
const content = document.getElementById('content');
const overlay = document.getElementById('overlay');
let syncRunning = false;
let meterSyncCache = null;
let meterSyncStatistics = {
    draft: 0,
    error: 0,
    synced: 0
};
let totalPendingSync = 0;

window.updateGlobalInspectionConflictBadge = async function () {
    const badge = document.getElementById("inspectionConflictBadge");
    if (!badge) return;

    try {
        if (typeof db === "undefined" || !db ||
            !db.objectStoreNames || !db.objectStoreNames.contains("inspection_records")) {
            badge.classList.add("d-none");
            return;
        }

        const login = getLoginData();
        const companyLocation = (login && login.curcompany || "").split(";");
        if (!login || !login.employeeid || !companyLocation[0] || !companyLocation[1]) {
            badge.classList.add("d-none");
            return;
        }

        const count = await new Promise((resolve, reject) => {
            const tx = db.transaction(["inspection_records"], "readonly");
        const request = tx.objectStore("inspection_records").getAll();
        request.onsuccess = function () {
            resolve((request.result || []).filter(record =>
                !record.ServerOnly &&
                record.SyncStatus === "CONFLICT" &&
                record.OwnerEmployeeID === login.employeeid &&
                record.CompanyID === companyLocation[0] &&
                record.LocationID === companyLocation[1]
            ).length);
        };
        request.onerror = () => reject(request.error);
    });

    badge.textContent = count ? String(count) : "!";
    badge.classList.toggle("d-none", count === 0);
} catch (error) {
    console.warn("Unable to refresh global inspection conflict badge:", error);
}
};

window.addEventListener("inspectionConflict", function () {
    window.updateGlobalInspectionConflictBadge();
});


function getAuthorizedAppFeatures() {
    var loginData = getLoginData() || {};
    var menus = loginData.menus || [], ids = {};
    menus.forEach(function (m) { var id = String(m.MenuID || "").trim(); if (id) ids[id] = true; });
    return {
        canMyWorkOrder: !!ids["20011"],
        canApproveWorkOrder: !!ids["20012"],
        canInputInspection: !!ids["20021"],
        canApproveInspection: !!ids["20022"],
        canViewInspectionApprovalDashboard: !!ids["20022"] || loginData.isInspectionAdministrator === true,
        canDailyLogEmployee: !!ids["20031"],
        ELC: !!ids["20041"],
        WTR: !!ids["20042"],
        GAS: !!ids["20043"],
        technician: !!(ids["20011"] || ids["20021"]),
        supervisor: !!(ids["20012"] || ids["20022"])
    };
}
window.hasAuthorizedMenu = function (menuId) { var menus=(getLoginData()||{}).menus||[]; return menus.some(function(m){return String(m.MenuID)===String(menuId);}); };
window.appFeatures = getAuthorizedAppFeatures();

function toggleSidebar() {
    if (window.innerWidth >= 992) {
        sidebar.classList.toggle('collapsed');
        content.classList.toggle('expanded');
    } else {
        sidebar.classList.toggle('active');
        overlay.classList.toggle('active');
    }
}
if(sidebarCollapse) {
    sidebarCollapse.addEventListener('click', function(e) {
        e.stopPropagation();
        toggleSidebar();
    });
}
if(overlay) {
    overlay.addEventListener('click', function() {
        if (window.innerWidth < 992) {
            sidebar.classList.remove('active');
            overlay.classList.remove('active');
        }
    });
}
function initSidebarState() {
    if (window.innerWidth >= 992) {
        // Desktop → collapse default
        sidebar.classList.add('collapsed');
        content.classList.add('expanded');
        sidebar.classList.remove('active');
        overlay.classList.remove('active');
    }
    else {
        // Mobile → hidden default
        sidebar.classList.remove('collapsed');
        content.classList.remove('expanded');
        sidebar.classList.remove('active');
        overlay.classList.remove('active');
    }
}
document.addEventListener(
    "DOMContentLoaded",
    async function () {
        var page = window.location.pathname.toLowerCase();
        /* skip login page */
        if (page.indexOf("login.aspx") >= 0)
            return;
        if (!await checkLogin()) return;
        await loadPersonalPhoto();
        // Show browser connectivity immediately; server ping will refine the status.
        setConnectionStatus(navigator.onLine);
        updateConnectionStatus();
        loadSidebarMenu();
        initSidebarState();
        // INIT DB
        await initIndexedDB();
        await window.updateGlobalInspectionConflictBadge();
        await loadCompanyDropdown();
        loadCompanyName();

        //debugger;
        // if(!appFeatures.technician && !appFeatures.ELC && !appFeatures.WTR && !appFeatures.GAS) {
        //     document.querySelector('#connectionStatus div').classList.add("d-none");
        //  // document
        //  //  .getElementById("connectionStatus")
        //  //  ?.classList.add("d-none");
        //  // hide sync button
        //  document
        //      .getElementById("btnSync")
        //      ?.classList.add("d-none");

        //  // hide pending sync badge
        //  document
        //      .getElementById("syncBadge")
        //      ?.classList.add("d-none");      
        // } 
        // else 
        // {
        document.querySelector('#connectionStatus div').classList.remove("d-none");            
        const summary =
            await getMeterDashboardSummary();

        if (page.indexOf("dashboard.aspx") >= 0) {
            const features = getAuthorizedAppFeatures();
            const inspectionShortcut = document.getElementById("btnDashboardInspection");
            if (inspectionShortcut && !features.canInputInspection && !features.canApproveInspection) {
                inspectionShortcut.classList.add("d-none");
            }
            const pendingWO = document.getElementById("div_pendingWO");
            if (features.canMyWorkOrder && pendingWO) {
                pendingWO.addEventListener("click", function () {
                    window.location.href = "workorder.aspx?type=entry";
                });
            }
            const pendingApproval = document.getElementById("div_pendingAppr");
            if (features.canApproveWorkOrder && pendingApproval) {
                pendingApproval.addEventListener("click", function () {
                    window.location.href = "workorder.aspx?type=approval";
                });
            }
        }
    });

document.getElementById("btnConfirmYes")?.addEventListener("click", function () {
    const resolve = confirmResolve;
    if (!resolve) return;
    hideConfirmation();
    confirmResolve = null;
    resolve(true);
});

document.getElementById("btnConfirmCancel")?.addEventListener("click", function () {
    const resolve = confirmResolve;
    if (!resolve) return;
    hideConfirmation();
    confirmResolve = null;
    resolve(false);
});

document.getElementById("globalConfirmOverlay")?.addEventListener("click", function (e) {
    if (e.target.id === "globalConfirmOverlay") {
        document.getElementById("btnConfirmCancel")?.click();
    }
});


// Stray duplicate closure removed; event listeners above are already registered.

window.addEventListener('resize', function() {
    if (window.innerWidth >= 992) {
        sidebar.classList.remove('active');
        overlay.classList.remove('active');
        if (sidebar.classList.contains('collapsed')) {
            content.classList.add('expanded');
        } else {
            content.classList.remove('expanded');
        }
    } else {
        sidebar.classList.remove('collapsed');
        content.classList.remove('expanded');
    }
});

/* Connection Status */

function loadSidebarMenu() {
    try {
        var nav = document.getElementById("sidebarMenu");
        if (!nav) return;
        var menus = (getLoginData() || {}).menus || [];

        // Company selection is already available in the company dropdown above the sidebar.
        // Hide Utility and company-setting menu branches, and suppress a SysWeb2 Logout
        // entry because this sidebar creates and wires exactly one Logout item below.
        var hiddenMenuIds = {};
        menus.forEach(function (item) {
            var label = String(item.Caption || item.DESCRIPTION || item.Description || "")
                .toLowerCase().replace(/[^a-z]/g, "");
            if (label === "home" || label === "utility" || label === "settingcompany" || label === "companysetting") {
                var id = String(item.MenuID || "").trim();
                if (id) hiddenMenuIds[id] = true;
            }
        });
        var changedHiddenMenus = true;
        while (changedHiddenMenus) {
            changedHiddenMenus = false;
            menus.forEach(function (item) {
                var id = String(item.MenuID || "").trim();
                var parentId = String(item.ParentMenuID || "").trim();
                if (id && parentId && hiddenMenuIds[parentId] && !hiddenMenuIds[id]) {
                    hiddenMenuIds[id] = true;
                    changedHiddenMenus = true;
                }
            });
        }
        menus = menus.filter(function (item) {
            var id = String(item.MenuID || "").trim();
            var label = String(item.Caption || item.DESCRIPTION || item.Description || "")
                .toLowerCase().replace(/[^a-z]/g, "");
            return !hiddenMenuIds[id] && label !== "logout";
        });

        nav.textContent = "";

        function makeAnchor(label, href, css, iconCss) {
            var a = document.createElement("a");
            a.className = css;
            a.href = href;
            var icon = document.createElement("i");
            icon.className = iconCss;
            a.appendChild(icon);
            var span = document.createElement("span");
            span.textContent = label;
            a.appendChild(span);
            return a;
        }
        function safeHref(item) {
            var value = String(item.URL || item.Url || "").trim();
            if (!value || value === "#" || value.indexOf("//") === 0 ||
                !/^[A-Za-z0-9_./?&=%#-]+$/.test(value)) return "";
            return value;
        }
        function labelOf(item) {
            return String(item.Caption || item.DESCRIPTION || item.Description || item.MenuID || "");
        }
        function childrenOf(id) {
            return menus.filter(function (item) {
                return String(item.ParentMenuID || "").trim() === String(id);
            });
        }

        nav.appendChild(makeAnchor("Dashboard", "dashboard.aspx", "nav-link-custom",
            "bi bi-speedometer2 me-3 fs-5"));

        var roots = menus.filter(function (item) {
            var parentId = String(item.ParentMenuID || "").trim();
            return !parentId || parentId === "0";
        });
        roots.sort(function (a, b) {
            return Number(a.COUNTER || 0) - Number(b.COUNTER || 0);
        });
        var rendered = {};
        roots.forEach(function (item, index) {
            var id = String(item.MenuID || "").trim();
            if (!id || rendered[id]) return;
            var kids = childrenOf(id);
            if (kids.length) {
                var groupId = "sysMenu_" + id.replace(/[^A-Za-z0-9_-]/g, "_") + "_" + index;
                var group = document.createElement("div");
                group.className = "nav-menu-group";
                var toggle = makeAnchor(labelOf(item), "#" + groupId,
                    "nav-link-custom nav-parent", "bi bi-folder2 me-3 fs-5");
                toggle.setAttribute("data-bs-toggle", "collapse");
                toggle.setAttribute("role", "button");
                toggle.setAttribute("aria-expanded", "false");
                toggle.setAttribute("aria-controls", groupId);
                var chevron = document.createElement("i");
                chevron.className = "bi bi-chevron-down nav-chevron";
                toggle.appendChild(chevron);
                group.appendChild(toggle);

                var sub = document.createElement("div");
                sub.className = "collapse nav-submenu";
                sub.id = groupId;
                kids.sort(function (a, b) {
                    return Number(a.COUNTER || 0) - Number(b.COUNTER || 0);
                });
                kids.forEach(function (kid) {
                    var href = safeHref(kid);
                    if (!href) return;
                    sub.appendChild(makeAnchor(labelOf(kid), href, "nav-link-custom nav-child",
                        "bi bi-circle me-2"));
                    rendered[String(kid.MenuID)] = true;
                });
                group.appendChild(sub);
                nav.appendChild(group);
                rendered[id] = true;
            } else {
                var directHref = safeHref(item);
                if (!directHref) return;
                nav.appendChild(makeAnchor(labelOf(item), directHref, "nav-link-custom",
                    "bi bi-circle me-3 fs-5"));
                rendered[id] = true;
            }
        });

        menus.forEach(function (item) {
            var id = String(item.MenuID || "").trim();
            var href = safeHref(item);
            if (!id || rendered[id] || !href) return;
            nav.appendChild(makeAnchor(labelOf(item), href, "nav-link-custom nav-child",
                "bi bi-circle me-3"));
            rendered[id] = true;
        });

        var logout = makeAnchor("Logout", "#", "nav-link-custom",
            "bi bi-box-arrow-right me-3 fs-5");
        logout.id = "menuLogout";
        nav.appendChild(logout);

        var page = window.location.pathname.toLowerCase().split("/").pop();
        nav.querySelectorAll("a.nav-child").forEach(function (a) {
            try {
                var u = new URL(a.getAttribute("href"), window.location.href);
                if (page === u.pathname.toLowerCase().split("/").pop() &&
                    window.location.search.toLowerCase() === u.search.toLowerCase()) {
                    a.classList.add("active");
                    var group = a.closest(".nav-submenu");
                    if (group) {
                        group.classList.add("show");
                        var parent = nav.querySelector('[href="#' + group.id + '"]');
                        if (parent) {
                            parent.classList.add("active");
                            parent.setAttribute("aria-expanded", "true");
                        }
                    }
                }
            } catch (ignore) { }
        });
        setActiveMenu();
        attachLogoutEvent();
    } catch (ex) {
        console.error("Failed to load sidebar menu:", ex);
    }
}
function attachLogoutEvent() {
    var btn = document.getElementById("menuLogout");
    if (!btn) return;
    btn.addEventListener("click", async function (e) {
        e.preventDefault();
        let result = await showConfirmation({
            title: "Logout",
            message: "Are you sure you want to logout?",
            yesText: "Yes, Logout"
        });
        if (result)
            await logoutRoutine();
    });
}
function setActiveMenu() {
    // Match page and query parameters exactly; "inspection.aspx" must not
    // also match "inspection.aspx?type=approval".
    const currentPath = window.location.pathname.toLowerCase();
    const currentPage = currentPath.substring(currentPath.lastIndexOf("/") + 1);
    const currentQuery = window.location.search.toLowerCase();

    document.querySelectorAll("#sidebarMenu a:not(.nav-parent)").forEach(function (link) {
        const href = (link.getAttribute("href") || "").toLowerCase();
        if (!href || href === "#" || href.charAt(0) === "#") {
            link.classList.remove("active");
            return;
        }

        const parts = href.split("?");
        const linkPage = parts[0].substring(parts[0].lastIndexOf("/") + 1);
        const linkQuery = parts.length > 1 ? "?" + parts.slice(1).join("?") : "";

        const isMatch = currentPage === linkPage &&
            (linkQuery ? currentQuery === linkQuery : currentQuery === "");

        link.classList.toggle("active", isMatch);
    });
}

/* Company */
function syncLegacyMasterCompanyFields(data) {
    if (!data) return;
    var parts = String(data.curcompany || "").split(";");
    var company = document.getElementById("hfMnCompanyID");
    var location = document.getElementById("hfMnLocationID");
    var companyName = document.getElementById("hfMnCompanyName");
    var employeeID = document.getElementById("hfMnEmployeeID");
    if (company) company.value = parts[0] || "";
    if (location) location.value = parts[1] || "";
    if (companyName) companyName.value = data.curcompanyname || "";
    if (employeeID) employeeID.value = data.employeeid || "";
}

// Keep the legacy Master scroll-position property working on Site1.
(function () {
    var positionField = document.getElementById("hfMnMPPosition");
    if (!positionField) return;

    window.addEventListener("load", function () {
        var position = parseInt(positionField.value, 10);
        if (!isNaN(position)) window.scrollTo(0, position);
    });

    window.addEventListener("scroll", function () {
        positionField.value = String(window.pageYOffset || document.documentElement.scrollTop || 0);
    }, { passive: true });
})();

// Default illustrated avatar used whenever the employee has not uploaded a photo.
var DEFAULT_PROFILE_AVATAR = "https://lh3.googleusercontent.com/aida-public/AB6AXuCRAUnXTKshc_TR2GVRRQZ5z0zeGzxLrNg1eewpo8gBc5hcZ9GZI6HRKxOCfc-PjoY0WaOqKPSH3VDf3jmYBvvyClWVRm5sin4fUu4iKG_SZvWzkoLNgZxhQZ9wQwY-sccaaIvTaapi_LShCDedR22LbaMUdfoTBOKdfYCfMpEjplDE5bGZq0NI6uAtgP4245Uz_WLqH2o9CTzqUyq6Ma66EpEdpI9uQhfXB3eWR3btemh8OxP3mUwbHT_jiNsAZki4xwUi_n9I6i2D";

window.applyPersonalPhotoUrl = function (url) {
    ["imgSidebarPersonalPhoto","imgTopbarPersonalPhoto","imgDropdownPersonalPhoto","imgProfileAvatar"].forEach(function(id) {
        var img = document.getElementById(id);
        if (!img) return;

        var fallbackClass = id === "imgSidebarPersonalPhoto" ? ".sidebar-profile-fallback" :
            (id === "imgTopbarPersonalPhoto" ? ".profile-topbar-fallback" :
            (id === "imgDropdownPersonalPhoto" ? ".profile-dropdown-fallback" : ""));
        var fallback = fallbackClass && img.parentNode ? img.parentNode.querySelector(fallbackClass) : null;

        img.onerror = function () {
            img.classList.add("d-none");
            if (fallback) fallback.classList.remove("d-none");
        };
        img.onload = function () {
            img.classList.remove("d-none");
            if (fallback) fallback.classList.add("d-none");
        };

        // A missing personal photo must show the illustrated default avatar, not an empty area.
        img.src = url || DEFAULT_PROFILE_AVATAR;
    });
};
async function loadPersonalPhoto() {
    var endpoint=document.getElementById("hfPersonalPhotoEndpoint"); if(!endpoint||!endpoint.value)return;
    try { var response=await fetch(endpoint.value,{method:"POST",headers:{"Content-Type":"application/json"},body:"{}"}); if(!response.ok)return; var result=await response.json(); window.applyPersonalPhotoUrl((result.d||{}).url||""); }
    catch(error){console.warn("Unable to load personal photo:",error);}
}

function getMasterCompanyList(data) {
    if (!data) return [];
    if (Array.isArray(data.companylist)) return data.companylist;
    if (typeof data.companylist === "string" && data.companylist.trim()) {
        try {
            var parsed = JSON.parse(data.companylist);
            return Array.isArray(parsed) ? parsed : [];
        } catch (ex) {
            return [];
        }
    }
    return [];
}

function loadCompanyName() {
    var data = getLoginData();
    if (!data) return;
    try {
        var list = getMasterCompanyList(data);
        var originalCompany = String(data.curcompany || "");
        var originalCompanyName = String(data.curcompanyname || "");
        var originalCompanyFullName = String(data.curcompanyfullname || "");
        var current = originalCompany;
        var selected = list.find(function (company) {
            return String(company.companylocation || "") === current;
        });

        // Choose a default only when the login payload has no current company.
        if (!current && list.length) {
            selected = list[0];
            data.curcompany = String(selected.companylocation || "");
            current = data.curcompany;
        }
        if (selected && !String(data.curcompanyname || "").trim())
            data.curcompanyname = selected.companyname || "";
        if (selected && !String(data.curcompanyfullname || "").trim())
            data.curcompanyfullname = selected.companyfullname || "";
        if (!Array.isArray(data.companylist) && list.length)
            data.companylist = list;
        if (typeof setLoginData === "function" &&
            (data.curcompany !== originalCompany || data.curcompanyname !== originalCompanyName ||
             data.curcompanyfullname !== originalCompanyFullName || !Array.isArray(getLoginData().companylist))) {
            setLoginData(data);
        }

        syncLegacyMasterCompanyFields(data);
        var locationLabel = document.getElementById("lblCompanyLocation");
        var companyLabel = document.getElementById("lblCompany");
        var sidebarCompanyLabel = document.getElementById("lblCompanySidebar");
        var sidebarCompanyFullNameLabel = document.getElementById("lblCompanyFullNameSidebar");
        var nikLabel = document.getElementById("lblNIK");
        var userLabel = document.getElementById("lblUserName");
        var userIdLabel = document.getElementById("lblUserID");
        if (locationLabel) locationLabel.innerText = data.curcompany || "";
        if (nikLabel) nikLabel.innerText = data.employeeid || "";
        if (userLabel) userLabel.innerText = data.username || "";
        var topUserLabel = document.getElementById("lblTopUserName");
        var topNikLabel = document.getElementById("lblTopNIK");
        var topCompanyLabel = document.getElementById("lblTopCompany");
        if (topUserLabel) topUserLabel.innerText = data.username || "-";
        if (topNikLabel) topNikLabel.innerText = data.employeeid || "-";
        if (topCompanyLabel) topCompanyLabel.innerText = data.curcompanyname || "-";
        if (companyLabel) companyLabel.innerText = data.curcompanyname || "";
        if (sidebarCompanyLabel) sidebarCompanyLabel.textContent = data.curcompanyname || "";
        if (sidebarCompanyFullNameLabel) sidebarCompanyFullNameLabel.textContent = data.curcompanyfullname || (selected && selected.companyfullname) || "";
        if (userIdLabel) userIdLabel.textContent = data.userid || "";
        if (typeof btnProfileTopBar !== "undefined" && btnProfileTopBar)
            btnProfileTopBar.title = data.username || "";
        if (data.theme === "L")
            document.documentElement.setAttribute("data-bs-theme", "light");
        else
            document.documentElement.setAttribute("data-bs-theme", "dark");
    } catch (ex) {
        console.warn("Unable to render current company in master header:", ex);
    }
}

async function loadCompanyDropdown() {
    var ul = document.getElementById("companyMenu");
    if (!ul) return;
    loadCompanyName();
    var loginData = getLoginData();
    var list = getMasterCompanyList(loginData);
    var current = (document.getElementById("lblCompanyLocation") || {}).innerText || "";
    var hasPending = (getTotalPendingSync() > 0);
    var offline = !navigator.onLine;
    var status = document.getElementById("lblCompanySwitchStatus");
    var search = document.getElementById("txtCompanySearch");

    Array.prototype.slice.call(ul.querySelectorAll(".company-switcher-item")).forEach(function (node) {
        node.parentNode.removeChild(node);
    });
    if (status) status.textContent = hasPending
        ? "Sync pending data before switching company."
        : (offline ? "Connect to the internet to switch company." : list.length + " available workspace(s)");

    list.forEach(function (company) {
        var isActive = String(company.companylocation || "") === String(current);
        var disabled = hasPending || offline;
        var li = document.createElement("li");
        li.className = "company-switcher-item";
        li.dataset.search = String(company.companyname || "").toLowerCase() + " " + String(company.companyfullname || "").toLowerCase() + " " + String(company.companylocation || "").toLowerCase();
        var a = document.createElement("a");
        a.href = "#";
        a.className = "company-switcher-option" + (isActive ? " active" : "") + (disabled && !isActive ? " disabled" : "");
        a.setAttribute("aria-current", isActive ? "true" : "false");
        var mark = document.createElement("span");
        mark.className = "company-switcher-mark";
        mark.innerHTML = '<i class="bi ' + (isActive ? 'bi-check2' : 'bi-building') + '"></i>';
        var copy = document.createElement("span");
        copy.className = "company-switcher-copy";
        var name = document.createElement("strong");
        name.textContent = company.companyname || company.companylocation || "Company";
        var fullName = document.createElement("small");
        fullName.className = "company-switcher-full-name";
        fullName.textContent = company.companyfullname || "";
        copy.appendChild(name);
        copy.appendChild(fullName);
        a.appendChild(mark);
        a.appendChild(copy);
        if (isActive) {
            var active = document.createElement("span");
            active.className = "company-switcher-current";
            active.textContent = "ACTIVE";
            a.appendChild(active);
        }
        a.addEventListener("click", function (e) {
            e.preventDefault();
            if (disabled || isActive) return;
            saveCompany(company.companylocation, company.companyname, company.companyfullname);
        });
        li.appendChild(a);
        ul.appendChild(li);
    });

    if (search && !search.dataset.bound) {
        search.dataset.bound = "1";
        search.addEventListener("input", function () {
            var term = String(search.value || "").toLowerCase().trim();
            Array.prototype.forEach.call(ul.querySelectorAll(".company-switcher-item"), function (item) {
                item.style.display = !term || item.dataset.search.indexOf(term) >= 0 ? "" : "none";
            });
        });
        search.addEventListener("click", function (e) { e.stopPropagation(); });
        search.addEventListener("keydown", function (e) {
            if (e.key === "Escape") {
                search.value = "";
                search.dispatchEvent(new Event("input"));
            }
        });
    }
}
function logout() {
    localStorage.removeItem("loginData");
    window.location = "Login.aspx";
}

function saveCompany(companyLocation, companyName, companyFullName) {
    var current = document.getElementById("lblCompanyLocation").innerText;
    if (current === companyLocation)
        return;

    var data = getLoginData();
    if (data) {
        try {
            data.curcompany = companyLocation;
            data.curcompanyname = companyName;
            data.curcompanyfullname = companyFullName || "";
            setLoginData(data);
        }
        catch (ex) { }
    }

    window.location.href =
        "dashboard.aspx";
}

/* ======================= */
/* COUNT PENDING SYNC */
/* ======================= */
// async function countPendingEntry(type) {

//     return new Promise((resolve) => {

//         const tx = db.transaction("meter", "readonly");
//         const store = tx.objectStore("meter");

//         let count = 0;

//         store.openCursor().onsuccess = function (e) {

//             const cursor = e.target.result;

//             if (!cursor) {
//                 resolve(count);
//                 return;
//             }

//             const item = cursor.value;

//             if (item.Type == type) {

//                 if (item.Flag == "Y") {

//                     if (!item.Ending1 || !item.Ending2)
//                         count++;

//                 }
//                 else {

//                     if (!item.Ending1)
//                         count++;

//                 }

//             }

//             cursor.continue();

//         };

//     });

// }
async function countPendingSyncMeter(type) {
    return new Promise((resolve) => {
        var tx =
            db.transaction(
                "meter",
                "readonly"
            );

    var store =
        tx.objectStore(
            "meter"
        );

    var count = 0;

    store.openCursor().onsuccess =
    function (e) {
        var cursor =
            e.target.result;
        if (cursor) {
            var item =
                cursor.value;
            if (
                item.Type==type &&
                item.Status=="DRAFT"
            ) {
                count++;
            }
            cursor.continue();
        }
        else {
            resolve(count);
        }
    };
});
}
async function countApproval() {
    var data=getLoginData();
    try {
        const res = await fetch("workorder.aspx/getApprovalCounters", {
            method: "POST",
            headers: {
                "Content-Type": "application/json; charset=utf-8"
            },
            body: JSON.stringify({
                companyLocation: data.curcompany,
                section: data.section
            })
        });
        if (!res.ok) {
            throw new Error(`Server error: ${res.status}`);
    }         
    const result = await res.json();
    let pending = result.d.pending || 0;
    let rejected = result.d.rejected || 0;
    let approved = result.d.approved || 0;

    const localStores = await new Promise((resolve, reject) => {

        // Ganti "namaStoreKamu" dengan nama object store yang kamu gunakan
        const transaction = db.transaction("workorder", "readonly");
    const store = transaction.objectStore("workorder");
    const getAllRequest = store.getAll();

    getAllRequest.onsuccess = () => resolve(getAllRequest.result || []);
    getAllRequest.onerror = () => reject(getAllRequest.error);
});

// Only reconcile local approval actions belonging to this exact company/location
// and an authorized section. IndexedDB is shared by all logins on this device.
const companyLocation = (data.curcompany || "").split(";");
const companyId = companyLocation[0] || "";
const locationId = companyLocation[1] || "";
const allowedSections = (data.section || "").split(";").filter(Boolean);
const scopedLocalStores = localStores.filter(item =>
    item.CompanyID === companyId &&
    item.LocationID === locationId &&
    allowedSections.includes(item.SectionID)
);

const jmlPendingLokal = scopedLocalStores.filter(
    item => item.StatusSPV === "PENDING"
).length;
const jmlRejectedLokal = scopedLocalStores.filter(
    item => item.StatusSPV === "PENDING" && item.ActionSPV === "VOID"
).length;
const jmlApprovedLokal = scopedLocalStores.filter(
    item => item.StatusSPV === "PENDING" && item.ActionSPV === "APPROVED"
).length;

// 3. Modifikasi nilai counter berdasarkan logika bisnis kamu
pending = Number(pending) - jmlPendingLokal;
rejected = Number(rejected) + jmlRejectedLokal;
approved = Number(approved) + jmlApprovedLokal;

// Pastikan angka tidak minus jika terjadi anomali data
if (pending < 0) pending = 0;

document.getElementById("lblPendingApproval").innerText = `${pending}`;
document.getElementById("lblApprovedToday").innerText = `${approved}`;
document.getElementById("lblVoid").innerText = `${rejected}`;
}
    catch(ex) {
        alert(ex.message);        
    }
}
async function countPendingWO() {
    if (!db) {
        console.warn("DB not ready");
        return 0;
    }
    return new Promise((resolve) => {
        var tx =
            db.transaction(
                "workorder",
                "readonly"
            );

    var store =
        tx.objectStore(
            "workorder"
        );

    var count = 0;

    store.openCursor().onsuccess =
    function (e) {
        var cursor =
            e.target.result;
        if (cursor) {
            var item =
                cursor.value;
            const login = getLoginData();
            const companyLocation = (login && login.curcompany || "").split(";");
            const allowedSections = (login && login.section || "").split(";").filter(Boolean);
            if (
                ["PENDING", "DRAFT"].includes(item.Status) &&
                item.CompanyID === (companyLocation[0] || "") &&
                item.LocationID === (companyLocation[1] || "") &&
                allowedSections.includes(item.SectionID)
            ) {
                count++;
            }
            cursor.continue();
        }
        else {
            resolve(count);
        }
    };
});
}    
async function countPendingSyncWO() {

    return new Promise((resolve, reject) => {

        let tx = db.transaction("workorder", "readonly");
    let store = tx.objectStore("workorder");

    let req = store.getAll();

    req.onsuccess = function () {

        let data = req.result || [];

        const login = getLoginData();
        const companyLocation = (login.curcompany || "").split(";");
        // Count pending records from every section on this shared device.
        // Upload still filters strictly by the recorded owner.
        let pending = data.filter(x =>
            (x.Status === "DONE" || x.StatusSPV === "PENDING") &&
            x.CompanyID === (companyLocation[0] || "") &&
            x.LocationID === (companyLocation[1] || "")
        );

        resolve(pending.length);
    };

    req.onerror = function () {
        reject(req.error);
    };

});
}
// async function getTotalPendingSync() {
//     var total = 0;
//  var pending = 0;
//     var login = getLoginData();
//     if (!login)
//         return 0;
//     var role = login.role;
//  var page = window.location.pathname.toLowerCase();

//     if (role.WTR) {
//      pending = await countPendingSyncMeter("WTR");
//         total += pending;
//      if (page.indexOf("dashboard.aspx") >= 0) {
//          document.getElementById("syncWater").textContent = pending;
//      }
//  }
//     if (role.ELC) {
//      pending = await countPendingSyncMeter("ELC");
//         total += pending;
//      if (page.indexOf("dashboard.aspx") >= 0) {
//          document.getElementById("syncElectric").textContent = pending;
//      }
//  }

//     if (role.GAS) {
//      pending = await countPendingSyncMeter("GAS");
//         total += pending;
//      if (page.indexOf("dashboard.aspx") >= 0) {
//          document.getElementById("syncGas").textContent = pending;
//      }
//  }
    
//     if (role.canMyWorkOrder) {
//      pending = await countPendingSyncWO();
//         total += pending;
//      if (page.indexOf("dashboard.aspx") >= 0) {
//          document.getElementById("syncWO").textContent = pending;
//      }
//  }
//     return total;
// }
async function calculateMeterSyncStatistics() {

    meterSyncStatistics = {
        draft: 0,
        error: 0,
        synced: 0
    };

    const login = getLoginData();

    if (!login)
        return meterSyncStatistics;

    if (appFeatures.ELC)
        await countMeterStatus("ELC");

    if (appFeatures.WTR)
        await countMeterStatus("WTR");

    if (appFeatures.GAS)
        await countMeterStatus("GAS");

    return meterSyncStatistics;
}
async function countMeterStatus(type) {
    return new Promise((resolve) => {

        let tx = db.transaction("meter", "readonly");
    let store = tx.objectStore("meter");

    let cursor = store.openCursor();

    cursor.onsuccess = function(e){

        let cur = e.target.result;

        if(cur){

            let item = cur.value;

            if(item.Type==type){

                switch(item.Status){

                    case "DRAFT":
                        meterSyncStatistics.draft++;
                        break;

                    case "ERROR":
                        meterSyncStatistics.error++;
                        break;

                    case "SYNCED":
                        meterSyncStatistics.synced++;
                        break;
                }

            }

            cur.continue();
        }
        else{
            resolve();
        }

    };

});

}
// async function calculatePendingSync() {

//     let total = 0;

//     const login = getLoginData();
//     if (!login)
//         return 0;

//     const role = appFeatures;

//     if (role.ELC)
//         total += await countPendingSyncMeter("ELC");

//     if (role.WTR)
//         total += await countPendingSyncMeter("WTR");

//     if (role.GAS)
//         total += await countPendingSyncMeter("GAS");

//     if (role.canMyWorkOrder)
//         total += await countPendingSyncWO();

//     return total;
// }
function getSyncSummary(){

    return {

        pending:
            syncStatistics.meter.draft +
            syncStatistics.wo.draft,

        error:
            syncStatistics.meter.error +
            syncStatistics.wo.error,

        success:
            syncStatistics.meter.synced +
            syncStatistics.wo.synced

    };

}
async function updateTotalPendingSync() {

    if (!db)
        return 0;

    await calculateMeterSyncStatistics();

    let total =
        meterSyncStatistics.draft +
        meterSyncStatistics.error;

    total += await countPendingSyncWO();
    if (typeof countPendingSyncInspections === "function") {
        total += await countPendingSyncInspections();
    }
    totalPendingSync = total;

    const badge =
        document.getElementById("badgePendingSync");

    if (!badge)
        return total;

    if (total > 0) {

        badge.textContent = total;
        badge.classList.remove("d-none");

    }
    else {

        badge.classList.add("d-none");

    }

    return total;

}
function getTotalPendingSync() {
    return totalPendingSync;
}
async function refreshDashboardCounts(summary = null) {
    var page = window.location.pathname.toLowerCase();
    if (page.indexOf("dashboard.aspx") == -1) {
        return;
    }

    const login = getLoginData();
    const role = appFeatures;

    summary = summary || await getMeterDashboardSummary();

    if (role.WTR) {
        document.getElementById("pendingWater").textContent =
            summary.entry.AIR;
        document.getElementById("syncWater").textContent =
            summary.sync.AIR;
    }

    if (role.ELC) {
        document.getElementById("pendingElectric").textContent =
            summary.entry.ELC;
        document.getElementById("syncElectric").textContent =
            summary.sync.ELC;
    }

    if (role.GAS) {
        document.getElementById("pendingGas").textContent =
            summary.entry.GAS;
        document.getElementById("syncGas").textContent =
            summary.sync.GAS;
    }

    if (role.canMyWorkOrder) {
        document.getElementById("pendingWO").textContent =
            await countPendingWO();
    }

    if (role.canApproveWorkOrder) {
        await countApproval();
    }

}
    function normalizeMeter(m){
        if(!m.Status)
            m.Status="NEW";

        if(!m.Ending1)
            m.Ending1="";

        if(!m.Ending2)
            m.Ending2="";

        if(!m.Remark)
            m.Remark="";

        if(!m.Blob)
            m.Blob=null;

        if(!m.FileName)
            m.FileName="";

        if(!m.SyncErrorCode)
            m.SyncErrorCode="";

        if(!m.SyncErrorMessage)
            m.SyncErrorMessage="";

        return m;
    }

    /* ======================= */
    /* SHOW SYNC DETAIL */
    /* ======================= */
    //function showSyncDetail() {
    //    countPendingSync();
    //    var modal = new bootstrap.Modal(document.getElementById("syncDetailModal"));
    //    modal.show();
    //}
    function showSyncToast() {
        let toastEl =
            document.getElementById("syncToast");
        window.syncToastInstance =
            new bootstrap.Toast(
                toastEl,
                {
                    autohide: false
                }
            );
        window.syncToastInstance.show();
    }
    function hideSyncToast() {
        if (window.syncToastInstance)
            window.syncToastInstance.hide();
    }
    function updateSyncProgress(current,total,text) {
        let percent = 0;
        if (total > 0) {
            percent =
                Math.floor(
                    (current / total) * 100
                );
        }

        document.getElementById("syncText").innerText =
            text +
            " (" +
            current +
            "/" +
            total +
            ")";

        document.getElementById("syncPercentText").innerText = percent + "%";

        let bar = document.getElementById("syncProgressBar");
        bar.style.width = percent + "%";
        bar.setAttribute("aria-valuenow",percent);
    }
    function setSyncCompleted() {
        document.getElementById("syncSpinner").style.display = "none";
        updateSyncProgress(1,1,"Sync Completed ✔");
    }
    // function setSyncError() {
    //     document.getElementById("syncSpinner").style.display = "none";
    //     updateSyncProgress(0,1,"Sync Failed ❌");
    // }
    function resetSyncToast() {
        document.getElementById("syncSpinner").style.display = "inline-block";
        updateSyncProgress(0,1,"Preparing sync...");
    }

    async function syncAllData() {
        if (syncRunning)
            return;

        syncRunning = true;    
        try {
            resetSyncToast();
            showSyncToast();
            meterSyncCache = null;
            //await updateTotalPendingSync();
            let login = getLoginData();
            if (!login) return;
            if (!navigator.onLine) {
                throw new Error("Sync membutuhkan koneksi internet. Data offline tetap tersimpan dan belum dihapus.");
            }

            let role = appFeatures;
            let totalSteps = 0;
            const hasMeterRole = role.ELC || role.WTR || role.GAS;

            if (hasMeterRole) totalSteps += 3; // period preflight, upload meter, post-upload reconciliation
            if (role.canMyWorkOrder || role.canApproveWorkOrder) totalSteps++; // upload WO / SPV actions
            if (role.canApproveInspection) totalSteps++; // sync SPV inspection approvals and prepare offline cache
            if (role.ELC) totalSteps++;
            if (role.WTR) totalSteps++;
            if (role.GAS) totalSteps++;
            if (role.canMyWorkOrder || role.canApproveWorkOrder) totalSteps += 2; // download WO and WO checklist
            if (role.canInputInspection) totalSteps += 2; // upload pending inspections and download inspection data

            let step = 0;

            // METER PERIOD PREFLIGHT
            if (hasMeterRole) {
                const companyLocation = login.curcompany.split(";");
                const companyId = companyLocation[0];
                const locationId = companyLocation[1];

                step++;
                updateSyncProgress(step, totalSteps, "Checking active meter period");
                const meterState = await fetchMeterSyncState(companyId, locationId);
                await cleanupOldMeterPeriods(companyId, locationId, meterState.ActivePeriod);
                await reconcileLocalMeterRecords(companyId, locationId, meterState);
            }

            // UPLOAD METER
            if (hasMeterRole) {
                step++;
                updateSyncProgress(step,totalSteps,"Uploading meter");
                await uploadPendingMeter();
                await updateTotalPendingSync();
            }
            if (role.canMyWorkOrder || role.canApproveWorkOrder) {
                step++;
                updateSyncProgress(step,totalSteps,"Uploading workorder");
                await uploadPendingWO();
            }
            if (role.canInputInspection) {
                // Refresh the authoritative Inspection Type/template snapshot before
                // examining pending offline transactions. Compatible drafts are reconciled
                // conservatively; incompatible records remain untouched in IndexedDB.
                step++;
                updateSyncProgress(step, totalSteps, "Downloading inspection masters/templates");
                await getInspectionData();

                step++;
                updateSyncProgress(step, totalSteps, "Uploading inspections");
                await uploadPendingInspections();
            }
            if (role.canApproveInspection) {
                step++;
                updateSyncProgress(step, totalSteps, "Syncing SPV inspection approvals");
                if (typeof window.syncInspectionApprovalOffline !== "function")
                    throw new Error("Modul global sync approval inspeksi belum dimuat.");
                const approvalSync = await window.syncInspectionApprovalOffline(login);
                if (approvalSync.conflicts)
                    showToast(approvalSync.conflicts + " approval inspeksi konflik; aksi tetap tersimpan untuk diperiksa.", "warning");
            }

            // DOWNLOAD METER
            if (role.ELC) {
                step++;
                updateSyncProgress(step,totalSteps,"Downloading meter ELC");
                await downloadMeter("ELC");
            }
            if (role.WTR) {
                step++;
                updateSyncProgress(step,totalSteps,"Downloading meter WTR");
                await downloadMeter("AIR");
            }
            if (role.GAS) {
                step++;
                updateSyncProgress(step,totalSteps,"Downloading meter GAS");
                await downloadMeter("GAS");
            }

            // RECONCILE METER STATE AFTER ALL SERVER DOWNLOADS AND UPLOADS
            if (hasMeterRole) {
                step++;
                updateSyncProgress(step, totalSteps, "Reconciling meter records");
                try {
                    const companyLocation = login.curcompany.split(";");
                    const companyId = companyLocation[0];
                    const locationId = companyLocation[1];
                    const meterState = await fetchMeterSyncState(companyId, locationId);
                    await cleanupOldMeterPeriods(companyId, locationId, meterState.ActivePeriod);
                    await reconcileLocalMeterRecords(companyId, locationId, meterState);

                    const latestLogin = getLoginData() || login;
                    latestLogin.lastMeterPeriod = meterState.ActivePeriod;
                    setLoginData(latestLogin);
                }
                catch (meterReconcileError) {
                    console.error("Meter state reconciliation failed:", meterReconcileError);
                    showToast("Meter sudah di-upload/download, tetapi pemeriksaan ulang data meter belum berhasil: " +
                        (meterReconcileError.message || meterReconcileError), "warning");
                }
            }

            // DOWNLOAD WO
            if (role.canMyWorkOrder || role.canApproveWorkOrder) {
                step++;
                updateSyncProgress(step,totalSteps,"Downloading workorder");
                await downloadWorkOrder();
                // step++;
                // updateSyncProgress(step,totalSteps,"Downloading employee");
                // await getEmployees();
                step++;
                updateSyncProgress(step,totalSteps,"Downloading checklist");
                await getCheckList();
            }
            window.dispatchEvent(new CustomEvent("syncCompleted"));

            // FINISH
            updateSyncProgress(totalSteps,totalSteps,"Sync Completed ✔");
            //await updateTotalPendingSync();
            var page = window.location.pathname.toLowerCase();
            const summary =
                await getMeterDashboardSummary();

            if (page.indexOf("dashboard.aspx") >= 0) {
                await refreshDashboardCounts(summary);
            }
            await updateTotalPendingSync(summary);

            hideSyncToast();
        }
        catch (err) {
            const message = err && err.message ? err.message : String(err || "Unknown error");
            console.error("Sync All Data failed:", err);
            updateSyncProgress(0, 1, "Sync Failed: " + message);
            showToast("Sync gagal: " + message, "warning");
        }
        finally {
            syncRunning = false;
        }    
    }

    async function uploadPendingMeter() {
        const login = getLoginData();
        const [companyId, locationId] = login.curcompany.split(";");
        const userId = login.employeeid;
        const allPendingList = await new Promise(function(resolve,reject) {
            const tx = db.transaction("meter","readonly");
            const req = tx.objectStore("meter").index("by_company_location_status")
                .getAll(IDBKeyRange.only([companyId,locationId,"DRAFT"]));
            req.onsuccess = function(){ resolve(req.result || []); };
            req.onerror = function(){ reject(req.error); };
        });

        // A record restored from UTL1 deletion must remain available for correction.
        // Do not immediately re-upload its old ending in the same Sync cycle (or a later
        // cycle) until the technician changes an ending value and explicitly saves it.
        const waitingRevisionList = allPendingList.filter(function(m) {
            return String(m.SyncAction || "").toUpperCase() === "UTL1_DELETED";
        });
        const pendingList = allPendingList.filter(function(m) {
            return String(m.SyncAction || "").toUpperCase() !== "UTL1_DELETED";
        });
        if (waitingRevisionList.length) {
            showToast(waitingRevisionList.length +
                " meter yang dihapus dari UTL1 tetap DRAFT dan menunggu revisi ending sebelum di-upload.", "info");
        }
        if (!pendingList.length) return;

        const successMeterNos = [];
        let uploadedCount = 0;
        const maxRequestChars = 1800000;

        async function sendMeterBatch(batch) {
            const photoList = [];
            batch.forEach(function(m) {
                const beforeBlob = m.BlobBefore || m.Blob || null;
                const beforeName = m.FileNameBefore || m.FileName || "";
                const afterBlob = m.BlobAfter || null;
                const afterName = m.FileNameAfter || "";
                if (beforeBlob && beforeName) photoList.push({
                    FileName: beforeName, OrderNo: String(m.Type) + "|" + String(m.MeterNo) + "|BEFORE", Blob: beforeBlob
                });
                if (afterBlob && afterName) photoList.push({
                    FileName: afterName, OrderNo: String(m.Type) + "|" + String(m.MeterNo) + "|AFTER", Blob: afterBlob
                });
            });
            const photos = await convertPhotosToBase64(photoList);
            const photoMap = {};
            photos.forEach(function(p){ photoMap[p.OrderNo] = p.Base64; });

            const uploadItems = batch.map(function(m) {
                const item = Object.assign({}, m);
                delete item.Blob; delete item.BlobBefore; delete item.BlobAfter;
                delete item.SyncAction; // client-only hold flag; never send it to UTL1
                item.Base64Before = photoMap[String(m.Type) + "|" + String(m.MeterNo) + "|BEFORE"] || "";
                item.Base64After = photoMap[String(m.Type) + "|" + String(m.MeterNo) + "|AFTER"] || "";
                // Legacy property is not sent; server accepts Base64 as BEFORE from older clients.
                delete item.Base64;
                return item;
            });
            const bodyText = JSON.stringify({
                meterList: uploadItems, companyId: companyId, locationId: locationId, userId: userId
            });
            if (bodyText.length > maxRequestChars) {
                if (batch.length > 1) {
                    const middle = Math.ceil(batch.length / 2);
                    await sendMeterBatch(batch.slice(0, middle));
                    await sendMeterBatch(batch.slice(middle));
                    return;
                }
                showToast("Meter " + batch[0].MeterNo + " dilewati karena payload foto melebihi batas request. Data lokal tetap pending.", "warning");
                return;
            }

            const response = await fetch("meterreading.aspx/uploadMeter", {
                method: "POST", headers: { "Content-Type": "application/json" }, body: bodyText
            });
            const responseText = await response.text();
            let envelope;
            try { envelope = JSON.parse(responseText); }
            catch (_) { throw new Error("Respons upload meter bukan JSON (HTTP " + response.status + ")."); }
            const result = envelope && envelope.d ? envelope.d : envelope;
            if (!response.ok || !result || result.Success !== true)
                throw new Error((result && result.Message) || ("Upload meter gagal (HTTP " + response.status + ")."));

            const failedByKey = new Map((result.FailedItems || []).map(function(x) {
                return [String(x.Type) + "|" + String(x.MeterNo), x];
            }));
            const localStateChanges = [];
            await new Promise(function(resolve,reject) {
                const tx = db.transaction("meter","readwrite");
                const store = tx.objectStore("meter");
                batch.forEach(function(m) {
                    const key = String(m.Type) + "|" + String(m.MeterNo);
                    const failedItem = failedByKey.get(key);
                    if (failedItem) {
                        const errorMessage = String(failedItem.ErrorMessage || "Meter upload was rejected.");
                        m.SyncErrorMessage = errorMessage;

                        if (/meter\s+terminated/i.test(errorMessage)) {
                            markMeterTerminated(m);
                        } else {
                            m.SyncErrorCode = "SYNC_FAILED";
                        }

                        store.put(m);
                        localStateChanges.push({
                            Type: m.Type,
                            MeterNo: m.MeterNo,
                            Period: m.Period,
                            Status: m.Status,
                            Terminated: m.Terminated === true,
                            SyncErrorCode: m.SyncErrorCode || "",
                            SyncErrorMessage: m.SyncErrorMessage || ""
                        });
                        return;
                    }

                    m.Status = "SYNCED";
                    m.SyncErrorCode = "";
                    m.SyncErrorMessage = "";
                    m.Terminated = false;
                    m.SyncAction = "";
                    store.put(m);
                    successMeterNos.push(m.MeterNo);
                });
                tx.oncomplete = resolve;
                tx.onerror = function(){ reject(tx.error); };
                tx.onabort = function(){ reject(tx.error || new Error("Meter status update aborted.")); };
            });
            dispatchMeterLocalStateChanged(companyId, locationId, localStateChanges);
            uploadedCount += batch.length;
            updateSyncProgress(uploadedCount, pendingList.length, "Upload Meter");
        }

        for (let i = 0; i < pendingList.length; i += 50)
            await sendMeterBatch(pendingList.slice(i, i + 50));

        document.dispatchEvent(new CustomEvent("meterSyncCompleted", {
            detail: { companyId: companyId, locationId: locationId, syncedMeterNos: successMeterNos }
        }));
    }
    async function downloadMeter(type) {
        const login = getLoginData();
        const [companyId, locationId] = login.curcompany.split(";");

        try {

            // ===============================
            // Ambil dari server hanya sekali
            // ===============================
            if (meterSyncCache == null) {

                const response = await fetch("meterreading.aspx/getMeter", {
                    method: "POST",
                    headers: {
                        "Content-Type": "application/json"
                    },
                    body: JSON.stringify({
                        companyId: companyId,
                        locationId: locationId,
                        lastSync: login.lastMeterSync || "",
                        lastPeriod: login.lastMeterPeriod || "",
                        isELC: appFeatures.ELC,
                        isWTR: appFeatures.WTR,
                        isGAS: appFeatures.GAS
                    })
                });

                if (!response.ok) {
                    const text = await response.text();
                    console.log(text);
                    throw new Error("Download meter failed, Status=" + response.status);
                }

                meterSyncCache = await response.json();
                meterSyncCache = meterSyncCache.d; // hasil WebMethod ASP.NET
            }

            // ===============================
            // Apply data sesuai type
            // ===============================
            await applyMeterType(type, meterSyncCache);

            // ===============================
            // Simpan info sync (cukup sekali)
            // ===============================
            if(type=="GAS" ||
               (!appFeatures.GAS && type=="AIR") ||
               (!appFeatures.GAS && !appFeatures.WTR && type=="ELC")){

                login.lastMeterSync = meterSyncCache.ServerTime || login.lastMeterSync || "";
                const activeMeterPeriod = String(meterSyncCache.ActivePeriod || "").trim();
                if (activeMeterPeriod)
                    login.lastMeterPeriod = activeMeterPeriod;

                setLoginData(login);

            }
            document.dispatchEvent(
                new CustomEvent(
                    "meterDownloadCompleted",
                    {
                        detail: {
                            companyId,
                            locationId
                            }
                    }
                )
            );

        }
        catch (err) {
            console.error("downloadMeter error", err);
            throw err; // supaya syncAllData masuk ke catch utama
        }
    }
    async function applyMeterType(type, result) {
        const inserts = (result.Insert || []).filter(x => x.Type == type);
        const updates = (result.Update || []).filter(x => x.Type == type);
        const deletes = (result.Delete || []).filter(x => x.Type == type);
        const localStateChanges = [];

        // ===============================
        // FULL DOWNLOAD
        // ===============================
        if (result.FullDownload) {

            await deleteAllMeterByType(type, true);

            await new Promise((resolve,reject)=>{

                const tx = db.transaction(["meter"], "readwrite");
            const store = tx.objectStore("meter");

            inserts.forEach(function (meter) {
                const request = store.get([
                    meter.CompanyID,
                    meter.LocationID,
                    meter.Type,
                    meter.MeterNo
                ]);
                request.onsuccess = function () {
                    const local = request.result;
                    const localStatus = String(local && local.Status || "").trim().toUpperCase();
                    // Keep locally entered readings after a failed upload. A full master
                    // refresh must not overwrite a draft for the same meter key.
                    if (local && localStatus === "DRAFT")
                        return;

                    meter.BarcodeNo = getBarcodeNo(meter.MeterNo);
                    store.put(normalizeMeter(meter));
                };
            });

        tx.oncomplete=resolve;
        tx.onerror=reject;

    });

}
else {
    // Apply the entire delta in one IndexedDB transaction. Every lookup and
    // corresponding write stays in this transaction, avoiding a round-trip
    // transaction per meter while preserving draft/reopened behavior.
    await new Promise((resolve, reject) => {
        const tx = db.transaction(["meter"], "readwrite");
        const store = tx.objectStore("meter");

        tx.oncomplete = resolve;
        tx.onerror = () => reject(tx.error || new Error("Meter delta update failed"));
        tx.onabort = () => reject(tx.error || new Error("Meter delta update aborted"));

        // INSERT
        inserts.forEach(function (meter) {
            const request = store.get([
                meter.CompanyID,
                meter.LocationID,
                meter.Type,
                meter.MeterNo
            ]);
            request.onsuccess = function () {
                const local = request.result;
                const localStatus = String(local && local.Status || "").trim().toUpperCase();
                // Do not replace an offline draft while processing the server delta.
                // A new active master row does replace an earlier terminal error because
                // it proves that the meter has been reactivated in UTL1.
                if (local && localStatus === "DRAFT")
                    return;

                meter.BarcodeNo = getBarcodeNo(meter.MeterNo);
                store.put(normalizeMeter(meter));
            };
        });

        // UPDATE
        updates.forEach(function (meter) {
            const request = store.get([
                meter.CompanyID,
                meter.LocationID,
                meter.Type,
                meter.MeterNo
            ]);
            request.onsuccess = function () {
                const local = request.result;
                meter.BarcodeNo = getBarcodeNo(meter.MeterNo);

                if (!local) {
                    store.put(normalizeMeter(meter));
                    return;
                }

                // A locally saved reading (including a record restored after UTL1 deletion)
                // must not be reset by a master-data delta before the technician reviews it.
                if (String(local.Status || "").trim().toUpperCase() === "DRAFT")
                    return;

                if (meter.Status === "REOPENED") {
                    store.put(meter);
                    return;
                }

                Object.assign(local, meter);
                resetMeterReading(local);
                store.put(normalizeMeter(local));
            };
        });

        // DELETE
        deletes.forEach(function (meter) {
            const request = store.get([
                meter.CompanyID,
                meter.LocationID,
                meter.Type,
                meter.MeterNo
            ]);
            request.onsuccess = function () {
                const local = request.result;
                if (!local) return;

                if (local.Status === "DRAFT" ||
                    (local.Status === "ERROR" &&
                     (local.Terminated === true || local.SyncErrorCode === "TERMINATED"))) {
                    const terminated = markMeterTerminated(local);
                    store.put(terminated);
                    localStateChanges.push({
                        Type: local.Type,
                        MeterNo: local.MeterNo,
                        Period: local.Period,
                        Status: terminated.Status,
                        Terminated: true,
                        SyncErrorCode: terminated.SyncErrorCode,
                        SyncErrorMessage: terminated.SyncErrorMessage
                    });
                    return;
                }

                // A server-terminated meter no longer belongs in the local active list.
                store.delete([
                    meter.CompanyID,
                    meter.LocationID,
                    meter.Type,
                    meter.MeterNo
                ]);
                localStateChanges.push({
                    Type: meter.Type,
                    MeterNo: meter.MeterNo,
                    Status: "REMOVED"
                });
            };
        });
    });
}
const loginForMeterState = getLoginData() || {};
const meterCompanyLocation = String(loginForMeterState.curcompany || "").split(";");
dispatchMeterLocalStateChanged(
    meterCompanyLocation[0] || "",
    meterCompanyLocation[1] || "",
    localStateChanges
);

await refreshMeterUI();

}
function markMeterTerminated(m){
m.Status="ERROR";
m.Terminated=true;
m.SyncErrorCode="TERMINATED";
m.SyncErrorMessage =
    String(m.SyncErrorMessage || "Meter has been terminated.");
return m;
}
function meterPeriodKey(value) {
    if (value === null || value === undefined || value === "")
        return "";

    if (value instanceof Date) {
        if (isNaN(value.getTime())) return "";
        return value.getFullYear() + "-" +
            String(value.getMonth() + 1).padStart(2, "0") + "-" +
            String(value.getDate()).padStart(2, "0");
    }

    const raw = String(value).trim();
    if (!raw) return "";

    const iso = raw.match(/^(\d{4})[-/](\d{1,2})[-/](\d{1,2})(?:$|[T\s])/);
    if (iso)
        return iso[1] + "-" + String(iso[2]).padStart(2, "0") + "-" + String(iso[3]).padStart(2, "0");

    const jsonDate = raw.match(/Date\((-?\d+)(?:[+-]\d+)?\)/i);
    let date = null;
    if (jsonDate)
        date = new Date(Number(jsonDate[1]));
    else if (/^-?\d{10,13}$/.test(raw)) {
        const numeric = Number(raw);
        date = new Date(raw.replace("-", "").length <= 10 ? numeric * 1000 : numeric);
    } else {
        date = new Date(raw);
    }

    if (!date || isNaN(date.getTime())) return "";
    return date.getFullYear() + "-" +
        String(date.getMonth() + 1).padStart(2, "0") + "-" +
        String(date.getDate()).padStart(2, "0");
}
function meterStateKey(type, meterNo) {
    return String(type || "").trim().toUpperCase() + "|" +
        String(meterNo || "").trim();
}
async function fetchMeterSyncState(companyId, locationId) {
    const response = await fetch("meterreading.aspx/getMeterSyncState", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ companyId: companyId, locationId: locationId })
    });
    const responseText = await response.text();
    let envelope;
    try {
        envelope = JSON.parse(responseText);
    } catch (_) {
        throw new Error("Respons pemeriksaan meter bukan JSON (HTTP " + response.status + ").");
    }

    const state = envelope && envelope.d ? envelope.d : envelope;
    if (!response.ok || !state || !state.ActivePeriod)
        throw new Error((state && state.Message) || ("Gagal membaca Active Period meter (HTTP " + response.status + ")."));

    state.ServerSyncedMeters = Array.isArray(state.ServerSyncedMeters) ? state.ServerSyncedMeters : [];
    state.TerminatedMeters = Array.isArray(state.TerminatedMeters) ? state.TerminatedMeters : [];
    return state;
}
function dispatchMeterLocalStateChanged(companyId, locationId, meters) {
    if (!meters || !meters.length) return;
    document.dispatchEvent(new CustomEvent("meterLocalStateChanged", {
        detail: {
            companyId: companyId,
            locationId: locationId,
            meters: meters
        }
    }));
}
async function cleanupOldMeterPeriods(companyId, locationId, activePeriod) {
    const activePeriodKey = meterPeriodKey(activePeriod);
    if (!activePeriodKey)
        throw new Error("Active Period meter dari server tidak valid.");

    const deletedMeters = [];
    await new Promise((resolve, reject) => {
        const tx = db.transaction(["meter"], "readwrite");
        const store = tx.objectStore("meter");
        const index = store.index("by_company_location");
        const request = index.openCursor(IDBKeyRange.only([companyId, locationId]));

        request.onsuccess = function (event) {
            const cursor = event.target.result;
            if (!cursor) return;

            const local = cursor.value;
            const localPeriodKey = meterPeriodKey(local.Period);
            if (localPeriodKey && localPeriodKey !== activePeriodKey) {
                deletedMeters.push({
                    Type: local.Type,
                    MeterNo: local.MeterNo,
                    Period: local.Period,
                    Status: "REMOVED"
                });
                cursor.delete();
            }
            cursor.continue();
        };
        request.onerror = function () { reject(request.error || new Error("Gagal membaca cache meter lokal.")); };
        tx.oncomplete = resolve;
        tx.onerror = function () { reject(tx.error || new Error("Gagal membersihkan cache meter periode lama.")); };
        tx.onabort = function () { reject(tx.error || new Error("Pembersihan cache meter dibatalkan.")); };
    });

    dispatchMeterLocalStateChanged(companyId, locationId, deletedMeters);
    if (deletedMeters.length) {
        showToast(deletedMeters.length + " data meter dari periode lama dibersihkan dari perangkat.", "info");
    }
    return deletedMeters.length;
}
async function reconcileLocalMeterRecords(companyId, locationId, state) {
    const activePeriodKey = meterPeriodKey(state && state.ActivePeriod);
    if (!activePeriodKey)
        throw new Error("Active Period meter tidak tersedia untuk rekonsiliasi.");

    const serverKeys = new Set((state.ServerSyncedMeters || []).map(item =>
        meterStateKey(item.Type, item.MeterNo)));
    const terminatedKeys = new Set((state.TerminatedMeters || []).map(item =>
        meterStateKey(item.Type, item.MeterNo)));
    const changedMeters = [];

    await new Promise((resolve, reject) => {
        const tx = db.transaction(["meter"], "readwrite");
        const store = tx.objectStore("meter");
        const index = store.index("by_company_location");
        const request = index.openCursor(IDBKeyRange.only([companyId, locationId]));

        request.onsuccess = function (event) {
            const cursor = event.target.result;
            if (!cursor) return;

            const local = cursor.value;
            const localPeriodKey = meterPeriodKey(local.Period);
            const status = String(local.Status || "").trim().toUpperCase();
            const key = meterStateKey(local.Type, local.MeterNo);
            const isTerminated = terminatedKeys.has(key);
            let changed = false;

            if (localPeriodKey === activePeriodKey && status === "DRAFT") {
                if (isTerminated) {
                    markMeterTerminated(local);
                    changed = true;
                } else if (serverKeys.has(key)) {
                    // The server row may have been inserted even though the browser
                    // did not persist its local SYNCED flag (for example, a lost response).
                    // Do not retry an INSERT that would only return "Has been uploaded".
                    local.Status = "SYNCED";
                    local.Terminated = false;
                    local.SyncErrorCode = "";
                    local.SyncErrorMessage = "";
                    local.SyncAction = "";
                    changed = true;
                }
            }
            else if (localPeriodKey === activePeriodKey && status === "SYNCED" && !serverKeys.has(key)) {
                if (isTerminated) {
                    markMeterTerminated(local);
                } else {
                    local.Status = "DRAFT";
                    local.Terminated = false;
                    local.SyncErrorCode = "";
                    local.SyncErrorMessage = "";
                    local.SyncAction = "UTL1_DELETED";
                }
                changed = true;
            }

            if (changed) {
                cursor.update(local);
                changedMeters.push({
                    Type: local.Type,
                    MeterNo: local.MeterNo,
                    Period: local.Period,
                    Status: local.Status,
                    Terminated: local.Terminated === true,
                    SyncErrorCode: local.SyncErrorCode || "",
                    SyncErrorMessage: local.SyncErrorMessage || "",
                    SyncAction: local.SyncAction || ""
                });
            }
            cursor.continue();
        };
        request.onerror = function () { reject(request.error || new Error("Gagal membaca cache meter untuk rekonsiliasi.")); };
        tx.oncomplete = resolve;
        tx.onerror = function () { reject(tx.error || new Error("Gagal merekonsiliasi cache meter.")); };
        tx.onabort = function () { reject(tx.error || new Error("Rekonsiliasi cache meter dibatalkan.")); };
    });

    dispatchMeterLocalStateChanged(companyId, locationId, changedMeters);

    const redrafted = changedMeters.filter(item => item.Status === "DRAFT").length;
    const terminated = changedMeters.filter(item => item.SyncErrorCode === "TERMINATED").length;
    if (redrafted)
        showToast(redrafted + " meter yang sudah dihapus dari UTL1 dibuka kembali sebagai DRAFT.", "info");
    if (terminated)
        showToast(terminated + " meter sudah TERMINATED di UTL1 dan tidak akan di-upload lagi.", "warning");

    return changedMeters;
}
async function deleteAllMeterByType(type, keepDraft){

const login=getLoginData();
const companyLocation=String(login.curcompany || "").split(";");
const companyId=companyLocation[0];
const locationId=companyLocation[1];
const removedMeters=[];

return new Promise((resolve,reject)=>{

const tx=db.transaction("meter","readwrite");
const store=tx.objectStore("meter");
const index=store.index("by_company_location");
const req=index.openCursor(IDBKeyRange.only([companyId,locationId]));

req.onsuccess=function(e){
    const cursor=e.target.result;
    if(!cursor) return;

    const local=cursor.value;
    if(local.Type!=type){
        cursor.continue();
        return;
    }

    const localStatus = String(local.Status || "").trim().toUpperCase();
    const isTerminatedError = localStatus === "ERROR" &&
        (local.Terminated === true ||
         String(local.SyncErrorCode || "").trim().toUpperCase() === "TERMINATED");
    if (keepDraft && (localStatus === "DRAFT" || isTerminatedError)) {
        cursor.continue();
        return;
    }

    removedMeters.push({
        Type: local.Type,
        MeterNo: local.MeterNo,
        Period: local.Period,
        Status: "REMOVED"
    });
    cursor.delete();
    cursor.continue();
};

tx.oncomplete=()=>{
    dispatchMeterLocalStateChanged(companyId,locationId,removedMeters);
    resolve();
};
tx.onerror=e=>reject(e.target.error);
tx.onabort=()=>reject(tx.error || new Error("Meter cache refresh aborted."));

});
}
function resetMeterReading(m){
    m.Ending1="";
    m.Ending2="";
    m.Remark="";
    m.Blob="";
    m.FileName="";
    m.Status="NEW";
    m.SyncErrorCode="";
    m.SyncErrorMessage="";
    return m;
}
// async function deleteMeterByCompanyLocation(companyId, locationId) {
//     return new Promise((resolve, reject) => {

//         let tx = db.transaction(["meter"], "readwrite");
//         let store = tx.objectStore("meter");
//         let index = store.index("by_company_location");

//         let req = index.openCursor(
//             IDBKeyRange.only([companyId, locationId])
//         );

//         req.onsuccess = function (e) {

//             let cursor = e.target.result;

//             if (cursor) {

//                 cursor.delete();
//                 cursor.continue();

//             }

//         };

//         req.onerror = function (e) {
//             reject(e.target.error);
//         };

//         tx.oncomplete = function () {
//             resolve();
//         };

//         tx.onerror = function (e) {
//             reject(e.target.error);
//         };

//     });

// }
function putMeter(data) {
    return new Promise((resolve, reject) => {
        const tx = db.transaction(["meter"], "readwrite");
    const store = tx.objectStore("meter");
    const req = store.put(data);

    req.onsuccess = () => resolve();
    req.onerror = e => reject(e.target.error);
});
}

function getMeterByKey(companyId, locationId, type, meterNo) {
    return new Promise((resolve, reject) => {
        const tx = db.transaction(["meter"], "readonly");
    const store = tx.objectStore("meter");

    const req = store.get([companyId, locationId, type, meterNo]);

    req.onsuccess = () => resolve(req.result);
    req.onerror = e => reject(e.target.error);
});
}

function deleteMeterByKey(companyId, locationId, type, meterNo, period) {
    // Meter object store keyPath contains four fields; Period is a data field,
    // not part of the primary key.
    return new Promise((resolve, reject) => {
        const tx = db.transaction(["meter"], "readwrite");
        tx.objectStore("meter").delete([companyId, locationId, type, meterNo]);
        tx.oncomplete = resolve;
        tx.onerror = () => reject(tx.error || new Error("Meter delete failed"));
        tx.onabort = () => reject(tx.error || new Error("Meter delete aborted"));
    });
}

async function downloadWorkOrder() {
    let data = getLoginData();
    let newLastSync = null;
    try {
        if (!navigator.onLine) return;
        updateSyncProgress(0, 1, "Download WorkOrder");

        let response = await fetch("workorder.aspx/getWorkOrders?type=entry", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
                companyLocation: data.curcompany,
                section: data.section,
                lastSync: data.lastsyncw,
                isApprovalMode: false,
                status: "",
                keyhd: 0,
                unused: null
            })
        });

        const responseText = await response.text();
        let result;
        try {
            result = JSON.parse(responseText);
        } catch (_) {
            if (!response.ok) {
                console.error("Download WO HTTP error:", response.status, responseText);
                throw new Error("Download WO gagal (HTTP " + response.status + "). Respons server: " +
                    responseText.substring(0, 1200));
            }
            throw new Error("Respons download WO bukan JSON: " + responseText.substring(0, 500));
        }

        if (!response.ok) {
            const serverError = result && result.Message
                ? result.Message
                : (result && result.d && result.d.message ? result.d.message : responseText);
            console.error("Download WO HTTP error:", response.status, result);
            throw new Error("Download WO gagal (HTTP " + response.status + "): " + serverError);
        }

        let workorders = result.d.data;
        newLastSync = result.d.serverTime;
        if (!workorders) return;

        // Simpan semua WONumber server untuk kebutuhan pembersihan/delete lokal nanti
        var serverKeys = new Set();

        // =================================================================
        // PROSES 1: SIMPAN/UPDATE WORKORDERS UTAMA
        // =================================================================
        // One transaction reads local headers and applies all safe server
        // updates. Reuse this local snapshot to protect unfinished records.
        const protectedLocalKeys = await new Promise((resolve, reject) => {
            const tx = db.transaction("workorder", "readwrite");
            const store = tx.objectStore("workorder");
            const protectedKeys = new Set();
            const readRequest = store.getAll();

            readRequest.onsuccess = function () {
                const localByKey = new Map();
                (readRequest.result || []).forEach(function (localWO) {
                    localByKey.set(String(localWO.KeyHD), localWO);
                    if (localWO.Status === "DRAFT" || localWO.Status === "DONE")
                        protectedKeys.add(Number(localWO.KeyHD));
                });

                workorders.forEach(function (wo) {
                    serverKeys.add(wo.KeyHD);
                    const existingData = localByKey.get(String(wo.KeyHD));
                    if (existingData && (
                        wo.Status === "PENDING" ||
                        existingData.Status === "DRAFT" ||
                        existingData.Status === "DONE"
                    )) return;

                    store.put({
                        KeyHD: wo.KeyHD,
                        CompanyID: wo.CompanyID,
                        LocationID: wo.LocationID,
                        WONo: wo.WONo,
                        WODate: wo.WODate,
                        EquipmentCode: wo.EquipmentCode,
                        LocationNo: wo.LocationNo,
                        Description: wo.Description,
                        Status: wo.Status,
                        TemplateWOPM: wo.TemplateWOPM,
                        ReasonVoid: wo.ReasonVoid,
                        IsCompleteDC: wo.IsCompleteDC,
                        IsSampling: wo.IsSampling,
                        TemplateJSON: wo.TemplateJSON,
                        DataCheckListJSON: wo.DataCheckListJSON,
                        DataPhotoJSON: wo.DataPhotoJSON,
                        EmployeeJSON: wo.EmployeeJSON,
                        SectionID: wo.SectionID,
                        LastUpdated: wo.LastUpdated,
                        StatusSPV: "",
                        ActionSPV: "",
                        InspectionOwnerID: (existingData && existingData.InspectionOwnerID) || "",
                        SupervisorActionOwnerID: (existingData && existingData.SupervisorActionOwnerID) || "",
                        ModelCode: wo.ModelCode
                    });
                });
            };

            readRequest.onerror = () => reject(readRequest.error);
            tx.oncomplete = () => resolve(protectedKeys);
            tx.onerror = () => reject(tx.error || new Error("WorkOrder header cache update failed"));
            tx.onabort = () => reject(tx.error || new Error("WorkOrder header cache update aborted"));
        });

        // =================================================================
        // PROSES 2: PROSES FOTO
        // =================================================================
        if (appFeatures.canApproveWorkOrder || appFeatures.canMyWorkOrder) {
            const photoTasksByKey = new Map();

            workorders.forEach(function (wo) {
                const photoData = wo.DataPhotoJSON;
                if (!photoData || protectedLocalKeys.has(Number(photoData.KeyHD))) return;

                const keyHD = photoData.KeyHD;
                (photoData.PhotoBefore || []).forEach(function (item) {
                    const key = [keyHD, "BEFORE", item.SeqNo].join("|");
                    if (!photoTasksByKey.has(key))
                        photoTasksByKey.set(key, { keyHD: keyHD, type: "BEFORE", item: item });
                });
                (photoData.PhotoAfter || []).forEach(function (item) {
                    const key = [keyHD, "AFTER", item.SeqNo].join("|");
                    if (!photoTasksByKey.has(key))
                        photoTasksByKey.set(key, { keyHD: keyHD, type: "AFTER", item: item });
                });
            });

            const photoTasks = Array.from(photoTasksByKey.values());
            if (photoTasks.length) {
                const missingPhotoTasks = await new Promise((resolve, reject) => {
                    const tx = db.transaction(["wo_photos"], "readonly");
                    const index = tx.objectStore("wo_photos").index("compositeKey");
                    const missing = [];
                    let remaining = photoTasks.length;

                    photoTasks.forEach(function (task) {
                        const request = index.get([task.keyHD, task.type, task.item.SeqNo]);
                        request.onsuccess = function () {
                            if (!request.result) missing.push(task);
                            remaining--;
                            if (remaining === 0) resolve(missing);
                        };
                        request.onerror = () => reject(request.error);
                    });

                    tx.onerror = () => reject(tx.error || new Error("WorkOrder photo duplicate check failed"));
                    tx.onabort = () => reject(tx.error || new Error("WorkOrder photo duplicate check aborted"));
                });

                const photoWrites = [];
                let nextPhotoIndex = 0;
                const workerCount = Math.min(4, missingPhotoTasks.length);
                const workers = Array.from({ length: workerCount }, async function () {
                    while (nextPhotoIndex < missingPhotoTasks.length) {
                        const task = missingPhotoTasks[nextPhotoIndex++];
                        const blob = await urlToBlob(task.item.imgSrc);
                        if (!blob) continue;

                        photoWrites.push({
                            KeyHD: task.keyHD,
                            Type: task.type,
                            Blob: blob,
                            OrderNo: task.item.SeqNo,
                            FileName: task.item.FileName || ""
                        });
                    }
                });
                await Promise.all(workers);

                if (photoWrites.length) {
                    await new Promise((resolve, reject) => {
                        const tx = db.transaction(["wo_photos"], "readwrite");
                        const store = tx.objectStore("wo_photos");
                        photoWrites.forEach(photo => store.put(photo));
                        tx.oncomplete = resolve;
                        tx.onerror = () => reject(tx.error || new Error("WorkOrder photo cache update failed"));
                        tx.onabort = () => reject(tx.error || new Error("WorkOrder photo cache update aborted"));
                    });
                }
            }
        }

        // =================================================================
        // PROSES 3: TIMPA DATA CHECKLIST
        // =================================================================
        const checklistSnapshots = workorders
            .filter(wo => wo.DataCheckListJSON &&
                !protectedLocalKeys.has(Number(wo.DataCheckListJSON.KeyHD)))
            .map(wo => {
                const data = wo.DataCheckListJSON;
                return {
                    KeyHD: data.KeyHD,
                    FollowUp: data.FollowUp,
                    FollowUpSection: data.FollowUpSection,
                    FollowUpRemark: data.FollowUpRemark,
                    Summary: data.Summary,
                    Items: data.Items,
                    RemarkSPV: data.RemarkSPV,
                    StartTime: data.StartTime ?? "",
                    EndTime: data.EndTime ?? ""
                };
            });

        if (checklistSnapshots.length) {
            await new Promise((resolve, reject) => {
                const tx = db.transaction(["wo_checklist"], "readwrite");
                const store = tx.objectStore("wo_checklist");
                checklistSnapshots.forEach(snapshot => store.put(snapshot));
                tx.oncomplete = resolve;
                tx.onerror = () => reject(tx.error || new Error("WorkOrder checklist cache update failed"));
                tx.onabort = () => reject(tx.error || new Error("WorkOrder checklist cache update aborted"));
            });
        }

        // =================================================================
        // PROSES 4: CLEANUP / DELETE LOCAL YANG TIDAK ADA DI SERVER
    // =================================================================
await new Promise((resolve, reject) => {
    // Buka transaksi untuk ketiga store sekaligus agar bisa didelete bersamaan
let txClean = db.transaction(["workorder", "wo_checklist", "wo_photos"], "readwrite");
            
let storeWO = txClean.objectStore("workorder");
let storeChk = txClean.objectStore("wo_checklist");
let storePhoto = txClean.objectStore("wo_photos");

let requestAll = storeWO.getAll();

requestAll.onsuccess = function () {
    let cutoff = new Date();
    cutoff.setDate(cutoff.getDate() - 7);           
    let localList = requestAll.result;
    let keysToDelete = [];

    // 1. Filter KeyHD mana saja yang memenuhi syarat hapus
    localList.forEach(localWO => {
        let key = localWO.KeyHD;
        let lastDate = new Date(localWO.LastUpdated);
        if (!serverKeys.has(key) && localWO.Status === 'SYNCED' && lastDate < cutoff) {
            keysToDelete.push(key);
}
});

// 2. Eksekusi penghapusan di semua store terkait
keysToDelete.forEach(key => {
    // Hapus dari store utama
    storeWO.delete(key);
                    
// Hapus dari store checklist (berdasarkan Primary Key: KeyHD)
storeChk.delete(key);

let indexKeyHD = storePhoto.index("KeyHD"); 
indexKeyHD.openCursor(IDBKeyRange.only(key)).onsuccess = function(event) {
    let cursor = event.target.result;
    if (cursor) {
        cursor.delete();
        cursor.continue();
    }
};
                    
console.log(`Cleanup berhasil untuk KeyHD: ${key} (WorkOrder, Checklist, & Photos)`);
});
};

txClean.oncomplete = () => resolve();
txClean.onerror = (event) => reject(event.target.error);
});

// =================================================================
// PROSES Selesai
// =================================================================
updateSyncProgress(1, 1, "Download WorkOrder Done");
data.lastsyncw = newLastSync;
setLoginData(data);

} catch (err) {
    console.error("downloadWorkOrders error:", err);
    throw err;
}
}
async function uploadPendingWO() {
    const login = getLoginData();
    if (!login || !db) return;

    const companyLocation = (login.curcompany || "").split(";");
    const companyId = companyLocation[0] || "";
    const locationId = companyLocation[1] || "";
    const allowedSections = (login.section || "").split(";").filter(Boolean);

    // Retry cleanup for server-confirmed WO uploads left behind by a prior local cleanup interruption.
    const previouslySynced = await new Promise((resolve, reject) => {
        const tx = db.transaction("workorder", "readonly");
    const req = tx.objectStore("workorder").getAll();
    req.onsuccess = () => resolve(req.result || []);
    req.onerror = () => reject(req.error);
});
for (const item of previouslySynced.filter(x => x.SyncStatus === "SYNCED" &&
    x.CompanyID === companyId && x.LocationID === locationId && allowedSections.includes(x.SectionID))) {
    await cleanupConfirmedSyncedWO(item);
}

const allLocal = await new Promise((resolve, reject) => {
    const tx = db.transaction("workorder", "readonly");
    const req = tx.objectStore("workorder").getAll();
    req.onsuccess = () => resolve(req.result || []);
    req.onerror = () => reject(req.error);
});

const pendingInCompany = allLocal.filter(x =>
    (x.Status === "DONE" || x.StatusSPV === "PENDING") &&
    x.SyncStatus !== "SYNCED" &&
    x.CompanyID === companyId &&
    x.LocationID === locationId
);
const pending = pendingInCompany.filter(x => allowedSections.includes(x.SectionID));

if (pendingInCompany.length > pending.length) {
    showToast("Ada WO offline dari section lain di perangkat ini. Data tersebut tetap disimpan dan tidak dikirim oleh login ini.", "warning");
}

const eligible = pending.filter(x => {
    if (x.Status === "DONE") {
        return !!login.employeeid && x.InspectionOwnerID === login.employeeid;
}
    if (x.StatusSPV === "PENDING") {
        return !!login.employeeid && x.SupervisorActionOwnerID === login.employeeid;
}
    return false;
});

if (pending.length > eligible.length) {
    showToast("Ada WO offline milik teknisi lain atau belum memiliki pemilik. Data tersebut tidak dikirim; login dengan akun pemilik untuk sync.", "warning");
}
if (!eligible.length) return;

    /*
     * spUTL_WO_CheckList determines its mode for the WHOLE request:
     * an empty checklist table means SPV action; a non-empty one means technician upload.
     * Never mix these two categories in one request, or a combined-role login could
     * accidentally submit an SPV action through the technician branch (or vice versa).
     */
const technicianWOs = eligible.filter(x => x.Status === "DONE");
const supervisorWOs = eligible.filter(x => x.Status !== "DONE" && x.StatusSPV === "PENDING");

if (technicianWOs.length) {
    await uploadWOGroup(technicianWOs, "TECHNICIAN");
}
if (supervisorWOs.length) {
    await uploadWOGroup(supervisorWOs, "SUPERVISOR");
}
}

async function uploadWOGroup(workOrders, mode) {
const login = getLoginData();
if (!login || !workOrders || !workOrders.length) return;

const rawItems = [];
const checklistByKey = await new Promise((resolve, reject) => {
    const tx = db.transaction("wo_checklist", "readonly");
    const store = tx.objectStore("wo_checklist");
    const result = new Map();

    workOrders.forEach(function (wo) {
        const request = store.get(wo.KeyHD);
        request.onsuccess = () => result.set(String(wo.KeyHD), request.result || null);
        request.onerror = () => reject(request.error);
    });

    tx.oncomplete = () => resolve(result);
    tx.onerror = () => reject(tx.error || new Error("Failed reading local WorkOrder checklists"));
    tx.onabort = () => reject(tx.error || new Error("Local WorkOrder checklist read aborted"));
});

for (const wo of workOrders) {
    const checklist = checklistByKey.get(String(wo.KeyHD));

    if (!checklist || !Array.isArray(checklist.Items)) {
        showToast("WO " + (wo.WONo || wo.KeyHD) + " belum memiliki data checklist lokal. Data tetap tersimpan dan tidak di-upload.", "warning");
        continue;
    }
    if (mode === "TECHNICIAN" && checklist.Items.length === 0) {
        // The stored procedure infers SPV mode when the entire checklist table is empty.
        // Do not let an empty technician payload be misinterpreted as an SPV action.
        showToast("WO " + (wo.WONo || wo.KeyHD) + " tidak memiliki item checklist. Data tetap pending untuk diperiksa.", "warning");
        continue;
    }
    rawItems.push({ wo, checklist });
}
if (!rawItems.length) return;

const prepared = [];
for (const itemData of rawItems) {
    const wo = itemData.wo;
    const data = itemData.checklist;
    const itemPayload = {
        wo,
    checklists: [],
    checklistgroups: [],
    checklistrepeats: [],
    checklistsummarys: [{
    KeyHD: wo.KeyHD,
    Summary: data.Summary || "",
    FollowUp: data.FollowUp || "",
    RemarkSPV: data.RemarkSPV || "",
    // Only supervisor batches may carry an SPV action; a stale field on a technician WO must not change server authorization mode.
    ActionSPV: mode === "SUPERVISOR" ? (wo.ActionSPV || "") : "",
    Reason: wo.ReasonVoid || "",
    FollowUpSection: data.FollowUpSection || "",
    FollowUpRemark: data.FollowUpRemark || "",
    StartTime: data.StartTime || "",
    EndTime: data.EndTime || ""
}],
    photos: []
};

    if (mode === "TECHNICIAN") {
        for (const item of (data.Items || [])) {
            itemPayload.checklists.push({
    KeyHD: data.KeyHD,
    IDItem: item.IDItem,
    Value: item.Value || "",
    Remark: item.Remark || item.Remark1 || "",
    Remark1: item.Remark1 == null ? (item.Remark || "") : item.Remark1,
    Remark2: item.Remark2 || "",
    IsAnomali: item.IsAnomali || false
});
            if (item.Type === "GROUP" && item.Values) {
                for (const key in item.Values) {
                    itemPayload.checklistgroups.push({
    KeyHD: data.KeyHD,
    IDItem: item.IDItem,
    FieldName: key,
    Value: item.Values[key]
});
}
}
            if (item.Type === "REPEAT" && Array.isArray(item.RepeatValues)) {
                for (const objectRow of item.RepeatValues) {
                    const objectValues = objectRow && objectRow.Values ? objectRow.Values : {};
                    for (const repeatId in objectValues) {
                        itemPayload.checklistrepeats.push({
                            KeyHD: data.KeyHD,
                            IDItem: item.IDItem,
                            ObjectIndex: Number(objectRow.ObjectIndex || 0),
                            IDRepeat: Number(repeatId),
                            Value: objectValues[repeatId] == null ? "" : objectValues[repeatId]
                        });
                    }
                }
            }
            }

        const requirementValue = String((wo.TemplateJSON && wo.TemplateJSON.PhotoRequirement) || "BOTH").toUpperCase();
        const photoRequirement = ["NONE", "BEFORE", "AFTER", "BOTH"].includes(requirementValue) ? requirementValue : "BOTH";
        let before = photoRequirement === "BEFORE" || photoRequirement === "BOTH"
            ? await getPhotosByWO(wo.KeyHD, "BEFORE") : [];
        let after = photoRequirement === "AFTER" || photoRequirement === "BOTH"
            ? await getPhotosByWO(wo.KeyHD, "AFTER") : [];
        before = await convertPhotosToBase64(before);
        after = await convertPhotosToBase64(after);
        before.forEach(photo => itemPayload.photos.push({
    KeyHD: wo.KeyHD, Type: "WO1", FileName: photo.FileName,
    OrderNo: photo.OrderNo, Base64: photo.Base64
}));
        after.forEach(photo => itemPayload.photos.push({
    KeyHD: wo.KeyHD, Type: "WO2", FileName: photo.FileName,
    OrderNo: photo.OrderNo, Base64: photo.Base64
}));
} else {
        let sampling = await getPhotosByWO(wo.KeyHD, "SAMPLING");
        sampling = await convertPhotosToBase64(sampling);
        sampling.forEach(photo => itemPayload.photos.push({
    KeyHD: wo.KeyHD, Type: "WO3", FileName: photo.FileName,
    OrderNo: photo.OrderNo, Base64: photo.Base64
}));
}
    prepared.push(itemPayload);
}
if (!prepared.length) return;

    // Keep requests conservatively below common IIS/ASP.NET request-size limits.
    // Each batch contains whole WOs, so checklist/photo/summary rows never split across requests.
const maxRequestChars = 1800000;
const batches = [];
let batch = [];
const payloadFor = items => ({
    checklists: items.flatMap(x => x.checklists),
    checklistgroups: items.flatMap(x => x.checklistgroups),
    checklistrepeats: items.flatMap(x => x.checklistrepeats),
    photos: items.flatMap(x => x.photos),
    userid: login.employeeid,
    companyLocation: login.curcompany || "",
    checklistsummarys: items.flatMap(x => x.checklistsummarys)
});

for (const item of prepared) {
    const candidate = batch.concat([item]);
    const candidateSize = JSON.stringify(payloadFor(candidate)).length;
    if (batch.length && candidateSize > maxRequestChars) {
        batches.push(batch);
        batch = [item];
} else {
        batch = candidate;
}
}
if (batch.length) batches.push(batch);

let failedBatchCount = 0;
for (const batchItems of batches) {
    const body = payloadFor(batchItems);
    const bodyText = JSON.stringify(body);
    if (bodyText.length > maxRequestChars) {
        const labels = batchItems.map(x => x.wo.WONo || x.wo.KeyHD).join(", ");
        failedBatchCount++;
        showToast("Upload WO ditunda karena ukuran foto/data terlalu besar (" + labels + "). Data lokal tetap pending; kecilkan foto atau tinjau batas request server.", "warning");
        continue;
}

    try {
        const response = await fetch("workorder.aspx/SyncWO", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: bodyText
});
        const responseText = await response.text();
        let envelope;
        try {
            envelope = JSON.parse(responseText);
} catch (_) {
            throw new Error("Respons server bukan JSON (HTTP " + response.status + ").");
}
        const result = envelope && envelope.d ? envelope.d : envelope;
        if (!response.ok || !result || result.success !== true) {
            throw new Error((result && result.message) || ("HTTP " + response.status));
}

    // Mark only the WOs in this confirmed-success batch. Failed batches remain retryable.
    // Pass the upload mode so a concurrent company/owner change cannot mark another
    // local record as synced merely because its server KeyHD matches.
        for (const item of batchItems) {
            await markWOSynced(item.wo, result.serverTime, mode);
}
} catch (ex) {
        failedBatchCount++;
        console.error("WO sync failed; this batch remains pending:", mode, batchItems.map(x => x.wo.KeyHD), ex);
        showToast("Sync WO " + mode + " gagal. Data lokal tetap pending dan akan dicoba lagi. " + ex.message, "warning");
}
}
if (failedBatchCount) {
    throw new Error(failedBatchCount + " batch WO gagal sync; data tersebut tetap tersimpan untuk dicoba lagi.");
}
}
async function markWOSynced(wo, lastUpdate, mode) {
    // First persist the server-confirmed state. If local cleanup is interrupted,
    // the next Sync can clean this confirmed record without uploading it again.
await new Promise((resolve, reject) => {
    const tx = db.transaction("workorder", "readwrite");
    const store = tx.objectStore("workorder");
    const getReq = store.get(wo.KeyHD);
    getReq.onsuccess = function () {
        const data = getReq.result;
        if (!data) {
            reject(new Error("WO lokal tidak ditemukan saat konfirmasi sync; status tidak diubah."));
            return;
}
        const sameScope = data.CompanyID === wo.CompanyID &&
            data.LocationID === wo.LocationID && data.SectionID === wo.SectionID;
        const sameOwner = mode === "TECHNICIAN"
            ? data.InspectionOwnerID === wo.InspectionOwnerID
            : data.SupervisorActionOwnerID === wo.SupervisorActionOwnerID;
        const stillSameStage = mode === "TECHNICIAN"
            ? data.Status === "DONE"
            : data.StatusSPV === "PENDING";
        if (!sameScope || !sameOwner || !stillSameStage) {
            reject(new Error("Scope, pemilik, atau status WO berubah selama sync. Status lokal tidak diubah; periksa dan sync ulang."));
            return;
}
        data.SyncStatus = "SYNCED";
        data.LastSyncAt = new Date().toISOString();
        if (lastUpdate) data.LastUpdated = lastUpdate;
        const putReq = store.put(data);
        putReq.onerror = () => reject(putReq.error);
};
    getReq.onerror = () => reject(getReq.error);
    tx.oncomplete = resolve;
    tx.onerror = () => reject(tx.error || new Error("Gagal menyimpan status sync WO."));
    tx.onabort = () => reject(tx.error || new Error("Penyimpanan status sync WO dibatalkan."));
});

await cleanupConfirmedSyncedWO(wo);
}

async function cleanupConfirmedSyncedWO(wo) {
    // Delete only the locally-owned WO transaction after the server confirmed it.
    // The following downloadWorkOrder() refresh repopulates any still-relevant
    // server work-order data. Keep other owners/companies/sections untouched.
    return new Promise((resolve, reject) => {
        const tx = db.transaction(["workorder", "wo_checklist", "wo_photos"], "readwrite");
    const woStore = tx.objectStore("workorder");
    const getReq = woStore.get(wo.KeyHD);
    getReq.onsuccess = function () {
        const current = getReq.result;
        if (!current || current.SyncStatus !== "SYNCED" ||
            current.CompanyID !== wo.CompanyID || current.LocationID !== wo.LocationID ||
            current.SectionID !== wo.SectionID) return;
        woStore.delete(wo.KeyHD);
        tx.objectStore("wo_checklist").delete(wo.KeyHD);
        const photoStore = tx.objectStore("wo_photos");
        const photoReq = photoStore.index("KeyHD").openCursor(IDBKeyRange.only(wo.KeyHD));
        photoReq.onsuccess = function () {
            const cursor = photoReq.result;
            if (!cursor) return;
            cursor.delete();
            cursor.continue();
        };
    };
    getReq.onerror = () => reject(getReq.error);
    tx.oncomplete = resolve;
    tx.onerror = () => reject(tx.error || new Error("Gagal menghapus cache WO yang sudah sync."));
    tx.onabort = () => reject(tx.error || new Error("Pembersihan cache WO dibatalkan."));
});
}
// async function cleanupOldWorkOrders() {
//     return new Promise((resolve, reject) => {
//         let cutoff = new Date();
//     cutoff.setDate(
//         cutoff.getDate() - 30
//     );

//     let tx =
//         db.transaction(
//             "workorder",
//             "readwrite"
//         );
//     let store =
//         tx.objectStore(
//             "workorder"
//         );
//     let request =
//         store.getAll();

//     request.onsuccess =
//         function () {
//             let list =
//                 request.result;
//             list.forEach(wo => {
//                 if (!wo.createdDate)
//                     return;
//             let woDate =
//                 new Date(
//                     wo.createdDate
//                 );
//             if (woDate < cutoff) {
//                 store.delete(
//                     wo.WoNumber
//                 );
//             }
//         });
//     resolve();
// };
// request.onerror =
//     function () {
//         reject(
//             request.error
//         );
//     };
// });
// }
// function disableSyncButton() {
//     document.getElementById("btnSync").disabled = true;
// }

// function enableSyncButton() {
//     document.getElementById("btnSync").disabled = false;
// }

document.getElementById("btnSync").addEventListener("click",async function () {
    const summary = await getSyncSummary();
    console.log(summary);    
    await syncAllData();
});
function getMeterSyncSummary() {
    return {
        pending: meterSyncStatistics.draft,
        error: meterSyncStatistics.error,
        synced: meterSyncStatistics.synced
    };
}
async function getWOSyncSummary() {
    return {
        pending: await countPendingSyncWO()
};
}
async function getSyncSummary() {
    await calculateMeterSyncStatistics();
    return {
        meter: getMeterSyncSummary(),
        wo: await getWOSyncSummary()
};

}

/* ======================= */
/* AUTO UPDATE BADGE */
/* ======================= */
// window.addEventListener("load", function() {
// loadCompanyName();
// setInterval(checkLogin, 60000);
// setInterval(updateTotalPendingSync,15000);    
// });

//window.addEventListener("storage",function () {
//    countPendingSync();
//});

// GLOBAL VARIABLE
let confirmResolve = null;
window.showConfirmation = function (options) {
    //console.log("showConfirmation called");
    if (confirmResolve)
        return; // dialog masih aktif
    return new Promise((resolve) => {
        confirmResolve = resolve;
    const overlay = document.getElementById("globalConfirmOverlay");
    document.getElementById("confirmTitle").innerText =
        options.title || "Confirm";
    document.getElementById("confirmMessage").innerText =
        options.message || "Are you sure?";
    document.getElementById("btnConfirmYes").innerText =
        options.yesText || "Yes";
    document.getElementById("btnConfirmCancel").innerText =
        options.cancelText || "Cancel";
    overlay.classList.remove("d-none");
    confirmYesCallback = function () {
        confirmResolve(true);
        confirmResolve = null;
        overlay.classList.add("d-none");
    };
    confirmNoCallback = function () {
        confirmResolve(false);
        confirmResolve = null;
        overlay.classList.add("d-none");
    };
});
};

//function showConfirmation(options) {
//    console.log("showConfirmation called");
//    if (confirmResolve)
//        return; // dialog masih aktif
//    return new Promise((resolve) => 
//    {
//        confirmResolve = resolve;
//        const overlay = document.getElementById("globalConfirmOverlay");
//        document.getElementById("confirmTitle").innerText = options.title || "Confirm";
//        document.getElementById("confirmMessage").innerText = options.message || "Are you sure?";
//        document.getElementById("btnConfirmYes").innerText = options.yesText || "Yes";
//        document.getElementById("btnConfirmCancel").innerText = options.cancelText || "Cancel";
//        overlay.classList.remove("d-none");
//        confirmYesCallback = function () { resolve(true); };
//        confirmNoCallback = function () { resolve(false); };
//    });
//}

function hideConfirmation() {
    document.getElementById("globalConfirmOverlay").classList.add("d-none");
}

//document.getElementById("btnConfirmYes").addEventListener("click", function () {
//    hideConfirmation();
//    if (confirmResolve) {
//        confirmResolve(true); // YES = true
//        confirmResolve = null;
//    }
//});

//document.getElementById("btnConfirmCancel").addEventListener("click", function () {
//    hideConfirmation();
//    if (confirmResolve) {
//        confirmResolve(false); // NO = false
//        confirmResolve = null;
//    }
//});

//document.getElementById("globalConfirmOverlay").addEventListener("click", function (e) {
//    if (e.target.id === "globalConfirmOverlay") {
//        document.getElementById("btnConfirmCancel").click();
//    }
//});

btnProfile.addEventListener("click", function () {
    window.location.replace("profilesetting.aspx");
});

// Top-bar profile button now opens the Bootstrap user identity dropdown.

//document.getElementById("menuLogout").addEventListener("click",
//async function (e) {
//    e.preventDefault();
//    let result = await showConfirmation({
//        title: "Logout",
//        message: "Are you sure you want to logout?",
//        yesText: "Yes, Logout"
//    });
//    if (result)
//        await logoutRoutine();
//});

async function logoutRoutine() {
    try {
        console.log("logoutRoutine called");
        // cek pending sync
        // var total = await getTotalPendingSync();
        var total = await updateTotalPendingSync();        
        if (total > 0) {
            let result = await showConfirmation({
                title: "Logout",
                message:
                "Masih ada " + total +
                " data belum sync.\n\nLogout tetap?"
            });
            if (!result)
                return; // keluar kalau No

        }

        // Nonaktifkan sesi di server jika koneksi tersedia. Logout lokal tetap berjalan saat offline.
        const login = getLoginData();
        if (login && navigator.onLine) {
            try {
                const response = await fetch("../Login.aspx/F_Logout", {
                    method: "POST",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify({
                        browserGuid: login.browserGuid,
                        serverGuid: login.serverGuid,
                        token: login.token
                    })
                });
                if (!response.ok) throw new Error("HTTP " + response.status);
                const result = await response.json();
                if (!result || result.d !== true)
                    throw new Error("Server tidak mengonfirmasi logout.");
            } catch (logoutError) {
                // Sesi server akan dibersihkan saat login berikutnya jika logout gagal/offline.
                console.warn("Server logout could not be confirmed:", logoutError);
            }
        }

        // Hapus sesi lokal setelah upaya logout server.
        localStorage.removeItem("loginData");
        // optional:
        //sessionStorage.clear();

        // redirect ke login
        //window.location.href = "Login.aspx";
        showLogin();
    }
    catch (err) {
        console.error(
            "Logout error:",
            err
        );
    }
}

window.addEventListener("online", async () => {
    let status = await checkConnectionStatus();
setConnectionStatus(status);
});

window.addEventListener("offline", () => {
    setConnectionStatus(false);
});

async function checkConnectionStatus() {
    try {

        // Step 1: cek koneksi network
        if (!navigator.onLine) {
            console.log("Offline (navigator)");
            return false;
        }

        // Step 2: ping webserver
        let controller = new AbortController();
        let timeout =
            setTimeout(
                () => controller.abort(),
                5000 // timeout 5 detik
            );

        let response =
            await fetch(
                "dashboard.aspx/Ping",
                {
                    method: "GET",
                    cache: "no-cache",
                    signal: controller.signal
                }
            );

        clearTimeout(timeout);

        if (response.ok) {
            // console.log(
            //     "Server reachable"
            // );
            return true;
        }
        else {
            console.log(
                "Server response not OK"
            );
            return false;
        }

    }
    catch (err) {
        console.log(
            "Server unreachable:",
            err.message
        );
        return false;
    }
}

async function updateConnectionStatus() {
    // if (!navigator.onLine) {
    //     setConnectionStatus(false);
    //     btnSync.disabled=true;
    //     return;
    // }
    //checkServerConnection();
    let status = await checkConnectionStatus();
    setConnectionStatus(status);
    document.getElementById("btnSync").disabled = !status;
}
async function getMeterDashboardSummary() {
    return new Promise((resolve, reject) => {

        const summary = {

            entry: {
                ELC: 0,
                AIR: 0,
                GAS: 0
            },

            sync: {
                ELC: 0,
                AIR: 0,
                GAS: 0
            }

        };

    const tx = db.transaction("meter", "readonly");
    const store = tx.objectStore("meter");

    const req = store.openCursor();

    req.onsuccess = function (e) {

        const cursor = e.target.result;

        if (!cursor) {
            resolve(summary);
            return;
        }

        const m = cursor.value;

        //---------------------------------
        // Pending Entry
        //---------------------------------

        let pendingEntry = false;

        if (m.Flag == "Y") {

            pendingEntry =
                !m.Ending1 ||
                !m.Ending2;

        }
        else {

            pendingEntry =
                !m.Ending1;

        }

        if (pendingEntry) {

            if (summary.entry[m.Type] != null)
                summary.entry[m.Type]++;

        }

        //---------------------------------
        // Pending Sync
        //---------------------------------

        if (m.Status == "DRAFT") {

            if (summary.sync[m.Type] != null)
                summary.sync[m.Type]++;

        }

        cursor.continue();

    };

    req.onerror = e => reject(e.target.error);

});

}
function setConnectionStatus(isOnline) {
    let label = document.getElementById("lblConnection");
    let footerLabel = document.getElementById("footerConnection");

    if (isOnline) {
        label.innerHTML = "Online";
        label.className =
        "badge bg-success";
        if (footerLabel) footerLabel.innerHTML = "Online";
    } else {
        label.innerHTML = "Offline";
        label.className =
        "badge bg-danger";
        if (footerLabel) footerLabel.innerHTML = "Offline";
    }
}

//function updateConnectionStatus() {
//    var label = document.getElementById("lblConnection");
//    if (navigator.onLine) {
//        label.innerHTML = "Online";
//        label.className =
//        "badge bg-success";
//    }
//    else {
//        label.innerHTML = "Offline";
//        label.className =
//        "badge bg-danger";
//    }
//}
//window.addEventListener("online", updateConnectionStatus);
//window.addEventListener("offline", updateConnectionStatus);


async function refreshMeterUI() {
    await refreshDashboardCounts();
    await updateTotalPendingSync();
}

/* Global vertical page scroll controls.
   Track the document or the page's actual vertical scroll container. */
(function () {
    function initPageScrollControls() {
        var wrap = document.getElementById("pageScrollControls");
        var up = document.getElementById("btnPageScrollUp");
        var down = document.getElementById("btnPageScrollDown");
        if (!wrap || !up || !down || wrap.getAttribute("data-scroll-ready") === "1") return;
        wrap.setAttribute("data-scroll-ready", "1");

        var docScroller = document.scrollingElement || document.documentElement;
        var scrollCandidates = [
            document.getElementById("contentbody"),
            document.getElementById("content"),
            document.querySelector(".wrapper"),
            document.body
        ].filter(Boolean);

        function scrollRange(element) {
            return Math.max(0, (element ? element.scrollHeight : 0) - (element ? element.clientHeight : 0));
        }

        function isScrollableElement(element) {
            if (!element || scrollRange(element) <= 24) return false;
            if (element === docScroller || element === document.body || element === document.documentElement) return true;
            var overflowY = "";
            try {
                overflowY = window.getComputedStyle(element).overflowY;
            } catch (ignore) { }
            return overflowY === "auto" || overflowY === "scroll" || overflowY === "overlay";
        }

        function getScrollTarget() {
            if (isScrollableElement(docScroller)) return docScroller;
            for (var i = 0; i < scrollCandidates.length; i++) {
                if (isScrollableElement(scrollCandidates[i])) return scrollCandidates[i];
            }
            return null;
        }

        function getCurrentPosition(target) {
            if (!target) return 0;
            return target === docScroller
                ? (window.pageYOffset || docScroller.scrollTop || document.body.scrollTop || 0)
                : target.scrollTop;
        }

        function refresh() {
            var target = getScrollTarget();
            var max = scrollRange(target);
            var current = getCurrentPosition(target);
            var canScroll = !!target && max > 24;

            wrap.classList.toggle("is-visible", canScroll);

            var atTop = !canScroll || current <= 8;
            var atBottom = !canScroll || current >= max - 8;

            // Keep both controls rendered. Edge state is visual/accessible only;
            // a harmless click at either edge simply leaves the page in place.
            up.classList.toggle("is-edge", atTop);
            down.classList.toggle("is-edge", atBottom);
            up.setAttribute("aria-disabled", String(atTop));
            down.setAttribute("aria-disabled", String(atBottom));
        }

        function scrollToPosition(top) {
            var target = getScrollTarget();
            if (!target) return;

            try {
                target.scrollTo({ top: top, behavior: "smooth" });
            } catch (ignore) {
                if (target === docScroller) window.scrollTo(0, top);
                else target.scrollTop = top;
            }
        }

        up.addEventListener("click", function () {
            if (up.getAttribute("aria-disabled") !== "true") scrollToPosition(0);
        });
        down.addEventListener("click", function () {
            if (down.getAttribute("aria-disabled") !== "true") {
                var target = getScrollTarget();
                if (target) scrollToPosition(scrollRange(target));
            }
        });

        // Listen to the document and common Site1 page containers.
        window.addEventListener("scroll", refresh, { passive: true });
        window.addEventListener("resize", refresh);
        window.addEventListener("load", refresh);
        [docScroller, document.body, document.documentElement]
            .concat(scrollCandidates)
            .filter(function (element, index, all) {
                return element && all.indexOf(element) === index;
            })
            .forEach(function (element) {
                element.addEventListener("scroll", refresh, { passive: true });
            });

        // Re-check after asynchronous page content is rendered or resized.
        if (window.MutationObserver && document.body) {
            var mutationObserver = new MutationObserver(refresh);
            mutationObserver.observe(document.body, {
                childList: true,
                subtree: true,
                characterData: true
            });
        }
        if (window.ResizeObserver) {
            var resizeObserver = new ResizeObserver(refresh);
            [document.documentElement, document.body]
                .concat(scrollCandidates)
                .filter(function (element, index, all) {
                    return element && all.indexOf(element) === index;
                })
                .forEach(function (element) {
                    resizeObserver.observe(element);
                });
        }

        refresh();
        window.requestAnimationFrame(refresh);
        window.setTimeout(refresh, 250);
        window.setTimeout(refresh, 1000);
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", initPageScrollControls);
    } else {
        initPageScrollControls();
    }
})();
