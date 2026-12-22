let currentSection = null;
let currentItem = null;
let currentTemplates = [];
let currentTemplate = [];
let currentVersions = [];
let currentVersion = null;
let currentVersionData = null;
let currentSelectedSection = null;
let currentSelectedItem = null;
let currentSelectedSubSection = null;
let groupEquipmentCache = [];
let groupEquipmentCacheSectionId = null;
let modelCache = [];
let explorerKeyword = "";
let explorerSearchTimer = null;
let dirtyUITimer = null;
const templateCache =
{
    sections:{},
    deleted:
    {
        templates:[],
        versions:[]
    },    
    Dirty:false
};
let sectionSortable = null;
let sectionIdCounter = 0;
let groupSortable=null;

let originalStateJson = '';
let isDirty = false;

let isReadonlyMode = false;

// Prevent slower, earlier version loads from overwriting a more recent selection.
let versionStructureLoadRequestId = 0;
let templateVersionsLoadRequestId = 0;
let templatePropertiesLoadRequestId = 0;

// Multi-user cache synchronization. The editor remains cache-first for normal
// navigation, while loaded Sections are checked periodically for persisted changes.
let templateCacheSyncTimer = null;
let templateCacheSyncBusy = false;
const templateExternalConflictSections = new Set();

// Share in-flight Version structure requests by persisted IDVersion. A request
// can finish after navigation and still populate its owning Version cache.
const versionStructureLoadPromises = new Map();

// Share one Version metadata request per Template. A request may finish after
// the user has selected another Template; its result is still cached for reuse.
const templateVersionsLoadPromises = new WeakMap();

function isTemplatePropertiesRequestCurrent(requestId) {
    return requestId == null || requestId === templatePropertiesLoadRequestId;
}

// Undo/Redo is an in-memory history for edits that have not been committed by Save All.
let templateUndoStack = [];
let templateRedoStack = [];
let templateHistorySnapshot = null;
let templateHistoryRestoring = false;

function captureTemplateHistoryState() {
    return {
        cache: JSON.parse(JSON.stringify(templateCache)),
        selection: {
            sectionId: currentTemplate && currentTemplate.SectionID != null ? String(currentTemplate.SectionID) : "",
            templateRuntimeId: currentTemplate && currentTemplate.RuntimeTemplateID != null ? String(currentTemplate.RuntimeTemplateID) : "",
            versionRuntimeId: currentVersion && currentVersion.RuntimeVersionID != null ? String(currentVersion.RuntimeVersionID) : "",
            sectionRuntimeId: currentSection && currentSection.RuntimeSectionID != null ? String(currentSection.RuntimeSectionID) : "",
            itemRuntimeId: currentItem && currentItem.RuntimeItemID != null ? String(currentItem.RuntimeItemID) : ""
        }
    };
}

function updateTemplateHistoryButtons() {
    const undo = document.getElementById("btnTemplateUndo");
    const redo = document.getElementById("btnTemplateRedo");
    if (undo) undo.disabled = isReadonlyMode || templateUndoStack.length === 0;
    if (redo) redo.disabled = isReadonlyMode || templateRedoStack.length === 0;
}

function clearTemplateHistory() {
    templateUndoStack = [];
    templateRedoStack = [];
    templateHistorySnapshot = captureTemplateHistoryState();
    updateTemplateHistoryButtons();
}

function recordTemplateHistoryChange() {
    if (templateHistoryRestoring) return;
    const next = captureTemplateHistoryState();
    if (!templateHistorySnapshot) {
        templateHistorySnapshot = next;
        updateTemplateHistoryButtons();
        return;
    }
    if (JSON.stringify(next.cache) === JSON.stringify(templateHistorySnapshot.cache)) return;
    templateUndoStack.push(templateHistorySnapshot);
    if (templateUndoStack.length > 40) templateUndoStack.shift();
    templateRedoStack = [];
    templateHistorySnapshot = next;
    updateTemplateHistoryButtons();
}

function restoreTemplateHistoryState(state) {
    if (!state) return;
    templateHistoryRestoring = true;
    try {
        const restoredCache = JSON.parse(JSON.stringify(state.cache));
        Object.keys(templateCache).forEach(key => delete templateCache[key]);
        Object.assign(templateCache, restoredCache);

        const selection = state.selection || {};
        const sectionCache = templateCache.sections && templateCache.sections[selection.sectionId];
        const templateNode = sectionCache && sectionCache.Templates
            ? sectionCache.Templates[selection.templateRuntimeId] : null;
        currentTemplate = templateNode ? templateNode.Template : null;
        currentVersions = templateNode && templateNode.Versions
            ? Object.values(templateNode.Versions) : [];
        // JSON snapshots split shared VersionInfo references; restore the alias used by Save All dirty tracking.
        currentVersions.forEach(node => {
            if (node && node.Structure && node.VersionInfo)
                node.Structure.VersionInfo = node.VersionInfo;
        });
        const versionNode = templateNode && templateNode.Versions
            ? templateNode.Versions[selection.versionRuntimeId] : null;
        currentVersion = versionNode ? versionNode.VersionInfo : null;
        currentVersionData = versionNode ? versionNode.Structure : null;
        currentSection = null;
        currentItem = null;
        currentSelectedSection = null;
        currentSelectedItem = null;
        currentSelectedSubSection = null;

        if (currentTemplate) {
            const versionContainer = document.querySelector(
                '.template-version-container[data-template-id="' + currentTemplate.RuntimeTemplateID + '"]'
            );
            if (versionContainer) renderTemplateVersions(currentVersions, versionContainer);
        }

        if (currentVersionData) {
            renderVersionStructure(currentVersionData);
            if (selection.itemRuntimeId) {
                const itemRow = document.querySelector('.item-row[data-id="' + selection.itemRuntimeId + '"]');
                if (itemRow) selectItem(itemRow);
            } else if (selection.sectionRuntimeId) {
                const sectionBox = document.querySelector('.section-box[data-id="' + selection.sectionRuntimeId + '"]');
                if (sectionBox) selectSection(sectionBox);
            }
        } else {
            clearBuilderPanel();
            clearPropertiesPanel();
        }

        evaluateDirtyState();
    } finally {
        templateHistoryRestoring = false;
        templateHistorySnapshot = captureTemplateHistoryState();
        updateTemplateHistoryButtons();
    }
}

function undoTemplateChange() {
    if (isReadonlyMode || !templateUndoStack.length) return;
    templateRedoStack.push(captureTemplateHistoryState());
    const previous = templateUndoStack.pop();
    restoreTemplateHistoryState(previous);
}

function redoTemplateChange() {
    if (isReadonlyMode || !templateRedoStack.length) return;
    templateUndoStack.push(captureTemplateHistoryState());
    const next = templateRedoStack.pop();
    restoreTemplateHistoryState(next);
}

document.addEventListener("keydown", function (event) {
    if (!(event.ctrlKey || event.metaKey) || event.altKey) return;
    const target = event.target;
    if (target && (target.matches("input, textarea, select") || target.isContentEditable)) return;
    if (String(event.key || "").toLowerCase() === "z" && !event.shiftKey) {
        if (templateUndoStack.length && !isReadonlyMode) {
            event.preventDefault();
            undoTemplateChange();
        }
    } else if (String(event.key || "").toLowerCase() === "y" ||
        (String(event.key || "").toLowerCase() === "z" && event.shiftKey)) {
        if (templateRedoStack.length && !isReadonlyMode) {
            event.preventDefault();
            redoTemplateChange();
        }
    }
});

let groupData = [];

let itemOptionTagManager = null;
let versionTagManager = null;
let nextRuntimeId = 100000;

// Runtime IDs are temporary client identities, but persisted rows may already
// carry values in the same positive numeric range. Reconcile against every
// cached Runtime*ID before allocating so a reload/Restore cannot reuse one.
function collectUsedPositiveRuntimeIDs() {
    const used = new Set();
    const visited = new Set();
    const runtimeIdNames = {
        RuntimeTemplateID: true, RuntimeVersionID: true,
        RuntimeSectionID: true, RuntimeSubSectionID: true,
        RuntimeItemID: true, RuntimeGroupID: true
    };
    function visit(value) {
        if (!value || typeof value !== "object" || visited.has(value)) return;
        visited.add(value);
        if (Array.isArray(value)) {
            value.forEach(visit);
            return;
        }
        Object.keys(value).forEach(function (key) {
            const child = value[key];
            if (runtimeIdNames[key]) {
                const id = Number(child);
                if (Number.isSafeInteger(id) && id > 0) used.add(id);
            }
            if (child && typeof child === "object") visit(child);
        });
    }
    visit(templateCache);
    visit(currentVersionData);
    return used;
}
const dbLength =
{
    TemplateNo:10,
    TemplateName:200,
    VersionName: 10,
    Version:10,
    Remark:255,
    SectionName:200,
    ItemName:500,
    GroupName:100,
    Unit:20
};
let companyId = null;
let locationId = null;

let templateSessionDraftTimer = null;
let templateSessionSaveRecoveryArmed = false;

let templateSessionTabToken = null;
function getTemplateSessionTabToken() {
    if (templateSessionTabToken) return templateSessionTabToken;
    const tokenKey = "INSPEC.TemplateBuilder.TabSession.v1";
    let token = "";
    try { token = sessionStorage.getItem(tokenKey) || ""; } catch (_) {}
    if (!token) {
        token = Date.now().toString(36) + "." + Math.random().toString(36).slice(2) +
            "." + Math.random().toString(36).slice(2);
        try { sessionStorage.setItem(tokenKey, token); }
        catch (error) { console.warn("Template Builder tab token could not be persisted:", error); }
    }
    templateSessionTabToken = token;
    return templateSessionTabToken;
}

function getTemplateSessionDraftKey() {
    const login = typeof getLoginData === "function" ? (getLoginData() || {}) : {};
    return "INSPEC.TemplateBuilder.Draft.v2." + [
        login.userid || login.employeeid || "unknown",
        login.employeeid || "",
        companyId || "",
        locationId || "",
        getTemplateSessionTabToken()
    ].map(function (value) { return encodeURIComponent(String(value)); }).join(".");
}

function persistTemplateSessionDraft() {
    if (!templateCache || !templateCache.Dirty) return;
    try {
        // Keep the active editor's canonical cache node pointed at the latest structure.
        if (currentTemplate && currentVersionData) {
            const node = getTemplateCache(currentTemplate.SectionID, currentTemplate.RuntimeTemplateID);
            const versionNode = node && Object.values(node.Versions || {}).find(function (item) {
                return String(item && item.VersionInfo && item.VersionInfo.RuntimeVersionID || "") ===
                    String(currentVersion && currentVersion.RuntimeVersionID || "");
            });
            if (versionNode) {
                versionNode.Structure = currentVersionData;
                if (currentVersionData.VersionInfo) versionNode.VersionInfo = currentVersionData.VersionInfo;
            }
        }
        const selection = {
            sectionId: currentTemplate && currentTemplate.SectionID != null ? String(currentTemplate.SectionID) : "",
            templateRuntimeId: currentTemplate && currentTemplate.RuntimeTemplateID != null ? String(currentTemplate.RuntimeTemplateID) : "",
            versionRuntimeId: currentVersion && currentVersion.RuntimeVersionID != null ? String(currentVersion.RuntimeVersionID) : ""
        };
        const cacheSnapshot = {
            sections: {},
            deleted: JSON.parse(JSON.stringify(templateCache.deleted || { templates: [], versions: [] })),
            Dirty: true
        };
        Object.entries(templateCache.sections || {}).forEach(function (entry) {
            const sectionId = entry[0], section = entry[1], templates = {};
            Object.entries(section.Templates || {}).forEach(function (templateEntry) {
                const key = templateEntry[0], node = templateEntry[1];
                const selected = selection.sectionId === String(sectionId) &&
                    selection.templateRuntimeId === String(node && node.Template && node.Template.RuntimeTemplateID || key);
                const templateDirty = !!(node && node.Template && (node.Template.Dirty || node.Template.MetadataDirty));
                const versionDirty = Object.values(node && node.Versions || {}).some(function (version) {
                    return !!(version && version.VersionInfo && version.VersionInfo.Dirty) ||
                        !!(version && version.Structure && version.Structure.VersionInfo && version.Structure.VersionInfo.Dirty);
                });
                if (selected || templateDirty || versionDirty)
                    templates[key] = node;
            });
            if (Object.keys(templates).length)
                cacheSnapshot.sections[sectionId] = { Dirty: !!section.Dirty, Templates: templates };
        });
        const snapshot = {
            version: 1,
            savedAt: new Date().toISOString(),
            cache: JSON.parse(JSON.stringify(cacheSnapshot)),
            selection: selection,
            loadedSections: Array.from(document.querySelectorAll(".template-list-container[data-loaded='1']"))
                .map(function (element) { return String(element.dataset.sectionId || ""); })
                .filter(Boolean),
            expandedSections: Array.from(document.querySelectorAll(".template-list-container[data-loaded='1']"))
                .filter(function (element) { return !!element.closest(".accordion-collapse.show"); })
                .map(function (element) { return String(element.dataset.sectionId || ""); })
                .filter(function (sectionId) { return !!cacheSnapshot.sections[sectionId]; })
        };
        const serialized = JSON.stringify(snapshot);
        const key = getTemplateSessionDraftKey();
        let saved = false;
        try {
            sessionStorage.setItem(key, serialized);
            saved = true;
        } catch (sessionError) {
            console.warn("Template Builder sessionStorage checkpoint failed:", sessionError);
        }
        try {
            localStorage.setItem(key, serialized);
            saved = true;
        } catch (localError) {
            console.warn("Template Builder localStorage checkpoint failed:", localError);
        }
        if (!saved)
            showToast("Draft belum berhasil disimpan ke browser. Jangan tutup halaman ini; periksa kapasitas/izin penyimpanan browser.", "warning");
    } catch (error) {
        console.warn("Template Builder local session draft could not be serialized:", error);
        showToast("Draft lokal gagal dibuat. Perubahan masih ada di layar, tetapi belum aman dari kehilangan sesi.", "warning");
    }
}

function scheduleTemplateSessionDraftSave() {
    if (templateSessionDraftTimer) clearTimeout(templateSessionDraftTimer);
    templateSessionDraftTimer = setTimeout(function () {
        templateSessionDraftTimer = null;
        persistTemplateSessionDraft();
    }, 180);
}

// Periodic safety checkpoint: only serialize when there are unsaved changes.
// The short debounce above remains the primary save; this catches edits made
// through controls that do not emit the usual input/change events.
const TEMPLATE_SESSION_AUTOSAVE_INTERVAL_MS = 60 * 1000;
let templateSessionAutosaveTimer = null;

function runTemplateSessionAutosave() {
    if (!templateCache || !templateCache.Dirty) return;
    persistTemplateSessionDraft();
}

function startTemplateSessionAutosave() {
    if (templateSessionAutosaveTimer) return;
    templateSessionAutosaveTimer = setInterval(
        runTemplateSessionAutosave,
        TEMPLATE_SESSION_AUTOSAVE_INTERVAL_MS
    );
}

// Start once the editor script is loaded. The timer never calls the server;
// it only checkpoints the dirty draft into browser sessionStorage.
startTemplateSessionAutosave();

function getTemplateSessionContinuationKey() {
    return getTemplateSessionDraftKey() + ".continuation";
}

function markTemplatePostbackContinuation() {
    const key = getTemplateSessionContinuationKey();
    const stamp = String(Date.now());
    try { sessionStorage.setItem(key, stamp); }
    catch (error) { console.warn("Template Builder session continuation marker failed:", error); }
    try { localStorage.setItem(key, stamp); }
    catch (error) { console.warn("Template Builder local continuation marker failed:", error); }
}

function preserveTemplateDraftForSessionRecovery() {
    if (!templateCache || !templateCache.Dirty) return;
    // Save the latest in-memory model before leaving the page, regardless of
    // whether expiry happened during Save All or an ordinary editor request.
    persistTemplateSessionDraft();
    markTemplatePostbackContinuation();
    templateSessionSaveRecoveryArmed = false;
}

function armTemplateSaveSessionRecovery() {
    templateSessionSaveRecoveryArmed = true;
    // Capture the latest in-memory structure immediately before a save request.
    // The normal 180ms draft timer is intentionally not relied upon here.
    persistTemplateSessionDraft();
}

function disarmTemplateSaveSessionRecovery() {
    templateSessionSaveRecoveryArmed = false;
}

function markTemplateSaveSessionContinuation() {
    if (!templateSessionSaveRecoveryArmed) return;
    markTemplatePostbackContinuation();
    templateSessionSaveRecoveryArmed = false;
}

function clearTemplateSessionContinuation() {
    const key = getTemplateSessionContinuationKey();
    try { sessionStorage.removeItem(key); }
    catch (error) { console.warn("Template Builder session continuation marker could not be cleared:", error); }
    try { localStorage.removeItem(key); }
    catch (error) { console.warn("Template Builder local continuation marker could not be cleared:", error); }

    // Retire the old shared-key continuation marker after migration/recovery.
    const login = typeof getLoginData === "function" ? (getLoginData() || {}) : {};
    const legacyKey = "INSPEC.TemplateBuilder.Draft.v1." + [
        login.userid || login.employeeid || "unknown", login.employeeid || "",
        companyId || "", locationId || ""
    ].map(function (value) { return encodeURIComponent(String(value)); }).join(".") + ".continuation";
    try { sessionStorage.removeItem(legacyKey); } catch (_) {}
    try { localStorage.removeItem(legacyKey); } catch (_) {}
}

function bindTemplatePostbackContinuation() {
    if (window.__inspecTemplatePostbackContinuationBound) return;
    window.__inspecTemplatePostbackContinuationBound = true;

    // ASP.NET AutoPostBack / __doPostBack.
    if (typeof window.__doPostBack === "function") {
        const originalDoPostBack = window.__doPostBack;
        window.__doPostBack = function () {
            markTemplatePostbackContinuation();
            return originalDoPostBack.apply(this, arguments);
        };
    }

    // Covers explicit form submissions used by page controls.
    document.addEventListener("submit", function (event) {
        if (event && event.target && event.target.tagName === "FORM")
            markTemplatePostbackContinuation();
    }, true);

    // Covers scripts that invoke HTMLFormElement.submit() directly.
    const nativeSubmit = HTMLFormElement.prototype.submit;
    if (typeof nativeSubmit === "function" && !nativeSubmit.__inspecTemplateWrapped) {
        const wrappedSubmit = function () {
            markTemplatePostbackContinuation();
            return nativeSubmit.apply(this, arguments);
        };
        wrappedSubmit.__inspecTemplateWrapped = true;
        HTMLFormElement.prototype.submit = wrappedSubmit;
    }
}

function clearTemplateSessionDraft() {
    // Never clear another tab/user/company's draft. The current tab has a
    // dedicated key; continuation state is scoped to that same key.
    try {
        const key = getTemplateSessionDraftKey();
        try { sessionStorage.removeItem(key); } catch (_) {}
        try { localStorage.removeItem(key); } catch (_) {}
        clearTemplateSessionContinuation();
    } catch (error) {
        console.warn("Template Builder local session draft could not be cleared:", error);
    }
}

async function restoreTemplateSessionDraft() {
    let snapshot = null;
    let raw = null;
    try {
        const continuationKey = getTemplateSessionContinuationKey();
        let continuation = sessionStorage.getItem(continuationKey) || localStorage.getItem(continuationKey);
        const login = typeof getLoginData === "function" ? (getLoginData() || {}) : {};
        const legacyBaseKey = "INSPEC.TemplateBuilder.Draft.v1." + [
            login.userid || login.employeeid || "unknown", login.employeeid || "",
            companyId || "", locationId || ""
        ].map(function (value) { return encodeURIComponent(String(value)); }).join(".");
        if (!continuation) {
            try { continuation = sessionStorage.getItem(legacyBaseKey + ".continuation") ||
                localStorage.getItem(legacyBaseKey + ".continuation"); } catch (_) {}
        }
        if (!continuation) return false;

        const draftKey = getTemplateSessionDraftKey();
        const candidates = [];
        [sessionStorage, localStorage].forEach(function (storage) {
            try {
                const value = storage.getItem(draftKey);
                if (!value) return;
                const parsed = JSON.parse(value);
                if (parsed && (parsed.version === 1 || parsed.version === 2) &&
                    parsed.cache && parsed.cache.sections &&
                    !isNaN(Date.parse(parsed.savedAt || ""))) {
                    candidates.push({ raw: value, snapshot: parsed, savedAt: Date.parse(parsed.savedAt) });
                }
            } catch (storageError) {
                console.warn("An invalid Template Builder draft copy was ignored:", storageError);
            }
        });
        // Backward-compatible recovery of the pre-tab-isolation draft. It is
        // read-only fallback; new checkpoints are always written to the tab key.
        if (!candidates.length) {
            const legacyKey = legacyBaseKey;
            [sessionStorage, localStorage].some(function (storage) {
                try {
                    const value = storage.getItem(legacyKey);
                    const parsed = value && JSON.parse(value);
                    if (parsed && parsed.version === 1 && parsed.cache && parsed.cache.sections &&
                        !isNaN(Date.parse(parsed.savedAt || ""))) {
                        candidates.push({ raw: value, snapshot: parsed, savedAt: Date.parse(parsed.savedAt) });
                        return true;
                    }
                } catch (_) {}
                return false;
            });
        }
        if (!candidates.length) {
            console.warn("Template Builder recovery marker exists but no valid local draft was found. Clearing the stale marker.");
            clearTemplateSessionContinuation();
            return false;
        }
        candidates.sort(function (a, b) { return b.savedAt - a.savedAt; });
        raw = candidates[0].raw;
        snapshot = candidates[0].snapshot;
    } catch (error) {
        console.warn("Template Builder local session draft could not be read:", error);
        showToast("Draft recovery ditemukan tetapi tidak dapat dibaca. Jangan hapus data browser.", "warning");
        return false;
    }
    if (!snapshot || (snapshot.version !== 1 && snapshot.version !== 2) ||
        !snapshot.cache || !snapshot.cache.sections) return false;

    const restoreDraft = window.confirm(
        "Draft Template Builder dari sesi sebelumnya ditemukan (" +
        new Date(snapshot.savedAt || Date.now()).toLocaleString() +
        ").\n\nPulihkan semua perubahan yang belum tersimpan?\n\nPilih Cancel untuk menggunakan data terbaru dari server."
    );
    if (!restoreDraft) {
        clearTemplateSessionDraft(false);
        return false;
    }

    try {
        const savedSections = snapshot.cache.sections || {};
        const sectionsToRestore = Array.from(new Set(
            (snapshot.loadedSections || Object.keys(savedSections).filter(function (id) {
                const section = savedSections[id] || {};
                return Object.keys(section.Templates || {}).length > 0;
            })).concat(snapshot.selection && snapshot.selection.sectionId ? [String(snapshot.selection.sectionId)] : [])
        ));
        // Load all server baselines first, then validate every saved Template
        // revision before mutating any live cache node (all-or-nothing recovery).
        const restoreHeaders = {};
        for (const sectionId of sectionsToRestore) {
            const header = document.getElementById("rootHeader_" + sectionId);
            restoreHeaders[sectionId] = header;
            if (header) await loadTemplatesBySection(sectionId, header, true);
        }
        const revisionConflicts = [];
        sectionsToRestore.forEach(function (sectionId) {
            const liveSection = getSectionCache(sectionId);
            const savedSection = savedSections[sectionId] || { Templates: {}, Dirty: false };
            Object.values(savedSection.Templates || {}).forEach(function (savedNode) {
                const savedTemplate = savedNode && savedNode.Template;
                const savedId = Number(savedTemplate && savedTemplate.IDTemplate || 0);
                if (savedId <= 0) return;
                const liveNode = Object.values(liveSection.Templates || {}).find(function (node) {
                    return Number(node && node.Template && node.Template.IDTemplate || 0) === savedId;
                });
                const savedRevision = String(savedTemplate.Revision || "");
                const liveRevision = String(liveNode && liveNode.Template && liveNode.Template.Revision || "");
                if (savedRevision && liveRevision && savedRevision !== liveRevision)
                    revisionConflicts.push(savedTemplate.TemplateNo || savedId);
            });
        });
        if (revisionConflicts.length) {
            showToast("Draft tidak dipulihkan karena Template berikut sudah berubah di server: " +
                Array.from(new Set(revisionConflicts)).join(", ") +
                ". Draft lokal tetap disimpan; periksa konflik sebelum melanjutkan.", "warning");
            return false;
        }
        for (const sectionId of sectionsToRestore) {
            const header = restoreHeaders[sectionId];
            const liveSection = getSectionCache(sectionId);
            const savedSection = savedSections[sectionId] || { Templates: {}, Dirty: false };
            Object.entries(savedSection.Templates || {}).forEach(function (entry) {
                const key = entry[0], savedNode = entry[1];
                const savedId = Number(savedNode && savedNode.Template && savedNode.Template.IDTemplate || 0);
                Object.entries(liveSection.Templates || {}).forEach(function (liveEntry) {
                    const liveId = Number(liveEntry[1] && liveEntry[1].Template && liveEntry[1].Template.IDTemplate || 0);
                    if (savedId > 0 && liveId === savedId && liveEntry[0] !== key)
                        delete liveSection.Templates[liveEntry[0]];
                });
                liveSection.Templates[key] = savedNode;
            });
            const deletedTemplateIds = new Set((snapshot.cache.deleted && snapshot.cache.deleted.templates || [])
                .map(function (item) { return Number(item && item.IDTemplate || 0); }).filter(function (id) { return id > 0; }));
            Object.entries(liveSection.Templates || {}).forEach(function (entry) {
                const id = Number(entry[1] && entry[1].Template && entry[1].Template.IDTemplate || 0);
                if (id > 0 && deletedTemplateIds.has(id)) delete liveSection.Templates[entry[0]];
            });
            liveSection.Dirty = !!savedSection.Dirty;
            liveSection.isLoaded = true;

            const root = header && header.getAttribute("data-bs-target")
                ? document.querySelector(header.getAttribute("data-bs-target")) : null;
            const container = root && root.querySelector(".template-list-container");
            if (container) {
                container.dataset.sectionId = sectionId;
                container.dataset.loaded = "1";
                renderTemplates(Object.values(liveSection.Templates || {}), container, sectionId);
            }
        }

        templateCache.deleted = snapshot.cache.deleted || { templates: [], versions: [] };
        templateCache.Dirty = true;
        evaluateDirtyState();

        const selection = snapshot.selection || {};
        if (selection.sectionId && selection.templateRuntimeId) {
            await onTemplateClick(null, selection.templateRuntimeId, selection.sectionId);
            if (selection.versionRuntimeId) {
                const versionElement = document.querySelector(
                    '.template-version-container[data-template-id="' + selection.templateRuntimeId + '"] ' +
                    '.template-version-item[data-version-id="' + selection.versionRuntimeId + '"]'
                );
                if (versionElement)
                    await loadVersionStructure(selection.templateRuntimeId, selection.versionRuntimeId, versionElement);
            }
        }
        const sectionsToExpand = Array.from(new Set((snapshot.expandedSections || []).concat(
            snapshot.selection && snapshot.selection.sectionId ? [String(snapshot.selection.sectionId)] : []
        )));
        sectionsToExpand.forEach(function (sectionId) {
            const header = document.getElementById("rootHeader_" + sectionId);
            const root = header && header.getAttribute("data-bs-target")
                ? document.querySelector(header.getAttribute("data-bs-target")) : null;
            if (root && window.bootstrap && bootstrap.Collapse)
                bootstrap.Collapse.getOrCreateInstance(root, { toggle: false }).show();
        });
        clearTemplateSessionContinuation();
        showToast("Draft Template lokal dipulihkan. Periksa perubahan lalu tekan Save All Template.", "info");
        return true;
    } catch (error) {
        console.error("Template Builder local draft restore failed:", error);
        // Keep both the draft and its continuation marker so recovery can be retried.
        showToast("Draft lokal tersedia, tetapi gagal dipulihkan sepenuhnya. Draft tetap disimpan untuk dicoba kembali.", "warning");
        return false;
    }
}

function validatePageAccess() {
    // Access is enforced server-side by WAL.PB.AllowRead and each Session-enabled WebMethod.
    return true;
}

function generateRuntimeID()
{
    const used = collectUsedPositiveRuntimeIDs();
    let maximumUsed = 100000;
    used.forEach(function (id) { if (id > maximumUsed) maximumUsed = id; });
    let candidate = Math.max(Number(nextRuntimeId) || 100000, maximumUsed);
    do {
        candidate++;
        if (candidate > 2147483646) candidate = 100001;
    } while (used.has(candidate));
    nextRuntimeId = candidate;
    return candidate;
}

// New REPEAT fields use negative RuntimeRepeatID values. Save All requires these
// temporary IDs to be unique across its complete payload, not only per REPEAT item.
// Scan cached/recovered drafts so a page reload cannot reuse an earlier ID.
let nextRepeatRuntimeId = 100000;

function collectUsedRepeatRuntimeIDs(reserved)
{
    const used = new Set();
    const visited = new Set();

    function visitStructure(structure)
    {
        if (!structure || visited.has(structure)) return;
        visited.add(structure);
        (structure.Sections || []).forEach(function(section) {
            (section.Items || []).forEach(function(item) {
                (Array.isArray(item.RepeatFields) ? item.RepeatFields : []).forEach(function(field) {
                    const idRepeat = Number(field.IDRepeat || 0);
                    const runtimeId = Number(field.RuntimeRepeatID || 0);
                    if (idRepeat <= 0 && runtimeId < 0) used.add(runtimeId);
                });
            });
        });
    }

    Object.values(templateCache.sections || {}).forEach(function(section) {
        Object.values(section && section.Templates || {}).forEach(function(templateNode) {
            Object.values(templateNode && templateNode.Versions || {}).forEach(function(versionNode) {
                visitStructure(versionNode && versionNode.Structure);
            });
        });
    });
    visitStructure(currentVersionData);
    if (reserved && typeof reserved.forEach === "function")
        reserved.forEach(function(value) { used.add(Number(value)); });
    return used;
}

function generateRepeatRuntimeID(reserved)
{
    const used = collectUsedRepeatRuntimeIDs(reserved);
    let candidate = 0;
    let attempts = 0;
    do {
        nextRepeatRuntimeId++;
        if (nextRepeatRuntimeId > 2147483646) nextRepeatRuntimeId = 100001;
        candidate = -nextRepeatRuntimeId;
        attempts++;
        if (attempts > 2147483646)
            throw new Error("Unable to allocate a unique REPEAT RuntimeRepeatID.");
    } while (used.has(candidate));
    if (reserved && typeof reserved.add === "function") reserved.add(candidate);
    return candidate;
}

// Repair duplicate temporary IDs in recovered drafts before Save/Save All.
// Persisted IDRepeat values are left untouched.
function ensureUniqueRepeatRuntimeIDsInCache()
{
    const visited = new Set();
    const seen = new Set();

    function visitStructure(structure)
    {
        if (!structure || visited.has(structure)) return;
        visited.add(structure);
        (structure.Sections || []).forEach(function(section) {
            (section.Items || []).forEach(function(item) {
                (Array.isArray(item.RepeatFields) ? item.RepeatFields : []).forEach(function(field) {
                    if (Number(field.IDRepeat || 0) > 0) return;
                    const runtimeId = Number(field.RuntimeRepeatID || 0);
                    if (!Number.isInteger(runtimeId) || runtimeId >= 0 || seen.has(runtimeId)) {
                        field.IDRepeat = 0;
                        field.RuntimeRepeatID = generateRepeatRuntimeID(seen);
                    } else {
                        seen.add(runtimeId);
                    }
                });
            });
        });
    }

    Object.values(templateCache.sections || {}).forEach(function(section) {
        Object.values(section && section.Templates || {}).forEach(function(templateNode) {
            Object.values(templateNode && templateNode.Versions || {}).forEach(function(versionNode) {
                visitStructure(versionNode && versionNode.Structure);
            });
        });
    });
    visitStructure(currentVersionData);
}

// REPEAT child-field identities are database IDs. Clones get fresh temporary IDs.
function resetRepeatFieldIdentities(item, reservedRuntimeIDs)
{
    if (!item || !Array.isArray(item.RepeatFields)) return;
    // The clone is not in templateCache yet. Reserve each generated ID locally
    // so sibling fields (and, for Version clones, fields in other Items) cannot
    // receive the same temporary RuntimeRepeatID.
    const reserved = reservedRuntimeIDs || new Set();
    item.RepeatFields.forEach(function(field) {
        field.IDRepeat = 0;
        field.RuntimeRepeatID = generateRepeatRuntimeID(reserved);
    });
}
// ========================================================
// EVENTS
// ========================================================
document.addEventListener(
    'DOMContentLoaded',
    async () =>
    {
        clearTemplateHistory();
        if (!validatePageAccess()) {
            showToast(
                "Invalid page mode.",
                "warning"
            );
            setTimeout(function () {
                window.location.href =
                    "dashboard.aspx";
            }, 1000);
            // throw new Error("Akses ditolak."); 
        }
        const company = getCurrentCompany();

        companyId = company.companyId;
        locationId = company.locationId;        
        // if(!validatePageAccess())
        //     return;

        // =====================================
        // COLLAPSE ICON TOGGLE
        // =====================================
        document.body.addEventListener(
            'show.bs.collapse',
            (e) =>
            {
                const trigger =
                    document.querySelector(
                        `[data-bs-target="#${e.target.id}"]`
                    );
                if (!trigger)
                    return;
                const icon =
                    trigger.querySelector(
                        '.toggle-icon'
                    );
                if (!icon)
                    return;
                icon.classList.remove(
                    'bi-chevron-down'
                );
                icon.classList.add(
                    'bi-chevron-up'
                );
            }
        );
        document.body.addEventListener(
            'hide.bs.collapse',
            (e) =>
            {
                const trigger =
                    document.querySelector(
                        `[data-bs-target="#${e.target.id}"]`
                    );
                if (!trigger)
                    return;
                const icon =
                    trigger.querySelector(
                        '.toggle-icon'
                    );
                if (!icon)
                    return;
                icon.classList.remove(
                    'bi-chevron-up'
                );
                icon.classList.add(
                    'bi-chevron-down'
                );
            }
        );
        // =====================================
        // INIT
        // =====================================
        initMobileDefaultTab();
        bindGlobalEvents();
        //initSortable();
        //renderGroupTable();
        clearCenterPanel();
        clearBuilderPanel()
        clearRightPanel();
        bindTemplatePostbackContinuation();
        await loadTemplateExplorer();
        await restoreTemplateSessionDraft();
        startTemplateCacheSync();
    }
);
document.addEventListener('click', function () {
    hideContextMenu();
});

// Keep the Section accordion state current so automatic page refresh/postback
// can rebuild the explorer without collapsing the user's open Sections.
document.addEventListener("shown.bs.collapse", function(event) {
    if (event.target && event.target.closest("#explorerAccordion"))
        persistExpandedTemplateSections();
});
document.addEventListener("hidden.bs.collapse", function(event) {
    if (event.target && event.target.closest("#explorerAccordion"))
        persistExpandedTemplateSections();
});
window.addEventListener("pagehide", persistExpandedTemplateSections);
window.addEventListener("beforeunload", persistExpandedTemplateSections);

document.addEventListener("input", function (event) {
    const target = event.target;
    if (target && target.closest && target.closest("#sectionsContainer, #panel-properties"))
        scheduleTemplateSessionDraftSave();
}, true);
document.addEventListener("change", function (event) {
    const target = event.target;
    if (target && target.closest && target.closest("#sectionsContainer, #panel-properties"))
        scheduleTemplateSessionDraftSave();
}, true);
function persistTemplateSessionDraftBeforePageLeave() {
    if (templateCache && templateCache.Dirty) {
        // Persist synchronously and leave a recovery marker. Recovery is always
        // user-confirmed, so an intentional navigation cannot silently overwrite
        // newer server data when the editor is opened again.
        persistTemplateSessionDraft();
        markTemplatePostbackContinuation();
    }
}

window.addEventListener("pagehide", persistTemplateSessionDraftBeforePageLeave);
window.addEventListener("beforeunload", persistTemplateSessionDraftBeforePageLeave);
window.addEventListener("pageshow", function (event) {
    // A bfcache restore can resurrect an old DOM. Reload from the server, but
    // retain this tab's checkpoint so the user can explicitly recover it.
    if (event && event.persisted)
        window.location.reload();
});
document.addEventListener("visibilitychange", function () {
    if (document.visibilityState === "hidden")
        persistTemplateSessionDraftBeforePageLeave();
});

async function onTemplateClick(event,idTemplate, sectionId)
{
    // The Bootstrap header invokes this handler for both expand and collapse.
    // Collapsing an already-open Template must not clear selection or reload data.
    if (event && event.currentTarget) {
        const target = event.currentTarget.getAttribute("data-bs-target");
        const collapse = target ? document.querySelector(target) : null;
        if (collapse && collapse.classList.contains("show"))
            return;
    }

    event?.stopPropagation();
    const versionsRequestId = ++templateVersionsLoadRequestId;

    // Invalidate any earlier Version-structure load when another Template opens.
    ++versionStructureLoadRequestId;

    if(!sectionId) {
        console.error("Section ID tidak ditemukan saat klik template", { idTemplate, event });
        return;
    }

    const templateNode = getTemplateCache(sectionId, idTemplate);
    if(!templateNode || !templateNode.Template) {
        console.error("Template tidak ditemukan di cache", { sectionId, idTemplate });
        return;
    }

    const template = templateNode.Template;
    const container = document.querySelector(
        '.template-version-container[data-section-id="' + sectionId +
        '"][data-template-id="' + idTemplate + '"]'
    );

    if(!container) {
        console.error("Version container tidak ditemukan", { sectionId, idTemplate });
        return;
    }

    currentTemplate = template;
    currentVersions = [];
    currentVersion = null;
    currentVersionData = null;
    isReadonlyMode = false;

    const isCurrentSelection = function() {
        return versionsRequestId === templateVersionsLoadRequestId &&
            currentTemplate === template;
    };

    // Draft Template versions exist only in the local editor cache.
    if(Number(template.IDTemplate) === 0) {
        currentVersions = getTemplateVersionNodes(templateNode);
        const versionNode = currentVersions.find(function(node) {
            return node.VersionInfo &&
                String(node.VersionInfo.Status || "").toUpperCase() === "DRAFT";
        }) || currentVersions[0];

        currentVersion = versionNode ? versionNode.VersionInfo : null;
        currentVersionData = versionNode ? versionNode.Structure : null;
        isReadonlyMode = false;
        templateNode.VersionsLoaded = true;

        renderTemplateVersions(currentVersions, container);
        container.dataset.loaded = "1";

        if (event) {
            showTemplateRootProperties(template, currentVersion)
                .catch(function(ex) {
                    if (isCurrentSelection())
                        console.error("Template properties load error:", ex);
                });
        }
        evaluateDirtyState();
        return;
    }

    const cachedVersions = getTemplateVersionNodes(templateNode);
    const hasCachedVersions = cachedVersions.length > 0;
    const versionsAlreadyLoaded = templateNode.VersionsLoaded === true;

    // Fully loaded cache: render immediately, with no server round-trip.
    if (versionsAlreadyLoaded) {
        setCurrentTemplateVersionList(cachedVersions);
        renderTemplateVersions(currentVersions, container);
        container.dataset.loaded = "1";

        if (event) {
            showTemplateRootProperties(template, null)
                .catch(function(ex) {
                    if (isCurrentSelection())
                        console.error("Template properties load error:", ex);
                });
        }
        if (isCurrentSelection())
            evaluateDirtyState();
        return;
    }

    // Partial local cache is still useful for an instant preview, but until the
    // server confirms the complete Version list keep Template properties read-only.
    if (hasCachedVersions) {
        currentVersions = sortTemplateVersionNodes(cachedVersions);
        isReadonlyMode = true;
        renderTemplateVersions(currentVersions, container);
        container.dataset.loaded = "1";
    } else {
        container.innerHTML =
            '<div class="text-muted text-xs fst-italic p-2">Loading versions...</div>';
    }

    try {
        // In-flight requests are shared per Template. Even when selection changes,
        // a successful response is merged and rendered into its own hidden container.
        // idTemplate is the client-side RuntimeTemplateID used by the explorer/cache.
        // GetTemplateVersions queries the database primary key, so always send IDTemplate.
        const persistedTemplateId = Number(template.IDTemplate || 0);
        if (persistedTemplateId <= 0)
            throw new Error("Saved Template ID is missing. Save the Template before loading Versions.");
        const loadedVersions = await ensureTemplateVersionMetadata(templateNode, String(persistedTemplateId));
        const sortedVersions = sortTemplateVersionNodes(loadedVersions);

        if (document.documentElement.contains(container)) {
            renderTemplateVersions(sortedVersions, container);
            container.dataset.loaded = "1";
        }

        if (isCurrentSelection()) {
            setCurrentTemplateVersionList(sortedVersions);
            if (event) {
                showTemplateRootProperties(template, null)
                    .catch(function(ex) {
                        if (isCurrentSelection())
                            console.error("Template properties load error:", ex);
                    });
            }
            evaluateDirtyState();
        }
    }
    catch(ex) {
        console.error("Template Version metadata load error:", {
            sectionId: sectionId,
            templateId: template && template.IDTemplate,
            runtimeTemplateId: idTemplate,
            error: ex
        });

        // Do not replace a usable cached list with an error message.
        if (!hasCachedVersions && document.documentElement.contains(container)) {
            const errorMessage = ex && ex.message
                ? ex.message : String(ex || "Unknown error");
            container.innerHTML =
                '<div class="text-danger text-xs p-2" title="' +
                escapeHtml(errorMessage) + '">' +
                'Failed load versions: ' + escapeHtml(errorMessage) +
                '</div>';
            container.dataset.loaded = "0";
        }

        // Keep Template properties safe/read-only if metadata could not be loaded.
        if (isCurrentSelection() && event) {
            isReadonlyMode = true;
            showTemplateRootProperties(template, null)
                .catch(function(propertiesError) {
                    console.error("Template properties load error:", propertiesError);
                });
        }
    }
}

document.body.addEventListener('click', function (e) {
    const title =
        e.target.closest('.section-title-text');
    if (!title)
        return;
    title.classList.toggle('expanded');
    const textEl =
        e.target.closest(
            '.section-title-text, .item-label-text'
        );
    if (!textEl)
        return;

    textEl.classList.toggle('expanded');
});

// ========================================================
// UTILITIES
// ========================================================
function getPageMethodErrorMessage(ex) {
    if (!ex) return "Unknown error.";

    // ASP.NET PageMethods may expose the server exception through different
    // properties depending on the browser/framework wrapper.
    const candidates = [
        ex.message,
        ex.get_message && ex.get_message(),
        ex.responseJSON && ex.responseJSON.Message,
        ex.responseJSON && ex.responseJSON.message,
        ex.responseText
    ];

    for (let i = 0; i < candidates.length; i++) {
        const value = candidates[i];
        if (value == null) continue;

        const text = String(value).trim();
        if (!text) continue;

        // responseText can be a full JSON response.
        if (text.charAt(0) === "{" || text.charAt(0) === "[") {
            try {
                const parsed = JSON.parse(text);
                const parsedMessage = parsed && (parsed.Message || parsed.message);
                if (parsedMessage) return String(parsedMessage).trim();
            } catch (_) {
                // Keep the original text when it is not JSON.
            }
        }

        return text;
    }

    return String(ex).trim() || "Unknown error.";
}

function isInspecSessionExpiredError(ex) {
    if (!ex) return false;
    const status = Number(
        ex.status ||
        ex.statusCode ||
        (typeof ex.get_statusCode === "function" ? ex.get_statusCode() : 0) ||
        (ex.response && ex.response.status) ||
        0
    );
    if (status === 401) return true;

    const message = getPageMethodErrorMessage(ex);
    return /INSPEC session is not available|Please sign in to INSPEC again|session (has )?expired|session is invalid/i.test(message);
}

function redirectToInspecLogin() {
    if (window.__inspecLoginRedirecting) return;
    window.__inspecLoginRedirecting = true;

    // Any guarded PageMethod can discover an expired session while the user is
    // editing. Preserve the draft in both browser stores before redirecting.
    preserveTemplateDraftForSessionRecovery();

    // template.aspx is under /Secure; default.aspx is at the application root.
    window.location.replace("../default.aspx");
}

// promisifyPageMethod is shared by the application. Guard it once so every
// PageMethod call in Template Builder handles an expired/missing session alike.
(function installInspecSessionGuard() {
    const original = window.promisifyPageMethod;
    if (typeof original !== "function" || original.__inspecSessionGuard) return;

    const guarded = function() {
        let request;
        try {
            request = original.apply(this, arguments);
        } catch (ex) {
            if (isInspecSessionExpiredError(ex)) {
                redirectToInspecLogin();
                return new Promise(function() {});
            }
            throw ex;
        }

        return Promise.resolve(request).catch(function(ex) {
            if (isInspecSessionExpiredError(ex)) {
                redirectToInspecLogin();
                // Keep downstream page-level catch blocks from showing misleading
                // "Failed load..." alerts while the browser navigates to login.
                return new Promise(function() {});
            }
            throw ex;
        });
    };
    guarded.__inspecSessionGuard = true;
    window.promisifyPageMethod = guarded;
})();

function createValidationResult() {
    return {
        success: true,
        errors: [],
        firstError: null
    };
}

function addValidationError(
    result,
    type,
    runtimeSectionID,
    runtimeItemID,
    runtimeGroupID,
    field,
    message
) 
{
    const err = {
        type,
        runtimeSectionID,
        runtimeItemID,
        runtimeGroupID,
        field,
        message
    };

    result.errors.push(err);

    if (!result.firstError)
        result.firstError = err;

    result.success = false;
}
function getSectionCache(sectionId)
{
    if (!templateCache.sections[sectionId])
    {
        templateCache.sections[sectionId] =
        {
            Templates:{}, isLoaded:false, Dirty:false
        };
    }
    return templateCache.sections[sectionId];
}
function getTemplateVersionNodes(templateNode)
{
    if (!templateNode)
        return [];

    if (!templateNode.Versions ||
        typeof templateNode.Versions !== "object" ||
        Array.isArray(templateNode.Versions)) {
        templateNode.Versions = {};
    }

    const versions = templateNode.Versions;
    const invalidKeys = [];

    Object.keys(versions).forEach(function(key) {
        const node = versions[key];

        // A stale/partially restored browser draft can contain null or
        // incomplete Version entries. Remove those entries instead of letting
        // one bad cache row break every subsequent Template selection.
        if (!node || typeof node !== "object" || Array.isArray(node)) {
            delete versions[key];
            invalidKeys.push(key);
            return;
        }

        let info = node.VersionInfo;
        if (!info || typeof info !== "object" || Array.isArray(info))
            info = node.Info;
        if ((!info || typeof info !== "object" || Array.isArray(info)) &&
            node.Structure && node.Structure.VersionInfo) {
            info = node.Structure.VersionInfo;
        }

        if (!info || typeof info !== "object" || Array.isArray(info)) {
            delete versions[key];
            invalidKeys.push(key);
            return;
        }

        node.VersionInfo = info;

        // Older local cache entries may not carry RuntimeVersionID on the
        // nested metadata, while their cache key still contains the ID.
        if (node.VersionInfo.RuntimeVersionID == null ||
            node.VersionInfo.RuntimeVersionID === "") {
            const keyId = Number(key);
            if (Number.isFinite(keyId) && keyId > 0)
                node.VersionInfo.RuntimeVersionID = keyId;
        }

        if (node.Structure && typeof node.Structure === "object" &&
            !node.Structure.VersionInfo) {
            node.Structure.VersionInfo = node.VersionInfo;
        }
    });

    if (invalidKeys.length) {
        console.warn("[Template Builder] Invalid Version cache entries removed.", {
            templateId: templateNode.Template && templateNode.Template.RuntimeTemplateID,
            keys: invalidKeys
        });
    }

    return Object.keys(versions).map(function(key) {
        return versions[key];
    }).filter(function(node) {
        return !!(node && node.VersionInfo && typeof node.VersionInfo === "object");
    });
}

function getTemplateCache(sectionId,idTemplate)
{
    const sec =
        getSectionCache(
            sectionId
        );
    const templateNode = sec.Templates[idTemplate];
    if (templateNode)
        getTemplateVersionNodes(templateNode);
    return templateNode;
}
function templateHasDraftVersion(template)
{
    if (!template)
        return false;

    const node = template.SectionID != null && template.RuntimeTemplateID != null
        ? getTemplateCache(template.SectionID, template.RuntimeTemplateID)
        : null;
    const versions = node ? getTemplateVersionNodes(node) : (currentVersions || []);

    return versions.some(function(versionNode) {
        const status = versionNode && versionNode.VersionInfo
            ? String(versionNode.VersionInfo.Status || "").trim().toUpperCase()
            : "";
        return status === "DRAFT";
    });
}
function refreshTemplateExplorerName(template)
{
    if (!template)
        return;

    const node = document.getElementById(
        "templateNode_" + template.SectionID + "_" + template.RuntimeTemplateID
    );
    if (!node)
        return;

    // Update only the visible label. Do not re-render the Template accordion or
    // call onTemplateClick(), because that reloads the Properties panel and can
    // overwrite the text currently being edited.
    node.innerHTML = highlightKeyword(template.TemplateName || "") +
        '<span class="dirty-placeholder"></span>';
}

function mergeTemplateVersionMetadata(templateNode, data)
{
    if (!templateNode || !Array.isArray(data))
        throw new Error("GetTemplateVersions returned an invalid response.");

    getTemplateVersionNodes(templateNode);
    const versions = templateNode.Versions;

    data.forEach(function(info) {
        if (!info || typeof info !== "object" || info.IDVersion == null)
            return;

        let node = Object.values(versions).find(function(existing) {
            return !!(existing && existing.VersionInfo &&
                Number(existing.VersionInfo.IDVersion) === Number(info.IDVersion));
        });

        if (!node) {
            const runtimeId = info.RuntimeVersionID || info.IDVersion;
            const versionInfo = Object.assign({}, info, {
                RuntimeVersionID: runtimeId
            });
            versions[runtimeId] = {
                VersionInfo: versionInfo,
                Structure: null
            };
            return;
        }

        const existingInfo = node.VersionInfo || {};
        const runtimeId = existingInfo.RuntimeVersionID ||
            info.RuntimeVersionID || info.IDVersion;
        const structureInfo = node.Structure && node.Structure.VersionInfo;
        const hasLocalChanges = !!(existingInfo.Dirty ||
            (structureInfo && structureInfo.Dirty));

        // Do not overwrite an unsaved Version edit with server metadata.
        if (!hasLocalChanges) {
            node.VersionInfo = Object.assign({}, existingInfo, info, {
                RuntimeVersionID: runtimeId
            });
        } else if (node.VersionInfo.RuntimeVersionID == null) {
            node.VersionInfo.RuntimeVersionID = runtimeId;
        }

        // Keep the Version list and structure pointing to the same metadata object.
        if (node.Structure && typeof node.Structure === "object" && structureInfo)
            node.Structure.VersionInfo = node.VersionInfo;
    });

    templateNode.VersionsLoaded = true;
    return getTemplateVersionNodes(templateNode);
}

function ensureTemplateVersionMetadata(templateNode, idTemplate)
{
    if (!templateNode)
        return Promise.reject(new Error("Template cache tidak ditemukan."));

    if (templateNode.VersionsLoaded === true)
        return Promise.resolve(getTemplateVersionNodes(templateNode));

    let pending = templateVersionsLoadPromises.get(templateNode);
    if (!pending) {
        pending = (async function() {
            const result = await promisifyPageMethod(
                PageMethods.GetTemplateVersions,
                idTemplate
            );
            const data = typeof result === "string"
                ? JSON.parse(result || "[]")
                : (result || []);
            if (!Array.isArray(data))
                throw new Error("GetTemplateVersions returned an invalid response.");

            return mergeTemplateVersionMetadata(templateNode, data);
        })();

        templateVersionsLoadPromises.set(templateNode, pending);
    }

    return pending.finally(function() {
        if (templateVersionsLoadPromises.get(templateNode) === pending)
            templateVersionsLoadPromises.delete(templateNode);
    });
}

function sortTemplateVersionNodes(nodes)
{
    return (Array.isArray(nodes) ? nodes.slice() : []).sort(function(a, b) {
        return Number(a && a.VersionInfo && a.VersionInfo.IDVersion || 0) -
            Number(b && b.VersionInfo && b.VersionInfo.IDVersion || 0);
    });
}

function setCurrentTemplateVersionList(nodes)
{
    currentVersions = sortTemplateVersionNodes(nodes);
    isReadonlyMode = !(
        currentVersions.length === 1 &&
        currentVersions[0].VersionInfo &&
        String(currentVersions[0].VersionInfo.Status || "") === "Draft"
    );
    return currentVersions;
}
function getVersionCache(sectionId,idTemplate,idVersion)
{
    const tpl =
        getTemplateCache(
            sectionId,
            idTemplate
        );
    if(!tpl)
        return null;
    return tpl.Versions[idVersion];
}
function createNewSection()
{
    const nextSeq =
        currentVersionData
        ? currentVersionData.Sections.length+1
        : 1;

    return {
        IDSection:0,
        RuntimeSectionID: generateRuntimeID(),
        SeqNoSection:
            nextSeq,
        SectionName:
            "New Section",
        SubSections:[],
        Items:[]
    };
}
function createNewItem()
{
    const nextSeq =
        currentSection
        ? currentSection.Items.length+1
        : 1;

    return {
        IDItem:0,
        RuntimeItemID: generateRuntimeID(),
        SeqNoItem:
            nextSeq,
        ItemName:
            "New Item",
        ItemType:
            "INPUT",
        Unit:"",
        // ===== NEW =====
        ModelCode:"",
        UseTolerance: false,
        MinTolerance:"",
        MaxTolerance:"",
        // ===============        
        DisplayOrder:0,
        IDSubSection:0,
        RuntimeSubSectionID:0,
        IsRemark1Required:false,
        IsRemark2Required:false,
        IsRemark1Mandatory:false,
        IsRemark2Mandatory:false,
        IsUseDefaultRemark1:false,
        IsUseDefaultRemark2:false,
        Remark1Text:"",
        Remark2Text:"",
        IsValueRequired:false,
        ShowUnitInRange:false,
        UseDefaultOption:false,
        OptionList:"",
        RemarkRequiredOptions:[],
        MinValue:0,
        MaxValue:0,
        Groups:[],
        Repeat:{RepeatMode:'FIELDS',ColumnCount:3,ObjectLabel:'Object',CountMode:'FLEX',FixedCount:null,MinCount:1,MaxCount:null,IsCalculateVarMtd:false,VarianceFactor:1,VarianceFactorLabel:''},
        RepeatFields:[]
    };
}
function createNewVersion()
{
    return {
        IDVersion:0,
        Version:"NEW",
        Status:"Draft",
        EffectiveDate:"",
        Remark:"NEW VERSION",
        SummarySampleText:"",
        IsSummaryRequired:true,
        IsFollowUpRequired:true,
        IsRemark1Required:false,
        Remark1Text:"",
        IsRemark2Required:false,
        Remark2Text:"",
        StatusOption:[],
        RemarkRequiredOptions:[],
        GroupEquipment:"",
        PhotoRequirement:"BOTH"
    };
}
function createNewTemplate(sectionId)
{
    return {
        IDTemplate:0,
        SectionID:sectionId,
        TemplateNo:"",
        TemplateName:"NEW TEMPLATE",
        Description:"",
        GroupEquipment:"",
        TemplateType:"W",
        InspectionTypeCode:"",
        InspectionTypeDetailCode:"",
        CompanyScope:"S",
        // Ensure Save All persists the default Company/Location as the initial Selected Company scope.
        MetadataDirty:true
    };
}
function createNewGroup()
{
    return {
        IDGroup: 0,
        RuntimeGroupID: generateRuntimeID(),
        GroupName: "New Group",
        FieldList: ["","",""],
        Unit: ""
    };
}
function getTemplateVersions(sectionId,idTemplate)
{
    const tpl=
        getTemplateCache(
            sectionId,
            idTemplate
        );

    return tpl.Versions;
}
function clearTemplateDirty(templateNode)
{
    if(!templateNode)
        return;

    templateNode.Template.Dirty = false;

    Object.values(templateNode.Versions)
    .forEach(ver =>
    {
        ver.VersionInfo.Dirty = false;
        if (ver.Structure && ver.Structure.VersionInfo)
            ver.Structure.VersionInfo.Dirty = false;
    });

    evaluateDirtyState();
}
function clearBuilderPanel()
{
    const panel = document.getElementById('sectionsContainer');
    if (!panel)
        return;
        
    panel.innerHTML = `
        <div class="empty-state">
            <i class="bi bi-diagram-3 fs-1 text-muted"></i>
            <div class="mt-2 fw-semibold text-muted">
                No Template Version Selected
            </div>
            <div class="text-xs text-muted">
                Select template version from explorer
            </div>
        </div>
    `;
    const addSectionBtn =
        document.getElementById(
            'addSectionBtn'
        );

    if (addSectionBtn)
    {
        addSectionBtn.style.display = 'none';
    }
}
function clearPropertiesPanel()
{
    const panel = document.querySelector('#panel-properties .panel-content');
   panel.innerHTML = `
        <div class="empty-state">
            <i class="bi bi-sliders fs-1 text-muted"></i>
            <div class="mt-2 fw-semibold text-muted">
                No Element Selected
            </div>
            <div class="text-xs text-muted">
                Select section or item
            </div>
        </div>
    `;
}
function updateNumbers() {
    const sections = document.querySelectorAll('.section-box');
    sections.forEach((section, sIndex) => {
        const secNo = sIndex + 1;
        const secLabel = section.querySelector('.section-number');
        if (secLabel)
            secLabel.textContent = `${secNo}.`;
        const items = section.querySelectorAll('.item-row');
        items.forEach((item, iIndex) => {
            const itemNo = item.querySelector('.item-number');
            if (itemNo)
                itemNo.textContent = `${secNo}.${iIndex + 1}`;
        });
    });
}
function updateItemCounts()
{
    const sectionDataById = new Map(
        ((currentVersionData && Array.isArray(currentVersionData.Sections)) ? currentVersionData.Sections : [])
            .map(section => [String(section.RuntimeSectionID), section])
    );

    document.querySelectorAll(".section-box").forEach(sectionEl => {
        const section = sectionDataById.get(String(sectionEl.dataset.id));
        if (!section) return;

        const items = Array.isArray(section.Items) ? section.Items : [];
        const models = new Set();
        let hasGeneral = false;

        items.forEach(item => {
            const model = String(item.ModelCode || "").trim();
            if (!model) hasGeneral = true;
            else models.add(model);
        });

        const sortedModels = Array.from(models).sort();
        let summary = hasGeneral ? "General" : "";
        if (sortedModels.length) {
            summary += (summary ? " +" : "") + sortedModels.length +
                (summary ? "" : " Models");
        }

        const badge = sectionEl.querySelector(".item-count");
        if (!badge) return;

        badge.innerHTML =
            items.length + " items" +
            (summary
                ? '<br><span class="text-xs opacity-75">' + escapeHtml(summary) + '</span>'
                : "");
    });
}
function resetDirty() {
    isDirty = false;
}
function escapeHtml(text) {
    if (!text)
        return '';
    return String(text)
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#39;');
}
function switchTab(tabName)
{
    // Desktop tidak menggunakan mobile tabs
    if (window.innerWidth >= 992)
        return;

    const panels =
    {
        explorer: document.getElementById('panel-explorer'),
        builder: document.getElementById('panel-builder'),
        properties: document.getElementById('panel-properties')
    };

    const tabs =
        document.querySelectorAll('.mobile-nav-tab');

    // ================================
    // RESET PANEL
    // ================================

    Object.values(panels)
        .forEach(panel =>
        {
            if (!panel)
                return;

            panel.classList.remove('active-panel');
        });

    // ================================
    // RESET TAB
    // ================================

    tabs.forEach(tab =>
    {
        tab.classList.remove('active');
    });

    // ================================
    // ACTIVATE PANEL
    // ================================

    const panel =
        panels[tabName];

    if (panel)
    {
        panel.classList.add('active-panel');
    }

    // ================================
    // ACTIVATE TAB
    // ================================

    tabs.forEach(tab =>
    {
        const onclick =
            tab.getAttribute('onclick') || '';

        if (
            onclick.indexOf(
                "switchTab('" + tabName + "')"
            ) >= 0
        )
        {
            tab.classList.add('active');
        }
    });
}
function switchMobileTab(tabName)
{
    if (window.innerWidth < 992)
    {
        switchTab(tabName);
    }
}
function clearCenterPanel()
{
    const container =
        document.getElementById(
            'sectionsContainer'
        );

    if (!container)
        return;

    container.innerHTML =
    `
        <div class="empty-state">
            <i class="bi bi-layout-text-window-reverse"></i>

            <div>
                Select template version
            </div>
        </div>
    `;
}
function clearRightPanel()
{
    const panel =
        document.querySelector(
            '#panel-properties .panel-content'
        );

    if (!panel)
        return;

    panel.innerHTML =
    `
        <div class="empty-state">
            <i class="bi bi-sliders"></i>

            <div>
                No properties selected
            </div>
        </div>
    `;
}
function initTooltips(root = document) {
    const builderContainer = document.getElementById("sectionsContainer");

    // The builder can contain hundreds of item labels. A single delegated
    // Bootstrap Tooltip instance handles current and future descendants,
    // instead of creating one Tooltip object for every rendered row.
    if (builderContainer && (root === document || root === builderContainer)) {
        if (builderContainer.dataset.tooltipDelegationBound !== "1") {
            new bootstrap.Tooltip(builderContainer, {
                selector: '[data-bs-toggle="tooltip"]'
            });
            builderContainer.dataset.tooltipDelegationBound = "1";
        }

        // Preserve normal tooltips elsewhere on the page.
        if (root === document) {
            Array.from(root.querySelectorAll('[data-bs-toggle="tooltip"]'))
                .filter(el => !builderContainer.contains(el))
                .forEach(el => {
                    if (!bootstrap.Tooltip.getInstance(el))
                        new bootstrap.Tooltip(el);
                });
        }
        return;
    }

    const tooltipTriggerList = Array.from(
        root.querySelectorAll('[data-bs-toggle="tooltip"]')
    );
    tooltipTriggerList.forEach(el => {
        if (!bootstrap.Tooltip.getInstance(el))
            new bootstrap.Tooltip(el);
    });
}
function findItemById(id)
{
    if(
        !currentVersionData
    )
        return null;

    for(
        const sec
        of
        currentVersionData.Sections
    )
    {
        const item =
            sec.Items.find(
                x =>
                (
                    x.RuntimeItemID==id
                )
            );

        if(item)
            return item;
    }

    return null;
}
function findSectionById(id)
{
    if(
        !currentVersionData
        ||
        !currentVersionData.Sections
    )
        return null;

    return currentVersionData
    .Sections
    .find(
        x =>
        (
            x.RuntimeSectionID==id
        )
    // .find(
    //     x =>
    //     (
    //         x.IDSection>0
    //         &&
    //         x.IDSection==id
    //     )
    //     ||
    //     (
    //         x.IDSection==0
    //         &&
    //         x.SeqNoSection==id
    //     )
    ) || null;
}
function findParentSectionOfItem(runtimeItemID)
{
    for(const sec of currentVersionData.Sections)
    {
        if(
            sec.Items.some(
                x =>
                x.RuntimeItemID ==
                runtimeItemID
            )
        )
        {
            return sec;
        }
    }

    return null;
}
async function refreshCurrentTemplateExplorer(
    runtimeTemplateID,
    runtimeVersionID
)
{
    if (!currentTemplate)
        return;

    const sectionId = currentTemplate.SectionID;

    const container =
        document.querySelector(
            `.template-list-container[data-section-id="${sectionId}"]`
        );

    if (!container) {
        console.error(
            "Explorer section tidak ditemukan",
            { sectionId }
        );
        return;
    }

    // const sectionId = currentTemplate.SectionID;
    const sec =
        getSectionCache(
            sectionId
        );

    const templates =
        Object.values(
            sec.Templates
        );

    renderTemplates(
        templates,
        container,
        sectionId
    );

    if(runtimeTemplateID)
    {
        await onTemplateClick(
            null,
            runtimeTemplateID,
            sectionId
        );

        if(runtimeVersionID)
        {
            const el =
                document.querySelector(
                    `.template-version-item[data-version-id="${runtimeVersionID}"]`
                );

            if(el)
            {
                await loadVersionStructure(
                    runtimeTemplateID,
                    runtimeVersionID,
                    el
                );
            }
        }
    }
}
const TEMPLATE_EXPLORER_EXPANDED_KEY = "INSPEC_TEMPLATE_EXPLORER_EXPANDED_SECTIONS";

function getExpandedTemplateSectionIds()
{
    return Array.from(document.querySelectorAll(
        '#explorerAccordion .category-header[data-section-id]'
    ))
    .filter(function(button) {
        const target = button.getAttribute("data-bs-target");
        const collapse = target ? document.querySelector(target) : null;
        return !!(collapse && collapse.classList.contains("show"));
    })
    .map(function(button) {
        return String(button.getAttribute("data-section-id") || "");
    })
    .filter(Boolean);
}

function persistExpandedTemplateSections()
{
    try {
        sessionStorage.setItem(
            TEMPLATE_EXPLORER_EXPANDED_KEY,
            JSON.stringify(getExpandedTemplateSectionIds())
        );
    } catch (ex) {
        console.warn("[Template Explorer] Could not persist expanded Sections:", ex);
    }
}

async function restoreExpandedTemplateSections()
{
    let expandedIds = [];
    try {
        expandedIds = JSON.parse(
            sessionStorage.getItem(TEMPLATE_EXPLORER_EXPANDED_KEY) || "[]"
        );
    } catch (_) {
        expandedIds = [];
    }
    if (!Array.isArray(expandedIds) || !expandedIds.length)
        return;

    for (const sectionId of expandedIds) {
        const button = document.querySelector(
            '#explorerAccordion .category-header[data-section-id="' +
            String(sectionId).replace(/\\/g, "\\\\").replace(/"/g, '\\"') +
            '"]'
        );
        if (!button) continue;

        const target = button.getAttribute("data-bs-target");
        const collapse = target ? document.querySelector(target) : null;
        if (!collapse) continue;

        // Load the section using the existing cache-first path before showing it.
        await loadTemplatesBySection(sectionId, button);
        if (window.bootstrap && bootstrap.Collapse) {
            bootstrap.Collapse.getOrCreateInstance(
                collapse,
                { toggle: false }
            ).show();
        }
    }
}

async function loadTemplateExplorer()
{
    try
    {
        clearCenterPanel();

        clearRightPanel();

        //showExplorerLoading();
        var loginData = getLoginData();
        const res = await promisifyPageMethod(
            PageMethods.GetTemplateExplorerRoot, loginData.userid, companyId, locationId, loginData.employeeid
        );  

        explorerRoot = res || [];

        renderTemplateExplorerRoot(JSON.parse(explorerRoot));
        await restoreExpandedTemplateSections();
    }
    catch (ex)
    {
        console.error(ex);

        alert(
            ex.message || ex
        );
    }
}
async function reloadExplorer() {

    try {

        let expandedSections = [];

        document
            .querySelectorAll('.section-root.show')
            .forEach(el => {
                expandedSections.push(el.dataset.sectionid);
            });

        await loadTemplateExplorer();

        // restore expand state
        expandedSections.forEach(sectionId => {

            const el =
                document.querySelector(
                    `.section-root[data-sectionid="${sectionId}"]`
                );

            if (el) {

                const bsCollapse =
                    bootstrap.Collapse.getOrCreateInstance(el, {
                        toggle: false
                    });

                bsCollapse.show();
            }
        });
    }
    catch (ex) {

        console.error(ex);

        alert(ex.message);
    }
}
function renderTemplateExplorerRoot(data)
{
    const container = document.getElementById('explorerAccordion');

    container.innerHTML = '';

    data.forEach((root, index) => {

        container.insertAdjacentHTML('beforeend', `
        
            <div class="accordion-item">

                <h2 class="accordion-header">
                    <div class="d-flex align-items-center">
                    <button
                        class="category-header w-100 accordion-button collapsed"
                        type="button" id="rootHeader_${root.SectionID}"
                        data-section-id="${root.SectionID}"
                        data-bs-toggle="collapse"
                        data-bs-target="#root_${index}"
                        onclick="loadTemplatesBySection('${root.SectionID}', this)">

                        <span>
                            ${root.SectionID}
                        </span>
                        <span class="dirty-placeholder"></span>
                        <span class="badge bg-secondary text-xs ms-auto me-2">
                            ${root.TotalTemplate}
                        </span>
                    </button>
                    <button type="button" data-section-id="${root.SectionID}"
                        class="btn btn-sm border-0 section-menu-btn"
                        onclick="showTemplateRootMenu(event,'${root.SectionID}',this)">
                        <i class="bi bi-three-dots-vertical"></i>
                    </button>
                    </div>
                </h2>

                <div id="root_${index}"
                     class="accordion-collapse collapse">

                    <div class="accordion-body">

                        <div class="accordion template-list-container">

                            <div class="text-muted text-xs">
                                Loading...
                            </div>

                        </div>

                    </div>

                </div>

            </div>

        `);

    });

    // A whole Template (not an individual Version) can be copied to another Section.
    container.querySelectorAll(".accordion-item").forEach(function(sectionItem) {
        const header = sectionItem.querySelector(".category-header");
        if (!header) return;
        const targetSectionId = String(header.id || "").replace("rootHeader_", "");
        if (!targetSectionId) return;

        sectionItem.addEventListener("dragover", function(event) {
            const types = event.dataTransfer ? Array.from(event.dataTransfer.types || []) : [];
            if (!types.includes("application/x-pip-template")) return;
            event.preventDefault();
            event.dataTransfer.dropEffect = "copy";
            sectionItem.classList.add("border", "border-primary");
        });
        sectionItem.addEventListener("dragleave", function(event) {
            if (!sectionItem.contains(event.relatedTarget))
                sectionItem.classList.remove("border", "border-primary");
        });
        sectionItem.addEventListener("drop", async function(event) {
            sectionItem.classList.remove("border", "border-primary");
            const raw = event.dataTransfer &&
                event.dataTransfer.getData("application/x-pip-template");
            if (!raw) return;
            event.preventDefault();
            event.stopPropagation();
            let source;
            try { source = JSON.parse(raw); } catch (_) { return; }
            if (!source || !source.sectionId || !source.templateRuntimeId) return;
            if (String(source.sectionId) === targetSectionId) {
                showToast("Pilih Section tujuan yang berbeda.", "warning");
                return;
            }
            await cloneTemplateToSection(
                source.sectionId,
                source.templateRuntimeId,
                targetSectionId
            );
        });
    });
}
function showTemplateRootMenu(event, sectionId, btn)
{
    event?.stopPropagation();
    removeExistingContextMenu();

    const menu = document.createElement('div');
    menu.className = 'custom-context-menu';

    menu.innerHTML = `
        <div class="context-item">
            <i class="bi bi-plus-circle"></i>
            New Template
        </div>
    `;

    // Cari accordion section yang benar.
    const sectionItem =
        btn?.closest('.accordion-item');

    const categoryButton =
        sectionItem?.querySelector('.category-header');

    menu.querySelector('.context-item')
        .addEventListener('click', async function(e) {
            e.stopPropagation();

            removeExistingContextMenu();

            if(!categoryButton) {
                console.error(
                    'Category button tidak ditemukan',
                    { sectionId, btn }
                );
                return;
            }

            console.log(
                'Creating template in section:',
                sectionId
            );

            await addNewTemplate(sectionId, categoryButton);
        });

    document.body.appendChild(menu);

    positionContextMenu(menu, event);

    setTimeout(() => {
        document.addEventListener(
            'click',
            removeExistingContextMenu,
            { once: true }
        );
    });
}
async function loadTemplatesBySection(sectionId, btn, forceServer)
{
    let collapseEl = null;

    // Prioritas: ambil container section dari target tombol.
    const sectionTarget = btn?.dataset?.bsTarget;

    if(sectionTarget) {
        const sectionCollapse =
            document.querySelector(sectionTarget);

        collapseEl =
            sectionCollapse?.querySelector(
                '.template-list-container'
            ) || null;
    }

    // Fallback untuk pemanggilan tanpa bsTarget.
    if(!collapseEl) {
        collapseEl = document.querySelector(
            `.template-list-container[data-section-id="${sectionId}"]`
        );
    }

    if(!collapseEl) {
        console.error(
            "Container section tidak ditemukan",
            { sectionId, btn }
        );
        return;
    }

    // Simpan identitas section pada container yang benar.
    collapseEl.dataset.sectionId = sectionId;

    if (collapseEl.dataset.loaded === "1" && !forceServer)
    {
        currentTemplates =
            Object.values(
                getSectionCache(sectionId).Templates
            );

        renderTemplates(
            currentTemplates,
            collapseEl,
            sectionId
        );

        return;
    }    
    //-----------------------------------
    // CACHE
    //-----------------------------------
    const sectionCache =
        getSectionCache(sectionId);
    //-----------------------------------
    // LOADING
    //-----------------------------------
    collapseEl.innerHTML =
    `
        <div class="text-muted text-xs p-2">
            Loading templates...
        </div>
    `;
    
    try
    {
        const loginData = getLoginData();

        const result =
            await promisifyPageMethod(
                PageMethods.GetTemplatesBySection,
                sectionId,
                companyId,
                locationId,
                loginData.employeeid,
                loginData.userid
            );
        const templates =
            JSON.parse(result || "[]");
        //-----------------------------------
        // SAVE DB TO CACHE
        //-----------------------------------
        templates.forEach(tpl =>
        {
            // A newly created template keeps its runtime ID for the current editor session,
            // while the server returns its database ID as RuntimeTemplateID. Match by the
            // persisted ID as well, otherwise a stale local "Inactive" entry survives beside
            // the refreshed server entry until the page is reloaded.
            let existingKey = String(tpl.RuntimeTemplateID);
            let existingNode = sectionCache.Templates[existingKey];
            if (!existingNode && Number(tpl.IDTemplate) > 0) {
                const match = Object.entries(sectionCache.Templates).find(([, node]) =>
                    Number(node && node.Template && node.Template.IDTemplate) === Number(tpl.IDTemplate)
                );
                if (match) {
                    existingKey = match[0];
                    existingNode = match[1];
                }
            }

            if (existingNode) {
                const stableRuntimeID = existingNode.Template.RuntimeTemplateID;
                const previousRevision = String(existingNode.Template.Revision || "");
                const incomingRevision = String(tpl.Revision || "");
                const persistedRevisionChanged =
                    Number(existingNode.Template.IDTemplate || 0) > 0 &&
                    previousRevision !== "" &&
                    incomingRevision !== "" &&
                    previousRevision !== incomingRevision;

                // A persisted Template revision change invalidates all cached Versions
                // and their structures. Keep the Template node itself so navigation
                // remains instant after the metadata refresh.
                if (persistedRevisionChanged && !existingNode.Dirty) {
                    existingNode.Versions = {};
                    existingNode.VersionsLoaded = false;
                }

                existingNode.Template = Object.assign({}, tpl, { RuntimeTemplateID: stableRuntimeID });
                existingNode.Dirty = false;
                // Remove duplicate cache entries for this same database template.
                Object.entries(sectionCache.Templates).forEach(([key, node]) => {
                    if (key !== existingKey &&
                        Number(node && node.Template && node.Template.IDTemplate) === Number(tpl.IDTemplate) &&
                        Number(tpl.IDTemplate) > 0) {
                        delete sectionCache.Templates[key];
                    }
                });
            } else {
                if (tpl.GroupEquipment == null)
                    tpl.GroupEquipment = "";
                sectionCache.Templates[tpl.RuntimeTemplateID] = {
                    Template: tpl,
                    Versions: {},
                    Dirty: false
                };
            }
        });
        // Remove persisted Template nodes that are no longer returned by the server.
        // Keep local drafts (IDTemplate=0) and dirty nodes so a background refresh
        // can never silently discard unsaved work.
        const returnedTemplateIds = new Set(
            templates
                .map(function(tpl) { return Number(tpl && tpl.IDTemplate || 0); })
                .filter(function(id) { return id > 0; })
        );
        Object.entries(sectionCache.Templates).forEach(function(entry) {
            const key = entry[0];
            const node = entry[1];
            const persistedId = Number(node && node.Template && node.Template.IDTemplate || 0);
            if (persistedId > 0 &&
                !returnedTemplateIds.has(persistedId) &&
                !(node && node.Dirty)) {
                delete sectionCache.Templates[key];
            }
        });

        //-----------------------------------
        // MERGE CACHE
        //-----------------------------------
        currentTemplates =
            Object.values(
                sectionCache.Templates
            );
        collapseEl.dataset.sectionId =
            sectionId;            
        currentTemplates.sort((a, b) =>
        {
            const aDraft =
                a.Template.IDTemplate == 0;

            const bDraft =
                b.Template.IDTemplate == 0;

            if (aDraft && !bDraft)
                return 1;

            if (!aDraft && bDraft)
                return -1;

            return a.Template.IDTemplate -
                   b.Template.IDTemplate;
        });

        //-----------------------------------
        // RENDER
        //-----------------------------------
        renderTemplates(
            currentTemplates,
            collapseEl,
            sectionId
        );
        sectionCache.ServerRevisionSignature =
            buildTemplateRevisionSignature(currentTemplates);
        // currentTemplate = null;
        // currentVersions = [];
        // currentVersion = null;
        collapseEl.dataset.loaded = "1";
    }
    catch(ex)
    {
        console.error(ex);
        collapseEl.innerHTML =
        `
            <div class="text-danger text-xs p-2">
                Failed load template
            </div>
        `;
    }
}
function buildTemplateRevisionSignature(templateNodes)
{
    return (Array.isArray(templateNodes) ? templateNodes : [])
        .map(function(node) {
            const tpl = node && node.Template;
            return String(tpl && tpl.IDTemplate || 0) + "=" +
                String(tpl && tpl.Revision || "");
        })
        .sort()
        .join("|");
}

function isTemplateSectionDirty(sectionId)
{
    const section = getSectionCache(sectionId);
    if (!section) return false;
    if (section.Dirty) return true;

    return Object.values(section.Templates || {}).some(function(node) {
        const tpl = node && node.Template;
        if (node && node.Dirty) return true;
        if (tpl && (tpl.Dirty || tpl.MetadataDirty)) return true;

        return Object.values(node && node.Versions || {}).some(function(ver) {
            return !!(
                ver &&
                (
                    (ver.VersionInfo && ver.VersionInfo.Dirty) ||
                    (ver.Structure && ver.Structure.VersionInfo && ver.Structure.VersionInfo.Dirty) ||
                    (ver.Structure && ver.Structure.Dirty)
                )
            );
        });
    });
}

function markTemplateExternalConflict(sectionId)
{
    const section = getSectionCache(sectionId);
    if (!section) return;

    section.ExternalRevisionChanged = true;

    const btn = document.querySelector(
        '#rootHeader_' + String(sectionId).replace(/[^A-Za-z0-9_-]/g, '_')
    );
    if (btn) {
        btn.classList.add('template-external-conflict');
        btn.title = 'Template changed by another user. Save is blocked until you reload the latest data.';
    }

    if (!templateExternalConflictSections.has(String(sectionId))) {
        templateExternalConflictSections.add(String(sectionId));
        showToast(
            'Section ' + sectionId +
            ' changed by another user. Your unsaved changes are preserved; reload the latest Template before saving.',
            'warning'
        );
    }
}

async function refreshTemplateSectionFromServer(sectionId)
{
    const section = getSectionCache(sectionId);
    if (!section) return false;

    const container = document.querySelector(
        '.template-list-container[data-section-id="' +
        String(sectionId).replace(/"/g, '\\"') + '"]'
    );
    if (!container) return false;

    const selectedTemplateId =
        currentTemplate &&
        String(currentTemplate.SectionID) === String(sectionId)
            ? currentTemplate.RuntimeTemplateID
            : null;
    const selectedVersionId =
        currentVersion &&
        currentTemplate &&
        String(currentTemplate.SectionID) === String(sectionId)
            ? currentVersion.RuntimeVersionID
            : null;

    container.dataset.loaded = "0";
    await loadTemplatesBySection(sectionId, null, true);

    section.ExternalRevisionChanged = false;
    templateExternalConflictSections.delete(String(sectionId));

    const selectedNode =
        selectedTemplateId != null
            ? getTemplateCache(sectionId, selectedTemplateId)
            : null;

    if (!selectedNode) {
        if (currentTemplate &&
            String(currentTemplate.SectionID) === String(sectionId)) {
            currentTemplate = null;
            currentVersion = null;
            currentVersionData = null;
            clearCenterPanel();
            clearBuilderPanel();
            clearRightPanel();
        }
        return true;
    }

    // Re-enter the selected Template through the normal cache/server path.
    // Its Version cache was invalidated when its persisted Revision changed.
    if (selectedTemplateId != null) {
        await onTemplateClick(
            null,
            selectedTemplateId,
            sectionId
        );

        if (selectedVersionId != null) {
            const versionEl = document.querySelector(
                '.template-version-item[data-version-id="' +
                String(selectedVersionId).replace(/"/g, '\\"') + '"]'
            );
            if (versionEl) {
                await loadVersionStructure(
                    selectedTemplateId,
                    selectedVersionId,
                    versionEl
                );
            } else {
                // The selected Version may have been deleted/archived by another
                // user. Never keep rendering the stale structure.
                currentVersion = null;
                currentVersionData = null;
                clearBuilderPanel();
                clearRightPanel();
            }
        }
    }

    return true;
}

async function syncTemplateCacheOnce()
{
    // Do not compare server revisions while this browser is saving. A newly
    // inserted Template becomes visible to the server before Save All has patched
    // its database identity and refreshed the local revision baseline. Polling in
    // that window falsely classifies our own save as another user's change.
    if (templateCacheSyncBusy || document.hidden || saveAllTemplate._busy) return;
    templateCacheSyncBusy = true;

    try {
        const loadedSections = Object.keys(templateCache.sections || {})
            .filter(function(sectionId) {
                const section = getSectionCache(sectionId);
                return section &&
                    section.Templates &&
                    Object.keys(section.Templates).length >= 0 &&
                    document.querySelector(
                        '.template-list-container[data-section-id="' +
                        String(sectionId).replace(/"/g, '\\"') + '"]'
                    );
            });

        for (let i = 0; i < loadedSections.length; i++) {
            const sectionId = loadedSections[i];
            try {
                const result = await promisifyPageMethod(
                    PageMethods.GetTemplateSectionRevision,
                    sectionId,
                    companyId,
                    locationId,
                    getLoginData().employeeid,
                    getLoginData().userid
                );

                // The revision request may have started just before Save All.
                // Recheck after the await so its response cannot race the save.
                if (saveAllTemplate._busy) continue;

                const data = typeof result === 'string'
                    ? JSON.parse(result || '{}')
                    : (result || {});
                const serverTemplates = Array.isArray(data.Templates)
                    ? data.Templates
                    : [];

                const serverSignature = serverTemplates
                    .map(function(x) {
                        return String(x.IDTemplate || 0) + '=' +
                            String(x.Revision || '');
                    })
                    .sort()
                    .join('|');

                const section = getSectionCache(sectionId);
                const cachedSignature =
                    section.ServerRevisionSignature ||
                    buildTemplateRevisionSignature(
                        Object.values(section.Templates || {})
                    );

                if (serverSignature === cachedSignature)
                    continue;

                if (isTemplateSectionDirty(sectionId)) {
                    markTemplateExternalConflict(sectionId);
                    continue;
                }

                await refreshTemplateSectionFromServer(sectionId);
            }
            catch (sectionSyncError) {
                // One section must never disable synchronization of the other
                // loaded sections or interrupt the editor.
                console.warn(
                    '[Template Builder] Section cache sync failed:',
                    sectionId,
                    sectionSyncError
                );
            }
        }
    }
    catch (ex) {
        // Background synchronization must never interrupt the editor.
        console.warn('[Template Builder] Background cache sync failed:', ex);
    }
    finally {
        templateCacheSyncBusy = false;
    }
}

function startTemplateCacheSync()
{
    if (templateCacheSyncTimer)
        clearInterval(templateCacheSyncTimer);

    templateCacheSyncTimer = setInterval(
        syncTemplateCacheOnce,
        15000
    );
}

async function refreshSavedTemplateSection(sectionId)
{
    if (sectionId == null || sectionId === "")
        return;

    const container = document.querySelector(
        '.template-list-container[data-section-id="' + String(sectionId).replace(/"/g, '\\"') + '"]'
    );
    if (!container)
        return;

    // Keep the editor's active Version identity and structure while the server
    // refreshes Template metadata. A persisted revision change intentionally
    // invalidates the old Version metadata cache.
    const selectedTemplate = currentTemplate &&
        String(currentTemplate.SectionID) === String(sectionId)
        ? currentTemplate
        : null;
    const selectedRuntimeTemplateID = selectedTemplate
        ? selectedTemplate.RuntimeTemplateID
        : null;
    const activeVersionInfo = currentVersion;
    const activeVersionStructure = currentVersionData;
    const activeVersionDbId = activeVersionInfo
        ? Number(activeVersionInfo.IDVersion || 0)
        : 0;
    const activeVersionRuntimeId = activeVersionInfo
        ? String(activeVersionInfo.RuntimeVersionID || "")
        : "";

    container.dataset.loaded = "0";
    await loadTemplatesBySection(sectionId);

    if (selectedRuntimeTemplateID == null) return;

    const selectedNode = getTemplateCache(sectionId, selectedRuntimeTemplateID);
    if (!selectedNode) return;

    const versionContainer = document.querySelector(
        '.template-version-container[data-section-id="' +
        String(sectionId).replace(/"/g, '\\"') +
        '"][data-template-id="' +
        String(selectedRuntimeTemplateID).replace(/"/g, '\\"') +
        '"]'
    );

    // Revision refresh clears the Version list. Reload it from the database
    // instead of rendering an empty cache (which produces "No versions").
    try {
        const loadedVersions = await ensureTemplateVersionMetadata(
            selectedNode,
            selectedNode.Template.IDTemplate
        );
        const versionNodes = sortTemplateVersionNodes(loadedVersions);

        let activeNode = null;
        if (activeVersionDbId > 0) {
            activeNode = versionNodes.find(function(node) {
                return Number(node && node.VersionInfo && node.VersionInfo.IDVersion || 0) === activeVersionDbId;
            }) || null;
        }
        if (!activeNode && activeVersionRuntimeId) {
            activeNode = versionNodes.find(function(node) {
                return String(node && node.VersionInfo && node.VersionInfo.RuntimeVersionID || "") === activeVersionRuntimeId;
            }) || null;
        }

        // Reattach the structure that was just saved to the freshly loaded
        // VersionInfo object. This keeps the editor and Explorer on one canonical
        // cache node and prevents later edits from being marked on a stale object.
        if (activeNode && activeVersionStructure) {
            activeNode.Structure = activeVersionStructure;
            activeNode.Structure.VersionInfo = activeNode.VersionInfo;
            currentTemplate = selectedNode.Template;
            currentVersions = versionNodes;
            currentVersion = activeNode.VersionInfo;
            currentVersionData = activeNode.Structure;
            isReadonlyMode = String(currentVersion.Status || "").toLowerCase() !== "draft";
        }

        if (versionContainer) {
            renderTemplateVersions(versionNodes, versionContainer);
            versionContainer.dataset.loaded = "1";
        }

        if (activeNode && currentTemplate === selectedNode.Template && currentVersionData) {
            renderVersionStructure(currentVersionData);
        }
    } catch (versionRefreshError) {
        console.warn("Template saved, but Version list refresh failed:", versionRefreshError);
        if (versionContainer) {
            versionContainer.innerHTML =
                '<div class="text-danger text-xs p-2">Failed to reload versions. Reopen this Template to retry.</div>';
            versionContainer.dataset.loaded = "0";
        }
    }
}
function renderTemplates(data, container, sectionId)
{
    // console.log("[DEBUG renderTemplates]", {
    //     sectionId,
    //     containerSectionId: container?.dataset?.sectionId,
    //     container: container,
    //     templateCount: data?.length,
    //     templates: data?.map(x => ({
    //         id: x.Template?.RuntimeTemplateID,
    //         section: x.Template?.SectionID,
    //         name: x.Template?.TemplateName
    //     }))
    // });
    container.innerHTML = '';
    if (!data || data.length === 0)
    {
        container.innerHTML = `
        ${
            explorerKeyword
            ?
            `
            <div class="text-center p-3">
                <div class="text-muted">
                    No template found
                </div>
                <div class="small text-secondary">
                    "${escapeHtml(explorerKeyword)}"
                </div>
            </div>
            `
            :
            `
            <div class="text-muted text-xs fst-italic p-2">
                No templates found
            </div>
            `
        }`;
        return;
    }
    data.forEach((tpl, index) =>
    {
        const collapseId = `collapseTemplate_${sectionId}_${tpl.Template.RuntimeTemplateID}`;
        const headingId = `headingTemplate_${sectionId}_${tpl.Template.RuntimeTemplateID}`;
        const isMasterEnabled = tpl.Template.IsActive === true ||
            tpl.Template.IsActive === 1 ||
            String(tpl.Template.IsActive).toLowerCase() === 'true' ||
            String(tpl.Template.IsActive) === '1';
        const hasActiveVersion = tpl.Template.HasActiveVersion === true ||
            tpl.Template.HasActiveVersion === 1 ||
            String(tpl.Template.HasActiveVersion).toLowerCase() === 'true' ||
            String(tpl.Template.HasActiveVersion) === '1';
        // The master row can be enabled while it has no published Active version.
        // In that state the template is not usable and must keep its Inactive badge.
        const isDisplayedActive = isMasterEnabled && hasActiveVersion;
        const statusClass =
            isDisplayedActive
                ? '' //'badge-status-active'
                : 'badge-status-inactive';
        const statusText =
            isDisplayedActive
                ? ''
                : '<span class="badge-status badge-status-inactive ms-auto me-2">Inactive</span>';
        const isCurrent =
            currentTemplate &&
            String(tpl.Template.SectionID) ===
                String(sectionId) &&
            String(tpl.Template.RuntimeTemplateID) ===
                String(currentTemplate.RuntimeTemplateID);

        const keyword =
            explorerKeyword;            
        const html = `
        
            <div class="accordion-item template-root-item">
                <!-- TEMPLATE ROOT -->
                <h2 class="accordion-header" id="${headingId}">
                    <div class="d-flex align-items-center">
                    <button class="template-group-header accordion-button ${isCurrent ? "" : "collapsed"} w-100"
                        type="button"
                        data-bs-toggle="collapse"
                        data-bs-target="#${collapseId}"
                        aria-expanded="${isCurrent}"
                        aria-controls="${collapseId}"
                        onclick="onTemplateClick(event, ${tpl.Template.RuntimeTemplateID}, '${sectionId}')">
                        <div class="d-flex align-items-start w-100">
                            <!-- LEFT -->
                            <div class="flex-grow-1 text-start pe-2">
                                <div class="fw-semibold text-primary" style="font-size:0.8rem;" id="templateNode_${tpl.Template.SectionID}_${tpl.Template.RuntimeTemplateID}">
                                    ${highlightKeyword(
                                        tpl.Template.TemplateName
                                    )}
                                    <span class="dirty-placeholder"></span>
                                </div>
                                <div class="text-muted text-xs">
                                    ${highlightKeyword(
                                        tpl.Template.TemplateNo
                                    )}
                                </div>
                            </div>
                            <!-- STATUS -->
                            ${statusText}
                        </div>
                    </button>
                    <button type="button"
                        class="btn btn-sm border-0 template-menu-btn"
                        onclick="showTemplateMenu(event,'${sectionId}',${tpl.Template.RuntimeTemplateID});">
                        <i class="bi bi-three-dots-vertical"></i>
                    </button>
                    </div>
                </h2>
                <!-- VERSION CONTAINER -->
                <div id="${collapseId}" class="accordion-collapse collapse ${isCurrent ? "show" : ""}" aria-labelledby="${headingId}">
                    <div class="accordion-body ps-2 border-start ms-2 mb-1">
                        <div class="template-version-container" data-template-id="${tpl.Template.RuntimeTemplateID}" data-section-id="${sectionId}">
                            <div class="text-muted text-xs fst-italic p-2">
                                Click to load versions...
                            </div>
                        </div>
                    </div>
                </div>
            </div>
        `;
        container.insertAdjacentHTML(
            'beforeend',
            html
        );

        const templateRoot = container.lastElementChild;
        if (templateRoot) {
            templateRoot.draggable = true;
            templateRoot.setAttribute("draggable", "true");
            templateRoot.title = "Drag this Template to another Section to copy its Active Version";
            templateRoot.addEventListener("dragstart", function(event) {
                // A nested Active Version keeps its existing, separate drag behavior.
                if (event.target && event.target.closest(".template-version-item")) return;
                if (!event.dataTransfer) return;
                const payload = JSON.stringify({
                    sectionId: String(sectionId),
                    templateRuntimeId: String(tpl.Template.RuntimeTemplateID)
                });
                event.dataTransfer.effectAllowed = "copy";
                event.dataTransfer.setData("application/x-pip-template", payload);
                event.dataTransfer.setData("text/plain", payload);
                templateRoot.classList.add("opacity-50");
            });
            templateRoot.addEventListener("dragend", function() {
                templateRoot.classList.remove("opacity-50");
                document.querySelectorAll(".accordion-item.border-primary").forEach(function(node) {
                    node.classList.remove("border", "border-primary");
                });
            });
        }
    });
    //-----------------------------------
    // Restore versions for new templates
    //-----------------------------------
    // Accept drops on the whole destination template row, not only its Bootstrap
    // accordion button (which can interfere with native drag/drop interactions).
    container.querySelectorAll(".template-root-item").forEach(function(root) {
        const versionContainer = root.querySelector(".template-version-container");
        if (!versionContainer) return;
        root.addEventListener("dragover", function(event) {
            const types = event.dataTransfer ? Array.from(event.dataTransfer.types || []) : [];
            if (!types.includes("application/x-pip-version")) return;
            event.preventDefault();
            event.dataTransfer.dropEffect = "copy";
            root.classList.add("border", "border-primary");
        });
        root.addEventListener("dragleave", function(event) {
            if (!root.contains(event.relatedTarget))
                root.classList.remove("border", "border-primary");
        });
        root.addEventListener("drop", async function(event) {
            root.classList.remove("border", "border-primary");
            const raw = event.dataTransfer &&
                (event.dataTransfer.getData("application/x-pip-version") || event.dataTransfer.getData("text/plain"));
            if (!raw) return;
            event.preventDefault();
            event.stopPropagation();
            let source;
            try { source = JSON.parse(raw); } catch (_) { return; }
            if (!source || !source.templateRuntimeId || !source.versionRuntimeId || !source.sectionId) return;
            if (String(source.templateRuntimeId) === String(versionContainer.dataset.templateId) &&
                String(source.sectionId) === String(versionContainer.dataset.sectionId)) {
                showToast("Pilih Template tujuan yang berbeda.", "warning");
                return;
            }
            await cloneVersionToExistingTemplate(
                source.sectionId,
                source.templateRuntimeId,
                source.versionRuntimeId,
                versionContainer.dataset.sectionId,
                versionContainer.dataset.templateId
            );
        });
    });

    data.forEach(tpl =>
    {
        if(tpl.Template.IDTemplate != 0)
            return;

        const versionContainer =
            container.querySelector(
                `.template-version-container[data-template-id="${tpl.Template.RuntimeTemplateID}"]`
            );

        if(!versionContainer)
            return;

        const versions =
            Object.values(tpl.Versions || {});

        if(versions.length > 0)
        {
            renderTemplateVersions(
                versions,
                versionContainer
            );
        }
    });
}
function canDeleteTemplate(sectionId,idTemplate)
{
    const cache = getTemplateCache(sectionId, idTemplate);
    return !!(cache && cache.Template &&
        Number(cache.Template.IDTemplate) > 0 &&
        cache.Template.CanDeleted === true);
}
function canPublishTemplate(sectionId,idTemplate)
{
    const cache = getTemplateCache(sectionId,idTemplate);
    const versions = cache ? Object.values(cache.Versions || {}) : [];
    return versions.length > 0 && versions.every(x => x.VersionInfo.Status === "Draft");
}
function showTemplateMenu(event,sectionId,idTemplate)
{
    // Prevent the opening click from reaching document-level outside-click
    // handlers left by a previously opened context menu. Otherwise those
    // handlers can immediately remove this newly-created menu.
    event?.preventDefault();
    event?.stopPropagation();
    removeExistingContextMenu();
    const menu =
        document.createElement(
            'div'
        );
    const cache=getTemplateCache(sectionId,idTemplate);

    menu.className =
        'custom-context-menu';

    menu.innerHTML = `

        <!--<div class="context-item"
             onclick="
                editTemplateRoot(
                    '${sectionId}',
                    ${idTemplate}
                )
             ">

            <i class="bi bi-pencil"></i>

            Edit Template

        </div>-->
        ${
            canPublishTemplate(sectionId,idTemplate)
            ?
                `
                <div
                class="context-item text-danger"
                onclick="publishVersion();">
                <i class="bi bi-upload"></i>
                Publish Template
                </div>
                `
            : ''
        }
        ${
            canDeleteTemplate(sectionId,idTemplate)
            ?
                `
                <div
                class="context-item text-danger"
                onclick="
                deleteTemplate(
                    '${sectionId}',
                    ${idTemplate}
                )
                ">
                <i class="bi bi-trash"></i>
                Delete Template
                </div>
                `
            : ''
        }
        <div class="context-item"
             onclick="
                addNewVersion(
                    '${sectionId}',
                    ${idTemplate}
                )
             ">

            <i class="bi bi-plus-circle"></i>

            Add New Version

        </div>

        <div class="context-item"
             onclick="
                cloneTemplate(
                    '${sectionId}',
                    ${idTemplate}
                )
             ">

            <i class="bi bi-files"></i>

            Clone Template

        </div>

        <div class="context-item" onclick="cloneTemplateToAnotherSection('${sectionId}', ${idTemplate})">
            <i class="bi bi-folder-symlink"></i>
            Copy to Another Section
        </div>

    `;

    document.body.appendChild(
        menu
    );

    // Use the same viewport-aware placement as Section shortcut menus.
    positionContextMenu(menu, event);

    setTimeout(()=>
    {
        document.addEventListener(
            'click',
            removeExistingContextMenu,
            {once:true}
        );
    });
}
async function deleteTemplate(sectionId,idTemplate)
{
    hideContextMenu();
    const section = getSectionCache(sectionId);
    const templateNode = section && section.Templates[idTemplate];
    if (!templateNode) return;
    const templateId = Number(templateNode.Template.IDTemplate || 0);
    if (!templateId) {
        showToast("Simpan template terlebih dahulu sebelum menonaktifkannya.", "warning");
        return;
    }
    const ok = await showConfirmation({
        title: "Deactivate Template",
        message: "Template akan dinonaktifkan (IsActive = 0). Proses hanya diizinkan jika tidak ada version berstatus Active.",
        yesText: "Deactivate"
    });
    if (!ok) return;
    try {
        showLoading();
        const result = await promisifyPageMethod(PageMethods.SoftDeleteTemplate, String(templateId));
        if (!result || !result.success)
            throw new Error((result && result.message) || "Template gagal dinonaktifkan.");
        templateNode.Template.IsActive = false;
        templateNode.Template.CanDeleted = false;
        if (currentTemplate && Number(currentTemplate.IDTemplate) === templateId) {
            ++versionStructureLoadRequestId;
            currentTemplate.IsActive = false;
            currentTemplate = null;
            currentVersions = [];
            currentVersion = null;
            currentVersionData = null;
            clearBuilderPanel();
            clearPropertiesPanel();
        }
        await refreshSavedTemplateSection(sectionId);
        showToast(result.message || "Template berhasil dinonaktifkan.", "success");
    } catch (ex) {
        showToast(ex.message || String(ex), "warning");
    } finally {
        hideLoading();
    }
}
function positionContextMenu(menu, event)
{
    if (!menu || !event) return;

    const viewportWidth = document.documentElement.clientWidth || window.innerWidth;
    const viewportHeight = document.documentElement.clientHeight || window.innerHeight;
    const margin = 8;
    const isFixed = window.getComputedStyle(menu).position === 'fixed';

    // Fixed menus use viewport coordinates; absolute menus use document coordinates.
    let left = Number.isFinite(event.clientX)
        ? (isFixed ? event.clientX : event.clientX + window.scrollX)
        : (event.pageX || 0);
    let top = Number.isFinite(event.clientY)
        ? (isFixed ? event.clientY : event.clientY + window.scrollY)
        : (event.pageY || 0);

    // Measure after the menu has been added to the DOM and made visible.
    const rect = menu.getBoundingClientRect();
    const minLeft = isFixed ? margin : window.scrollX + margin;
    const maxRight = isFixed ? viewportWidth - margin : window.scrollX + viewportWidth - margin;
    const minTop = isFixed ? margin : window.scrollY + margin;
    const maxBottom = isFixed ? viewportHeight - margin : window.scrollY + viewportHeight - margin;

    // If there is not enough room on the right, align the menu's right edge
    // with the viewport edge (the same left-opening behavior as Section menus).
    if (left + rect.width > maxRight)
        left = maxRight - rect.width;

    if (top + rect.height > maxBottom)
        top = maxBottom - rect.height;

    left = Math.max(minLeft, left);
    top = Math.max(minTop, top);

    menu.style.left = left + 'px';
    menu.style.top = top + 'px';
}
function removeExistingContextMenu()
{

    document
        .querySelectorAll('.custom-context-menu')
        .forEach(x => x.remove());
}
async function addNewTemplate(sectionId, btn)
{
    // console.log("[DEBUG addNewTemplate]", {
    //     sectionId,
    //     button: btn,
    //     buttonTarget: btn?.dataset?.bsTarget,
    //     nearestAccordion: btn?.closest(".accordion-item"),
    //     nearestSectionContainer:
    //         btn?.closest(".accordion-item")
    //            ?.querySelector(".template-list-container")
    // });    

    const sec = getSectionCache(sectionId);
    //----------------------------------
    // CREATE TEMPLATE
    //----------------------------------
    const template = createNewTemplate(sectionId);
    template.RuntimeTemplateID = generateRuntimeID();
    template.Dirty = true;
    //----------------------------------
    // CREATE INITIAL VERSION
    //----------------------------------
    const version = createNewVersion();
    version.RuntimeVersionID = generateRuntimeID();
    version.Dirty = true;
    const versionId = version.RuntimeVersionID;
    const versionStructure = {
        VersionInfo: version,
        Sections: []
    };
    const versionNode = {
        VersionInfo: version,
        Structure: versionStructure
    };
    //----------------------------------
    // SAVE TO CORRECT SECTION CACHE
    //----------------------------------
    sec.Templates[template.RuntimeTemplateID] = {
        Template: template,
        Versions: {
            [versionId]: versionNode
        }
    };
    sec.Dirty = true;
    templateCache.Dirty = true;
    //----------------------------------
    // SET CURRENT STATE BEFORE RENDER
    //----------------------------------
    currentTemplate = template;
    currentVersions = [versionNode];
    currentVersion = version;
    currentVersionData = versionStructure;
    isReadonlyMode = false;
    //----------------------------------
    // REFRESH EXPLORER
    //----------------------------------
    await loadTemplatesBySection(sectionId, btn);
    //----------------------------------
    // REFRESH CENTER BUILDER
    //----------------------------------
    renderVersionStructure(versionStructure, true);
    //----------------------------------
    // REFRESH RIGHT PROPERTIES PANEL
    //----------------------------------
    await showTemplateRootProperties(
        template,
        version
    );
    //----------------------------------
    // OPEN TARGET SECTION
    //----------------------------------
    const collapseTarget = btn?.dataset?.bsTarget;
    if(collapseTarget)
    {
        const collapseEl =
            document.querySelector(collapseTarget);
        if(collapseEl)
        {
            const bsCollapse =
                bootstrap.Collapse.getOrCreateInstance(
                    collapseEl,
                    { toggle: false }
                );
            bsCollapse.show();
        }
    }
    //----------------------------------
    // UPDATE DIRTY STATE
    //----------------------------------
    evaluateDirtyState();
}
function addNewVersion()
{
    if (!currentTemplate)
        return;
    const tplNode = getTemplateCache(
                                    currentTemplate.SectionID,
                                    currentTemplate.RuntimeTemplateID
                                    );
    if (!tplNode)
        return;
    // hanya boleh 1 draft
    const hasDraft =
        Object.values(
            tplNode.Versions
        ).some(
            x =>
                x.VersionInfo &&
                x.VersionInfo.Status &&
                x.VersionInfo.Status.toUpperCase() == "DRAFT"
        );
    if (hasDraft)
    {
        showToast(
            "There is already a draft version."
        );
        return;
    }
    const versionInfo = createNewVersion();
    const active =
        Object.values(tplNode.Versions)
        .find(x =>
            x.VersionInfo.Status=="Active"
        );

    if(active)
    {
        versionInfo.GroupEquipment =
            active.VersionInfo.GroupEquipment;
    }    
    versionInfo.RuntimeVersionID = generateRuntimeID();        
    versionInfo.Dirty = true;
    const versionData =
    {
        VersionInfo: versionInfo,
        Sections:[]
    };
    // tplNode.Versions[0] =
    // {
    //     VersionInfo: versionInfo,
    //     Structure: versionData
    // };

    tplNode.Versions[versionInfo.RuntimeVersionID] =
    {
        VersionInfo: versionInfo,
        Structure: versionData
    };
    recordTemplateHistoryChange();

    currentVersion = versionInfo;
    currentVersionData = versionData;
    templateCache.Dirty = true;
    templateCache.sections[tplNode.Template.SectionID].Dirty = true;
    renderTemplateVersions(
        Object.values(
            tplNode.Versions
        ),
        document.querySelector(
            `.template-version-container[data-template-id="${currentTemplate.RuntimeTemplateID}"]`
        )
    );
    renderVersionStructure(versionData);
    //evaluateDirtyIcon();
    evaluateDirtyState();
    showVersionProperties(versionInfo, false);
    switchMobileTab('properties');
}
function markCurrentVersionDirty()
{
    if (!currentTemplate || !currentVersion)
        return;

    const section = getSectionCache(currentTemplate.SectionID);
    const templateNode = getTemplateCache(
        currentTemplate.SectionID,
        currentTemplate.RuntimeTemplateID
    );
    const runtimeVersionID = String(
        currentVersion.RuntimeVersionID ||
        (currentVersionData && currentVersionData.VersionInfo &&
            currentVersionData.VersionInfo.RuntimeVersionID) || ""
    );

    // Mark every canonical cache reference. The editor's currentVersion,
    // Structure.VersionInfo and the version-list node can be distinct objects
    // after a DB load, history restore, or cache refresh.
    currentVersion.Dirty = true;
    if (currentVersionData && currentVersionData.VersionInfo)
        currentVersionData.VersionInfo.Dirty = true;
    // Keep an explicit dirty marker on the structure itself as well. This makes
    // Save All resilient when the editor structure and VersionInfo objects were
    // rehydrated from the local recovery/session cache and are no longer the same
    // object reference.
    if (currentVersionData)
        currentVersionData.Dirty = true;

    const versionNode = templateNode && Object.values(templateNode.Versions || {}).find(node =>
        String(node && node.VersionInfo && node.VersionInfo.RuntimeVersionID || "") === runtimeVersionID
    );
    if (versionNode) {
        versionNode.VersionInfo.Dirty = true;
        if (versionNode.Structure && versionNode.Structure.VersionInfo)
            versionNode.Structure.VersionInfo.Dirty = true;
        if (currentVersionData && versionNode.Structure !== currentVersionData)
            versionNode.Structure = currentVersionData;
        if (currentVersionData && currentVersionData.VersionInfo)
            versionNode.VersionInfo = currentVersionData.VersionInfo;
    }

    if (section) section.Dirty = true;
    currentTemplate.Dirty = true;
    if (templateNode && templateNode.Template)
        templateNode.Template.Dirty = true;
    templateCache.Dirty = true;
    recordTemplateHistoryChange();
    refreshDirtyUI();
    scheduleTemplateSessionDraftSave();
}

// Clone a version structure with fresh database/runtime IDs, including subsections.
function cloneVersionStructureForTemplate(sourceStructure, sourceVersionInfo)
{
    if (!sourceStructure || !Array.isArray(sourceStructure.Sections))
        throw new Error("Source Version structure is invalid.");

    const clone = JSON.parse(JSON.stringify(sourceStructure));
    const oldVersion = clone.VersionInfo || sourceVersionInfo || {};
    clone.VersionInfo = Object.assign({}, oldVersion, {
        IDVersion: 0,
        RuntimeVersionID: generateRuntimeID(),
        Status: "Draft",
        Version: "NEW",
        EffectiveDate: "",
        Remark: "",
        Dirty: true
    });

    const clonedRepeatRuntimeIDs = new Set();
    clone.Sections = clone.Sections.map(function(sec) {
        const oldRuntimeToNew = new Map();
        const oldDatabaseToNew = new Map();
        const newRuntimeSectionID = generateRuntimeID();
        const oldSectionDatabaseID = Number(sec.IDSection || 0);

        const clonedSubSections = (Array.isArray(sec.SubSections) ? sec.SubSections : []).map(function(sub) {
            const oldRuntimeID = Number(sub.RuntimeSubSectionID || 0);
            const oldDatabaseID = Number(sub.IDSubSection || 0);
            const newRuntimeID = generateRuntimeID();
            const oldOwnerSectionID = Number(sub.IDSection || 0);

            if (oldOwnerSectionID > 0 && oldSectionDatabaseID > 0 &&
                oldOwnerSectionID !== oldSectionDatabaseID) {
                throw new Error("Sub-section '" + (sub.SubSectionName || "") +
                    "' does not belong to its source Section '" + (sec.SectionName || "") + "'.");
            }

            if (oldRuntimeID > 0) {
                if (oldRuntimeToNew.has(oldRuntimeID))
                    throw new Error("Duplicate RuntimeSubSectionID in Section '" + (sec.SectionName || "") + "'.");
                oldRuntimeToNew.set(oldRuntimeID, newRuntimeID);
            }
            if (oldDatabaseID > 0) {
                if (oldDatabaseToNew.has(oldDatabaseID))
                    throw new Error("Duplicate IDSubSection in Section '" + (sec.SectionName || "") + "'.");
                oldDatabaseToNew.set(oldDatabaseID, newRuntimeID);
            }

            return Object.assign({}, sub, {
                IDSubSection: 0,
                RuntimeSubSectionID: newRuntimeID,
                IDSection: 0,
                RuntimeSectionID: newRuntimeSectionID
            });
        });

        const clonedItems = (Array.isArray(sec.Items) ? sec.Items : []).map(function(item) {
            const oldRuntimeSubSectionID = Number(item.RuntimeSubSectionID || 0);
            const oldDatabaseSubSectionID = Number(item.IDSubSection || 0);
            const mappedRuntimeID = oldRuntimeSubSectionID > 0
                ? (oldRuntimeToNew.get(oldRuntimeSubSectionID) || 0)
                : 0;
            const mappedDatabaseID = oldDatabaseSubSectionID > 0
                ? (oldDatabaseToNew.get(oldDatabaseSubSectionID) || 0)
                : 0;

            // A persisted Active Version must point to the same parent through both
            // identity fields. Do not silently turn a broken/mismatched child into
            // a root Item or attach it to a different Sub-section.
            if (mappedRuntimeID && mappedDatabaseID && mappedRuntimeID !== mappedDatabaseID)
                throw new Error("Item '" + (item.ItemName || "") +
                    "' has conflicting Sub-section references in Section '" + (sec.SectionName || "") + "'.");

            if ((oldRuntimeSubSectionID > 0 || oldDatabaseSubSectionID > 0) &&
                !mappedRuntimeID && !mappedDatabaseID) {
                throw new Error("Item '" + (item.ItemName || "") +
                    "' refers to a Sub-section that is missing from Section '" + (sec.SectionName || "") + "'.");
            }

            const newSubSectionID = mappedDatabaseID || mappedRuntimeID || 0;
            const clonedItem = Object.assign({}, item, {
                IDItem: 0,
                RuntimeItemID: generateRuntimeID(),
                IDSubSection: 0,
                RuntimeSubSectionID: newSubSectionID,
                Groups: (Array.isArray(item.Groups) ? item.Groups : []).map(function(group) {
                    return Object.assign({}, group, {
                        IDGroup: 0,
                        RuntimeGroupID: generateRuntimeID()
                    });
                })
            });
            resetRepeatFieldIdentities(clonedItem, clonedRepeatRuntimeIDs);
            return clonedItem;
        });

        return Object.assign({}, sec, {
            IDSection: 0,
            RuntimeSectionID: newRuntimeSectionID,
            SubSections: clonedSubSections,
            Items: clonedItems
        });
    });

    return clone;
}

async function cloneVersionToNewTemplate(sourceSectionId, sourceRuntimeTemplateId, sourceRuntimeVersionId)
{
    const section = getSectionCache(sourceSectionId);
    const sourceNode = section && section.Templates[sourceRuntimeTemplateId];
    const sourceVersionNode = sourceNode && sourceNode.Versions[sourceRuntimeVersionId];
    if (!sourceNode || !sourceVersionNode) {
        showToast("Source Template/Version could not be found.");
        return;
    }
    if (String(sourceVersionNode.VersionInfo && sourceVersionNode.VersionInfo.Status) !== "Active") {
        showToast("Only an Active Version can be cloned to a new Template.");
        return;
    }
    if (!sourceVersionNode.Structure && Number(sourceVersionNode.VersionInfo.IDVersion) > 0) {
        try {
            const sourceJson = await promisifyPageMethod(
                PageMethods.GetVersionStructure,
                String(sourceVersionNode.VersionInfo.IDVersion)
            );
            const loaded = JSON.parse(sourceJson || "{}");
            if (loaded && loaded.VersionInfo && loaded.Sections) {
                sourceVersionNode.Structure = loaded;
                sourceVersionNode.VersionInfo = Object.assign({}, sourceVersionNode.VersionInfo, loaded.VersionInfo);
            }
        } catch (err) {
            console.error("Could not load source Version for new Template clone:", err);
        }
    }
    if (!sourceVersionNode.Structure) {
        showToast("Could not load the source Version structure. Open it once and retry.");
        return;
    }
    const targetSectionId = await chooseCloneTargetSection(sourceSectionId);
    if (!targetSectionId) return;

    const confirmed = await showConfirmation({
        title: "Clone to New Template",
        message: "Create a new Template in Section " + targetSectionId + " and copy this Active Version into it as a Draft? The source Template will remain unchanged."
    });
    if (!confirmed) return;

    currentTemplate = sourceNode.Template;
    currentVersions = Object.values(sourceNode.Versions || {});
    currentVersion = sourceVersionNode.VersionInfo;
    currentVersionData = sourceVersionNode.Structure;
    await cloneTemplate(targetSectionId);
}

async function chooseCloneTargetSection(sourceSectionId)
{
    await loadTemplateSectionsForClone();
    let roots = [];
    try {
        roots = Array.isArray(explorerRoot) ? explorerRoot : JSON.parse(explorerRoot || "[]");
    } catch (err) {
        showToast("Could not load sections. Refresh the Template explorer and retry.");
        return null;
    }
    if (!Array.isArray(roots) || !roots.length) {
        showToast("No destination Section is available.");
        return null;
    }

    const overlay = document.createElement("div");
    overlay.className = "modal fade show";
    overlay.style.cssText = "display:block;background:rgba(0,0,0,.45);position:fixed;inset:0;z-index:1090;overflow:auto;";
    overlay.setAttribute("role", "dialog");
    overlay.setAttribute("aria-modal", "true");
    overlay.innerHTML = `
      <div class="modal-dialog modal-dialog-centered">
        <div class="modal-content shadow">
          <div class="modal-header">
            <h5 class="modal-title"><i class="bi bi-folder2-open me-2"></i>Clone to New Template</h5>
            <button type="button" class="btn-close" data-clone-section-close aria-label="Close"></button>
          </div>
          <div class="modal-body">
            <div class="text-muted small mb-3">Pilih Section tujuan untuk Template baru.</div>
            <div class="list-group" data-clone-section-options></div>
          </div>
          <div class="modal-footer">
            <button type="button" class="btn btn-outline-secondary" data-clone-section-close>Batal</button>
            <button type="button" class="btn btn-primary" data-clone-section-confirm disabled>Lanjutkan</button>
          </div>
        </div>
      </div>`;
    document.body.appendChild(overlay);
    const list = overlay.querySelector("[data-clone-section-options]");
    const confirm = overlay.querySelector("[data-clone-section-confirm]");
    let selected = "";
    roots.forEach(function(root) {
        const id = String(root.SectionID || "");
        if (!id) return;
        const button = document.createElement("button");
        button.type = "button";
        button.className = "list-group-item list-group-item-action";
        button.textContent = String(root.SectionName || root.SectionDescription || id) + " (" + id + ")";
        button.addEventListener("click", function() {
            selected = id;
            list.querySelectorAll("button").forEach(x => x.classList.remove("active"));
            button.classList.add("active");
            confirm.disabled = false;
        });
        list.appendChild(button);
    });
    if (!list.children.length) {
        overlay.remove();
        showToast("No destination Section is available.");
        return null;
    }
    return await new Promise(function(resolve) {
        let settled = false;
        function finish(value) {
            if (settled) return;
            settled = true;
            document.removeEventListener("keydown", onKeyDown);
            overlay.remove();
            resolve(value);
        }
        function onKeyDown(event) {
            if (event.key === "Escape") finish(null);
        }
        document.addEventListener("keydown", onKeyDown);
        overlay.addEventListener("click", function(event) {
            if (event.target === overlay) finish(null);
        });
        overlay.querySelectorAll("[data-clone-section-close]").forEach(x => x.addEventListener("click", () => finish(null)));
        confirm.addEventListener("click", () => finish(selected || null));
    });
}
async function loadTemplateSectionsForClone()
{
    let roots = [];
    try {
        roots = Array.isArray(explorerRoot) ? explorerRoot : JSON.parse(explorerRoot || "[]");
    } catch (parseError) {
        console.error("Could not parse Template explorer sections for clone:", parseError);
        showToast("Could not load the available sections. Refresh the Template explorer and retry.");
        return;
    }
    if (!Array.isArray(roots)) roots = [];
    for (const root of roots) {
        const sectionId = String(root.SectionID || "");
        if (!sectionId) continue;
        const button = document.getElementById("rootHeader_" + sectionId);
        const sectionItem = button && button.closest(".accordion-item");
        const container = sectionItem && sectionItem.querySelector(".template-list-container");
        if (container && button && container.dataset.loaded !== "1") {
            await loadTemplatesBySection(sectionId, button);
        }
    }
}
async function chooseCloneTargetTemplate(sourceSectionId, sourceRuntimeTemplateId, sourceRuntimeVersionId)
{
    const sourceSection = getSectionCache(sourceSectionId);
    const sourceNode = sourceSection && sourceSection.Templates[sourceRuntimeTemplateId];
    const sourceVersionNode = sourceNode && sourceNode.Versions[sourceRuntimeVersionId];
    if (!sourceNode || !sourceVersionNode) {
        showToast("Source Template/Version could not be found.");
        return;
    }

    await loadTemplateSectionsForClone();
    let roots = [];
    try {
        roots = Array.isArray(explorerRoot) ? explorerRoot : JSON.parse(explorerRoot || "[]");
    } catch (_) {}
    const sections = roots.map(function(root) {
        return {
            id: String(root.SectionID || ""),
            name: String(root.SectionName || root.SectionDescription || root.SectionID || ""),
            templates: []
        };
    }).filter(function(section) { return !!section.id; });

    sections.forEach(function(section) {
        const cache = getSectionCache(section.id);
        Object.values((cache && cache.Templates) || {}).forEach(function(node) {
            if (Number(node.Template.IDTemplate) > 0 &&
                !(section.id === String(sourceSectionId) &&
                  String(node.Template.RuntimeTemplateID) === String(sourceRuntimeTemplateId))) {
                section.templates.push(node);
            }
        });
        section.templates.sort(function(a,b) {
            return String(a.Template.TemplateNo || "").localeCompare(String(b.Template.TemplateNo || ""));
        });
    });

    const overlay = document.createElement("div");
    overlay.className = "modal fade show";
    overlay.style.cssText = "display:block;background:rgba(0,0,0,.45);position:fixed;inset:0;z-index:1090;overflow:auto;";
    overlay.setAttribute("role", "dialog");
    overlay.setAttribute("aria-modal", "true");
    overlay.setAttribute("aria-labelledby", "cloneVersionDialogTitle");
    overlay.innerHTML = `
      <div class="modal-dialog modal-lg modal-dialog-centered" style="max-width:760px">
        <div class="modal-content shadow">
          <div class="modal-header">
            <h5 class="modal-title" id="cloneVersionDialogTitle"><i class="bi bi-files me-2"></i>Clone Version to Template</h5>
            <button type="button" class="btn-close" data-clone-close aria-label="Close"></button>
          </div>
          <div class="modal-body">
            <div class="text-muted small mb-3">Pilih Section tujuan, lalu pilih Template. Version sumber tidak dipindahkan dan akan tetap utuh.</div>
            <div class="row g-3">
              <div class="col-md-5">
                <label class="form-label fw-semibold">Section tujuan</label>
                <div class="list-group" data-clone-sections style="max-height:48vh;overflow:auto"></div>
              </div>
              <div class="col-md-7">
                <label class="form-label fw-semibold">Template tujuan</label>
                <input class="form-control form-control-sm mb-2" data-clone-search placeholder="Cari nomor / nama Template...">
                <div class="list-group" data-clone-templates style="max-height:42vh;overflow:auto"></div>
                <div class="small text-muted mt-2">Drop Version hanya diterima pada node/header Template, bukan Section atau Version.</div>
              </div>
            </div>
          </div>
          <div class="modal-footer">
            <span class="small text-muted me-auto" data-clone-selection>Belum ada Template dipilih</span>
            <button type="button" class="btn btn-outline-secondary" data-clone-close>Batal</button>
            <button type="button" class="btn btn-primary" data-clone-confirm disabled>Clone as Draft</button>
          </div>
        </div>
      </div>`;

    document.body.appendChild(overlay);
    let selectedSectionId = sections.find(s => s.templates.length)?.id || sections[0]?.id || "";
    let selectedTarget = null;
    const sectionList = overlay.querySelector("[data-clone-sections]");
    const templateList = overlay.querySelector("[data-clone-templates]");
    const searchInput = overlay.querySelector("[data-clone-search]");
    const confirmButton = overlay.querySelector("[data-clone-confirm]");
    const selectionLabel = overlay.querySelector("[data-clone-selection]");
    const close = function() { overlay.remove(); document.removeEventListener("keydown", onKeyDown); };
    const onKeyDown = function(event) { if (event.key === "Escape") close(); };
    document.addEventListener("keydown", onKeyDown);
    overlay.addEventListener("click", function(event) { if (event.target === overlay) close(); });
    overlay.querySelectorAll("[data-clone-close]").forEach(function(button) { button.addEventListener("click", close); });

    function renderSections() {
        sectionList.innerHTML = "";
        sections.forEach(function(section) {
            const button = document.createElement("button");
            button.type = "button";
            button.className = "list-group-item list-group-item-action d-flex justify-content-between align-items-center" +
                (section.id === selectedSectionId ? " active" : "");
            button.innerHTML = '<span></span><span class="badge bg-secondary rounded-pill"></span>';
            button.firstElementChild.textContent = section.name;
            button.lastElementChild.textContent = String(section.templates.length);
            button.addEventListener("click", function() {
                selectedSectionId = section.id;
                selectedTarget = null;
                renderSections();
                renderTemplates();
            });
            sectionList.appendChild(button);
        });
    }
    function renderTemplates() {
        templateList.innerHTML = "";
        selectedTarget = null;
        confirmButton.disabled = true;
        selectionLabel.textContent = "Belum ada Template dipilih";
        const section = sections.find(s => s.id === selectedSectionId);
        const query = String(searchInput.value || "").trim().toLowerCase();
        const matches = (section ? section.templates : []).filter(function(node) {
            const tpl = node.Template;
            return (String(tpl.TemplateNo || "") + " " + String(tpl.TemplateName || "")).toLowerCase().includes(query);
        });
        if (!matches.length) {
            const empty = document.createElement("div");
            empty.className = "text-muted small p-3";
            empty.textContent = "Tidak ada Template tujuan pada Section ini.";
            templateList.appendChild(empty);
            return;
        }
        matches.forEach(function(node) {
            const tpl = node.Template;
            const button = document.createElement("button");
            button.type = "button";
            button.className = "list-group-item list-group-item-action";
            const title = document.createElement("div");
            title.className = "fw-semibold";
            title.textContent = tpl.TemplateNo || "(No Template No.)";
            const description = document.createElement("div");
            description.className = "small text-muted";
            description.textContent = tpl.TemplateName || "";
            button.appendChild(title);
            button.appendChild(description);
            button.addEventListener("click", function() {
                selectedTarget = { sectionId: selectedSectionId, runtimeTemplateId: tpl.RuntimeTemplateID };
                templateList.querySelectorAll(".list-group-item").forEach(x => x.classList.remove("active"));
                button.classList.add("active");
                confirmButton.disabled = false;
                selectionLabel.textContent = section.name + " / " + (tpl.TemplateNo || "") + " — " + (tpl.TemplateName || "");
            });
            templateList.appendChild(button);
        });
    }
    searchInput.addEventListener("input", renderTemplates);
    confirmButton.addEventListener("click", async function() {
        if (!selectedTarget) return;
        const target = selectedTarget;
        close();
        await cloneVersionToExistingTemplate(
            sourceSectionId,
            sourceRuntimeTemplateId,
            sourceRuntimeVersionId,
            target.sectionId,
            target.runtimeTemplateId
        );
    });
    renderSections();
    renderTemplates();
}

async function cloneVersionToExistingTemplate(sourceSectionId, sourceRuntimeTemplateId, sourceRuntimeVersionId, targetSectionId, targetRuntimeTemplateId)
{
    const sourceSection = getSectionCache(sourceSectionId);
    const targetSection = getSectionCache(targetSectionId);
    const sourceNode = sourceSection && sourceSection.Templates[sourceRuntimeTemplateId];
    const targetNode = targetSection && targetSection.Templates[targetRuntimeTemplateId];
    const sourceVersionNode = sourceNode && sourceNode.Versions[sourceRuntimeVersionId];
    if (!sourceNode || !targetNode || !sourceVersionNode) {
        showToast("Source or destination Template/Version could not be found.");
        return;
    }
    if (!sourceVersionNode.Structure && Number(sourceVersionNode.VersionInfo && sourceVersionNode.VersionInfo.IDVersion) > 0) {
        try {
            const sourceJson = await promisifyPageMethod(
                PageMethods.GetVersionStructure,
                String(sourceVersionNode.VersionInfo.IDVersion)
            );
            const loadedStructure = JSON.parse(sourceJson || "{}");
            if (loadedStructure && loadedStructure.VersionInfo && loadedStructure.Sections) {
                sourceVersionNode.Structure = loadedStructure;
                sourceVersionNode.VersionInfo = Object.assign({}, sourceVersionNode.VersionInfo, loadedStructure.VersionInfo);
            }
        } catch (loadError) {
            console.error("Could not load source Version structure for cloning:", loadError);
        }
    }
    if (!sourceVersionNode.Structure) {
        showToast("Could not load the source Version structure. Open it once and retry.");
        return;
    }
    if (String(sourceRuntimeTemplateId) === String(targetRuntimeTemplateId)) {
        showToast("Choose a different destination Template.");
        return;
    }
    if (String(sourceNode.Template.TemplateType || "W") !== String(targetNode.Template.TemplateType || "W")) {
        showToast("Source and destination Templates must have the same Template Type.");
        return;
    }
    if (String(sourceNode.Template.TemplateType || "W") === "I" &&
        String(sourceNode.Template.InspectionTypeCode || "") !== String(targetNode.Template.InspectionTypeCode || "")) {
        showToast("Source and destination Inspection Templates must use the same Inspection Type.");
        return;
    }
    if (Number(targetNode.Template.IDTemplate) <= 0) {
        showToast("Save the destination Template before cloning a Version into it.");
        return;
    }

    // Refresh destination version statuses from the server before enforcing the one-Draft rule.
    try {
        const versionJson = await promisifyPageMethod(PageMethods.GetTemplateVersions, String(targetNode.Template.IDTemplate));
        const savedVersions = JSON.parse(versionJson || "[]");
        targetNode.Versions = targetNode.Versions || {};
        savedVersions.forEach(function(info) {
            const key = info.RuntimeVersionID || info.IDVersion;
            const existing = targetNode.Versions[key];
            if (existing) {
                existing.VersionInfo = Object.assign({}, existing.VersionInfo || {}, info);
                if (existing.Structure && existing.Structure.VersionInfo)
                    existing.Structure.VersionInfo = existing.VersionInfo;
            } else {
                targetNode.Versions[key] = {
                    Info: info,
                    VersionInfo: info,
                    Structure: null
                };
            }
        });
    } catch (err) {
        console.error("Could not refresh destination Versions before clone:", err);
        showToast("Could not check destination Versions. Please retry.");
        return;
    }

    targetNode.VersionsLoaded = true;
    const existingDraft = Object.values(targetNode.Versions || {}).find(function(node) {
        return String(node.VersionInfo && node.VersionInfo.Status) === "Draft";
    });
    if (existingDraft) {
        showToast("Destination Template already has a Draft Version. Save or delete that Draft before cloning another.");
        return;
    }

    const confirmed = await showConfirmation({
        title: "Clone Version to Template",
        message: "Copy this Version structure into the selected Template as a new Draft? The source and existing Active Versions will not be changed."
    });
    if (!confirmed) return;

    const clone = cloneVersionStructureForTemplate(sourceVersionNode.Structure, sourceVersionNode.VersionInfo);
    const runtimeVersionId = clone.VersionInfo.RuntimeVersionID;
    clone.VersionInfo.IDTemplate = targetNode.Template.IDTemplate;
    clone.VersionInfo.TemplateNo = targetNode.Template.TemplateNo;
    clone.VersionInfo.TemplateName = targetNode.Template.TemplateName;
    clone.VersionInfo.Dirty = true;

    targetNode.Versions[runtimeVersionId] = {
        Info: clone.VersionInfo,
        VersionInfo: clone.VersionInfo,
        Structure: clone
    };
    targetNode.Template.Dirty = true;
    targetSection.Dirty = true;
    templateCache.Dirty = true;

    // Switch the editor to the destination Template before refreshing its section.
    currentTemplate = targetNode.Template;
    currentVersions = Object.values(targetNode.Versions || {});
    currentVersion = clone.VersionInfo;
    currentVersionData = clone;
    await refreshCurrentTemplateExplorer(targetRuntimeTemplateId, runtimeVersionId);
    evaluateDirtyState();
    showToast("Version copied as Draft. Review mandatory fields, then use Save All.");
}

async function cloneActiveVersion(sourceSectionId, sourceRuntimeTemplateId, sourceRuntimeVersionId)
{
    removeExistingContextMenu();

    if (cloneActiveVersion._busy) return;

    const sectionId = sourceSectionId != null && sourceSectionId !== ""
        ? String(sourceSectionId)
        : String(currentTemplate && currentTemplate.SectionID || "");
    const templateRuntimeId = sourceRuntimeTemplateId != null && sourceRuntimeTemplateId !== ""
        ? String(sourceRuntimeTemplateId)
        : String(currentTemplate && currentTemplate.RuntimeTemplateID || "");
    const versionRuntimeId = sourceRuntimeVersionId != null && sourceRuntimeVersionId !== ""
        ? String(sourceRuntimeVersionId)
        : "";

    if (!sectionId || !templateRuntimeId || !versionRuntimeId) {
        showToast("Source Template/Active Version identity is incomplete.", "warning");
        return;
    }

    const getSourceNodes = function() {
        const templateNode = getTemplateCache(sectionId, templateRuntimeId);
        const sourceNode = templateNode && getTemplateVersionNodes(templateNode).find(function(node) {
            return String(node.VersionInfo.RuntimeVersionID) === versionRuntimeId;
        });
        return { templateNode: templateNode, sourceNode: sourceNode };
    };

    let source = getSourceNodes();
    if (!source.templateNode || !source.templateNode.Template || !source.sourceNode) {
        showToast("The clicked source Template/Version could not be found in cache.", "warning");
        return;
    }
    if (String(source.sourceNode.VersionInfo.Status || "").toLowerCase() !== "active") {
        showToast("Clone As Draft hanya dapat dilakukan dari Version berstatus Active. Refresh Explorer lalu coba lagi.", "warning");
        return;
    }

    const existingDraft = getTemplateVersionNodes(source.templateNode).find(function(node) {
        return String(node.VersionInfo.Status || "").toLowerCase() === "draft";
    });
    if (existingDraft) {
        showToast(
            "Template ini sudah memiliki Draft (" + (existingDraft.VersionInfo.Version || "Draft") +
            "). Selesaikan atau hapus Draft tersebut sebelum Clone As Draft. Save All hanya menyimpan satu Draft per Template.",
            "warning"
        );
        return;
    }

    // Keep a navigation token so a slow PageMethod response cannot steal the
    // Builder after the user has intentionally opened another Template/Version.
    const selectionAtStart = {
        sectionId: String(currentTemplate && currentTemplate.SectionID || ""),
        templateRuntimeId: String(currentTemplate && currentTemplate.RuntimeTemplateID || ""),
        versionRuntimeId: String(currentVersion && currentVersion.RuntimeVersionID || ""),
        loadRequestId: versionStructureLoadRequestId
    };

    const confirmed = await showConfirmation({
        title: "Clone Version",
        message: "Clone Active Version " + (source.sourceNode.VersionInfo.Version || "") +
            " into a new Draft? The source Active Version will remain unchanged."
    });
    if (!confirmed) return;

    cloneActiveVersion._busy = true;
    let loadingShown = false;

    try {
        // Resolve the clicked Version again after confirmation. Do not fall
        // back to currentVersion/currentVersionData: they may now refer to a
        // different Version or Template.
        source = getSourceNodes();
        if (!source.templateNode || !source.sourceNode ||
            String(source.sourceNode.VersionInfo.Status || "").toLowerCase() !== "active") {
            throw new Error("The source Active Version changed or is no longer available. Refresh Explorer and retry.");
        }

        const template = source.templateNode.Template;
        const sourceVersionInfo = source.sourceNode.VersionInfo;
        const sourceVersionID = Number(sourceVersionInfo.IDVersion || 0);
        if (sourceVersionID <= 0) {
            throw new Error("The selected Active Version does not have a persisted IDVersion. Clone was stopped to protect the source data.");
        }

        const existingDraftAfterConfirm = getTemplateVersionNodes(source.templateNode).find(function(node) {
            return String(node.VersionInfo.Status || "").toLowerCase() === "draft";
        });
        if (existingDraftAfterConfirm) {
            throw new Error("A Draft already exists for this Template. Save or delete that Draft before cloning another one.");
        }

        showLoading("Loading source Active Version...");
        loadingShown = true;

        // Always clone the exact persisted Active Version identified by the
        // clicked Explorer row, never the globally selected Builder snapshot.
        const serverResult = await promisifyPageMethod(
            PageMethods.GetVersionStructure,
            String(sourceVersionID)
        );
        const sourceStructure = typeof serverResult === "string"
            ? JSON.parse(serverResult || "{}")
            : serverResult;

        if (!sourceStructure || !sourceStructure.VersionInfo ||
            !Array.isArray(sourceStructure.Sections)) {
            throw new Error("Server returned an invalid source Version structure.");
        }

        const returnedVersionID = Number(sourceStructure.VersionInfo.IDVersion || 0);
        const returnedTemplateID = Number(sourceStructure.VersionInfo.IDTemplate || 0);
        if (returnedVersionID !== sourceVersionID) {
            throw new Error("Server returned a different Version than the one selected in Explorer. Clone was stopped.");
        }
        if (Number(template.IDTemplate || 0) > 0 &&
            returnedTemplateID > 0 &&
            returnedTemplateID !== Number(template.IDTemplate)) {
            throw new Error("The selected Version does not belong to the selected Template. Clone was stopped.");
        }
        if (String(sourceStructure.VersionInfo.Status || "").toLowerCase() !== "active") {
            throw new Error("The source Version is no longer Active. Reload Explorer before cloning.");
        }

        normalizeVersionStructure(sourceStructure);

        const sourceVersionName = String(sourceStructure.VersionInfo.Version || sourceVersionInfo.Version || "Version");
        const clone = cloneVersionStructureForTemplate(
            sourceStructure,
            sourceStructure.VersionInfo
        );
        clone.VersionInfo.Version = sourceVersionName + " (Copy)";
        clone.VersionInfo.Status = "Draft";
        clone.VersionInfo.Remark = "";
        clone.VersionInfo.EffectiveDate = "";
        clone.VersionInfo.Dirty = true;

        const cloneRuntimeId = String(clone.VersionInfo.RuntimeVersionID);
        if (source.templateNode.Versions[cloneRuntimeId]) {
            throw new Error("Generated Draft identity already exists. No source data was changed; retry Clone As Draft.");
        }

        source.templateNode.Template.Dirty = true;
        source.templateNode.Versions[cloneRuntimeId] = {
            Info: clone.VersionInfo,
            VersionInfo: clone.VersionInfo,
            Structure: clone
        };

        const sectionCache = getSectionCache(sectionId);
        if (!sectionCache) {
            delete source.templateNode.Versions[cloneRuntimeId];
            throw new Error("Template Section cache could not be found. Clone was rolled back.");
        }
        sectionCache.Dirty = true;
        templateCache.Dirty = true;

        const versionNodes = getTemplateVersionNodes(source.templateNode);
        const selectionUnchanged =
            versionStructureLoadRequestId === selectionAtStart.loadRequestId &&
            String(currentTemplate && currentTemplate.SectionID || "") === selectionAtStart.sectionId &&
            String(currentTemplate && currentTemplate.RuntimeTemplateID || "") === selectionAtStart.templateRuntimeId &&
            String(currentVersion && currentVersion.RuntimeVersionID || "") === selectionAtStart.versionRuntimeId;

        const targetIsCurrentlySelected =
            String(currentTemplate && currentTemplate.SectionID || "") === sectionId &&
            String(currentTemplate && currentTemplate.RuntimeTemplateID || "") === templateRuntimeId;

        if (selectionUnchanged) {
            currentTemplate = template;
            currentVersions = versionNodes;

            if (!renderVersionStructure(clone)) {
                throw new Error("Draft was created, but the Builder could not activate its structure. Reload the Template before editing.");
            }
        } else if (targetIsCurrentlySelected) {
            currentVersions = versionNodes;
        }

        const container = document.querySelector(
            '.template-version-container[data-template-id="' + templateRuntimeId + '"]'
        );
        if (container) {
            // renderVersionStructure must run first so the Explorer highlight
            // is derived from the newly selected Draft, not the old Active row.
            renderTemplateVersions(versionNodes, container);
        }

        if (selectionUnchanged &&
            versionStructureLoadRequestId === selectionAtStart.loadRequestId &&
            String(currentTemplate && currentTemplate.SectionID || "") === sectionId &&
            String(currentTemplate && currentTemplate.RuntimeTemplateID || "") === templateRuntimeId &&
            String(currentVersion && currentVersion.RuntimeVersionID || "") === cloneRuntimeId) {
            await showTemplateRootProperties(template, clone.VersionInfo);
            if (versionStructureLoadRequestId === selectionAtStart.loadRequestId &&
                String(currentTemplate && currentTemplate.SectionID || "") === sectionId &&
                String(currentTemplate && currentTemplate.RuntimeTemplateID || "") === templateRuntimeId &&
                String(currentVersion && currentVersion.RuntimeVersionID || "") === cloneRuntimeId) {
                switchMobileTab("builder");
            }
        }

        if (typeof scheduleTemplateSessionDraftSave === "function")
            scheduleTemplateSessionDraftSave();
        evaluateDirtyState();

        showToast(
            "Active Version berhasil di-clone menjadi Draft. Source Active tetap utuh.",
            "success"
        );
    } catch (ex) {
        console.error("Clone Version As Draft failed:", ex);
        const detail = (ex && (ex.message || (typeof ex.get_message === "function" && ex.get_message()))) ||
            getPageMethodErrorMessage(ex) ||
            "Unknown error";
        showToast("Clone failed: " + detail, "warning");
    } finally {
        if (loadingShown) hideLoading();
        cloneActiveVersion._busy = false;
    }
}
function showVersionPropertiesEvent(version) {
    version.RemarkRequiredOptions = Array.isArray(version.RemarkRequiredOptions) ? version.RemarkRequiredOptions : [];
    initVersionTagManager(version.StatusOption || [], version);
    renderVersionRemarkRequiredOptions(version);
    if (!isReadonlyMode)
    {
        document.querySelectorAll("#propVersionRemark, #propVersionDate, #propVersionSummarySample, #propVersionRemark1Text, #propVersionRemark2Text")
            .forEach(element => {
                element.addEventListener("change", function () {
                    // 1. Perbarui data target berdasarkan ID elemen yang berubah
                    switch (this.id) {
                        case "propVersionRemark":
                            version.Remark = this.value;
                            break;
                        case "propVersionDate":
                            version.EffectiveDate = this.value; // Sesuaikan dengan nama properti objek Anda
                            break;
                        case "propVersionSummarySample":
                            version.SummarySampleText = this.value;
                            break;
                        case "propVersionRemark1Text":
                            version.Remark1Text = this.value;
                            break;
                        case "propVersionRemark2Text":
                            version.Remark2Text = this.value;
                            break;
                    }

                    // 2. Tandai cache sebagai kotor (dirty)
                    //templateCache.Dirty = true;
                    markCurrentVersionDirty();

                    // 3. Render ulang UI jika template saat ini aktif
                    if (currentTemplate) {
                        const container = document.querySelector(
                            `.template-version-container[data-template-id="${currentTemplate.RuntimeTemplateID}"]`
                        );
                        if (container) {
                            const tpl = getTemplateCache(
                                currentTemplate.SectionID,
                                currentTemplate.RuntimeTemplateID
                            );
                            renderTemplateVersions(
                                Object.values(tpl.Versions),
                                container
                            );
                        }
                    }
                });
            });

        // Version Name is a root-level VersionInfo field. Track it immediately
        // while typing, and synchronize every cache reference before Save All.
        const versionNameInput = document.getElementById("propVersionName");
        if (versionNameInput) {
            const updateVersionName = function() {
                const nextName = String(this.value == null ? "" : this.value);
                version.Version = nextName;

                if (currentVersion &&
                    String(currentVersion.RuntimeVersionID) === String(version.RuntimeVersionID)) {
                    currentVersion.Version = nextName;
                }

                if (currentVersionData && currentVersionData.VersionInfo &&
                    String(currentVersionData.VersionInfo.RuntimeVersionID) === String(version.RuntimeVersionID)) {
                    currentVersionData.VersionInfo.Version = nextName;
                }

                const templateNode = currentTemplate
                    ? getTemplateCache(currentTemplate.SectionID, currentTemplate.RuntimeTemplateID)
                    : null;
                const versionNode = templateNode && Object.values(templateNode.Versions || {}).find(function(node) {
                    return String(node && node.VersionInfo && node.VersionInfo.RuntimeVersionID) === String(version.RuntimeVersionID);
                });
                if (versionNode) {
                    versionNode.VersionInfo.Version = nextName;
                    if (versionNode.Structure && versionNode.Structure.VersionInfo)
                        versionNode.Structure.VersionInfo.Version = nextName;
                }

                markCurrentVersionDirty();

                const versionLabel = document.getElementById(
                    "versionNode_" + currentTemplate.SectionID + "_" +
                    currentTemplate.RuntimeTemplateID + "_" + version.RuntimeVersionID
                );
                if (versionLabel && versionLabel.firstChild)
                    versionLabel.firstChild.textContent = "Version " + nextName;
            };
            versionNameInput.addEventListener("input", updateVersionName);
            versionNameInput.addEventListener("change", updateVersionName);
        }

        const summaryRequiredSwitch = document.getElementById("propVersionSummaryRequired");
        if (summaryRequiredSwitch) summaryRequiredSwitch.addEventListener("change", function () {
            version.IsSummaryRequired = this.checked;
            markCurrentVersionDirty();
        });

        const followUpRequiredSwitch = document.getElementById("propVersionFollowUpRequired");
        if (followUpRequiredSwitch) followUpRequiredSwitch.addEventListener("change", function () {
            version.IsFollowUpRequired = this.checked;
            markCurrentVersionDirty();
        });

        const photoRequirementSelect = document.getElementById("propVersionPhotoRequirement");
        if (photoRequirementSelect) photoRequirementSelect.addEventListener("change", function () {
            version.PhotoRequirement = ["NONE", "BEFORE", "AFTER", "BOTH"].includes(this.value) ? this.value : "BOTH";
            markCurrentVersionDirty();
        });

        document
            .getElementById("propTemplateGroupEquipment")
            .addEventListener(
                "change",
                function ()
                {
                    const oldGroup =
                        version.GroupEquipment || "";

                    version.GroupEquipment =
                        this.value;

                    //----------------------------------
                    // Reset semua Model pada version ini
                    //----------------------------------
                    if(oldGroup != version.GroupEquipment)
                    {
                        (currentVersionData.Sections || []).forEach(function(sec){

                            (sec.Items || []).forEach(function(item){

                                item.ModelCode = "";

                            });

                        });

                        markCurrentVersionDirty();

                        renderVersionStructure(
                            currentVersionData
                        );

                        refreshCurrentTemplateExplorer(
                            currentTemplate.RuntimeTemplateID,
                            currentVersion.RuntimeVersionID
                        );

                        return;
                    }

                    markCurrentVersionDirty();

                    refreshCurrentTemplateExplorer(
                        currentTemplate.RuntimeTemplateID,
                        currentVersion.RuntimeVersionID
                    );
                }
            );

        [["propVersionRemark1Required", "IsRemark1Required", "Remark1Text", "versionRemark1TextRow", "propVersionRemark1Text"],
         ["propVersionRemark2Required", "IsRemark2Required", "Remark2Text", "versionRemark2TextRow", "propVersionRemark2Text"]].forEach(function(cfg) {
            const toggle = document.getElementById(cfg[0]);
            if (!toggle) return;
            toggle.addEventListener("change", function() {
                version[cfg[1]] = this.checked;
                const row = document.getElementById(cfg[3]);
                const input = document.getElementById(cfg[4]);
                if (row) row.style.display = this.checked ? "" : "none";
                if (input) {
                    if (this.checked && !String(input.value || "").trim()) input.value = "Remark";
                    if (!this.checked) input.value = "";
                    version[cfg[2]] = this.checked ? (input.value || "Remark") : "";
                }
                markCurrentVersionDirty();
            });
        });
    }

}
function showVersionProperties(version, isNewTemplate)
{
    if (version.IsSummaryRequired === undefined || version.IsSummaryRequired === null)
        version.IsSummaryRequired = true;
    if (version.IsFollowUpRequired === undefined || version.IsFollowUpRequired === null)
        version.IsFollowUpRequired = true;
    const isNew =
        version.IDVersion == 0;
    const rightPanel =
        document.querySelector(
            '#panel-properties .panel-content'
        );
    let rightPanelSub = `
                <div class="mb-3">
                    <label class="
                        form-label
                        text-xs
                        fw-bold
                        mb-1
                    ">
                        Version
                    </label>
                    <input
                        id="propVersionName" data-field="Version"
                        type="text"
                        class="
                            form-control
                            form-control-compact
                        "
                        value="${version.Version || ''}" maxlength="${dbLength.Version}"
                        ${isReadonlyMode ? 'disabled' : ''}>
                </div>
                <div class="mb-3">
                    <label class="
                        form-label
                        text-xs
                        fw-bold
                        mb-1
                    ">
                        Effective Date
                    </label>
                    <input
                        id="propVersionDate" data-field="EffectiveDate"
                        type="date"
                        class="
                            form-control-compact
                        "
                        value="${version.EffectiveDate || ''}"
                        ${isReadonlyMode ? 'disabled' : ''}>
                </div>
                <div class="mb-3" id="versionGroupEquipmentField">
                    <label class="form-label text-xs fw-bold mb-1">
                        <i class="bi bi-diagram-3 me-1 text-primary"></i>
                        Equipment Group
                    </label>

                    <select
                        id="propTemplateGroupEquipment"
                        class="form-select form-control-compact rounded"
                        ${isReadonlyMode ? "disabled" : ""}>
                    </select>
                    <div class="form-text text-xs">
                        Select equipment category for this version.
                    </div>        
                </div>        
                <div class="mb-3">
                    <label class="
                        form-label
                        text-xs
                        fw-bold
                        mb-1
                    ">
                        Revision Remark
                    </label>
                    <textarea
                        id="propVersionRemark"
                        class="
                            form-control
                            form-control-compact
                        "
                        rows="3" maxlength="${dbLength.Remark}"
                        ${isReadonlyMode ? 'disabled' : ''}>${version.Remark || ''}</textarea>
                </div>
                <div class="mb-3">
                    <label class="
                        form-label
                        text-xs
                        fw-bold
                        mb-1
                    ">
                        Default Option List
                    </label>
                    <div id="versionOptionTags" class="tag-input-container" data-field="StatusOption">
                    </div>
                </div>
                <div class="mb-3">
                    <label class="form-label text-xs fw-bold mb-1">Photo Requirement</label>
                    <select id="propVersionPhotoRequirement" class="form-select form-control-compact" ${isReadonlyMode ? 'disabled' : ''}>
                        <option value="NONE" ${version.PhotoRequirement === 'NONE' ? 'selected' : ''}>No photo</option>
                        <option value="BEFORE" ${version.PhotoRequirement === 'BEFORE' ? 'selected' : ''}>Before only</option>
                        <option value="AFTER" ${version.PhotoRequirement === 'AFTER' ? 'selected' : ''}>After only</option>
                        <option value="BOTH" ${version.PhotoRequirement === 'BOTH' ? 'selected' : ''}>Before &amp; After</option>
                    </select>
                    <div class="form-text text-xs">Applies to every checklist item in this Template Version.</div>
                </div>
                <div class="mb-3">
                    <label class="form-label text-xs fw-bold mb-1">Summary Sample Text</label>
                    <textarea id="propVersionSummarySample" class="form-control form-control-compact" rows="4" maxlength="2000" ${isReadonlyMode ? 'disabled' : ''}>${version.SummarySampleText || ""}</textarea>
                    <div class="form-text text-xs">Example text shown as the Summary placeholder in the Work Order checklist.</div>
                </div>
                <div class="mb-3 border rounded p-2">
                    <div class="form-check form-switch">
                        <input id="propVersionSummaryRequired" class="form-check-input" type="checkbox" ${version.IsSummaryRequired !== false ? 'checked' : ''} ${isReadonlyMode ? 'disabled' : ''}>
                        <label class="form-check-label text-xs">Version: Require Final Summary</label>
                    </div>
                    <div class="form-text text-xs">If enabled, the Final Summary panel is shown for Work Order and Inspection using this Version.</div>
                </div>
                <div class="mb-3 border rounded p-2">
                    <div class="form-check form-switch">
                        <input id="propVersionFollowUpRequired" class="form-check-input" type="checkbox" ${version.IsFollowUpRequired !== false ? 'checked' : ''} ${isReadonlyMode ? 'disabled' : ''}>
                        <label class="form-check-label text-xs">Version: Enable Follow Up Work Order</label>
                    </div>
                    <div class="form-text text-xs">If enabled, the Follow Up Work Order panel is shown for Work Order and Inspection using this Version.</div>
                </div>
                <div class="mb-3 border rounded p-2">
                    <div class="form-check form-switch mb-2">
                        <input id="propVersionRemark1Required" class="form-check-input" type="checkbox" ${version.IsRemark1Required ? 'checked' : ''} ${isReadonlyMode ? 'disabled' : ''}>
                        <label class="form-check-label text-xs">Version: Enable Remark 1</label>
                    </div>
                    <div id="versionRemark1TextRow" style="${version.IsRemark1Required ? '' : 'display:none;'}">
                        <label class="form-label text-xs">Default Remark 1 Title</label>
                        <input id="propVersionRemark1Text" class="form-control form-control-sm" maxlength="100" value="${version.IsRemark1Required ? (version.Remark1Text || 'Remark') : ''}" ${isReadonlyMode ? 'disabled' : ''}>
                    </div>
                    <div class="form-check form-switch mt-3 mb-2">
                        <input id="propVersionRemark2Required" class="form-check-input" type="checkbox" ${version.IsRemark2Required ? 'checked' : ''} ${isReadonlyMode ? 'disabled' : ''}>
                        <label class="form-check-label text-xs">Version: Enable Remark 2</label>
                    </div>
                    <div id="versionRemark2TextRow" style="${version.IsRemark2Required ? '' : 'display:none;'}">
                        <label class="form-label text-xs">Default Remark 2 Title</label>
                        <input id="propVersionRemark2Text" class="form-control form-control-sm" maxlength="100" value="${version.IsRemark2Required ? (version.Remark2Text || 'Remark') : ''}" ${isReadonlyMode ? 'disabled' : ''}>
                    </div>
                </div>
                <div class="mb-3" id="versionRemarkRequiredGroup">
                    <label class="form-label text-xs fw-bold mb-1">
                        Options Requiring Remark
                    </label>
                    <div id="versionRemarkRequiredOptions" class="d-flex flex-wrap gap-1"></div>
                    <div class="form-text text-xs">
                        Select the default options that require a remark.
                    </div>
                </div>
    `
    if (isNewTemplate) {
        return rightPanelSub;
    }

    rightPanel.innerHTML = `
        <div class="prop-group">
            <div class="prop-group-header">
                ${isNew ? 'New Version' : 'Version Properties'}
            </div>
            <div class="prop-group-body">
                ${rightPanelSub}
            </div>
        </div>
    `;
    showVersionPropertiesEvent(version);
    bindGroupEquipmentDropdown(
        version.GroupEquipment || ""
    );
    refreshTemplateTypeDependentFields(currentTemplate);
}

async function loadTemplateVersions(idTemplate)
{
    const versionsRequestId = ++templateVersionsLoadRequestId;
    ++versionStructureLoadRequestId;

    try {
        const versionContainer = document.querySelector(
            '.template-version-container[data-template-id="' + idTemplate + '"]'
        );
        const templateEntry = Object.values(templateCache.sections || {}).reduce(function(found, section) {
            if (found) return found;
            return Object.values(section.Templates || {}).find(function(node) {
                return node && node.Template &&
                    String(node.Template.RuntimeTemplateID) === String(idTemplate);
            }) || null;
        }, null);
        if (!templateEntry || !templateEntry.Template || !versionContainer)
            return;

        currentTemplate = templateEntry.Template;
        currentVersions = getTemplateVersionNodes(templateEntry);

        if (templateEntry.VersionsLoaded === true || currentVersions.length) {
            setCurrentTemplateVersionList(currentVersions);
            renderTemplateVersions(currentVersions, versionContainer);
            versionContainer.dataset.loaded = "1";
        } else {
            versionContainer.innerHTML = '<div class="text-muted text-xs p-2">Loading versions...</div>';
        }

        showTemplateRootProperties(currentTemplate, null)
            .catch(function(ex) { console.error("Template properties load error:", ex); });

        if (templateEntry.VersionsLoaded === true)
            return;

        const loaded = await ensureTemplateVersionMetadata(templateEntry, idTemplate);
        if (!document.documentElement.contains(versionContainer))
            return;

        renderTemplateVersions(loaded, versionContainer);
        versionContainer.dataset.loaded = "1";

        if (versionsRequestId === templateVersionsLoadRequestId &&
            currentTemplate === templateEntry.Template) {
            setCurrentTemplateVersionList(loaded);
            evaluateDirtyState();
        }
    } catch(ex) {
        if (versionsRequestId !== templateVersionsLoadRequestId) return;
        console.error(ex);
        alert("Failed load versions: " + getPageMethodErrorMessage(ex));
    }
}

function renderTemplateVersions(data,container)
{
    const templateRuntimeID = container.dataset.templateId;
    const sectionId = container.dataset.sectionId;
    const versionItems = Array.isArray(data)
        ? data.filter(function(node) {
            return !!(node && node.VersionInfo && typeof node.VersionInfo === "object");
        })
        : [];

    if (versionItems.length === 0) {
        container.innerHTML = `
            <div class="text-muted text-xs fst-italic p-2">
                No versions
            </div>
        `;
        container.__versionDataById = Object.create(null);
        return;
    }

    // Keep the row data available to delegated menu/drag handlers.
    // This avoids creating multiple event-handler closures for every Version node.
    const versionDataById = Object.create(null);
    const html = versionItems.map(function(versionNode) {
        const version = versionNode.VersionInfo || {};
        const versionId = String(version.RuntimeVersionID);
        const status = String(version.Status || "").trim();
        const normalizedStatus = status.toLowerCase();
        const isActive = normalizedStatus === "active";
        const statusClass = status === "Active"
            ? "badge-status-active"
            : status === "Draft"
                ? "badge-status-draft"
                : "badge-status-inactive";
        const isCurrent = currentVersion &&
            String(version.RuntimeVersionID) === String(currentVersion.RuntimeVersionID);

        versionDataById[versionId] = version;

        return `
            <div
                class="template-version-item ${isCurrent ? "active" : ""} ${isActive ? "active-version-draggable" : ""}"
                data-version-id="${versionId}"
                ${isActive ? 'draggable="true"' : ""}
                onclick="loadVersionStructure(${templateRuntimeID},${version.RuntimeVersionID},this)">
                <div class="d-flex justify-content-between align-items-start">
                    <div class="fw-semibold text-xs"
                         id="versionNode_${sectionId}_${templateRuntimeID}_${version.RuntimeVersionID}">
                        Version ${version.Version || ""}
                        <span class="dirty-placeholder"></span>
                    </div>
                    <div class="d-flex gap-1 align-items-center">
                        <span class="text-muted text-xs">${version.EffectiveDate || ""}</span>
                        <span class="badge-status ${statusClass} px-1 py-0" style="font-size:0.55rem;">
                            ${status}
                        </span>
                        <i class="bi bi-three-dots-vertical text-muted cursor-pointer version-menu-btn"></i>
                    </div>
                </div>
                <div class="text-muted text-xs fst-italic text-truncate">
                    ${version.Remark || "-"}
                </div>
            </div>
        `;
    }).join("");

    // One DOM write instead of inserting each Version separately.
    container.innerHTML = html;
    container.__versionDataById = versionDataById;

    // Bind once per container; subsequent renders only replace its contents/data map.
    if (container.dataset.versionEventsBound === "1")
        return;

    container.dataset.versionEventsBound = "1";

    // Capture phase is required: the Version row has an inline onclick handler.
    // Stop menu clicks before they reach that row handler.
    container.addEventListener("click", function(event) {
        const menuButton = event.target.closest(".version-menu-btn");
        if (!menuButton || !container.contains(menuButton))
            return;

        event.preventDefault();
        event.stopPropagation();

        const node = menuButton.closest(".template-version-item");
        const version = node && container.__versionDataById &&
            container.__versionDataById[String(node.dataset.versionId)];

        if (version)
            showVersionContextMenu(event, version, sectionId, templateRuntimeID);
    }, true);

    container.addEventListener("dragstart", function(event) {
        const node = event.target.closest &&
            event.target.closest(".template-version-item.active-version-draggable");
        if (!node || !container.contains(node))
            return;

        if (!event.dataTransfer) {
            console.warn("[Template Builder] Browser tidak menyediakan dataTransfer untuk drag.");
            return;
        }

        const version = container.__versionDataById &&
            container.__versionDataById[String(node.dataset.versionId)];
        if (!version)
            return;

        event.dataTransfer.effectAllowed = "copy";
        const dragPayload = JSON.stringify({
            sectionId: sectionId,
            templateRuntimeId: templateRuntimeID,
            versionRuntimeId: version.RuntimeVersionID
        });
        event.dataTransfer.setData("application/x-pip-version", dragPayload);
        // Firefox requires a plain-text payload to reliably start native drag operations.
        event.dataTransfer.setData("text/plain", dragPayload);
        node.classList.add("opacity-50");
        console.debug("[Template Builder] Active version drag started", {
            sectionId: sectionId,
            templateRuntimeId: templateRuntimeID,
            versionRuntimeId: version.RuntimeVersionID
        });
    });

    container.addEventListener("dragend", function(event) {
        const node = event.target.closest &&
            event.target.closest(".template-version-item.active-version-draggable");
        if (node)
            node.classList.remove("opacity-50");

        document.querySelectorAll(".template-root-item.border-primary").forEach(function(root) {
            root.classList.remove("border", "border-primary");
        });
    });
}
function normalizeTagList(value)
{
    if (Array.isArray(value))
        return value.map(function(item) { return String(item == null ? "" : item).trim(); })
            .filter(function(item) { return item.length > 0; });

    if (typeof value === "string")
        return value.split(";").map(function(item) { return item.trim(); })
            .filter(function(item) { return item.length > 0; });

    return [];
}

function normalizeVersionStructure(data)
{
    if(!data)
        return;

    //---------------------------------
    // VersionInfo
    //---------------------------------

    data.VersionInfo =
        data.VersionInfo || {};

    data.VersionInfo.GroupEquipment =
        data.VersionInfo.GroupEquipment || "";
    data.VersionInfo.PhotoRequirement = ["NONE", "BEFORE", "AFTER", "BOTH"].includes(data.VersionInfo.PhotoRequirement) ? data.VersionInfo.PhotoRequirement : "BOTH";
    data.VersionInfo.SummarySampleText = data.VersionInfo.SummarySampleText || "";
    data.VersionInfo.IsSummaryRequired = data.VersionInfo.IsSummaryRequired === undefined || data.VersionInfo.IsSummaryRequired === null
        ? true : !(data.VersionInfo.IsSummaryRequired === false || data.VersionInfo.IsSummaryRequired === 0 || data.VersionInfo.IsSummaryRequired === "0" || String(data.VersionInfo.IsSummaryRequired).toLowerCase() === "false");
    data.VersionInfo.IsFollowUpRequired = data.VersionInfo.IsFollowUpRequired === undefined || data.VersionInfo.IsFollowUpRequired === null
        ? true : !(data.VersionInfo.IsFollowUpRequired === false || data.VersionInfo.IsFollowUpRequired === 0 || data.VersionInfo.IsFollowUpRequired === "0" || String(data.VersionInfo.IsFollowUpRequired).toLowerCase() === "false");
    data.VersionInfo.IsRemark1Required = !!data.VersionInfo.IsRemark1Required;
    data.VersionInfo.IsRemark2Required = !!data.VersionInfo.IsRemark2Required;
    data.VersionInfo.Remark1Text = data.VersionInfo.IsRemark1Required ? (data.VersionInfo.Remark1Text || "Remark") : "";
    data.VersionInfo.Remark2Text = data.VersionInfo.IsRemark2Required ? (data.VersionInfo.Remark2Text || "Remark") : "";

    data.VersionInfo.StatusOption =
        normalizeTagList(data.VersionInfo.StatusOption);
    data.VersionInfo.RemarkRequiredOptions = Array.isArray(data.VersionInfo.RemarkRequiredOptions)
        ? data.VersionInfo.RemarkRequiredOptions
        : [];

    //---------------------------------
    // Sections
    //---------------------------------

    data.Sections =
        data.Sections || [];

    data.Sections.forEach(function(section){

        section.Items =
            section.Items || [];

        section.Items.forEach(function(item){

            //---------------------------------
            // Tolerance
            //---------------------------------

            item.UseTolerance =
                !!item.UseTolerance;

            item.MinTolerance =
                item.MinTolerance ?? "";

            item.MaxTolerance =
                item.MaxTolerance ?? "";

            //---------------------------------
            // Model
            //---------------------------------

            item.ModelCode =
                item.ModelCode || "";

            //---------------------------------
            // Option
            //---------------------------------

            item.OptionList =
                normalizeTagList(item.OptionList);
            item.RemarkRequiredOptions = Array.isArray(item.RemarkRequiredOptions)
                ? item.RemarkRequiredOptions
                : [];

            //---------------------------------
            // Group
            //---------------------------------

            item.Groups =
                item.Groups || [];

            // A remark title only has meaning when its corresponding field is enabled.
            item.IsRemark1Required = !!item.IsRemark1Required;
            item.IsRemark2Required = !!item.IsRemark2Required;
            item.IsRemark1Mandatory = !!item.IsRemark1Mandatory;
            item.IsRemark2Mandatory = !!item.IsRemark2Mandatory;
            item.IsUseDefaultRemark1 = !!item.IsUseDefaultRemark1;
            item.IsUseDefaultRemark2 = !!item.IsUseDefaultRemark2;
            if (item.IsUseDefaultRemark1) item.Remark1Text = item.Remark1Text == null ? "" : item.Remark1Text;
            else if (!item.IsRemark1Required) item.Remark1Text = "";
            else item.Remark1Text = item.Remark1Text || data.VersionInfo.Remark1Text || "Remark";
            if (item.IsUseDefaultRemark2) item.Remark2Text = item.Remark2Text == null ? "" : item.Remark2Text;
            else if (!item.IsRemark2Required) item.Remark2Text = "";
            else item.Remark2Text = item.Remark2Text || data.VersionInfo.Remark2Text || "Remark";

        });

    });
}
function getVersionStructureLoadPromise(idVersion)
{
    const key = String(idVersion || "").trim();
    if (!key) return Promise.reject(new Error("Invalid IDVersion."));

    const existing = versionStructureLoadPromises.get(key);
    if (existing) return existing;

    const request = promisifyPageMethod(
        PageMethods.GetVersionStructure,
        key
    ).then(function (result) {
        const data = typeof result === "string"
            ? JSON.parse(result || "{}")
            : result;

        if (!data || typeof data !== "object" ||
            !data.VersionInfo || !Array.isArray(data.Sections)) {
            throw new Error("Invalid Version structure response.");
        }

        normalizeVersionStructure(data);
        data.VersionInfo.GroupEquipment = data.VersionInfo.GroupEquipment || "";
        return data;
    });

    versionStructureLoadPromises.set(key, request);

    // Remove only this request. Failed requests can be retried; successful
    // results are retained by the owning Version node's Structure cache.
    request.then(
        function () {
            if (versionStructureLoadPromises.get(key) === request)
                versionStructureLoadPromises.delete(key);
        },
        function () {
            if (versionStructureLoadPromises.get(key) === request)
                versionStructureLoadPromises.delete(key);
        }
    );

    return request;
}

function startTemplateRootPropertiesLoad(template, version)
{
    // Properties contain unrelated async lookups (metadata/assignments). Start them
    // immediately, but never make the checklist renderer wait for those lookups.
    try {
        const task = showTemplateRootProperties(template, version);
        if (task && typeof task.catch === "function") {
            task.catch(function (error) {
                console.warn("Template Properties background load failed:", error);
            });
        }
    } catch (error) {
        console.warn("Template Properties could not be started:", error);
    }
}
async function loadVersionStructure(templateId, versionId, el)
{
    const loadRequestId = ++versionStructureLoadRequestId;
    try
    {
        if(el) {
            document.querySelectorAll('.version-node.active')
                .forEach(x => x.classList.remove('active'));

            document.querySelectorAll('.template-version-item.active')
                .forEach(x => x.classList.remove('active'));

            el.classList.add('active');
        }

        //--------------------------------
        // FIND TEMPLATE FROM CLICKED NODE
        //--------------------------------

        const container =
            el?.closest('.template-version-container');

        const sectionId =
            container?.dataset.sectionId;

        if(!sectionId) {
            console.error(
                "Section ID tidak ditemukan pada version container",
                { templateId, versionId, el }
            );
            return;
        }

        const templateNode =
            getTemplateCache(sectionId, templateId);

        if(!templateNode) {
            console.error(
                "Template tidak ditemukan di cache",
                { sectionId, templateId, versionId }
            );
            return;
        }

        //--------------------------------
        // SET CURRENT TEMPLATE
        //--------------------------------

        currentTemplate = templateNode.Template;

        currentVersions = getTemplateVersionNodes(templateNode);

        const versionNode =
            currentVersions.find(
                x =>
                    x.VersionInfo &&
                    String(x.VersionInfo.RuntimeVersionID) === String(versionId)
            );

        if(!versionNode) {
            console.error(
                "Version tidak ditemukan",
                {
                    sectionId,
                    templateId,
                    versionId,
                    availableVersions: currentVersions.map(
                        x => x.VersionInfo && x.VersionInfo.RuntimeVersionID
                    )
                }
            );
            return;
        }

        const idVersion =
            versionNode.VersionInfo.RuntimeVersionID;

        currentVersion = versionNode.VersionInfo;

        //--------------------------------
        // RESET READONLY FOR TARGET VERSION
        //--------------------------------

        isReadonlyMode =
            Number(versionNode.VersionInfo.IDVersion) > 0 &&
            String(versionNode.VersionInfo.Status).toLowerCase() !== 'draft';

        //--------------------------------
        // CACHE
        //--------------------------------

        const cache = getVersionCache(
            sectionId,
            templateId,
            idVersion
        );

        if(!cache) {
            console.error(
                "Version cache tidak ditemukan",
                { sectionId, templateId, idVersion }
            );
            return;
        }

        //--------------------------------
        // CACHE STRUCTURE
        //--------------------------------

        const rawCachedStructure =
            versionNode.Structure || cache.Structure;
        const cachedStructure =
            rawCachedStructure &&
            typeof rawCachedStructure === "object" &&
            !Array.isArray(rawCachedStructure)
                ? rawCachedStructure
                : null;

        if(cachedStructure)
        {
            versionNode.Structure = cachedStructure;

            const structureToRender = cachedStructure;
            if (!structureToRender.VersionInfo)
                structureToRender.VersionInfo = versionNode.VersionInfo;
            if (!Array.isArray(structureToRender.Sections))
                structureToRender.Sections = [];

            versionNode.Structure = structureToRender;
            currentVersionData = structureToRender;
            currentVersion = structureToRender.VersionInfo;

            startTemplateRootPropertiesLoad(currentTemplate, currentVersion);

            if (loadRequestId !== versionStructureLoadRequestId) return;
            renderVersionStructure(structureToRender);
            switchMobileTab('builder');
            return;
        }

        //--------------------------------
        // DRAFT
        //--------------------------------

        if(Number(versionNode.VersionInfo.IDVersion) === 0)
        {
            currentVersionData = {
                VersionInfo: versionNode.VersionInfo,
                Sections: []
            };

            versionNode.Structure = currentVersionData;
            cache.Info = versionNode.VersionInfo;
            cache.Structure = currentVersionData;

            startTemplateRootPropertiesLoad(currentTemplate, currentVersion);

            if (loadRequestId !== versionStructureLoadRequestId) return;
            renderVersionStructure(currentVersionData, true);
            switchMobileTab('builder');
            return;
        }

        //--------------------------------
        // LOAD DB
        //--------------------------------

        showLoading();

        const res = await getVersionStructureLoadPromise(
            versionNode.VersionInfo.IDVersion
        );

        //--------------------------------
        // SAVE CACHE
        //--------------------------------
        // Cache a successful response even if the user has already navigated
        // elsewhere. Returning to this Version can then render without a
        // second server request.
        cache.Info = res.VersionInfo;
        cache.Structure = res;

        // A recovered draft may contain unsaved Version metadata even when its
        // checklist Structure was not cached. Keep those dirty fields while
        // refreshing the persisted structure from the server.
        const previousVersionInfo = versionNode.VersionInfo || {};
        const hasDirtyVersionInfo = !!previousVersionInfo.Dirty;
        const mergedVersionInfo = Object.assign({}, res.VersionInfo || {}, hasDirtyVersionInfo
            ? previousVersionInfo : {});
        if (previousVersionInfo.RuntimeVersionID != null)
            mergedVersionInfo.RuntimeVersionID = previousVersionInfo.RuntimeVersionID;
        versionNode.VersionInfo = mergedVersionInfo;
        res.VersionInfo = mergedVersionInfo;
        versionNode.Structure = res;

        // Only the latest click may change the active editor state.
        if (loadRequestId !== versionStructureLoadRequestId) return;

        //--------------------------------
        // CURRENT
        //--------------------------------

        currentVersion = res.VersionInfo;
        currentVersionData = res;

        //--------------------------------
        // REFRESH RIGHT PANEL
        //--------------------------------

        isReadonlyMode =
            String(currentVersion.Status).toLowerCase() !== 'draft';

        startTemplateRootPropertiesLoad(currentTemplate, currentVersion);

        if (loadRequestId !== versionStructureLoadRequestId) return;
        renderVersionStructure(res);
        switchMobileTab('builder');
    }
    catch(ex)
    {
        if (loadRequestId !== versionStructureLoadRequestId) return;
        console.error("loadVersionStructure error:", ex);
        alert('Failed load version. ' + getPageMethodErrorMessage(ex));
    }
    finally
    {
        if (loadRequestId === versionStructureLoadRequestId) hideLoading();
    }
}

function captureOriginalState() {
    originalStateJson =
        JSON.stringify(getCurrentVersionState());
    isDirty = false;
    // updateDirtyIndicator();
}
function evaluateDirtyIcon()
{
    Object.entries(
        templateCache.sections
    )
    .forEach(([sectionID,secCache])=>
    {
        //---------------------------------
        // Section
        //---------------------------------

        let node=
            document.getElementById(
                "rootHeader_"+
                sectionID
            );

        setDirtyIcon(
            node,
            secCache.Dirty
        );

        //---------------------------------
        // Template
        //---------------------------------

        Object.values(
            secCache.Templates
        )
        .forEach(tpl=>
        {
            const runtimeTemplateID=
                tpl.Template
                .RuntimeTemplateID;

            node=
                document.getElementById(
                    "templateNode_"+
                    sectionID+
                    "_"+
                    runtimeTemplateID
                );

            setDirtyIcon(
                node,
                tpl.Template
                .Dirty
            );

            //---------------------------------
            // Version
            //---------------------------------

            Object.values(
                tpl.Versions
            )
            .forEach(ver=>
            {
                const runtimeVersionID=
                    ver.VersionInfo
                    .RuntimeVersionID;

                node=
                    document.getElementById(
                        "versionNode_"+
                        sectionID+
                        "_"+
                        runtimeTemplateID+
                        "_"+
                        runtimeVersionID
                    );
                setDirtyIcon(
                    node,
                    ver.VersionInfo
                    .Dirty
                );
            });

        });

    });

}
function setDirtyIcon(node,dirty)
{
    if(!node)
        return;

    const holder =
        node.querySelector(
            ".dirty-placeholder"
        );

    if(!holder)
        return;

    holder.textContent =
        dirty
        ?
        "●"
        :
        "";
}
function evaluateDirtyState()
{
    let dirty = false;

    Object.values(templateCache.sections)
    .forEach(sec =>
    {
        let secDirty = false;

        Object.values(sec.Templates || {})
        .forEach(tpl =>
        {
            if (!tpl || !tpl.Template)
                return;

            let tplDirty = !!tpl.Template.MetadataDirty || !!tpl.Template.TemplateNameDirty;

            getTemplateVersionNodes(tpl).forEach(ver =>
            {
                if (ver.VersionInfo && ver.VersionInfo.Dirty)
                    tplDirty = true;
                if (ver.Structure && ver.Structure.VersionInfo && ver.Structure.VersionInfo.Dirty)
                    tplDirty = true;
            });

            tpl.Template.Dirty = tplDirty;

            if(tplDirty)
            {
                dirty = true;
                secDirty = true;
            }
        });

        sec.Dirty = secDirty;
    });

    const hasPendingDeletes = !!(templateCache.deleted &&
        ((templateCache.deleted.templates || []).length || (templateCache.deleted.versions || []).length));
    if (hasPendingDeletes) dirty = true;

    templateCache.Dirty = dirty;

    updatePageTitle();

    refreshDirtyUI();
    if (dirty) scheduleTemplateSessionDraftSave();
}
function getCurrentVersionState() {

    const result = {

        Version: {
            RuntimeVersionID: currentVersion?.RuntimeVersionID || 0,
            IDVersion: currentVersion?.IDVersion || 0,
            Version: currentVersion?.Version || '',
            EffectiveDate:
                document.getElementById('txtEffectiveDate')?.value || '',
            Remark:
                document.getElementById('txtVersionRemark')?.value || '',
            OptionList:
                versionTagManager
                    ? versionTagManager.tags
                    : []
        },

        Sections: []
    };

    const sectionEls =
        document.querySelectorAll('#sectionsContainer .section-box');

    sectionEls.forEach((sectionEl, sIndex) => {

        const sectionObj = {

            IDSection:
                parseInt(sectionEl.dataset.sectionId || 0),
            RuntimeSectionID:
                parseInt(sectionEl.dataset.id || 0),

            DisplayOrder:
                sIndex + 1,

            SectionName:
                sectionEl.querySelector('.editable-text')
                    ?.value
                    ?.trim() || '',

            Items: []
        };

        const itemEls =
            sectionEl.querySelectorAll('.item-row');

        itemEls.forEach((itemEl, iIndex) => {

            const itemObj = {

                IDItem:
                    parseInt(itemEl.dataset.itemId || 0),
                RuntimeItemID:
                    parseInt(itemEl.dataset.id || 0),

                DisplayOrder:
                    iIndex + 1,

                ItemName:
                    itemEl.querySelector('.editable-text')
                        ?.value
                        ?.trim() || '',

                ItemType:
                    itemEl.dataset.itemType || 'INPUT',

                Unit:
                    itemEl.querySelector('.table-inline-input')
                        ?.value
                        ?.trim() || '',

                IsRequiredValue:
                    itemEl.dataset.reqValue === '1',

                IsRequiredRemark:
                    itemEl.dataset.reqRemark === '1',

                UseVersionOption:
                    itemEl.dataset.useVersionOption === '1',

                OptionList:
                    [],

                Groups:
                    []
            };

            // OPTION TAGS
            if (itemEl._tagManager) {

                itemObj.OptionList =
                    [...itemEl._tagManager.tags];
            }

            const modelItem = findItemById(Number(itemEl.dataset.id));
            if (modelItem && modelItem.ItemType === 'REPEAT') {
                itemObj.Repeat = JSON.parse(JSON.stringify(modelItem.Repeat || {}));
                itemObj.RepeatFields = JSON.parse(JSON.stringify(modelItem.RepeatFields || []));
            }

            // GROUPS
            if (itemEl._groupData) {

                itemObj.Groups =
                    JSON.parse(
                        JSON.stringify(itemEl._groupData)
                    );
            }

            sectionObj.Items.push(itemObj);
        });

        result.Sections.push(sectionObj);
    });

    return result;
}
function showItemProperties(itemData)
{
    const panel =
        document.querySelector(
            '#panel-properties .panel-content'
        );

    if (!panel)
        return;

    // Clean legacy titles on editable drafts even when the user does not toggle the checkbox.
    let clearedUnusedRemarkTitle = false;
    if (!isReadonlyMode && !itemData.IsUseDefaultRemark1 && !itemData.IsRemark1Required && String(itemData.Remark1Text || "").trim() !== "") {
        itemData.Remark1Text = "";
        clearedUnusedRemarkTitle = true;
    }
    if (!isReadonlyMode && !itemData.IsUseDefaultRemark2 && !itemData.IsRemark2Required && String(itemData.Remark2Text || "").trim() !== "") {
        itemData.Remark2Text = "";
        clearedUnusedRemarkTitle = true;
    }
    if (clearedUnusedRemarkTitle) markCurrentVersionDirty();

    const itemType =
        itemData.ItemType || 'INPUT';

    // OPTION stores its selected label in Value. It supports mandatory selection;
    // only a measurement unit is not applicable.
    if (itemType === 'OPTION' || itemType === 'TIME') {
        itemData.Unit = '';
    }

    panel.innerHTML =
    `
        <!-- ===================================== -->
        <!-- GENERAL -->
        <!-- ===================================== -->

        <div class="prop-group">

            <div class="prop-group-header">
                ${itemData.IDItem === 0 ? "New Item" : "Item Properties"}
            </div>

            <div class="prop-group-body">

                <div class="mb-2">

                    <label class="form-label text-xs fw-bold mb-1">
                        Item Name
                    </label>

                    <input
                        id="propItemName" data-field="ItemName"
                        class="form-control form-control-compact"
                        type="text"
                        value="${escapeHtml(itemData.ItemName || '')}"
                        ${isReadonlyMode ? 'disabled' : ''} maxlength="${dbLength.ItemName}"
                    />

                </div>

                <div class="row g-2 mb-2">

                    <div class="col-7">

                        <label class="form-label text-xs fw-bold mb-1">
                            Item Type
                        </label>

                        <select
                            id="propItemType"
                            class="form-select form-select-compact rounded"
                            ${isReadonlyMode ? 'disabled' : ''}
                        >
                            <option value="INPUT">
                                INPUT 
                            </option>

                            <option value="OPTION">
                                OPTION
                            </option>

                            <option value="RANGE">
                                RANGE
                            </option>

                            <option value="REPEAT">REPEAT</option>
                            <option value="GROUP" disabled>GROUP (Legacy)</option>

                            <option value="TEXT">
                                TEXT
                            </option>
                            <option value="TIME">
                                TIME (HH:mm)
                            </option>
                        </select>

                    </div>

                    <div class="col-5" id="rowUnit" style="${itemType === 'TEXT' || itemType === 'TIME' || itemType === 'GROUP' || itemType === 'REPEAT' ? 'display:none;' : ''}">

                        <label class="form-label text-xs fw-bold mb-1">
                            Unit <span class="text-muted fw-normal">(optional)</span>
                        </label>

                        <input
                            id="propUnit" data-field="Unit"
                            class="form-control form-control-compact"
                            type="text"
                            value="${escapeHtml(itemData.Unit || '')}"
                            ${isReadonlyMode ? 'disabled' : ''} maxlength="${dbLength.Unit}"
                        />

                    </div>

                </div>

                <div class="form-check form-switch mb-2" id="rowShowUnitInRange" style="${itemType === 'RANGE' ? '' : 'display:none;'}">
                    <input type="checkbox" class="form-check-input" id="propShowUnitInRange" ${itemData.ShowUnitInRange ? 'checked' : ''} ${isReadonlyMode ? 'disabled' : ''}>
                    <label class="form-check-label small" for="propShowUnitInRange">Show unit in reference range</label>
                </div>

                <div class="row g-2 mb-2" id="rowModel">
                    <div class="col-12">
                    <label class="form-label text-xs fw-bold mb-1">
                        Model
                    </label>
                    <select
                        id="propModelCode"
                        class="form-select form-select-compact rounded"
                        ${isReadonlyMode ? "disabled" : ""}
                    >
                    </select>
                    </div>
                </div>

                <div class="form-check form-switch mb-2">
                    <input
                        id="propMandatoryValue"
                        class="form-check-input"
                        type="checkbox"
                        ${itemData.IsValueRequired ? 'checked' : ''}
                        ${isReadonlyMode ? 'disabled' : ''}
                    >

                    <label class="form-check-label text-xs">
                        Value Required
                    </label>
                </div>

                <div id="repeatCalculateVarMtdWrap" class="form-check form-switch mb-2" style="${itemType === 'REPEAT' ? '' : 'display:none;'}">
                    <input id="repeatCalculateVarMtd" class="form-check-input" type="checkbox"
                        ${itemData.Repeat && itemData.Repeat.IsCalculateVarMtd ? 'checked' : ''} ${isReadonlyMode ? 'disabled' : ''}>
                    <label class="form-check-label text-xs" for="repeatCalculateVarMtd">Calculate Variance &amp; MTD</label>
                    <div class="form-text">Requires exactly 2 child fields of the same type: NUMBER or TIME. Field 1 = Start; Field 2 = Stop.</div>
                </div>
                <div id="repeatVarianceFactorWrap" class="ms-4 mb-2" style="display:none;">
                    <label class="form-label text-xs mb-1" for="repeatVarianceFactor">Multiplier for additional value (NUMBER only)</label>
                    <div class="input-group input-group-sm" style="max-width:260px;">
                        <input id="repeatVarianceFactor" class="form-control" type="number" min="0.000001" max="999999999999.999999" step="0.000001" value="1" ${isReadonlyMode ? 'disabled' : ''}>
                        <span class="input-group-text">×</span>
                    </div>
                    <label class="form-label text-xs mb-1 mt-2" for="repeatVarianceFactorLabel">Third textbox label (optional)</label>
                    <input id="repeatVarianceFactorLabel" class="form-control form-control-sm" type="text" maxlength="100"
                        placeholder="e.g. KWH/DAY" value="" ${isReadonlyMode ? 'disabled' : ''} style="max-width:260px;">
                    <div class="form-text">VAR and MTD stay as (Stop − Start). The third value is VAR × multiplier and appears only when its label is filled.</div>
                </div>

                <div class="form-check form-switch mb-2" style="${currentVersion && currentVersion.IsRemark1Required ? '' : 'display:none;'}">
                    <input id="chkUseDefaultRemark1" class="form-check-input" type="checkbox"
                        ${itemData.IsUseDefaultRemark1 ? 'checked' : ''} ${isReadonlyMode ? 'disabled' : ''}>
                    <label class="form-check-label text-xs">Use Version Default Remark 1</label>
                </div>
                <div id="groupRemark1Local" style="${currentVersion && currentVersion.IsRemark1Required && !itemData.IsUseDefaultRemark1 ? '' : 'display:none;'}">
                    <div class="form-check form-switch mb-2">
                        <input id="propMandatoryRemark1" class="form-check-input" type="checkbox"
                            ${itemData.IsRemark1Required ? 'checked' : ''} ${isReadonlyMode ? 'disabled' : ''}>
                        <label class="form-check-label text-xs">Show Remark 1</label>
                    </div>
                    <div class="mb-2" id="rowRemark1Title" style="${itemData.IsRemark1Required ? '' : 'display:none;'}">
                        <label class="form-label text-xs">Remark 1 Title</label>
                        <input id="propRemark1Text" class="form-control form-control-sm" maxlength="100"
                            value="${itemData.IsRemark1Required ? (itemData.Remark1Text || (currentVersion && currentVersion.Remark1Text) || 'Remark') : ''}" ${isReadonlyMode ? 'disabled' : ''}>
                    </div>
                </div>
                <div class="form-check form-switch mb-2" id="rowRemark1Mandatory" style="${currentVersion && currentVersion.IsRemark1Required && (itemData.IsUseDefaultRemark1 || itemData.IsRemark1Required) ? '' : 'display:none;'}">
                    <input id="propRemark1Mandatory" class="form-check-input" type="checkbox" ${itemData.IsRemark1Mandatory ? 'checked' : ''} ${isReadonlyMode ? 'disabled' : ''}>
                    <label class="form-check-label text-xs">Remark 1 Mandatory</label>
                </div>
                <div class="form-check form-switch mb-2" style="${currentVersion && currentVersion.IsRemark2Required ? '' : 'display:none;'}">
                    <input id="chkUseDefaultRemark2" class="form-check-input" type="checkbox"
                        ${itemData.IsUseDefaultRemark2 ? 'checked' : ''} ${isReadonlyMode ? 'disabled' : ''}>
                    <label class="form-check-label text-xs">Use Version Default Remark 2</label>
                </div>
                <div id="groupRemark2Local" style="${currentVersion && currentVersion.IsRemark2Required && !itemData.IsUseDefaultRemark2 ? '' : 'display:none;'}">
                    <div class="form-check form-switch mb-2">
                        <input id="propMandatoryRemark2" class="form-check-input" type="checkbox"
                            ${itemData.IsRemark2Required ? 'checked' : ''} ${isReadonlyMode ? 'disabled' : ''}>
                        <label class="form-check-label text-xs">Show Remark 2</label>
                    </div>
                    <div class="mb-2" id="rowRemark2Title" style="${itemData.IsRemark2Required ? '' : 'display:none;'}">
                        <label class="form-label text-xs">Remark 2 Title</label>
                        <input id="propRemark2Text" class="form-control form-control-sm" maxlength="100"
                            value="${itemData.IsRemark2Required ? (itemData.Remark2Text || (currentVersion && currentVersion.Remark2Text) || 'Remark') : ''}" ${isReadonlyMode ? 'disabled' : ''}>
                    </div>
                </div>
                <div class="form-check form-switch mb-2" id="rowRemark2Mandatory" style="${currentVersion && currentVersion.IsRemark2Required && (itemData.IsUseDefaultRemark2 || itemData.IsRemark2Required) ? '' : 'display:none;'}">
                    <input id="propRemark2Mandatory" class="form-check-input" type="checkbox" ${itemData.IsRemark2Mandatory ? 'checked' : ''} ${isReadonlyMode ? 'disabled' : ''}>
                    <label class="form-check-label text-xs">Remark 2 Mandatory</label>
                </div>
                <div class="form-check form-switch mb-2" id="divUseDefaultOption"
                     style="${Array.isArray(currentVersion?.StatusOption) && currentVersion.StatusOption.some(option => String(option || "").trim() !== "") ? "" : "display:none;"}">
                    <input id="chkUseDefaultOption"
                           type="checkbox"
                           class="form-check-input"
                           ${itemData.UseDefaultOption ? 'checked' : ''} ${isReadonlyMode ? 'disabled' : ''}>
                    <label class="form-check-label text-xs">
                        Use Version Default Option
                    </label>
                </div>
                <div class="form-check form-switch mb-2" id="rowUseTolerance" 
                style="
                display:
                ${
                    (
                        itemType=="INPUT" ||
                        itemType=="RANGE"
                    )
                    ? "block"
                    : "none"
                }">
                    <input id="chkUseTolerance"
                           type="checkbox"
                           class="form-check-input"
                           ${itemData.UseTolerance ? 'checked' : ''} ${isReadonlyMode ? 'disabled' : ''}>
                    <label class="form-check-label text-xs">
                        Use Tolerance
                    </label>
                </div>

            </div>

        </div>

        <!-- ===================================== -->
        <!-- RANGE -->
        <!-- ===================================== -->
        <div
            id="rangeProperties"
            class="prop-group"
            style="
                display:
                ${(itemType === 'RANGE' || itemType === 'INPUT')
                    ? 'block'
                    : 'none'}
            "
        >

            <div class="prop-group-header">
                Input / Range Limits
            </div>

            <div class="prop-group-body">

                <div class="row g-2">

                    <div class="col-6" id="rowMinValue">

                        <label class="form-label text-xs">
                            Min
                        </label>

                        <input
                            id="propMinValue" data-field="MinValue"
                            class="form-control form-control-compact"
                            type="number"
                            value="${itemData.MinValue || ''}"
                            ${isReadonlyMode ? 'disabled' : ''}
                        />

                    </div>

                    <div class="col-6" id="rowMaxValue">

                        <label class="form-label text-xs">
                            Max
                        </label>

                        <input
                            id="propMaxValue" data-field="MaxValue"
                            class="form-control form-control-compact"
                            type="number"
                            value="${itemData.MaxValue || ''}"
                            ${isReadonlyMode ? 'disabled' : ''}
                        />

                    </div>

                </div>

            </div>

        </div>
        <div
            id="toleranceProperties"
            class="prop-group"
            style="
            display:
            ${
                itemData.UseTolerance &&
                (
                    itemType=="INPUT" ||
                    itemType=="RANGE"
                )
                ? "block"
                : "none"
            }
            ">
            <div class="prop-group-header">
                Tolerance Configuration
            </div>
            <div class="prop-group-body">
                <div class="row g-2">
                    <div class="col-6" id="rowMinTolerance">
                        <label class="form-label text-xs">
                            Min Tolerance
                        </label>
                        <input
                            id="propMinTolerance"
                            class="form-control form-control-compact"
                            type="number"
                            value="${itemData.MinTolerance ?? ""}"
                            ${isReadonlyMode ? "disabled" : ""}
                        >
                    </div>
                    <div class="col-6" id="rowMaxTolerance">
                        <label class="form-label text-xs">
                            Max Tolerance
                        </label>
                        <input
                            id="propMaxTolerance"
                            class="form-control form-control-compact"
                            type="number"
                            value="${itemData.MaxTolerance ?? ""}"
                            ${isReadonlyMode ? "disabled" : ""}
                        >
                    </div>
                </div>
            </div>
        </div>

        <!-- ===================================== -->
        <!-- OPTION -->
        <!-- ===================================== -->

        <div
            id="optionProperties"
            class="prop-group"
            style="display: ${itemType === 'OPTION' ? 'block' : 'none'}">
            <div class="prop-group-header">
                OPTION List
            </div>
            <div class="prop-group-body">
                <div id="propTagsContainer" class="tag-input-container"></div>
            </div>
        </div>

        <div
            id="itemRemarkRequiredGroup"
            class="prop-group"
            style="display: ${itemType === 'OPTION' ? 'block' : 'none'}">
            <div class="prop-group-header">
                Options Requiring Remark
            </div>
            <div class="prop-group-body">
                <div id="itemRemarkRequiredOptions" class="d-flex flex-wrap gap-1"></div>
                <div id="itemRemarkRequiredHint" class="form-text text-xs">
                    Select custom options that require a remark.
                </div>
            </div>
        </div>


        <!-- ===================================== -->
        <!-- NATIVE REPEAT -->
        <!-- ===================================== -->
        <div id="repeatProperties" class="prop-group" style="display:${itemType === 'REPEAT' ? 'block' : 'none'}">
            <div class="prop-group-header">REPEAT Configuration</div>
            <div class="prop-group-body">
                <div class="row g-2 mb-2" id="repeatLayoutConfig">
                    <div class="col-6"><label class="form-label text-xs">Mode</label><select id="repeatMode" class="form-select form-select-sm"><option value="FIELDS">FIELDS · one record</option><option value="OBJECTS">OBJECTS · repeated objects</option></select></div>
                    <div class="col-6"><label class="form-label text-xs">Columns per row</label><input id="repeatColumnCount" type="number" min="1" max="6" class="form-control form-control-sm" value="3"></div>
                </div>
                <div id="repeatObjectConfig" class="row g-2 mb-2">
                    <div class="col-6"><label class="form-label text-xs">Object label</label><input id="repeatObjectLabel" class="form-control form-control-sm" value="Object"></div>
                    <div class="col-6"><label class="form-label text-xs">Count mode</label><select id="repeatCountMode" class="form-select form-select-sm"><option value="FLEX">Flexible</option><option value="FIXED">Fixed</option></select></div>
                    <div class="col-4"><label class="form-text">Fixed count</label><input id="repeatFixedCount" type="number" min="1" class="form-control form-control-sm"></div>
                    <div class="col-4"><label class="form-text">Min count</label><input id="repeatMinCount" type="number" min="0" class="form-control form-control-sm"></div>
                    <div class="col-4"><label class="form-text">Max count</label><input id="repeatMaxCount" type="number" min="1" class="form-control form-control-sm"></div>
                </div>
                <div class="repeat-fields-toolbar">
                    <div>
                        <div class="small fw-semibold">Child fields</div>
                        <div class="form-text mt-1">Define the fields that staff will fill in for each repeat record.</div>
                    </div>
                    <button type="button" id="addRepeatFieldBtn" class="btn btn-sm btn-outline-primary" ${isReadonlyMode ? 'disabled' : ''}><i class="bi bi-plus-lg me-1"></i>Add field</button>
                </div>
                <div id="repeatFieldsHost"></div>
                <div class="form-text">Supported child types: NUMBER, RANGE, OPTION, TEXT, TIME (HH:mm). Each field has a stable Field Key. Nested REPEAT is not allowed.</div>
            </div>
        </div>

        <!-- ===================================== -->
        <!-- GROUP -->
        <!-- ===================================== -->

        <div
            id="groupProperties"
            class="prop-group"
            style="
                display:
                ${itemType === 'GROUP'
                    ? 'block'
                    : 'none'}
            "
        >

            <div class="prop-group-header d-flex justify-content-between align-items-center">

                GROUP Configuration

                <button type="button" id="addGroupBtn" class="btn btn-sm py-0 px-1 border ${isReadonlyMode ? 'd-none' : ''}">
                    <i class="bi bi-plus"></i>
                </button>

            </div>

            <div class="prop-group-body p-0">

                <table
                    class="table table-sm table-bordered m-0"
                    style="font-size:0.7rem;">

                    <thead class="table-light">

                        <tr>
                            ${
                                !isReadonlyMode ?
                                `<th style="width:28px;" ></th>`
                                : ``
                            }
                            <th style="width:35%;">
                                Name
                            </th>

                            <th style="width:45px;">
                                L1
                            </th>
                            <th style="width:45px;">
                                L2
                            </th>
                            <th style="width:45px;">
                                L3
                            </th>

                            <th style="width:70px;">Unit</th>
                            <th style="width:28px"></th>

                        </tr>

                    </thead>

                    <tbody id="groupConfigBody"></tbody>

                </table>

            </div>

        </div>
    `;

    // =========================================
    // SET SELECTED TYPE
    // =========================================

    const typeSelect =
        document.getElementById(
            'propItemType'
        );

    if (typeSelect)
    {
        typeSelect.value =
            itemType;
    }
    if (
        itemType == "INPUT" ||
        itemType == "RANGE"
    )
    {
        bindModelDropdown(
            itemData.ModelCode
        );
    }
    // =========================================
    // OPTION TAGS
    // =========================================

    if (itemType === 'OPTION')
    {
        itemData.RemarkRequiredOptions =
            Array.isArray(itemData.RemarkRequiredOptions)
                ? itemData.RemarkRequiredOptions
                : [];
        initItemOptionTagManager(itemData.OptionList || [], itemData);
        refreshItemRemarkRequiredOptions(itemData);
    }

    // =========================================
    // GROUPS
    // =========================================

    if (itemType === 'GROUP')
    {
        groupData =
            itemData.Groups || [];

        renderGroupTable();
    }
    if (itemType === 'REPEAT') renderRepeatEditor(itemData);

    const txtName =
        document.getElementById(
            'propItemName'
        );

    // =========================================
    // TYPE CHANGE
    // =========================================

    if (typeSelect)
    {
        typeSelect.addEventListener(
            'change',
            async function ()
            {
                let previousValue = itemData.ItemType;
                if (itemData.ItemType == "GROUP" && itemData.ItemType != this.value) {
                    let result = await showConfirmation({
                                        title: 'Change Item Type',
                                        message: 'Are you sure want to change ?',
                                        yesText: 'Yes',
                                        cancelText: 'No'
                                    })

                    if (!result) {
                        this.value = previousValue;
                        return false;
                    }
                }

                itemData.ItemType =
                    this.value;
                if (this.value === "REPEAT") itemData.Groups = [];
                $("#rowUseTolerance").toggle(
                    this.value === "INPUT" ||
                    this.value === "RANGE"
                );

                $("#toleranceProperties").toggle(
                    itemData.UseTolerance &&
                    (
                        this.value === "INPUT" ||
                        this.value === "RANGE"
                    )
                );

                if(
                    this.value != "INPUT" &&
                    this.value != "RANGE"
                )
                {
                    itemData.UseTolerance = false;
                    itemData.ModelCode = "";
                    itemData.MinTolerance = "";
                    itemData.MaxTolerance = "";
                }

                if(this.value == "GROUP" || this.value == "REPEAT" || this.value == "TEXT" || this.value == "OPTION" || this.value == "TIME")
                {
                    itemData.Unit = "";
                }
                 $("#rowUnit").toggle(
                    this.value !== "GROUP" &&
                    this.value !== "REPEAT" &&
                    this.value !== "TEXT" &&
                    this.value !== "TIME"
                );
                $("#propUnit").prop("disabled", isReadonlyMode || this.value === "OPTION").val(itemData.Unit || "");
                $("#rowShowUnitInRange").toggle(this.value === "RANGE");
                if (this.value !== "RANGE") itemData.ShowUnitInRange = false;
                $("#propShowUnitInRange").prop("checked", !!itemData.ShowUnitInRange);
                $("#propMandatoryValue").prop("disabled", isReadonlyMode).prop("checked", !!itemData.IsValueRequired);

                if(this.value == "OPTION")
                {
                    itemData.MinValue = "";
                    itemData.MaxValue = "";
                }                
                const lbl =
                    currentSelectedItem.querySelector(
                        '.item-label-text'
                    );

                if (lbl)
                {
                    // Bootstrap tooltip
                    lbl.setAttribute(
                        'data-bs-original-title',
                        txtName.value + ' (' + this.value + ')'
                    );

                    const tooltip =
                        bootstrap.Tooltip.getInstance(lbl);

                    if (tooltip)
                    {
                        tooltip.dispose();
                        new bootstrap.Tooltip(lbl);
                    }
                }


                showItemProperties(
                    itemData
                );

                // if(
                //     this.value != "INPUT" &&
                //     this.value != "RANGE"
                // )
                // {
                //     itemData.UseTolerance = false;
                //     itemData.ModelCode = "";
                //     itemData.MinTolerance = "";
                //     itemData.MaxTolerance = "";
                // }
                syncItemTypeBadge(itemData);

                markCurrentVersionDirty();
                switchMobileTab('properties');
            }
        );
    }

    // =========================================
    // NAME SYNC
    // =========================================

    if (txtName)
    {
        txtName.addEventListener('input', function ()
        {
            itemData.ItemName = this.value;

            if (currentSelectedItem)
            {
                const lbl =
                    currentSelectedItem.querySelector(
                        '.item-label-text'
                    );

                if (lbl)
                {
                    lbl.textContent = this.value;
                    lbl.title = this.value;

                    // Bootstrap tooltip
                    lbl.setAttribute(
                        'data-bs-original-title',
                        this.value + ' (' + typeSelect.value + ')'
                    );

                    const tooltip =
                        bootstrap.Tooltip.getInstance(lbl);

                    if (tooltip)
                    {
                        tooltip.dispose();
                        new bootstrap.Tooltip(lbl);
                    }
                }
            }
            //evaluateDirtyState();
            markCurrentVersionDirty();
        });

    }

    const showUnitInRange = document.getElementById('propShowUnitInRange');
    if (showUnitInRange) {
        showUnitInRange.addEventListener('change', function () {
            itemData.ShowUnitInRange = this.checked;
            markCurrentVersionDirty();
        });
    }

    const txtUnit =
        document.getElementById(
            'propUnit'
        );
    if (txtUnit)
    {
        txtUnit.addEventListener('input', function ()
        {
            if (itemData.ItemType === "OPTION") {
                itemData.Unit = "";
                this.value = "";
                return;
            }
            itemData.Unit = this.value;

            if (currentSelectedItem)
            {
                const lbl = currentSelectedItem.querySelectorAll('.text-muted')[1];
                if (lbl)
                {
                    lbl.textContent = this.value;
                }
            }
            //evaluateDirtyState();
            markCurrentVersionDirty();
        });

        // txtName.addEventListener('input',function(){
        //     itemData.ItemName= this.value;
        //     if(currentSelectedItem){
        //         const lbl = currentSelectedItem.querySelector('.item-label-text');
        //         if(lbl){
        //             lbl.textContent=this.value;
        //             lbl.title=this.value;
        //         }
        //     }
        //     markDirty();
        // });
    }

    // const txtUnit =
    //     document.getElementById(
    //         "propUnit"
    //     );

    // if(txtUnit)
    // {
    //     txtUnit.addEventListener(
    //         "input",
    //         function()
    //         {
    //             itemData.Unit =
    //                 this.value;

    //             markDirty();
    //         }
    //     );
    // }
    const txtMinValue =
        document.getElementById(
            "propMinValue"
        );

    if(txtMinValue)
    {
        txtMinValue.addEventListener(
            "input",
            function()
            {
                itemData.MinValue =
                    this.value;

                markCurrentVersionDirty();
            }
        );
    }
    const txtMaxValue =
        document.getElementById(
            "propMaxValue"
        );

    if(txtMaxValue)
    {
        txtMaxValue.addEventListener(
            "input",
            function()
            {
                itemData.MaxValue =
                    this.value;

                markCurrentVersionDirty();
            }
        );
    }
    const ddlModel =
        document.getElementById(
            "propModelCode"
        );

    if(ddlModel)
    {
        ddlModel.addEventListener(
            "change",
            function()
            {
                itemData.ModelCode =
                    this.value;
                // renderVersionStructure(
                //     currentVersionData
                // );
                if(currentSelectedItem)
                {
                    const div =
                        currentSelectedItem.querySelector(
                            ".item-model"
                        );

                    if(div)
                    {
                        div.innerHTML =
                            this.value
                            ? `<i class="bi bi-tag-fill me-1"></i>${this.value}`
                            : ``;  //`<i class="bi bi-globe2 me-1"></i>General`;
                    }
                }
                markCurrentVersionDirty();
            }
        );
    }

    const txtMinTolerance =
        document.getElementById(
            "propMinTolerance"
        );

    if(txtMinTolerance)
    {
        txtMinTolerance.addEventListener(
            "input",
            function()
            {
                itemData.MinTolerance =
                    this.value;

                markCurrentVersionDirty();
            }
        );
    }

    const txtMaxTolerance =
        document.getElementById(
            "propMaxTolerance"
        );

    if(txtMaxTolerance)
    {
        txtMaxTolerance.addEventListener(
            "input",
            function()
            {
                itemData.MaxTolerance =
                    this.value;

                markCurrentVersionDirty();
            }
        );
    }
    const chkValue =
        document.getElementById(
            "propMandatoryValue"
        );

    if(chkValue)
    {
        chkValue.addEventListener(
            "change",
            function()
            {
                itemData.IsValueRequired = this.checked;

                markCurrentVersionDirty();
            }
        );
    }

    [["chkUseDefaultRemark1", "IsUseDefaultRemark1", "groupRemark1Local"],
     ["chkUseDefaultRemark2", "IsUseDefaultRemark2", "groupRemark2Local"]].forEach(function(cfg) {
        const toggle = document.getElementById(cfg[0]);
        if (!toggle) return;
        toggle.addEventListener("change", function() {
            itemData[cfg[1]] = this.checked;
            const localGroup = document.getElementById(cfg[2]);
            if (localGroup) localGroup.style.display = this.checked ? "none" : "";
            const mandatoryRow = document.getElementById(cfg[0] === "chkUseDefaultRemark1" ? "rowRemark1Mandatory" : "rowRemark2Mandatory");
            const isEnabled = cfg[0] === "chkUseDefaultRemark1" ? currentVersion?.IsRemark1Required : currentVersion?.IsRemark2Required;
            const isVisible = cfg[0] === "chkUseDefaultRemark1" ? itemData.IsRemark1Required : itemData.IsRemark2Required;
            if (mandatoryRow) mandatoryRow.style.display = (isEnabled && (this.checked || isVisible)) ? "" : "none";
            markCurrentVersionDirty();
        });
    });
    const chkRemark =
        document.getElementById(
            "propMandatoryRemark1"
        );

    if(chkRemark)
    {
        chkRemark.addEventListener(
            "change",
            function()
            {
                itemData.IsRemark1Required = this.checked;
                const row = document.getElementById("rowRemark1Title");
                const input = document.getElementById("propRemark1Text");
                if (row) row.style.display = this.checked ? "" : "none";
                if (input) {
                    itemData.Remark1Text = this.checked ? (itemData.Remark1Text || (currentVersion && currentVersion.Remark1Text) || "Remark") : "";
                    input.value = itemData.Remark1Text;
                } else if (!this.checked) {
                    itemData.Remark1Text = "";
                }
                const mandatoryRow = document.getElementById("rowRemark1Mandatory");
                if (mandatoryRow) mandatoryRow.style.display = (currentVersion && currentVersion.IsRemark1Required && (itemData.IsUseDefaultRemark1 || this.checked)) ? "" : "none";
                if (!this.checked && !itemData.IsUseDefaultRemark1) { itemData.IsRemark1Mandatory = false; const mandatory = document.getElementById("propRemark1Mandatory"); if (mandatory) mandatory.checked = false; }
                markCurrentVersionDirty();
            }
        );
    }
    ["propMandatoryRemark2"].forEach(id => {
        const el = document.getElementById(id);
        if (el) el.addEventListener("change", function () {
            itemData.IsRemark2Required = this.checked;
            const row = document.getElementById("rowRemark2Title");
            const input = document.getElementById("propRemark2Text");
            if (row) row.style.display = this.checked ? "" : "none";
            if (input) {
                itemData.Remark2Text = this.checked ? (itemData.Remark2Text || (currentVersion && currentVersion.Remark2Text) || "Remark") : "";
                input.value = itemData.Remark2Text;
            } else if (!this.checked) {
                itemData.Remark2Text = "";
            }
            const mandatoryRow = document.getElementById("rowRemark2Mandatory");
            if (mandatoryRow) mandatoryRow.style.display = (currentVersion && currentVersion.IsRemark2Required && (itemData.IsUseDefaultRemark2 || this.checked)) ? "" : "none";
            if (!this.checked && !itemData.IsUseDefaultRemark2) { itemData.IsRemark2Mandatory = false; const mandatory = document.getElementById("propRemark2Mandatory"); if (mandatory) mandatory.checked = false; }
            markCurrentVersionDirty();
        });
    });
    [["propRemark1Text", "Remark1Text"], ["propRemark2Text", "Remark2Text"]].forEach(pair => {
        const el = document.getElementById(pair[0]);
        if (el) el.addEventListener("input", function () {
            itemData[pair[1]] = this.value.trim() || "Remark";
            markCurrentVersionDirty();
        });
    });
    [["propRemark1Mandatory", "IsRemark1Mandatory"], ["propRemark2Mandatory", "IsRemark2Mandatory"]].forEach(pair => {
        const el = document.getElementById(pair[0]);
        if (el) el.addEventListener("change", function () { itemData[pair[1]] = this.checked; markCurrentVersionDirty(); });
    });
    const chkTolerance =
    document.getElementById(
        "chkUseTolerance"
    );

    if (chkTolerance)
    {
        chkTolerance.addEventListener("change", function ()
        {
            itemData.UseTolerance = this.checked;

            document.getElementById("toleranceProperties").style.display =
                this.checked ? "" : "none";

            if (!this.checked)
            {
                itemData.MinTolerance = "";
                itemData.MaxTolerance = "";

                document.getElementById("propMinTolerance").value = "";
                document.getElementById("propMaxTolerance").value = "";
            }

            markCurrentVersionDirty();
        });
    }

    const chk =
        document.getElementById(
            'chkUseDefaultOption'
        );
    const div =
        document.getElementById(
            'divUseDefaultOption'
        );

    const optionContainer =
        document.getElementById(
            'optionProperties'
        );
    if (div && itemType != "OPTION") {
        div.style.display = 'none';
    }
    if (optionContainer) {
        optionContainer.style.display =
            chk.checked || itemType != "OPTION"
                ? 'none'
                : '';
        chk.addEventListener(
            'change',
            function () {
                itemData.UseDefaultOption =
                    this.checked;    
                if (this.checked) {
                    itemData.OptionList = [];
                }
                optionContainer.style.display =
                    this.checked
                        ? 'none'
                        : '';
                refreshItemRemarkRequiredOptions(itemData);
                markCurrentVersionDirty();
            }
        );
    }   
}
function syncItemTypeBadge(itemData)
{
    const row =
        document.querySelector(
            `[data-id="${itemData.RuntimeItemID}"]`
        );

    if(!row)
        return;

    const badge =
        row.querySelector(".badge-type");

    if(!badge)
        return;

    badge.className =
        "badge-type me-2 flex-shrink-0";

    switch(itemData.ItemType)
    {
        case "INPUT":

            badge.classList.add(
                "badge-input"
            );

            break;

        case "OPTION":

            badge.classList.add(
                "badge-option"
            );

            break;

        case "RANGE":

            badge.classList.add(
                "badge-range"
            );

            break;

        case "GROUP":
        case "REPEAT":

            badge.classList.add(
                "badge-group"
            );

            break;
    }

    badge.textContent =
        itemData.ItemType;
}
function renderVersionStructure(data, isNewTemplate=false)
{
    // A stale async operation must never be allowed to render an empty selection.
    if (!data || typeof data !== "object" ||
        !data.VersionInfo || typeof data.VersionInfo !== "object") {
        console.warn("[Template Builder] renderVersionStructure ignored invalid/stale data.", data);
        return false;
    }

    currentVersionData = data;
    currentVersion =
        data.VersionInfo;
    // render center builder
    isReadonlyMode =
        String(data.VersionInfo.Status || '').toLowerCase() !== 'draft';
    renderSections(
        data.Sections || []
    );
    initTooltips();
    groupData = [];
    // Keep Template + Version properties combined while the Template is still unsaved.
    // Once a persisted Template is selected, the normal Version-only panel is used.
        showVersionProperties(
            data.VersionInfo,
            isNewTemplate || (
                currentTemplate &&
                Number(currentTemplate.IDTemplate) === 0
            )
        );
        // readonly mode
        captureOriginalState();
    if (!isNewTemplate) {
        applyVersionReadonlyState(data.VersionInfo.Status);

    }
    initSectionCollapseIcon();
    if (!templateHistoryRestoring)
        templateHistorySnapshot = captureTemplateHistoryState();
    updateTemplateHistoryButtons();
    return true;
}
function applyVersionReadonlyState(status)
{
    // Keep button visibility consistent with the same guard used by editor actions.
    const isReadonly = !!isReadonlyMode;

    document
        .querySelectorAll(
            '.editable-text, .table-inline-input'
        )
        .forEach(el =>
        {
            el.disabled = isReadonly;
        });

    document
        .querySelectorAll(
            '.add-item-btn'
        )
        .forEach(btn =>
        {
            btn.style.display =
                isReadonly
                    ? 'none'
                    : '';
        });

    const addSectionBtn =
        document.getElementById(
            'addSectionBtn'
        );

    if (addSectionBtn)
    {
        addSectionBtn.style.display =
            isReadonly
                ? 'none'
                : '';
    }
}
// ========================================================
// SECTIONS
// ========================================================
function renderSections(sections)
{
    const container =
        document.getElementById(
            'sectionsContainer'
        );

    if (!container)
        return;

    container.innerHTML = '';

    sectionIdCounter = 0;

    if (!sections || sections.length === 0)
    {
        container.innerHTML = `

            <div class="
                    empty-builder-state
                    text-center
                    p-5
                    text-muted
                ">

                <i class="
                    bi bi-layout-text-window-reverse
                    fs-1
                    d-block
                    mb-3
                    opacity-50">
                </i>

                <div class="fw-semibold mb-1">
                    No Sections Yet
                </div>

                <div class="text-xs">
                    Click "Add Section"
                    to start building template
                </div>

            </div>

        `;

        return;
    }

    // sections.forEach((section, index) =>
    // {
    //     sectionIdCounter++;

    //     container.insertAdjacentHTML(
    //         'beforeend',

    //         buildSectionHtml(
    //             section,
    //             index + 1
    //         )
    //     );
    // });
    let html = "";
    sections.forEach(section =>
    {
        html += buildSectionHtml(section);
    });
    container.innerHTML = html;

    // numbering
    updateNumbers();

    // badge counts
    updateItemCounts();

    // sortable
    initSortable();

    // bind item click selection
    //bindSelectableRows();
    // bindGlobalEvents();
    restoreSelection();
}
function showSectionMenu(event, sectionId)
{
    event?.stopPropagation();
    removeExistingContextMenu();
    const menu = document.createElement('div');
    menu.className = 'custom-context-menu';
    menu.innerHTML = `
        <div class="context-item"
             onclick="addItem('${sectionId}')">
            <i class="bi bi-plus-circle"></i>
            Add Item to Section
        </div>
        <div class="context-item"
             onclick="addSubSection('${sectionId}')">
            <i class="bi bi-folder-plus"></i>
            Add Sub-section
        </div>
        <div class="context-item"
             onclick="duplicateSection('${sectionId}')">
            <i class="bi bi-files"></i>
            Duplicate Section
        </div>
        <div class="context-item text-danger"
             onclick="deleteSection('${sectionId}')">
            <i class="bi bi-trash"></i>
            Delete Section
        </div>
    `;
    document.body.appendChild(menu);
    positionContextMenu(menu, event);
    setTimeout(() =>
    {
        document.addEventListener(
            'click',
            removeExistingContextMenu,
            { once:true }
        );
    });
}
function showItemMenu(event, element)
{
    removeExistingContextMenu();
    const itemRow =
        element.closest('.item-row');
    const menu = document.createElement('div');
    menu.className = 'custom-context-menu';
    menu.innerHTML = `
        <div class="context-item" onclick="moveChecklistElement(${itemRow.dataset.sectionId},'item',${itemRow.dataset.id},-1)"><i class="bi bi-arrow-up"></i> Move Up</div>
        <div class="context-item" onclick="moveChecklistElement(${itemRow.dataset.sectionId},'item',${itemRow.dataset.id},1)"><i class="bi bi-arrow-down"></i> Move Down</div>
        <div class="context-item"
             onclick="duplicateItem(this)">
            <i class="bi bi-files"></i>
            Duplicate Item
        </div>
        <div class="context-item text-danger"
             onclick="deleteItem(this)">
            <i class="bi bi-trash"></i>
            Delete Item
        </div>
    `;
    menu.dataset.itemId = itemRow.dataset.id || '';
    menu._itemRow = itemRow;
    document.body.appendChild(menu);
    positionContextMenu(menu, event);
    setTimeout(() =>
    {
        document.addEventListener(
            'click',
            removeExistingContextMenu,
            { once:true }
        );
    });
}
async function deleteSection(sectionId)
{
    removeExistingContextMenu();

    let result = await showConfirmation({
                        title: 'Delete Section',
                        message: 'Delete this Section ?'
                    })

    if (!result)
        return;

    const id =
        parseInt(
            sectionId.replace(
                "section-",
                ""
            )
        );

    const idx =
        currentVersionData.Sections
        .findIndex(
            x =>
            x.RuntimeSectionID == id
        );

    if(idx < 0)
        return;

    const sec=
        currentVersionData
        .Sections[idx];

    // if(
    //     sec &&
    //     sec.IDSection>0 
    // )
    // {
    //     templateCache.deleted.sections.push(
    //     {
    //         RuntimeTemplateID:
    //             currentTemplate.RuntimeTemplateID,

    //         ID:
    //             item.IDSection
    //     });
    // }

    currentVersionData
        .Sections
        .splice(
            idx,
            1
        );

    markCurrentVersionDirty();
    currentSection = null;
    currentItem = null;

    // templateCache.dirty =
    //     true;
    evaluateDirtyState();
    renderVersionStructure(currentVersionData);
}
async function deleteItem(sender)
{
    removeExistingContextMenu();

    const ok =
        await showConfirmation({
            title:'Delete Item',
            message:'Delete this Item ?'
        });

    if(!ok)
        return;

    const itemRow =
        sender.closest('.custom-context-menu')._itemRow;

    if(!itemRow)
        return;

    const runtimeSectionID =
        parseInt(
            itemRow.dataset.sectionId
        );

    const runtimeItemID =
        parseInt(
            itemRow.dataset.id
        );

    const section =
        currentVersionData.Sections.find(
            x =>
                x.RuntimeSectionID ==
                runtimeSectionID
        );

    if(!section)
        return;

    const idx =
        section.Items.findIndex(
            x =>
                x.RuntimeItemID ==
                runtimeItemID
        );

    if(idx < 0)
        return;

    section.Items.splice(idx,1);

    templateCache.Dirty = true;
    markCurrentVersionDirty();
    renderVersionStructure(
        currentVersionData
    );
}
function duplicateSection(sectionId)
{
    removeExistingContextMenu();
    if (isReadonlyMode || !currentVersionData) return;

    const id = parseInt(String(sectionId).replace("section-", ""), 10);
    const src = currentVersionData.Sections.find(x => Number(x.RuntimeSectionID) === id);
    if (!src) return;

    const copy = JSON.parse(JSON.stringify(src));
    copy.IDSection = 0;
    copy.RuntimeSectionID = generateRuntimeID();
    copy.SectionName = (copy.SectionName || "Section") + " Copy";
    copy.DisplayOrder = Math.max(0, ...(currentVersionData.Sections || []).map(function(section) {
        return Number(section.DisplayOrder || 0);
    })) + 1;
    copy.SubSections = copy.SubSections || [];
    copy.Items = copy.Items || [];

    const oldRuntimeToNew = new Map();
    const oldDatabaseToNew = new Map();
    copy.SubSections.forEach(sub => {
        const oldRuntimeID = Number(sub.RuntimeSubSectionID || 0);
        const oldDatabaseID = Number(sub.IDSubSection || 0);
        const newRuntimeSubID = generateRuntimeID();

        if (Number.isFinite(oldRuntimeID) && oldRuntimeID !== 0) {
            if (oldRuntimeToNew.has(oldRuntimeID))
                throw new Error("Cannot duplicate Section: duplicate RuntimeSubSectionID in the source Section.");
            oldRuntimeToNew.set(oldRuntimeID, newRuntimeSubID);
        }
        if (Number.isFinite(oldDatabaseID) && oldDatabaseID !== 0) {
            if (oldDatabaseToNew.has(oldDatabaseID))
                throw new Error("Cannot duplicate Section: duplicate IDSubSection in the source Section.");
            oldDatabaseToNew.set(oldDatabaseID, newRuntimeSubID);
        }

        sub.IDSubSection = 0;
        sub.RuntimeSubSectionID = newRuntimeSubID;
        sub.IDSection = 0;
        sub.RuntimeSectionID = copy.RuntimeSectionID;
    });

    const duplicatedSectionRepeatRuntimeIDs = new Set();
    copy.Items.forEach(item => {
        resetRepeatFieldIdentities(item, duplicatedSectionRepeatRuntimeIDs);
        const oldRuntimeID = Number(item.RuntimeSubSectionID || 0);
        const oldDatabaseID = Number(item.IDSubSection || 0);
        let newSubID = 0;
        const runtimeMapped = Number.isFinite(oldRuntimeID) && oldRuntimeID !== 0
            ? oldRuntimeToNew.get(oldRuntimeID) : undefined;
        const databaseMapped = Number.isFinite(oldDatabaseID) && oldDatabaseID !== 0
            ? oldDatabaseToNew.get(oldDatabaseID) : undefined;

        // Runtime and database IDs are separate namespaces. If both are present,
        // they must resolve to the same cloned Sub-section; never silently flatten
        // an Item to the Section root when its parent mapping is missing.
        if (runtimeMapped !== undefined && databaseMapped !== undefined && runtimeMapped !== databaseMapped)
            throw new Error("Cannot duplicate Section: an Item has conflicting Sub-section identities.");
        if (Number.isFinite(oldRuntimeID) && oldRuntimeID !== 0) {
            if (runtimeMapped === undefined)
                throw new Error("Cannot duplicate Section: an Item RuntimeSubSectionID is not inside the source Section.");
            newSubID = runtimeMapped;
        } else if (Number.isFinite(oldDatabaseID) && oldDatabaseID !== 0) {
            if (databaseMapped === undefined)
                throw new Error("Cannot duplicate Section: an Item IDSubSection is not inside the source Section.");
            newSubID = databaseMapped;
        }

        item.IDItem = 0;
        item.RuntimeItemID = generateRuntimeID();
        item.IDSubSection = 0;
        item.RuntimeSubSectionID = newSubID;

        if (Array.isArray(item.Groups)) {
            item.Groups.forEach(group => {
                group.IDGroup = 0;
                group.RuntimeGroupID = generateRuntimeID();
            });
        }
    });

    // Preserve the mixed top-level order of direct Items and Sub-sections.
    const topLevel = [];
    copy.Items.filter(item => !Number(item.RuntimeSubSectionID || 0))
        .forEach(item => topLevel.push({ ref:item, order:Number(item.DisplayOrder || 0) }));
    copy.SubSections.forEach(sub => topLevel.push({ ref:sub, order:Number(sub.DisplayOrder || 0) }));
    topLevel.sort((a,b) => a.order - b.order);
    topLevel.forEach((entry,index) => { entry.ref.DisplayOrder = index + 1; });

    currentVersionData.Sections.push(copy);
    markCurrentVersionDirty();
    renderVersionStructure(currentVersionData);
}

function duplicateItem(sender)
{
    // Capture the source row before closing/removing the context menu.
    // The menu can be opened on an Item other than the current selection.
    const menu = sender && sender.closest ? sender.closest('.custom-context-menu') : null;
    const sourceRow = (menu && menu._itemRow) ||
        (sender && sender.closest ? sender.closest('.item-row') : null) ||
        currentSelectedItem;
    removeExistingContextMenu();

    const sourceRuntimeID = Number(sourceRow && sourceRow.dataset.id || 0);
    const sourceItem = sourceRuntimeID ? findItemById(sourceRuntimeID) : currentItem;
    if (!sourceItem) return;

    const parentSection = findParentSectionOfItem(sourceItem.RuntimeItemID);
    if (!parentSection) return;

    const copy = JSON.parse(JSON.stringify(sourceItem));

        copy.IDItem = 0;
        copy.RuntimeItemID = generateRuntimeID();
        resetRepeatFieldIdentities(copy);

        if(copy.Groups)
        {
            copy.Groups.forEach(
                g =>
                {
                    g.IDGroup = 0;
                    g.RuntimeGroupID =
                        generateRuntimeID();
                }
            );
        }

    copy.ItemName = (copy.ItemName || "Item") + " Copy";

    // Give the duplicate a deterministic order within the same root/Sub-section
    // sibling list. Reusing the source DisplayOrder creates ties that SQL
    // ORDER BY DisplayOrder cannot resolve consistently after reload.
    const parentSubSectionID = Number(copy.RuntimeSubSectionID || copy.IDSubSection || 0);
    const siblingItems = (parentSection.Items || []).filter(function(candidate) {
        return Number(candidate.RuntimeSubSectionID || candidate.IDSubSection || 0) === parentSubSectionID;
    });
    copy.DisplayOrder = Math.max(0, ...siblingItems.map(function(candidate) {
        return Number(candidate.DisplayOrder || 0);
    })) + 1;

    parentSection.Items.push(copy);

    // templateCache.Dirty =
    //     true;
    markCurrentVersionDirty();
    renderVersionStructure(currentVersionData);
    setTimeout(function(){

        const el =
            document.querySelector(
                `[data-id="${copy.RuntimeItemID}"]`
            );

        if(el)
        {
            el.click();
            el.scrollIntoView({
                block:"nearest",
                behavior:"smooth"
            });
        }

    },50);    
}
function initSectionCollapseIcon()
{
    document.querySelectorAll('.section-box .collapse')
    .forEach(collapse => {

        const box =
            collapse.closest('.section-box');

        const icon =
            box.querySelector('.toggle-icon');

        collapse.addEventListener('shown.bs.collapse', () => {
            icon.className =
                'bi bi-chevron-up text-muted px-1 toggle-icon cursor-pointer';
        });

        collapse.addEventListener('hidden.bs.collapse', () => {
            icon.className =
                'bi bi-chevron-down text-muted px-1 toggle-icon cursor-pointer';
        });

    });
}
function buildSectionHtml(section)
{
    const uiId =
        section.IDSection > 0
        ?
        section.IDSection
        :
        section.RuntimeSectionID;
    const collapseId =
    `section${uiId}Collapse`;
    section.SubSections = section.SubSections || [];
    section.Items = section.Items || [];
    const sectionElements = [];
    const itemsBySubSection = new Map();
    const subSectionByRuntimeId = new Map();
    const subSectionByDatabaseId = new Map();

    // Runtime and database identities can differ after Save All. Keep the two
    // namespaces separate so an alias collision cannot attach an Item elsewhere.
    section.SubSections.forEach(sub => {
        const runtimeID = Number(sub.RuntimeSubSectionID || 0);
        const databaseID = Number(sub.IDSubSection || 0);
        if (Number.isFinite(runtimeID) && runtimeID !== 0)
            subSectionByRuntimeId.set(runtimeID, sub);
        if (Number.isFinite(databaseID) && databaseID !== 0)
            subSectionByDatabaseId.set(databaseID, sub);
        itemsBySubSection.set(sub, []);
    });

    section.Items.forEach(item => {
        const runtimeID = Number(item.RuntimeSubSectionID || 0);
        const databaseID = Number(item.IDSubSection || 0);
        const runtimeMatch = runtimeID !== 0 ? subSectionByRuntimeId.get(runtimeID) : null;
        const databaseMatch = databaseID !== 0 ? subSectionByDatabaseId.get(databaseID) : null;
        const conflictingParent = runtimeMatch && databaseMatch && runtimeMatch !== databaseMatch;
        const unresolvedParent = (runtimeID !== 0 && !runtimeMatch) || (databaseID !== 0 && !databaseMatch);
        const sub = conflictingParent || unresolvedParent
            ? null
            : (runtimeID !== 0 ? runtimeMatch : databaseMatch);

        if (!sub) {
            // Never attach an Item through a cross-namespace ID collision. Keep it
            // visible at root and let Save All's server validation reject bad parent IDs.
            if (conflictingParent || unresolvedParent)
                console.error("[Template Builder] Invalid Sub-section identity on Item:", item.RuntimeItemID, item.RuntimeSubSectionID, item.IDSubSection);
            sectionElements.push({ type: 'item', order: Number(item.DisplayOrder || 0), item: item });
            return;
        }
        itemsBySubSection.get(sub).push(item);
    });

    section.SubSections.forEach(sub => {
        sectionElements.push({ type: 'subsection', order: Number(sub.DisplayOrder || 0), sub: sub });
    });
    sectionElements.sort((a, b) => a.order - b.order);

    const itemsHtml = [];
    sectionElements.forEach(entry => {
        if (entry.type === 'item') {
            itemsHtml.push(buildItemHtml(entry.item, section));
        } else {
            const sub = entry.sub;
            const subItems = itemsBySubSection.get(sub) || [];
            subItems.sort((a, b) => Number(a.DisplayOrder || 0) - Number(b.DisplayOrder || 0));
            itemsHtml.push(buildSubSectionHtml(sub, section, subItems));
        }
    });
    return `
        <div class="section-box" 
             data-section-id="${section.IDSection}"
             id="section-${section.RuntimeSectionID}"
             data-id="${section.RuntimeSectionID}">
            <!-- HEADER -->
            <div class="section-box-header">
                <div class="d-flex align-items-center w-100 me-2 min-w-0 cursor-pointer"
                data-bs-toggle="collapse"
                data-bs-target="#${collapseId}"
                aria-expanded="true">
                    <i class="
                        bi bi-grip-vertical
                        drag-handle ${isReadonlyMode ? 'd-none' : ''}
                        section-drag-handle
                        flex-shrink-0">
                    </i>

                    <span class="
                        fw-bold
                        me-1
                        section-number
                        flex-shrink-0">
                        X.
                    </span>

                    <div class="
                        section-title-text
                        fw-bold
                        flex-grow-1"
                        data-bs-toggle="tooltip"
                        data-bs-placement="top"
                        title="${section.SectionName}">
                        ${section.SectionName}
                    </div>

                    <span class="
                        badge
                        bg-secondary
                        ms-2
                        text-xs
                        item-count
                        flex-shrink-0">
                        ${(section.Items || []).length} items
                    </span>
                </div>
                <!-- RIGHT -->
                <div class="
                        d-flex
                        gap-1
                        align-items-center ${isReadonlyMode ? "d-none" : ""}
                    ">
                    <i class="
                        bi bi-three-dots-vertical
                        section-menu-btn
                        text-muted
                        px-1
                        cursor-pointer"
                        onclick="
                            showSectionMenu(
                                event,
                                ${section.RuntimeSectionID}
                            );
                        ">
                    </i>
                    <i class="
                        bi bi-chevron-up
                        text-muted
                        px-1
                        toggle-icon cursor-pointer" 
                    data-bs-toggle="collapse"
                    data-bs-target="#${collapseId}">
                    </i>
                </div>
            </div>
            <!-- BODY -->
            <div class="collapse show"
                 id="${collapseId}">
                <div class="items-container">
                    ${itemsHtml.join('')}
                </div>
                <div class="
                        p-1
                        text-center
                        bg-light
                        border-top
                    ">
                    <button class="
                                btn
                                btn-link
                                btn-sm
                                text-decoration-none
                                py-0
                                text-xs
                                add-item-btn 
                            "
                            data-section-id="section-${section.IDSection}">
                        <i class="bi bi-plus"></i>
                        Add Item to Section
                    </button>
                </div>
            </div>
        </div>
    `;
}
function buildSubSectionHtml(sub, section, items)
{
    const subId = Number(sub.RuntimeSubSectionID || sub.IDSubSection || 0);
    const itemHtml = (items || []).map(item => buildItemHtml(item, section)).join('');
    return `
        <div class="subsection-box border rounded mb-2" data-subsection-id="${subId}" data-subsection-runtime-id="${Number(sub.RuntimeSubSectionID || 0)}" data-subsection-db-id="${Number(sub.IDSubSection || 0)}" data-section-id="${section.RuntimeSectionID}">
            <div class="subsection-header d-flex align-items-center gap-2 px-2 py-2 bg-light cursor-pointer" role="button" tabindex="0" aria-label="Select Sub-section properties">
                <i class="bi bi-grip-vertical text-muted cursor-move subsection-drag-handle ${isReadonlyMode ? 'd-none' : ''}" title="Drag Sub-section and its Items"></i>
                <i class="bi bi-folder2-open text-secondary"></i>
                <span class="fw-semibold flex-grow-1 subsection-title">${escapeHtml(sub.SubSectionName || 'Sub-section')}</span>
                <span class="badge bg-secondary text-xs">${(items || []).length} items</span>
                <i class="bi bi-three-dots-vertical text-muted cursor-pointer ${isReadonlyMode ? 'd-none' : ''}" onclick="event.stopPropagation();showSubSectionMenu(event,${section.RuntimeSectionID},${subId});"></i>
            </div>
            <div class="items-container subsection-items" data-subsection-id="${subId}">${itemHtml}</div>
            <div class="p-1 text-center bg-light border-top ${isReadonlyMode ? 'd-none' : ''}">
                <button class="btn btn-link btn-sm text-decoration-none py-0 text-xs" title="Add an Item inside this Sub-section" aria-label="Add Item to Sub-section" onclick="event.stopPropagation();addItemToSubSection(${section.RuntimeSectionID},${subId});"><i class="bi bi-plus"></i> Add Item to Sub-section</button>
            </div>
        </div>`;
}
function showSubSectionMenu(event, sectionId, subSectionId)
{
    event?.stopPropagation();
    removeExistingContextMenu();
    const menu = document.createElement('div');
    menu.className = 'custom-context-menu';
    menu.innerHTML = `
        <div class="context-item" onclick="addItemToSubSection(${sectionId},${subSectionId})"><i class="bi bi-plus-circle"></i> Add Item to Sub-section</div>
        <div class="context-item" onclick="moveChecklistElement(${sectionId},'subsection',${subSectionId},-1)"><i class="bi bi-arrow-up"></i> Move Up</div>
        <div class="context-item" onclick="moveChecklistElement(${sectionId},'subsection',${subSectionId},1)"><i class="bi bi-arrow-down"></i> Move Down</div>
        <div class="context-item" onclick="duplicateSubSection(${sectionId},${subSectionId})"><i class="bi bi-files"></i> Duplicate Sub-section</div>
        <div class="context-item text-danger" onclick="deleteSubSection(${sectionId},${subSectionId})"><i class="bi bi-trash"></i> Delete Sub-section</div>`;
    document.body.appendChild(menu);
    positionContextMenu(menu, event);
    setTimeout(() => document.addEventListener('click', removeExistingContextMenu, { once:true }));
}
function duplicateSubSection(sectionId, subSectionId)
{
    removeExistingContextMenu();
    if (isReadonlyMode || !currentVersionData) return;

    const section = currentVersionData.Sections.find(x => Number(x.RuntimeSectionID) === Number(sectionId));
    if (!section) return;
    const requestedSubSectionID = Number(subSectionId);
    const source = (section.SubSections || []).find(x =>
        Number(x.RuntimeSubSectionID || 0) === requestedSubSectionID
    ) || (section.SubSections || []).find(x =>
        Number(x.IDSubSection || 0) === requestedSubSectionID
    );
    if (!source) return;

    const copy = JSON.parse(JSON.stringify(source));
    const sourceRuntimeID = Number(source.RuntimeSubSectionID || 0);
    const sourceDatabaseID = Number(source.IDSubSection || 0);
    if (sourceRuntimeID > 0 && (section.SubSections || []).filter(x => Number(x.RuntimeSubSectionID || 0) === sourceRuntimeID).length !== 1)
        throw new Error("Cannot duplicate Sub-section: source RuntimeSubSectionID is ambiguous.");
    if (sourceDatabaseID > 0 && (section.SubSections || []).filter(x => Number(x.IDSubSection || 0) === sourceDatabaseID).length !== 1)
        throw new Error("Cannot duplicate Sub-section: source IDSubSection is ambiguous.");
    copy.IDSubSection = 0;
    copy.RuntimeSubSectionID = generateRuntimeID();
    copy.IDSection = Number(section.IDSection || 0);
    copy.RuntimeSectionID = Number(section.RuntimeSectionID);
    copy.SubSectionName = (copy.SubSectionName || "Sub-section") + " Copy";

    const topLevelOrders = [
        ...(section.Items || []).filter(item => !Number(item.RuntimeSubSectionID || item.IDSubSection || 0)).map(item => Number(item.DisplayOrder || 0)),
        ...(section.SubSections || []).map(sub => Number(sub.DisplayOrder || 0))
    ];
    copy.DisplayOrder = Math.max(0, ...topLevelOrders) + 1;

    const children = (section.Items || []).filter(item => {
        const itemRuntimeSubID = Number(item.RuntimeSubSectionID || 0);
        const itemDatabaseSubID = Number(item.IDSubSection || 0);
        const runtimeMatch = sourceRuntimeID > 0 && itemRuntimeSubID === sourceRuntimeID;
        const databaseMatch = sourceDatabaseID > 0 && itemDatabaseSubID === sourceDatabaseID;
        if (itemRuntimeSubID > 0 && itemDatabaseSubID > 0 && runtimeMatch !== databaseMatch)
            throw new Error("Cannot duplicate Sub-section: an Item has conflicting parent identities.");
        return runtimeMatch || databaseMatch;
    }).sort((a,b) => Number(a.DisplayOrder || 0) - Number(b.DisplayOrder || 0));

    const duplicatedSubSectionRepeatRuntimeIDs = new Set();
    children.forEach((sourceItem, index) => {
        const item = JSON.parse(JSON.stringify(sourceItem));
        item.IDItem = 0;
        item.RuntimeItemID = generateRuntimeID();
        item.IDSubSection = 0;
        item.RuntimeSubSectionID = copy.RuntimeSubSectionID;
        item.DisplayOrder = index + 1;
        resetRepeatFieldIdentities(item, duplicatedSubSectionRepeatRuntimeIDs);
        if (Array.isArray(item.Groups)) {
            item.Groups.forEach(group => {
                group.IDGroup = 0;
                group.RuntimeGroupID = generateRuntimeID();
            });
        }
        section.Items.push(item);
    });

    section.SubSections.push(copy);
    markCurrentVersionDirty();
    renderVersionStructure(currentVersionData);

    setTimeout(() => {
        const box = document.querySelector(`.subsection-box[data-subsection-id="${copy.RuntimeSubSectionID}"]`);
        if (box) selectSubSection(box);
    }, 50);
}

function addSubSection(sectionId)
{
    removeExistingContextMenu();
    if (isReadonlyMode || !currentVersionData) return;
    const section = currentVersionData.Sections.find(x => Number(x.RuntimeSectionID) === Number(sectionId));
    if (!section) return;
    section.SubSections = section.SubSections || [];
    section.Items = section.Items || [];
    const topLevelOrders = [
        ...section.Items.filter(item => !Number(item.RuntimeSubSectionID || item.IDSubSection || 0)).map(item => Number(item.DisplayOrder || 0)),
        ...section.SubSections.map(sub => Number(sub.DisplayOrder || 0))
    ];
    const sub = {
        IDSubSection:0,
        RuntimeSubSectionID:generateRuntimeID(),
        IDSection:section.IDSection || 0,
        RuntimeSectionID:section.RuntimeSectionID,
        SubSectionName:'New Sub-section',
        DisplayOrder:Math.max(0, ...topLevelOrders) + 1
    };
    section.SubSections.push(sub);
    markCurrentVersionDirty();
    renderVersionStructure(currentVersionData);
    setTimeout(() => {
        const box = document.querySelector(`.subsection-box[data-subsection-id="${sub.RuntimeSubSectionID}"]`);
        if (box) selectSubSection(box);
    }, 50);
}

function addItemToSubSection(sectionId, subSectionId)
{
    removeExistingContextMenu();
    if (isReadonlyMode || !currentVersionData) return;
    const section = currentVersionData.Sections.find(x => Number(x.RuntimeSectionID) === Number(sectionId));
    if (!section) return;
    const sub = (section.SubSections || []).find(x => Number(x.RuntimeSubSectionID) === Number(subSectionId));
    if (!sub) return;
    currentSection = section;
    const item = createNewItem();
    item.RuntimeSubSectionID = Number(sub.RuntimeSubSectionID);
    item.IDSubSection = Number(sub.IDSubSection || 0);
    item.DisplayOrder = (section.Items || []).filter(x => Number(x.RuntimeSubSectionID || 0) === Number(subSectionId)).length + 1;
    section.Items.push(item);
    markCurrentVersionDirty();
    renderVersionStructure(currentVersionData);
    setTimeout(() => { const row=document.querySelector(`.item-row[data-id="${item.RuntimeItemID}"]`); if(row) selectItem(row); },50);
}
function moveChecklistElement(sectionId, kind, elementId, direction)
{
    removeExistingContextMenu();
    if (isReadonlyMode || !currentVersionData) return;
    const sections = currentVersionData.Sections || [];
    const sectionIndex = sections.findIndex(x => Number(x.RuntimeSectionID) === Number(sectionId));
    if (sectionIndex < 0) return;
    const section = sections[sectionIndex];
    section.Items = section.Items || [];
    section.SubSections = section.SubSections || [];
    let item = null;
    let sub = null;
    if (kind === 'subsection') sub = section.SubSections.find(x => Number(x.RuntimeSubSectionID || x.IDSubSection) === Number(elementId));
    else item = section.Items.find(x => Number(x.RuntimeItemID || x.IDItem) === Number(elementId));
    if (!sub && !item) return;

    // A Sub-section is a group: boundary moves carry all child Items with it.
    if (sub) {
        const siblings = [];
        section.Items.filter(x => !Number(x.RuntimeSubSectionID || x.IDSubSection || 0))
            .forEach(x => siblings.push({ type:'item', order:Number(x.DisplayOrder || 0), ref:x }));
        section.SubSections.forEach(x => siblings.push({ type:'subsection', order:Number(x.DisplayOrder || 0), ref:x }));
        siblings.sort((a,b) => a.order-b.order);
        const index = siblings.findIndex(x => x.ref === sub);
        const nextIndex = index + Number(direction);
        if (index < 0) return;
        if (nextIndex >= 0 && nextIndex < siblings.length) {
            const temp = siblings[index]; siblings[index] = siblings[nextIndex]; siblings[nextIndex] = temp;
            siblings.forEach((entry, i) => { entry.ref.DisplayOrder = i + 1; });
        } else {
            // A Sub-section cannot cross Section boundaries, including via menu actions.
            return;
        }
    } else {
        const subId = Number(item.RuntimeSubSectionID || item.IDSubSection || 0);
        const siblings = subId
            ? section.Items.filter(x => Number(x.RuntimeSubSectionID || x.IDSubSection || 0) === subId)
                .sort((a,b) => Number(a.DisplayOrder || 0)-Number(b.DisplayOrder || 0))
            : section.Items.filter(x => !Number(x.RuntimeSubSectionID || x.IDSubSection || 0))
                .sort((a,b) => Number(a.DisplayOrder || 0)-Number(b.DisplayOrder || 0));
        const index = siblings.findIndex(x => x === item);
        const nextIndex = index + Number(direction);
        if (index < 0 || nextIndex < 0 || nextIndex >= siblings.length) return;
        const temp = siblings[index]; siblings[index] = siblings[nextIndex]; siblings[nextIndex] = temp;
        siblings.forEach((entry, i) => { entry.DisplayOrder = i + 1; });
    }
    markCurrentVersionDirty();
    renderVersionStructure(currentVersionData);
}
function renameSubSection(sectionId, subSectionId)
{
    const section = currentVersionData?.Sections?.find(x => Number(x.RuntimeSectionID) === Number(sectionId));
    const sub = section?.SubSections?.find(x => Number(x.RuntimeSubSectionID || x.IDSubSection) === Number(subSectionId));
    if (!sub || isReadonlyMode) return;
    const box = document.querySelector(`.subsection-box[data-subsection-id="${sub.RuntimeSubSectionID || sub.IDSubSection}"]`);
    if (box) selectSubSection(box);
}

async function deleteSubSection(sectionId, subSectionId)
{
    removeExistingContextMenu();
    if (isReadonlyMode) return;
    const ok = await showConfirmation({ title:'Delete Sub-section', message:'Delete this Sub-section? Its items will remain directly under the Section.' });
    if (!ok) return;
    const section = currentVersionData?.Sections?.find(x => Number(x.RuntimeSectionID) === Number(sectionId));
    if (!section) return;
    const allOrders = [...(section.Items || []).filter(item => !Number(item.RuntimeSubSectionID || 0)).map(item => Number(item.DisplayOrder || 0)), ...(section.SubSections || []).filter(x => Number(x.RuntimeSubSectionID) !== Number(subSectionId)).map(x => Number(x.DisplayOrder || 0))];
    let nextOrder = Math.max(0, ...allOrders) + 1;
    section.Items = (section.Items || []).map(item => {
        if (Number(item.RuntimeSubSectionID || 0) === Number(subSectionId)) {
            item.RuntimeSubSectionID = 0;
            item.IDSubSection = 0;
            item.DisplayOrder = nextOrder++;
        }
        return item;
    });
    section.SubSections = (section.SubSections || []).filter(x => Number(x.RuntimeSubSectionID) !== Number(subSectionId));
    markCurrentVersionDirty();
    renderVersionStructure(currentVersionData);
}
function buildItemHtml(item, section)
{
    const uiId =
        item.IDItem > 0
        ? item.IDItem
        : item.RuntimeItemID;
    const modelClass =
        item.ModelCode && item.ModelCode.trim() != ""
            ? "item-model-specific"
            : "";

    const modelCaption =
        item.ModelCode && item.ModelCode.trim() != ""
        ? `
            <div class="item-model text-info text-xs">
                <i class="bi bi-tag-fill me-1"></i>
                ${item.ModelCode}
            </div>
        `
        : `<div class="item-model"></div>`;

    return `
        <div class="item-row ${modelClass}"
             data-id="${item.RuntimeItemID || ''}"
             data-item-id="${item.IDItem}"
             data-section-id="${section.RuntimeSectionID}">

            <i class="
                bi bi-grip-vertical
                drag-handle ${isReadonlyMode ? 'd-none' : ''}
                item-drag-handle">
            </i>

            <span class="
                    text-muted
                    me-2
                    item-number"
                 style="width:25px;">
                X.X
            </span>

            <div class="d-flex flex-column flex-grow-1 min-w-0">

                <div class="item-label-text"
                     data-bs-toggle="tooltip"
                     data-bs-placement="top"
                    title="${escapeHtml(item.ItemName + "\nType : " + (item.ItemType || "") + (item.ModelCode && item.ModelCode.trim() != "" ? "\nModel : " + item.ModelCode : ""))}"
                     >
                    ${escapeHtml(item.ItemName || "")}
                </div>

                ${modelCaption}

            </div>

            <span class="
                    badge-type
                    me-2
                    flex-shrink-0">

                ${item.ItemType || 'INPUT'}

            </span>

            <span class="
                    text-muted
                    text-center
                    text-xs
                    flex-shrink-0"
                 style="width:35px;">

                ${item.Unit || '-'}

            </span>

            <i class="
                bi bi-three-dots-vertical
                ${isReadonlyMode ? "d-none" : ""}
                item-menu-btn
                text-muted
                ms-2
                cursor-pointer
                flex-shrink-0"
                onclick="
                    event.stopPropagation();
                    showItemMenu(
                        event,
                        this
                    );
                ">
            </i>

        </div>
    `;
}
// ========================================================
// SELECT ITEM
// ========================================================
function selectItem(row)
{
    document
        .querySelectorAll('.item-row')
        .forEach(x =>
            x.classList.remove(
                'active-item'
            )
        );

    row.classList.add(
        'active-item'
    );

    currentSelectedItem =
        row;
    currentSelectedSubSection = null;

    // const idItem =
    //     parseInt(
    //         row.dataset.itemId
    //     );
    const idItem =
        parseInt(
            row.dataset.id
        );

    const item =
        findItemById(
            idItem
        );

    if (!item)
        return;

    currentItem =
        item;

    showItemProperties(
        item
    );
    switchMobileTab('properties');
}
// ========================================================
// ADD SECTION
// ========================================================
function addSection()
{
    if (!currentVersionData)
        return;
    const section =
        createNewSection();
    currentVersionData.Sections.push(
        section
    );
    // templateCache.Dirty = true;
    markCurrentVersionDirty();
    renderVersionStructure(currentVersionData);
    setTimeout(() =>
    {
        const nodes =
            document.querySelectorAll(
                '.section-box'
            );
        if (nodes.length > 0)
        {
            selectSection(
                nodes[
                    nodes.length - 1
                ]
            );
        }
        renderSectionProperties(
            section
        );
    }, 50);
}

function selectSection(sectionBox)
{
    if (!sectionBox)
        return;

    document
        .querySelectorAll('.section-box')
        .forEach(x =>
            x.classList.remove(
                'section-box-active'
            )
        );

    document
        .querySelectorAll('.item-row')
        .forEach(x =>
            x.classList.remove(
                'active-item'
            )
        );

    sectionBox.classList.add(
        'section-box-active'
    );

    currentSelectedSection =
        sectionBox;

    currentSelectedItem =
        null;
    currentSelectedSubSection = null;

    const idSection =
        parseInt(
            sectionBox.dataset.id
        );
    // const idSection =
    //     parseInt(
    //         sectionBox.dataset.sectionId
    //     );

    const sectionData =
        findSectionById(
            idSection
        );

    if (!sectionData)
        return;

    currentSection =
        sectionData;

    currentItem =
        null;

    renderSectionProperties(
        sectionData
    );
    switchMobileTab('builder');
}

async function refreshInspectionTypeDropdown(template, requestId)
{
    const select = document.getElementById('propInspectionType');
    if (!select || !template || !template.SectionID) return;

    const selectedCode = template.InspectionTypeCode || '';
    try {
        const raw = await promisifyPageMethod(PageMethods.GetInspectionTypes, template.SectionID);
        if (!isTemplatePropertiesRequestCurrent(requestId) ||
            document.getElementById('propInspectionType') !== select) return;
        const types = JSON.parse(raw || '[]');
        select.innerHTML = '';
        select.add(new Option('-- Select Inspection Type --', ''));
        types.forEach(function(item) {
            select.add(new Option(item.InspectionTypeCode + ' - ' + item.InspectionTypeName, item.InspectionTypeCode));
        });
        if (selectedCode && !types.some(function(x) { return x.InspectionTypeCode === selectedCode; }))
            select.add(new Option(selectedCode + ' (inactive/unavailable)', selectedCode));
        select.value = selectedCode;
        // Inspection Type is template metadata, independent of version read-only state.
        select.disabled = false;
    } catch (ex) {
        if (!isTemplatePropertiesRequestCurrent(requestId) ||
            document.getElementById('propInspectionType') !== select) return;
        select.innerHTML = '';
        select.add(new Option('Failed to load inspection types', ''));
        console.error(ex);
    }
}
function markTemplateNameDirty(template, value)
{
    if (!template)
        return;

    const nextName = String(value == null ? "" : value);
    const currentName = String(template.TemplateName == null ? "" : template.TemplateName);
    if (currentName === nextName)
        return;

    const sectionId = template.SectionID;
    const runtimeTemplateId = template.RuntimeTemplateID;
    const node = sectionId != null && runtimeTemplateId != null
        ? getTemplateCache(sectionId, runtimeTemplateId)
        : null;

    template.TemplateName = nextName;
    template.TemplateNameDirty = true;

    if (node && node.Template) {
        node.Template.TemplateName = nextName;
        node.Template.TemplateNameDirty = true;
        template = node.Template;
    }

    if (currentTemplate && runtimeTemplateId != null &&
        String(currentTemplate.RuntimeTemplateID) === String(runtimeTemplateId) &&
        String(currentTemplate.SectionID) === String(sectionId)) {
        currentTemplate.TemplateName = nextName;
        currentTemplate.TemplateNameDirty = true;
    }

    templateCache.Dirty = true;
    refreshTemplateExplorerName(template);
    evaluateDirtyState();
    scheduleTemplateSessionDraftSave();
}

function markTemplateMetadataDirty(template) {
    if (!template) return;

    template.MetadataDirty = true;
    templateCache.Dirty = true;

    // Save All reads metadata from the canonical template cache node.
    // Keep it synchronized even if a tag's click handler captured an older object.
    const sectionId = template.SectionID;
    const runtimeTemplateId = template.RuntimeTemplateID;
    const node = sectionId != null && runtimeTemplateId != null
        ? getTemplateCache(sectionId, runtimeTemplateId)
        : null;
    if (node && node.Template) {
        node.Template.MetadataDirty = true;
        node.Template.TemplateType = template.TemplateType;
        node.Template.InspectionTypeCode = template.InspectionTypeCode;
        node.Template.InspectionTypeDetailCode = template.InspectionTypeDetailCode;
        node.Template.CompanyScope = template.CompanyScope;
    }

    if (currentTemplate && runtimeTemplateId != null &&
        String(currentTemplate.RuntimeTemplateID) === String(runtimeTemplateId)) {
        currentTemplate.MetadataDirty = true;
        currentTemplate.InspectionTypeDetailCode = template.InspectionTypeDetailCode;
        if (node && node.Template) currentTemplate = node.Template;
    }
    scheduleTemplateSessionDraftSave();
}

function getTemplateInspectionDetailCodes(template) {
    return String(template && template.InspectionTypeDetailCode || "")
        .split(";").map(code => code.trim()).filter(Boolean);
}

function renderTemplateInspectionDetailTags(template, details) {
    const host = document.getElementById("propInspectionDetailList");
    if (!host) return;
    const selectedCodes = getTemplateInspectionDetailCodes(template);
    const term = String((document.getElementById("txtInspectionDetailSearch") || {}).value || "").trim().toLowerCase();
    host.innerHTML = "";
    if (!details || !details.length) {
        host.innerHTML = '<div class="small text-muted">Tidak ada Inspection Detail aktif.</div>';
        return;
    }
    details.forEach(function(item) {
        const code = String(item.InspectionTypeDetailCode || "");
        const name = String(item.InspectionTypeDetailName || "");
        const row = document.createElement("label");
        row.className = "d-flex align-items-start gap-2 py-1 px-1 border-bottom small";
        row.style.cursor = "pointer";
        row.style.display = (!term || (code + " " + name).toLowerCase().indexOf(term) >= 0) ? "flex" : "none";
        const check = document.createElement("input");
        check.type = "checkbox";
        check.className = "form-check-input mt-1";
        check.checked = selectedCodes.indexOf(code) >= 0;
        check.disabled = false;
        check.addEventListener("change", function() {
            const next = getTemplateInspectionDetailCodes(template).filter(x => x !== code);
            if (this.checked) next.push(code);
            template.InspectionTypeDetailCode = next.join(";");
            markTemplateMetadataDirty(template);
            refreshInspectionDetailDropdown(template);
        });
        const text = document.createElement("span");
        text.className = "min-w-0";
        const strong = document.createElement("strong");
        strong.textContent = code;
        const desc = document.createElement("span");
        desc.className = "text-muted ms-1";
        desc.textContent = name;
        text.appendChild(strong);
        text.appendChild(desc);
        row.appendChild(check);
        row.appendChild(text);
        host.appendChild(row);
    });
    if (!host.children.length) host.innerHTML = '<div class="small text-muted">Tidak ada detail yang cocok.</div>';
}

async function refreshInspectionDetailDropdown(template, requestId) {
    const host = document.getElementById("propInspectionDetailList");
    if (!host || !template) return;
    const typeCode = template.InspectionTypeCode || "";
    const selectAll = document.getElementById("btnSelectAllInspectionDetails");
    const unselectAll = document.getElementById("btnUnselectAllInspectionDetails");
    const search = document.getElementById("txtInspectionDetailSearch");
    if (!typeCode) {
        host.innerHTML = '<div class="small text-muted">Pilih Inspection Type terlebih dahulu.</div>';
        if (selectAll) selectAll.disabled = true;
        if (unselectAll) unselectAll.disabled = true;
        return;
    }
    if (selectAll) selectAll.disabled = false;
    if (unselectAll) unselectAll.disabled = false;
    try {
        const raw = await promisifyPageMethod(PageMethods.GetInspectionTypeDetails, typeCode);
        if (!isTemplatePropertiesRequestCurrent(requestId) ||
            document.getElementById("propInspectionDetailList") !== host) return;
        const details = JSON.parse(raw || "[]");
        renderTemplateInspectionDetailTags(template, details);
        if (selectAll) selectAll.disabled = !details.length;
        if (unselectAll) unselectAll.disabled = !details.length;
        if (search) {
            search.oninput = function() {
                renderTemplateInspectionDetailTags(template, details);
            };
        }
        if (selectAll) {
            selectAll.onclick = function() {
                template.InspectionTypeDetailCode = details.map(x => String(x.InspectionTypeDetailCode)).join(";");
                markTemplateMetadataDirty(template);
                refreshInspectionDetailDropdown(template);
            };
        }
        if (unselectAll) {
            unselectAll.onclick = function() {
                template.InspectionTypeDetailCode = "";
                markTemplateMetadataDirty(template);
                refreshInspectionDetailDropdown(template);
            };
        }
    } catch (ex) {
        if (!isTemplatePropertiesRequestCurrent(requestId) ||
            document.getElementById("propInspectionDetailList") !== host) return;
        host.innerHTML = '<div class="small text-danger">Failed to load inspection details.</div>';
        console.error(ex);
    }
}
async function showTemplateRootProperties(template, version)
{
    const propertiesRequestId = ++templatePropertiesLoadRequestId;
    const panel =
        document.querySelector(
            '#panel-properties .panel-content'
        );
    if (!panel)
        return;
    let rightPanelSub = "";
    if (version) {
        rightPanelSub = showVersionProperties(version, true);
    }
    // Template Name is a root-level property. It remains editable whenever at
    // least one Draft exists, even when other Version states make the rest of
    // the Properties panel read-only.
    const canEditTemplateName = templateHasDraftVersion(template);
    panel.innerHTML = `
        <div class="prop-group">
            <div class="prop-group-header">
                ${template.IDTemplate == 0
                    ? "New Template"
                    : "Template Properties"}
            </div>
            <div class="prop-group-body">
                <div class="mb-3">
                    <label class="form-label">
                        Template No
                    </label>
                    <input
                        id="propTemplateNo" data-field="TemplateNo"
                        type="text"
                        class="form-control form-control-compact"
                        value="${template.TemplateNo || ''}"
                        maxlength="${dbLength.TemplateNo}"
                        ${isReadonlyMode ? 'disabled' : ''}>
                </div>
                <div class="mb-3">
                    <label class="form-label">
                        Template Name
                    </label>
                    <input
                        id="propTemplateName" data-field="TemplateName"
                        type="text"
                        class="form-control form-control-compact"
                        value="${template.TemplateName || ''}"
                        maxlength="${dbLength.TemplateName}"
                        ${canEditTemplateName ? '' : 'disabled'}>
                </div>
                <div class="mb-3">
                    <label class="form-label">
                        Section ID
                    </label>
                    <input
                        type="text"
                        class="form-control form-control-compact"
                        value="${template.SectionID || ''}"
                        disabled>
                </div>

                ${rightPanelSub}
            </div>
        </div>
    `;
    const templateNameInput = document.getElementById("propTemplateName");
    if (templateNameInput && canEditTemplateName) {
        const updateTemplateName = function() {
            markTemplateNameDirty(template, this.value);
        };
        // input captures typing/paste immediately; change is a fallback for
        // browser autofill and edits committed when the user presses TAB.
        templateNameInput.addEventListener("input", updateTemplateName);
        templateNameInput.addEventListener("change", updateTemplateName);
    }

    if (version) {
        // The first Draft renders version properties inside the Template root panel;
        // wire the same version controls used by the regular Version Properties panel.
        showVersionPropertiesEvent(version);
        bindGroupEquipmentDropdown(version.GroupEquipment || "");
    }
    if (!isReadonlyMode)
    {
        document
            .getElementById(
                "propTemplateNo"
            )
            .addEventListener(
                "change",
                function ()
                {
                    template.TemplateNo =
                        this.value;
                    // templateCache.Dirty =
                    //     true;
                    markCurrentVersionDirty();
                    // refreshCurrentTemplateExplorer();
                    // Refresh the explorer only; keep Template Properties selected.
                    refreshCurrentTemplateExplorer();
                }
            );
        await bindGroupEquipmentDropdown(
            template.GroupEquipment
        );
        if (!isTemplatePropertiesRequestCurrent(propertiesRequestId)) return;
        const templateNoInput = document.getElementById("propTemplateNo");
        if (templateNoInput) templateNoInput.focus();
    }
    await appendTemplateMetadataControls(template, propertiesRequestId);
    if (!isTemplatePropertiesRequestCurrent(propertiesRequestId)) return;

    if (rightPanelSub != "") {
        showVersionPropertiesEvent(version);
        refreshTemplateTypeDependentFields(template);
    }
}
async function appendTemplateMetadataControls(template, requestId)
{
    const body = document.querySelector('#panel-properties .panel-content .prop-group-body');
    if (!body || document.getElementById('propTemplateType')) return;

    template.TemplateType = template.TemplateType || "W";
    template.CompanyScope = template.CompanyScope || "S";
    template.InspectionTypeCode = template.InspectionTypeCode || "";
    template.InspectionTypeDetailCode = template.InspectionTypeDetailCode || "";

    const section = document.createElement('div');
    section.className = 'border-top mt-3 pt-3';
    section.innerHTML =
        '<ul class="nav nav-tabs mb-3" role="tablist">' +
            '<li class="nav-item" role="presentation"><button class="nav-link active" id="tplMetaTab" data-bs-toggle="tab" data-bs-target="#tplMetaPane" type="button" role="tab">Template</button></li>' +
            '<li class="nav-item" role="presentation"><button class="nav-link" id="tplCompanyTab" data-bs-toggle="tab" data-bs-target="#tplCompanyPane" type="button" role="tab">Company</button></li>' +
            '<li class="nav-item" id="tplEmployeeTabItem" role="presentation" style="display:none;"><button class="nav-link" id="tplEmployeeTab" title="Employee Assignment" aria-label="Employee Assignment" data-bs-toggle="tab" data-bs-target="#tplEmployeePane" type="button" role="tab">Employees</button></li>' +
        '</ul>' +
        '<div class="tab-content">' +
            '<div class="tab-pane fade show active" id="tplMetaPane" role="tabpanel">' +
                '<div class="mb-3">' +
                    '<label class="form-label">Template Type</label>' +
                    '<select id="propTemplateType" class="form-select form-select-compact" ' + (isReadonlyMode ? 'disabled' : '') + '>' +
                        '<option value="W">PM / WO</option><option value="I">Inspection</option>' +
                    '</select>' +
                '</div>' +
                '<div class="mb-3" id="inspectionTypeField" style="display:none;">' +
                    '<label class="form-label">Inspection Type</label>' +
                    '<select id="propInspectionType" class="form-select form-select-compact"><option value="">Loading...</option></select>' +
                    '<div class="form-text">Filtered by SectionID ' + escapeHtml(template.SectionID || '') + '.</div>' +
                '</div>' +
                '<div class="mb-3" id="inspectionDetailField" style="display:none;">' +
                    '<label class="form-label">Inspection Detail <span class="text-muted">(optional, multiple)</span></label>' +
                    '<div class="d-flex flex-wrap gap-2 align-items-center mb-2">' +
                        '<input type="search" id="txtInspectionDetailSearch" class="form-control form-control-sm" placeholder="Search detail code / name..." style="flex:1 1 180px;min-width:0;" />' +
                        '<button type="button" id="btnSelectAllInspectionDetails" class="btn btn-sm btn-outline-primary text-nowrap py-1 px-2">Select All</button>' +
                        '<button type="button" id="btnUnselectAllInspectionDetails" class="btn btn-sm btn-outline-secondary text-nowrap py-1 px-2">Unselect All</button>' +
                    '</div>' +
                    '<div id="propInspectionDetailList" class="border rounded p-2 inspection-detail-code-scroll" style="min-width:0;"></div>' +
                    '<div class="form-text">Centang detail code yang diperbolehkan. Hilangkan centang untuk menghapus. Tidak ada yang dicentang = semua detail diperbolehkan.</div>' +
                '</div>' +
                '<div class="mb-3">' +
                    '<label class="form-label">Company Scope</label>' +
                    '<select id="propCompanyScope" class="form-select form-select-compact">' +
                        '<option value="S">Selected Company / Gedung</option><option value="A">All Company / Gedung</option>' +
                    '</select>' +
                '</div>' +
            '</div>' +
            '<div class="tab-pane fade" id="tplCompanyPane" role="tabpanel">' +
                '<div class="small text-muted mb-2">For Selected Company, choose the locations where this template applies.</div>' +
                '<div id="templateCompanyAssignments" class="small text-muted">Loading...</div>' +
            '</div>' +
            '<div class="tab-pane fade" id="tplEmployeePane" role="tabpanel">' +
                '<div class="small text-muted mb-2">Employees must match the template SectionID and company/location scope. Assign each employee explicitly. <strong>Changes are saved immediately when you change a checkbox; Save All Template is not required.</strong></div>' +
                '<div id="templateEmployeeAssignments" class="small text-muted">Loading...</div>' +
            '</div>' +
        '</div>';
    body.appendChild(section);

    const typeSelect = document.getElementById('propTemplateType');
    const scopeSelect = document.getElementById('propCompanyScope');
    const inspectionSelect = document.getElementById('propInspectionType');
    const inspectionDetailSelect = document.getElementById('propInspectionDetail');
    typeSelect.value = template.TemplateType;
    scopeSelect.value = template.CompanyScope;

    const markMetadataDirty = function() {
        markTemplateMetadataDirty(template);
    };

    typeSelect.addEventListener('change', async function() {
        template.TemplateType = this.value;
        if (template.TemplateType !== 'I') {
            template.InspectionTypeCode = '';
            template.InspectionTypeDetailCode = '';
        }
        markMetadataDirty();
        if (template.TemplateType === 'I')
            await refreshInspectionTypeDropdown(template);
        await refreshInspectionDetailDropdown(template);
        await appendTemplateMetadataRefresh(template);
    });

    scopeSelect.addEventListener('change', async function() {
        template.CompanyScope = this.value;
        markMetadataDirty();
        await renderTemplateCompanyAssignments(template);
        if (template.TemplateType === 'I')
            await renderTemplateEmployeeAssignments(template);
    });

    await refreshInspectionTypeDropdown(template, requestId);
    if (!isTemplatePropertiesRequestCurrent(requestId)) return;
    await refreshInspectionDetailDropdown(template, requestId);
    if (!isTemplatePropertiesRequestCurrent(requestId)) return;

    inspectionSelect.addEventListener('change', async function() {
        template.InspectionTypeCode = this.value;
        template.InspectionTypeDetailCode = '';
        markMetadataDirty();
        await refreshInspectionDetailDropdown(template);
    });

    // Reload the eligible employee list whenever the Employees tab is opened,
    // so newly added UTL_User / HRD employee records can appear without reopening the template.
    const employeeTab = document.getElementById('tplEmployeeTab');
    if (employeeTab) {
        employeeTab.addEventListener('shown.bs.tab', async function() {
            if (template.TemplateType === 'I')
                await renderTemplateEmployeeAssignments(template);
        });
    }

    await appendTemplateMetadataRefresh(template, requestId);
}
function refreshTemplateTypeDependentFields(template)
{
    const type = String(template && template.TemplateType || "W").trim().toUpperCase();
    const isPMWO = type === "W" || type === "P";
    const groupField = document.getElementById("versionGroupEquipmentField");
    if (groupField)
        groupField.style.display = isPMWO ? "" : "none";
}

async function appendTemplateMetadataRefresh(template, requestId)
{
    const isInspection = template.TemplateType === 'I';
    const inspectionField = document.getElementById('inspectionTypeField');
    const inspectionDetailField = document.getElementById('inspectionDetailField');
    const employeeTab = document.getElementById('tplEmployeeTabItem');
    if (inspectionField) inspectionField.style.display = isInspection ? '' : 'none';
    if (inspectionDetailField) inspectionDetailField.style.display = isInspection ? '' : 'none';
    refreshTemplateTypeDependentFields(template);
    if (employeeTab) employeeTab.style.display = isInspection ? '' : 'none';
    const activePane = document.querySelector('#tplEmployeePane.show.active');
    if (!isInspection && activePane) {
        const generalTab = document.getElementById('tplMetaTab');
        if (generalTab && window.bootstrap && bootstrap.Tab)
            bootstrap.Tab.getOrCreateInstance(generalTab).show();
    }

    await renderTemplateCompanyAssignments(template, requestId);
    if (!isTemplatePropertiesRequestCurrent(requestId)) return;
    if (isInspection) await renderTemplateEmployeeAssignments(template, requestId);
}
async function renderTemplateCompanyAssignments(template, requestId)
{
    const host = document.getElementById('templateCompanyAssignments');
    if (!host) return;
    if (template.CompanyScope === 'A') {
        host.textContent = 'All Company / Gedung: this template is available across all properties.';
        return;
    }
    const isNewTemplate = !template.IDTemplate || Number(template.IDTemplate) <= 0;
    if (!isNewTemplate && template.MetadataDirty) {
        host.textContent = 'Save Template settings first, then edit company/location assignments.';
        return;
    }
    try {
        const raw = await promisifyPageMethod(PageMethods.GetTemplateCompanyLocations, String(template.IDTemplate), companyId, locationId, getLoginData().employeeid);
        if (!isTemplatePropertiesRequestCurrent(requestId) ||
            document.getElementById('templateCompanyAssignments') !== host) return;
        const rows = JSON.parse(raw || '[]');
        host.innerHTML = '';
        if (!rows.length) {
            host.textContent = 'No active company/location pairs are assigned to your PIP access.';
            return;
        }
        if (isNewTemplate) {
            const defaultInfo = document.createElement('div');
            defaultInfo.className = 'alert alert-info py-2 px-2 mb-2';
            defaultInfo.textContent = 'Default Company/Gedung: ' + companyId + ' / ' + locationId +
                ' (selected automatically and saved with the template). Save All first to add other properties.';
            host.appendChild(defaultInfo);
        }
        const table = document.createElement('table');
        table.className = 'table table-sm align-middle';
        table.innerHTML = '<thead><tr><th>Use</th><th>Company</th><th>Location</th></tr></thead><tbody></tbody>';
        const tbody = table.querySelector('tbody');
        rows.forEach(function(row) {
            const tr = document.createElement('tr');
            const tdCheck = document.createElement('td');
            const check = document.createElement('input');
            check.type = 'checkbox';
            check.className = 'form-check-input';
            check.checked = !!row.IsAssigned;
            // Keep the current property selected so the editor does not lose access mid-session.
            check.disabled = isNewTemplate ||
                (String(row.CompanyID) === String(companyId) && String(row.LocationID) === String(locationId));
            if (check.disabled && !isReadonlyMode) {
                if (isNewTemplate)
                    check.title = 'The default Company/Gedung will be saved with the new template. Save it first to add other properties.';
                else if (String(row.CompanyID) === String(companyId) && String(row.LocationID) === String(locationId))
                    check.title = 'To remove this property, open the template from another assigned property.';
            }
            check.addEventListener('change', async function() {
                const oldValue = !this.checked;
                try {
                    showLoading();
                    const result = await promisifyPageMethod(
                        PageMethods.SetTemplateCompanyLocation,
                        String(template.IDTemplate), row.CompanyID, row.LocationID,
                        this.checked ? 'ADD' : 'REMOVE', getLoginData().employeeid, companyId, locationId
                    );
                    hideLoading();
                    if (!result.success) {
                        this.checked = oldValue;
                        alert(result.message || 'Unable to update company/location assignment.');
                        return;
                    }
                    if (template.TemplateType === 'I') await renderTemplateEmployeeAssignments(template);
                    // Keep the current editor state; a full explorer reload clears the builder/properties panels.
                } catch (ex) {
                    hideLoading();
                    this.checked = oldValue;
                    alert(ex.message || ex);
                }
            });
            tdCheck.appendChild(check);
            const tdCompany = document.createElement('td');
            tdCompany.textContent = row.CompanyName + ' (' + row.CompanyID + ')';
            const tdLocation = document.createElement('td');
            tdLocation.textContent = row.LocationName + ' (' + row.LocationID + ')';
            tr.appendChild(tdCheck);
            tr.appendChild(tdCompany);
            tr.appendChild(tdLocation);
            tbody.appendChild(tr);
        });
        host.appendChild(table);
    } catch (ex) {
        if (!isTemplatePropertiesRequestCurrent(requestId) ||
            document.getElementById('templateCompanyAssignments') !== host) return;
        host.textContent = 'Failed to load company/location assignments.';
        console.error(ex);
    }
}
async function renderTemplateEmployeeAssignments(template, requestId)
{
    const host = document.getElementById('templateEmployeeAssignments');
    const renderTemplateId = String(template && template.IDTemplate || '');
    const isCurrentTemplate = function() {
        return currentTemplate && String(currentTemplate.IDTemplate || '') === renderTemplateId;
    };
    if (!host) return;
    if (template.TemplateType !== 'I') {
        host.textContent = 'Employee assignment is only available for Inspection templates.';
        return;
    }
    if (!template.IDTemplate || Number(template.IDTemplate) <= 0) {
        host.textContent = 'Save All Template first so the template gets an ID. Then you can assign employees here; the active employee list is filtered by SectionID and permitted company/location scope.';
        return;
    }
    if (template.MetadataDirty) {
        host.textContent = 'Save Template settings first, then assign employees.';
        return;
    }
    try {
        const raw = await promisifyPageMethod(PageMethods.GetTemplateEmployees, String(template.IDTemplate), template.SectionID, companyId, locationId, getLoginData().employeeid);
        const rows = JSON.parse(raw || '[]');
        if (!isCurrentTemplate() || !isTemplatePropertiesRequestCurrent(requestId) ||
            document.getElementById('templateEmployeeAssignments') !== host) return;
        host.innerHTML = '';
        if (!rows.length) {
            host.textContent = 'No active employees found for this SectionID and company/location scope.';
            return;
        }

        const toolbar = document.createElement('div');
        toolbar.className = 'd-flex flex-wrap gap-2 align-items-center mb-2';
        const search = document.createElement('input');
        search.type = 'search';
        search.className = 'form-control form-control-sm';
        search.placeholder = 'Search employee name or NIK...';
        search.setAttribute('aria-label', 'Search employee name or NIK');
        search.style.flex = '1 1 220px';
        search.style.minWidth = '180px';
        const sortLabel = document.createElement('label');
        sortLabel.className = 'd-flex align-items-center gap-1 small text-nowrap mb-0';
        sortLabel.textContent = 'Sort by';
        const sortBy = document.createElement('select');
        sortBy.className = 'form-select form-select-sm';
        sortBy.style.width = 'auto';
        sortBy.setAttribute('aria-label', 'Sort employees by');
        sortBy.innerHTML = '<option value="nik">NIK</option><option value="name">Name</option>';
        sortLabel.appendChild(sortBy);
        const assignAll = document.createElement('button');
        assignAll.type = 'button';
        assignAll.className = 'btn btn-sm btn-outline-primary text-nowrap';
        assignAll.textContent = 'Assign All';
        assignAll.disabled = false;
        const unselectAll = document.createElement('button');
        unselectAll.type = 'button';
        unselectAll.className = 'btn btn-sm btn-outline-danger text-nowrap';
        unselectAll.textContent = 'Remove All';
        const removeSelected = document.createElement('button');
        removeSelected.type = 'button';
        removeSelected.className = 'btn btn-sm btn-outline-danger text-nowrap';
        removeSelected.textContent = 'Remove Selected';
        const clearSearch = document.createElement('button');
        clearSearch.type = 'button';
        clearSearch.className = 'btn btn-sm btn-outline-secondary text-nowrap';
        clearSearch.textContent = 'Clear Search';
        const searchRow = document.createElement('div');
        searchRow.className = 'd-flex flex-wrap gap-2 align-items-center w-100';
        searchRow.appendChild(search);
        searchRow.appendChild(sortLabel);
        const actionButtons = document.createElement('div');
        actionButtons.className = 'd-flex flex-wrap gap-1 align-items-center w-100';
        [assignAll, unselectAll, removeSelected, clearSearch].forEach(function(button) {
            button.className += ' py-1 px-2 small';
            actionButtons.appendChild(button);
        });
        toolbar.appendChild(searchRow);
        toolbar.appendChild(actionButtons);
        host.appendChild(toolbar);

        const table = document.createElement('table');
        table.className = 'table table-sm align-middle';
        table.innerHTML = '<thead><tr><th>Assign</th><th>Select</th><th>NIK</th></tr></thead><tbody></tbody>';
        const tbody = table.querySelector('tbody');
        const employeeRows = [];
        rows.forEach(function(row) {
            const tr = document.createElement('tr');
            const tdCheck = document.createElement('td');
            const check = document.createElement('input');
            check.type = 'checkbox';
            check.className = 'form-check-input';
            check.checked = !!row.IsAssigned;
            check.disabled = false;
            check.addEventListener('change', async function() {
                const oldValue = !this.checked;
                try {
                    showLoading();
                    const result = await promisifyPageMethod(
                        PageMethods.SetTemplateEmployeeAssignment,
                        String(template.IDTemplate), row.EmployeeID,
                        this.checked ? 'ADD' : 'REMOVE', getLoginData().employeeid, companyId, locationId
                    );
                    hideLoading();
                    if (!result.success) {
                        this.checked = oldValue;
                        alert(result.message || 'Unable to update employee assignment.');
                    } else {
                        row.IsAssigned = this.checked;
                    }
                } catch (ex) {
                    hideLoading();
                    this.checked = oldValue;
                    alert(ex.message || ex);
                }
            });
            tdCheck.appendChild(check);
            const tdSelect = document.createElement('td');
            const bulkCheck = document.createElement('input');
            bulkCheck.type = 'checkbox';
            bulkCheck.className = 'form-check-input';
            bulkCheck.setAttribute('aria-label', 'Select ' + row.EmployeeID + ' for bulk removal');
            tdSelect.appendChild(bulkCheck);
            const tdEmployee = document.createElement('td');
            tdEmployee.textContent = row.EmployeeID + ' - ' + row.Name;
            // const tdCompany = document.createElement('td');
            // tdCompany.textContent = row.CompanyID;
            // const tdLocation = document.createElement('td');
            // tdLocation.textContent = row.LocationID;
            tr.appendChild(tdCheck);
            tr.appendChild(tdSelect);
            tr.appendChild(tdEmployee);
            // tr.appendChild(tdCompany);
            // tr.appendChild(tdLocation);
            tbody.appendChild(tr);
            employeeRows.push({ row: row, element: tr, checkbox: check, bulkCheckbox: bulkCheck });
        });
        function applyEmployeeFilterAndSort() {
            const term = search.value.trim().toLowerCase();
            const sortedRows = employeeRows.slice().sort(function(a, b) {
                let compare;
                if (sortBy.value === 'name') {
                    compare = String(a.row.Name || '').localeCompare(String(b.row.Name || ''), undefined, { sensitivity: 'base' });
                } else {
                    compare = String(a.row.EmployeeID || '').localeCompare(String(b.row.EmployeeID || ''), undefined, { numeric: true, sensitivity: 'base' });
                }
                if (compare === 0) compare = String(a.row.EmployeeID || '').localeCompare(String(b.row.EmployeeID || ''), undefined, { numeric: true });
                return compare;
            });
            sortedRows.forEach(function(item) {
                const matches = (String(item.row.EmployeeID) + ' ' + String(item.row.Name)).toLowerCase().indexOf(term) >= 0;
                item.element.style.display = matches ? '' : 'none';
                tbody.appendChild(item.element);
            });
        }
        search.addEventListener('input', applyEmployeeFilterAndSort);
        sortBy.addEventListener('change', applyEmployeeFilterAndSort);
        clearSearch.addEventListener('click', function() {
            search.value = '';
            applyEmployeeFilterAndSort();
            search.focus();
        });
        applyEmployeeFilterAndSort();
        async function removeEmployeeAssignments(items, title, message) {
            const targets = (items || []).filter(item => item && item.row.IsAssigned);
            if (!targets.length) {
                showToast('Tidak ada employee yang perlu di-unassign.', 'info');
                return;
            }
            const confirmed = await showConfirmation({
                title: title,
                message: message + ' (' + targets.length + ' employee)',
                yesText: 'Remove'
            });
            if (!confirmed) return;
            assignAll.disabled = true;
            unselectAll.disabled = true;
            removeSelected.disabled = true;
            showLoading();
            let failed = null;
            try {
                for (const item of targets) {
                    const result = await promisifyPageMethod(
                        PageMethods.SetTemplateEmployeeAssignment,
                        String(template.IDTemplate), item.row.EmployeeID,
                        'REMOVE', getLoginData().employeeid, companyId, locationId
                    );
                    if (!result || !result.success)
                        throw new Error((result && result.message) || ('Unable to remove ' + item.row.EmployeeID));
                    item.row.IsAssigned = false;
                    item.checkbox.checked = false;
                    item.bulkCheckbox.checked = false;
                }
                showToast('Employee assignment berhasil dihapus (' + targets.length + ').', 'success');
            } catch (ex) {
                failed = ex;
                showToast(ex.message || String(ex), 'warning');
                await renderTemplateEmployeeAssignments(template);
            } finally {
                hideLoading();
                if (!failed) {
                    assignAll.disabled = false;
                    unselectAll.disabled = false;
                    removeSelected.disabled = false;
                }
            }
        }
        unselectAll.addEventListener('click', function() {
            removeEmployeeAssignments(employeeRows, 'Remove All Employees',
                'Hapus assignment seluruh employee yang saat ini ter-assign?');
        });
        removeSelected.addEventListener('click', function() {
            removeEmployeeAssignments(employeeRows.filter(item => item.bulkCheckbox.checked),
                'Remove Selected Employees', 'Hapus assignment employee yang dipilih?');
        });
        assignAll.addEventListener('click', async function() {
            const confirmed = await showConfirmation({
                title: 'Assign Template',
                message: 'Assign this template to all eligible active employees in the selected company/location scope?',
                yesText: 'Assign'
            });
            if (!confirmed) return;
            assignAll.disabled = true;
            showLoading();
            try {
                const result = await promisifyPageMethod(
                    PageMethods.SetTemplateAllEmployees,
                    String(template.IDTemplate), getLoginData().employeeid, companyId, locationId
                );
                if (!result || !result.success) {
                    showToast((result && result.message) || 'Unable to assign all employees.', 'warning');
                    return;
                }
                employeeRows.forEach(function(item) {
                    item.row.IsAssigned = true;
                    item.checkbox.checked = true;
                    item.bulkCheckbox.checked = false;
                });
                showToast('All eligible employees assigned. EmployeeList remains empty.', 'success');
            } catch (ex) {
                showToast(ex.message || String(ex), 'warning');
            } finally {
                hideLoading();
                assignAll.disabled = false;
            }
        });
        host.appendChild(table);
    } catch (ex) {
        if (!isCurrentTemplate() || !isTemplatePropertiesRequestCurrent(requestId) ||
            document.getElementById('templateEmployeeAssignments') !== host) return;
        host.textContent = 'Failed to load employee assignments.';
        console.error(ex);
    }
}
function hasDirtyTemplateMetadata()
{
    return Object.values(templateCache.sections || {}).some(function(section) {
        return Object.values(section.Templates || {}).some(function(node) {
            return !!(node.Template && (node.Template.MetadataDirty || node.Template.TemplateNameDirty));
        });
    });
}
async function saveDirtyTemplateMetadata()
{
    const pending = [];
    Object.values(templateCache.sections || {}).forEach(function(section) {
        Object.values(section.Templates || {}).forEach(function(node) {
            if (node.Template && (node.Template.MetadataDirty || node.Template.TemplateNameDirty))
                pending.push(node.Template);
        });
    });
    for (let i = 0; i < pending.length; i++) {
        const template = pending[i];
        if (!template.IDTemplate || Number(template.IDTemplate) <= 0)
            throw new Error('Template identity was not returned by Save All. Save the template draft first.');
        const metadataWasDirty = !!template.MetadataDirty;

        if (template.MetadataDirty) {
            const result = await promisifyPageMethod(
                PageMethods.SaveTemplateMetadata,
                String(template.IDTemplate),
                template.TemplateType || 'W',
                template.InspectionTypeCode || '',
                template.InspectionTypeDetailCode || '',
                template.CompanyScope || 'S',
                getLoginData().employeeid,
                companyId,
                locationId
            );
            if (!result || !result.success)
                throw new Error((result && result.message) || 'SaveTemplateMetadata returned no success response. Check the server-side WebMethod error details.');
            template.MetadataDirty = false;
        }

        if (template.TemplateNameDirty) {
            const templateName = String(template.TemplateName == null ? "" : template.TemplateName).trim();
            if (!templateName)
                throw new Error('Template Name is required.');
            if (templateName.length > dbLength.TemplateName)
                throw new Error('Template Name maksimal ' + dbLength.TemplateName + ' karakter.');

            const renameResult = await promisifyPageMethod(
                PageMethods.SaveTemplateName,
                String(template.IDTemplate),
                templateName
            );
            if (!renameResult || !renameResult.success)
                throw new Error((renameResult && renameResult.message) || 'SaveTemplateName returned no success response.');

            template.TemplateName = templateName;
            template.TemplateNameDirty = false;
            refreshTemplateExplorerName(template);
        }

        if (metadataWasDirty && currentTemplate &&
            Number(currentTemplate.IDTemplate) === Number(template.IDTemplate)) {
            await appendTemplateMetadataRefresh(template);
        }
    }
}
function refreshGroupEquipmentCaption(template)
{
    const txt =
        document.getElementById(
            "propTemplateGroupEquipment"
        );

    if (!txt)
        return;

    const row =
        groupEquipmentCache.find(
            x => x.GroupEquipment ==
                 template.GroupEquipment
        );

    txt.value =
        row
            ? row.GroupEquipment +
              " - " +
              row.GroupName
            : "";
}
async function loadGroupEquipment(forceReload)
{
    // Inspection templates do not use the legacy PM/WO Group Equipment master.
    const templateType = String(currentTemplate && currentTemplate.TemplateType || "W").trim().toUpperCase();
    if (templateType === "I")
        return [];

    const sectionId = String(currentTemplate && currentTemplate.SectionID || "");
    if (!sectionId)
        return [];

    // Cache even an empty result. A Section with no Group Equipment is valid.
    if (!forceReload && groupEquipmentCacheSectionId === sectionId)
        return groupEquipmentCache;

    const result = await promisifyPageMethod(
        PageMethods.GetGroupEquipment,
        companyId, locationId, sectionId
    );
    const rows = typeof result === "string"
        ? JSON.parse(result || "[]")
        : (result || []);

    groupEquipmentCache = Array.isArray(rows) ? rows : [];
    groupEquipmentCacheSectionId = sectionId;
    return groupEquipmentCache;
}

async function bindGroupEquipmentDropdown(selectedValue)
{
    const ddl = document.getElementById("propTemplateGroupEquipment");

    // Inspection templates use Inspection Type / Detail metadata, not Master Equipment.
    const templateType = String(currentTemplate && currentTemplate.TemplateType || "W").trim().toUpperCase();
    if (templateType === "I") {
        if (ddl) {
            ddl.innerHTML = "";
            ddl.disabled = true;
        }
        const groupField = document.getElementById("versionGroupEquipmentField");
        if (groupField) groupField.style.display = "none";
        return;
    }

    if (!ddl) return;

    ddl.disabled = isReadonlyMode;
    ddl.innerHTML = "";
    ddl.appendChild(new Option("-- Select Group Equipment --", ""));

    // Keep a saved value visible without requiring the lookup to succeed.
    const selected = String(selectedValue || "");
    if (selected) {
        ddl.appendChild(new Option(selected, selected));
        ddl.value = selected;
    }

    const sectionId = String(currentTemplate && currentTemplate.SectionID || "");
    const hasSectionCache = groupEquipmentCacheSectionId === sectionId;
    if (hasSectionCache) {
        groupEquipmentCache.forEach(function(item) {
            if (!Array.from(ddl.options).some(function(option) {
                return option.value === String(item.GroupEquipment);
            })) {
                ddl.appendChild(new Option(
                    item.GroupEquipment + " - " + (item.Description || ""),
                    item.GroupEquipment
                ));
            }
        });
    }
    ddl.dataset.groupEquipmentLoaded = hasSectionCache ? "1" : "0";
    if (ddl.dataset.groupEquipmentSectionId !== sectionId) {
        ddl.dataset.groupEquipmentSectionId = sectionId;
        ddl.dataset.groupEquipmentLoadFailed = "0";
    }

    // Load lookup choices only when the user opens the field. A failed lookup
    // is not retried on every focus; this prevents repeated 500 requests/alerts.
    ddl.onfocus = async function() {
        if (this.disabled ||
            this.dataset.groupEquipmentLoaded === "1" ||
            this.dataset.groupEquipmentLoading === "1" ||
            this.dataset.groupEquipmentLoadFailed === "1")
            return;

        this.dataset.groupEquipmentLoading = "1";
        try {
            const rows = await loadGroupEquipment();
            const keepValue = String(
                (currentVersion && currentVersion.GroupEquipment) || selected || this.value || ""
            );

            this.innerHTML = "";
            this.appendChild(new Option("-- Select Group Equipment --", ""));
            rows.forEach(function(item) {
                this.appendChild(new Option(
                    item.GroupEquipment + " - " + (item.Description || ""),
                    item.GroupEquipment
                ));
            }, this);

            // Preserve a legacy value even if it is no longer in the master list.
            if (keepValue && !Array.from(this.options).some(function(option) {
                return option.value === keepValue;
            })) {
                this.appendChild(new Option(keepValue, keepValue));
            }
            this.value = keepValue;
            this.dataset.groupEquipmentLoaded = "1";
        } catch (ex) {
            this.dataset.groupEquipmentLoadFailed = "1";
            console.error("loadGroupEquipment error:", ex);
            showToast("Group Equipment gagal dimuat. Periksa koneksi/server, lalu reload halaman setelah perbaikan.", "warning");
        } finally {
            this.dataset.groupEquipmentLoading = "0";
        }
    };
}
function selectSubSection(subSectionBox)
{
    if (!subSectionBox) return;
    const sectionId = Number(subSectionBox.dataset.sectionId);
    const subId = Number(subSectionBox.dataset.subsectionId);
    const section = currentVersionData?.Sections?.find(x => Number(x.RuntimeSectionID) === sectionId);
    const sub = section?.SubSections?.find(x => Number(x.RuntimeSubSectionID || x.IDSubSection) === subId);
    if (!section || !sub) return;

    document.querySelectorAll('.section-box').forEach(x => x.classList.remove('section-box-active'));
    document.querySelectorAll('.item-row').forEach(x => x.classList.remove('active-item'));
    document.querySelectorAll('.subsection-box').forEach(x => x.classList.remove('subsection-box-active'));
    subSectionBox.classList.add('subsection-box-active');

    currentSelectedSubSection = subSectionBox;
    currentSelectedSection = subSectionBox.closest('.section-box');
    currentSelectedItem = null;
    currentSection = section;
    currentItem = null;
    renderSubSectionProperties(section, sub);
    switchMobileTab('properties');
}
function renderSubSectionProperties(section, sub)
{
    const panel = document.querySelector('#panel-properties .panel-content');
    if (!panel) return;
    panel.innerHTML = `
        <div class="prop-group">
            <div class="prop-group-header">Sub-section Properties</div>
            <div class="prop-group-body">
                <div class="mb-3">
                    <label class="form-label" for="propSubSectionName">Sub-section Name</label>
                    <input id="propSubSectionName" type="text" class="form-control form-control-compact"
                        value="${escapeHtml(sub.SubSectionName || '')}" maxlength="200" ${isReadonlyMode ? 'disabled' : ''}>
                </div>
                <div class="form-text">Items inside this Sub-section move with it.</div>
            </div>
        </div>`;
    const input = document.getElementById('propSubSectionName');
    if (!input) return;
    input.addEventListener('input', function() {
        if (isReadonlyMode) return;
        sub.SubSectionName = this.value;
        const label = currentSelectedSubSection?.querySelector('.subsection-title');
        if (label) label.textContent = this.value;
        markCurrentVersionDirty();
    });
}
function renderSectionProperties(data)
{
    const panel =
        document.querySelector(
            '#panel-properties .panel-content'
        );
    if(!panel)
        return;
    panel.innerHTML=
    `
    <div class="prop-group">
        <div class="prop-group-header">
            Category Properties
        </div>
        <div class="prop-group-body">
            <div class="mb-3">
                <label class="form-label">
                    Category Name
                </label>
                <input
                    id="propSectionName"
                    type="text"
                    class="form-control form-control-compact"
                    value="${escapeHtml(
                        data.SectionName||''
                    )}"
                    ${isReadonlyMode?'disabled':''} maxlength="${dbLength.SectionName}"
                >
            </div>
        </div>
    </div>
    `;
    const txt=
        document.getElementById(
            'propSectionName'
        );
    if(txt)
    {
        txt.addEventListener(
            'input',
            function()
            {
                data.SectionName=
                    this.value;
                if(
                    currentSelectedSection
                )
                {
                    const lbl=
                        currentSelectedSection
                        .querySelector(
                            '.section-title-text'
                        );
                    if(lbl)
                    {
                        lbl.textContent=
                            this.value;
                        lbl.title=
                            this.value;
                    }
                }
                markCurrentVersionDirty();

                // templateCache.Dirty=
                //     true;
            }
        );
    }
}
// ========================================================
// ADD ITEM
// ========================================================
function addItem(sectionId)
{
    const section = sectionId != null && currentVersionData
        ? currentVersionData.Sections.find(x => Number(x.RuntimeSectionID) === Number(String(sectionId).replace('section-', '')))
        : currentSection;
    if (section) currentSection = section;
    if (!section)
    {
        showToast(
            "Select section first."
        );
        return;
    }
    const item = createNewItem();
    const allOrders = [...(section.Items || []).map(x => Number(x.DisplayOrder || 0)), ...(section.SubSections || []).map(x => Number(x.DisplayOrder || 0))];
    item.DisplayOrder = Math.max(0, ...allOrders) + 1;
    item.RuntimeSubSectionID = 0;
    item.IDSubSection = 0;
    section.Items.push(item);
    // templateCache.Dirty = true;
    markCurrentVersionDirty();
    renderVersionStructure(currentVersionData);
    focusItem(
        item.RuntimeItemID
    );    
    setTimeout(() =>
    {
        // const rows =
        //     document.querySelectorAll(
        //         '.item-row'
        //     );
        // if (rows.length > 0)
        // {
        //     selectItem(
        //         rows[
        //             rows.length - 1
        //         ]
        //     );
        // }
        const row =
            document.querySelector(
                `.item-row[data-id="${item.RuntimeItemID}"]`
            );

        if (row)
        {
            selectItem(row);
        }
        // showItemProperties(item);
    }, 50);
    switchMobileTab('properties');
}
function syncItemOrder()
{
    if (!currentVersionData || !Array.isArray(currentVersionData.Sections)) return false;

    const sections = currentVersionData.Sections;
    const itemByRuntimeId = new Map();
    const itemByDatabaseId = new Map();
    const subByRuntimeId = new Map();
    const subByDatabaseId = new Map();
    const itemOrigin = new Map();
    const buckets = new Map();
    const seenItems = new Set();
    const seenSubSections = new Set();
    const pendingItemUpdates = [];
    const pendingSubSectionUpdates = [];
    const unresolved = [];

    function addIdentity(map, rawID, entity, entityType) {
        const id = Number(rawID || 0);
        if (!Number.isFinite(id) || id === 0) return;
        if (map.has(id) && map.get(id) !== entity) {
            unresolved.push({ type: entityType, id: id, reason: "duplicate identity in the same ID namespace" });
            return;
        }
        map.set(id, entity);
    }

    sections.forEach(sec => {
        const originalItems = Array.isArray(sec.Items) ? sec.Items.slice() : [];
        const originalSubSections = Array.isArray(sec.SubSections) ? sec.SubSections.slice() : [];
        buckets.set(sec, {
            originalItems: originalItems,
            originalSubSections: originalSubSections,
            nextItems: [],
            nextSubSections: [],
            hasContainer: false
        });

        originalItems.forEach(item => {
            addIdentity(itemByRuntimeId, item.RuntimeItemID, item, 'Item RuntimeItemID');
            addIdentity(itemByDatabaseId, item.IDItem, item, 'Item IDItem');
            itemOrigin.set(item, sec);
        });
        originalSubSections.forEach(sub => {
            addIdentity(subByRuntimeId, sub.RuntimeSubSectionID, sub, 'Sub-section RuntimeSubSectionID');
            addIdentity(subByDatabaseId, sub.IDSubSection, sub, 'Sub-section IDSubSection');
        });
    });

    function resolveItem(row) {
        const runtimeID = Number(row.dataset.id || 0);
        const databaseID = Number(row.dataset.itemId || 0);
        const runtimeMatch = runtimeID !== 0 ? itemByRuntimeId.get(runtimeID) : null;
        const databaseMatch = databaseID !== 0 ? itemByDatabaseId.get(databaseID) : null;
        if ((runtimeID !== 0 && !runtimeMatch) || (databaseID !== 0 && !databaseMatch)) return null;
        if (runtimeMatch && databaseMatch && runtimeMatch !== databaseMatch) return null;
        return runtimeID !== 0 ? runtimeMatch : databaseMatch;
    }

    function resolveSubSection(element) {
        const runtimeID = Number(element.dataset.subsectionRuntimeId || 0);
        const databaseID = Number(element.dataset.subsectionDbId || 0);
        const runtimeMatch = runtimeID !== 0 ? subByRuntimeId.get(runtimeID) : null;
        const databaseMatch = databaseID !== 0 ? subByDatabaseId.get(databaseID) : null;
        if ((runtimeID !== 0 && !runtimeMatch) || (databaseID !== 0 && !databaseMatch)) return null;
        if (runtimeMatch && databaseMatch && runtimeMatch !== databaseMatch) return null;
        return runtimeID !== 0 ? runtimeMatch : databaseMatch;
    }

    sections.forEach(sec => {
        const sectionBox = document.querySelector('.section-box[data-id="' + sec.RuntimeSectionID + '"]');
        const topContainer = sectionBox && sectionBox.querySelector('.collapse > .items-container');
        const bucket = buckets.get(sec);
        if (!topContainer) return;

        bucket.hasContainer = true;
        let parentOrder = 0;

        Array.from(topContainer.children).forEach(child => {
            if (child.classList.contains('item-row')) {
                const item = resolveItem(child);
                if (!item) {
                    unresolved.push({ type: 'Item', id: child.dataset.id || child.dataset.itemId || '' });
                    return;
                }
                seenItems.add(item);
                pendingItemUpdates.push({
                    item: item,
                    runtimeSubSectionID: 0,
                    databaseSubSectionID: 0,
                    displayOrder: ++parentOrder
                });
                bucket.nextItems.push(item);
                return;
            }

            if (child.classList.contains('subsection-box')) {
                const sub = resolveSubSection(child);
                if (!sub) {
                    unresolved.push({ type: 'Sub-section', id: child.dataset.subsectionId || '' });
                    return;
                }

                seenSubSections.add(sub);
                pendingSubSectionUpdates.push({
                    sub: sub,
                    runtimeSectionID: Number(sec.RuntimeSectionID),
                    databaseSectionID: Number(sec.IDSection || 0),
                    displayOrder: ++parentOrder
                });
                bucket.nextSubSections.push(sub);

                let innerOrder = 0;
                child.querySelectorAll(':scope > .subsection-items > .item-row').forEach(row => {
                    const item = resolveItem(row);
                    if (!item) {
                        unresolved.push({ type: 'Item', id: row.dataset.id || row.dataset.itemId || '' });
                        return;
                    }
                    seenItems.add(item);
                    pendingItemUpdates.push({
                        item: item,
                        runtimeSubSectionID: Number(sub.RuntimeSubSectionID || sub.IDSubSection || 0),
                        databaseSubSectionID: Number(sub.IDSubSection || 0),
                        displayOrder: ++innerOrder
                    });
                    bucket.nextItems.push(item);
                });
            }
        });
    });

    // Never turn an unresolvable DOM node into an implicit database delete.
    if (unresolved.length) {
        console.error("[Template Builder] Could not resolve dragged checklist nodes; sync was not applied.", unresolved);
        return false;
    }

    // Keep model entities absent from a transient/stale DOM render.
    sections.forEach(sec => {
        const bucket = buckets.get(sec);
        bucket.originalSubSections.forEach(sub => {
            if (!seenSubSections.has(sub))
                bucket.nextSubSections.push(sub);
        });
        bucket.originalItems.forEach(item => {
            if (!seenItems.has(item)) {
                const originalOwner = itemOrigin.get(item);
                const ownerBucket = buckets.get(originalOwner);
                if (ownerBucket && !ownerBucket.nextItems.includes(item))
                    ownerBucket.nextItems.push(item);
            }
        });
    });

    pendingSubSectionUpdates.forEach(update => {
        update.sub.RuntimeSectionID = update.runtimeSectionID;
        update.sub.IDSection = update.databaseSectionID;
        update.sub.DisplayOrder = update.displayOrder;
    });
    pendingItemUpdates.forEach(update => {
        update.item.RuntimeSubSectionID = update.runtimeSubSectionID;
        update.item.IDSubSection = update.databaseSubSectionID;
        update.item.DisplayOrder = update.displayOrder;
    });

    sections.forEach(sec => {
        const bucket = buckets.get(sec);
        if (bucket.hasContainer) {
            sec.Items = bucket.nextItems;
            sec.SubSections = bucket.nextSubSections;
        }
    });

    return true;
}

function syncSectionOrder()
{
    if (!currentVersionData || !Array.isArray(currentVersionData.Sections)) return false;

    const sectionsContainer = document.getElementById('sectionsContainer');
    if (!sectionsContainer) return false;

    // A Section is always a top-level entity. Never infer a new hierarchy
    // from malformed DOM produced by an invalid drag/drop target.
    const renderedSections = Array.from(sectionsContainer.querySelectorAll('.section-box'));
    const topLevelSections = renderedSections.filter(function(element) {
        return element.parentElement === sectionsContainer;
    });
    if (renderedSections.length !== topLevelSections.length) {
        console.error("[Template Builder] Nested Section DOM detected; Section order sync was rejected.");
        return false;
    }

    const originalSections = currentVersionData.Sections.slice();
    const sectionByRuntimeId = new Map();
    originalSections.forEach(sec => {
        const runtimeID = Number(sec.RuntimeSectionID || 0);
        if (Number.isFinite(runtimeID) && runtimeID !== 0)
            sectionByRuntimeId.set(runtimeID, sec);
    });

    const orderedSections = [];
    const seenSections = new Set();
    document.querySelectorAll("#sectionsContainer>.section-box").forEach(element => {
        const runtimeID = Number(element.dataset.id || 0);
        const section = sectionByRuntimeId.get(runtimeID);
        if (section && !seenSections.has(section)) {
            orderedSections.push(section);
            seenSections.add(section);
        }
    });

    // A temporarily missing Section card must not be interpreted as deletion.
    originalSections.forEach(sec => {
        if (!seenSections.has(sec))
            orderedSections.push(sec);
    });

    // Keep both array order (for rendering) and persisted DisplayOrder in sync.
    orderedSections.forEach(function(section, index) {
        section.DisplayOrder = index + 1;
    });
    currentVersionData.Sections = orderedSections;
    return true;
}

function initItemSortable(container)
{
    if (container._sortable) container._sortable.destroy();
    if (isReadonlyMode) return;

    container._sortable = new Sortable(container, {
        group: { name:'shared-checklist', pull:true, put:true },
        draggable: '.item-row, .subsection-box',
        disabled: isReadonlyMode,
        animation: 150,
        handle: '.item-drag-handle, .subsection-drag-handle',
        ghostClass: 'sortable-ghost',
        onMove: function (evt) {
            const dragged = evt.dragged;
            const target = evt.to;

            if (!dragged || !target || !target.classList.contains('items-container'))
                return false;

            if (dragged.classList.contains('section-box'))
                return false;

            if (dragged.classList.contains('subsection-box')) {
                // A Sub-section may only reorder within its own Section's root list.
                if (target.classList.contains('subsection-items'))
                    return false;
                const sourceSection = evt.from && evt.from.closest('.section-box');
                const targetSection = target.closest('.section-box');
                return !!sourceSection && !!targetSection && sourceSection === targetSection;
            }

            if (dragged.classList.contains('item-row')) {
                // Items may move across Sections, and between root/Sub-section lists.
                return true;
            }

            return false;
        },
        onEnd: function () {
            if (!syncItemOrder()) {
                showToast("Perubahan drag-and-drop tidak dapat dipetakan dengan aman. Tampilan dikembalikan ke struktur terakhir.", "warning");
                renderVersionStructure(currentVersionData);
                return;
            }
            updateNumbers();
            updateItemCounts();
            markCurrentVersionDirty();
        }
    });
}

function initSortable() {
    const sectionsContainer = document.getElementById('sectionsContainer');
    if (!sectionsContainer)
        return;

    if (sectionSortable) {
        sectionSortable.destroy();
        sectionSortable = null;
    }

    // Read-only versions have no drag operations. Avoid creating a disabled
    // Sortable instance for every Section and Sub-section on each Version click.
    if (isReadonlyMode) {
        document.querySelectorAll('.items-container').forEach(function (container) {
            if (container._sortable) {
                container._sortable.destroy();
                container._sortable = null;
            }
        });
        return;
    }

    // Category/Section cards contain their own nested Sortable instances for
    // checklist items. Use an explicit draggable selector and Sortable's
    // fallback engine so the parent drag is not swallowed by nested/native
    // drag handling (notably on touch devices and browsers with HTML5 DnD quirks).
    sectionSortable = new Sortable(sectionsContainer, {
        // Sections may reorder inside this one root list, but cannot be
        // transferred into/out of nested Item/Sub-section Sortable lists.
        group: { name: 'sections-only', pull: false, put: false },
        animation: 150,
        draggable: '.section-box',
        handle: '.section-drag-handle',
        ghostClass: 'sortable-ghost',
        chosenClass: 'sortable-chosen',
        forceFallback: true,
        fallbackOnBody: true,
        fallbackTolerance: 5,
        touchStartThreshold: 4,
        delay: 100,
        delayOnTouchOnly: true,
        disabled: isReadonlyMode,
        onMove: function (evt) {
            const dragged = evt && evt.dragged;
            const target = evt && evt.to;
            const related = evt && evt.related;

            // The only valid destination for a Section is the root
            // sectionsContainer. A nested Section or any child Sortable target
            // is rejected before Sortable can commit the DOM move.
            if (!dragged || !dragged.classList.contains('section-box'))
                return false;
            if (target !== sectionsContainer)
                return false;
            if (dragged.parentElement !== sectionsContainer)
                return false;
            if (related && related !== sectionsContainer &&
                related.parentElement !== sectionsContainer)
                return false;

            return true;
        },
        onStart: function (evt) {
            if (evt && evt.item) {
                evt.item.classList.add('section-dragging');
            }
        },
        onEnd: function (evt) {
            if (evt && evt.item)
                evt.item.classList.remove('section-dragging');

            const allSections = Array.from(sectionsContainer.querySelectorAll('.section-box'));
            const hasNestedSection = allSections.some(function(section) {
                return section.parentElement !== sectionsContainer;
            });
            const endedAtRoot = !!evt &&
                evt.to === sectionsContainer &&
                evt.item &&
                evt.item.parentElement === sectionsContainer;

            if (!endedAtRoot || hasNestedSection || !syncSectionOrder()) {
                console.warn("[Template Builder] Invalid nested Section drop was rejected; restoring the last valid structure.");
                showToast("Section hanya boleh diurutkan pada level Section teratas. Drop ke dalam Section lain dibatalkan.", "warning");
                renderVersionStructure(currentVersionData);
                return;
            }

            updateNumbers();
            markCurrentVersionDirty();
        }
    });

    document.querySelectorAll('.items-container').forEach(function (container) {
        initItemSortable(container);
    });
}

// ========================================================
// EVENTS
// ========================================================
function bindGlobalEvents()
{
    // =========================
    // Collapse toggle icon
    // =========================
    document.body.addEventListener('show.bs.collapse', (e) => {
        const trigger = document.querySelector(
            `[data-bs-target="#${e.target.id}"]`
        );
        if (!trigger)
            return;
        const icon = trigger.querySelector('.toggle-icon');
        if (!icon)
            return;
        icon.classList.remove('bi-chevron-down');
        icon.classList.add('bi-chevron-up');
    });
    document.body.addEventListener('hide.bs.collapse', (e) => {
        const trigger = document.querySelector(
            `[data-bs-target="#${e.target.id}"]`
        );
        if (!trigger)
            return;
        const icon = trigger.querySelector('.toggle-icon');
        if (!icon)
            return;
        icon.classList.remove('bi-chevron-up');
        icon.classList.add('bi-chevron-down');
    });
    const btnSaveAll = document.getElementById('btnSaveAll');
    if (btnSaveAll) {
        btnSaveAll.addEventListener('click', function () {
            saveAllTemplate();
        });
    }

    // =========================
    // Add Section
    // =========================
    const addSectionBtn = document.getElementById('addSectionBtn');
    if (addSectionBtn) {
        addSectionBtn.addEventListener('click', function () {
            if (isReadonlyMode)
                return;
            addSection();
        });
    }
    document.body.addEventListener(
        'click',
        async function (e) {
            // DELETE GROUP
            if (e.target.closest('.delete-group-btn')) {
                e.stopPropagation();
                if (isReadonlyMode)
                    return;
                const btn =
                    e.target.closest('.delete-group-btn');
                const runtimeId = parseInt(btn.dataset.id);
                const index =
                    groupData.findIndex(
                        x =>
                            x.RuntimeGroupID ==
                            runtimeId
                    );

                if(index < 0)
                    return;

                let result = await showConfirmation({
                                    title: 'Delete Group',
                                    message: 'Delete this group configuration ?'
                                })
                if (!result)
                    return;

                const grp = groupData[index];
                // if(
                //     grp &&
                //     grp.IDGroup>0 
                // )
                // {
                //     templateCache.deleted.groups.push(
                //     {
                //         RuntimeTemplateID:
                //             currentTemplate.RuntimeTemplateID,

                //         ID:
                //             item.IDGroup
                //     });
                // }

                groupData.splice(index, 1);
                renderGroupTable();
                //evaluateDirtyState();
                markCurrentVersionDirty();
            }
        }
    );  
    // =========================
    // Add Item
    // =========================
    document.body.addEventListener(
        'click',
        function(e)
        {
            const btn =
                e.target.closest(
                    '.add-item-btn'
                );

            if(!btn)
                return;

            if(isReadonlyMode)
                return;

            const sectionBox =
                btn.closest(
                    '.section-box'
                );

            if(sectionBox)
            {
                selectSection(
                    sectionBox
                );
            }

            addItem();
        }
    );    
    // =========================
    // Select Sub-section
    // =========================
    document.body.addEventListener('click', function (e) {
        const header = e.target.closest('.subsection-header');
        if (!header || e.target.closest('.subsection-drag-handle') || e.target.closest('.bi-three-dots-vertical')) return;
        const box = header.closest('.subsection-box');
        if (box) selectSubSection(box);
    });
    document.body.addEventListener('keydown', function (e) {
        if (e.key !== 'Enter' && e.key !== ' ') return;
        const header = e.target.closest('.subsection-header');
        if (!header || e.target.closest('.subsection-drag-handle') || e.target.closest('.bi-three-dots-vertical')) return;
        e.preventDefault();
        const box = header.closest('.subsection-box');
        if (box) selectSubSection(box);
    });
    // =========================
    // Select Section
    // =========================
    document.body.addEventListener('click', function (e) {
        if (e.target.closest('.subsection-box')) return;
        const sectionHeader = e.target.closest('.section-box-header');
        if (!sectionHeader)
            return;
        if (
            e.target.closest('.section-menu-btn') ||
            e.target.closest('.editable-text') ||
            e.target.closest('.drag-handle') ||
            e.target.closest('.add-item-btn')
        )
        {
            return;
        }        
        const sectionBox = sectionHeader.closest('.section-box');
        selectSection(sectionBox);
    });
    // =========================
    // Select Item
    // =========================
    document.body.addEventListener('click', function (e) {
        const itemRow = e.target.closest('.item-row');
        if (!itemRow)
            return;
        if (
            e.target.closest('.item-menu-btn') ||
            e.target.closest('.editable-text') ||
            e.target.closest('.drag-handle')
        )
        {
            return;
        }        
        selectItem(itemRow);
    });
    // =========================
    // Dirty tracking
    // =========================
    document.body.addEventListener('input', function () {
        if (isReadonlyMode)
            return;
        //evaluateDirtyState();
        markCurrentVersionDirty();
    });
    
    // =========================
    // Hide context menu
    // =========================
    document.addEventListener(
        'click',
        function(e)
        {
            if(
                e.target.closest(
                    '.custom-context-menu'
                )
            )
                return;

            hideContextMenu();
        }
    );    
    //--------------------------------
    // ADD GROUP
    //--------------------------------

    document.body.addEventListener(
        'click',
        function(e)
        {
            const btn =
                e.target.closest(
                    '#addGroupBtn'
                );

            if(!btn)
                return;

            if(isReadonlyMode)
                return;

            // console.log("ADD GROUP");

            addGroup();
        }
    );
    const txtSearch =
        document.getElementById(
            "txtExplorerSearch"
        );

        if(txtSearch)
        {
            let timer=null;

            txtSearch.addEventListener(
                "input",
                function()
                {
                    clearTimeout(timer);

                    timer =
                    setTimeout(
                        refreshExplorerSearch,
                        250
                    );
                }
            );
        }
}

// --- SortableJS Initialization ---
        
function updateNumbers()
{
    const sections =
        document.querySelectorAll(
            '.section-box'
        );
    sections.forEach(
        (section, sIndex) =>
        {
            const secNum =
                sIndex + 1;
            const secNumSpan =
                section.querySelector(
                    '.section-number'
                );
            if (secNumSpan)
            {
                secNumSpan.textContent =
                    `${secNum}.`;
            }
            const items =
                section.querySelectorAll(
                    '.item-row'
                );
            items.forEach(
                (item, iIndex) =>
                {
                    const itemNumSpan =
                        item.querySelector(
                            '.item-number'
                        );
                    if (itemNumSpan)
                    {
                        itemNumSpan.textContent =
                            `${secNum}.${iIndex + 1}`;
                    }
                }
            );
        }
    );
}    
function updateItemCounts() {
    const sections = document.querySelectorAll('.section-box');
    sections.forEach(section => {
        const itemCount = section.querySelectorAll('.item-row').length;
    const badge = section.querySelector('.item-count');
    if(badge) {
        badge.textContent = `${itemCount} items`;
    }
});
}

// --- Tag Manager Class ---
// ======================================================
// TAG MANAGER
// ======================================================
class TagManager {
    constructor(containerId, initialTags = [], options = {}) {
        this.container = document.getElementById(containerId);
        this.tags = normalizeTagList(initialTags);
        this.maxTags = options.maxTags || 5;
        this.readonly = options.readonly || false;
        this.draggedIndex = null;
        this.onChange = options.onChange || null;
        this.render();
    }
    setTags(tags) {
        this.tags = normalizeTagList(tags);
        this.render();
    }
    getValue() {
        return this.tags.join(';');
    }
    render() {
        if (!this.container)
            return;
        this.container.innerHTML = '';
        // =========================================
        // TAGS
        // =========================================
        this.tags.forEach((tagText, index) => {
            const tag = document.createElement('span');
            tag.className = 'tag-badge';
            tag.draggable = !this.readonly;
            tag.dataset.index = index;
            // =====================================
            // TEXT
            // =====================================
            const text = document.createElement('span');
            text.className = 'tag-text';
            text.innerText = tagText;
            // =====================================
            // INLINE EDIT
            // =====================================
            if (!this.readonly) {
                text.onclick = () => {
                    const input = document.createElement('input');
                    input.type = 'text';
                    input.className = 'tag-input-edit';
                    input.maxLength = 20;
                    input.value = tagText;
                    const saveEdit = () => {
                        let newText = input.value.trim();
                        if (!newText) {
                            this.render();
                            return;
                        }
                        this.tags[index] = newText;
                        //evaluateDirtyState();
                        markCurrentVersionDirty();
                        this.triggerChange();
                        this.render();
                    };
                    input.onblur = saveEdit;
                    input.onkeydown = (e) => {
                        if (e.key === 'Enter')
                            saveEdit();
                        if (e.key === 'Escape')
                            this.render();
                    };
                    tag.replaceChild(input, text);
                    input.focus();
                    input.select();
                };
            }
            // =====================================
            // REMOVE BUTTON
            // =====================================
            if (!this.readonly) {
                const remove = document.createElement('i');
                remove.className = 'bi bi-x tag-remove';
                remove.onclick = async (e) => {
                    e.stopPropagation();
                    let result = await showConfirmation({
                        title: 'Delete Option',
                        message: `Remove option "${tagText}" ?`,
                        yesText: 'Delete'
                    });
                    if (!result)
                        return;
                    this.tags.splice(index, 1);
                    //evaluateDirtyState();
                    markCurrentVersionDirty();
                    this.triggerChange();
                    this.render();
                };
                tag.appendChild(remove);
            }
            // =====================================
            // DRAG START
            // =====================================
            tag.ondragstart = (e) => {
                if (this.readonly)
                    return;
                this.draggedIndex = index;
                tag.classList.add('dragging');
                e.dataTransfer.effectAllowed = 'move';
            };
            // =====================================
            // DRAG END
            // =====================================
            tag.ondragend = () => {
                tag.classList.remove('dragging');
                this.draggedIndex = null;
            };
            // =====================================
            // DRAG OVER
            // =====================================
            tag.ondragover = (e) => {
                if (this.readonly)
                    return;
                e.preventDefault();
                e.dataTransfer.dropEffect = 'move';
            };
            // =====================================
            // DROP
            // =====================================
            tag.ondrop = (e) => {
                if (this.readonly)
                    return;
                e.preventDefault();
                if (
                    this.draggedIndex === null ||
                    this.draggedIndex === index
                )
                    return;
                const moved = this.tags.splice(this.draggedIndex, 1)[0];
                this.tags.splice(index, 0, moved);
                //evaluateDirtyState();
                markCurrentVersionDirty();
                this.triggerChange();
                this.render();
            };
            tag.prepend(text);
            this.container.appendChild(tag);
        });
        // =========================================
        // ADD BUTTON
        // =========================================
        if (!this.readonly) {
            const addBtn = document.createElement('span');
            addBtn.className = 'tag-add-btn';
            addBtn.innerHTML = '<i class="bi bi-plus"></i>';
            if (this.tags.length >= this.maxTags) {
                addBtn.classList.add('disabled');
            }
            else {
                addBtn.onclick = () => {
                    this.tags.push('New');
                    //evaluateDirtyState();
                    markCurrentVersionDirty();
                    this.triggerChange();
                    this.render();
                    // auto edit last item
                    const lastTag =
                        this.container.querySelectorAll('.tag-badge');
                    if (lastTag.length > 0) {
                        const last =
                            lastTag[lastTag.length - 1];
                        const txt =
                            last.querySelector('.tag-text');
                        if (txt)
                            txt.click();
                    }
                };
            }
            this.container.appendChild(addBtn);
        }
    }
    triggerChange() {
        if (typeof this.onChange === 'function')
            this.onChange(this.tags);
    }
}
// ======================================================
// OPTION-BASED REMARK CONFIGURATION
// ======================================================
function renderRemarkRequiredOptionChecks(containerId, optionList, selectedOptions, onChange, emptyMessage) {
    const container = document.getElementById(containerId);
    if (!container) return;
    container.replaceChildren();

    const options = Array.from(new Set((Array.isArray(optionList) ? optionList : [])
        .map(option => String(option ?? "").trim()).filter(Boolean)));
    const selected = new Set((Array.isArray(selectedOptions) ? selectedOptions : []).map(String));

    if (!options.length) {
        const empty = document.createElement("span");
        empty.className = "text-muted text-xs";
        empty.textContent = emptyMessage || "No options available.";
        container.appendChild(empty);
        return;
    }

    options.forEach((option, index) => {
        const label = document.createElement("label");
        label.className = "form-check form-check-inline border rounded mb-1";
        label.style.cursor = isReadonlyMode ? "default" : "pointer";
        const input = document.createElement("input");
        input.type = "checkbox";
        input.className = "form-check-input me-1";
        input.value = option;
        input.checked = selected.has(option);
        input.disabled = isReadonlyMode;
        input.id = `${containerId}_${index}`;
        const text = document.createElement("span");
        text.className = "form-check-label text-xs";
        text.textContent = option;
        input.addEventListener("change", function () {
            onChange(Array.from(container.querySelectorAll("input[type='checkbox']:checked")).map(el => el.value));
        });
        label.append(input, text);
        container.appendChild(label);
    });
}

function renderVersionRemarkRequiredOptions(version) {
    if (!version) return;
    const available = Array.isArray(version.StatusOption) ? version.StatusOption : [];
    const availableSet = new Set(available.map(String));
    version.RemarkRequiredOptions = (Array.isArray(version.RemarkRequiredOptions) ? version.RemarkRequiredOptions : [])
        .map(String).filter(option => availableSet.has(option));
    renderRemarkRequiredOptionChecks("versionRemarkRequiredOptions", available, version.RemarkRequiredOptions,
        values => { version.RemarkRequiredOptions = values; markCurrentVersionDirty(); },
        "Add options to Default Option List first.");
}

function refreshItemRemarkRequiredOptions(itemData) {
    const group = document.getElementById("itemRemarkRequiredGroup");
    const hint = document.getElementById("itemRemarkRequiredHint");
    if (!group || !itemData) return;
    if (itemData.ItemType !== "OPTION") { group.style.display = "none"; return; }
    group.style.display = "";
    if (itemData.UseDefaultOption) {
        const list = document.getElementById("itemRemarkRequiredOptions");
        if (list) list.replaceChildren();
        if (hint) hint.textContent = "Using Version Default Option. Configure required remarks in Version Properties.";
        return;
    }
    if (hint) hint.textContent = "Select custom options that require a remark.";
    itemData.RemarkRequiredOptions = Array.isArray(itemData.RemarkRequiredOptions) ? itemData.RemarkRequiredOptions : [];
    const availableSet = new Set((Array.isArray(itemData.OptionList) ? itemData.OptionList : []).map(String));
    itemData.RemarkRequiredOptions = itemData.RemarkRequiredOptions.map(String).filter(option => availableSet.has(option));
    renderRemarkRequiredOptionChecks("itemRemarkRequiredOptions", itemData.OptionList || [], itemData.RemarkRequiredOptions,
        values => { itemData.RemarkRequiredOptions = values; markCurrentVersionDirty(); },
        "Add custom options first.");
}

// ======================================================
// VERSION TAG MANAGER
// ======================================================
function refreshUseVersionDefaultOptionVisibility(version) {
    const hasOptions = Array.isArray(version?.StatusOption) &&
        version.StatusOption.some(option => String(option || "").trim() !== "");
    document.querySelectorAll("#divUseDefaultOption").forEach(function(div) {
        const checkbox = div.querySelector("#chkUseDefaultOption");
        div.style.display = hasOptions ? "" : "none";
        if (!hasOptions && checkbox) {
            // Keep the existing checked state so Save validation catches stale configuration.
        }
    });
}

function initVersionTagManager(optionList, version) {
    optionList = normalizeTagList(optionList);
    if (version) version.StatusOption = optionList.slice();
    versionTagManager = new TagManager(
        'versionOptionTags',
        optionList,
        {
            maxTags: 5,
            readonly: isReadonlyMode,
            onChange: function(tags) {
                version.StatusOption = [...tags];
                const allowed = new Set(version.StatusOption.map(String));
                version.RemarkRequiredOptions = (Array.isArray(version.RemarkRequiredOptions) ? version.RemarkRequiredOptions : [])
                    .map(String).filter(option => allowed.has(option));
                renderVersionRemarkRequiredOptions(version);
                refreshUseVersionDefaultOptionVisibility(version);
                markCurrentVersionDirty();
            }
        }
    );
}
// ======================================================
// ITEM OPTION TAG MANAGER
// ======================================================
function initItemOptionTagManager(optionList, itemData) {
    optionList = normalizeTagList(optionList);
    if (itemData) itemData.OptionList = optionList.slice();
    itemOptionTagManager = new TagManager(
        'propTagsContainer',
        optionList,
        {
            maxTags: 5,
            readonly: isReadonlyMode,
            onChange: function(tags) {
                itemData.OptionList = [...tags];
                const allowed = new Set(itemData.OptionList.map(String));
                itemData.RemarkRequiredOptions = (Array.isArray(itemData.RemarkRequiredOptions) ? itemData.RemarkRequiredOptions : [])
                    .map(String).filter(option => allowed.has(option));
                refreshItemRemarkRequiredOptions(itemData);
                markCurrentVersionDirty();
            }
        }
    );
}

// --- Group Configuration Manager ---
function createRepeatField() {
    const id = generateRepeatRuntimeID();
    return { IDRepeat:0, RuntimeRepeatID:id, FieldLabel:'', FieldType:'NUMBER', OptionList:[], Unit:'', MinValue:null, MaxValue:null, MinInclusive:true, MaxInclusive:true, IsRequired:true, GroupName:'', DisplayOrder:1 };
}
function renderRepeatEditor(item) {
    item.Repeat = item.Repeat || { RepeatMode:'FIELDS', ColumnCount:3, ObjectLabel:'Object', CountMode:'FLEX', FixedCount:null, MinCount:1, MaxCount:null, IsCalculateVarMtd:false, VarianceFactor:1, VarianceFactorLabel:'' };
    item.Repeat.IsCalculateVarMtd = item.Repeat.IsCalculateVarMtd === true || item.Repeat.IsCalculateVarMtd === 1 || item.Repeat.IsCalculateVarMtd === '1';
    const configuredVarianceFactor = Number(item.Repeat.VarianceFactor == null ? 1 : item.Repeat.VarianceFactor);
    item.Repeat.VarianceFactor = Number.isFinite(configuredVarianceFactor) &&
        configuredVarianceFactor > 0 && configuredVarianceFactor <= 999999999999.999999 &&
        Number(configuredVarianceFactor.toFixed(6)) === configuredVarianceFactor ? configuredVarianceFactor : 1;
    if (!item.Repeat.IsCalculateVarMtd) { item.Repeat.VarianceFactor = 1; item.Repeat.VarianceFactorLabel = ''; }
    item.Repeat.VarianceFactorLabel = String(item.Repeat.VarianceFactorLabel || '').trim();
    item.RepeatFields = Array.isArray(item.RepeatFields) ? item.RepeatFields : [];
    if (item.Repeat.IsCalculateVarMtd) {
        // Calculation mode requires exactly Start + Stop. Do not silently
        // discard a third field: preserve it so the user can explicitly remove
        // the extra field and validation can explain the configuration error.
        while (item.RepeatFields.length < 2)
            item.RepeatFields.push(createRepeatField());
    }
    item.RepeatFields.forEach((field,index)=>{ field.IsRequired=true; if(field.IDRepeat==null)field.IDRepeat=0; if(!Number(field.IDRepeat) && !Number(field.RuntimeRepeatID))field.RuntimeRepeatID=-Math.abs(generateRuntimeID()); field.DisplayOrder=index+1; if(field.MinInclusive==null)field.MinInclusive=true; if(field.MaxInclusive==null)field.MaxInclusive=true; });
    const cfg=item.Repeat, get=id=>document.getElementById(id), put=(id,v)=>{if(get(id))get(id).value=v==null?'':v;};
    item.IsValueRequired=false;
    const parentRequired=get('propMandatoryValue'); if(parentRequired){parentRequired.checked=false;parentRequired.disabled=true;}
    if (cfg.IsCalculateVarMtd) {
        cfg.RepeatMode = 'FIELDS';
        cfg.ColumnCount = 2;
    }
    put('repeatMode',cfg.RepeatMode||'FIELDS'); put('repeatColumnCount',cfg.ColumnCount||3); put('repeatObjectLabel',cfg.ObjectLabel||'Object'); put('repeatCountMode',cfg.CountMode||'FLEX'); put('repeatFixedCount',cfg.FixedCount); put('repeatMinCount',cfg.MinCount==null?1:cfg.MinCount); put('repeatMaxCount',cfg.MaxCount);
    const host=get('repeatFieldsHost'); if(!host)return;
    const calcToggle=get('repeatCalculateVarMtd');
    if(calcToggle){
        calcToggle.checked=!!cfg.IsCalculateVarMtd;
        calcToggle.disabled=isReadonlyMode;
        calcToggle.onchange=function(){
            cfg.IsCalculateVarMtd=calcToggle.checked;
            if(cfg.IsCalculateVarMtd){cfg.RepeatMode='FIELDS';cfg.ColumnCount=2;}
            else {cfg.VarianceFactor=1;cfg.VarianceFactorLabel='';}
            renderRepeatEditor(item);
            markCurrentVersionDirty();
        };
    }
    const layoutConfig=get('repeatLayoutConfig');
    if(layoutConfig)layoutConfig.style.display=cfg.IsCalculateVarMtd?'none':'';
    const factorWrap=get('repeatVarianceFactorWrap');
    const factorInput=get('repeatVarianceFactor');
    const factorLabelInput=get('repeatVarianceFactorLabel');
    const firstCalculationType=String(item.RepeatFields[0] && item.RepeatFields[0].FieldType || '').toUpperCase();
    const secondCalculationType=String(item.RepeatFields[1] && item.RepeatFields[1].FieldType || '').toUpperCase();
    const showVarianceFactor=!!cfg.IsCalculateVarMtd && item.RepeatFields.length===2 &&
        firstCalculationType==='NUMBER' && secondCalculationType==='NUMBER';
    if(cfg.IsCalculateVarMtd && !showVarianceFactor) { cfg.VarianceFactor=1; cfg.VarianceFactorLabel=''; }
    if(factorWrap)factorWrap.style.display=showVarianceFactor?'':'none';
    if(factorInput){
        factorInput.value=String(cfg.VarianceFactor || 1);
        factorInput.disabled=isReadonlyMode || !showVarianceFactor;
        factorInput.onchange=function(){
            const nextFactor=Number(factorInput.value);
            if(!Number.isFinite(nextFactor) || nextFactor<=0 ||
                nextFactor>999999999999.999999 || Number(nextFactor.toFixed(6))!==nextFactor){
                factorInput.value=String(cfg.VarianceFactor || 1);
                showToast('Multiplier must be positive and support up to 6 decimal places.','warning');
                return;
            }
            cfg.VarianceFactor=nextFactor;
            markCurrentVersionDirty();
        };
    }
    if(factorLabelInput){
        factorLabelInput.value=cfg.VarianceFactorLabel || '';
        factorLabelInput.disabled=isReadonlyMode || !showVarianceFactor;
        factorLabelInput.onchange=function(){
            const nextLabel=String(factorLabelInput.value || '').trim();
            if(nextLabel.length>100){
                factorLabelInput.value=cfg.VarianceFactorLabel || '';
                showToast('Third textbox label is limited to 100 characters.','warning');
                return;
            }
            cfg.VarianceFactorLabel=nextLabel;
            factorLabelInput.value=nextLabel;
            markCurrentVersionDirty();
        };
    }
    const mode=String(cfg.IsCalculateVarMtd?'FIELDS':(cfg.RepeatMode||'FIELDS')).toUpperCase();
    host.innerHTML=item.RepeatFields.map((f,i)=>{
        const type=String(f.FieldType||'NUMBER').toUpperCase(), isRange=type==='RANGE', isOption=type==='OPTION', isObjects=mode==='OBJECTS', dis=isReadonlyMode?'disabled':'';
        const identity=Number(f.IDRepeat)>0?Number(f.IDRepeat):Number(f.RuntimeRepeatID||0), options=Array.isArray(f.OptionList)?f.OptionList.join(';'):String(f.OptionList||'');
        const title=cfg.IsCalculateVarMtd ? (i===0?'Start field':(i===1?'Stop field':'Extra field '+(i+1))) : (isObjects?'Object field '+(i+1):'Field '+(i+1));
        const typeLabel=type==='RANGE'?'Numeric range':type==='OPTION'?'Option list':type==='TIME'?'Time (HH:mm)':type==='TEXT'?'Text':'Number';
        const fieldTypeOptions = cfg.IsCalculateVarMtd
            ? '<option value="NUMBER">Number</option><option value="TIME">Time (HH:mm)</option>'
            : '<option value="NUMBER">Number</option><option value="RANGE">Numeric range</option><option value="OPTION">Option list</option><option value="TEXT">Text</option><option value="TIME">Time (HH:mm)</option>';
        const invalidCalculationType = cfg.IsCalculateVarMtd && type!=='NUMBER' && type!=='TIME';
        let html='<section class="repeat-field-card" data-field-id="'+identity+'" data-index="'+i+'">';
        html+='<div class="repeat-field-card-header">';
        html+='<div class="d-flex align-items-center gap-2 min-w-0">';
        html+='<span class="repeat-field-number">'+(i+1)+'</span>';
        html+='<div class="min-w-0"><div class="repeat-field-title">'+title+'</div>';
        html+='<div class="repeat-field-summary">'+escapeHtml(f.FieldLabel||'Untitled child field')+'</div></div>';
        html+='</div>';
        html+='<div class="d-flex align-items-center gap-2 flex-shrink-0">';
        html+='<span class="repeat-field-type-badge">'+typeLabel+'</span>';
        html+='<button type="button" class="btn btn-sm btn-outline-danger repeat-remove-field" data-index="'+i+'" '+(isReadonlyMode||item.RepeatFields.length<=2?'disabled':'')+' aria-label="Remove '+title+'"><i class="bi bi-trash3"></i></button>';
        html+='</div></div>';
        html+='<div class="row g-3 repeat-field-grid">';
        html+='<div class="col-12"><label class="form-label repeat-field-label">Field label <span class="text-danger">*</span></label>';
        html+='<input class="form-control" data-rfield="FieldLabel" data-index="'+i+'" maxlength="100" value="'+escapeHtml(f.FieldLabel||'')+'" placeholder="e.g. Motor temperature" '+dis+'></div>';
        html+='<div class="col-12"><label class="form-label repeat-field-label">Input type</label>';
        html+='<select class="form-select" data-rfield="FieldType" data-index="'+i+'" '+dis+'>'+fieldTypeOptions+'</select></div>';
        if(invalidCalculationType) html+='<div class="col-12"><div class="form-text text-warning">Variance/MTD requires NUMBER or TIME. Change this field type to continue.</div></div>';
        if(isOption) html+='<div class="col-12"><label class="form-label repeat-field-label">Available options <span class="text-danger">*</span></label><input class="form-control" data-rfield="OptionList" data-index="'+i+'" maxlength="1000" value="'+escapeHtml(options)+'" placeholder="Normal; Warning; Critical" '+dis+'><div class="form-text">Separate each option with a semicolon (;).</div></div>';
        if(type==='NUMBER'||isRange) html+='<div class="col-12 col-md-6"><label class="form-label repeat-field-label">Unit <span class="text-muted fw-normal">(optional)</span></label><input class="form-control" data-rfield="Unit" data-index="'+i+'" maxlength="30" value="'+escapeHtml(f.Unit||'')+'" placeholder="e.g. °C, bar, mm" '+dis+'></div>';
        if(isRange){
            html+='<div class="col-6 col-md-3"><label class="form-label repeat-field-label">Minimum</label><input type="number" step="any" class="form-control" data-rfield="MinValue" data-index="'+i+'" value="'+(f.MinValue==null?'':f.MinValue)+'" placeholder="No limit" '+dis+'></div>';
            html+='<div class="col-6 col-md-3"><label class="form-label repeat-field-label">Maximum</label><input type="number" step="any" class="form-control" data-rfield="MaxValue" data-index="'+i+'" value="'+(f.MaxValue==null?'':f.MaxValue)+'" placeholder="No limit" '+dis+'></div>';
            html+='<div class="col-6"><label class="form-check repeat-field-check"><input type="checkbox" class="form-check-input" data-rfield="MinInclusive" data-index="'+i+'" '+(f.MinInclusive!==false?'checked':'')+' '+dis+'> Include minimum boundary</label></div>';
            html+='<div class="col-6"><label class="form-check repeat-field-check"><input type="checkbox" class="form-check-input" data-rfield="MaxInclusive" data-index="'+i+'" '+(f.MaxInclusive!==false?'checked':'')+' '+dis+'> Include maximum boundary</label></div>';
        }
        if(isObjects) html+='<div class="col-12"><label class="form-label repeat-field-label">Object group <span class="text-muted fw-normal">(optional)</span></label><input class="form-control" data-rfield="GroupName" data-index="'+i+'" maxlength="100" value="'+escapeHtml(f.GroupName||'')+'" placeholder="e.g. Engine condition" '+dis+'><div class="form-text">Fields with the same group name will be displayed together in the inspection form.</div></div>';
        html+='<div class="col-12"><label class="form-check repeat-field-required"><input type="checkbox" class="form-check-input" checked disabled><span><strong>Required field</strong><small>Every REPEAT child field must be completed.</small></span></label></div>';
        html+='</div></section>';
        return html;
    }).join('');
    host.querySelectorAll('[data-rfield="FieldType"]').forEach(el=>{el.value=item.RepeatFields[Number(el.dataset.index)].FieldType||'NUMBER';});
    host.querySelectorAll('.repeat-remove-field').forEach(el=>{el.style.display=(cfg.IsCalculateVarMtd && item.RepeatFields.length<=2)?'none':'';});
    const syncConfig=()=>{
        if(cfg.IsCalculateVarMtd){
            cfg.RepeatMode='FIELDS';
            cfg.ColumnCount=2;
        }else{
            cfg.RepeatMode=get('repeatMode').value;
            cfg.ColumnCount=Math.max(1,Math.min(6,Number(get('repeatColumnCount').value||3)));
        }
        cfg.ObjectLabel=get('repeatObjectLabel').value||'Object';
        cfg.CountMode=get('repeatCountMode').value;
        cfg.FixedCount=cfg.CountMode==='FIXED'?Math.max(1,Number(get('repeatFixedCount').value||1)):null;
        cfg.MinCount=cfg.CountMode==='FLEX'?(get('repeatMinCount').value===''?null:Number(get('repeatMinCount').value)):null;
        cfg.MaxCount=cfg.CountMode==='FLEX'?(get('repeatMaxCount').value===''?null:Number(get('repeatMaxCount').value)):null;
        const objectConfig=get('repeatObjectConfig');
        if(objectConfig)objectConfig.style.display=!cfg.IsCalculateVarMtd&&cfg.RepeatMode==='OBJECTS'?'':'none';
        const fixed=cfg.CountMode==='FIXED';
        get('repeatFixedCount').disabled=isReadonlyMode||!fixed;
        get('repeatMinCount').disabled=isReadonlyMode||fixed;
        get('repeatMaxCount').disabled=isReadonlyMode||fixed;
        renderRepeatEditor(item);
        markCurrentVersionDirty();
    };
    ['repeatMode','repeatColumnCount','repeatObjectLabel','repeatCountMode','repeatFixedCount','repeatMinCount','repeatMaxCount'].forEach(id=>get(id).onchange=syncConfig);
    host.querySelectorAll('[data-rfield]').forEach(el=>el.addEventListener('change',()=>{const card=el.closest('.repeat-field-card');const identity=card&&Number(card.dataset.fieldId);const f=item.RepeatFields.find(x=>Number(x.IDRepeat)===identity || Number(x.RuntimeRepeatID)===identity);if(!f)return;const k=el.dataset.rfield;let v=el.type==='checkbox'?el.checked:el.value;if(k==='OptionList')v=v.split(';').map(x=>x.trim()).filter(Boolean);if(k==='MinValue'||k==='MaxValue')v=v===''?null:Number(v);f[k]=k==='IsRequired'?true:v;f.IsRequired=true;f.DisplayOrder=item.RepeatFields.indexOf(f)+1;if(k==='FieldType'){if(v!=='RANGE'){f.MinValue=null;f.MaxValue=null;f.MinInclusive=true;f.MaxInclusive=true;}if(v!=='OPTION')f.OptionList=[];if(v==='TIME')f.Unit='';renderRepeatEditor(item);}else if(k==='FieldLabel'){const summary=card.querySelector('.repeat-field-summary');if(summary)summary.textContent=v||'New Field';}markCurrentVersionDirty();}));
    get('addRepeatFieldBtn').onclick=()=>{if(isReadonlyMode)return;if(item.Repeat.IsCalculateVarMtd && item.RepeatFields.length>=2){showToast("Calculate Variance & MTD hanya mendukung tepat 2 child fields.","warning");return;}item.RepeatFields.push(createRepeatField());renderRepeatEditor(item);markCurrentVersionDirty();};
    host.querySelectorAll('.repeat-remove-field').forEach(el=>el.addEventListener('click',()=>{if(isReadonlyMode)return;if(item.RepeatFields.length<=2){showToast("REPEAT minimal 2 child fields.","warning");return;}item.RepeatFields.splice(Number(el.dataset.index),1);renderRepeatEditor(item);markCurrentVersionDirty();}));
    const fixed=cfg.CountMode==='FIXED';get('repeatFixedCount').disabled=isReadonlyMode||!fixed;get('repeatMinCount').disabled=isReadonlyMode||fixed;get('repeatMaxCount').disabled=isReadonlyMode||fixed;
    ['repeatMode','repeatColumnCount'].forEach(id=>{if(get(id))get(id).disabled=isReadonlyMode||!!cfg.IsCalculateVarMtd;});
    ['repeatObjectLabel','repeatCountMode'].forEach(id=>{if(get(id))get(id).disabled=isReadonlyMode;});
    if(get('addRepeatFieldBtn')) { get('addRepeatFieldBtn').style.display=cfg.IsCalculateVarMtd?'none':''; get('addRepeatFieldBtn').disabled=isReadonlyMode||!!cfg.IsCalculateVarMtd; }
    const objectConfig=get('repeatObjectConfig');
    if(objectConfig)objectConfig.style.display=!cfg.IsCalculateVarMtd&&mode==='OBJECTS'?'':'none';
}
function addGroup()
{
    if(!currentItem)
        return;

    if(!currentItem.Groups)
        currentItem.Groups=[];

    currentItem.Groups.push(
        createNewGroup()
    );

    groupData=
        currentItem.Groups;

    renderGroupTable();

    //evaluateDirtyState();
    markCurrentVersionDirty();
    //--------------------------------
    // Auto focus new GroupName
    //--------------------------------

    setTimeout(
        function()
        {
            const rows =
                document.querySelectorAll(
                    "#groupConfigBody tr.group-row"
                );

            if(rows.length==0)
                return;

            const lastRow =
                rows[
                    rows.length-1
                ];

            const txt =
                lastRow.querySelector(
                    'input.table-inline-input'
                );

            if(txt)
            {
                txt.focus();
                txt.select();
            }
        },
        50
    );

}
function renderGroupTable()
{
    const tbody =
        document.getElementById(
            "groupConfigBody"
        );

    if(!tbody)
        return;

    tbody.innerHTML = "";

    groupData.forEach(
        (
            group,
            index
        ) =>
        {
            if(
                !group.FieldList
            )
            {
                group.FieldList =
                [
                    "",
                    "",
                    ""
                ];
            }

            const tr =
                document.createElement(
                    "tr"
                );

            tr.className =
                "group-row";

            tr.dataset.index = group.RuntimeGroupID;

            tr.innerHTML = `
            <td class="drag-handle text-center align-middle ${isReadonlyMode ? 'd-none' : ''}" style="width:36px;">
                <i class="bi bi-grip-vertical text-muted"></i>
            </td>

            <td style="width:35%;">
                <input
                    type="text" data-id="${group.RuntimeGroupID}" data-group-id="${group.IDGroup}"
                    class="table-inline-input group-name-input"
                    value="${group.GroupName||""}" data-field="GroupName"
                    ${isReadonlyMode ? 'disabled' : ''} maxlength="${dbLength.GroupName}"
                    oninput="updateGroupData(${index},'GroupName',this.value)">
            </td>

            ${group.FieldList.map(
                (
                    field,
                    fieldIndex
                )=>`
                <td style="width:13%;">
                    <input 
                        type="text" data-field="FieldList" data-id="${group.RuntimeGroupID}" data-group-id="${group.IDGroup}"
                        class="table-inline-input text-center group-field-input"
                        data-group-index="${index}"
                        data-field-index="${fieldIndex}"
                        value="${field}" ${isReadonlyMode ? 'disabled' : ''}
                        oninput="updateGroupFieldList(${index})">
                </td>
                `
            ).join("")}

            <td style="width:15%;">
                <input
                    type="text" data-id="${group.RuntimeGroupID}" data-group-id="${group.IDGroup}"
                    class="table-inline-input text-center" data-field="Unit"
                    value="${group.Unit||""}" ${isReadonlyMode ? 'disabled' : ''}
                    oninput="updateGroupData(${index},'Unit',this.value)">
            </td>

            <td class="text-center align-middle" style="width:40px;">
                <i data-id="${group.RuntimeGroupID}" class="bi bi-trash text-danger cursor-pointer delete-group-btn ${isReadonlyMode ? 'd-none' : ''}"></i>
            </td>
            `;

            tbody.appendChild(
                tr
            );
        }
    );

    initGroupSortable();

    const addBtn =
        document.getElementById(
            "addGroupBtn"
        );

    if(addBtn)
    {
        addBtn.disabled =
            isReadonlyMode ||
            groupData.length>=3;
    }
}
//Group Table Sortable
function initGroupSortable() {
    if(isReadonlyMode)
        return;
    const groupBody = document.getElementById('groupConfigBody');
    if (!groupBody)
        return;
    if(groupSortable)
    {
        groupSortable.destroy();
    }    
    groupSortable = new Sortable(groupBody, {
        animation: 150,
        handle: '.group-drag-handle',
        ghostClass: 'sortable-ghost',
        disabled: isReadonlyMode,
        onEnd: function () {
            const newData = [];
            groupBody.querySelectorAll('tr.group-row').forEach(row => {
                const runtimeId = parseInt(row.dataset.runtimeid);
                const grp = groupData.find(
                        x =>
                            x.RuntimeGroupID ==
                            runtimeId
                    );
                if(grp)
                {
                    newData.push(grp);
                }

                // const oldIndex = parseInt(row.dataset.index);
                // if (!isNaN(oldIndex) && groupData[oldIndex]) {
                //     newData.push(groupData[oldIndex]);
                // }
            });
            groupData.splice(
                0,
                groupData.length,
                ...newData
            );            
            // groupData.splice(
            //         0,
            //         groupData.length,
            //         ...newData
            //     );
            renderGroupTable();
            //evaluateDirtyState();
            markCurrentVersionDirty();
        }
    });
}
function updateGroupFieldList(groupIndex)
{
    if(
        !groupData[groupIndex]
    )
        return;

    //--------------------------------
    // Get all label inputs
    //--------------------------------

    const values =
        Array.from(
            document.querySelectorAll(
                `.group-field-input[data-group-index="${groupIndex}"]`
            )
        )
        .map(
            x => x.value.trim()
        );

    //--------------------------------
    // Update object
    //--------------------------------

    groupData[
        groupIndex
    ].FieldList =
        values;

    //--------------------------------
    // Dirty
    //--------------------------------

    //evaluateDirtyState();
    markCurrentVersionDirty();
}
function updateGroupData(index,field,value)
{
    if(
        !groupData[index]
    )
        return;

    groupData[index][field]=
        value.trim();

    //evaluateDirtyState();
    markCurrentVersionDirty();
}

function showLoading(text = 'Loading...') {

    let el = document.getElementById('globalLoadingOverlay');

    if (!el)
        return;

    const txt = el.querySelector('.loading-text');

    if (txt)
        txt.innerText = text;

    el.classList.remove('d-none');
}
function hideLoading() {

    let el = document.getElementById('globalLoadingOverlay');

    if (!el)
        return;

    el.classList.add('d-none');
}
async function confirmDiscardChanges() {

    if (!isDirty)
        return true;

    return await showConfirmation({
        title: 'Unsaved Changes',
        message: 'You have unsaved changes. Discard changes?',
        yesText: 'Discard'
    });
}

async function deleteDraftVersion(idVersion)
{
    try
    {
        const versionNode =
            currentVersions.find(
                x =>
                    x.VersionInfo.RuntimeVersionID ==
                    idVersion
            );
        if(!versionNode)
            return;
        const version =
            versionNode.VersionInfo;
        if(version.Status!="Draft")
        {
            showToast("Only draft version can be deleted.", "warning");
            return;
        }
        const ok =
            await showConfirmation(
            {
                title:
                    "Delete Draft",
                message:
                    "Delete draft version "
                    +
                    version.Version
                    +
                    " ?",
                yesText:
                    "Delete"
            });
        if(!ok)
            return;
        //--------------------------------
        // Deleted List
        //--------------------------------
        if(version.IDVersion>0)
        {
            templateCache.deleted.versions.push(
            {
                IDTemplate:
                    currentTemplate.IDTemplate,
                IDVersion:
                    idVersion
            });            
        }
        //--------------------------------
        // Cache
        //--------------------------------
        const cache =
            getTemplateCache(
                currentTemplate.SectionID,
                currentTemplate.RuntimeTemplateID
            );
        delete cache.Versions[
            idVersion
        ];
        //--------------------------------
        // Refresh Current
        //--------------------------------
        currentVersions =
            Object.values(
                cache.Versions
            );
        //--------------------------------
        // Explorer
        //--------------------------------
        const container =
            document.querySelector(
                '.template-version-container[data-template-id="' +
                currentTemplate.RuntimeTemplateID +
                '"]'
            );
        renderTemplateVersions(
            currentVersions,
            container
        );
        //--------------------------------
        // Current
        //--------------------------------
        if(
            currentVersion &&
            currentVersion.RuntimeVersionID==
            idVersion
        )
        {
            ++versionStructureLoadRequestId;
            currentVersion=null;
            currentVersionData=null;
            clearBuilderPanel();
            clearPropertiesPanel();
        }
        currentTemplate.Dirty=true;
        templateCache.Dirty=true;
        recordTemplateHistoryChange();
        evaluateDirtyState();
        showToast(
            "Draft deleted."
        );
    }
    catch(ex)
    {
        console.error(ex);
        alert(ex.message);
    }
}
function canPublishVersion(versionNode)
{
    if (!versionNode)
        return false;

    const structure =
        versionNode.Structure;

    if (
        !structure ||
        !structure.Sections ||
        structure.Sections.length == 0
    )
        return false;

    for (const sec of structure.Sections)
    {
        if (
            sec.Items &&
            sec.Items.length > 0
        )
        {
            return true;
        }
    }

    return false;
}
async function revertVersionToDraft(version)
{
    if (!currentTemplate || !version) return;
    const versionId = Number(version.IDVersion || version.RuntimeVersionID || 0);
    const templateId = Number(currentTemplate.IDTemplate || 0);
    if (!templateId || !versionId) return;
    const ok = await showConfirmation({
        title: "Return Version to Draft",
        message: "Version " + (version.Version || "") + " akan dikembalikan ke Draft. Aksi ditolak jika sudah pernah dipakai pada Inspection atau Work Order.",
        yesText: "Return to Draft"
    });
    if (!ok) return;
    try {
        showLoading();
        const result = await promisifyPageMethod(
            PageMethods.RevertTemplateVersionToDraft,
            String(templateId),
            String(versionId)
        );
        if (!result || !result.success)
            throw new Error((result && result.message) || "Version gagal dikembalikan ke Draft.");
        const node = getVersionCache(currentTemplate.SectionID, currentTemplate.RuntimeTemplateID, version.RuntimeVersionID);
        if (node) {
            node.VersionInfo.Status = "Draft";
            node.VersionInfo.EffectiveDate = null;
            if (node.Structure && node.Structure.VersionInfo) {
                node.Structure.VersionInfo.Status = "Draft";
                node.Structure.VersionInfo.EffectiveDate = null;
            }
        }
        if (currentVersion && Number(currentVersion.IDVersion) === versionId) {
            currentVersion.Status = "Draft";
            currentVersion.EffectiveDate = null;
            isReadonlyMode = false;
            if (currentVersionData && currentVersionData.VersionInfo) {
                currentVersionData.VersionInfo.Status = "Draft";
                currentVersionData.VersionInfo.EffectiveDate = null;
            }
            await showTemplateRootProperties(currentTemplate, currentVersion);
            renderVersionStructure(currentVersionData);
        }
        const tpl = getTemplateCache(currentTemplate.SectionID, currentTemplate.RuntimeTemplateID);
        const container = document.querySelector('.template-version-container[data-template-id="' + currentTemplate.RuntimeTemplateID + '"]');
        if (tpl && container) renderTemplateVersions(Object.values(tpl.Versions), container);
        showToast(result.message || "Version berhasil dikembalikan ke Draft.", "success");
    } catch (ex) {
        showToast(ex.message || String(ex), "warning");
    } finally {
        hideLoading();
    }
}
function showVersionContextMenu(e, version, sourceSectionId, sourceTemplateRuntimeId)
{
    e.preventDefault();

    const items = [];
    const menuSectionId = sourceSectionId != null && sourceSectionId !== ""
        ? String(sourceSectionId)
        : String(currentTemplate && currentTemplate.SectionID || "");
    const menuTemplateRuntimeId = sourceTemplateRuntimeId != null && sourceTemplateRuntimeId !== ""
        ? String(sourceTemplateRuntimeId)
        : String(currentTemplate && currentTemplate.RuntimeTemplateID || "");

    //---------------------------------
    // CACHE
    //---------------------------------

    const templateCacheNode = menuSectionId && menuTemplateRuntimeId
        ? getTemplateCache(menuSectionId, menuTemplateRuntimeId)
        : null;

    if (!templateCacheNode || !templateCacheNode.Template) {
        showToast("Template source for this Version could not be found.", "warning");
        return;
    }

    const versionCacheNode =
        getVersionCache(
            menuSectionId,
            menuTemplateRuntimeId,
            version.RuntimeVersionID
        );

    const versions = Object.values(templateCacheNode.Versions || {});

    const draftCount = versions.filter(function(node) {
        return String(node && node.VersionInfo && node.VersionInfo.Status || "").toLowerCase() === "draft";
    }).length;

    //---------------------------------
    // DRAFT
    //---------------------------------

    if(version.Status=="Draft")
    {
        //---------------------------------
        // Publish
        //---------------------------------

        // if(
        //     canPublishVersion(
        //         versionCacheNode
        //     )
        // )
        // {
            items.push({
                text:
                    "Publish Version",

                icon:
                    "bi-upload",

                action:
                    () =>
                    publishVersion(version)
            });
        // }

        //---------------------------------
        // Delete Draft
        //---------------------------------

        if(draftCount>0)
        {
            items.push({
                text:
                    "Delete Draft",

                icon:
                    "bi-trash",

                action:
                    () =>
                    deleteDraftVersion(
                        version.RuntimeVersionID
                    )
            });
        }
    }

    //---------------------------------
    // ACTIVE / ARCHIVED -> DRAFT
    //---------------------------------

    if (version.Status === "Active" || version.Status === "Archieved") {
        items.push({
            text: "Return to Draft",
            icon: "bi-arrow-counterclockwise",
            action: () => revertVersionToDraft(version)
        });
    }

    //---------------------------------
    // ACTIVE
    //---------------------------------

    if(version.Status=="Active")
    {
        items.push({
            text: "Clone As Draft",
            icon: "bi-files",
            action: () => cloneActiveVersion(
                menuSectionId,
                menuTemplateRuntimeId,
                version.RuntimeVersionID
            )
        });
        items.push({
            text: "Clone to Existing Template...",
            icon: "bi-box-arrow-right",
            action: () => chooseCloneTargetTemplate(
                menuSectionId,
                menuTemplateRuntimeId,
                version.RuntimeVersionID
            )
        });
        items.push({
            text: "Clone to New Template",
            icon: "bi-file-earmark-plus",
            action: () => cloneVersionToNewTemplate(
                menuSectionId,
                menuTemplateRuntimeId,
                version.RuntimeVersionID
            )
        });
    }

    //---------------------------------
    // NO MENU
    //---------------------------------

    if(items.length==0)
        return;

    //---------------------------------
    // SHOW
    //---------------------------------

    renderContextMenu(e, items);
}
function hideContextMenu() {

    const menu =
        document.getElementById('customContextMenu');

    if (!menu)
        return;

    menu.classList.add('d-none');

    menu.innerHTML = '';
}
function renderContextMenu(event, items) {
    let menu =
        document.getElementById('customContextMenu');
    if (!menu) {
        menu = document.createElement('div');
        menu.id = 'customContextMenu';
        menu.className = 'custom-context-menu d-none';
        document.body.appendChild(menu);
    }
    menu.innerHTML = '';
    items.forEach(item => {
        const div =
            document.createElement('div');
        div.className = 'context-item';
        div.innerHTML = `<i class="bi ${item.icon} me-2"></i>${item.text}`;
        div.addEventListener('click', async function () {
            hideContextMenu();
            if (item.action)
                await item.action();
        });
        menu.appendChild(div);
    });
    menu.classList.remove('d-none');
    positionContextMenu(menu, event);
}
async function cloneTemplateToAnotherSection(sourceSectionId, sourceRuntimeTemplateId)
{
    hideContextMenu();
    const targetSectionId = await chooseCloneTargetSection(sourceSectionId);
    if (!targetSectionId) return;
    await cloneTemplateToSection(sourceSectionId, sourceRuntimeTemplateId, targetSectionId);
}

async function cloneTemplateToSection(sourceSectionId, sourceRuntimeTemplateId, targetSectionId)
{
    const sourceSection = getSectionCache(sourceSectionId);
    const sourceNode = sourceSection && sourceSection.Templates[sourceRuntimeTemplateId];
    if (!sourceNode) {
        showToast("Source Template could not be found.");
        return;
    }

    // A collapsed Template has no Version nodes in cache yet. Load its Version
    // metadata directly, without expanding the Template in the explorer.
    if (Number(sourceNode.Template.IDTemplate) > 0) {
        try {
            const result = await promisifyPageMethod(
                PageMethods.GetTemplateVersions,
                String(sourceNode.Template.IDTemplate)
            );
            const versions = JSON.parse(result || "[]");
            versions.forEach(function(version) {
                let node = Object.values(sourceNode.Versions || {}).find(function(existing) {
                    return Number(existing.VersionInfo && existing.VersionInfo.IDVersion) === Number(version.IDVersion);
                });
                if (node) {
                    const runtimeVersionId = node.VersionInfo.RuntimeVersionID;
                    node.VersionInfo = Object.assign({}, version, {
                        RuntimeVersionID: runtimeVersionId
                    });
                } else {
                    const runtimeVersionId = version.RuntimeVersionID || generateRuntimeID();
                    version.RuntimeVersionID = runtimeVersionId;
                    sourceNode.Versions[runtimeVersionId] = {
                        VersionInfo: version,
                        Structure: null
                    };
                }
            });
            sourceNode.VersionsLoaded = true;
        } catch (err) {
            console.error("Could not load Version list for Template copy:", err);
            showToast("Gagal memuat daftar Version Template. Silakan coba lagi.", "warning");
            return;
        }
    }

    const versionNodes = Object.values(sourceNode.Versions || {});
    let sourceVersionNode = null;
    if (currentTemplate &&
        String(currentTemplate.RuntimeTemplateID) === String(sourceRuntimeTemplateId) &&
        String(currentTemplate.SectionID) === String(sourceSectionId) &&
        currentVersion) {
        sourceVersionNode = versionNodes.find(function(node) {
            return String(node.VersionInfo && node.VersionInfo.RuntimeVersionID) === String(currentVersion.RuntimeVersionID);
        }) || null;
    }
    if (!sourceVersionNode) {
        sourceVersionNode = versionNodes.find(function(node) {
            return String(node.VersionInfo && node.VersionInfo.Status || "").toLowerCase() === "draft";
        }) || versionNodes.find(function(node) {
            return String(node.VersionInfo && node.VersionInfo.Status || "").toLowerCase() === "active";
        }) || null;
    }
    if (!sourceVersionNode) {
        showToast("Template ini tidak memiliki Current Version berstatus Draft atau Active untuk disalin.", "warning");
        return;
    }

    // Load only the current Version structure. Archived history is deliberately ignored.
    if (!sourceVersionNode.Structure && Number(sourceVersionNode.VersionInfo.IDVersion) > 0) {
        try {
            const json = await promisifyPageMethod(PageMethods.GetVersionStructure, String(sourceVersionNode.VersionInfo.IDVersion));
            const loaded = JSON.parse(json || "{}");
            if (loaded && loaded.VersionInfo && Array.isArray(loaded.Sections)) {
                sourceVersionNode.Structure = loaded;
                sourceVersionNode.VersionInfo = Object.assign({}, sourceVersionNode.VersionInfo, loaded.VersionInfo);
            }
        } catch (err) {
            console.error("Could not load current Version for Template copy:", err);
        }
    }
    if (!sourceVersionNode.Structure || !sourceVersionNode.Structure.VersionInfo) {
        showToast("Current Version structure gagal dimuat. Silakan coba lagi.", "warning");
        return;
    }

    const confirmed = await showConfirmation({
        title: "Copy Template to Section",
        message: "Copy Template beserta Current Version saja ke Section " + targetSectionId + " sebagai Template baru dengan Draft Version? History Version lama tidak akan ikut disalin. Template sumber tetap utuh."
    });
    if (!confirmed) return;

    // cloneTemplate uses the selected-template state. Point it explicitly at the dragged
    // source so the currently open Template cannot accidentally be copied instead.
    currentTemplate = sourceNode.Template;
    currentVersions = [sourceVersionNode];
    currentVersion = sourceVersionNode.VersionInfo;
    currentVersionData = sourceVersionNode.Structure;
    await cloneTemplate(targetSectionId);
}

async // TemplateNo is limited to 10 characters by the checklist master schema.
// Generate a short, deterministic-looking copy suffix and avoid collisions in the
// currently loaded Template cache before Save All sends the TVP to SQL Server.
function buildCopyTemplateNo(sourceTemplateNo)
{
    const source = String(sourceTemplateNo || "").trim();
    const base = source.substring(0, 6);
    const used = new Set();

    Object.values(templateCache.sections || {}).forEach(function(section) {
        Object.values(section.Templates || {}).forEach(function(node) {
            const value = node && node.Template && node.Template.TemplateNo;
            if (value) used.add(String(value).trim().toUpperCase());
        });
    });

    for (let n = 1; n <= 99; n++) {
        const candidate = base + "_C" + ("0" + n).slice(-2);
        if (candidate.length <= dbLength.TemplateNo && !used.has(candidate.toUpperCase()))
            return candidate;
    }

    throw new Error("Tidak tersedia nomor TemplateNo copy yang unik (maksimal 10 karakter).");
}

async function cloneTemplate(targetSectionId)
{
    removeExistingContextMenu();

    if(!currentTemplate || !currentVersionData)
    {
        showToast(
            "Open a version before cloning the template."
        );
        return;
    }

    // Clone seluruh struktur version yg sedang aktif
    const structure =
        JSON.parse(
            JSON.stringify(
                currentVersionData
            )
        );

    // ==========================
    // Template
    // ==========================

    const newTemplate =
        JSON.parse(
            JSON.stringify(
                currentTemplate
            )
        );

    newTemplate.IDTemplate = 0;
    if (targetSectionId)
        newTemplate.SectionID = String(targetSectionId);
    newTemplate.RuntimeTemplateID =
        generateRuntimeID();
    newTemplate.Dirty = true;
    // A cloned Template gets a fresh selected-company scope; SaveTemplateMetadata
    // will assign the current Company/Location instead of copying the source scope.
    newTemplate.CompanyScope = "S";
    newTemplate.IsActive = false;
    newTemplate.HasActiveVersion = false;
    newTemplate.MetadataDirty = true;
    newTemplate.TemplateNo = buildCopyTemplateNo(newTemplate.TemplateNo);

    // ==========================
    // Version
    // ==========================

    structure.VersionInfo.IDVersion = 0;
    structure.VersionInfo.RuntimeVersionID =
        generateRuntimeID();
    structure.VersionInfo.Dirty = true;
    structure.VersionInfo.Status =
        "Draft";

    // optional
    structure.VersionInfo.Version =
        "1.0";

    // ==========================
    // Sections (fresh IDs for sections, subsections, items and groups)
    // ==========================
    const sourceStructureForClone = JSON.parse(JSON.stringify(currentVersionData));
    const clonedStructure = cloneVersionStructureForTemplate(sourceStructureForClone, structure.VersionInfo);
    structure.Sections = clonedStructure.Sections;
    structure.VersionInfo = Object.assign(structure.VersionInfo, clonedStructure.VersionInfo);
    structure.VersionInfo.IDTemplate = 0;
    structure.VersionInfo.TemplateNo = newTemplate.TemplateNo;
    structure.VersionInfo.TemplateName = newTemplate.TemplateName;
    structure.VersionInfo.Version = "1.0";
    structure.VersionInfo.EffectiveDate = "";
    structure.VersionInfo.Remark = "";
    structure.VersionInfo.Dirty = true;

    // ==========================
    // Cache
    // ==========================

    const sectionCache =
        getSectionCache(
            newTemplate.SectionID
        );
    sectionCache.Dirty = true;
    sectionCache.Templates[newTemplate.RuntimeTemplateID] =
    {
        Template:
            newTemplate,

        Versions:
        {
            [
                structure.VersionInfo.RuntimeVersionID
            ]:
            {
                Info: structure.VersionInfo,
                VersionInfo: structure.VersionInfo,
                Structure: structure
            }
        }
    };
    currentTemplate = newTemplate;
    currentVersion =
        structure.VersionInfo;

    currentVersionData =
        structure;    
    currentTemplates =
        Object.values(
            sectionCache.Templates
        );
    templateCache.Dirty =
        true;

    await refreshCurrentTemplateExplorer(
        newTemplate.RuntimeTemplateID,
        structure.VersionInfo.RuntimeVersionID
    );

}
function findGroupById(runtimeGroupID)
{
    if(
        !currentItem ||
        !currentItem.Groups
    )
        return null;

    return currentItem.Groups.find(
        x =>
            x.RuntimeGroupID ==
            runtimeGroupID
    );
}
function checkMaxLength(
    result,
    value,
    maxLength,
    type,
    runtimeSectionID,
    runtimeItemID,
    runtimeGroupID,
    field,
    message
)
{
    if(
        (value || '').length >
        maxLength
    )
    {
        addValidationError(
            result,
            type,
            runtimeSectionID,
            runtimeItemID,
            runtimeGroupID,
            field,
            message
        );
    }
}
async function validateCurrentTemplate() {

    const result =
        createValidationResult();

    //--------------------------------
    // TEMPLATE
    //--------------------------------

    if (!currentTemplate) {
        addValidationError(
            result,
            "TEMPLATE",
            null,
            null,
            null,
            null,
            "No template selected."
        );

        return result;
    }

    if (!currentTemplate.TemplateNo ||
        !currentTemplate.TemplateNo.trim()) {

        addValidationError(
            result,
            "TEMPLATE",
            null,
            null,
            null,
            "TemplateNo",
            "Template No is required."
        );
    }
    checkMaxLength(
        result,
        currentTemplate.TemplateNo,
        dbLength.TemplateNo,
        'TEMPLATE',
        null,
        null,
        null,
        'TemplateNo',
        `Template No maksimal ${dbLength.TemplateNo} karakter.`
    );
    if (!currentTemplate.TemplateName ||
        !currentTemplate.TemplateName.trim()) {

        addValidationError(
            result,
            "TEMPLATE",
            null,
            null,
            null,
            "TemplateName",
            "Template Name is required."
        );
    }
    checkMaxLength(
        result,
        currentTemplate.TemplateName,
        dbLength.TemplateName,
        'TEMPLATE',
        null,
        null,
        null,
        'TemplateName',
        `Template Name maksimal ${dbLength.TemplateName} karakter.`
    );
    //--------------------------------
    // DRAFT
    //--------------------------------

    const cache =
        getTemplateCache(
            currentTemplate.SectionID,
            currentTemplate.RuntimeTemplateID
        );

    const draft =
        Object.values(cache && cache.Versions || {}).find(x => {
            const status = String(x && x.VersionInfo && x.VersionInfo.Status || "").toUpperCase();
            return status === "DRAFT" && !!x.Structure;
        });

    if (!draft)
        return result;

    const ver =
        draft.Structure.VersionInfo;
    currentVersionData = draft.Structure;
    //--------------------------------
    // VERSION
    //--------------------------------

    if (!ver.Version ||
        !ver.Version.trim()) {

        addValidationError(
            result,
            "VERSION",
            null,
            null,
            null,
            "Version",
            "Version is required."
        );
    }
    checkMaxLength(
        result,
        ver.Version,
        dbLength.VersionName,
        'VERSION',
        null,
        null,
        null,
        'Version',
        `Version maksimal ${dbLength.VersionName} karakter.`
    );
    if (!ver.EffectiveDate) {

        addValidationError(
            result,
            "VERSION",
            null,
            null,
            null,
            "EffectiveDate",
            "Effective Date is required."
        );
    }

    const versionHasDefaultOptions =
        Array.isArray(ver.StatusOption) &&
        ver.StatusOption.some(option => String(option || "").trim() !== "");
    const hasItemUsingVersionDefaults =
        (draft.Structure.Sections || []).some(section =>
            (section.Items || []).some(item =>
                item.ItemType === "OPTION" && item.UseDefaultOption
            )
        );

    if (hasItemUsingVersionDefaults && !versionHasDefaultOptions) {
        addValidationError(
            result,
            "VERSION",
            null,
            null,
            null,
            "StatusOption",
            "Default Option List is required because at least one OPTION item uses Version Default Option."
        );
    }

    //--------------------------------
    // SECTION
    //--------------------------------

    if (!draft.Structure.Sections ||
        draft.Structure.Sections.length == 0) {

        addValidationError(
            result,
            "VERSION",
            null,
            null,
            null,
            null,
            "At least one section required."
        );

        return result;
    }

    //--------------------------------
    // SECTION LOOP
    //--------------------------------

    draft.Structure.Sections.forEach(
        section => {

        if (!section.Items ||
            section.Items.length == 0) {

            addValidationError(
                result,
                "SECTION",
                section.RuntimeSectionID,
                null,
                null,
                null,
                "Section must contain at least one item."
            );
        }

        if (!section.SectionName ||
            !section.SectionName.trim()) {

            addValidationError(
                result,
                "SECTION",
                section.RuntimeSectionID,
                null,
                null,
                "SectionName",
                "Category Name is required."
            );
        }
        checkMaxLength(
            result,
            section.SectionName,
            dbLength.SectionName,
            'SECTION',
            section.RuntimeSectionID,
            null,
            null,
            'SectionName',
            `Category Name maksimal ${dbLength.SectionName} karakter.`
        );
        //--------------------------------

        section.Items.forEach(
            item => {

            //------------------------
            // ITEM NAME
            //------------------------

            if (!item.ItemName ||
                !item.ItemName.trim()) {

                addValidationError(
                    result,
                    "ITEM",
                    section.RuntimeSectionID,
                    item.RuntimeItemID,
                    null,
                    "ItemName",
                    "Item Name is required."
                );
            }
            checkMaxLength(
                result,
                item.ItemName,
                dbLength.ItemName,
                'ITEM',
                section.RuntimeSectionID,
                item.RuntimeItemID,
                null,
                'ItemName',
                `Item Name maksimal ${dbLength.ItemName} karakter.`
            );
            //------------------------
            // RANGE
            //------------------------

            if (item.ItemType ==
                "RANGE") {

                if (item.MinValue ==
                    null ||
                    item.MinValue === "") {

                    addValidationError(
                        result,
                        "ITEM",
                        section.RuntimeSectionID,
                        item.RuntimeItemID,
                        null,
                        "MinValue",
                        "Min Value is required."
                    );
                }

                if (item.MaxValue ==
                    null ||
                    item.MaxValue === "") {

                    addValidationError(
                        result,
                        "ITEM",
                        section.RuntimeSectionID,
                        item.RuntimeItemID,
                        null,
                        "MaxValue",
                        "Max Value is required."
                    );
                }

                if (
                    item.MinValue != "" &&
                    item.MaxValue != "" &&
                    item.MinValue != null &&
                    item.MaxValue != null
                ) {
                    if (Number(item.MinValue)
                        >
                        Number(item.MaxValue)) 
                    {
                        addValidationError(
                            result,
                            "ITEM",
                            section.RuntimeSectionID,
                            item.RuntimeItemID,
                            null,
                            "MinValue",
                            "Min Value must be less than or equal to Max Value."
                        );
                    }
                }

            }

            //------------------------
            // INPUT
            //------------------------

            if (item.ItemType ==
                "INPUT") {

            }
            if(
                (
                    item.ItemType=="INPUT"
                    ||
                    item.ItemType=="RANGE"
                )
                &&
                item.UseTolerance
            )
            {
                if(
                    item.MinTolerance===""
                    ||
                    item.MinTolerance==null
                )
                {
                    addValidationError(
                        result,
                        "ITEM",
                        section.RuntimeSectionID,
                        item.RuntimeItemID,
                        null,
                        "MinTolerance",
                        "Min Tolerance is required."
                    );
                }

                if(
                    item.MaxTolerance===""
                    ||
                    item.MaxTolerance==null
                )
                {
                    addValidationError(
                        result,
                        "ITEM",
                        section.RuntimeSectionID,
                        item.RuntimeItemID,
                        null,
                        "MaxTolerance",
                        "Max Tolerance is required."
                    );
                }

                if(
                    Number(item.MinTolerance)>
                    Number(item.MaxTolerance)
                )
                {
                    addValidationError(
                        result,
                        "ITEM",
                        section.RuntimeSectionID,
                        item.RuntimeItemID,
                        null,
                        "MinTolerance",
                        "Min Tolerance must be less than or equal to Max Tolerance."
                    );
                }
            }            
            
            //-------------------------------------------------
            // MODEL / TOLERANCE
            //-------------------------------------------------

            if (
                item.ItemType == "INPUT" ||
                item.ItemType == "RANGE"
            )
            {
                //--------------------------------
                // Min Tolerance
                //--------------------------------

                if (
                    item.MinTolerance !== "" &&
                    item.MinTolerance != null &&
                    isNaN(Number(item.MinTolerance))
                )
                {
                    addValidationError(
                        result,
                        "ITEM",
                        section.RuntimeSectionID,
                        item.RuntimeItemID,
                        null,
                        "MinTolerance",
                        "Min Tolerance must be numeric."
                    );
                }

                //--------------------------------
                // Max Tolerance
                //--------------------------------

                if (
                    item.MaxTolerance !== "" &&
                    item.MaxTolerance != null &&
                    isNaN(Number(item.MaxTolerance))
                )
                {
                    addValidationError(
                        result,
                        "ITEM",
                        section.RuntimeSectionID,
                        item.RuntimeItemID,
                        null,
                        "MaxTolerance",
                        "Max Tolerance must be numeric."
                    );
                }

                //--------------------------------
                // Compare
                //--------------------------------

                if (
                    item.MinTolerance !== "" &&
                    item.MaxTolerance !== "" &&
                    item.MinTolerance != null &&
                    item.MaxTolerance != null
                )
                {
                    if (
                        Number(item.MinTolerance) >
                        Number(item.MaxTolerance)
                    )
                    {
                        addValidationError(
                            result,
                            "ITEM",
                            section.RuntimeSectionID,
                            item.RuntimeItemID,
                            null,
                            "MinTolerance",
                            "Min Tolerance must be less than or equal to Max Tolerance."
                        );
                    }
                }
            }
            else
            {
                //--------------------------------
                // OPTION / GROUP
                //--------------------------------

                item.ModelCode = "";
                item.MinTolerance = "";
                item.MaxTolerance = "";
            }            
            //-------------------------------------------------
            // OPTION
            //-------------------------------------------------

            if (item.ItemType == "OPTION")
            {
                if (!item.UseDefaultOption)
                {
                    if (
                        !item.OptionList ||
                        item.OptionList.length == 0
                    )
                    {
                        addValidationError(
                            result,
                            "ITEM",
                            section.RuntimeSectionID,
                            item.RuntimeItemID,
                            null,
                            "OptionList",
                            "Option List is required."
                        );
                    }
                }
            }

            //------------------------
            // NATIVE REPEAT
            //------------------------
            if (item.ItemType === "REPEAT") {
                const cfg = item.Repeat || {};
                const fields = Array.isArray(item.RepeatFields) ? item.RepeatFields : [];
                if (!["FIELDS","OBJECTS"].includes(String(cfg.RepeatMode || "").toUpperCase()))
                    addValidationError(result,"ITEM",section.RuntimeSectionID,item.RuntimeItemID,null,"RepeatMode","REPEAT mode must be FIELDS or OBJECTS.");
                if (Number(cfg.ColumnCount || 0) < 1 || Number(cfg.ColumnCount || 0) > 6)
                    addValidationError(result,"ITEM",section.RuntimeSectionID,item.RuntimeItemID,null,"ColumnCount","REPEAT columns must be between 1 and 6.");
                if (fields.length < 2)
                    addValidationError(result,"ITEM",section.RuntimeSectionID,item.RuntimeItemID,null,"RepeatFields","REPEAT must contain at least 2 child fields.");
                if (cfg.IsCalculateVarMtd === true || cfg.IsCalculateVarMtd === 1 || cfg.IsCalculateVarMtd === "1") {
                    if (fields.length !== 2)
                        addValidationError(result,"ITEM",section.RuntimeSectionID,item.RuntimeItemID,null,"RepeatFields","Variance/MTD calculation requires exactly 2 child fields: Start then Stop.");
                    else {
                        const firstType=String(fields[0].FieldType||"").toUpperCase();
                        const secondType=String(fields[1].FieldType||"").toUpperCase();
                        if (firstType!==secondType || !["NUMBER","TIME"].includes(firstType))
                            addValidationError(result,"ITEM",section.RuntimeSectionID,item.RuntimeItemID,null,"FieldType","Variance/MTD requires matching NUMBER/NUMBER or TIME/TIME fields. Field 1 is Start and field 2 is Stop.");
                        if (firstType==="NUMBER") {
                            const varianceFactor=Number(cfg.VarianceFactor == null ? 1 : cfg.VarianceFactor);
                            if (!Number.isFinite(varianceFactor) || varianceFactor<=0 ||
                                varianceFactor>999999999999.999999 || Number(varianceFactor.toFixed(6))!==varianceFactor)
                                addValidationError(result,"ITEM",section.RuntimeSectionID,item.RuntimeItemID,null,"VarianceFactor","Numeric REPEAT multiplier must be positive, up to 999999999999.999999, with at most 6 decimal places.");
                            if (String(cfg.VarianceFactorLabel || '').trim().length>100)
                                addValidationError(result,"ITEM",section.RuntimeSectionID,item.RuntimeItemID,null,"VarianceFactorLabel","Third textbox label is limited to 100 characters.");
                        }
                    }
                }
                const identities = new Set();
                fields.forEach(function(field,index) {
                    const idRepeat=Number(field.IDRepeat||0);
                    const runtimeRepeatId=Number(field.RuntimeRepeatID||0);
                    const identity=idRepeat>0?idRepeat:runtimeRepeatId;
                    const fieldType=String(field.FieldType || "").toUpperCase();
                    field.IsRequired=true;
                    if (!Number.isInteger(identity) || identity===0 || (idRepeat<=0 && runtimeRepeatId>=0) || identities.has(String(identity)))
                        addValidationError(result,"REPEAT",section.RuntimeSectionID,item.RuntimeItemID,index,"IDRepeat","Every REPEAT child field must have a unique IDRepeat identity.");
                    identities.add(String(identity));
                    if (!String(field.FieldLabel || "").trim())
                        addValidationError(result,"REPEAT",section.RuntimeSectionID,item.RuntimeItemID,index,"FieldLabel","REPEAT field label is required.");
                    if (!["NUMBER","RANGE","OPTION","TEXT","TIME"].includes(fieldType))
                        addValidationError(result,"REPEAT",section.RuntimeSectionID,item.RuntimeItemID,index,"FieldType","Unsupported REPEAT child field type.");
                    const options=Array.isArray(field.OptionList)?field.OptionList:String(field.OptionList||"").split(";");
                    if (fieldType==="OPTION" && !options.some(x=>String(x).trim()))
                        addValidationError(result,"REPEAT",section.RuntimeSectionID,item.RuntimeItemID,index,"OptionList","OPTION child requires at least one option.");
                    if (field.MinValue!=null && field.MaxValue!=null && Number(field.MinValue)>Number(field.MaxValue))
                        addValidationError(result,"REPEAT",section.RuntimeSectionID,item.RuntimeItemID,index,"MinValue","Minimum must not exceed maximum.");
                });
                if (String(cfg.RepeatMode).toUpperCase()==="OBJECTS" && String(cfg.CountMode).toUpperCase()==="FIXED" && Number(cfg.FixedCount||0)<1)
                    addValidationError(result,"ITEM",section.RuntimeSectionID,item.RuntimeItemID,null,"FixedCount","Fixed object count must be at least one.");
                if (String(cfg.RepeatMode).toUpperCase()==="OBJECTS" && String(cfg.CountMode).toUpperCase()==="FLEX" && cfg.MinCount!=null && cfg.MaxCount!=null && Number(cfg.MinCount)>Number(cfg.MaxCount))
                    addValidationError(result,"ITEM",section.RuntimeSectionID,item.RuntimeItemID,null,"Count","Minimum object count must not exceed maximum.");
            }

            //------------------------
            // GROUP (legacy)
            //------------------------

            if (item.ItemType ==
                "GROUP") {

                if (!item.Groups ||
                    item.Groups.length == 0) {

                    addValidationError(
                        result,
                        "ITEM",
                        section.RuntimeSectionID,
                        item.RuntimeItemID,
                        null,
                        null,
                        "Group Configuration required."
                    );
                }
                else {

                    item.Groups.forEach(
                        group => {

                        if (!group.GroupName ||
                            !group.GroupName.trim()) {

                            addValidationError(
                                result,
                                "GROUP",
                                section.RuntimeSectionID,
                                item.RuntimeItemID,
                                group.RuntimeGroupID,
                                "GroupName",
                                "Group Name required."
                            );
                        }
                        checkMaxLength(
                            result,
                            group.GroupName,
                            dbLength.GroupName,
                            'GROUP',
                            section.RuntimeSectionID,
                            item.RuntimeItemID,
                            group.RuntimeGroupID,
                            'GroupName',
                            `Group Name maksimal ${dbLength.GroupName} karakter.`
                        );
                        // if (!group.Unit ||
                        //     !group.Unit.trim()) {

                        //     addValidationError(
                        //         result,
                        //         "GROUP",
                        //         section.RuntimeSectionID,
                        //         item.RuntimeItemID,
                        //         group.RuntimeGroupID,
                        //         "Unit",
                        //         "Group Unit required."
                        //     );
                        // }

                        // GROUP supports 2 required field labels and 1 optional third label.
                        // The UI keeps three slots, but a blank third slot means this group uses 2 columns.
                        const fields = Array.isArray(group.FieldList)
                            ? group.FieldList
                            : [];

                        if (fields.length < 2 || fields.length > 3) {
                            addValidationError(
                                result,
                                "GROUP",
                                section.RuntimeSectionID,
                                item.RuntimeItemID,
                                group.RuntimeGroupID,
                                "FieldList",
                                "GROUP must have 2 or 3 field labels."
                            );
                        }

                        if (!fields[0] || !String(fields[0]).trim()) {
                            addValidationError(
                                result,
                                "GROUP",
                                section.RuntimeSectionID,
                                item.RuntimeItemID,
                                group.RuntimeGroupID,
                                "FieldList",
                                "First Group Field Label is required."
                            );
                        }

                        if (!fields[1] || !String(fields[1]).trim()) {
                            addValidationError(
                                result,
                                "GROUP",
                                section.RuntimeSectionID,
                                item.RuntimeItemID,
                                group.RuntimeGroupID,
                                "FieldList",
                                "Second Group Field Label is required."
                            );
                        }

                        // Third label is optional; if blank, this group uses only the first two columns.

                    });

                }
            }

        });

    });

    //---------------------------------
    // SERVER VALIDATION
    //---------------------------------
    const payload = 
                {
                    Template:
                        currentTemplate,
                    Version:
                        draft.Structure
                };
    const check = await promisifyPageMethod(
        PageMethods
        .ValidateTemplate, 
        JSON.stringify(payload)
    );  
    if(!check.success) {
        addValidationError(
            result,
            check.firstError.type,
            null,
            null,
            null,
            check.firstError.field,
            check.firstError.message
        );

    }

    return result;
}
function focusValidationControl(el)
{
    if(!el)
        return;

    el.scrollIntoView({
        behavior:"smooth",
        block:"center"
    });

    el.classList.add(
        "validation-highlight"
    );

    setTimeout(
        ()=>{
            el.classList.remove(
                "validation-highlight"
            );
        },
        2500
    );

    if(
        el.focus &&
        typeof el.focus=="function"
    )
    {
        el.focus();
    }
}
async function gotoValidationError(err)
{
    if(!err)
        return;

    //--------------------------------
    // TEMPLATE
    //--------------------------------

    if(err.type=="TEMPLATE")
    {
        await showTemplateRootProperties(currentTemplate, currentVersion);

        await delay(50);

        const el=
            document.querySelector(
                `[data-field="${err.field}"]`
            );

        focusValidationControl(el);

        return;
    }

    //--------------------------------
    // VERSION
    //--------------------------------

    if(err.type=="VERSION")
    {
        showVersionProperties(
            currentVersionData.VersionInfo
        );

        await delay(50);

        if(err.field)
        {
            const el=
                document.querySelector(
                    `[data-field="${err.field}"]`
                );

            focusValidationControl(
                el
            );
        }

        return;
    }

    //--------------------------------
    // SECTION
    //--------------------------------

    if(
        err.runtimeSectionID
    )
    {
        const sec=
            document.querySelector(
                `.section-card[data-id="${err.runtimeSectionID}"]`
            );

        if(sec)
        {
            focusValidationControl(
                sec
            );
        }
    }

    //--------------------------------
    // ITEM
    //--------------------------------

    if(
        err.runtimeItemID
    )
    {
        const row=
            document.querySelector(
                `.item-row[data-id="${err.runtimeItemID}"]`
            );

        if(row)
        {
            selectItem(
                row
            );

            await delay(
                50
            );

            if(err.field)
            {
                const el=
                    document.querySelector(
                        `[data-field="${err.field}"]`
                    );

                focusValidationControl(
                    el
                );
            }
            else
            {
                //--------------------------------
                // OBJECT ERROR
                //--------------------------------

                if(
                    err.message.includes(
                        "Group"
                    )
                )
                {
                    const panel=
                        document.getElementById(
                            "groupProperties"
                        );

                    focusValidationControl(
                        panel
                    );
                }
            }
        }

        return;
    }

    //--------------------------------
    // GROUP
    //--------------------------------

    if(
        err.runtimeGroupID
    )
    {
        const row=
            document.querySelector(
                `.item-row[data-id="${err.runtimeItemID}"]`
            );

        if(row)
        {
            selectItem(
                row
            );

            await delay(
                50
            );

            let el=null;

            if(
                err.field=="GroupName"
            )
            {
                el=
                document.querySelector(
                `[data-id="${err.runtimeGroupID}"][data-field="GroupName"]`
                );
            }

            if(
                err.field=="Unit"
            )
            {
                el=
                document.querySelector(
                `[data-id="${err.runtimeGroupID}"][data-field="Unit"]`
                );
            }

            if(
                err.field=="FieldList"
            )
            {
                el=
                document.querySelector(
                `[data-id="${err.runtimeGroupID}"][data-field="FieldList"]`
                );
            }

            if(el)
            {
                focusValidationControl(
                    el
                );
            }
            else
            {
                const panel=
                    document.getElementById(
                        "groupProperties"
                    );

                focusValidationControl(
                    panel
                );
            }
        }
    }
}
function delay(ms)
{
    return new Promise(
        resolve=>
            setTimeout(
                resolve,
                ms
            )
    );
}
async function saveTemplate(runtimeTemplateID, isPublish)
{
    //---------------------------------
    // FIND TEMPLATE
    //---------------------------------

    let templateNode=null;
    let sectionID=null;

    Object.entries(
        templateCache.sections
    ).some(
        ([secId,sec])=>
        {
            const tpl=
                sec.Templates[
                    runtimeTemplateID
                ];

            if(tpl)
            {
                templateNode=tpl;
                sectionID=secId;
                return true;
            }

            return false;
        }
    );

    if(!templateNode)
        return false;

    //---------------------------------
    // DRAFT
    //---------------------------------

    const draft=
        Object.values(
            templateNode.Versions
        )
        .find(
            x=>
                x.VersionInfo.Status==
                "Draft"
        );

    if(!draft)
        return true;

    //---------------------------------
    // VALIDATE UI
    //---------------------------------
    ensureUniqueRepeatRuntimeIDsInCache();
    normalizeVersionStructure(
        draft.Structure
    );
    const valid=
        await validateCurrentTemplate(
            draft.Structure
        );

    if(!valid.success)
    {
        gotoValidationError(
            valid.firstError
        );

        showToast(
            valid.firstError.message
        );

        return false;
    }

    const deleted=
    {
        Templates:
        templateCache.deleted.templates.filter(
            x=>
            x.IDTemplate==
            runtimeTemplateID
        ),

        Versions:
        templateCache.deleted.versions.filter(
            x=>
            x.IDTemplate==
            runtimeTemplateID
        )

    };

    //---------------------------------
    // PAYLOAD
    //---------------------------------
    const payload =
    {
        Templates:
        [
            {
                Template: templateNode.Template,
                Version: draft.Structure,
                Deleted: deleted
            }
        ],
        EmployeeID: getLoginData().employeeid,
        Published: isPublish ? 'Y' : '',
        CompanyID: companyId,
        LocationID: locationId
    };

    //---------------------------------
    // SAVE
    //---------------------------------
    const save = await promisifyPageMethod(
        PageMethods
        .SaveAllTemplate, 
        JSON.stringify(payload)
    );  
    if(!save.success)
    {
        if (save.conflict) {
            markTemplateExternalConflict(sectionID);
            showToast(
                'Save blocked. Another user has changed this Template. Reload the latest data before continuing.',
                'danger'
            );
        } else {
            showToast(
                save.message
            );
        }

        return false;
    }

    //---------------------------------
    // PATCH IDENTITY
    //---------------------------------
    if(
        save.IdentityMap &&
        save.IdentityMap.length > 0
    )
    {
        patchSavedIdentity(
            save
        );
    }
    clearTemplateDirty(templateNode);

    //---------------------------------
    // CLEAR DELETE
    //---------------------------------
    templateCache.deleted.versions=[];
    templateCache.deleted.templates=[];

    //---------------------------------
    // DIRTY
    //---------------------------------

    clearBuilderPanel();
    clearPropertiesPanel();
    if (isPublish) {
        // Version nodes use VersionInfo as their metadata object. There is no
        // draft.Info property; touching it throws after the server has published.
        if (!draft.VersionInfo)
            draft.VersionInfo = {};
        draft.VersionInfo.Status = 'Active';

        if (draft.Structure) {
            if (!draft.Structure.VersionInfo)
                draft.Structure.VersionInfo = draft.VersionInfo;
            draft.Structure.VersionInfo.Status = 'Active';
            // Keep both references canonical after identity patching.
            draft.Structure.VersionInfo = draft.VersionInfo;
        }
    }
    onTemplateClick(null, templateNode.Template.RuntimeTemplateID, sectionID);
    try {
        await refreshSavedTemplateSection(sectionID);
    } catch (refreshError) {
        console.warn("Template saved, but explorer status refresh failed:", refreshError);
    }

    showToast(
        "Template saved."
    );

    return true;
}
function clearDeletedList(idTemplate)
{
    templateCache.deleted.templates=
    templateCache.deleted.templates
    .filter(
    x=>
    x.RuntimeTemplateID!=
    idTemplate
    );

    templateCache.deleted.versions=
    templateCache.deleted.versions
    .filter(
    x=>
    x.RuntimeTemplateID!=
    idTemplate
    );

    templateCache.deleted.sections=
    templateCache.deleted.sections
    .filter(
    x=>
    x.RuntimeTemplateID!=
    idTemplate
    );

    templateCache.deleted.items=
    templateCache.deleted.items
    .filter(
    x=>
    x.RuntimeTemplateID!=
    idTemplate
    );

    templateCache.deleted.groups=
    templateCache.deleted.groups
    .filter(
    x=>
    x.RuntimeTemplateID!=
    idTemplate
    );
}
function patchSavedIdentity(saveResult)
{
    if (!saveResult || !saveResult.IdentityMap)
        return;

    const templateNodes = [];
    Object.values(templateCache.sections || {}).forEach(function(section)
    {
        Object.values(section.Templates || {}).forEach(function(node)
        {
            templateNodes.push(node);
        });
    });

    saveResult.IdentityMap.forEach(function(m)
    {
        templateNodes.forEach(function(node)
        {
            const template = node.Template;
            if (m.Entity === "Template" &&
                template.RuntimeTemplateID == m.RuntimeID)
            {
                template.IDTemplate = m.ID;
                template.IsActive = true;
            }

            Object.values(node.Versions || {}).forEach(function(ver)
            {
                const structure = ver.Structure;
                if (m.Entity === "Version" &&
                    ver.VersionInfo.RuntimeVersionID == m.RuntimeID)
                {
                    ver.VersionInfo.IDVersion = m.ID;
                    if (ver.Info) ver.Info.IDVersion = m.ID;
                    if (structure && structure.VersionInfo)
                        structure.VersionInfo.IDVersion = m.ID;
                }

                if (!structure || !structure.Sections) return;
                structure.Sections.forEach(function(sec)
                {
                    if (m.Entity === "Section" && sec.RuntimeSectionID == m.RuntimeID)
                    {
                        sec.IDSection = m.ID;
                        const sectionElement = document.querySelector('[data-id="' + m.RuntimeID + '"]');
                        if (sectionElement) sectionElement.dataset.sectionId = m.ID;
                    }

                    (sec.SubSections || []).forEach(function(sub)
                    {
                        if (m.Entity === "SubSection" && sub.RuntimeSubSectionID == m.RuntimeID)
                        {
                            // Keep the runtime key stable for DOM handlers and update child DB foreign keys.
                            sub.IDSubSection = m.ID;
                            (sec.Items || []).forEach(function(item) {
                                if (Number(item.RuntimeSubSectionID || 0) === Number(m.RuntimeID))
                                    item.IDSubSection = m.ID;
                            });
                        }
                    });

                    (sec.Items || []).forEach(function(item)
                    {
                        if (m.Entity === "Item" && item.RuntimeItemID == m.RuntimeID)
                        {
                            item.IDItem = m.ID;
                            const itemElement = document.querySelector('[data-id="' + m.RuntimeID + '"]');
                            if (itemElement) itemElement.dataset.itemId = m.ID;
                        }

                        (item.Groups || []).forEach(function(group)
                        {
                            if (m.Entity === "Group" && group.RuntimeGroupID == m.RuntimeID)
                                group.IDGroup = m.ID;
                        });
                        (item.RepeatFields || []).forEach(function(field) {
                            if (m.Entity === "RepeatField" && Number(field.RuntimeRepeatID) === Number(m.RuntimeID))
                                field.IDRepeat = Number(m.ID);
                        });
                    });
                });
            });
        });
    });
}
function syncVisibleTemplateMetadataBeforeSave()
{
    if (!currentTemplate) return;

    const scopeSelect = document.getElementById("propCompanyScope");
    const typeSelect = document.getElementById("propTemplateType");
    const inspectionSelect = document.getElementById("propInspectionType");
    const cache = getTemplateCache(currentTemplate.SectionID, currentTemplate.RuntimeTemplateID);
    const cachedTemplate = cache && cache.Template;
    let changed = false;
    const values = {};
    const templateNameInput = document.getElementById("propTemplateName");
    let templateNameChanged = false;

    if (templateNameInput && !templateNameInput.disabled) {
        const nextName = String(templateNameInput.value == null ? "" : templateNameInput.value);
        if (String(currentTemplate.TemplateName == null ? "" : currentTemplate.TemplateName) !== nextName) {
            currentTemplate.TemplateName = nextName;
            currentTemplate.TemplateNameDirty = true;
            if (cachedTemplate) {
                cachedTemplate.TemplateName = nextName;
                cachedTemplate.TemplateNameDirty = true;
            }
            templateNameChanged = true;
        }
    }

    if (scopeSelect) values.CompanyScope = scopeSelect.value || "S";
    if (typeSelect) values.TemplateType = typeSelect.value || "W";
    if (inspectionSelect && typeSelect && typeSelect.value === "I")
        values.InspectionTypeCode = inspectionSelect.value || "";
    if (typeSelect && typeSelect.value !== "I") {
        values.InspectionTypeCode = "";
        values.InspectionTypeDetailCode = "";
    }

    Object.keys(values).forEach(function(key) {
        if (String(currentTemplate[key] == null ? "" : currentTemplate[key]) !== String(values[key])) {
            changed = true;
        }
        currentTemplate[key] = values[key];
        if (cachedTemplate) cachedTemplate[key] = values[key];
    });

    // Always keep the selected Template and its canonical cache node in sync.
    // Inspection Detail selections live in the template's tag list, not in the
    // dropdown's current value; preserve that semicolon-delimited value here.
    if (cachedTemplate && currentTemplate.InspectionTypeDetailCode !== undefined)
        cachedTemplate.InspectionTypeDetailCode = currentTemplate.InspectionTypeDetailCode;

    // The visible controls are the final source of truth at Save time. This also
    // protects metadata-only edits if a browser change event was not dispatched.
    if (changed) {
        currentTemplate.MetadataDirty = true;
        if (cachedTemplate) cachedTemplate.MetadataDirty = true;
        templateCache.Dirty = true;
    }
    if (templateNameChanged) {
        templateCache.Dirty = true;
        refreshTemplateExplorerName(cachedTemplate || currentTemplate);
        evaluateDirtyState();
        scheduleTemplateSessionDraftSave();
    }
}
async function saveAllTemplate()
{
    // Prevent saving stale cached data after another user has persisted a newer
    // revision. The server also enforces this check as the final safety barrier.
    const conflictedSection = Object.keys(templateCache.sections || {}).find(function(sectionId) {
        return getSectionCache(sectionId) && getSectionCache(sectionId).ExternalRevisionChanged;
    });
    if (conflictedSection) {
        showToast(
            'Save blocked. Section ' + conflictedSection +
            ' has changes from another user. Reload the latest Template first.',
            'danger'
        );
        return;
    }

    // Prevent a second click while the complete Save All pipeline is still running.
    if (saveAllTemplate._busy) return;

    syncVisibleTemplateMetadataBeforeSave();

    // Validate required Inspection metadata before sending any checklist data.
    // SaveTemplateMetadata runs after SaveAllTemplate; without this preflight a
    // new Inspection template could save its structure and then fail metadata
    // persistence, leaving the user with a misleading follow-up load error.
    const missingInspectionType = [];
    Object.values(templateCache.sections || {}).forEach(function(section) {
        Object.values(section.Templates || {}).forEach(function(node) {
            const tpl = node && node.Template;
            if (tpl && tpl.MetadataDirty &&
                String(tpl.TemplateType || 'W').toUpperCase() === 'I' &&
                !String(tpl.InspectionTypeCode || '').trim()) {
                missingInspectionType.push(node);
            }
        });
    });
    if (missingInspectionType.length) {
        const missing = missingInspectionType[0];
        if (currentTemplate && String(currentTemplate.Template && currentTemplate.Template.RuntimeTemplateID) !== String(missing.Template.RuntimeTemplateID)) {
            currentTemplate = missing;
            await showTemplateRootProperties(missing.Template, null);
        }
        const inspectionSelect = document.getElementById('propInspectionType');
        if (inspectionSelect) {
            inspectionSelect.focus();
            inspectionSelect.classList.add('is-invalid');
            inspectionSelect.addEventListener('change', function clearInspectionTypeError() {
                inspectionSelect.classList.remove('is-invalid');
                inspectionSelect.removeEventListener('change', clearInspectionTypeError);
            }, { once: true });
        }
        showToast('Inspection Type is required. Please select an Inspection Type before saving.', 'warning');
        return;
    }

    // Flush the currently visible builder DOM into the canonical draft object before
    // constructing the Save All payload. This prevents recently moved/added Sub-sections
    // and their child Item parent IDs from being omitted by a stale cached structure.
    if (currentVersionData && currentTemplate && currentVersionData.VersionInfo) {
        const currentVersionRuntimeId = Number(currentVersionData.VersionInfo.RuntimeVersionID || currentVersionData.VersionInfo.IDVersion || 0);
        const cache = getTemplateCache(currentTemplate.SectionID, currentTemplate.RuntimeTemplateID);
        const draftNode = cache && Object.values(cache.Versions || {}).find(node =>
            String(node?.VersionInfo?.Status) === 'Draft' &&
            Number(node?.VersionInfo?.RuntimeVersionID || node?.VersionInfo?.IDVersion || 0) === currentVersionRuntimeId
        );
        if (draftNode) {
            // The active editor is authoritative for the draft currently on screen,
            // even if an older cache path left Structure pointing at a different object.
            if (!syncItemOrder()) {
                showToast("Save blocked: ada Item/Sub-section yang tidak cocok dengan struktur editor. Muat ulang Version sebelum menyimpan.", "warning");
                return;
            }
            draftNode.VersionInfo = currentVersionData.VersionInfo;
            draftNode.Structure = currentVersionData;
        }
    }

    //-----------------------------------
    // Nothing dirty
    //-----------------------------------

    const hasPendingDelete =
    (
        (templateCache.deleted.templates || []).length > 0
        ||
        (templateCache.deleted.versions || []).length > 0
    );
    const hasMetadataDirty = hasDirtyTemplateMetadata();

    if(
        !templateCache.Dirty &&
        !hasPendingDelete &&
        !hasMetadataDirty
    )
    {
        clearTemplateSessionDraft();
        showToast(
            "Nothing to save."
        );
        return;
    }

    // if(!templateCache.Dirty)
    // {
    //     showToast(
    //         "Nothing to save."
    //     );
    //     return;
    // }

    //-----------------------------------
    // Build Payload
    //-----------------------------------
    ensureUniqueRepeatRuntimeIDsInCache();
    const payload =
    {
        Templates:[],
        Deleted:
        {
            templates:
                Array.from(
                    templateCache.deleted.templates || []
                ),

            versions:
                Array.from(
                    templateCache.deleted.versions || []
                )
        },
        EmployeeID:
            getLoginData().employeeid,
        Published:'',
        CompanyID: companyId,
        LocationID: locationId
    };

    Object.entries(
        templateCache.sections
    )
    .forEach(([sectionID,secCache])=>
    {
        //--------------------------------
        // Section not dirty
        //--------------------------------

        if(
            !secCache.Dirty
        )
            return;

        //--------------------------------
        // Templates
        //--------------------------------
        Object.values(
            secCache.Templates
        )
        .forEach(tpl=>
        {
            //--------------------------------
            // Template not dirty
            //--------------------------------

            // if(
            //     !tpl.Template.Dirty
            // )
            //     return;

            //--------------------------------
            // Draft Version
            //--------------------------------
            const draftVersion = Object.values(tpl.Versions || {})
                .find(x => {
                    const status = String(x?.VersionInfo?.Status || "").toUpperCase();
                    if (status !== "DRAFT" || !x.Structure) return false;

                    // Dirty can live on VersionInfo, the structure, or both after
                    // a local-session recovery/rehydration. Treat any canonical
                    // dirty marker as sufficient for Save All.
                    return !!(
                        x?.VersionInfo?.Dirty ||
                        x?.Structure?.Dirty ||
                        x?.Structure?.VersionInfo?.Dirty
                    );
                });

            if (!draftVersion)
                return;            

            //--------------------------------
            // Add
            //--------------------------------
            normalizeTemplateStructure(
                draftVersion.Structure
            );
            payload.Templates.push(
            {
                Template:
                    tpl.Template,

                Version:
                {
                    VersionInfo:
                        draftVersion.Structure.VersionInfo,
                    Sections:
                        draftVersion.Structure.Sections
                },

                Deleted:
                {
                    templates:[],
                    versions:[]
                }
            });

        });

    });

    //-----------------------------------
    // Empty
    //-----------------------------------
    const hasDelete =
    (
        (payload.Deleted.templates || []).length > 0
        ||
        (payload.Deleted.versions || []).length > 0
    );

    if(
        payload.Templates.length == 0
        &&
        !hasDelete
        &&
        !hasMetadataDirty
    )
    {
        clearTemplateSessionDraft();
        showToast(
            "Nothing to save."
        );
        return;
    }

    //-----------------------------------
    // Validation
    //-----------------------------------

    const validationOriginalState = {
        template: currentTemplate,
        version: currentVersion,
        versionData: currentVersionData,
        versions: currentVersions
    };
    for (let i = 0; i < payload.Templates.length; i++) {
        const payloadTemplate = payload.Templates[i].Template;
        const targetSection = getSectionCache(payloadTemplate.SectionID);
        const targetNode = targetSection && targetSection.Templates[payloadTemplate.RuntimeTemplateID];
        const targetDraft = targetNode && Object.values(targetNode.Versions || {}).find(x => {
            const status = String(x && x.VersionInfo && x.VersionInfo.Status || "").toUpperCase();
            return status === "DRAFT" && !!x.Structure;
        });
        if (!targetNode || !targetDraft) {
            currentTemplate = validationOriginalState.template;
            currentVersion = validationOriginalState.version;
            currentVersionData = validationOriginalState.versionData;
            currentVersions = validationOriginalState.versions;
            showToast("Could not find the Draft structure for a Template in Save All.");
            return;
        }
        currentTemplate = targetNode.Template;
        currentVersions = Object.values(targetNode.Versions || {});
        currentVersion = targetDraft.VersionInfo;
        currentVersionData = targetDraft.Structure;
        const valid = await validateCurrentTemplate();
        if (!valid.success) {
            // Keep the invalid target selected so the user can fix the exact Template/Version.
            gotoValidationError(valid.firstError);
            showToast(valid.firstError.message);
            return;
        }
    }
    currentTemplate = validationOriginalState.template;
    currentVersion = validationOriginalState.version;
    currentVersionData = validationOriginalState.versionData;
    currentVersions = validationOriginalState.versions;

    //-----------------------------------
    // Save
    //-----------------------------------

    saveAllTemplate._busy = true;
    showLoading("Saving template...");

    // Arm recovery before the first PageMethod call. If the ASP.NET Session has
    // expired, the global session guard will preserve this draft before redirecting
    // the user to login. This is deliberately done after validation/payload build,
    // so the snapshot contains exactly what Save All is about to submit.
    armTemplateSaveSessionRecovery();

    try
    {
        // Metadata-only changes (e.g. Template Type / Inspection Type) do not
        // need an empty SaveAllTemplate call; that path can return an empty response.
        if (payload.Templates.length > 0 || hasDelete)
        {
            const result = await promisifyPageMethod(
                PageMethods.SaveAllTemplate,
                JSON.stringify(payload)
            );

            if (!result || !result.success)
            {
                alert((result && result.message) || "Save All Template returned no success response.");
                return;
            }

            //--------------------------------
            // Patch Identity
            //--------------------------------
            if (result.IdentityMap && result.IdentityMap.length > 0)
                patchSavedIdentity(result);
        }

        templateCache.deleted.templates=[];
        templateCache.deleted.versions=[];

        // Save template metadata after template/version identities have been assigned.
        await saveDirtyTemplateMetadata();
        if (currentTemplate && Number(currentTemplate.IDTemplate) > 0)
            await appendTemplateMetadataRefresh(currentTemplate);

        //--------------------------------
        // Clear Dirty
        //--------------------------------
        clearAllDirty();
        // Refresh the active section so a newly saved template's status badge reflects
        // the persisted server value instead of a stale pre-save IsActive value.
        if (currentTemplate && currentTemplate.SectionID != null) {
            try {
                await refreshSavedTemplateSection(currentTemplate.SectionID);
            } catch (refreshError) {
                console.warn("Template saved, but explorer status refresh failed:", refreshError);
            }
        }
        // Object.entries(
        //     templateCache.sections
        // )
        // .forEach(([sectionID,secCache])=>
        // {
        //     if(
        //         !secCache.Dirty
        //     )
        //         return;

        //     secCache.Dirty=
        //         false;

        //     Object.values(
        //         secCache.Templates
        //     )
        //     .forEach(tpl=>
        //     {
        //         if(
        //             !tpl.Template.Dirty
        //         )
        //             return;

        //         tpl.Template.Dirty=
        //             false;

        //         Object.values(
        //             tpl.Versions
        //         )
        //         .forEach(ver=>
        //         {
        //             ver.VersionInfo
        //             .Dirty=
        //             false;
        //         });

        //     });

        // });

        // evaluateDirtyState();
        // evaluateDirtyIcon();

        disarmTemplateSaveSessionRecovery();
        clearTemplateSessionDraft(true);
        showToast(
            "Save completed."
        );
    }
    catch(ex)
    {
        const detail = (ex && (ex.message || (typeof ex.get_message === "function" && ex.get_message()))) ||
            (ex && ex.get_message) ||
            (typeof ex === "string" ? ex : "");
        console.error("Save All Template failed:", ex);
        // Keep the local draft on any failed save. If this was a session-expiry
        // failure, redirectToInspecLogin() has already armed the continuation marker.
        if (!isInspecSessionExpiredError(ex))
            disarmTemplateSaveSessionRecovery();
        alert(detail || "Save All Template failed. See the browser console for the server error details.");
    }
    finally
    {
        // Keep the overlay visible through metadata persistence and explorer refresh.
        hideLoading();
        saveAllTemplate._busy = false;
    }
}
async function publishVersion()
{
    if (!currentTemplate) {
        showToast('No current template selected');
        return;
    }
    if (!currentVersion) {
        showToast('No current version selected');
        return;
    }
    try
    {
        //--------------------------------
        // Find Draft
        //--------------------------------

        const tpl=
            getTemplateCache(
                currentTemplate.SectionID,
                currentTemplate.RuntimeTemplateID
            );

        if(!tpl)
            return;

        const ver=
            Object.values(
                tpl.Versions
            )
            .find(
                x=>
                    x.VersionInfo.Status==
                    "Draft"
            );

        if(!ver)
        {
            showToast(
                "Draft version not found."
            );
            return;
        }

        //--------------------------------
        // CONFIRM
        //--------------------------------

        const ok=
        await showConfirmation(
        {
            title:
                "Publish Version",

            message:
                "Publish draft version ?",

            yesText:
                "Publish"
        });

        if(!ok)
            return;
        getSectionCache(currentTemplate.SectionID).Templates[currentTemplate.RuntimeTemplateID].Template.Dirty = true;
        //--------------------------------
        // SAVE FIRST
        //--------------------------------

        const save=
        await saveTemplate(currentTemplate.RuntimeTemplateID, true);

        if(!save)
            return;

        showToast(
            "Version published."
        );
    }
    catch(ex)
    {
        console.error(
            ex
        );

        alert(
            ex.message
        );
    }
}

document.addEventListener('keydown', function (e)
{
    if (
        e.key !== 'Enter' ||
        e.target.tagName !== 'INPUT'
    )
        return;

    e.preventDefault();

    const controls = Array.from(
        document.querySelectorAll(
            '.panel-properties input:not([disabled]), ' +
            '.panel-properties textarea:not([disabled]), ' +
            '.panel-properties select:not([disabled])'
        )
    ).filter(x =>
        x.offsetParent !== null      // visible
    );

    const idx = controls.indexOf(e.target);

    if (idx >= 0 && idx < controls.length - 1)
    {
        controls[idx + 1].focus();

        if (typeof controls[idx + 1].select === 'function')
            controls[idx + 1].select();
    }
});
async function loadModel(groupEquipment, forceReload)
{
    if (
        !forceReload &&
        modelCache.length > 0 &&
        modelCache[0].GroupEquipment == groupEquipment
    )
    {
        return modelCache;
    }

    try 
    {
        const result =
            await promisifyPageMethod(
                PageMethods
                .GetModelByGroupEquipment,
                companyId, locationId, groupEquipment,
                currentTemplate ? currentTemplate.SectionID : ""
            );
        modelCache =
            JSON.parse(result || "[]");

    }
    catch(ex)
    {
        modelCache = [];
        console.error(ex);
        alert("Failed load Model Code");
    }

    // return new Promise(function(resolve, reject){
    //     PageMethods.GetModelByGroupEquipment(
    //         companyId,
    //         locationId,
    //         groupEquipment,

    //         function(result){

    //             modelCache = result || [];
    //             modelCache.sort(function(a,b){

    //                 return a.ModelCode.localeCompare(
    //                     b.ModelCode
    //                 );

    //             });
    //             resolve(modelCache);

    //         },

    //         function(err){

    //             console.error(err);

    //             modelCache = [];

    //             reject(err);

    //         }

    //     );

    // });

}
async function bindModelDropdown(selectedValue)
{
    const ddl =
        document.getElementById(
            "propModelCode"
        );

    if(!ddl)
        return;

    ddl.innerHTML="";

    //----------------------------------
    // Version Group Equipment
    //----------------------------------

    const groupEquipment =
        currentVersion
        ?
        currentVersion.GroupEquipment
        :
        "";

    if(!groupEquipment)
    {
        ddl.appendChild(
            new Option(
                "Please select Equipment Group first",
                ""
            )
        );

        ddl.disabled=true;

        return;
    }

    ddl.disabled=isReadonlyMode;

    ddl.appendChild(
        new Option(
            "General (All Model)",
            ""
        )
    );

    await loadModel(
        groupEquipment
    );

    modelCache.forEach(function(item){

        ddl.appendChild(

            new Option(

                item.ModelCode +
                " - " +
                item.Remark,

                item.ModelCode

            )

        );

    });

    ddl.value =
        selectedValue || "";
}
function normalizeTemplateStructure(structure)
{
    const versionRequiredOptions = Array.isArray(structure.VersionInfo?.RemarkRequiredOptions)
        ? structure.VersionInfo.RemarkRequiredOptions.map(String)
        : [];
    (structure.Sections || []).forEach(function(sec){
        (sec.Items || []).forEach(function(item){
            if (item.ItemType === "OPTION") {
                if (item.UseDefaultOption) {
                    // WorkOrder runtime consumes item-level configuration.
                    item.RemarkRequiredOptions = [...versionRequiredOptions];
                } else {
                    const availableOptions = Array.isArray(item.OptionList) ? item.OptionList.map(String) : [];
                    item.RemarkRequiredOptions = (Array.isArray(item.RemarkRequiredOptions) ? item.RemarkRequiredOptions : [])
                        .map(String).filter(option => availableOptions.includes(option));
                }
            } else {
                item.RemarkRequiredOptions = [];
            }
            item.ModelCode =
                (item.ModelCode || "").trim();

            item.MinTolerance =
                item.MinTolerance === ""
                    ? null
                    : item.MinTolerance;

            item.MaxTolerance =
                item.MaxTolerance === ""
                    ? null
                    : item.MaxTolerance;

            if (item.ItemType === "TIME")
                item.Unit = "";

            (item.RepeatFields || []).forEach(function(field) {
                if (String(field.FieldType || "").toUpperCase() === "TIME")
                    field.Unit = "";
            });
        });

    });
}
function normalizeVersionStructure(structure)
{
    (structure.Sections || []).forEach(sec =>
    {
        sec.SubSections = sec.SubSections || [];
        sec.SubSections.forEach((sub, index) =>
        {
            sub.SubSectionName = (sub.SubSectionName || '').trim();
            sub.DisplayOrder = Number(sub.DisplayOrder || index + 1);
            sub.RuntimeSubSectionID = Number(sub.RuntimeSubSectionID || sub.IDSubSection || 0);
            sub.IDSubSection = Number(sub.IDSubSection || 0);
        });
        (sec.Items || []).forEach(item =>
        {
            item.RuntimeSubSectionID = Number(item.RuntimeSubSectionID || item.IDSubSection || 0);
            item.IDSubSection = Number(item.IDSubSection || 0);
            //--------------------------
            // String
            //--------------------------

            item.ModelCode =
                (item.ModelCode || "").trim();

            item.Unit =
                (item.ItemType === "OPTION" || item.ItemType === "TIME") ? "" : (item.Unit || "").trim();
 
            item.ItemName =
                (item.ItemName || "").trim();

            //--------------------------
            // Tolerance
            //--------------------------

            item.MinTolerance =
                item.MinTolerance === ""
                    ? null
                    : Number(item.MinTolerance);

            item.MaxTolerance =
                item.MaxTolerance === ""
                    ? null
                    : Number(item.MaxTolerance);

            //--------------------------
            // Range
            //--------------------------

            if(item.ItemType!="RANGE")
            {
                item.MinValue=null;
                item.MaxValue=null;
            }

            //--------------------------
            // OPTION
            //--------------------------

            if(item.ItemType!="OPTION")
            {
                item.OptionList=[];
                item.UseDefaultOption=false;
            }

            //--------------------------
            // GROUP
            //--------------------------

            if(item.ItemType!="GROUP")
            {
                item.Groups=[];
            }
        });
    });
}

function highlightKeyword(text)
{
    if(
        !explorerKeyword ||
        !text
    )
        return escapeHtml(text);

    const keyword =
        explorerKeyword.replace(
            /[-\/\\^$*+?.()|[\]{}]/g,
            "\\$&"
        );

    return escapeHtml(text)
        .replace(
            new RegExp(
                `(${keyword})`,
                "ig"
            ),
            '<mark>$1</mark>'
        );
}
function refreshExplorerSearch()
{
    const txt =
        document.getElementById("txtExplorerSearch");

    if(!txt)
        return;

    const keyword =
        txt.value
           .trim()
           .toLowerCase();

    Object.keys(templateCache.sections)
    .forEach(sectionId =>
    {
        const sectionCache =
            getSectionCache(sectionId);

        const container =
            document.querySelector(
                `#rootHeader_${sectionId}`
            )
            ?.closest(".accordion-item")
            ?.querySelector(".template-list-container");

        if(!container)
            return;

        const list =
            Object.values(sectionCache.Templates);

        if(keyword==="")
        {
            renderTemplates(
                list,
                container,
                sectionId
            );

            return;
        }

        const filtered =
            list.filter(t =>
            {
                const tpl =
                    t.Template;

                return (
                    (tpl.TemplateNo || "")
                    .toLowerCase()
                    .includes(keyword)

                    ||

                    (tpl.TemplateName || "")
                    .toLowerCase()
                    .includes(keyword)
                );
            });

        renderTemplates(
            filtered,
            container,
            sectionId
        );
        if(keyword && filtered.length>0)
        {
            const collapse =
                container.closest(".accordion-collapse");

            if(collapse)
            {
                bootstrap.Collapse.getOrCreateInstance(
                    collapse,
                    { toggle:false }
                ).show();
            }
        }        
    });
}
function restoreSelection()
{
    if(currentSelectedItem)
    {
        const row =
            document.querySelector(
                `[data-id="${currentSelectedItem.dataset.id}"]`
            );

        if(row)
            row.classList.add("selected");
    }

    if(currentSelectedSection)
    {
        const row =
            document.querySelector(
                `#section-${currentSelectedSection.dataset.id}`
            );

        if(row)
            row.classList.add("selected");
    }
}
function focusItem(runtimeItemID)
{
    const row =
        document.querySelector(
            `[data-id="${runtimeItemID}"]`
        );

    if(!row)
        return;

    row.scrollIntoView({
        behavior:"smooth",
        block:"center"
    });

    row.classList.add("flash-row");

    setTimeout(()=>{
        row.classList.remove("flash-row");
    },1200);
}
function updatePageTitle()
{
    document.title =
        templateCache.Dirty
        ? "* Template Builder"
        : "Template Builder";
}
function refreshDirtyUI()
{
    Object.entries(templateCache.sections)
    .forEach(([sectionID, secCache]) =>
    {
        let node =
            document.getElementById(
                "rootHeader_" + sectionID
            );

        setDirtyIcon(node, secCache.Dirty);

        Object.values(secCache.Templates)
        .forEach(tpl =>
        {
            const runtimeTemplateID =
                tpl.Template.RuntimeTemplateID;

            node =
                document.getElementById(
                    "templateNode_" +
                    sectionID +
                    "_" +
                    runtimeTemplateID
                );

            setDirtyIcon(
                node,
                tpl.Template.Dirty
            );

            Object.values(tpl.Versions)
            .forEach(ver =>
            {
                node =
                    document.getElementById(
                        "versionNode_" +
                        sectionID +
                        "_" +
                        runtimeTemplateID +
                        "_" +
                        ver.VersionInfo.RuntimeVersionID
                    );

                setDirtyIcon(
                    node,
                    ver.VersionInfo.Dirty
                );
            });
        });
    });
}
function clearAllDirty()
{
    Object.values(templateCache.sections)
    .forEach(sec =>
    {
        sec.Dirty = false;

        Object.values(sec.Templates)
        .forEach(tpl =>
        {
            tpl.Template.Dirty = false;
            tpl.Template.TemplateNameDirty = false;

            Object.values(tpl.Versions)
            .forEach(ver =>
            {
                ver.VersionInfo.Dirty = false;
                if (ver.Structure && ver.Structure.VersionInfo)
                    ver.Structure.VersionInfo.Dirty = false;
            });
        });
    });

    templateCache.Dirty = false;

    refreshDirtyUI();
    clearTemplateHistory();
}
function initMobileDefaultTab()
{
    // Desktop tidak memakai mobile tabs
    if (window.innerWidth >= 992)
        return;

    const panels =
    {
        explorer: document.getElementById('panel-explorer'),
        builder: document.getElementById('panel-builder'),
        properties: document.getElementById('panel-properties')
    };

    // =================================
    // RESET ALL PANELS
    // =================================

    Object.values(panels)
        .forEach(panel =>
        {
            if (!panel)
                return;

            panel.classList.remove(
                'active-panel'
            );
        });

    // =================================
    // RESET ALL TABS
    // =================================

    document
        .querySelectorAll('.mobile-nav-tab')
        .forEach(tab =>
        {
            tab.classList.remove(
                'active'
            );
        });

    // =================================
    // DEFAULT = EXPLORER
    // =================================

    if (panels.explorer)
    {
        panels.explorer.classList.add(
            'active-panel'
        );
    }

    // =================================
    // DEFAULT TAB = EXPLORER
    // =================================

    document
        .querySelectorAll('.mobile-nav-tab')
        .forEach(tab =>
        {
            const onclick =
                tab.getAttribute(
                    'onclick'
                ) || '';

            if(
                onclick.indexOf(
                    "switchTab('explorer')"
                ) >= 0
            )
            {
                tab.classList.add(
                    'active'
                );
            }
        });
}