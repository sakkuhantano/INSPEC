var db = null;
window.__inspecHtml5QrCode = window.__inspecHtml5QrCode || null;
window.__inspecBarcodeScanning = window.__inspecBarcodeScanning || false;

// Mematikan menu klik kanan
document.addEventListener('contextmenu', function(e) {
    e.preventDefault();
}, false);

// Opsional: Mematikan seleksi teks agar tampilan lebih seperti aplikasi native
document.addEventListener('selectstart', function(e) {
    e.preventDefault();
});

document.addEventListener('touchstart', function (event) {
    if (event.touches.length > 1) {
        event.preventDefault(); // Mematikan zoom jika lebih dari 1 jari menyentuh layar
    }
}, { passive: false });

document.addEventListener('gesturestart', function (event) {
    event.preventDefault(); // Khusus untuk browser Safari/iOS
});

function inspectionWallClockDateTime(value) {
    if (!value) return "";
    const raw = String(value).trim();
    // Older offline records were saved as UTC ISO strings; convert those to the browser's local wall clock.
    if (/Z$|[+-]\d{2}:?\d{2}$/i.test(raw)) {
        const date = new Date(raw);
        if (!Number.isNaN(date.getTime())) {
            const pad = n => String(n).padStart(2, "0");
            return date.getFullYear() + "-" + pad(date.getMonth() + 1) + "-" + pad(date.getDate()) +
                "T" + pad(date.getHours()) + ":" + pad(date.getMinutes()) + ":" + pad(date.getSeconds());
        }
    }
    return raw;
}

function formatMsDate(rawDate) {
    if (!rawDate) return '-';
    
    let d;

    if (rawDate instanceof Date) {
        d = rawDate;
    } else if (typeof rawDate === 'number') {
        d = new Date(rawDate);
    } else {
        const match = String(rawDate).match(/\d+/);
        if (!match) return '-';
        d = new Date(parseInt(match, 10));
    }
    
    if (d instanceof Date && !isNaN(d.getTime())) {
        // Array nama bulan manual (pasti 3 huruf)
        const months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
        
        const dd = String(d.getDate()).padStart(2, '0'); // Garansi 2 digit angka (misal: 04)
        const mmm = months[d.getMonth()];                 // Mengambil 3 huruf bulan
        const yyyy = d.getFullYear();                     // Tahun 4 digit
        
        return `${dd}-${mmm}-${yyyy}`;
    }
    
    return '-';
}


//function f_getBody(p_prm) {
//    return JSON.stringify(p_prm);
//}


function F_format_HC(number, CurrencyID) {
    //return new Intl.NumberFormat('id-ID', {
    //    style: 'currency',
    //    currency: 'IDR',
    //    minimumFractionDigits: 0
    //}).format(number);
    return `${CurrencyID} ${number.toLocaleString('id-ID')}`;
}


function setInputValue(input, value) {
    const raw = (value || '').replace(/\D/g, '');
    input.dataset.raw = raw;
    input.value = raw;
}

function showLogin() {
    if (!window.location.href.toLowerCase().includes("login.aspx")) {
        var returnUrl = window.location.pathname + window.location.search + window.location.hash;
        var loginUrl = new URL("../Login.aspx", window.location.href);
        loginUrl.searchParams.set("session", "expired");
        if (returnUrl) loginUrl.searchParams.set("ReturnUrl", returnUrl);
        window.location.href = loginUrl.toString();
    }
}
async function validateSession(browserGuid, serverGuid, token) {
    try {
        const path = (window.location.pathname.toLowerCase().includes("login.aspx") ? "" : "../");
        const response = await fetch(path + "Login.aspx/ValidateSession", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
                browserGuid: browserGuid,
                serverGuid: serverGuid,
                token: token
            })
        });
        if (!response.ok) {
            console.error("HTTP Error:", response.status);
            return null;
        }
        const res = await response.json();
        return res.d === true;
    } catch (err) {
        console.error("validateSession error:", err);
        return null;
    }
}

async function checkLogin() {
    var data = getLoginData();
    if (!data) {
        showLogin();
        return false;
    }
    // Cached IndexedDB workflows remain usable offline. Protected server WebMethods
    // still require a valid HttpOnly session cookie when the device reconnects.
    if (!navigator.onLine) return true;

    var success = await validateSession(data.browserGuid, data.serverGuid, data.token);
    if (success === false) {
        // Do not preserve an invalid session: otherwise every page load can
        // retry it and send the browser back to Login.aspx repeatedly.
        localStorage.removeItem("loginData");
        showLogin();
        return false;
    }
    // null means the server could not be reached; retain cached offline access.
    return true;
}
function setLoginData(data) {
    var encoded = btoa(JSON.stringify(data));
    localStorage.setItem("loginData", encoded);
}
function getLoginData() {
    let data = localStorage.getItem("loginData");
    if (!data) return null;
    try {
        return JSON.parse(atob(data));
    }
    catch (e) {
        console.error("Invalid loginData");
        return null;
    }
}
function initIndexedDB() {
    return new Promise((resolve, reject) => {
    const request = indexedDB.open("OfflineAppDB", 9);

    // JALAN jika DB belum ada / version naik
    request.onupgradeneeded = function (event) {
        db = event.target.result;
        let tx = event.target.transaction;
        let store;
        console.log("Creating IndexedDB structure...");
        // Employees
        // if (!db.objectStoreNames.contains("employees")) {
            // let store = db.createObjectStore(
                // "employees",
                // { keyPath: "EmployeeID" }
            // );
            // //store.createIndex(
            // //    "EmployeeID",
            // //    "EmployeeID",
            // //    { unique: true }
            // //);
        // }
        // Companies
        if (!db.objectStoreNames.contains("companies")) {
            store = db.createObjectStore(
                "companies",
                { keyPath: "companylocation" }
            );
            //store.createIndex(
            //    "companylocation",
            //    "companylocation",
            //    { unique: true }
            //);
        }

        // WorkOrder
        if (!db.objectStoreNames.contains("workorder")) {
            db.createObjectStore("workorder", { keyPath: "KeyHD" });
        }
        store = tx.objectStore("workorder");
        if (!store.indexNames.contains("by_company_location_lastupdated")) {
            store.createIndex("by_company_location_lastupdated", ["CompanyID", "LocationID", "LastUpdated"], { unique: false });
        }

        if (!db.objectStoreNames.contains("checklist_templates")) {
            store = db.createObjectStore(
                "checklist_templates",
                { keyPath: "TemplateNo" }
            );
        }

        // Scope the WO cache by section and company/location so shared devices
        // can retain templates for more than one division without key collisions.
        if (!db.objectStoreNames.contains("checklist_templates_scoped")) {
            db.createObjectStore("checklist_templates_scoped", {
                keyPath: ["TemplateNo", "SectionID", "CompanyID", "LocationID"]
            });
        }

        // Inspection masters and offline inspection transactions (DB version 2).
        if (!db.objectStoreNames.contains("inspection_types")) {
            db.createObjectStore("inspection_types", { keyPath: "InspectionTypeCode" });
        }
        // Scoped Inspection Type cache: the browser may be shared by multiple
        // companies/locations/sections, so the legacy code-only key is unsafe.
        if (!db.objectStoreNames.contains("inspection_types_scoped")) {
            db.createObjectStore("inspection_types_scoped", {
                keyPath: ["InspectionTypeCode", "SectionID", "CompanyID", "LocationID"]
            });
        }
        // Detail codes can repeat across properties; include company/location in the key.
        if (!db.objectStoreNames.contains("inspection_type_details")) {
            db.createObjectStore("inspection_type_details", {
                keyPath: ["CompanyID", "LocationID", "InspectionTypeCode", "InspectionTypeDetailCode"]
            });
        }
        if (!db.objectStoreNames.contains("inspection_templates")) {
            db.createObjectStore("inspection_templates", { keyPath: "IDTemplate" });
        }
        // Tenant and suite masters are cached for tenant-based inspections while offline.
        if (!db.objectStoreNames.contains("inspection_tenants")) {
            db.createObjectStore("inspection_tenants", {
                keyPath: ["CompanyID", "LocationID", "TenantID"]
            });
        }
        if (!db.objectStoreNames.contains("inspection_tenant_suites")) {
            db.createObjectStore("inspection_tenant_suites", {
                keyPath: ["CompanyID", "LocationID", "TenantID", "SuiteNo"]
            });
        }
        if (!db.objectStoreNames.contains("inspection_records")) {
            const inspectionStore = db.createObjectStore("inspection_records", { keyPath: "LocalInspectionID" });
            inspectionStore.createIndex("by_owner_status", ["OwnerEmployeeID", "Status"], { unique: false });
            inspectionStore.createIndex("by_company_location", ["CompanyID", "LocationID"], { unique: false });
        }
        if (!db.objectStoreNames.contains("inspection_photos")) {
            const inspectionPhotoStore = db.createObjectStore("inspection_photos", { keyPath: "ID", autoIncrement: true });
            inspectionPhotoStore.createIndex("LocalInspectionID", "LocalInspectionID", { unique: false });
        }
        // Supervisor approval cache is metadata/detail only; photo Blobs stay in inspection_photos.
        if (!db.objectStoreNames.contains("inspection_approval_cache")) {
            db.createObjectStore("inspection_approval_cache", { keyPath: "CacheKey" });
        }
        if (!db.objectStoreNames.contains("inspection_approval_queue")) {
            const approvalQueueStore = db.createObjectStore("inspection_approval_queue", { keyPath: "ActionID" });
            approvalQueueStore.createIndex("by_scope_status", ["EmployeeID", "CompanyID", "LocationID", "Status"], { unique: false });
            approvalQueueStore.createIndex("by_inspection", ["CompanyID", "LocationID", "InspectionID"], { unique: false });
        }
        //if (!db.objectStoreNames.contains("checklist_sections")) {
        //    let store = db.createObjectStore(
        //        "checklist_sections",
        //        { keyPath: "IDSection" }
        //    );
        //}
        //if (!db.objectStoreNames.contains("checklist_items")) {
        //    let store = db.createObjectStore(
        //        "checklist_items",
        //        { keyPath: "IDItem" }
        //    );
        //}
        //if (!db.objectStoreNames.contains("checklist_groups")) {
        //    let store = db.createObjectStore(
        //        "checklist_groups",
        //        { keyPath: "IDGroup" }
        //    );
        //}
        if (!db.objectStoreNames.contains("wo_checklist")) {
            store = db.createObjectStore(
                "wo_checklist",
                { keyPath: "KeyHD" }
            );
        }
        else {
            store = tx.objectStore("wo_checklist");
        }
        if (!store.indexNames.contains("KeyHD")) {
            store.createIndex("KeyHD", "KeyHD", { unique: false });
        }
        if (!db.objectStoreNames.contains("wo_photos")) {
            store = db.createObjectStore(
                "wo_photos",
                { keyPath: "ID", autoIncrement: true }
            );
            store.createIndex("KeyHD", "KeyHD", { unique: false });
            // store.createIndex("Type", "Type", { unique: false }); // BEFORE / AFTER
            // store.createIndex("SyncStatus", "SyncStatus", { unique: false });
        }
        else {
            store = tx.objectStore("wo_photos");
        }
        if (!store.indexNames.contains("compositeKey")) {
            // Membuat index gabungan berdasarkan KeyHD, Type, dan SeqNo
            store.createIndex("compositeKey", ["KeyHD", "Type", "OrderNo"], { unique: false });
            // console.log("Index compositeKey berhasil ditambahkan!");
        }        
        
        // Meter Cache
        if (!db.objectStoreNames.contains("meter")) {
            store = db.createObjectStore(
                "meter",
                { keyPath: ["CompanyID", "LocationID", "Type", "MeterNo"] }
            );
        }
        else {
            store = tx.objectStore("meter");
        }
        if (!store.indexNames.contains("by_company_location")) {
            store.createIndex("by_company_location", ["CompanyID", "LocationID"], { unique: false });
        }
        if (!store.indexNames.contains("by_company_location_type")) {
            store.createIndex("by_company_location_type", ["CompanyID", "LocationID", "Type", "MeterNo"], { unique: false });
        }
        if (!store.indexNames.contains("by_period")) {
            store.createIndex("by_period", ["CompanyID", "LocationID", "Period"], { unique: false });
        }        
        if (!store.indexNames.contains("by_sync_date")) {
            store.createIndex("by_sync_date", ["CompanyID", "LocationID", "SyncDate"], { unique: false });
        }        
        if (!store.indexNames.contains("by_company_location_status")) {
            store.createIndex("by_company_location_status", ["CompanyID", "LocationID", "Status"], { unique: false });
        }        
        if (!store.indexNames.contains("by_type_status")) {
            store.createIndex("by_type_status", ["Type","Status"], { unique: false });
        }        
        
        // if (!db.objectStoreNames.contains("meter_photos")) {
        //     store = db.createObjectStore(
        //         "meter_photos",
        //         { keyPath: "ID", autoIncrement: true }
        //     );
        // }
        // else {
        //     store = tx.objectStore("meter_photos");
        // }
        // if (!store.indexNames.contains("compositeKey")) {
        //     store.createIndex("compositeKey", ["MeterNo", "Type", "Period"], { unique: false });
        // }        

        // Master Tenant
        // if (!db.objectStoreNames.contains("tenant")) {
        //     let store = db.createObjectStore(
        //         "tenant",
        //         { keyPath: "TenantID" }
        //     );
        // }

        //// Sync Queue
        //if (!db.objectStoreNames.contains("sync_queue")) {
        //    db.createObjectStore(
        //        "sync_queue",
        //        { keyPath: "id", autoIncrement: true }
        //    );
        //}

        //// Settings
        //if (!db.objectStoreNames.contains("settings")) {
        //    db.createObjectStore(
        //        "settings",
        //        { keyPath: "key" }
        //    );
        //}
    };

    request.onsuccess = function (event) {
        db = event.target.result;
        console.log("IndexedDB ready.");
        resolve(true);
        document.dispatchEvent(
            new Event("dbReady")
        );
    };

    request.onerror = function (event) {
        console.error("IndexedDB error:", event.target.error);
        reject(event.target.error);
    };
});
}

// async function setLastSyncMeter(companyId, locationId) {
//     return new Promise((resolve, reject) => {
//         const tx = db.transaction("meter", "readonly");
//         const store = tx.objectStore("meter");

//         // Batas bawah diubah tanpa elemen ke-3 agar kompatibel baik tipe data String maupun Number
//         const keyRange = IDBKeyRange.bound(
//             [companyId, locationId], 
//             [companyId, locationId, []]
//         );

//         let topPeriod = null;
//         let maxSyncDate = null;

//         // Ambil TOP 1 Period
//         const indexPeriod = store.index("by_period");
//         indexPeriod.openCursor(keyRange, "prev").onsuccess = function(e) {
//             const cursor = e.target.result;
//             if (cursor) {
//                 topPeriod = cursor.value.Period; 
//             }
//         };

//         // Ambil Max SyncDate
//         const indexSync = store.index("by_sync_date");
//         indexSync.openCursor(keyRange, "prev").onsuccess = function(e) {
//             const cursor = e.target.result;
//             if (cursor) {
//                 maxSyncDate = cursor.value.SyncDate; 
//             }
//         };    

//         tx.oncomplete = function() {
//             try {
//                 const login = getLoginData();
                
//                 // Pastikan object login ada sebelum memodifikasi propertinya
//                 if (login) {
//                     if (topPeriod && login.lastMeterPeriod === "") {
//                         login.lastMeterPeriod = formatJsonDate(topPeriod);
//                     }
//                     if (maxSyncDate && login.lastMeterSync === "1900-01-02") {
//                         login.lastMeterSync = maxSyncDate;
//                     }
//                     setLoginData(login);
//                 }
                
//                 // PENTING: Selesaikan promise agar 'await' di luar bisa lanjut jalan
//                 resolve({ topPeriod, maxSyncDate }); 
//             } catch (err) {
//                 reject(err);
//             }
//         };

//         tx.onerror = function() {
//             console.error("Gagal mengambil data terfilter:", tx.error);
//             // PENTING: Lempar error jika transaksi gagal
//             reject(tx.error); 
//         };
//     });
// }

async function saveCompanyList(companyArray) {
    return new Promise((resolve, reject) => {
        const tx = db.transaction(
            "companies",
            "readwrite"
        );
    const store = tx.objectStore("companies");

    // Bersihkan dulu
    store.clear();

    // Simpan ulang
    companyArray.forEach(company => {
        store.put({
            companylocation: company.companylocation,
            companyname: company.companyname
        });
});
tx.oncomplete = () => resolve(true);
tx.onerror = (e) => reject(e);
});
}

async function getCompanyList() {
    return new Promise((resolve, reject) => {
        const tx =
            db.transaction(
                "companies",
                "readonly"
            );
    const store = tx.objectStore("companies");
    const request = store.getAll();
    request.onsuccess = () => resolve(request.result);
    request.onerror = (e) => reject(e);
});
}

async function countPendingInTable(tableName) {
    return new Promise((resolve, reject) => {
        const tx =
            db.transaction(
                tableName,
                "readonly"
            );
    const store =
        tx.objectStore(tableName);
    const index =
        store.index("syncStatus");
    const request =
        index.count("PENDING");
    request.onsuccess =
        () => resolve(request.result);
    request.onerror =
        (e) => reject(e);
});
}
function parseDate(value) {
    if (!value)
        return "";
    let date;
    // format ASP.NET lama
    if (typeof value === "string" &&
        value.includes("/Date(")) {
        let timestamp = parseInt(
            value.match(/\d+/)[0]
        );
        date = new Date(timestamp);
    }
    else {
        date = new Date(value);
    }
    let dd = String(date.getDate()).padStart(2, "0");
    let mm = String(date.getMonth() + 1)
        .padStart(2, "0");
    let yyyy = date.getFullYear();
    return `${dd}/${mm}/${yyyy}`;
}

// function parseDotNetDate(dotNetDate) {

//     if (!dotNetDate) return "";

//     let timestamp =
//         parseInt(
//             dotNetDate.replace(
//                 /\/Date\((\d+)\)\//,
//                 "$1"
//             )
//         );

//     let d = new Date(timestamp);

//     return d.toLocaleDateString(
//         "en-GB",
//         {
//             day: "2-digit",
//             month: "short",
//             year: "numeric"
//         }
//     );

// }

async function getEmployees() {
    try {
        if (!navigator.onLine) return;
        let data = getLoginData();
        let response = await fetch(
            "dashboard.aspx/getEmployees",
            {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({
                    lastSync: data.lastsyncm,
                    employeeid: data.employeeid
                })
            }
        );
        let result = await response.json();
        let employees = result.d.data;
        let serverTime = result.d.serverTime;
        if (!employees) return;
        let serverIds = new Set();
        var tx = db.transaction(
            "employees",
            "readwrite"
        );
        var store = tx.objectStore(
            "employees"
        );
        for (let emp of employees) {
            serverIds.add(emp.EmployeeID, emp.Name);
            // UPSERT employee aktif
            store.put(emp);
        }
    let cursorRequest = store.openKeyCursor();
    cursorRequest.onsuccess =
    function (event) {
        let cursor = event.target.result;
        if (cursor) {
            let localId = cursor.key;
            if (!serverIds.has(localId)) {
                store.delete(localId);
            }
            cursor.continue();
        }

    };
    // update last sync time
    data.lastsyncm = serverTime
    setLoginData(data);
    console.log("Employee sync success");
}
    catch (err) {
    console.error("Employee sync failed:",err);
}
}

async function getCheckList() {
    try {
        if (!navigator.onLine) return;
        let data = getLoginData();
        const companyLocation = (data.curcompany || "").split(";");
        let response = await fetch(
            "dashboard.aspx/getCheckList",
            {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({
                    section: data.section,
                    templateNo: "",
                    version: "",
                    modelcode: "",
                    companyId: companyLocation[0] || "",
                    locationId: companyLocation[1] || "",
                    templateType: "W",
                    employeeId: data.employeeid || ""
                })
            }
        );
        let result = await response.json();
        if (!result) return;
        // Normalize the version-level photo rule before writing either WO template cache.
        // getCheckList() is the Work Order (templateType W) download path.
        const serverTemplates = Array.isArray(result.d) ? result.d : [];
        let templates = serverTemplates.map(function (template) {
            // Keep the complete server template (including all item-level remark,
            // mandatory and IsValueRequired fields); only normalize the version rule.
            const rawPhotoRequirement = template.PhotoRequirement != null
                ? template.PhotoRequirement
                : template.photoRequirement;
            const photoRequirement = String(rawPhotoRequirement || "BOTH").trim().toUpperCase();
            const rawSummaryRequired = template.IsSummaryRequired !== undefined
                ? template.IsSummaryRequired : template.isSummaryRequired;
            const rawFollowUpRequired = template.IsFollowUpRequired !== undefined
                ? template.IsFollowUpRequired : template.isFollowUpRequired;
            const normalizedTemplate = Object.assign({}, template, {
                IsSummaryRequired: rawSummaryRequired === undefined || rawSummaryRequired === null
                    ? true
                    : !(rawSummaryRequired === false || rawSummaryRequired === 0 || rawSummaryRequired === "0" ||
                        String(rawSummaryRequired).toLowerCase() === "false"),
                IsFollowUpRequired: rawFollowUpRequired === undefined || rawFollowUpRequired === null
                    ? true
                    : !(rawFollowUpRequired === false || rawFollowUpRequired === 0 || rawFollowUpRequired === "0" ||
                        String(rawFollowUpRequired).toLowerCase() === "false"),
                PhotoRequirement: ["NONE", "BEFORE", "AFTER", "BOTH"].includes(photoRequirement)
                    ? photoRequirement : "BOTH"
            });
            return normalizedTemplate;
        });
        console.log("WO template sync:", {
            received: serverTemplates.length,
            photoRequirementFields: templates.filter(t => Object.prototype.hasOwnProperty.call(t, "PhotoRequirement")).length,
            sample: templates.slice(0, 3).map(t => ({
                TemplateNo: t.TemplateNo,
                PhotoRequirement: t.PhotoRequirement
            }))
        });
        //let sections = result.d.data.sections;
        //let items = result.d.data.items;
        //let groups = result.d.data.groups;
        var tx = db.transaction(["checklist_templates", "checklist_templates_scoped"], "readwrite");
        var legacyStore = tx.objectStore("checklist_templates");
        var scopedStore = tx.objectStore("checklist_templates_scoped");

        // Keep the old cache for backward compatibility, but use the scoped
        // cache for all new reads so different sections can share TemplateNo.
        const uniqueTemplates = [];
        const seenTemplateNos = new Set();
        for (let dt of templates) {
            scopedStore.put(dt);
            if (seenTemplateNos.has(dt.TemplateNo)) continue;
            seenTemplateNos.add(dt.TemplateNo);
            uniqueTemplates.push(dt);
        }
        for (let dt of uniqueTemplates) {
            legacyStore.put(dt);
        }
        //tx = db.transaction("checklist_sections","readwrite");
        //store = tx.objectStore("checklist_sections");
        //for (let dt of sections) {
        //    store.put(dt);
        //}
        //tx = db.transaction("checklist_items","readwrite");
        //store = tx.objectStore("checklist_items");
        //for (let dt of items) {
        //    store.put(dt);
        //}
        //tx = db.transaction("checklist_groups","readwrite");
        //store = tx.objectStore("checklist_groups");
        //for (let dt of groups) {
        //    store.put(dt);
        //}
        console.log("Checklist sync success");
}
catch (err) {
    console.error("Checklist sync failed:",err);
}
}

async function getInspectionData() {
    try {
        if (!navigator.onLine) return;
        const login = getLoginData();
        if (!login) return;
        const companyLocation = (login.curcompany || "").split(";");

        // These two independent master requests do not need to block each other.
        const [masterResponse, templateResponse] = await Promise.all([
            fetch("dashboard.aspx/getInspectionMasters", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({
                    section: login.section || "",
                    employeeId: login.employeeid || "",
                    companyId: companyLocation[0] || "",
                    locationId: companyLocation[1] || ""
                })
            }),
            fetch("dashboard.aspx/getCheckList", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({
                    section: login.section || "",
                    templateNo: "",
                    version: "",
                    modelcode: "",
                    companyId: companyLocation[0] || "",
                    locationId: companyLocation[1] || "",
                    templateType: "I",
                    employeeId: login.employeeid || ""
                })
            })
        ]);
        const [masterResult, templateResult] = await Promise.all([
            masterResponse.json(),
            templateResponse.json()
        ]);
        if (!masterResponse.ok) {
            const serverMessage = masterResult && (masterResult.Message || masterResult.ExceptionMessage);
            throw new Error(serverMessage || ("Download Inspection Type failed (HTTP " + masterResponse.status + ")"));
        }
        if (!templateResponse.ok) {
            const serverMessage = templateResult && (templateResult.Message || templateResult.ExceptionMessage);
            throw new Error(serverMessage || ("Download Inspection templates failed (HTTP " + templateResponse.status + ")"));
        }
        const masters = masterResult.d || { types: [], details: [] };
        const batchInspectionTypes = new Set((masters.types || [])
            .filter(function (type) { return ["BATCH", "LIGHTNING"].includes(String(type.InspectionMode || "STANDARD").trim().toUpperCase()); })
            .map(function (type) { return String(type.InspectionTypeCode || "").trim().toUpperCase(); }));
        const asInspectionFlag = function (value) {
            if (value === undefined || value === null || value === "") return false;
            return !(value === false || value === 0 || value === "0" || String(value).toLowerCase() === "false");
        };
        const templates = (templateResult.d || []).map(function (template) {
            // Persist the version-level photo and remark rules alongside the exact template version.
            const photoRequirement = String(template.PhotoRequirement || template.photoRequirement || "BOTH").toUpperCase();
            // Keep the detail restriction as an explicit, normalized field in IndexedDB.
            // WebMethod JSON property casing can differ between older deployed builds.
            const detailCodes = template.InspectionTypeDetailCode != null
                ? template.InspectionTypeDetailCode
                : (template.inspectionTypeDetailCode != null ? template.inspectionTypeDetailCode : "");
            const rawSummaryRequired = template.IsSummaryRequired !== undefined
                ? template.IsSummaryRequired : template.isSummaryRequired;
            const rawFollowUpRequired = template.IsFollowUpRequired !== undefined
                ? template.IsFollowUpRequired : template.isFollowUpRequired;
            const inspectionTypeCode = String(template.InspectionTypeCode || template.inspectionTypeCode || "").trim().toUpperCase();
            const isBatch = batchInspectionTypes.has(inspectionTypeCode);
            const normalizedTemplate = Object.assign({}, template, {
                IsSummaryRequired: rawSummaryRequired === undefined || rawSummaryRequired === null
                    ? true
                    : asInspectionFlag(rawSummaryRequired),
                IsFollowUpRequired: rawFollowUpRequired === undefined || rawFollowUpRequired === null
                    ? true
                    : asInspectionFlag(rawFollowUpRequired),
                InspectionTypeDetailCode: String(detailCodes || "").split(";")
                    .map(function (code) { return code.trim().toUpperCase(); })
                    .filter(Boolean)
                    .filter(function (code, index, all) { return all.indexOf(code) === index; })
                    .join(";"),
                PhotoRequirement: ["NONE", "BEFORE", "AFTER", "BOTH"].includes(photoRequirement) ? photoRequirement : "BOTH"
            });

            // BATCH snapshots use the version-level switch together with each item's
            // "Use Version Default Remark" setting. Rebuild the effective item flags
            // from those authoritative fields so IndexedDB cannot retain stale/false
            // aliases from an older master payload. STANDARD templates are untouched.
            if (isBatch) {
                const versionRemark1 = asInspectionFlag(
                    template.IsRemark1Required !== undefined ? template.IsRemark1Required :
                    (template.isRemark1Required !== undefined ? template.isRemark1Required :
                    (template.VersionIsRemark1Required !== undefined ? template.VersionIsRemark1Required : template.versionIsRemark1Required))
                );
                const versionRemark2 = asInspectionFlag(
                    template.IsRemark2Required !== undefined ? template.IsRemark2Required :
                    (template.isRemark2Required !== undefined ? template.isRemark2Required :
                    (template.VersionIsRemark2Required !== undefined ? template.VersionIsRemark2Required : template.versionIsRemark2Required))
                );
                const versionRemark1Text = template.Remark1Text || template.remark1Text || "";
                const versionRemark2Text = template.Remark2Text || template.remark2Text || "";
                const sections = template.sections || template.Sections || [];
                normalizedTemplate.sections = sections.map(function (section) {
                    const items = section.items || section.Items || [];
                    return Object.assign({}, section, {
                        items: items.map(function (item) {
                            const useDefault1 = asInspectionFlag(item.isUseDefaultRemark1 !== undefined
                                ? item.isUseDefaultRemark1 : item.IsUseDefaultRemark1);
                            const useDefault2 = asInspectionFlag(item.isUseDefaultRemark2 !== undefined
                                ? item.isUseDefaultRemark2 : item.IsUseDefaultRemark2);
                            const itemRemark1 = asInspectionFlag(item.isRemark1Required !== undefined
                                ? item.isRemark1Required : item.IsRemark1Required);
                            const itemRemark2 = asInspectionFlag(item.isRemark2Required !== undefined
                                ? item.isRemark2Required : item.IsRemark2Required);
                            return Object.assign({}, item, {
                                versionIsRemark1Required: versionRemark1,
                                versionIsRemark2Required: versionRemark2,
                                isRemark1Required: versionRemark1 && (useDefault1 || itemRemark1),
                                isRemark2Required: versionRemark2 && (useDefault2 || itemRemark2),
                                remark1Text: useDefault1 ? versionRemark1Text :
                                    (item.remark1Text || item.Remark1Text || "Remark"),
                                remark2Text: useDefault2 ? versionRemark2Text :
                                    (item.remark2Text || item.Remark2Text || "Remark")
                            });
                        })
                    });
                });
            }
            return normalizedTemplate;
        });
        // Keep each detail as one IndexedDB row; ScheduleTime contains sorted HH:mm values separated by semicolons.
        const details = (masters.details || []).map(function (detail) {
            const times = String(detail.ScheduleTime || "").split(";")
                .map(function (time) { return time.trim(); })
                .filter(function (time) { return /^([01][0-9]|2[0-3]):[0-5][0-9]$/.test(time); })
                .filter(function (time, index, all) { return all.indexOf(time) === index; })
                .sort();
            return Object.assign({}, detail, { ScheduleTime: times.join(";") });
        });

        // Template detail restrictions are references to the active detail master.
        // Remove obsolete codes from the cached template snapshot during Sync All.
        // If every pinned code is obsolete, do not cache that template: an empty
        // restriction means "all details" in the UI and would silently broaden access.
        const activeDetailCodesByType = new Map();
        details.forEach(function (detail) {
            const typeCode = String(detail.InspectionTypeCode || "").trim().toUpperCase();
            const detailCode = String(detail.InspectionTypeDetailCode || "").trim().toUpperCase();
            if (!typeCode || !detailCode) return;
            if (detail.CompanyID != null && String(detail.CompanyID) !== String(companyLocation[0] || "")) return;
            if (detail.LocationID != null && String(detail.LocationID) !== String(companyLocation[1] || "")) return;
            if (!activeDetailCodesByType.has(typeCode))
                activeDetailCodesByType.set(typeCode, new Set());
            activeDetailCodesByType.get(typeCode).add(detailCode);
        });

        let removedObsoleteTemplateDetailCodes = 0;
        let omittedTemplatesWithoutActiveDetails = 0;
        const templatesToCache = templates.filter(function (template) {
            const pinnedCodes = String(template.InspectionTypeDetailCode || "")
                .split(";")
                .map(function (code) { return code.trim().toUpperCase(); })
                .filter(Boolean)
                .filter(function (code, index, all) { return all.indexOf(code) === index; });

            // An empty field means the template is intentionally unrestricted.
            if (!pinnedCodes.length) return true;

            const typeCode = String(template.InspectionTypeCode || "").trim().toUpperCase();
            const activeCodes = activeDetailCodesByType.get(typeCode) || new Set();
            const retainedCodes = pinnedCodes.filter(function (code) {
                return activeCodes.has(code);
            });

            removedObsoleteTemplateDetailCodes += pinnedCodes.length - retainedCodes.length;
            template.InspectionTypeDetailCode = retainedCodes.join(";");

            // Never turn a formerly restricted template into an unrestricted one
            // merely because all of its referenced detail codes were deleted.
            if (!retainedCodes.length) {
                omittedTemplatesWithoutActiveDetails++;
                return false;
            }
            return true;
        });

        // Cache BATCH and LIGHTNING map metadata during Sync All.
        // PDF/image files are loaded lazily when the user opens the map workspace;
        // downloading every floor plan here makes mobile master sync unnecessarily slow.
        // Only static MAP inspections need GetBatchInspectionMap metadata.
        // DYNAMIC Motor inspections use the compact vehicle list and must never
        // call the static map endpoint (which correctly rejects non-MAP types).
        const batchTypes = (masters.types || []).filter(type =>
            ["BATCH", "LIGHTNING"].includes(String(type.InspectionMode || "STANDARD").trim().toUpperCase()) &&
            String(type.InspectionPointMode || "").trim().toUpperCase() === "MAP");
        const mapTasks = [];
        const runInspectionTasks = async (items, concurrency, worker) => {
            let nextIndex = 0;
            const workers = Array.from({ length: Math.min(concurrency, items.length) }, async function () {
                while (nextIndex < items.length) {
                    const index = nextIndex++;
                    await worker(items[index], index);
                }
            });
            await Promise.all(workers);
        };
        batchTypes.forEach(type => {
            type.BatchMapSetups = type.BatchMapSetups || {};
            details.filter(detail =>
                String(detail.InspectionTypeCode || "") === String(type.InspectionTypeCode || "")
            ).forEach(detail => mapTasks.push({ type: type, detail: detail }));
        });

        await runInspectionTasks(mapTasks, 3, async function (task) {
            const type = task.type;
            const detail = task.detail;
            try {
                const mapResponse = await fetch("inspection.aspx/GetBatchInspectionMap", {
                    method: "POST",
                    headers: { "Content-Type": "application/json; charset=utf-8" },
                    body: JSON.stringify({
                        inspectionTypeCode: type.InspectionTypeCode,
                        inspectionTypeDetailCode: detail.InspectionTypeDetailCode,
                        employeeId: login.employeeid || "",
                        companyId: companyLocation[0] || "",
                        locationId: companyLocation[1] || ""
                    })
                });
                const mapPayload = await mapResponse.json();
                if (!mapResponse.ok) throw new Error((mapPayload && mapPayload.Message) || "Map lookup failed");
                const mapSetup = mapPayload && Object.prototype.hasOwnProperty.call(mapPayload, "d") ? mapPayload.d : mapPayload;
                if (mapSetup && mapSetup.success === true) {
                    type.BatchMapSetups[String(detail.InspectionTypeDetailCode).toUpperCase()] = mapSetup;
                }
            } catch (mapError) {
                console.warn("BATCH Inspection map metadata cache failed:", type.InspectionTypeCode,
                    detail.InspectionTypeDetailCode, mapError);
            }
        });

        // Reconcile only the logged-in company/location and sections.
        // Offline inspection records and photos are deliberately untouched.
        const reconcileScopedInspectionTypes = (rows) => new Promise((resolve, reject) => {
            const storeName = "inspection_types_scoped";
            const companyId = companyLocation[0] || "";
            const locationId = companyLocation[1] || "";
            const incoming = (rows || []).map(row => Object.assign({}, row, {
                CompanyID: companyId,
                LocationID: locationId
            }));
            const incomingKeys = new Set(incoming.map(row =>
                [row.InspectionTypeCode, row.SectionID, row.CompanyID, row.LocationID].join("|")
            ));
            const tx = db.transaction(storeName, "readwrite");
            const store = tx.objectStore(storeName);
            const readReq = store.getAll();
            readReq.onsuccess = () => {
                (readReq.result || []).forEach(row => {
                    // The incoming payload is the complete snapshot for this
                    // company/location and current login. Remove old sections too,
                    // e.g. when an employee's section assignment has changed.
                    const inCurrentScope = String(row.CompanyID || "") === companyId &&
                        String(row.LocationID || "") === locationId;
                    const key = [row.InspectionTypeCode, row.SectionID, row.CompanyID, row.LocationID].join("|");
                    if (inCurrentScope && !incomingKeys.has(key)) {
                        store.delete([row.InspectionTypeCode, row.SectionID, row.CompanyID, row.LocationID]);
                    }
                });
                incoming.forEach(row => store.put(row));
            };
            readReq.onerror = () => { try { tx.abort(); } catch (_) {} reject(readReq.error); };
            tx.oncomplete = () => resolve();
            tx.onerror = () => reject(tx.error || new Error("Inspection Type reconciliation failed"));
            tx.onabort = () => reject(tx.error || new Error("Inspection Type reconciliation aborted"));
        });

        const replaceStore = (name, rows) => new Promise((resolve, reject) => {
            // Detail master endpoint returns the complete active detail list for
            // the currently selected company/location. Reconcile that scope as a
            // snapshot: remove rows no longer returned (including deleted CP.1/CP.2),
            // while preserving detail caches belonging to other properties.
            if (name === "inspection_type_details") {
                const companyId = companyLocation[0] || "";
                const locationId = companyLocation[1] || "";
                const incoming = rows || [];
                const incomingKeys = new Set(incoming.map(row =>
                    [row.CompanyID, row.LocationID, row.InspectionTypeCode, row.InspectionTypeDetailCode].join("|")
                ));
                const tx = db.transaction(name, "readwrite");
                const store = tx.objectStore(name);
                const readReq = store.getAll();
                readReq.onsuccess = () => {
                    (readReq.result || []).forEach(row => {
                        const inCurrentScope = String(row.CompanyID || "") === companyId &&
                            String(row.LocationID || "") === locationId;
                        const key = [row.CompanyID, row.LocationID, row.InspectionTypeCode, row.InspectionTypeDetailCode].join("|");
                        if (inCurrentScope && !incomingKeys.has(key)) {
                            store.delete([
                                row.CompanyID, row.LocationID,
                                row.InspectionTypeCode, row.InspectionTypeDetailCode
                            ]);
                        }
                    });
                    incoming.forEach(row => store.put(row));
                };
                readReq.onerror = () => { try { tx.abort(); } catch (_) {} reject(readReq.error); };
                tx.oncomplete = () => resolve();
                tx.onerror = () => reject(tx.error || new Error("Inspection detail reconciliation failed"));
                tx.onabort = () => reject(tx.error || new Error("Inspection detail reconciliation aborted"));
                return;
            }

            // A template row is a complete server snapshot, not a patch.
            // Use one read/write transaction: remove templates no longer returned
            // for this login scope, then put each incoming object in full. IDB put()
            // replaces the whole structured-clone value, including nested sections/items
            // and fields added in later master-template revisions.
            if (name === "inspection_templates") {
                const companyId = companyLocation[0] || "";
                const locationId = companyLocation[1] || "";
                const incoming = rows || [];
                const incomingIds = new Set(incoming.map(row => String(row.IDTemplate)));
                const tx = db.transaction(name, "readwrite");
                const store = tx.objectStore(name);
                const readReq = store.getAll();
                readReq.onsuccess = () => {
                    (readReq.result || []).forEach(row => {
                        const inCurrentScope =
                            String(row.CompanyID || "") === companyId &&
                            String(row.LocationID || "") === locationId &&
                            String(row.TemplateType || "").toUpperCase() === "I";
                        if (inCurrentScope && !incomingIds.has(String(row.IDTemplate))) {
                            store.delete(row.IDTemplate);
                        }
                    });
                    incoming.forEach(row => store.put(row));
                };
                readReq.onerror = () => { try { tx.abort(); } catch (_) {} reject(readReq.error); };
                tx.oncomplete = () => resolve();
                tx.onerror = () => reject(tx.error || new Error("Inspection template snapshot update failed"));
                tx.onabort = () => reject(tx.error || new Error("Inspection template snapshot update aborted"));
                return;
            }

            // Other inspection master stores keep their existing merge behavior.
            const readTx = db.transaction(name, "readonly");
            const readReq = readTx.objectStore(name).getAll();
            readReq.onsuccess = () => {
                const merged = new Map();
                (readReq.result || []).forEach(row => merged.set(String(row.InspectionTypeCode), row));
                (rows || []).forEach(row => merged.set(String(row.InspectionTypeCode), row));
                const writeTx = db.transaction(name, "readwrite");
                const store = writeTx.objectStore(name);
                merged.forEach(row => store.put(row));
                writeTx.oncomplete = () => resolve();
                writeTx.onerror = () => reject(writeTx.error);
                writeTx.onabort = () => reject(writeTx.error || new Error("IndexedDB master merge aborted"));
            };
            readReq.onerror = () => reject(readReq.error);
        });

        await reconcileScopedInspectionTypes(masters.types || []);
        // The legacy unscoped store is no longer authoritative, but clear and
        // repopulate it so older fallback readers cannot expose deleted type codes.
        if (db.objectStoreNames.contains("inspection_types")) {
            await new Promise((resolve, reject) => {
                const tx = db.transaction("inspection_types", "readwrite");
                const store = tx.objectStore("inspection_types");
                store.clear();
                (masters.types || []).forEach(row => store.put(Object.assign({}, row, {
                    CompanyID: companyLocation[0] || "",
                    LocationID: companyLocation[1] || ""
                })));
                tx.oncomplete = resolve;
                tx.onerror = () => reject(tx.error || new Error("Legacy inspection type cache cleanup failed"));
                tx.onabort = () => reject(tx.error || new Error("Legacy inspection type cache cleanup aborted"));
            });
        }
        await replaceStore("inspection_type_details", details);
        await replaceStore("inspection_templates", templatesToCache);

        // Reconcile only records whose old STANDARD/DYNAMIC metadata can be proven
        // compatible with the new BATCH/DYNAMIC master. Checklist answers and photo
        // Blobs are never rewritten or removed by this migration.
        const draftModeReconciliation = await reconcileCompatibleInspectionDraftModes(
            masters.types || [], details, templatesToCache,
            companyLocation[0] || "", companyLocation[1] || "", login.employeeid || ""
        );
        if (draftModeReconciliation.updated) {
            console.info("Inspection draft reconciliation completed:", draftModeReconciliation);
        }
        if (draftModeReconciliation.detailCodesRepaired) {
            showToast(
                draftModeReconciliation.detailCodesRepaired +
                " draft lokal berhasil disesuaikan ke DetailCode master terbaru berdasarkan DetailName yang sama. Data checklist dan foto tetap dipertahankan.",
                "success"
            );
        }

        // Cache the tenant and suite snapshots with the inspection masters so a
        // technician can choose any tenant/suite even before opening that detail online.
        try {
            const employeeId = login.employeeid || "";
            const companyId = companyLocation[0] || "";
            const locationId = companyLocation[1] || "";
            const [tenantResponse, suiteResponse] = await Promise.all([
                fetch("inspection.aspx/GetInspectionTenantList", {
                    method: "POST",
                    headers: { "Content-Type": "application/json; charset=utf-8" },
                    body: JSON.stringify({ employeeId: employeeId, companyId: companyId, locationId: locationId })
                }),
                fetch("inspection.aspx/GetInspectionTenantSuites", {
                    method: "POST",
                    headers: { "Content-Type": "application/json; charset=utf-8" },
                    body: JSON.stringify({ employeeId: employeeId, companyId: companyId, locationId: locationId, tenantId: "" })
                })
            ]);
            const [tenantPayload, suitePayload] = await Promise.all([
                tenantResponse.json(), suiteResponse.json()
            ]);
            if (!tenantResponse.ok)
                throw new Error((tenantPayload && tenantPayload.Message) || "Download daftar tenant gagal.");
            if (!suiteResponse.ok)
                throw new Error((suitePayload && suitePayload.Message) || "Download daftar suite gagal.");
            const tenantResult = tenantPayload && Object.prototype.hasOwnProperty.call(tenantPayload, "d") ? tenantPayload.d : tenantPayload;
            const suiteResult = suitePayload && Object.prototype.hasOwnProperty.call(suitePayload, "d") ? suitePayload.d : suitePayload;
            const tenantRows = (tenantResult && tenantResult.data || []).map(row => Object.assign({}, row, {
                CompanyID: companyId, LocationID: locationId
            }));
            const suiteRows = (suiteResult && suiteResult.data || []).map(row => Object.assign({}, row, {
                CompanyID: companyId, LocationID: locationId
            }));
            const replaceLookupSnapshot = (storeName, rows, keyFields) => new Promise((resolve, reject) => {
                const tx = db.transaction(storeName, "readwrite");
                const store = tx.objectStore(storeName);
                const incomingKeys = new Set(rows.map(row => keyFields.map(field => String(row[field] || "")).join("|")));
                const readReq = store.getAll();
                readReq.onsuccess = () => {
                    (readReq.result || []).forEach(row => {
                        if (String(row.CompanyID || "") !== companyId || String(row.LocationID || "") !== locationId) return;
                        const key = keyFields.map(field => String(row[field] || "")).join("|");
                        if (!incomingKeys.has(key))
                            store.delete(keyFields.map(field => row[field]));
                    });
                    rows.forEach(row => store.put(row));
                };
                readReq.onerror = () => { try { tx.abort(); } catch (_) {} reject(readReq.error); };
                tx.oncomplete = resolve;
                tx.onerror = () => reject(tx.error || new Error("Gagal menyimpan cache tenant/suite."));
                tx.onabort = () => reject(tx.error || new Error("Penyimpanan cache tenant/suite dibatalkan."));
            });
            await replaceLookupSnapshot("inspection_tenants", tenantRows, ["CompanyID", "LocationID", "TenantID"]);
            await replaceLookupSnapshot("inspection_tenant_suites", suiteRows, ["CompanyID", "LocationID", "TenantID", "SuiteNo"]);
            console.log("Inspection tenant/suite master sync success", {
                tenants: tenantRows.length, suites: suiteRows.length
            });
        } catch (tenantSyncError) {
            console.warn("Inspection tenant/suite cache refresh failed:", tenantSyncError);
        }

        // Inspection masters/templates are safe to refresh during maintenance.
        // Returned inspections and today's occupied slots are transaction-derived
        // snapshots; do not download/replace them while transaction sync is disabled.
        let transactionSyncEnabled = false;
        let transactionSyncStatusMessage = "";
        try {
            const statusResponse = await fetch("inspection.aspx/GetInspectionSyncUploadStatus", {
                method: "POST",
                headers: { "Content-Type": "application/json; charset=utf-8" },
                body: "{}"
            });
            const statusPayload = await statusResponse.json();
            const status = statusPayload && Object.prototype.hasOwnProperty.call(statusPayload, "d")
                ? statusPayload.d : statusPayload;
            transactionSyncEnabled = !!(statusResponse.ok && status && status.enabled === true);
            transactionSyncStatusMessage = status && status.message
                ? String(status.message) : "Status maintenance transaksi tidak dapat diverifikasi.";
        } catch (statusError) {
            transactionSyncStatusMessage = "Status maintenance transaksi tidak dapat diverifikasi.";
            console.warn("Inspection transaction download skipped because maintenance status is unavailable:", statusError);
        }

        if (transactionSyncEnabled) {
            await downloadReturnedInspections();
            await downloadTodayInspectionSlots();
        } else {
            // Keep existing transaction/slot cache intact. Never replace it with an
            // empty snapshot just because the server is in maintenance or unreachable.
            showToast("Master Inspection berhasil diperbarui. Download transaksi dan slot inspeksi sementara ditunda. " +
                transactionSyncStatusMessage, "warning");
        }
        console.log("Inspection offline data sync success", {
            types: (masters.types || []).length,
            details: details.length,
            templates: templatesToCache.length,
            transactionsDownloaded: transactionSyncEnabled,
            obsoleteTemplateDetailCodesRemoved: removedObsoleteTemplateDetailCodes,
            templatesOmittedWithoutActiveDetails: omittedTemplatesWithoutActiveDetails
        });
        return {
            types: (masters.types || []).length,
            details: details.length,
            templates: templatesToCache.length,
            transactionsDownloaded: transactionSyncEnabled
        };
    } catch (err) {
        console.error("Inspection offline data sync failed:", err);
        throw err;
    }
}

async function downloadTodayInspectionSlots() {
    if (!navigator.onLine || !db || !db.objectStoreNames.contains("inspection_records")) return [];
    const login = getLoginData();
    if (!login || !login.employeeid) return [];
    const scope = (login.curcompany || "").split(";");
    const response = await fetch("inspection.aspx/GetTodayInspectionSlots", {
        method: "POST",
        headers: { "Content-Type": "application/json; charset=utf-8" },
        body: JSON.stringify({
            employeeId: login.employeeid,
            companyId: scope[0] || "",
            locationId: scope[1] || ""
        })
    });
    const payload = await response.json();
    if (!response.ok) throw new Error((payload && payload.Message) || "Download jadwal Inspection hari ini gagal.");
    const result = payload && Object.prototype.hasOwnProperty.call(payload, "d") ? payload.d : payload;
    const serverRows = result.data || [];
    const existing = await new Promise((resolve, reject) => {
        const tx = db.transaction("inspection_records", "readonly");
        const req = tx.objectStore("inspection_records").getAll();
        req.onsuccess = () => resolve(req.result || []);
        req.onerror = () => reject(req.error);
    });
    const localIds = new Set(existing.filter(x => !x.ServerOnly).map(x => x.LocalInspectionID));
    const slots = serverRows.filter(x => x.ClientInspectionID && !localIds.has(x.ClientInspectionID)).map(x => ({
        LocalInspectionID: x.ClientInspectionID,
        ServerInspectionID: Number(x.InspectionID || 0),
        InspectionNo: x.InspectionNo || "",
        CompanyID: x.CompanyID,
        LocationID: x.LocationID,
        SectionID: x.SectionID,
        OwnerEmployeeID: x.OwnerEmployeeID,
        TechnicianName: x.TechnicianName || x.OwnerEmployeeID || "",
        InspectionTypeCode: x.InspectionTypeCode,
        InspectionTypeName: x.InspectionTypeName,
        InspectionTypeDetailCode: x.InspectionTypeDetailCode,
        InspectionTypeDetailName: x.InspectionTypeDetailName,
        TenantID: x.TenantID || "",
        SuiteNo: x.SuiteNo || "",
        ScheduledTime: x.ScheduledTime || "",
        IDTemplate: Number(x.IDTemplate),
        IDVersion: Number(x.IDVersion),
        TemplateNo: x.TemplateNo || "",
        TemplateName: x.TemplateName || "",
        TemplateVersion: String(x.TemplateVersion || ""),
        InspectionDate: x.InspectionDate,
        ServerInspectionID: Number(x.InspectionID || x.ServerInspectionID || 0),
        StartDateTime: x.StartDateTime || "",
        EndDateTime: x.EndDateTime || "",
        Status: x.Status || "",
        SyncStatus: "SYNCED",
        IsApprove: x.IsApprove,
        ReasonVoid: x.ReasonVoid || "",
        ServerOnly: true
    }));
    await new Promise((resolve, reject) => {
        const tx = db.transaction("inspection_records", "readwrite");
        const store = tx.objectStore("inspection_records");
        const req = store.openCursor();
        req.onsuccess = function () {
            const cursor = req.result;
            if (!cursor) return;
            const row = cursor.value || {};
            const rowSection = String(row.SectionID || "");
            const loginSections = String(login.section || "").split(";").filter(Boolean);
            const inCurrentScope = String(row.CompanyID || "") === String(scope[0] || "") &&
                String(row.LocationID || "") === String(scope[1] || "") &&
                loginSections.includes(rowSection) &&
                String(row.OwnerEmployeeID || "") === String(login.employeeid || "");
            if (row.ServerOnly && inCurrentScope) cursor.delete();
            cursor.continue();
        };
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
        tx.onabort = () => reject(tx.error || new Error("Old schedule cache cleanup aborted"));
    });
    await new Promise((resolve, reject) => {
        const tx = db.transaction("inspection_records", "readwrite");
        const store = tx.objectStore("inspection_records");
        slots.forEach(slot => store.put(slot));
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
        tx.onabort = () => reject(tx.error || new Error("Today schedule cache update aborted"));
    });
    login.lastInspectionScheduleSyncAt = new Date().toISOString();
    setLoginData(login);
    return serverRows;
}

async function downloadReturnedInspections() {
    if (!navigator.onLine || !db || !db.objectStoreNames.contains("inspection_records")) return;
    const login = getLoginData();
    if (!login || !login.employeeid) return;
    const scope = (login.curcompany || "").split(";");

    try {
        const response = await fetch("inspection.aspx/GetReturnedInspections", {
            method: "POST",
            headers: { "Content-Type": "application/json; charset=utf-8" },
            body: JSON.stringify({
                employeeId: login.employeeid,
                companyId: scope[0] || "",
                locationId: scope[1] || ""
            })
        });
        const payload = await response.json();
        if (!response.ok) throw new Error((payload && payload.Message) || "Returned Inspection download failed");
        const result = payload && Object.prototype.hasOwnProperty.call(payload, "d") ? payload.d : payload;
        const returned = Array.isArray(result && result.data) ? result.data : [];
        if (!returned.length) return;

        // Read local inspection records once and use O(1) lookups for each server row.
        const existing = await new Promise((resolve, reject) => {
            const tx = db.transaction("inspection_records", "readonly");
            const req = tx.objectStore("inspection_records").getAll();
            req.onsuccess = () => resolve(req.result || []);
            req.onerror = () => reject(req.error);
        });
        const existingById = new Map(existing.map(record => [
            String(record.LocalInspectionID || ""),
            record
        ]));

        // The exact template and type masters are shared by all returned rows.
        // Load each store at most once instead of issuing getAll() per inspection.
        const needsTemplateCache = returned.some(serverRecord => {
            const local = existingById.get(String(serverRecord.ClientInspectionID || ""));
            return (!local || local.SyncStatus === "SYNCED") &&
                !serverRecord.TemplateSnapshot;
        });
        const needsTypeCache = returned.some(serverRecord =>
            ["BATCH", "LIGHTNING"].includes(
                String(serverRecord.InspectionMode || "STANDARD").toUpperCase()
            )
        );

        const [templateRows, typeRows] = await Promise.all([
            needsTemplateCache
                ? new Promise((resolve, reject) => {
                    const tx = db.transaction("inspection_templates", "readonly");
                    const req = tx.objectStore("inspection_templates").getAll();
                    req.onsuccess = () => resolve(req.result || []);
                    req.onerror = () => reject(req.error);
                })
                : Promise.resolve([]),
            needsTypeCache
                ? new Promise((resolve, reject) => {
                    const tx = db.transaction("inspection_types_scoped", "readonly");
                    const req = tx.objectStore("inspection_types_scoped").getAll();
                    req.onsuccess = () => resolve(req.result || []);
                    req.onerror = () => reject(req.error);
                }).catch(function (cacheError) {
                    // A lookup-cache issue must not prevent the returned server
                    // draft from being restored. Preserve any existing map setup.
                    console.warn("BATCH map cache lookup for returned inspection failed:", cacheError);
                    return [];
                })
                : Promise.resolve([])
        ]);

        const templateByKey = new Map(templateRows.map(template => [
            [Number(template.IDTemplate), Number(template.IDVersion)].join("|"),
            template
        ]));
        const typeByKey = new Map(typeRows.map(type => [
            [
                String(type.InspectionTypeCode || ""),
                String(type.SectionID || ""),
                String(type.CompanyID || ""),
                String(type.LocationID || "")
            ].join("|"),
            type
        ]));

        const updates = [];
        const photoCandidates = [];
        const parseDateOnly = value => {
            if (!value) return "";
            const text = String(value);
            const marker = "/Date(";
            const markerIndex = text.indexOf(marker);
            if (markerIndex >= 0) {
                const numberStart = markerIndex + marker.length;
                const numberEnd = text.indexOf(")", numberStart);
                const timestamp = Number(text.slice(numberStart, numberEnd >= 0 ? numberEnd : undefined));
                if (Number.isFinite(timestamp))
                    return new Date(timestamp).toISOString().slice(0, 10);
            }
            return text.slice(0, 10);
        };

        for (const serverRecord of returned) {
            const localId = String(serverRecord.ClientInspectionID || "");
            let local = existingById.get(localId);

            // Never overwrite edits waiting to sync; the returned server copy is only a baseline.
            if (local && local.SyncStatus !== "SYNCED") continue;

            if (!local) {
                const templateKey = [
                    Number(serverRecord.IDTemplate),
                    Number(serverRecord.IDVersion)
                ].join("|");
                const template = serverRecord.TemplateSnapshot || templateByKey.get(templateKey);
                if (!template) {
                    console.warn("Returned Inspection needs its exact template version, which is not cached:", serverRecord.ClientInspectionID);
                    continue;
                }

                local = {
                    LocalInspectionID: serverRecord.ClientInspectionID,
                    ServerInspectionID: Number(serverRecord.InspectionID || 0),
                    InspectionNo: serverRecord.InspectionNo || "",
                    CompanyID: serverRecord.CompanyID,
                    LocationID: serverRecord.LocationID,
                    SectionID: serverRecord.SectionID,
                    OwnerEmployeeID: serverRecord.OwnerEmployeeID,
                    InspectionTypeCode: serverRecord.InspectionTypeCode,
                    InspectionTypeName: serverRecord.InspectionTypeName,
                    InspectionTypeDetailCode: serverRecord.InspectionTypeDetailCode,
                    InspectionTypeDetailName: serverRecord.InspectionTypeDetailName,
                    TenantID: serverRecord.TenantID || "",
                    TenantName: serverRecord.TenantName || "",
                    SuiteNo: serverRecord.SuiteNo || "",
                    ScheduledTime: serverRecord.ScheduledTime || "",
                    IDTemplate: Number(serverRecord.IDTemplate),
                    IDVersion: Number(serverRecord.IDVersion),
                    TemplateNo: serverRecord.TemplateNo,
                    TemplateName: serverRecord.TemplateName,
                    TemplateVersion: String(serverRecord.TemplateVersion || ""),
                    TemplateSnapshot: template
                };
            }

            local.ServerInspectionID = Number(serverRecord.InspectionID || local.ServerInspectionID || 0);
            local.InspectionNo = serverRecord.InspectionNo || local.InspectionNo || "";
            local.InspectionMode = String(serverRecord.InspectionMode || local.InspectionMode || "STANDARD").toUpperCase();
            // Refresh tenant identity from the authoritative returned header without
            // overwriting valid local values when a legacy response omits either field.
            local.TenantID = serverRecord.TenantID || local.TenantID || "";
            local.TenantName = serverRecord.TenantName || local.TenantName || "";
            local.SuiteNo = serverRecord.SuiteNo || local.SuiteNo || "";

            if (["BATCH", "LIGHTNING"].includes(local.InspectionMode)) {
                local.Points = Array.isArray(serverRecord.Points) ? serverRecord.Points : (local.Points || []);
                const typeKey = [
                    String(local.InspectionTypeCode || ""),
                    String(local.SectionID || ""),
                    String(local.CompanyID || ""),
                    String(local.LocationID || "")
                ].join("|");
                const cachedType = typeByKey.get(typeKey);
                local.BatchMapSetup = cachedType && cachedType.BatchMapSetups
                    ? cachedType.BatchMapSetups[String(local.InspectionTypeDetailCode || "").toUpperCase()] || null
                    : (local.BatchMapSetup || null);
            }

            local.Status = "DRAFT";
            local.SyncStatus = "SYNCED";
            local.Items = serverRecord.Items || [];
            local.Summary = serverRecord.Summary || "";
            local.InspectionDate = parseDateOnly(serverRecord.InspectionDate);
            local.StartDateTime = serverRecord.StartDateTime || local.StartDateTime || "";
            local.EndDateTime = serverRecord.EndDateTime || local.EndDateTime || "";
            local.ReasonVoid = serverRecord.ReasonVoid || "";
            local.UpdatedAt = new Date().toISOString();

            updates.push(local);
            photoCandidates.push(serverRecord);
        }

        // Fetch returned-inspection photo manifests in parallel with a small
        // concurrency cap. A failed photo request leaves existing local photos untouched.
        const photoUpdates = [];
        let nextPhotoIndex = 0;
        const photoWorkerCount = Math.min(3, photoCandidates.length);
        const photoWorkers = Array.from({ length: photoWorkerCount }, async function () {
            while (nextPhotoIndex < photoCandidates.length) {
                const serverRecord = photoCandidates[nextPhotoIndex++];
                try {
                    const photoResponse = await fetch("inspection.aspx/GetReturnedInspectionPhotos", {
                        method: "POST",
                        headers: { "Content-Type": "application/json; charset=utf-8" },
                        body: JSON.stringify({
                            clientInspectionId: serverRecord.ClientInspectionID,
                            employeeId: login.employeeid,
                            companyId: scope[0] || "",
                            locationId: scope[1] || ""
                        })
                    });
                    const photoPayload = await photoResponse.json();
                    if (!photoResponse.ok) throw new Error((photoPayload && photoPayload.Message) || "Inspection photo download failed");
                    const photoResult = photoPayload && Object.prototype.hasOwnProperty.call(photoPayload, "d") ? photoPayload.d : photoPayload;
                    if (photoResult && photoResult.success === false) throw new Error(photoResult.message || "Inspection photo download failed");

                    photoUpdates.push({
                        LocalInspectionID: serverRecord.ClientInspectionID,
                        Photos: Array.isArray(photoResult.data) ? photoResult.data : []
                    });
                } catch (photoError) {
                    console.warn("Unable to download returned Inspection photos:", serverRecord.ClientInspectionID, photoError);
                }
            }
        });
        await Promise.all(photoWorkers);

        // Decode image payloads before opening IndexedDB. No async work is done
        // while the combined read/write transaction is active.
        const photoRows = [];
        const downloadedAt = new Date().toISOString();
        photoUpdates.forEach(photoUpdate => {
            (photoUpdate.Photos || []).forEach(photo => {
                const parts = String(photo.Data || "").split(",");
                if (parts.length < 2) return;
                try {
                    const mimeMatch = parts[0].match(/^data:([^;]+);base64$/i);
                    const mimeType = mimeMatch ? mimeMatch[1] : "image/jpeg";
                    const binary = atob(parts[1]);
                    const bytes = new Uint8Array(binary.length);
                    for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
                    photoRows.push({
                        LocalInspectionID: photoUpdate.LocalInspectionID,
                        PointID: String(photo.PointID || ""),
                        Type: String(photo.Type || "").toUpperCase(),
                        FileName: photo.FileName || "",
                        SeqNo: Number(photo.SeqNo || photo.OrderNo || 0),
                        Blob: new Blob([bytes], { type: mimeType }),
                        DownloadedAt: downloadedAt
                    });
                } catch (decodeError) {
                    console.warn("Invalid downloaded Inspection photo was skipped:", decodeError);
                }
            });
        });

        if (updates.length || photoUpdates.length) {
            await new Promise((resolve, reject) => {
                const tx = db.transaction(["inspection_records", "inspection_photos"], "readwrite");
                const recordStore = tx.objectStore("inspection_records");
                const photoStore = tx.objectStore("inspection_photos");

                updates.forEach(record => recordStore.put(record));

                // Finish every old-photo cursor before queuing the replacement
                // photo rows. This prevents newly inserted rows from being seen
                // by a cursor that is still deleting the old snapshot.
                let pendingPhotoCleanup = photoUpdates.length;
                const queueNewPhotos = function () {
                    if (pendingPhotoCleanup !== 0) return;
                    photoRows.forEach(photo => photoStore.add(photo));
                };

                if (pendingPhotoCleanup === 0) {
                    queueNewPhotos();
                } else {
                    photoUpdates.forEach(photoUpdate => {
                        const request = photoStore.index("LocalInspectionID")
                            .openCursor(IDBKeyRange.only(photoUpdate.LocalInspectionID));
                        request.onsuccess = function () {
                            const cursor = request.result;
                            if (cursor) {
                                cursor.delete();
                                cursor.continue();
                                return;
                            }
                            pendingPhotoCleanup--;
                            queueNewPhotos();
                        };
                        request.onerror = () => {
                            try { tx.abort(); } catch (_) {}
                        };
                    });
                }

                tx.oncomplete = () => resolve();
                tx.onerror = () => reject(tx.error || new Error("Returned Inspection cache update failed"));
                tx.onabort = () => reject(tx.error || new Error("Returned Inspection cache update aborted"));
            });
        }
    } catch (err) {
        console.warn("Unable to download returned Inspection drafts:", err);
    }
}


async function reconcileCompatibleInspectionDraftModes(masterTypes, detailRows, templates, companyId, locationId, employeeId) {
    if (!db || !db.objectStoreNames.contains("inspection_records"))
        return { updated: 0, emptyDrafts: 0, dynamicRecords: 0 };

    const normalize = value => String(value == null ? "" : value).trim().toUpperCase();
    const masterByKey = new Map();
    (masterTypes || []).forEach(type => {
        const key = normalize(type.InspectionTypeCode) + "|" + normalize(type.SectionID);
        masterByKey.set(key, type);
    });
    const scopedDetails = (detailRows || []).filter(detail =>
        String(detail.CompanyID == null ? companyId : detail.CompanyID) === String(companyId) &&
        String(detail.LocationID == null ? locationId : detail.LocationID) === String(locationId)
    );
    const activeDetails = new Set(scopedDetails.map(detail =>
        normalize(detail.InspectionTypeCode) + "|" + normalize(detail.InspectionTypeDetailCode)
    ));
    // TEMPORARY RESCUE: build an unambiguous DetailName lookup so unsynced
    // device drafts can follow a renamed DetailCode after the master refresh.
    // Do not match across InspectionType/company/location or guess duplicates.
    const normalizeDetailName = value => String(value == null ? "" : value)
        .trim().replace(/\s+/g, " ").toUpperCase();
    const detailRowsByName = new Map();
    scopedDetails.forEach(detail => {
        const key = normalize(detail.InspectionTypeCode) + "|" +
            normalizeDetailName(detail.InspectionTypeDetailName);
        if (!normalize(detail.InspectionTypeDetailCode) || !normalizeDetailName(detail.InspectionTypeDetailName))
            return;
        if (!detailRowsByName.has(key)) detailRowsByName.set(key, []);
        detailRowsByName.get(key).push(detail);
    });

    const records = await new Promise((resolve, reject) => {
        const tx = db.transaction("inspection_records", "readonly");
        const request = tx.objectStore("inspection_records").getAll();
        request.onsuccess = () => resolve(request.result || []);
        request.onerror = () => reject(request.error || tx.error);
    });

    const readPhotos = async localId => {
        if (!db.objectStoreNames.contains("inspection_photos")) return [];
        return new Promise((resolve, reject) => {
            const tx = db.transaction("inspection_photos", "readonly");
            const request = tx.objectStore("inspection_photos").index("LocalInspectionID")
                .getAll(IDBKeyRange.only(localId));
            request.onsuccess = () => resolve(request.result || []);
            request.onerror = () => reject(request.error || tx.error);
        });
    };

    const hasItemAnswers = items => (items || []).some(item => {
        if (!item || typeof item !== "object") return false;
        if (item.IsAnomali === true) return true;
        if (["Value", "Remark", "Remark1", "Remark2"].some(key =>
            String(item[key] == null ? "" : item[key]).trim() !== "")) return true;
        const values = item.Values && typeof item.Values === "object" ? Object.values(item.Values) : [];
        if (values.some(value => String(value == null ? "" : value).trim() !== "")) return true;
        const repeatRows = Array.isArray(item.RepeatValues) ? item.RepeatValues : [];
        return repeatRows.some(row => {
            const fields = row && row.Values && typeof row.Values === "object" ? Object.values(row.Values) : [];
            return fields.some(value => String(value == null ? "" : value).trim() !== "");
        });
    });

    const updates = [];
    const updatedRecordIds = new Set();
    let emptyDrafts = 0;
    let dynamicRecords = 0;
    let detailCodesRepaired = 0;

    for (const record of records) {
        if (!record || record.ServerOnly ||
            String(record.CompanyID || "") !== String(companyId) ||
            String(record.LocationID || "") !== String(locationId) ||
            String(record.OwnerEmployeeID || "") !== String(employeeId) ||
            !["DRAFT", "DONE"].includes(normalize(record.Status)) ||
            !["", "PENDING"].includes(normalize(record.SyncStatus)) ||
            Number(record.ServerInspectionID || 0) > 0) continue;

        const typeCode = normalize(record.InspectionTypeCode);
        let detailCode = normalize(record.InspectionTypeDetailCode);
        const sectionId = normalize(record.SectionID);
        if (!typeCode || !detailCode) continue;

        // Rescue only a stale code with exactly one active DetailName match.
        // Already-synced/server-backed records and any transaction payload
        // other than this reference field remain untouched.
        if (!activeDetails.has(typeCode + "|" + detailCode)) {
            const nameKey = typeCode + "|" + normalizeDetailName(record.InspectionTypeDetailName);
            const namedCandidates = detailRowsByName.get(nameKey) || [];
            const candidates = namedCandidates.filter(detail =>
                !normalize(detail.SectionID) || !sectionId || normalize(detail.SectionID) === sectionId
            );
            if (candidates.length === 1) {
                record.InspectionTypeDetailCode = candidates[0].InspectionTypeDetailCode;
                detailCode = normalize(record.InspectionTypeDetailCode);
                updates.push(record);
                updatedRecordIds.add(String(record.LocalInspectionID || ""));
                detailCodesRepaired++;
            }
        }
        if (!activeDetails.has(typeCode + "|" + detailCode)) continue;

        const master = masterByKey.get(typeCode + "|" + sectionId);
        if (!master) continue;

        const targetMode = normalize(master.InspectionMode || "STANDARD");
        const targetPointMode = detailCode === "MCDP-CP-MT"
            ? "DYNAMIC" : normalize(master.InspectionPointMode);
        const targetScheduleMode = normalize(master.ScheduleSelectionMode || "PARAM");
        if (targetMode !== "BATCH" || targetPointMode !== "DYNAMIC" || targetScheduleMode !== "PARAM")
            continue;

        // This migration is deliberately limited to the inconsistent legacy
        // combination seen in offline records: STANDARD + DYNAMIC + PARAM.
        if (normalize(record.InspectionMode || "STANDARD") !== "STANDARD" ||
            normalize(record.InspectionPointMode) !== "DYNAMIC" ||
            normalize(record.ScheduleSelectionMode || "PARAM") !== "PARAM") continue;

        const template = (templates || []).find(item =>
            Number(item.IDTemplate) === Number(record.IDTemplate) &&
            Number(item.IDVersion) === Number(record.IDVersion) &&
            normalize(item.TemplateType) === "I" &&
            normalize(item.InspectionTypeCode) === typeCode &&
            normalize(item.SectionID) === sectionId
        );
        if (!template) continue;

        const photos = await readPhotos(record.LocalInspectionID);
        const points = Array.isArray(record.Points) ? record.Points : [];
        const hasNoMapPayload = !record.BatchMapSetup ||
            !Array.isArray(record.BatchMapSetup.maps) ||
            record.BatchMapSetup.maps.length === 0;

        // A blank DRAFT has no checklist/point/photo content, so changing only
        // its mode metadata cannot reinterpret or discard technician input.
        const batchSetupPoints = record.BatchMapSetup &&
            Array.isArray(record.BatchMapSetup.points) ? record.BatchMapSetup.points : [];
        const pointMasterRows = Array.isArray(record.PointMaster) ? record.PointMaster : [];
        const noFollowUpSelected = !record.FollowUp ||
            normalize(record.FollowUp) === "NO FOLLOW UP";

        const isEmptyDraft = normalize(record.Status) === "DRAFT" &&
            points.length === 0 &&
            batchSetupPoints.length === 0 &&
            pointMasterRows.length === 0 &&
            !hasItemAnswers(record.Items) &&
            !String(record.Summary || "").trim() &&
            noFollowUpSelected &&
            !String(record.FollowUpSection || "").trim() &&
            !String(record.FollowUpRemark || "").trim() &&
            !String(record.FollowUpWONo || "").trim() &&
            photos.length === 0 &&
            hasNoMapPayload;

        // Completed or populated Motor records are migratable only when the saved
        // transaction already has the dynamic Motor row shape: unique client IDs,
        // negative client-side point IDs, M### point codes, no schedule dimension,
        // and a per-point Items array. All existing photo buckets must refer to
        // one of those exact client point IDs.
        const clientPointIds = new Set();
        const isDynamicPointRecord = points.length > 0 &&
            !hasItemAnswers(record.Items) &&
            hasNoMapPayload &&
            points.every(point => {
                const clientPointId = String(point && point.ClientPointID || "").trim();
                const pointId = Number(point && point.InspectionPointID);
                const pointCode = String(point && point.PointCode || "").trim();
                const valid = !!clientPointId &&
                    !clientPointIds.has(clientPointId) &&
                    Number.isFinite(pointId) && pointId < 0 &&
                    /^M\d{3,}$/i.test(pointCode) &&
                    !String(point && point.ScheduleTime || "").trim() &&
                    Array.isArray(point && point.Items);
                if (valid) clientPointIds.add(clientPointId);
                return valid;
            });
        const arePhotosPointScoped = photos.every(photo =>
            clientPointIds.has(String(photo.PointID || "").trim())
        );

        if (!isEmptyDraft && !(isDynamicPointRecord && arePhotosPointScoped))
            continue;

        Object.assign(record, {
            InspectionMode: "BATCH",
            InspectionPointMode: "DYNAMIC",
            InspectionLayoutCode: "DYNAMIC_LIST",
            ScheduleSelectionMode: "PARAM",
            UpdatedAt: new Date().toISOString()
        });
        if (!updatedRecordIds.has(String(record.LocalInspectionID || ""))) {
            updates.push(record);
            updatedRecordIds.add(String(record.LocalInspectionID || ""));
        }
        if (isEmptyDraft) emptyDrafts++;
        else dynamicRecords++;
    }

    if (updates.length) {
        await new Promise((resolve, reject) => {
            const tx = db.transaction("inspection_records", "readwrite");
            const store = tx.objectStore("inspection_records");
            updates.forEach(record => store.put(record));
            tx.oncomplete = resolve;
            tx.onerror = () => reject(tx.error || new Error("Inspection draft mode reconciliation failed"));
            tx.onabort = () => reject(tx.error || new Error("Inspection draft mode reconciliation aborted"));
        });
    }

    return {
        updated: updates.length,
        emptyDrafts: emptyDrafts,
        dynamicRecords: dynamicRecords,
        detailCodesRepaired: detailCodesRepaired
    };
}

async function validatePendingInspectionConfigurations(records, companyId, locationId) {
    const normalize = value => String(value == null ? "" : value).trim().toUpperCase();
    const storeName = db.objectStoreNames.contains("inspection_types_scoped")
        ? "inspection_types_scoped" : "inspection_types";
    const types = await new Promise((resolve, reject) => {
        const tx = db.transaction(storeName, "readonly");
        const request = tx.objectStore(storeName).getAll();
        request.onsuccess = () => resolve(request.result || []);
        request.onerror = () => reject(request.error || tx.error);
    });

    const validRecords = [];
    const blockedRecords = [];
    for (const record of records || []) {
        const typeCode = normalize(record.InspectionTypeCode);
        const sectionId = normalize(record.SectionID);
        const master = types.find(type =>
            normalize(type.InspectionTypeCode) === typeCode &&
            normalize(type.SectionID) === sectionId &&
            String(type.CompanyID == null ? companyId : type.CompanyID) === String(companyId) &&
            String(type.LocationID == null ? locationId : type.LocationID) === String(locationId)
        );

        const actualMode = normalize(record.InspectionMode || "STANDARD");
        const actualPointMode = normalize(record.InspectionPointMode);
        const actualScheduleMode = normalize(record.ScheduleSelectionMode || "PARAM");
        const issues = [];

        if (!master) {
            issues.push("master type/section terbaru tidak ditemukan");
        } else {
            const expectedMode = normalize(master.InspectionMode || "STANDARD");
            const expectedPointMode = normalize(record.InspectionTypeDetailCode) === "MCDP-CP-MT"
                ? "DYNAMIC" : normalize(master.InspectionPointMode);
            const expectedScheduleMode = normalize(master.ScheduleSelectionMode || "PARAM");

            if (actualMode !== expectedMode ||
                actualPointMode !== expectedPointMode ||
                actualScheduleMode !== expectedScheduleMode) {
                issues.push("snapshot mode tidak sama dengan master terbaru");
            }
        }

        if (actualMode !== "STANDARD" && actualMode !== "BATCH")
            issues.push("InspectionMode tidak valid");
        if (actualMode === "STANDARD" && actualPointMode !== "")
            issues.push("STANDARD tidak boleh membawa InspectionPointMode");
        if (actualMode === "BATCH" && actualPointMode !== "MAP" && actualPointMode !== "DYNAMIC")
            issues.push("BATCH wajib memakai InspectionPointMode MAP atau DYNAMIC");
        if (actualPointMode === "DYNAMIC" &&
            (actualMode !== "BATCH" || actualScheduleMode !== "PARAM"))
            issues.push("DYNAMIC hanya valid untuk BATCH/PARAM");

        if (issues.length) {
            blockedRecords.push({
                record: record,
                message: String(record.InspectionTypeCode || "") + "/" +
                    String(record.InspectionTypeDetailCode || "") + ": " + issues.join(", ")
            });
        } else {
            validRecords.push(record);
        }
    }

    if (blockedRecords.length) {
        const examples = blockedRecords.slice(0, 4).map(item => item.message).join("; ");
        console.warn("Inspection upload blocked for stale/incompatible configuration:", blockedRecords);
        showToast(
            blockedRecords.length + " inspeksi DONE ditahan karena konfigurasi record tidak cocok dengan master terbaru. " +
            examples + ". Data checklist dan foto tetap tersimpan di perangkat; record yang tidak kompatibel tidak dikirim.",
            "warning"
        );
    }

    return { validRecords: validRecords, blockedRecords: blockedRecords };
}

async function refreshPendingInspectionRecordsFromLatestMasters(login, companyId, locationId) {
    if (!db || !db.objectStoreNames.contains("inspection_templates") ||
        !db.objectStoreNames.contains("inspection_records")) return { updated: 0, skipped: 0 };

    const employeeId = String(login && login.employeeid || "");
    const [templates, records] = await Promise.all([
        new Promise((resolve, reject) => {
            const tx = db.transaction("inspection_templates", "readonly");
            const req = tx.objectStore("inspection_templates").getAll();
            req.onsuccess = () => resolve(req.result || []);
            req.onerror = () => reject(req.error || tx.error);
        }),
        new Promise((resolve, reject) => {
            const tx = db.transaction("inspection_records", "readonly");
            const req = tx.objectStore("inspection_records").getAll();
            req.onsuccess = () => resolve(req.result || []);
            req.onerror = () => reject(req.error || tx.error);
        })
    ]);

    const normalize = value => String(value == null ? "" : value).trim().toUpperCase();
    const latestByTemplate = new Map();
    (templates || []).forEach(template => {
        if (normalize(template.TemplateType || "I") !== "I") return;
        if (template.CompanyID != null && String(template.CompanyID) !== String(companyId)) return;
        if (template.LocationID != null && String(template.LocationID) !== String(locationId)) return;
        const key = String(template.IDTemplate || "");
        if (!key) return;
        const current = latestByTemplate.get(key);
        if (!current || Number(template.IDVersion || 0) > Number(current.IDVersion || 0))
            latestByTemplate.set(key, template);
    });

    const updates = [];
    let skipped = 0;
    for (const record of records || []) {
        if (String(record.Status || "").toUpperCase() !== "DONE" ||
            !["PENDING", ""].includes(String(record.SyncStatus || "").toUpperCase()) ||
            String(record.CompanyID || "") !== String(companyId) ||
            String(record.LocationID || "") !== String(locationId) ||
            String(record.OwnerEmployeeID || "") !== employeeId ||
            normalize(record.TemplateType || "I") !== "I") continue;

        const latest = latestByTemplate.get(String(record.IDTemplate || ""));
        if (!latest || !Array.isArray(latest.sections || latest.Sections)) continue;
        if (normalize(latest.TemplateNo) !== normalize(record.TemplateNo || (record.TemplateSnapshot && record.TemplateSnapshot.TemplateNo))) continue;

        const latestVersionId = Number(latest.IDVersion || 0);
        if (!latestVersionId) continue;
        const latestSnapshot = JSON.parse(JSON.stringify(latest));
        const snapshotChanged = latestVersionId !== Number(record.IDVersion || 0) ||
            JSON.stringify(record.TemplateSnapshot || {}) !== JSON.stringify(latestSnapshot) ||
            normalize(record.PhotoRequirement) !== normalize(latest.PhotoRequirement || "NONE");
        if (!snapshotChanged) continue;

        // Rebase only master metadata. Never rewrite checklist answers, Motor points,
        // summary, follow-up, or photo blobs during the pre-upload refresh.
        record.IDVersion = latestVersionId;
        record.TemplateVersion = String(latest.Version || record.TemplateVersion || "");
        record.TemplateNo = latest.TemplateNo || record.TemplateNo;
        record.TemplateName = latest.TemplateName || record.TemplateName;
        record.TemplateSnapshot = latestSnapshot;
        record.PhotoRequirement = normalize(latest.PhotoRequirement || "NONE");
        record.SyncStatus = "PENDING";
        record.UpdatedAt = new Date().toISOString();
        record.MasterVersionRefreshedAt = record.UpdatedAt;
        updates.push(record);
    }

    if (updates.length) {
        await new Promise((resolve, reject) => {
            const tx = db.transaction("inspection_records", "readwrite");
            const store = tx.objectStore("inspection_records");
            updates.forEach(record => store.put(record));
            tx.oncomplete = resolve;
            tx.onerror = () => reject(tx.error || new Error("Gagal memperbarui snapshot Master Inspection pada transaksi lokal."));
            tx.onabort = () => reject(tx.error || new Error("Pembaruan snapshot Master Inspection dibatalkan."));
        });
    }
    return { updated: updates.length, skipped: skipped };
}

async function uploadPendingInspections() {
    if (!navigator.onLine || !db || !db.objectStoreNames.contains("inspection_records")) return;

    // Check the server-side maintenance switch before touching queued uploads/deletes.
    try {
        const statusResponse = await fetch("inspection.aspx/GetInspectionSyncUploadStatus", {
            method: "POST",
            headers: { "Content-Type": "application/json; charset=utf-8" },
            body: "{}"
        });
        const statusPayload = await statusResponse.json();
        const status = statusPayload && Object.prototype.hasOwnProperty.call(statusPayload, "d")
            ? statusPayload.d : statusPayload;
        if (!statusResponse.ok || !status || status.enabled !== true) {
            showToast((status && status.message) ||
                "Status maintenance server tidak dapat diverifikasi. Pending sync tidak dijalankan.", "warning");
            return { synced: 0, failed: 0, conflicts: 0, maintenance: true };
        }
    } catch (maintenanceError) {
        console.warn("Inspection sync blocked because maintenance status could not be verified:", maintenanceError);
        showToast("Status maintenance server tidak dapat diverifikasi. Pending sync tidak dijalankan.", "warning");
        return { synced: 0, failed: 0, conflicts: 0, maintenance: true };
    }
    const login = getLoginData();
    if (!login || !login.employeeid) return;
    const companyLocation = (login.curcompany || "").split(";");
    const companyId = companyLocation[0] || "";
    const locationId = companyLocation[1] || "";
    const allowedSections = (login.section || "").split(";").filter(Boolean);

    // Sync All downloads the latest active/effective Inspection masters first.
    // Refresh each pending transaction's version snapshot from that newly cached
    // master before any local photo preflight or server upload is performed.
    const masterRefresh = await refreshPendingInspectionRecordsFromLatestMasters(login, companyId, locationId);
    if (masterRefresh.updated) {
        console.info("Pending Inspection snapshots refreshed from latest masters:", masterRefresh);
    }

    async function cleanupConfirmedInspections() {
        const records = await new Promise((resolve, reject) => {
            const tx = db.transaction("inspection_records", "readonly");
            const req = tx.objectStore("inspection_records").getAll();
            req.onsuccess = () => resolve(req.result || []);
            req.onerror = () => reject(req.error);
        });
        const confirmed = records.filter(r => {
            const hasServerVoidReason = [
                r.ReasonVoid, r.ReasonVoid1, r.ReasonVoid2
            ].some(reason => String(reason || "").trim() !== "");
            const isReturnedVoidDraft = r.Status === "DRAFT" &&
                Number(r.ServerInspectionID || 0) > 0 &&
                (hasServerVoidReason || r.VoidedServerInspection === true);

            // A server-confirmed transaction is normally disposable after sync.
            // Exception: an SPV-voided server inspection is downloaded as a local
            // DRAFT (SyncStatus remains SYNCED because it is already on the server).
            // Keep its checklist/photos until the technician corrects and resubmits it,
            // or explicitly queues its deletion.
            return r.SyncStatus === "SYNCED" && !isReturnedVoidDraft &&
                r.CompanyID === companyId && r.LocationID === locationId &&
                allowedSections.includes(r.SectionID) && r.OwnerEmployeeID === login.employeeid;
        });
        for (const record of confirmed) {
            await new Promise((resolve, reject) => {
                const tx = db.transaction(["inspection_records", "inspection_photos"], "readwrite");
                tx.objectStore("inspection_records").delete(record.LocalInspectionID);
                const photos = tx.objectStore("inspection_photos");
                const req = photos.index("LocalInspectionID").openCursor(IDBKeyRange.only(record.LocalInspectionID));
                req.onsuccess = () => {
                    const cursor = req.result;
                    if (!cursor) return;
                    cursor.delete();
                    cursor.continue();
                };
                tx.oncomplete = resolve;
                tx.onerror = () => reject(tx.error || new Error("Gagal membersihkan inspeksi yang sudah sync."));
                tx.onabort = () => reject(tx.error || new Error("Pembersihan inspeksi dibatalkan."));
            });
        }
    }
    await cleanupConfirmedInspections();

    let allRecords = await new Promise((resolve, reject) => {
        const tx = db.transaction("inspection_records", "readonly");
        const req = tx.objectStore("inspection_records").getAll();
        req.onsuccess = () => resolve(req.result || []);
        req.onerror = () => reject(req.error);
    });

    // Process queued local deletes on Sync: conflicts are archived; SPV-voided records are deactivated.
    const deleteQueue = allRecords.filter(record =>
        record.SyncStatus === "DELETE_PENDING" && record.CompanyID === companyId &&
        record.LocationID === locationId && allowedSections.includes(record.SectionID) &&
        record.OwnerEmployeeID === login.employeeid
    );
    for (const record of deleteQueue) {
        try {
            const isConflictDelete = record.DeleteOriginalSyncStatus === "CONFLICT";
            const endpoint = isConflictDelete ? "ArchiveInspectionDelete" : "DeactivateVoidedInspection";
            if (!isConflictDelete && record.DeleteOriginalSyncStatus !== "VOIDED")
                throw new Error("Unknown queued Inspection delete type; record retained for safety.");
            const response = await fetch("inspection.aspx/" + endpoint, {
                method: "POST",
                headers: { "Content-Type": "application/json; charset=utf-8" },
                body: JSON.stringify({
                    employeeId: login.employeeid, companyId: companyId, locationId: locationId,
                    clientInspectionId: record.LocalInspectionID,
                    reasonCancel: record.DeleteReasonCancel || "",
                    originalTransactionJson: JSON.stringify(record)
                })
            });
            const payload = await response.json();
            const result = payload && Object.prototype.hasOwnProperty.call(payload, "d") ? payload.d : payload;
            if (!response.ok || !result || result.success !== true)
                throw new Error((payload && payload.Message) || "Server belum mengonfirmasi penghapusan.");
            await new Promise((resolve, reject) => {
                const tx = db.transaction(["inspection_records", "inspection_photos"], "readwrite");
                tx.objectStore("inspection_records").delete(record.LocalInspectionID);
                const photos = tx.objectStore("inspection_photos");
                const req = photos.index("LocalInspectionID").openCursor(IDBKeyRange.only(record.LocalInspectionID));
                req.onsuccess = () => { const cursor = req.result; if (!cursor) return; cursor.delete(); cursor.continue(); };
                tx.oncomplete = () => resolve();
                tx.onerror = () => reject(tx.error || new Error("Local delete failed"));
                tx.onabort = () => reject(tx.error || new Error("Local delete aborted"));
            });
        } catch (deleteError) {
            console.warn("Inspection delete will be retried:", record.LocalInspectionID, deleteError);
            record.DeleteArchiveError = deleteError.message || String(deleteError);
            await new Promise((resolve, reject) => {
                const tx = db.transaction("inspection_records", "readwrite");
                tx.objectStore("inspection_records").put(record);
                tx.oncomplete = () => resolve();
                tx.onerror = () => reject(tx.error);
            });
        }
    }

    allRecords = await new Promise((resolve, reject) => {
        const tx = db.transaction("inspection_records", "readonly");
        const req = tx.objectStore("inspection_records").getAll();
        req.onsuccess = () => resolve(req.result || []);
        req.onerror = () => reject(req.error);
    });

    // Match Work Order behavior: drafts remain local; only completed inspections sync.
    const pendingInCompany = allRecords.filter(record =>
        record.Status === "DONE" &&
        (record.SyncStatus === "PENDING" || !record.SyncStatus) &&
        record.CompanyID === companyId &&
        record.LocationID === locationId
    );
    const pendingInScope = pendingInCompany.filter(record =>
        allowedSections.includes(record.SectionID)
    );
    const normalizeEmployeeId = value => value == null ? "" : String(value).trim();
    const currentEmployeeId = normalizeEmployeeId(login.employeeid);
    const isOwnedPendingRecord = record => {
        const ownerEmployeeId = normalizeEmployeeId(record.OwnerEmployeeID);
        return currentEmployeeId !== "" && ownerEmployeeId !== "" && ownerEmployeeId === currentEmployeeId;
    };
    const ownedPendingRecords = pendingInScope.filter(isOwnedPendingRecord);
    const foreignPendingRecords = pendingInScope.filter(record => !isOwnedPendingRecord(record));
    const configurationValidation = await validatePendingInspectionConfigurations(
        ownedPendingRecords, companyId, locationId
    );
    let ownedRecords = configurationValidation.validRecords;
    if (ownedRecords.length && db.objectStoreNames.contains("inspection_photos")) {
        const ready = []; let waiting = 0;
        for (const record of ownedRecords) {
            const photos = await new Promise((resolve,reject)=>{const tx=db.transaction("inspection_photos","readonly");const req=tx.objectStore("inspection_photos").index("LocalInspectionID").getAll(IDBKeyRange.only(record.LocalInspectionID));req.onsuccess=()=>resolve(req.result||[]);req.onerror=()=>reject(req.error);});
            const requirementValue = String(record.PhotoRequirement || (record.TemplateSnapshot && record.TemplateSnapshot.PhotoRequirement) || "BOTH").toUpperCase();
            const requirement = ["NONE", "BEFORE", "AFTER", "BOTH"].includes(requirementValue) ? requirementValue : "BOTH";
            const requiredTypes = requirement === "BOTH" ? ["BEFORE", "AFTER"] :
                requirement === "BEFORE" ? ["BEFORE"] : requirement === "AFTER" ? ["AFTER"] : [];
            const isDynamicMotorParam = String(record.InspectionMode || "").toUpperCase() === "BATCH" &&
                String(record.InspectionPointMode || "").toUpperCase() === "DYNAMIC" &&
                String(record.ScheduleSelectionMode || "PARAM").toUpperCase() === "PARAM";
            const motorPointRequiresAfterPhoto = point => {
                if (!isDynamicMotorParam || requirement === "NONE") return false;
                const snapshot = record.TemplateSnapshot || {};
                const sections = Array.isArray(snapshot.sections) ? snapshot.sections :
                    (Array.isArray(snapshot.Sections) ? snapshot.Sections : []);
                const answers = Array.isArray(point && point.Items) ? point.Items : [];
                for (const answer of answers) {
                    const itemId = Number(answer.IDItem || answer.idItem || 0);
                    const selected = String(answer.Value == null
                        ? (answer.value == null ? "" : answer.value) : answer.Value).trim();
                    if (!itemId || !selected) continue;
                    let templateItem = null;
                    for (const section of sections) {
                        const items = Array.isArray(section.items) ? section.items :
                            (Array.isArray(section.Items) ? section.Items : []);
                        templateItem = items.find(item =>
                            Number(item.idItem || item.IDItem || 0) === itemId);
                        if (templateItem) break;
                    }
                    if (!templateItem ||
                        String(templateItem.type || templateItem.ItemType || "").toUpperCase() !== "OPTION") continue;
                    const raw = templateItem.photoAfterRequiredOptions !== undefined
                        ? templateItem.photoAfterRequiredOptions
                        : (templateItem.PhotoAfterRequiredOptions !== undefined
                            ? templateItem.PhotoAfterRequiredOptions : templateItem.RemarkRequiredOptions);
                    const options = Array.isArray(raw) ? raw : String(raw || "").split(";");
                    if (options.some(option =>
                        String(option == null ? "" : option).trim().toUpperCase() === selected.toUpperCase()))
                        return true;
                }
                return false;
            };
            if (["BATCH", "LIGHTNING"].includes(String(record.InspectionMode || "STANDARD").toUpperCase())) {
                const pointRows = record.Points || [];
                const eachPointReady = pointRows.length > 0 && pointRows.every(point => {
                    const pointPhotos = photos.filter(photo => String(photo.PointID || "") === String(point.ClientPointID || ""));
                    const pointRequiredTypes = requiredTypes.filter(type =>
                        type !== "AFTER" || !isDynamicMotorParam || motorPointRequiresAfterPhoto(point));
                    return ["DONE", "ABNORMAL"].includes(String(point.Status || "").toUpperCase()) &&
                        pointRequiredTypes.every(type => pointPhotos.some(photo => String(photo.Type || "").toUpperCase() === type));
                });
                if (eachPointReady) ready.push(record); else waiting++;
            } else if (requiredTypes.every(type => photos.some(photo => String(photo.Type || "").toUpperCase() === type))) ready.push(record);
            else waiting++;
        }
        ownedRecords=ready;
        if(waiting) showToast(waiting+" Inspection belum sync karena foto yang diwajibkan oleh Template Version belum lengkap.","warning");
    }

    if (pendingInCompany.length > pendingInScope.length) {
        showToast("Ada inspeksi offline dari section lain di perangkat ini. Data tersebut tetap disimpan dan tidak dikirim oleh login ini.", "warning");
    }
    if (foreignPendingRecords.length) {
        showToast("Ada inspeksi offline milik teknisi lain. Data tersebut tidak dikirim oleh login ini.", "warning");
        try {
            const diagnosticRows = foreignPendingRecords.slice(0, 10).map(record => ({
                LocalInspectionID: String(record.LocalInspectionID || ""),
                OwnerEmployeeID: record.OwnerEmployeeID == null ? "" : String(record.OwnerEmployeeID),
                OwnerValueType: record.OwnerEmployeeID === null ? "null" : typeof record.OwnerEmployeeID,
                SectionID: String(record.SectionID || ""),
                Status: String(record.Status || ""),
                SyncStatus: String(record.SyncStatus || "")
            }));
            const diagnosticResponse = await fetch("inspection.aspx/LogInspectionSyncOwnershipDiagnostic", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({
                    clientEmployeeId: String(login.employeeid == null ? "" : login.employeeid),
                    companyId: companyId,
                    locationId: locationId,
                    mismatchCount: foreignPendingRecords.length,
                    recordsJson: JSON.stringify(diagnosticRows)
                })
            });
            const diagnosticPayload = await diagnosticResponse.json();
            if (!diagnosticResponse.ok || !diagnosticPayload || !diagnosticPayload.d || !diagnosticPayload.d.success)
                console.warn("Inspection ownership diagnostic was not logged.", diagnosticPayload);
        } catch (diagnosticError) {
            console.warn("Inspection ownership diagnostic request failed.", diagnosticError);
        }
    }
    if (!ownedRecords.length) {
        if (typeof updateTotalPendingSync === "function") await updateTotalPendingSync();
        return { synced: 0, failed: 0, conflicts: 0 };
    }

    const payload = await Promise.all(ownedRecords.map(async record => {
        let photos = [];
        if (db.objectStoreNames.contains("inspection_photos"))
            photos = await new Promise((resolve, reject) => {
                const tx = db.transaction("inspection_photos", "readonly");
                const req = tx.objectStore("inspection_photos").index("LocalInspectionID")
                    .getAll(IDBKeyRange.only(record.LocalInspectionID));
                req.onsuccess = () => resolve(req.result || []);
                req.onerror = () => reject(req.error);
            });

        const requirementValue = String(record.PhotoRequirement ||
            (record.TemplateSnapshot && record.TemplateSnapshot.PhotoRequirement) || "BOTH").toUpperCase();
        const requirement = ["NONE", "BEFORE", "AFTER", "BOTH"].includes(requirementValue) ? requirementValue : "BOTH";
        const allowedPhotoTypes = requirement === "BOTH" ? ["BEFORE", "AFTER"] :
            requirement === "BEFORE" ? ["BEFORE"] : requirement === "AFTER" ? ["AFTER"] : [];

        const serializePhotoRows = async rows => {
            const ordered = rows.filter(photo => allowedPhotoTypes.includes(String(photo.Type || "").toUpperCase()))
                .sort((a, b) => Number(a.SeqNo || a.OrderNo || 0) - Number(b.SeqNo || b.OrderNo || 0));
            let maxSeq = ordered.reduce((max, photo) => Math.max(max, Number(photo.SeqNo || photo.OrderNo || 0)), 0);
            const used = new Set();
            return Promise.all(ordered.map(async photo => {
                let seqNo = Number(photo.SeqNo || photo.OrderNo || 0);
                if (seqNo <= 0 || used.has(seqNo)) {
                    do { maxSeq++; } while (used.has(maxSeq));
                    seqNo = maxSeq;
                }
                used.add(seqNo);

                if (!photo.Blob || typeof photo.Blob.size !== "number" || photo.Blob.size <= 0)
                    throw new Error("Inspection photo " + (photo.FileName || seqNo) + " has no valid image data in IndexedDB.");

                const dataUrl = await new Promise((resolve, reject) => {
                    const reader = new FileReader();
                    reader.onload = () => resolve(String(reader.result || ""));
                    reader.onerror = () => reject(reader.error || new Error("Failed to read Inspection photo."));
                    reader.readAsDataURL(photo.Blob);
                });
                const comma = dataUrl.indexOf(",");
                if (comma < 0 || dataUrl.length <= comma + 1)
                    throw new Error("Inspection photo " + (photo.FileName || seqNo) + " produced empty Base64 data.");

                return {
                    Type: photo.Type,
                    FileName: photo.FileName || "",
                    SeqNo: seqNo,
                    Data: dataUrl
                };
            }));
        };

        const common = {
            ClientInspectionID: record.LocalInspectionID,
            OwnerEmployeeID: record.OwnerEmployeeID,
            CompanyID: record.CompanyID,
            LocationID: record.LocationID,
            SectionID: record.SectionID,
            InspectionTypeCode: record.InspectionTypeCode,
            InspectionTypeDetailCode: record.InspectionTypeDetailCode,
            // Tenant identity must travel with the submitted inspection header.
            TenantID: record.TenantID || "",
            SuiteNo: record.SuiteNo || "",
            ScheduledTime: record.ScheduledTime || "",
            IDTemplate: record.IDTemplate,
            IDVersion: record.IDVersion,
            TemplateNo: record.TemplateNo,
            TemplateVersion: record.TemplateVersion || "",
            InspectionDate: record.InspectionDate || "",
            StartDateTime: inspectionWallClockDateTime(record.StartDateTime),
            EndDateTime: inspectionWallClockDateTime(record.EndDateTime),
            // GPS audit metadata must travel with the header for both STANDARD and BATCH/LIGHTNING.
            // Keep missing values null; never coerce an absent coordinate to zero.
            GPSLatitude: record.GPSLatitude == null || record.GPSLatitude === "" ? null : record.GPSLatitude,
            GPSLongitude: record.GPSLongitude == null || record.GPSLongitude === "" ? null : record.GPSLongitude,
            GPSAccuracy: record.GPSAccuracy == null || record.GPSAccuracy === "" ? null : record.GPSAccuracy,
            GPSCapturedAt: record.GPSCapturedAt || null,
            Status: record.Status,
            Summary: record.Summary || "",
            FollowUp: record.FollowUp === "Recommend Follow Up" ? "Recommend Follow Up" : "No Follow Up",
            FollowUpSection: record.FollowUp === "Recommend Follow Up" ? (record.FollowUpSection || "") : "",
            FollowUpRemark: record.FollowUp === "Recommend Follow Up" ? (record.FollowUpRemark || "") : "",
            InspectionMode: String(record.InspectionMode || "STANDARD").toUpperCase(),
            // Server SyncInspections requires this explicit discriminator for BATCH:
            // MAP for static floor plans, DYNAMIC for Motor/vehicle lists.
            InspectionPointMode: String(record.InspectionPointMode || "").trim().toUpperCase(),
            InspectionLayoutCode: String(record.InspectionLayoutCode || "STANDARD").toUpperCase(),
            PointSource: String(record.PointSource || "MASTER").toUpperCase(),
            ScheduleSelectionMode: String(record.ScheduleSelectionMode || "PARAM").toUpperCase(),
            ApprovalWorkflowCode: String(record.ApprovalWorkflowCode || "STANDARD").toUpperCase(),
            PhotoRequirement: requirement
        };

        if (common.InspectionMode === "BATCH" || common.InspectionMode === "LIGHTNING") {
            const pointPayloads = [];
            for (const point of (record.Points || [])) {
                const pointPhotos = photos.filter(photo => String(photo.PointID || "") === String(point.ClientPointID || ""));
                pointPayloads.push({
                    ClientPointID: point.ClientPointID,
                    InspectionPointID: String(point.PointSource || record.PointSource || "MASTER").toUpperCase() === "DYNAMIC"
                        ? null : point.InspectionPointID,
                    PointSource: String(point.PointSource || record.PointSource || "MASTER").toUpperCase(),
                    PointCode: point.PointCode || "",
                    PointName: point.PointName || "",
                    MapID: Number(point.MapID || 0),
                    InspectionDateTime: inspectionWallClockDateTime(point.InspectionDateTime),
                    Status: point.Status,
                    PointCondition: point.PointCondition || "",
                    AbnormalRemark: point.AbnormalRemark || "",
                    ScheduleTime: point.ScheduleTime || "",
                    Items: point.Items || [],
                    Photos: await serializePhotoRows(pointPhotos)
                });
            }
            const schedules = common.InspectionMode === "LIGHTNING"
                ? (record.Schedules || []).map(item => ({
                    ScheduleTime: String(item.ScheduleTime || item).trim()
                }))
                : [];
            return Object.assign(common, { Points: pointPayloads, Schedules: schedules, Items: [], Photos: [] });
        }

        const serializedPhotos = await serializePhotoRows(photos);
        return Object.assign(common, { Items: record.Items || [], Photos: serializedPhotos });
    }));
    // Keep each ASP.NET WebMethod request below the usual IIS 4 MB request limit.
    // Photo blobs are base64 encoded, so chunk by serialized payload size, not record count.
    const payloadBatches = [];
    let batch = [];
    for (const item of payload) {
        const candidate = batch.concat([item]);
        const candidateSize = JSON.stringify({ inspections: candidate, userId: login.employeeid }).length;
        if (batch.length && candidateSize > 1800000) {
            payloadBatches.push(batch);
            batch = [item];
        } else {
            batch = candidate;
        }
    }
    if (batch.length) payloadBatches.push(batch);

    const outcomes = [];
    for (const batchItems of payloadBatches) {
        const response = await fetch("inspection.aspx/SyncInspections", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ inspections: batchItems, userId: login.employeeid })
        });
        const json = await response.json();
        if (!response.ok) throw new Error((json && json.Message) || "Upload Inspection failed");
        const result = json.d || {};
        outcomes.push(...(result.results || []));
    }
    // Never treat an omitted per-transaction result as a successful upload.
    const returnedIds = new Set(outcomes.map(x => String(x.ClientInspectionID || "")));
    ownedRecords.forEach(record => {
        if (!returnedIds.has(String(record.LocalInspectionID))) {
            outcomes.push({
                ClientInspectionID: record.LocalInspectionID,
                success: false,
                message: "Server tidak mengembalikan status konfirmasi untuk transaksi ini."
            });
        }
    });
    const successfulIds = new Set(outcomes.filter(x => x.success).map(x => x.ClientInspectionID));

    if (successfulIds.size) {
        // Persist confirmation before cleanup. If local deletion is interrupted,
        // the record will not be uploaded twice; cleanupConfirmedInspections()
        // retries the deletion on the next global Sync.
        await new Promise((resolve, reject) => {
            const tx = db.transaction("inspection_records", "readwrite");
            const store = tx.objectStore("inspection_records");
            ownedRecords.filter(record => successfulIds.has(record.LocalInspectionID)).forEach(record => {
                const currentReq = store.get(record.LocalInspectionID);
                currentReq.onsuccess = () => {
                    const current = currentReq.result;
                    if (!current || current.OwnerEmployeeID !== login.employeeid ||
                        current.CompanyID !== companyId || current.LocationID !== locationId ||
                        current.SectionID !== record.SectionID) return;
                    current.SyncStatus = "SYNCED";
                    current.LastSyncAt = new Date().toISOString();
                    const outcome = outcomes.find(x => x.ClientInspectionID === record.LocalInspectionID);
                    if (outcome) {
                        current.ServerInspectionID = outcome.InspectionID;
                        current.InspectionNo = outcome.InspectionNo || current.InspectionNo || "";
                    }
                    store.put(current);
                };
            });
            tx.oncomplete = resolve;
            tx.onerror = () => reject(tx.error || new Error("Gagal menyimpan konfirmasi sync inspeksi."));
            tx.onabort = () => reject(tx.error || new Error("Penyimpanan konfirmasi sync inspeksi dibatalkan."));
        });
        await cleanupConfirmedInspections();
    }

    const failed = outcomes.filter(x => !x.success);
    const duplicateConflictMessage = "Konflik data: inspeksi dengan pilihan, template, dan jadwal yang sama sudah lebih dulu disimpan dari perangkat lain. Data dari perangkat ini belum masuk ke data utama dan tetap disimpan sebagai DRAFT.";
    const tenantSuiteConflictMessage = "Konflik data: inspeksi untuk Tenant dan Suite yang sama sudah lebih dulu disimpan dari perangkat lain dengan jadwal dan template tersebut. Data dari perangkat ini belum masuk ke data utama dan tetap disimpan sebagai DRAFT.";
    const genericConflictMessage = "Konflik data: data inspeksi ini bentrok dengan data yang sudah ada di server. Data tetap disimpan sebagai DRAFT agar dapat diperiksa sebelum dikirim ulang.";

    const getInspectionConflictDisplayMessage = (message, record) => {
        const value = String(message || "").trim();
        const lower = value.toLowerCase();
        const duplicateInspection =
            lower.includes("an inspection already exists for this date") ||
            lower.includes("already exists for this date") ||
            (lower.includes("duplicate") && lower.includes("inspection") &&
             (lower.includes("schedule") || lower.includes("template"))) ||
            lower.includes("sudah lebih dulu disimpan") ||
            lower.includes("jadwal inspeksi ini sudah dipakai");
        const hasTenantSuite = (lower.includes("tenant") && lower.includes("suite")) ||
            !!(record && String(record.TenantID || "").trim() && String(record.SuiteNo || "").trim());
        if (duplicateInspection && hasTenantSuite)
            return tenantSuiteConflictMessage;
        if (duplicateInspection)
            return duplicateConflictMessage;

        // Never store a technical exception/SQL dump in the user-facing ConflictReason field.
        const technicalMarkers = [
            "system.exception", "sqlexception", "uncommittable transaction",
            "stack trace", "tahap:", "procedure", "line ", " at inspec."
        ];
        if (technicalMarkers.some(marker => lower.includes(marker)) || value.length > 300)
            return genericConflictMessage;

        return value || genericConflictMessage;
    };

    const getTemplateRecoveryReason = message => {
        const value = String(message || "").trim();
        const lower = value.toLowerCase();
        const markers = [
            "required option checklist item must be selected",
            "wajib dipilih sebelum inspection sync",
            "wajib diisi sebelum inspection sync",
            "tidak tersedia pada master checklist version",
            "tidak tersedia di master version",
            "template_detail_mismatch:",
            "inspection detail tidak sesuai dengan batasan inspection detail pada master template",
            "inspection type detail tidak ditemukan atau sudah tidak aktif",
            "inspection mode pada perangkat tidak sesuai dengan konfigurasi master inspection type",
            "inspection point mode pada perangkat tidak sesuai dengan konfigurasi master inspection type",
            "schedule selection pada perangkat tidak sesuai dengan konfigurasi master inspection type",
            "konfigurasi standard tidak boleh memiliki inspectionpointmode",
            "konfigurasi batch harus memiliki inspectionpointmode",
            "dynamic motor harus menggunakan batch / dynamic / param",
            "lightning daily harus menggunakan batch / map / inspect"
        ];
        return markers.some(marker => lower.includes(marker)) ? value : "";
    };

    const getInvalidOptionItemId = message => {
        const match = String(message || "").match(/Pilihan\s+'[^']*'\s+pada\s+.+?\(IDItem\s+(\d+)\)\s+tidak tersedia pada Master Checklist Version\./i);
        return match ? Number(match[1]) : 0;
    };

    const clearInvalidOptionAnswer = (items, invalidItemId) => {
        if (!Array.isArray(items) || !invalidItemId) return false;
        let cleared = false;
        items.forEach(item => {
            if (!item || Number(item.IDItem) !== invalidItemId) return;
            if (String(item.Value || "").trim() !== "") {
                item.Value = "";
                cleared = true;
            }
        });
        return cleared;
    };

    const getFailureCode = outcome => String(
        outcome && (outcome.reasonCode || outcome.ReasonCode || "")
    ).trim().toUpperCase();

    const getFailureAction = outcome => String(
        outcome && (outcome.action || outcome.Action || "")
    ).trim();

    const getFailureDetail = outcome => {
        const message = String(outcome && outcome.message || "").trim();
        const code = getFailureCode(outcome);
        if (code === "DATA_CONFLICT") return getInspectionConflictDisplayMessage(message);
        return message || "Server belum memberikan detail kegagalan.";
    };

    const getFailureLabel = code => {
        switch (String(code || "").toUpperCase()) {
            case "DATA_CONFLICT": return "KONFLIK DATA";
            case "TEMPLATE_CHANGED": return "MASTER TEMPLATE BERUBAH";
            case "REQUIRED_DATA_MISSING": return "DATA WAJIB BELUM LENGKAP";
            case "MASTER_DATA_CHANGED": return "MASTER DATA BERUBAH";
            case "AUTHORIZATION": return "AKSES / OTORISASI";
            case "PHOTO_ERROR": return "FOTO";
            default: return "SYNC GAGAL";
        }
    };

    const showInspectionSyncFailureDetails = async function (failureOutcomes, recordMap) {
        if (!failureOutcomes.length) return;

        const existing = document.getElementById("inspectionSyncFailureDetailModal");
        if (existing) existing.remove();

        const modal = document.createElement("div");
        modal.id = "inspectionSyncFailureDetailModal";
        modal.className = "modal fade";
        modal.tabIndex = -1;
        modal.setAttribute("aria-hidden", "true");

        const rows = failureOutcomes.map(outcome => {
            const localId = String(outcome.ClientInspectionID || "");
            const record = recordMap.get(localId) || {};
            const inspectionNo = record.InspectionNo ||
                ("TEMP-" + localId.replace(/-/g, "").substring(0, 8).toUpperCase());
            const code = getFailureCode(outcome);
            const label = getFailureLabel(code);
            const detail = getFailureDetail(outcome);
            const action = getFailureAction(outcome) ||
                "Buka Draft, periksa data, lalu Submit dan Sync ulang.";
            return '<div class="border rounded-3 p-3 mb-2">' +
                '<div class="d-flex justify-content-between align-items-start gap-2">' +
                '<div class="fw-semibold">' + escInspection(inspectionNo) + '</div>' +
                '<span class="badge text-bg-warning">' + escInspection(label) + '</span>' +
                '</div>' +
                '<div class="small mt-2"><strong>Masalah:</strong> ' + escInspection(detail) + '</div>' +
                '<div class="small text-muted mt-2"><strong>Tindakan:</strong> ' + escInspection(action) + '</div>' +
                '</div>';
        }).join("");

        modal.innerHTML =
            '<div class="modal-dialog modal-dialog-scrollable modal-lg">' +
            '<div class="modal-content">' +
            '<div class="modal-header">' +
            '<h5 class="modal-title">Detail Sync Inspeksi</h5>' +
            '<button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button>' +
            '</div>' +
            '<div class="modal-body">' +
            '<div class="alert alert-warning small">' +
            '<strong>' + failureOutcomes.length + ' inspeksi belum berhasil dikirim.</strong> ' +
            'Data tetap tersimpan di perangkat sebagai DRAFT. Periksa detail di bawah sebelum melakukan Submit dan Sync ulang.' +
            '</div>' +
            rows +
            '</div>' +
            '<div class="modal-footer">' +
            '<button type="button" class="btn btn-primary" data-bs-dismiss="modal">Tutup &amp; Lihat Draft</button>' +
            '</div>' +
            '</div></div>';

        document.body.appendChild(modal);
        modal.addEventListener("hidden.bs.modal", function () {
            modal.remove();
            if (typeof refreshSavedInspectionList === "function")
                refreshSavedInspectionList().catch(console.error);
        }, { once: true });

        if (window.bootstrap && bootstrap.Modal) {
            bootstrap.Modal.getOrCreateInstance(modal).show();
        } else {
            alert(failureOutcomes.map(outcome =>
                String(outcome.ClientInspectionID || "") + ": " + getFailureDetail(outcome)
            ).join("\n\n"));
            modal.remove();
        }
    };

    // Template/master validation failures are recoverable locally. Preserve the
    // complete local transaction (answers, points and photos) and reopen it as DRAFT.
    const templateRecoveryOutcomes = failed.filter(x => !!getTemplateRecoveryReason(x.message));
    const templateRecoveryIds = new Set(templateRecoveryOutcomes.map(x => String(x.ClientInspectionID || "")));
    let recoveredTemplateCount = 0;
    if (templateRecoveryOutcomes.length) {
        await new Promise((resolve, reject) => {
            const tx = db.transaction("inspection_records", "readwrite");
            const store = tx.objectStore("inspection_records");
            templateRecoveryOutcomes.forEach(outcome => {
                const clientId = String(outcome.ClientInspectionID || "");
                if (!clientId) return;
                const req = store.get(clientId);
                req.onsuccess = () => {
                    const record = req.result;
                    if (!record || record.OwnerEmployeeID !== login.employeeid ||
                        record.CompanyID !== companyId || record.LocationID !== locationId ||
                        record.SyncStatus === "SYNCED") return;

                    record.Status = "DRAFT";
                    record.SyncStatus = "PENDING";
                    const invalidOptionItemId = getInvalidOptionItemId(outcome.message);
                    if (invalidOptionItemId > 0) {
                        if (String(record.InspectionMode || "").toUpperCase() === "STANDARD") {
                            clearInvalidOptionAnswer(record.Items, invalidOptionItemId);
                        } else {
                            (Array.isArray(record.Points) ? record.Points : []).forEach(point => {
                                clearInvalidOptionAnswer(point && point.Items, invalidOptionItemId);
                            });
                        }
                    }
                    record.TemplateRecoveryReason = getTemplateRecoveryReason(outcome.message);
                    record.TemplateRecoveryAt = new Date().toISOString();
                    record.TemplateRecoveryNeedsMasterRefresh = true;
                    record.SyncFailureCode = getFailureCode(outcome) || "TEMPLATE_CHANGED";
                    record.SyncFailureDetail = getFailureDetail(outcome);
                    record.SyncFailureAction = getFailureAction(outcome) ||
                        "Buka Draft, periksa checklist dengan Master Template terbaru, lalu Submit dan Sync ulang.";
                    record.SyncFailureAt = new Date().toISOString();
                    record.SyncFailureReturnedToDraft = true;
                    delete record.ConflictReason;
                    delete record.ConflictTechnicalReason;
                    record.LastSyncAt = new Date().toISOString();
                    store.put(record);
                    recoveredTemplateCount++;
                };
                req.onerror = () => { try { tx.abort(); } catch (_) {} };
            });
            tx.oncomplete = () => resolve();
            tx.onerror = () => reject(tx.error || new Error("Template validation recovery failed"));
            tx.onabort = () => reject(tx.error || new Error("Template validation recovery aborted"));
        });

        // The local DRAFT is committed first. A failed master refresh never discards it.
        let templateMasterRefreshSucceeded = false;
        try {
            await getInspectionData();
            templateMasterRefreshSucceeded = true;
            await new Promise((resolve, reject) => {
                const tx = db.transaction("inspection_records", "readwrite");
                const store = tx.objectStore("inspection_records");
                templateRecoveryOutcomes.forEach(outcome => {
                    const req = store.get(String(outcome.ClientInspectionID || ""));
                    req.onsuccess = () => {
                        const record = req.result;
                        if (!record || record.Status !== "DRAFT" ||
                            record.OwnerEmployeeID !== login.employeeid ||
                            record.CompanyID !== companyId || record.LocationID !== locationId) return;
                        record.TemplateRecoveryNeedsMasterRefresh = false;
                        store.put(record);
                    };
                });
                tx.oncomplete = () => resolve();
                tx.onerror = () => reject(tx.error || new Error("Template recovery state update failed"));
                tx.onabort = () => reject(tx.error || new Error("Template recovery state update aborted"));
            });
        } catch (refreshError) {
            console.warn("Inspection template refresh after recovery failed; local drafts are retained:", refreshError);
        }
        if (recoveredTemplateCount > 0) {
            showToast(
                "SYNC GAGAL karena Master Template di server telah berubah atau tidak lagi sesuai dengan data inspeksi di perangkat. " +
                recoveredTemplateCount + " transaksi telah dikembalikan ke status DRAFT. " +
                (templateMasterRefreshSucceeded
                    ? "Master Template terbaru berhasil diunduh dan diperbarui di IndexedDB perangkat. "
                    : "Master Template terbaru BELUM berhasil diperbarui di perangkat. Pastikan koneksi tersedia, lalu jalankan Sync Master sebelum merevisi. ") +
                "Silakan buka Draft, periksa kembali checklist, lengkapi semua pilihan OPTION yang sekarang wajib, lalu Submit dan Sync ulang.",
                "warning"
            );
            window.dispatchEvent(new CustomEvent("inspectionTemplateRecovery", {
                detail: { count: recoveredTemplateCount }
            }));
        }
    }

    const isValidationConflict = message => {
        const text = String(message || "").toLowerCase();
        return /already exists|duplicate|invalid|required|not authorized|unauthorized|inactive|missing|not configured|belongs to another|locked|unavailable|another inspection|konflik data|sudah lebih dulu disimpan|sudah memiliki data di server|sudah tercatat di server|sudah ada di server|jadwal inspeksi ini sudah|inspeksi .* sudah tercatat/.test(text);
    };

    const remainingFailed = failed.filter(x => !templateRecoveryIds.has(String(x.ClientInspectionID || "")));
    const conflicts = remainingFailed.filter(x => isValidationConflict(x.message));
    if (conflicts.length) {
        await new Promise((resolve, reject) => {
            const tx = db.transaction("inspection_records", "readwrite");
            const store = tx.objectStore("inspection_records");
            conflicts.forEach(outcome => {
                const req = store.get(String(outcome.ClientInspectionID || ""));
                req.onsuccess = () => {
                    const record = req.result;
                    if (!record || record.OwnerEmployeeID !== login.employeeid ||
                        record.CompanyID !== companyId || record.LocationID !== locationId ||
                        record.SyncStatus === "SYNCED") return;

                    const technicalReason = outcome.message || "Server menolak transaksi ini.";
                    record.Status = "DRAFT";
                    record.SyncStatus = "CONFLICT";
                    record.ConflictTechnicalReason = technicalReason;
                    record.ConflictReason = getInspectionConflictDisplayMessage(technicalReason, record);
                    record.SyncFailureCode = getFailureCode(outcome) || "DATA_CONFLICT";
                    record.SyncFailureDetail = record.ConflictReason;
                    record.SyncFailureAction = getFailureAction(outcome) ||
                        "Periksa detail konflik pada Draft. Jangan hapus Draft jika data server belum diverifikasi.";
                    record.SyncFailureAt = new Date().toISOString();
                    record.SyncFailureReturnedToDraft = true;
                    record.LastSyncAt = new Date().toISOString();
                    store.put(record);
                };
            });
            tx.oncomplete = () => resolve();
            tx.onerror = () => reject(tx.error);
            tx.onabort = () => reject(tx.error || new Error("Conflict status update aborted"));
        });

        showToast(
            conflicts.length + " inspeksi mengalami konflik. Data tetap tersimpan sebagai DRAFT dan detail konflik dapat dilihat pada daftar Draft.",
            "warning"
        );
        window.dispatchEvent(new CustomEvent("inspectionConflict", { detail: { count: conflicts.length } }));
    }

    const retryableOutcomes = remainingFailed.filter(x => !isValidationConflict(x.message));
    const retryableFailures = retryableOutcomes.length;
    if (retryableFailures > 0) {
        await new Promise((resolve, reject) => {
            const tx = db.transaction("inspection_records", "readwrite");
            const store = tx.objectStore("inspection_records");
            retryableOutcomes.forEach(outcome => {
                const req = store.get(String(outcome.ClientInspectionID || ""));
                req.onsuccess = () => {
                    const record = req.result;
                    if (!record || record.OwnerEmployeeID !== login.employeeid ||
                        record.CompanyID !== companyId || record.LocationID !== locationId ||
                        record.SyncStatus === "SYNCED") return;

                    record.Status = "DRAFT";
                    record.SyncStatus = "PENDING";
                    record.SyncFailureCode = getFailureCode(outcome) || "SYNC_ERROR";
                    record.SyncFailureDetail = getFailureDetail(outcome);
                    record.SyncFailureAction = getFailureAction(outcome) ||
                        "Buka Draft untuk melihat detail, perbaiki data bila diperlukan, lalu Submit dan Sync ulang.";
                    record.SyncFailureAt = new Date().toISOString();
                    record.SyncFailureReturnedToDraft = true;
                    record.LastSyncAt = new Date().toISOString();
                    store.put(record);
                };
            });
            tx.oncomplete = () => resolve();
            tx.onerror = () => reject(tx.error || new Error("Sync failure status update aborted"));
            tx.onabort = () => reject(tx.error || new Error("Sync failure status update aborted"));
        });

        showToast(
            retryableFailures + " inspeksi belum berhasil dikirim. Data tetap tersimpan sebagai DRAFT. Detail masalah ditampilkan pada hasil Sync dan daftar Draft.",
            "warning"
        );
    }

    if (failed.length) {
        const recordMap = new Map(ownedRecords.map(record => [
            String(record.LocalInspectionID || ""), record
        ]));
        await showInspectionSyncFailureDetails(failed, recordMap);
    }

    if (typeof updateTotalPendingSync === "function") await updateTotalPendingSync();
    return { synced: successfulIds.size, failed: failed.length, conflicts: conflicts.length };
}

async function countPendingSyncInspections() {
    if (!db || !db.objectStoreNames.contains("inspection_records")) return 0;
    const login = getLoginData();
    if (!login) return 0;
    const companyLocation = (login.curcompany || "").split(";");
    return new Promise((resolve, reject) => {
        const tx = db.transaction("inspection_records", "readonly");
        const req = tx.objectStore("inspection_records").getAll();
        req.onsuccess = () => resolve((req.result || []).filter(record =>
            record.Status === "DONE" &&
            record.SyncStatus !== "SYNCED" &&
            record.OwnerEmployeeID === login.employeeid &&
            record.CompanyID === (companyLocation[0] || "") &&
            record.LocationID === (companyLocation[1] || "")
        ).length);
        req.onerror = () => reject(req.error);
    });
}

function blobToBase64(blob) {
    return new Promise((resolve, reject) => {

        let reader = new FileReader();

        reader.onloadend = () => resolve(reader.result);
        reader.onerror = reject;

        reader.readAsDataURL(blob);
    });
}
async function urlToBlob(url) {
    try {
        let imgRes = await fetch(url);
        if (!imgRes.ok) throw new Error("Gagal download gambar dari server");
        return await imgRes.blob(); // Mengembalikan data biner Blob
    } catch (err) {
        console.error("Gagal memproses URL: " + url, err);
        return null;
    }
}

async function convertPhotosToBase64(list) {
   let arr = [];
    for (let p of list) {
        arr.push({
            FileName: p.FileName,
            OrderNo: p.OrderNo,
            Base64:
                await blobToBase64(p.Blob)
        });
    }
    return arr;
}

async function saveOrUpdateWO(wo) {
    return new Promise((resolve, reject) => {
        let tx =
            db.transaction(
                ["workorder", "wo_checklist"],
                "readwrite"
            );
        let woStore =
            tx.objectStore("workorder");
        let checklistStore =
            tx.objectStore("wo_checklist");
        // =========================
        // CHECK CHECKLIST EXISTING
        // =========================
        let getReq =
            checklistStore.get(wo.KeyHD);
        getReq.onsuccess = function () {
            let checklist =
                getReq.result;

            if (!checklist) {
                resolve();
                return;
            }
            // =====================
            // VOID
            // =====================
            if (wo.Status === "VOID") {
                checklist.Status =
                    "DRAFT";
                checklist.VoidFlag = true;
            }
            checklistStore.put(checklist);
            resolve();
        };
        getReq.onerror =
            () => reject(getReq.error);
    });
}

function getPhotosByWO(keyHD, type = null) {

    return new Promise((resolve, reject) => {

        let tx = db.transaction("wo_photos", "readonly");
        let store = tx.objectStore("wo_photos");
        let index = store.index("KeyHD");

        let req = index.getAll(keyHD);

        req.onsuccess = function () {

            let result = req.result || [];

            // filter type kalau ada
            if (type) {
                result = result.filter(x => x.Type === type);
            }

            // urutkan berdasarkan OrderNo (kalau ada)
            result.sort((a, b) => (a.OrderNo || 0) - (b.OrderNo || 0));

            resolve(result);
        };

        req.onerror = function (e) {
            reject(e.target.error);
        };
    });
}

function getQueryString(name) {
    let params =
        new URLSearchParams(
            window.location.search
        );
    return params.get(name);
}

function promisifyPageMethod(method, ...args) {
    return new Promise((resolve, reject) => {
        method(...args, resolve, function (error) {
            // ASP.NET PageMethods error callbacks provide get_message(), not always .message.
            let message = "";
            try {
                if (error && typeof error.get_message === "function")
                    message = error.get_message();
                else if (error && error.message)
                    message = error.message;
                else if (typeof error === "string")
                    message = error;
                else if (error)
                    message = JSON.stringify(error);
            } catch (_) { }
            const normalized = new Error(message || "The server request failed without an error message.");
            normalized.serverError = error || null;
            reject(normalized);
        });
    });
}

function formatPeriodeTeks(stringPeriode) {
    if (!stringPeriode) return "";
    
    // Tambahkan tanggal standar "-01" agar bisa dibaca sebagai objek Date yang valid
    const dateObj = new Date(stringPeriode + "-01");
    
    // Gunakan Intl untuk mengubah menjadi nama bulan dan tahun
    // Gunakan 'en-US' untuk "July 2026", atau ganti 'id-ID' jika ingin "Juli 2026"
    const formatter = new Intl.DateTimeFormat('en-US', {
        month: 'long',
        year: 'numeric'
    });
    
    return formatter.format(dateObj); // Hasil: "July 2026"
}
function showPageSticky(show) {
    const sticky = document.getElementById("pageStickyBar");
    if (!sticky) return;
    sticky.style.display = show ? "" : "none";
}

async function scanBarcode(containerId, callback, onError, qrboxOption, scannerOptions) {
    if (window.__inspecBarcodeScanning)
        return;
    window.__inspecBarcodeScanning = true;
    try {
        window.__inspecHtml5QrCode =
            new Html5Qrcode(containerId, scannerOptions || false);
        await window.__inspecHtml5QrCode.start(
            {
                facingMode: "environment"
            },
            {
                fps: 15,
                // A slightly higher scan rate improves capture of moving or
                // narrow 1D barcodes without changing legacy callers.
                // Use a centered, responsive scan area when a caller
                // supplies a qrbox function; retain the legacy 250px default.
                qrbox: qrboxOption || 250
            },
            async function (decodedText) {
                // =====================================
                // SUCCESS HANYA SEKALI
                // =====================================
                if (!window.__inspecBarcodeScanning)
                    return;
                window.__inspecBarcodeScanning = false;
                // Simpan hasil scan
                const code = decodedText;
                // alert(code);
                // =====================================
                // STOP CAMERA
                // =====================================
                await stopBarcode();
                // =====================================
                // CALLBACK
                // =====================================
                try {
                    await callback(code);
                }
                catch (ex) {
                    console.error(
                        "Barcode callback error:",
                        ex
                    );
                }
            }
        );
    }
    catch (ex) {
        window.__inspecBarcodeScanning = false;
        // Bersihkan instance jika start gagal
        try {
            if (window.__inspecHtml5QrCode) {
                await window.__inspecHtml5QrCode.clear();
            }
        }
        catch (clearEx) {
        }
        window.__inspecHtml5QrCode = null;
        console.error(
            "Barcode scanner start error:",
            ex
        );
        if (onError)
            onError(ex);
        else
            throw ex;
    }
}
async function stopBarcode() {
    const scanner = window.__inspecHtml5QrCode;
    if (!scanner)
        return;
    // Invalidate callback scanner
    window.__inspecBarcodeScanning = false;
    try {
        await scanner.stop();
    }
    catch (ex) {
        console.warn(
            "Scanner stop:",
            ex
        );
    }
    try {
        await scanner.clear();
    }
    catch (ex) {
        console.warn(
            "Scanner clear:",
            ex
        );
    }
    if (window.__inspecHtml5QrCode === scanner)
        window.__inspecHtml5QrCode = null;
}
function compressImage(file, options) {
    return new Promise((resolve, reject) => {
        if (!options) {
            options = {
                maxWidth:640,
                maxHeight:640,
                maxSize:100*1024,   // 100 KB target for inspection photos
                quality:0.70,
                minQuality:0.25
            };
        }

        let maxSide = options.maxWidth;
        if (file.size > 15 * 1024 * 1024)
            maxSide = Math.min(maxSide, 800);
        else if (file.size > 8 * 1024 * 1024)
            maxSide = Math.min(maxSide, 1024);
        const MAX_WIDTH = maxSide;
        const MAX_HEIGHT = maxSide;         
        const MAX_SIZE = options.maxSize;     
        const START_QUALITY = options.quality;
        const MIN_QUALITY = options.minQuality;
        const STEP = 0.05;
        const img = new Image();
        const reader = new FileReader();
        reader.onload = function (e) {
            img.src = e.target.result;
        };
        img.onload = function () {
            //----------------------------------
            // Resize
            //----------------------------------
            const ratio = Math.min(
                MAX_WIDTH / img.width,
                MAX_HEIGHT / img.height,
                1   
            );
            const width =
                Math.round(img.width * ratio);
            const height =
                Math.round(img.height * ratio);
            const canvas =
                document.createElement("canvas");
            canvas.width = width;
            canvas.height = height;
            const ctx =
                canvas.getContext("2d");
            ctx.drawImage(
                img,
                0,
                0,
                width,
                height
            );
            //----------------------------------
            // Adaptive JPEG Quality
            //----------------------------------
            let quality = START_QUALITY;
            function exportBlob() {
                canvas.toBlob(
                    function (blob) {
                        if (!blob) {
                            reject("Compress failed");
                            return;
                        }
                        //----------------------------------
                        // Size OK
                        //----------------------------------
                        if (blob.size <= MAX_SIZE) {
                            img.onload = null;
                            img.onerror = null;
                            img.src = "";
                            resolve(blob);
                            return;
                        }
                        //----------------------------------
                        // Reduce quality
                        //----------------------------------
                        quality -= STEP;
                        if (quality >= MIN_QUALITY) {
                            exportBlob();
                            return;
                        }
                        //----------------------------------
                        // Give up
                        //----------------------------------
                        img.onload = null;
                        img.onerror = null;
                        img.src = "";
                        showToast(
                            "Photo is too large.",
                            "warning"
                        );
                        reject("Photo too large");
                    },
                    "image/jpeg",
                    quality
                );
            }
            exportBlob();
        };
        img.onerror = function () {
            reject("Invalid image.");
        };
        reader.onerror = function () {
            reject("Read image failed.");
        };
        reader.readAsDataURL(file);
    });
}
function formatJsonDate(jsonDateString, includeTime = false) {
    // 1. Ekstrak angka milidetik menggunakan Regex
    const matches = jsonDateString.match(/\/Date\((\d+)\)\//);
    if (!matches) return null;

    const date = new Date(Number(matches[1]));

    // 2. Ambil Komponen Tanggal (Selalu dihitung)
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    const datePart = `${year}-${month}-${day}`;

    // 3. Cek parameter: Jika includeTime bernilai false, langsung kembalikan tanggal saja
    if (!includeTime) {
        return datePart;
    }

    // 4. Jika includeTime bernilai true, hitung Komponen Waktu
    const hours = String(date.getHours()).padStart(2, '0');
    const minutes = String(date.getMinutes()).padStart(2, '0');
    const seconds = String(date.getSeconds()).padStart(2, '0');
    
    // Ambil 3 digit milidetik bawaan JS, lalu tambahkan '0' di ujung untuk format 4 digit (xxxx)
    const milliseconds = String(date.getMilliseconds()).padStart(3, '0');

    // 5. Gabungkan Tanggal dan Waktu lengkap
    return `${datePart} ${hours}:${minutes}:${seconds}:${milliseconds}`;
}

async function setLastSyncData(companyId, locationId) {
    return new Promise((resolve, reject) => {
        const tx = db.transaction(
            ["meter", "workorder"],
            "readonly"
        );
        //----------------------------------
        // Meter
        //----------------------------------
        const meterStore =
            tx.objectStore("meter");
        const keyRange =
            IDBKeyRange.bound(
                [companyId, locationId],
                [companyId, locationId, []]
            );
        let topPeriod = null;
        let maxMeterSync = null;
        let maxWorkOrderSync = null;
        //----------------------------------
        // Period
        //----------------------------------
        meterStore
            .index("by_period")
            .openCursor(keyRange, "prev")
            .onsuccess = function (e) {
                const cursor = e.target.result;
                if (cursor) {
                    topPeriod =
                        cursor.value.Period;
                }
            };
        //----------------------------------
        // Meter SyncDate
        //----------------------------------
        meterStore
            .index("by_sync_date")
            .openCursor(keyRange, "prev")
            .onsuccess = function (e) {
                const cursor = e.target.result;
                if (cursor) {
                    maxMeterSync =
                        cursor.value.SyncDate;
                }
            };
        //----------------------------------
        // WorkOrder LastUpdated
        //----------------------------------
        const woStore =
            tx.objectStore("workorder");
        const woRange =
            IDBKeyRange.bound(
                [companyId, locationId],
                [companyId, locationId, []]
            );

        woStore
            .index("by_company_location_lastupdated")
            .openCursor(woRange, "prev")
            .onsuccess = function (e) {

                const cursor = e.target.result;

                if (cursor) {

                    maxWorkOrderSync =
                        cursor.value.LastUpdated;

                }

            };
        //----------------------------------
        // Complete
        //----------------------------------
        tx.oncomplete = function () {
            try {
                const login =
                    getLoginData();
                if (login) {
                    if (
                        topPeriod &&
                        !login.lastMeterPeriod
                    ) {
                        login.lastMeterPeriod =
                            formatJsonDate(
                                topPeriod
                            );
                    }
                    if (
                        maxMeterSync &&
                        (
                            !login.lastMeterSync ||
                            login.lastMeterSync ==
                            "1900-01-02"
                        )
                    ) {
                        login.lastMeterSync =
                            maxMeterSync;
                    }
                    if (
                        maxWorkOrderSync &&
                        (
                            !login.lastsyncw ||
                            login.lastsyncw ==
                            ""
                        )
                    ) {
                        login.lastsyncw =
                            formatJsonDate(maxWorkOrderSync, true);
                    }
                    setLoginData(login);
                }
                resolve({
                    topPeriod,
                    maxMeterSync,
                    maxWorkOrderSync
                });
            }
            catch (err) {
                reject(err);
            }
        };
        tx.onerror = function () {
            reject(tx.error);
        };
    });
}

function getCurrentCompany()
{
    const login = getLoginData();

    if(!login || !login.curcompany)
    {
        return {
            companyId: "",
            locationId: ""
        };
    }

    const parts = login.curcompany.split(";");

    return {
        companyId: parts[0] || "",
        locationId: parts[1] || ""
    };
}
function getBarcodeNo(meterNo) {
    if (meterNo == null)
        return "";

    let value = String(meterNo).trim();

    if (value.length < 10) {

        return value.padStart(10, "0");

    }

    if (value.length > 10) {

        return value.slice(-10);

    }
    return value;
}