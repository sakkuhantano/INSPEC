<%@ Page Title="Inspection Entry" Language="C#" MasterPageFile="~/MasterPages/Site1.Master" AutoEventWireup="true" CodeBehind="inspection.aspx.cs" Inherits="INSPEC.Secure.inspection" %>
<%@ MasterType VirtualPath="~/MasterPages/Site1.Master" %>
<asp:Content ID="Content1" ContentPlaceHolderID="head" runat="server">
<link rel="Stylesheet" type="text/css" href="../CSSCus/inspection-experience.css" />
<style>
    /* Inspection-only quick scroll controls: fixed to the viewport, not a content ancestor. */
    #inspectionScrollTools {
        position: fixed !important;
        right: max(14px, env(safe-area-inset-right));
        bottom: max(22px, env(safe-area-inset-bottom));
        z-index: 2070 !important;
        display: none !important;
        flex-direction: column;
        align-items: center;
        gap: .45rem;
        pointer-events: none;
    }
    #inspectionScrollTools.is-visible { display: flex !important; }
    #inspectionScrollTools .btn {
        position: static !important;
        display: inline-flex !important;
        align-items: center;
        justify-content: center;
        flex: 0 0 42px;
        width: 42px;
        height: 42px;
        min-width: 42px;
        min-height: 42px;
        padding: 0;
        border-radius: 50%;
        opacity: .9;
        box-shadow: 0 .2rem .6rem rgba(0,0,0,.18);
        pointer-events: auto;
    }
    #inspectionScrollTools .btn.is-edge { opacity: .48; }
    #inspectionScrollTools .btn:hover,
    #inspectionScrollTools .btn:focus { opacity: 1; }
    @media (max-width: 575.98px) {
        #inspectionScrollTools {
            right: max(10px, env(safe-area-inset-right));
            bottom: max(14px, env(safe-area-inset-bottom));
            gap: .35rem;
        }
        #inspectionScrollTools .btn {
            flex-basis: 38px;
            width: 38px;
            height: 38px;
            min-width: 38px;
            min-height: 38px;
        }
    }
    .inspection-motor-workspace{min-height:0;overflow:visible}
    #inspectionMotorPointList{min-width:0;padding:0;background:transparent}
    #inspectionMotorPointList .inspection-motor-card{width:100%}
    #inspectionMotorPointList .inspection-motor-checklist{min-width:0}
    .inspection-motor-list-intro{padding:.2rem .1rem}
    .inspection-motor-card{background:var(--bs-body-bg);border-color:var(--bs-border-color)!important;box-shadow:0 2px 10px rgba(0,0,0,.05)}
    .inspection-motor-card .inspection-motor-checklist{border-top:1px solid var(--bs-border-color);padding-top:.75rem}
    .inspection-motor-card .inspection-section-nav{position:sticky;top:0;z-index:2}
    .inspection-motor-card .inspection-checklist-section{margin-bottom:.7rem!important}
    .inspection-motor-card .inspection-item{padding:.65rem!important;margin-bottom:.5rem!important}
    .inspection-motor-card .inspection-option-choice{min-height:38px;padding:.4rem .7rem;font-size:.78rem}
    .inspection-motor-card .inspection-item-label{font-size:.78rem}
    @media(max-width:575.98px){
        .inspection-motor-card{padding:.75rem!important}
        .inspection-motor-card .inspection-section-nav-tabs{overflow-x:auto}
        .inspection-motor-card .inspection-section-nav-tabs .d-inline-flex{min-width:max-content}
    }
    /* Compact, lazy-rendered Motor list: hundreds of records stay as one-line rows. */
    #inspectionMotorPointList .inspection-motor-compact-list{
        display:flex;flex-direction:column;gap:.32rem;min-width:0
    }
    #inspectionMotorPointList .inspection-motor-entry{
        min-width:0;border:1px solid var(--bs-border-color);border-radius:.55rem;
        background:var(--bs-body-bg);overflow:hidden
    }
    #inspectionMotorPointList .inspection-motor-entry-header{
        display:flex;align-items:center;gap:.35rem;min-width:0;padding:.2rem .55rem .2rem .3rem
    }
    #inspectionMotorPointList .inspection-motor-entry-toggle{
        display:grid;grid-template-columns:auto minmax(0,1fr) auto auto;align-items:center;
        gap:.55rem;flex:1 1 auto;min-width:0;padding:.34rem .4rem;border:0;
        background:transparent;color:var(--bs-body-color);text-align:left
    }
    #inspectionMotorPointList .inspection-motor-entry-index{
        color:var(--bs-secondary-color);font-size:.67rem;font-weight:800;
        letter-spacing:.025em;white-space:nowrap
    }
    #inspectionMotorPointList .inspection-motor-entry-plate{
        min-width:0;overflow:hidden;font-size:.8rem;font-weight:650;
        text-overflow:ellipsis;white-space:nowrap
    }
    #inspectionMotorPointList .inspection-motor-entry-toggle .badge{
        font-size:.59rem;font-weight:650;white-space:nowrap
    }
    #inspectionMotorPointList .inspection-motor-entry-chevron{
        color:var(--bs-secondary-color);font-size:.72rem
    }
    #inspectionMotorPointList .inspection-motor-delete{
        display:inline-flex;align-items:center;justify-content:center;
        flex:0 0 auto;min-width:31px;width:auto;height:31px;padding:0 .45rem;
        margin-right:.05rem;white-space:nowrap
    }
    #inspectionMotorPointList .inspection-motor-detail{
        min-width:0;padding:.55rem .65rem .7rem;
        border-top:1px solid var(--bs-border-color);
        background:var(--bs-tertiary-bg)
    }
    #inspectionMotorPointList .inspection-motor-detail .inspection-section-nav{
        position:sticky;top:0;z-index:2
    }
    #inspectionMotorPointList .inspection-motor-detail .inspection-checklist-section{
        margin-bottom:.45rem!important;padding:.45rem!important
    }
    #inspectionMotorPointList .inspection-motor-detail .inspection-item{
        padding:.45rem!important;margin-bottom:.35rem!important
    }
    #inspectionMotorPointList .inspection-motor-detail .inspection-option-choice{
        min-height:32px;padding:.28rem .55rem;font-size:.72rem
    }
    #inspectionMotorPointList .inspection-motor-detail .inspection-item-label{
        font-size:.75rem
    }
    #inspectionMotorPointList #inspectionMotorSummaryPanel .inspection-item-label{
        font-size:.75rem;margin-bottom:.4rem
    }
    #inspectionMotorPointList #inspectionMotorSummaryPanel textarea{
        font-size:.75rem;line-height:1.4
    }
    #inspectionMotorPointList #inspectionMotorSummaryPanel .small{
        font-size:.68rem
    }
    #inspectionMotorPointList .inspection-motor-search{width:min(100%,420px);flex:1 1 240px}
    #inspectionMotorPointList .inspection-motor-toolbar{min-width:0}
    #inspectionMotorPointList .inspection-motor-photo .inspection-photo-item img{
        width:68px;height:68px;object-fit:cover
    }
    @media(max-width:575.98px){
        #inspectionMotorPointList .inspection-motor-entry-toggle{
            grid-template-columns:auto minmax(0,1fr) auto;gap:.35rem;padding:.3rem .25rem
        }
        #inspectionMotorPointList .inspection-motor-entry-toggle .badge{grid-column:2;justify-self:start}
        #inspectionMotorPointList .inspection-motor-entry-chevron{grid-column:3;grid-row:1}
        #inspectionMotorPointList .inspection-motor-detail{padding:.45rem}
        #inspectionMotorPointList .inspection-motor-detail .inspection-section-nav-tabs{overflow-x:auto}
        #inspectionMotorPointList .inspection-motor-detail .inspection-section-nav-tabs .d-inline-flex{min-width:max-content}
    }
    .inspection-map-choice-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,220px),1fr));gap:.55rem}
    .inspection-map-choice-card{display:flex;flex-direction:column;align-items:flex-start;gap:.25rem;width:100%;min-width:0;padding:.7rem .8rem;border:1px solid var(--bs-border-color);border-radius:.65rem;background:var(--bs-body-bg);color:var(--bs-body-color);text-align:left}
    .inspection-map-choice-card.active{border-color:var(--bs-primary);box-shadow:0 0 0 .15rem rgba(var(--bs-primary-rgb),.12);background:var(--bs-primary-bg-subtle)}
    .inspection-map-choice-title{font-weight:750;font-size:.88rem}
    .inspection-map-choice-code{font-size:.68rem;font-weight:800;color:var(--bs-primary);letter-spacing:.04em}
    .inspection-map-choice-description{font-size:.74rem;color:var(--bs-secondary-color)}
    .inspection-map-choice-meta{display:flex;align-items:center;justify-content:space-between;gap:.4rem;width:100%;margin-top:.25rem;font-size:.66rem;color:var(--bs-secondary-color)}
    .inspection-map-picker{border-bottom:1px solid var(--bs-border-color)}
    .inspection-card { border: 1px solid var(--bs-border-color); border-radius: .75rem; background: var(--bs-body-bg); }
.inspection-map-workspace{position:relative;min-height:calc(100dvh - 150px);border:1px solid var(--bs-border-color);border-radius:.9rem;background:var(--bs-body-bg);overflow:hidden}.inspection-map-toolbar{display:flex;align-items:center;justify-content:space-between;gap:.75rem;padding:.75rem .9rem;border-bottom:1px solid var(--bs-border-color);background:var(--bs-tertiary-bg)}.inspection-map-title-wrap{min-width:0}.inspection-map-eyebrow{font-size:.65rem;font-weight:800;letter-spacing:.09em;color:var(--bs-primary)}.inspection-map-title{font-weight:800;font-size:1rem;line-height:1.2;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.inspection-map-subtitle{color:var(--bs-secondary-color);font-size:.72rem;margin-top:.15rem}.inspection-map-actions{display:flex;align-items:center;gap:.35rem;flex:0 0 auto}.inspection-map-summary{display:grid;grid-template-columns:repeat(5,minmax(0,1fr));border-bottom:1px solid var(--bs-border-color);background:var(--bs-tertiary-bg)}.inspection-map-stat{min-width:0;padding:.45rem .2rem;text-align:center;border-right:1px solid var(--bs-border-color);font-size:.58rem;color:var(--bs-secondary-color);text-transform:uppercase;letter-spacing:0}.inspection-map-stat:last-child{border-right:0}.inspection-map-stat-value{display:block;font-size:1.05rem;font-weight:900;color:var(--bs-body-color);line-height:1.15;margin-bottom:2px}.inspection-map-stat-label{display:block;line-height:1.15;min-height:1.35em}
.inspection-map-point.pending .inspection-map-point-dot{background:#64748b;color:#fff}
.inspection-map-point.done .inspection-map-point-dot{background:#198754;color:#fff}
    .inspection-map-point.abnormal .inspection-map-point-dot{background:#dc3545;color:#fff}
    .inspection-map-dot.abnormal{background:#dc3545}

.inspection-map-point.incomplete .inspection-map-point-dot{background:#ffc107;color:#212529}
.inspection-map-point-dot{font-size:.62rem;font-weight:900}
.inspection-map-svg-overlay{position:absolute;inset:0;width:100%;height:100%;overflow:visible;pointer-events:none;z-index:2}
.inspection-map-svg-circle{pointer-events:visiblePainted;cursor:pointer;fill:#6c757d;stroke:#fff;stroke-width:.8;vector-effect:non-scaling-stroke}
.inspection-map-svg-circle.done{fill:#198754}
.inspection-map-svg-circle.abnormal{fill:#dc3545}
.inspection-map-svg-circle.incomplete{fill:#ffc107}
.inspection-map-point .inspection-map-point-dot{display:none}
.inspection-point-list-row .inspection-map-point-dot{font-size:.75rem}
@media(max-width:575.98px){.inspection-map-stat{padding:.4rem .1rem;font-size:.52rem}.inspection-map-stat-value{font-size:1rem}.inspection-map-stat-label{font-size:.52rem}}.inspection-map-canvas{position:relative;min-height:520px;overflow:hidden;background:linear-gradient(135deg,#eef3f2,#f8faf9)}[data-bs-theme=dark] .inspection-map-canvas{background:linear-gradient(135deg,#151a1b,#202528)}.inspection-map-floorplan{position:absolute;inset:18px;border:2px solid rgba(4,93,93,.35);border-radius:18px;background:rgba(255,255,255,.72);box-shadow:inset 0 0 0 10px rgba(4,93,93,.035)}[data-bs-theme=dark] .inspection-map-floorplan{background:rgba(25,30,31,.82);border-color:rgba(32,201,151,.28)}.inspection-map-room{position:absolute;border:2px solid rgba(4,93,93,.25);border-radius:10px;display:flex;align-items:flex-start;justify-content:flex-start;padding:9px;font-size:.58rem;font-weight:800;color:rgba(4,93,93,.55);letter-spacing:.06em}[data-bs-theme=dark] .inspection-map-room{border-color:rgba(32,201,151,.22);color:rgba(32,201,151,.55)}.room-a{left:4%;top:5%;width:37%;height:30%}.room-b{left:47%;top:5%;width:48%;height:42%}.room-c{left:4%;top:42%;width:37%;height:51%}.room-d{left:47%;top:54%;width:48%;height:39%}.inspection-map-corridor{position:absolute;background:rgba(4,93,93,.08);border-radius:8px}.corridor-a{left:41%;top:8%;width:6%;height:84%}.corridor-b{left:8%;top:35%;width:84%;height:8%}.corridor-c{left:41%;top:47%;width:6%;height:8%}.inspection-map-points{position:absolute;inset:0}.inspection-map-point{position:absolute;transform:translate(-50%,-50%);width:34px;height:34px;border:0;padding:0;background:transparent;z-index:3;cursor:pointer}.inspection-map-point-dot{display:flex;width:28px;height:28px;margin:auto;border-radius:50%;align-items:center;justify-content:center;border:3px solid #fff;box-shadow:0 3px 10px rgba(0,0,0,.25);font-size:.58rem;font-weight:800;color:#fff}.inspection-map-point.pending .inspection-map-point-dot{background:#6c757d}.inspection-map-point.done .inspection-map-point-dot{background:#198754}.inspection-map-point.selected .inspection-map-point-dot{outline:4px solid rgba(13,110,253,.25);transform:scale(1.12)}
.inspection-map-navigator-focus-ring{position:absolute;z-index:8;width:68px;height:68px;border:0;border-radius:50%;background:repeating-conic-gradient(#ffc107 0deg 22deg,transparent 22deg 45deg);-webkit-mask:radial-gradient(farthest-side,transparent calc(100% - 6px),#000 calc(100% - 5px));mask:radial-gradient(farthest-side,transparent calc(100% - 6px),#000 calc(100% - 5px));transform:translate(-50%,-50%);pointer-events:none;box-sizing:border-box;animation:inspectionMapNavigatorFocusPulse 1s ease-in-out infinite;filter:drop-shadow(0 0 4px rgba(255,193,7,.8))}
@keyframes inspectionMapNavigatorFocusPulse{0%,100%{opacity:.45;transform:translate(-50%,-50%) scale(.82)}50%{opacity:1;transform:translate(-50%,-50%) scale(1.18)}}
#inspectionMapStickyStack>.inspection-map-toolbar:not(.d-none){display:flex!important}
#inspectionMapStickyStack>.inspection-map-summary:not(.d-none){display:grid!important}
.inspection-map-quick-focus-ring{position:absolute;z-index:9;width:38px;height:38px;border:2px dashed #f59e0b;border-radius:50%;transform:translate(-50%,-50%) scale(var(--inspection-map-ring-scale,1));pointer-events:none;box-sizing:border-box;opacity:.95;filter:drop-shadow(0 0 5px rgba(245,158,11,.72))}
.inspection-map-quick-focus-ring::after{content:"";position:absolute;inset:-4px;border:2px dashed rgba(245,158,11,.55);border-radius:50%;animation:inspectionMapQuickFocusPulse 1.15s ease-in-out infinite}
@keyframes inspectionMapQuickFocusPulse{0%,100%{opacity:.25;box-shadow:0 0 0 0 rgba(245,158,11,.35)}50%{opacity:1;box-shadow:0 0 0 8px rgba(245,158,11,0)}}
.inspection-map-point-sheet{max-height:min(70dvh,620px);overflow:auto}
.inspection-map-point-sheet.checklist-mode{display:flex;flex-direction:column;gap:.25rem}
.inspection-map-point-checklist-scroll{max-height:calc(76dvh - 112px);overflow-y:auto;overscroll-behavior:contain;min-height:0}
.inspection-map-point-sheet.checklist-mode #inspectionFormPanel{display:block!important;max-width:none;margin:0!important;padding:.35rem!important;border:0!important;box-shadow:none!important;background:transparent!important}
.inspection-map-point-sheet.checklist-mode #inspectionFormPanel>.inspection-photo-panel,
.inspection-map-point-sheet.checklist-mode #inspectionFormPanel>#inspectionChecklistGateMessage,
.inspection-map-point-sheet.checklist-mode #inspectionFormPanel>#inspectionChecklistHost,
.inspection-map-point-sheet.checklist-mode #inspectionFormPanel>#inspectionPointConditionPanel,
.inspection-map-point-sheet.checklist-mode #inspectionFormPanel>#inspectionAfterPhotoPanel,
.inspection-map-point-sheet.checklist-mode #inspectionFormPanel>.d-flex.flex-wrap.gap-2.mt-3{margin-top:.5rem!important}
.inspection-map-point-sheet.checklist-mode .inspection-map-point-status{margin-top:.2rem!important}
.inspection-map-point-sheet.checklist-mode .inspection-map-point-name{font-size:.9rem}
.inspection-map-point-sheet.checklist-mode .inspection-section-nav{position:sticky;top:0;z-index:3}
.inspection-map-point-sheet.checklist-mode .inspection-item{padding:.65rem!important;margin-bottom:.55rem!important}
.inspection-map-point-sheet.checklist-mode .inspection-item .inspection-option-choice{min-height:38px;padding:.4rem .7rem;font-size:.78rem}
@media(max-width:767.98px){.inspection-map-point-sheet.checklist-mode{max-height:84dvh;padding:.7rem .7rem calc(.7rem + env(safe-area-inset-bottom))}
.inspection-map-point-checklist-scroll{max-height:calc(84dvh - 116px)}
.inspection-map-point-sheet.checklist-mode #inspectionFormPanel{padding:.15rem!important}
.inspection-map-point-sheet.checklist-mode .inspection-map-sheet-handle{margin-bottom:.35rem}}
.inspection-map-point-sheet-backdrop{position:fixed;inset:0;z-index:1080;background:rgba(15,23,42,.46);backdrop-filter:blur(1px)}
.inspection-map-point-sheet-backdrop.d-none{display:none!important}
@media(max-width:767.98px){
    .inspection-map-point-sheet{left:0;right:0;bottom:0;transform:none;width:100%;max-width:none;padding:1rem 1rem calc(1rem + env(safe-area-inset-bottom));border-radius:1.15rem 1.15rem 0 0;border-left:0;border-right:0;border-bottom:0;max-height:76dvh}
    .inspection-map-point-sheet .inspection-map-sheet-handle{margin-bottom:.65rem}
    .inspection-map-point-sheet .inspection-map-point-name{font-size:1.05rem}
    .inspection-map-point-sheet .inspection-map-point-status{margin-top:.55rem!important}
    .inspection-map-quick-options{display:flex;flex-wrap:wrap;gap:.55rem}
    .inspection-map-quick-option{flex:1 1 30%;min-width:92px;min-height:54px;border:1px solid var(--bs-border-color);border-radius:.7rem;background:var(--bs-body-bg);font-weight:800;font-size:.9rem}
    .inspection-map-quick-option.active{background:var(--bs-primary);border-color:var(--bs-primary);color:#fff;box-shadow:0 0 0 .15rem rgba(var(--bs-primary-rgb),.13)}
    .inspection-map-quick-option:disabled{opacity:.55}
    .inspection-map-quick-note{font-size:.72rem}
    .inspection-map-point-sheet .inspection-map-quick-actions{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1.35fr);gap:.55rem}
    .inspection-map-point-sheet .inspection-map-quick-actions .btn{min-height:46px;font-size:.86rem}
}.inspection-map-point-label{position:absolute;left:50%;top:30px;transform:translateX(-50%);white-space:nowrap;font-size:.58rem;font-weight:800;color:var(--bs-body-color);background:rgba(255,255,255,.9);border-radius:4px;padding:2px 4px;box-shadow:0 1px 4px rgba(0,0,0,.12)}[data-bs-theme=dark] .inspection-map-point-label{background:rgba(20,24,26,.9)}.inspection-map-north{position:absolute;right:14px;top:12px;width:38px;height:38px;border-radius:50%;background:var(--bs-body-bg);border:1px solid var(--bs-border-color);display:flex;flex-direction:column;align-items:center;justify-content:center;font-size:.6rem;color:var(--bs-danger);box-shadow:0 2px 8px rgba(0,0,0,.12)}.inspection-map-north i{font-size:1rem}.inspection-map-legend{position:absolute;left:14px;bottom:14px;display:flex;gap:.55rem;flex-wrap:wrap;padding:.45rem .6rem;border:1px solid var(--bs-border-color);border-radius:.55rem;background:rgba(255,255,255,.92);font-size:.62rem;box-shadow:0 2px 8px rgba(0,0,0,.08)}[data-bs-theme=dark] .inspection-map-legend{background:rgba(20,24,26,.94)}.inspection-map-dot{width:9px;height:9px;border-radius:50%;display:inline-block;margin-right:2px}.inspection-map-dot.pending{background:#6c757d}.inspection-map-dot.done{background:#198754}.inspection-map-hint{position:absolute;right:14px;bottom:14px;padding:.45rem .6rem;border-radius:.55rem;background:rgba(4,93,93,.94);color:#fff;font-size:.62rem;box-shadow:0 3px 12px rgba(0,0,0,.16)}.inspection-map-point-sheet{position:absolute;z-index:10;left:50%;bottom:16px;transform:translateX(-50%);width:min(460px,calc(100% - 32px));padding:1rem;border:1px solid var(--bs-border-color);border-radius:1rem;background:var(--bs-body-bg);box-shadow:0 18px 45px rgba(0,0,0,.22)}.inspection-map-sheet-handle{width:42px;height:4px;border-radius:99px;background:var(--bs-secondary-bg);margin:0 auto .7rem}.inspection-map-point-code{font-size:.68rem;color:var(--bs-primary);font-weight:900;letter-spacing:.08em}.inspection-map-point-name{font-weight:800;font-size:1rem}.inspection-map-point-status{display:inline-flex;padding:.35rem .55rem;border-radius:99px;background:var(--bs-tertiary-bg);font-size:.7rem;font-weight:700}.inspection-point-list{padding:.75rem;background:var(--bs-tertiary-bg);min-height:520px}.inspection-point-list-row{display:flex;align-items:center;gap:.7rem;padding:.75rem;margin-bottom:.55rem;border:1px solid var(--bs-border-color);border-radius:.7rem;background:var(--bs-body-bg);cursor:pointer}.inspection-point-list-row:last-child{margin-bottom:0}.inspection-point-list-row .inspection-map-point-dot{flex:0 0 28px}.inspection-point-list-row .point-main{min-width:0;flex:1}.inspection-point-list-row .point-code{font-size:.68rem;color:var(--bs-primary);font-weight:800}.inspection-point-list-row .point-name{font-weight:700;font-size:.85rem}@media(max-width:575.98px){.inspection-map-workspace{min-height:calc(100dvh - 118px);border-radius:.7rem}.inspection-map-toolbar{padding:.65rem;align-items:flex-start}.inspection-map-toolbar .inspection-map-actions{flex-wrap:wrap;justify-content:flex-end}.inspection-map-canvas{min-height:calc(100dvh - 300px)}.inspection-map-floorplan{inset:10px}.inspection-map-hint{display:none}.inspection-map-legend{left:10px;bottom:10px}.inspection-map-point-sheet{bottom:10px;width:calc(100% - 20px)}}

    /* Mobile map UX: keep controls compact so the actual inspection area gets the space. */
    @media (max-width: 575.98px) {
        .inspection-map-toolbar {
            padding: .4rem .5rem;
            gap: .35rem;
        }
        .inspection-map-toolbar .inspection-map-title-wrap {
            flex: 1 1 auto;
            min-width: 0;
        }
        .inspection-map-toolbar .inspection-map-eyebrow {
            font-size: .52rem;
        }
        .inspection-map-toolbar .inspection-map-title {
            font-size: .78rem;
        }
        .inspection-map-toolbar .inspection-map-subtitle {
            font-size: .58rem;
            margin-top: 0;
        }
        .inspection-map-actions {
            flex: 0 0 auto;
            width: auto;
            display: flex !important;
            flex-wrap: nowrap !important;
            gap: .2rem !important;
        }
        .inspection-map-actions > .btn,
        .inspection-map-actions > .btn-group > .btn {
            min-height: 28px !important;
            height: 28px;
            width: auto !important;
            min-width: 28px !important;
            padding: .15rem .35rem !important;
            font-size: .62rem;
            line-height: 1;
            white-space: nowrap;
        }
        .inspection-map-actions .bi {
            font-size: .72rem;
            margin-right: 0 !important;
        }
        .inspection-map-actions #btnInspectionNextPending {
            font-size: 0;
        }
        .inspection-map-actions #btnInspectionNextPending .bi {
            font-size: .78rem;
        }
        .inspection-map-actions #btnDeleteInspectionBatchDraft {
            font-size: 0;
        }
        .inspection-map-actions #btnDeleteInspectionBatchDraft .bi {
            font-size: .78rem;
            margin-right: 0 !important;
        }

        .inspection-map-summary {
            grid-template-columns: repeat(5, minmax(0, 1fr));
        }
        .inspection-map-stat {
            padding: .22rem .05rem;
            font-size: .42rem;
            line-height: 1;
        }
        .inspection-map-stat-value {
            font-size: .72rem;
            line-height: 1;
            margin-bottom: 1px;
        }
        .inspection-map-stat-label {
            font-size: .42rem;
            line-height: 1.05;
            min-height: 0;
        }

        .inspection-map-picker {
            padding: .45rem !important;
        }
        .inspection-map-picker-heading {
            margin-bottom: .35rem !important;
        }
        .inspection-map-picker-heading .inspection-map-eyebrow {
            font-size: .52rem;
        }
        .inspection-map-picker-heading .small {
            font-size: .58rem !important;
        }

        .inspection-map-zoom-tools {
            top: 5px;
            right: 5px;
            gap: 2px;
            padding: 2px;
            border-radius: .4rem;
            opacity: .9;
        }
        .inspection-map-zoom-tools .btn {
            width: 25px;
            min-width: 25px;
            height: 25px;
            padding: 0 !important;
            display: inline-flex;
            align-items: center;
            justify-content: center;
            font-size: .68rem;
        }
        .inspection-map-zoom-label {
            min-width: 32px;
            font-size: .58rem;
        }
    }

    @media (max-width: 380px) {
        .inspection-map-toolbar .inspection-map-title-wrap {
            max-width: 42%;
        }
        .inspection-map-actions > .btn,
        .inspection-map-actions > .btn-group > .btn {
            min-width: 26px !important;
            width: 26px !important;
            height: 26px;
        }
        .inspection-map-summary .inspection-map-stat-label {
            font-size: .38rem;
        }
    }

    /* Real PDF floor plan and compact map markers. */
    .inspection-map-canvas{min-height:320px;padding:12px;background:var(--bs-tertiary-bg);overflow:hidden;touch-action:none;position:relative}
    .inspection-map-pdf-stage{position:relative;width:max-content;max-width:100%;min-width:min(100%,320px);margin:0 auto;background:#fff;box-shadow:0 2px 12px rgba(0,0,0,.16);line-height:0;will-change:transform}
    .inspection-map-pdf-stage canvas{display:block;max-width:100%;height:auto}
    .inspection-map-points{position:absolute;inset:0;pointer-events:none}
    .inspection-map-point{pointer-events:auto;width:22px;height:22px;z-index:3;transform:translate(-50%,-50%) scale(var(--inspection-map-marker-scale,1));transform-origin:center center}
    .inspection-map-point-dot{width:17px;height:17px;border:2px solid #fff;font-size:.48rem;box-shadow:0 1px 4px rgba(0,0,0,.35)}
    .inspection-map-point-label{top:19px;font-size:.48rem;padding:1px 3px;line-height:1.2}
    .inspection-map-point.inactive{opacity:.35}
    .inspection-map-point.incomplete .inspection-map-point-dot{background:#ffc107;color:#212529}
    .inspection-map-dot.incomplete{background:#ffc107}
    .inspection-map-point-dot.pending{background:#6c757d}
    .inspection-map-point-dot.done{background:#198754}
    .inspection-map-point.abnormal .inspection-map-point-dot{background:#dc3545}
    .inspection-map-point-dot.abnormal{background:#dc3545}
    .inspection-map-dot.abnormal{background:#dc3545}
    
    .inspection-map-point-dot.incomplete{background:#ffc107;color:#212529}
    .inspection-map-legend{z-index:5;left:8px;bottom:8px;gap:.45rem;max-width:calc(100% - 16px)}
    .inspection-map-zoom-tools{position:absolute;z-index:6;top:8px;right:8px;display:flex;align-items:center;gap:3px;padding:4px;border:1px solid var(--bs-border-color);border-radius:.5rem;background:rgba(255,255,255,.94);box-shadow:0 2px 8px rgba(0,0,0,.12)}
    .inspection-map-zoom-tools .btn{min-width:30px;padding:.2rem .4rem}
    .inspection-map-zoom-label{min-width:42px;text-align:center;font-size:.68rem;font-weight:700;color:#334155}
    .inspection-map-canvas.inspection-map-zoomed{cursor:grab}
    .inspection-map-canvas.inspection-map-zoomed:active{cursor:grabbing}
    .inspection-map-pdf-message{position:absolute;inset:0;display:flex;align-items:center;justify-content:center;padding:1rem;color:#6c757d;font-size:.85rem;text-align:center;line-height:1.4}
    .inspection-map-pdf-message.d-none{display:none}
    .inspection-point-list{min-height:320px;max-height:65vh;overflow:auto}
    .inspection-point-navigator-list{max-height:min(62vh,560px);overflow-y:auto;overscroll-behavior:contain}
    .inspection-point-navigator-pager{position:sticky;bottom:0;background:var(--bs-body-bg);padding-bottom:.25rem;z-index:2}
    .inspection-point-list-row.selected{border-color:var(--bs-primary);box-shadow:0 0 0 .15rem rgba(var(--bs-primary-rgb),.14)}
    .inspection-map-svg-path.selected{fill:rgba(13,110,253,.24)!important;stroke:#ffb000!important;stroke-width:4!important;filter:drop-shadow(0 0 3px rgba(13,110,253,.85));paint-order:stroke fill}
    .inspection-map-svg-circle.selected{fill:rgba(13,110,253,.48)!important;stroke:#0d6efd!important;stroke-width:1.8!important;filter:drop-shadow(0 0 3px rgba(13,110,253,.7))}
    .inspection-map-svg-rect{pointer-events:all;cursor:pointer;stroke-width:.65;vector-effect:non-scaling-stroke;transition:fill .15s ease,stroke .15s ease}
    .inspection-map-svg-rect.pending{fill:rgba(108,117,125,.24);stroke:#6c757d}
    .inspection-map-svg-rect.incomplete{fill:rgba(255,193,7,.28);stroke:#b58100}
    .inspection-map-svg-rect.done{fill:rgba(25,135,84,.28);stroke:#198754}
    .inspection-map-svg-rect.abnormal{fill:rgba(220,53,69,.28);stroke:#dc3545}
    .inspection-map-svg-rect.selected,.inspection-map-svg-rect.navigator-target{fill:rgba(13,110,253,.42)!important;stroke:#0d6efd!important;stroke-width:2.2!important;filter:drop-shadow(0 0 3px rgba(13,110,253,.7))}
    @media(max-width:575.98px){#btnInspectionPointNavigator .inspection-point-navigator-button-label{display:none}}

    .inspection-point-navigator-row{display:flex;flex-direction:column;gap:.35rem;padding:.5rem .6rem;border:1px solid var(--bs-border-color);border-radius:.6rem;background:var(--bs-body-bg)}
    .inspection-point-navigator-row+.inspection-point-navigator-row{margin-top:.35rem}
    .inspection-point-navigator-heading{display:flex;align-items:center;justify-content:space-between;gap:.5rem;min-width:0}
    .inspection-point-navigator-main{min-width:0;flex:1 1 auto}
    .inspection-point-navigator-code{font-size:.66rem;font-weight:800;color:var(--bs-primary);letter-spacing:.03em}
    .inspection-point-navigator-name{font-size:.78rem;font-weight:700;overflow-wrap:anywhere;line-height:1.2}
    .inspection-point-navigator-map{font-size:.62rem;color:var(--bs-secondary-color)}
    .inspection-point-navigator-heading>.badge{font-size:.6rem;white-space:nowrap;flex:0 0 auto}
    .inspection-point-navigator-controls{display:flex;flex-wrap:wrap;gap:.35rem .6rem;align-items:flex-start;padding:.25rem .35rem;border-radius:.4rem;background:var(--bs-tertiary-bg)}
    .inspection-point-navigator-option-group{min-width:0;flex:1 1 180px}
    .inspection-point-navigator-options{display:flex;flex-wrap:wrap;gap:.25rem}
    .inspection-point-navigator-options .btn{font-size:.65rem;padding:.16rem .4rem;line-height:1.25}
    .inspection-point-navigator-remark{display:flex;align-items:center;gap:.35rem;margin-top:.25rem;font-size:.62rem;color:var(--bs-secondary-color)}
    .inspection-point-navigator-remark span{flex:0 0 auto}
    .inspection-point-navigator-remark input{min-width:0;max-width:220px;height:27px;font-size:.68rem;padding:.2rem .4rem}
    .inspection-point-navigator-unavailable{padding:.2rem .35rem}
    .inspection-point-navigator-actions{display:flex;flex-direction:row;justify-content:flex-end;gap:.35rem}
    .inspection-point-navigator-actions .btn{font-size:.66rem;padding:.2rem .45rem;line-height:1.2}
    @media(max-width:575.98px){.inspection-point-navigator-list{max-height:60vh}.inspection-point-navigator-row{padding:.42rem .48rem}.inspection-point-navigator-name{font-size:.73rem}.inspection-point-navigator-actions{justify-content:stretch}.inspection-point-navigator-actions .btn{flex:1 1 0;min-height:29px}.inspection-point-navigator-remark input{flex:1 1 auto;max-width:none}}

    .inspection-point-list-tools{position:sticky;top:0;z-index:5;background:var(--bs-tertiary-bg);padding-bottom:.5rem}
    .inspection-point-list-row{padding:.55rem .65rem;margin-bottom:.35rem}
    .inspection-point-list-row .point-name{font-size:.8rem}
    .inspection-map-point-sheet{position:fixed;z-index:1085;bottom:1rem}
    @media(max-width:575.98px){.inspection-map-canvas{min-height:260px;padding:6px}.inspection-map-point-sheet{bottom:.5rem}}

    /* Lightning approval schedule tabs only. Do not override shared map/layout
       selectors here: Batch and Standard inspection use the same stylesheet. */
    @media (max-width: 575.98px) {
        .inspection-lightning-schedule-tabs {
            display: flex;
            flex-wrap: nowrap;
            gap: .35rem;
            overflow-x: auto;
            overflow-y: hidden;
            padding: .25rem .1rem .45rem;
            scrollbar-width: thin;
        }
        .inspection-lightning-schedule-tabs .nav-link {
            display: inline-flex;
            align-items: center;
            gap: .4rem;
            flex: 0 0 auto;
            white-space: nowrap;
            border: 1px solid var(--bs-border-color);
            border-radius: .5rem;
            padding: .3rem .55rem;
            font-size: .72rem;
        }
        .inspection-lightning-schedule-tabs .nav-link.active {
            font-weight: 700;
            background: var(--bs-primary-bg-subtle);
            border-color: var(--bs-primary-border-subtle);
        }
    }

    .inspection-approval-toolbar { width: 100%; }
    /* Keep the SPV filter controls above adjacent panels and prevent the Profitcenter
       control from being clipped by the approval card/toolbar stacking context. */
    #inspectionApprovalPanel { position: relative; overflow: visible !important; }
    #inspectionApprovalListView,
    #inspectionApprovalListView .inspection-approval-toolbar,
    #inspectionApprovalListView .inspection-approval-toolbar > .d-flex:first-child {
        position: relative;
        overflow: visible !important;
    }
    #inspectionApprovalListView .inspection-approval-toolbar { z-index: 1080; }
    #inspectionApprovalListView .inspection-approval-toolbar > .d-flex:first-child { z-index: 1081; }
    #inspectionPreviewProfitCenterControl {
        position: relative;
        z-index: 1082;
        flex: 0 0 170px;
        min-width: 170px;
    }
    #selInspectionPreviewProfitCenter { width: 100%; min-width: 0; }

    /* Keep the focused native select above neighboring filter columns. */
    #inspectionApprovalListView .inspection-approval-toolbar .inspection-filter-control,
    #inspectionApprovalListView .inspection-approval-toolbar .inspection-date-control {
        position: relative;
        min-width: 0;
    }
    #inspectionApprovalListView .inspection-approval-toolbar .inspection-filter-control:focus-within,
    #inspectionApprovalListView .inspection-approval-toolbar .inspection-date-control:focus-within {
        z-index: 1090;
    }
    #inspectionApprovalListView .inspection-approval-toolbar select.form-select {
        display: block;
        width: 100%;
        min-width: 0;
        box-sizing: border-box;
        border: 1px solid var(--bs-border-color) !important;
        border-radius: var(--bs-border-radius-sm) !important;
        background-clip: padding-box;
        box-shadow: none !important;
    }
    #inspectionApprovalListView .inspection-approval-toolbar select.form-select:focus {
        border-color: var(--bs-primary) !important;
        outline: 0;
        box-shadow: 0 0 0 .15rem rgba(var(--bs-primary-rgb), .15) !important;
    }

    /* Keep the SPV filter area to two compact rows on desktop. */
    @media (min-width: 768px) {
        #inspectionApprovalListView .inspection-approval-toolbar > .d-flex:first-child {
            display: grid !important;
            grid-template-columns: repeat(6, minmax(0, 1fr));
            align-items: end;
            gap: .5rem !important;
        }
        #inspectionApprovalListView .inspection-approval-toolbar .inspection-filter-control,
        #inspectionApprovalListView .inspection-approval-toolbar .inspection-date-control {
            min-width: 0;
            width: 100%;
            flex: none;
        }
        #inspectionApprovalListView .inspection-approval-toolbar .inspection-date-control .input-group {
            display: flex;
            width: 100%;
            min-width: 0;
        }
        #inspectionApprovalListView .inspection-approval-toolbar .inspection-date-control .input-group > .form-control {
            flex: 1 1 auto;
            width: 1%;
            min-width: 0;
        }
        #inspectionApprovalDateFilters:not(.d-none) {
            display: contents !important;
        }
        #inspectionApprovalListView .inspection-approval-toolbar .inspection-date-control,
        #inspectionApprovalListView .inspection-approval-toolbar .inspection-filter-control {
            box-sizing: border-box;
        }
    }
    @media (max-width: 767.98px) {
    }
    @media (max-width: 575.98px) {
        #inspectionPreviewProfitCenterControl {
            flex: 1 1 calc(50% - .5rem);
            min-width: 0;
        }
    }
    .inspection-filter-control { flex: 1 1 145px; min-width: 125px; }
    .inspection-date-control { flex: 0 1 135px; min-width: 120px; }
    .inspection-approval-tabs { flex: 0 0 auto; white-space: nowrap; }
    .inspection-record-tabbar { flex-wrap: nowrap !important; justify-content: flex-start !important; overflow-x: auto; overflow-y: hidden; }
    #inspectionRecordTabs { flex: 0 0 auto; white-space: nowrap; }
    #inspectionSubmittedFilters:not(.d-none) { display: flex !important; flex: 0 0 auto; flex-wrap: nowrap !important; margin-left: .5rem; white-space: nowrap; }
    #inspectionSubmittedFilters .inspection-date-control { flex: 0 0 135px; min-width: 135px; }
    #inspectionApprovalDateFilters:not(.d-none) { display: flex !important; }
    @media (min-width: 1200px) {
        .inspection-filter-control { flex-basis: 145px; }
    }
    @media (max-width: 767.98px) {
        .inspection-filter-control { flex: 1 1 130px; }
        .inspection-date-control { flex: 1 1 120px; }
        .inspection-approval-tabs { flex: 1 1 auto; }
    }
    .inspection-step { border-left: 3px solid var(--bs-primary); padding-left: .75rem; }
    .inspection-item { border: 1px solid var(--bs-border-color); border-radius: .65rem; padding: .85rem; margin-bottom: .75rem; }
    .inspection-item.anomaly { border-color: var(--bs-danger); }
    .inspection-item-label { font-weight: 600; margin-bottom: .65rem; display: block; }
    .inspection-muted { font-size: .8rem; color: var(--bs-secondary-color); }
    .inspection-photo-panel { border: 1px solid var(--bs-border-color); border-radius: .65rem; padding: .85rem; }
    .inspection-photo-item { width: 112px; height: 112px; position: relative; border: 1px solid var(--bs-border-color); border-radius: .5rem; overflow: hidden; }
    .inspection-photo-item img { width: 100%; height: 100%; object-fit: cover; }
    .inspection-photo-delete { position: absolute; top: .25rem; right: .25rem; line-height: 1; padding: .1rem .35rem; }
    .inspection-photo-item { cursor: zoom-in; }
    .inspection-photo-item:focus-visible { outline: 3px solid var(--bs-primary); outline-offset: 2px; }
    .inspection-approval-photo-item { display: block; padding: 0; background: transparent; }
    .inspection-followup-section-btn { min-width: 92px; text-align: center; }
    .inspection-followup-section-btn i { font-size: 1.25rem; display: block; margin-bottom: .25rem; }
    #inspectionFollowUpPanel .accordion-button::after,
    #inspectionSummaryPanel .accordion-button::after { display: none; }
    .inspection-photo-viewer-open { overflow: hidden; }
    .inspection-photo-viewer { position: fixed; inset: 0; z-index: 2050; display: flex; flex-direction: column; background: rgba(0,0,0,.94); color: #fff; padding: max(.75rem, env(safe-area-inset-top)) .75rem max(.75rem, env(safe-area-inset-bottom)); }
    .inspection-photo-viewer.d-none { display: none !important; }
    .inspection-photo-viewer-header { display: flex; align-items: center; justify-content: space-between; gap: .75rem; min-height: 44px; }
    .inspection-photo-viewer-stage { display: flex; flex: 1; min-height: 0; align-items: center; justify-content: center; gap: .5rem; touch-action: pan-y; }
    .inspection-photo-viewer-image { display: block; max-width: calc(100vw - 112px); max-height: calc(100dvh - 150px); width: auto; height: auto; object-fit: contain; user-select: none; -webkit-user-drag: none; }
    .inspection-photo-viewer-nav { flex: 0 0 auto; width: 42px; height: 52px; padding: 0; font-size: 1.5rem; }
    .inspection-photo-viewer-footer { text-align: center; padding-top: .5rem; color: rgba(255,255,255,.8); font-size: .9rem; }
    @media (max-width: 480px) {
        .inspection-photo-viewer-stage { gap: .2rem; }
        .inspection-photo-viewer-image { max-width: calc(100vw - 100px); max-height: calc(100dvh - 145px); }
        .inspection-photo-viewer-nav { width: 34px; height: 46px; }
    }
    .inspection-option-choice { min-width: 4.5rem; border-radius: .4rem !important; }
    #inspectionEditorTabs .nav-link.active { font-weight: 700; }
    .inspection-saved-row { border-bottom: 1px solid var(--bs-border-color); padding: .7rem 0; }
    .inspection-saved-row:last-child { border-bottom: 0; }
    #inspectionChecklistHost input, #inspectionChecklistHost select, #inspectionChecklistHost textarea { min-height: 38px; }
    .inspection-editor-sticky { position: -webkit-sticky; position: sticky; top: 64px; z-index: 1025; background: var(--bs-body-bg); padding: .35rem 0 .4rem; border-bottom: 1px solid var(--bs-border-color); }
    .inspection-editor-sticky-spacer { width: 100%; pointer-events: none; }
    /* Popovers are appended to body, so keep them above the sticky inspection header. */
    .popover { z-index: 1120 !important; }
    .inspection-form-header { padding-left: .55rem; }

    /* Keep the approval header in normal flow: the workflow cards must render below it,
       not underneath a fixed layer. Sticky keeps it visible while scrolling. */
    .inspection-approval-sticky { position: -webkit-sticky; position: sticky; top: 64px; z-index: 1025; background: var(--bs-body-bg); padding: .35rem 0 .4rem; border-bottom: 1px solid var(--bs-border-color); }
    #inspectionApprovalStickyHeader {
        position: -webkit-sticky !important;
        position: sticky !important;
        top: 48px !important;
        left: auto !important;
        right: auto !important;
        z-index: 1080 !important;
        background: var(--bs-body-bg);
        padding: .35rem 0 .4rem;
        border-bottom: 1px solid var(--bs-border-color);
        margin-bottom: 0 !important;
    }
    #inspectionApprovalDetailPanel { border-top: 0 !important; padding-top: 0 !important; }
    #inspectionApprovalDetailPanel > .tab-content { padding-top: 0 !important; }
    #inspectionApprovalWorkflowPanelDetail { margin-bottom: .5rem !important; }
    .inspection-section-nav-host { width: 100%; }
    /* Bootstrap modal defaults sit below the sticky inspection header (z-index 1080). Keep dialogs and their backdrop above it. */
    .modal-backdrop { z-index: 1090 !important; }
    .modal { z-index: 1100 !important; }
    #inspectionApprovalPagerTop {
        display: flex !important;
        width: 100%;
        position: relative;
        margin-bottom: .5rem !important;
    }
    #inspectionApprovalTable [data-approval-sort] { cursor: pointer; user-select: none; }
    .inspection-date-picker-trigger { position: relative; cursor: pointer; color: var(--bs-secondary-color); }
    .inspection-native-date-overlay { position: absolute; inset: 0; width: 100%; height: 100%; opacity: 0; cursor: pointer; border: 0; padding: 0; margin: 0; }
    .approval-sort-indicator {
        display: inline-flex; align-items: center; justify-content: center;
        width: 1.05em; height: 1em; margin-left: .3rem; vertical-align: middle;
        border: 0 !important; font-size: .92em; line-height: 1;
        font-weight: 800; color: var(--bs-secondary-color); opacity: .9;
    }
    .approval-sort-indicator.is-asc,
    .approval-sort-indicator.is-desc {
        color: var(--bs-primary); opacity: 1;
    }
    .inspection-sort-indicator {
        display: inline-block; width: 0; height: 0; margin-left: .3rem; vertical-align: middle;
        border-left: 4px solid transparent; border-right: 4px solid transparent;
    }
    .inspection-sort-indicator.is-asc { border-bottom: 5px solid currentColor; }
    .inspection-sort-indicator.is-desc { border-top: 5px solid currentColor; }
    #inspectionApprovalTable [data-approval-sort]:focus-visible, .inspection-record-table [data-inspection-sort]:focus-visible {
        outline: 2px solid var(--bs-primary); outline-offset: 2px;
    }
    /* SPV approval grid: fit every column inside the available viewport.
       The longer text fields wrap; date/time fields remain on one line. */
    #inspectionApprovalTable {
        width: 100%;
        max-width: 100%;
        min-width: 0 !important;
        table-layout: fixed;
        font-size: .75rem;
        box-sizing: border-box;
    }
    #inspectionApprovalTable > :not(caption) > * > * {
        padding: .3rem .28rem;
        box-sizing: border-box;
        min-width: 0 !important;
    }
    #inspectionApprovalTable thead th { font-size: .72rem; }
    /* data-label captions belong to mobile cards only, never to desktop table cells. */
    #inspectionApprovalTable tbody td[data-label]::before { content:none !important; display:none !important; }
    #inspectionApprovalTable td[data-label="Status"] { white-space: normal; text-align: center; }
    #inspectionApprovalTable td[data-label="Status"] .badge {
        display: inline-block;
        max-width: 100%;
        padding: .3em .4em;
        line-height: 1.15;
        white-space: normal;
        text-align: center;
        vertical-align: middle;
        overflow-wrap: anywhere;
    }
    @media (min-width: 576px) {
        #inspectionApprovalListView > .table-responsive {
            width: 100%;
            max-width: 100%;
            overflow-x: auto !important;
            overflow-y: visible !important;
            -webkit-overflow-scrolling: touch;
        }
        #inspectionApprovalTable {
            width: 100% !important;
            min-width: 1040px !important;
            table-layout: fixed;
            white-space: normal;
        }
        #inspectionApprovalTable th,
        #inspectionApprovalTable td {
            vertical-align: middle;
            min-width: 0 !important;
            overflow-wrap: anywhere;
        }
        /* Column widths total 100%; Approved / Sent has a little extra room. */
        #inspectionApprovalTable th:nth-child(1), #inspectionApprovalTable td:nth-child(1) { width: 3.2%; }
        #inspectionApprovalTable th:nth-child(2), #inspectionApprovalTable td:nth-child(2) { width: 3%; }
        #inspectionApprovalTable th:nth-child(3), #inspectionApprovalTable td:nth-child(3) { width: 11%; }
        #inspectionApprovalTable th:nth-child(4), #inspectionApprovalTable td:nth-child(4) { width: 22%; }
        #inspectionApprovalTable th:nth-child(5), #inspectionApprovalTable td:nth-child(5) { width: 8.5%; }
        #inspectionApprovalTable th:nth-child(6), #inspectionApprovalTable td:nth-child(6) { width: 5.5%; }
        #inspectionApprovalTable th:nth-child(7), #inspectionApprovalTable td:nth-child(7) { width: 11%; }
        #inspectionApprovalTable th:nth-child(8), #inspectionApprovalTable td:nth-child(8) { width: 11%; }
        #inspectionApprovalTable th:nth-child(9), #inspectionApprovalTable td:nth-child(9) { width: 15%; }
        #inspectionApprovalTable th:nth-child(10), #inspectionApprovalTable td:nth-child(10) { width: 9.8%; }

        #inspectionApprovalTable th:nth-child(1),
        #inspectionApprovalTable th:nth-child(2),
        #inspectionApprovalTable th:nth-child(3),
        #inspectionApprovalTable th:nth-child(5),
        #inspectionApprovalTable th:nth-child(6),
        #inspectionApprovalTable th:nth-child(7),
        #inspectionApprovalTable th:nth-child(9) {
            white-space: nowrap;
        }
        #inspectionApprovalTable td[data-label="Trans No."] {
            white-space: nowrap !important;
            overflow-wrap: normal;
            font-size: .75rem;
        }
        #inspectionApprovalTable td[data-label="Trans No."] button {
            font-size: inherit !important;
            line-height: inherit;
        }
        #inspectionApprovalTable td[data-label="Date"],
        #inspectionApprovalTable td[data-label="Time"],
        #inspectionApprovalTable td[data-label="Start – End"],
        #inspectionApprovalTable td[data-label="Approved / Sent"],
        #inspectionApprovalTable td[data-label="Approved"],
        #inspectionApprovalTable td[data-label="Sent to Chief"],
        #inspectionApprovalTable td[data-label="Void Date"] {
            white-space: nowrap !important;
            overflow-wrap: normal;
            font-size: .71rem;
        }
        #inspectionApprovalTable td[data-label="Status"] {
            white-space: normal;
            text-align: center;
        }
    }
    #inspectionApprovalStickyHeader .nav-link.active { font-weight: 700; }
    #inspectionApprovalSectionNavHost .inspection-section-nav { margin-bottom: 0 !important; }
    /* Motor SPV approval: keep both columns equal-height and scrolling with the page. */
    .inspection-approval-motor-layout { align-items: stretch; }
    .inspection-approval-motor-layout > .col-lg-4 { display: flex; }
    .inspection-approval-motor-list-panel {
        position: static;
        flex: 1 1 auto;
        width: 100%;
        min-width: 0;
        padding: .75rem;
        border: 1px solid var(--bs-border-color);
        border-radius: .65rem;
        background: var(--bs-body-bg);
        box-shadow: 0 2px 8px rgba(0,0,0,.04);
    }
    #inspectionApprovalDynamicPointList {
        max-height: calc(100vh - 300px);
        min-height: 120px;
        overflow-y: auto;
        overscroll-behavior: contain;
        scrollbar-width: thin;
    }
    #inspectionApprovalDynamicPointList .list-group-item {
        min-width: 0;
        padding: .55rem .65rem;
        gap: .5rem;
    }
    #inspectionApprovalDynamicPointList .badge {
        flex: 0 0 auto;
        white-space: nowrap;
        font-size: .68rem;
    }
    #inspectionApprovalSelectedPointHost { min-width: 0; }
    #inspectionApprovalSelectedPointHost .inspection-section-nav { display: none !important; }
    @media (max-width: 991.98px) {
        .inspection-approval-motor-list-panel { position: static; }
        #inspectionApprovalDynamicPointList { max-height: 190px; min-height: 80px; }
    }
    @media (max-width: 575.98px) {
        .inspection-approval-motor-list-panel { padding: .6rem; }
        #inspectionApprovalDynamicPointList { max-height: 165px; }
        #inspectionApprovalSelectedPointHost .card-body { padding: .65rem; }
        #inspectionApprovalSelectedPointHost .inspection-item { padding: .55rem !important; }
        #inspectionApprovalSelectedPointHost .inspection-option-choice { min-height: 40px; }
    }

    #inspectionEditorTabs { white-space: nowrap; }
    #inspectionEditorTabs .nav-link.active { font-weight: 700; }
    .inspection-section-nav-host { min-width: 0; }
    .inspection-section-nav-host .inspection-section-nav { position: static; width: 100%; max-width: 100%; min-height: 58px; margin-bottom: 0 !important; padding: .6rem !important; }
    .inspection-section-nav-tabs { min-width: 0; overflow-x: auto; overflow-y: hidden; scrollbar-width: thin; -webkit-overflow-scrolling: touch; touch-action: pan-x; padding: .15rem 0 .35rem; }
    .inspection-section-nav-tabs .d-inline-flex { gap: .35rem; width: max-content; min-width: 100%; min-height: 42px; align-items: center; }
    .inspection-section-tab { display: inline-flex; align-items: center; min-height: 40px; white-space: nowrap; padding: .55rem .75rem; border-radius: .45rem; color: var(--bs-secondary-color); text-decoration: none; font-size: .875rem; font-weight: 600; border: 1px solid transparent; }
    .inspection-section-tab:hover { background: var(--bs-tertiary-bg); color: var(--bs-primary); }
    .inspection-section-tab.active { color: var(--bs-primary); background: var(--bs-primary-bg-subtle); border-color: var(--bs-primary-border-subtle); }
    .inspection-section-dropdown-item.active { color: var(--bs-primary); background: var(--bs-primary-bg-subtle); font-weight: 600; }
    @media (max-width: 575.98px) {
        .inspection-editor-sticky { top: 58px; }
        .inspection-approval-sticky { top: 58px; }
        #inspectionEditorStickyHeader { top: 58px !important; }
        #inspectionApprovalStickyHeader {
            top: 44px !important;
            left: auto !important;
            right: auto !important;
        }
        #inspectionApprovalDetailPanel > .tab-content { padding-top: 0 !important; }
        .inspection-form-heading { width: 100%; }
        .inspection-section-nav-host { width: 100%; max-width: 100%; }
        .inspection-section-nav-host .inspection-section-nav { width: 100%; }
        .inspection-section-tab { padding: .4rem .55rem; font-size: .8rem; }
    }

    /* Approval workspaces: keep filters, actions and status navigation in distinct rows. */
    .inspection-approval-actions { display:flex; flex-wrap:wrap; align-items:center; justify-content:flex-end; gap:.4rem; }
    .inspection-approval-tab-row, .chief-batch-tab-row { min-width:0; overflow-x:auto; overflow-y:hidden; border-bottom:1px solid var(--bs-border-color); }
    #inspectionApprovalQueueTabs, #chiefBatchStatusTabs { display:flex; flex-wrap:nowrap; gap:.15rem; width:max-content; min-width:100%; overflow-x:auto; overflow-y:hidden; border-bottom:0; scrollbar-width:thin; -webkit-overflow-scrolling:touch; }
    #inspectionApprovalQueueTabs .nav-item, #chiefBatchStatusTabs .nav-item { flex:0 0 auto; }
    #inspectionApprovalQueueTabs .nav-link, #chiefBatchStatusTabs .nav-link { white-space:nowrap; }
    #chiefBatchPanel .table { font-size:.78rem; }
    #chiefBatchPanel .table > :not(caption) > * > * { padding:.35rem .45rem; }

    /* Keep every desktop grid column reachable when the left sidebar is expanded.
       The available content width can shrink independently of the viewport width. */
    #chiefBatchQueueGrid,
    #chiefBatchInspectionGrid {
        width:100%;
        max-width:100%;
        min-width:0;
        overflow-x:auto !important;
        overflow-y:visible !important;
        -webkit-overflow-scrolling:touch;
    }
    #chiefBatchQueueGrid > table,
    #chiefBatchInspectionGrid > table {
        min-width:900px;
        width:100%;
    }
    #chiefBatchQueueGrid > table {
        table-layout:fixed;
        min-width:929px;
    }
    #chiefBatchPanel .btn { white-space:nowrap; }
    #chiefBatchPanel .chief-batch-filters > *, #chiefBatchPanel .chief-batch-detail-filters > * { min-width:0; }
    .chief-batch-queue-card { width:100%; min-width:0; padding:.6rem .75rem; border:1px solid var(--bs-border-color); border-radius:.65rem; background:var(--bs-body-bg); box-shadow:0 .1rem .25rem rgba(0,0,0,.04); }
    .chief-batch-queue-card-heading { display:flex; justify-content:space-between; align-items:flex-start; gap:.5rem; padding-bottom:.45rem; margin-bottom:.2rem; border-bottom:1px solid var(--bs-border-color); }
    .chief-batch-queue-card-title { min-width:0; font-weight:600; overflow-wrap:anywhere; }
    .chief-batch-queue-card-title .btn { white-space:normal; text-align:left; overflow-wrap:anywhere; }
    .chief-batch-queue-card-fields { display:flex; flex-direction:column; }
    .chief-batch-queue-card-field { display:grid; grid-template-columns:minmax(6.5rem,38%) minmax(0,1fr); gap:.5rem; padding:.32rem 0; min-width:0; font-size:.82rem; overflow-wrap:anywhere; }
    .chief-batch-queue-card-label { color:var(--bs-secondary-color); font-size:.74rem; font-weight:600; }
    .chief-batch-queue-card-value { min-width:0; overflow-wrap:anywhere; word-break:break-word; }
    /* Chief batch detail: mobile cards deliberately mirror the technician inspection cards. */
    .chief-batch-detail-primary-actions { display:flex; flex-wrap:wrap; align-items:center; gap:.45rem; }
    #chiefBatchInspectionPager > div { min-width:0; }
    #chiefBatchInspectionPager .chief-batch-page-size { width:145px; }
    #chiefBatchInspectionPager .chief-batch-page-jump { width:132px; }
    #chiefBatchInspectionPager .btn-group .btn { min-width:2.25rem; }
    #chiefBatchQueueCards, #chiefBatchInspectionCards { display:none; }
    .chief-batch-mobile-card {
        width:100%; min-width:0; padding:.55rem .7rem;
        border:1px solid var(--bs-border-color); border-radius:.65rem;
        background:var(--bs-body-bg); box-shadow:0 .1rem .25rem rgba(0,0,0,.04);
    }
    .chief-batch-mobile-card-heading {
        display:flex; align-items:flex-start; justify-content:space-between; gap:.5rem;
        min-width:0; padding-bottom:.45rem; margin-bottom:.2rem;
        border-bottom:1px solid var(--bs-border-color);
    }
    .chief-batch-mobile-card-title { min-width:0; font-weight:600; overflow-wrap:anywhere; }
    .chief-batch-mobile-card-title .btn { white-space:normal; text-align:left; }
    .chief-batch-mobile-card-fields { display:flex; flex-direction:column; }
    .chief-batch-mobile-card-field {
        display:grid; grid-template-columns:minmax(6.5rem,38%) minmax(0,1fr);
        align-items:start; gap:.5rem; width:100%; min-width:0;
        padding:.32rem 0; font-size:.82rem; overflow-wrap:anywhere; word-break:break-word;
    }
    .chief-batch-mobile-card-field-label { color:var(--bs-secondary-color); font-size:.74rem; font-weight:600; }
    .chief-batch-mobile-card-field-value { min-width:0; overflow-wrap:anywhere; word-break:break-word; }
    .chief-batch-mobile-card-select { flex:0 0 auto; display:flex; align-items:center; gap:.3rem; white-space:nowrap; font-size:.75rem; }
    @media (max-width:575.98px) {
        #chiefBatchQueueGrid { display:none !important; }
        #chiefBatchQueueCards { display:flex !important; flex-direction:column; gap:.65rem; width:100%; min-width:0; }
        #chiefBatchInspectionGrid { display:none !important; }
        #chiefBatchInspectionCards { display:flex !important; flex-direction:column; gap:.65rem; width:100%; min-width:0; }
        #chiefBatchInspectionCards .chief-batch-mobile-card-field:first-child { padding-top:.32rem; }
        #chiefBatchInspectionCards .chief-batch-mobile-card-select input { width:1rem; height:1rem; margin:0; }
        #inspectionApprovalListHeader .btn, #chiefBatchListView > .d-flex:first-child .btn { white-space:nowrap; }
        #inspectionApprovalBatchActions { display:grid; grid-template-columns:repeat(2,minmax(0,1fr)); justify-content:stretch; width:100%; gap:.4rem; }
        #inspectionApprovalBatchActions > span { grid-column:1 / -1; }
        #inspectionApprovalBatchActions .btn { width:100%; min-width:0; padding:.38rem .4rem; font-size:.76rem; }
        .inspection-approval-tab-row, .chief-batch-tab-row { overflow-x:auto; }
        #inspectionApprovalQueueTabs, #chiefBatchStatusTabs { width:max-content; min-width:100%; }
        #inspectionApprovalQueueTabs .nav-link, #chiefBatchStatusTabs .nav-link { padding:.48rem .55rem; font-size:.76rem; }
        #inspectionApprovalQueueTabs .nav-item, #chiefBatchStatusTabs .nav-item { flex:0 0 auto; }
        .chief-batch-filters, .chief-batch-detail-filters { display:grid !important; grid-template-columns:repeat(2,minmax(0,1fr)); gap:.55rem !important; }
        .chief-batch-filters .inspection-filter-control { grid-column:1 / -1; width:100%; }
        .chief-batch-detail-filters .inspection-filter-control { width:100%; min-width:0; }
        .chief-batch-filters .inspection-date-control { width:100%; min-width:0; }
        #chiefBatchPanel .table { font-size:.78rem; }
        #chiefBatchPanel .table > :not(caption) > * > * { padding:.3rem .35rem; }
        #chiefBatchInspectionPager {
            display:flex !important; flex-direction:column; align-items:stretch !important;
            gap:.35rem !important; width:100%; min-width:0;
        }
        #chiefBatchInspectionPageInfo { display:block; font-size:.72rem; line-height:1.2; }
        #chiefBatchInspectionPager > div {
            display:flex !important; flex-wrap:wrap !important; align-items:center;
            justify-content:flex-start; gap:.45rem !important; width:100%; min-width:0;
        }
        #chiefBatchInspectionPager .chief-batch-page-size { flex:0 0 78px; width:78px; }
        #chiefBatchInspectionPager .chief-batch-page-size .input-group-text { display:none; }
        #chiefBatchInspectionPager .chief-batch-page-size select { padding-left:.25rem; padding-right:1.2rem; }
        #chiefBatchInspectionPager .chief-batch-page-jump { flex:0 0 91px; width:91px; }
        #chiefBatchInspectionPager .chief-batch-page-jump .input-group-text { padding:.25rem .3rem; font-size:.72rem; }
        #chiefBatchInspectionPager .chief-batch-page-jump input { min-width:0; padding:.25rem .15rem; font-size:.78rem; }
        #chiefBatchInspectionPager .chief-batch-page-navigation {
            display:flex; flex:1 1 100%; justify-content:flex-start; gap:.3rem; min-width:0;
        }
        #chiefBatchInspectionPager .chief-batch-page-navigation .btn {
            flex:0 0 2.35rem; min-width:2.35rem; padding:.3rem .45rem; font-size:.9rem;
        }
        #chiefBatchInspectionPager .btn-group { flex:0 0 auto; }
        #chiefBatchInspectionPager .btn-group .btn {
            min-width:1.72rem; padding:.25rem .32rem; line-height:1.15; font-size:.82rem;
        }
        #chiefBatchInspectionPager #btnChiefBatchGoPage {
            flex:0 0 31px; width:31px; padding:.25rem .2rem; font-size:.72rem;
            overflow:hidden; text-indent:-999px; position:relative;
        }
        #chiefBatchInspectionPager #btnChiefBatchGoPage::after {
            content:"Go"; position:absolute; inset:0; display:flex; align-items:center;
            justify-content:center; text-indent:0;
        }
    }

    /* Chief batch filters must remain above the inspection grid while native
       select menus are open. Keep a visible frame around the scrollable grid. */
    #chiefBatchPanel { position: relative; isolation: isolate; overflow: visible; }
    #chiefBatchDetailView { position: relative; min-width: 0; }
    #chiefBatchPanel .chief-batch-detail-filters {
        position: relative;
        z-index: 20;
        isolation: isolate;
        overflow: visible;
        padding: .4rem .5rem;
        border: 1px solid var(--bs-border-color);
        border-radius: .55rem;
        background: var(--bs-body-bg);
    }
    #chiefBatchPanel .chief-batch-detail-filters .inspection-filter-control {
        position: relative;
        min-width: 210px;
        flex: 0 1 280px;
    }
    #chiefBatchPanel .chief-batch-detail-filters select {
        position: relative;
        z-index: 21;
    }
    #chiefBatchPanel #chiefBatchInspectionGrid {
        position: relative;
        z-index: 1;
        border: 1px solid var(--bs-border-color);
        border-radius: .55rem;
        overflow: auto;
    }
    #chiefBatchPanel #chiefBatchInspectionGrid > .table { margin-bottom: 0; }
    @media (max-width: 575.98px) {
        #chiefBatchPanel .chief-batch-detail-filters .inspection-filter-control {
            width: 100%;
            min-width: 0;
        }
    }

    /* Supervisor approval: compact, equal-width status tabs. */
    #inspectionApprovalQueueTabs { min-width: 0; }
    #inspectionApprovalQueueTabs .nav-item { min-width: 0; }
    #inspectionApprovalQueueTabs .nav-link { white-space: nowrap; }
    #inspectionApprovalQueueTabs .badge { font-size: .7em; }

    @media (max-width: 575.98px) {
        #inspectionApprovalListHeader { align-items: flex-start !important; gap: .5rem; }
        #inspectionApprovalListHeader > div { min-width: 0; }
        #inspectionApprovalListHeader h5 { font-size: 1.05rem; }
        #inspectionApprovalQueueTabs {
            display: flex;
            flex-wrap: nowrap;
            gap: .15rem;
            width: max-content;
            min-width: 100%;
            overflow-x: auto;
            overflow-y: hidden;
            border-bottom: 1px solid var(--bs-border-color);
            scrollbar-width: thin;
            -webkit-overflow-scrolling: touch;
        }
        #inspectionApprovalQueueTabs .nav-item { flex: 0 0 auto; width: auto; }
        #inspectionApprovalQueueTabs .nav-link {
            width: auto;
            padding: .48rem .55rem;
            font-size: .76rem;
            text-align: center;
            white-space: nowrap;
            border-radius: .45rem .45rem 0 0;
        }
        #inspectionApprovalQueueTabs .badge {
            margin-left: .15rem !important;
            padding: .25em .4em;
            font-size: .68em;
        }
        #inspectionApprovalListView > .table-responsive {
            overflow: visible;
            margin: 0;
        }
        #inspectionApprovalTable {
            display: block;
            width: 100%;
            min-width: 0;
            margin-bottom: 0;
            white-space: normal;
            border: 0;
        }
        #inspectionApprovalTable thead { display: none; }
        #inspectionApprovalTable tbody {
            display: flex;
            flex-direction: column;
            gap: .65rem;
        }
        #inspectionApprovalTable tbody tr {
            position: relative;
            display: block;
            padding: .55rem .7rem;
            border: 1px solid var(--bs-border-color);
            border-radius: .65rem;
            background: var(--bs-body-bg);
            box-shadow: 0 .1rem .25rem rgba(0,0,0,.04);
        }
        #inspectionApprovalTable tbody td {
            display: block;
            width: 100%;
            padding: .3rem 0 !important;
            border: 0;
            font-size: .82rem;
            white-space: normal;
            overflow-wrap: anywhere;
        }
        /* Mobile SPV cards keep each column title above its value. */
        #inspectionApprovalTable tbody td[data-label]::before {
            content: attr(data-label) !important;
            display: block !important;
            margin-bottom: .08rem;
            color: var(--bs-secondary-color);
            font-size: .72rem;
            font-weight: 600;
            line-height: 1.2;
        }
        #inspectionApprovalTable tbody td[data-label="No."]::before {
            content: none !important;
            display: none !important;
        }
        #inspectionApprovalTable tbody td[data-label="No."] {
            display: flex;
            align-items: center;
            justify-content: flex-start;
            padding-right: 2.4rem !important;
            min-height: 1.45rem;
        }
        #inspectionApprovalTable tbody td[data-label="Trans No."] {
            display: block;
            padding-bottom: .3rem !important;
            margin-bottom: 0;
            border-bottom: 0;
        }
        #inspectionApprovalTable tbody td[data-label="Trans No."] button {
            text-align: left;
            white-space: normal !important;
            overflow-wrap: anywhere;
        }
        #inspectionApprovalTable tbody td.approval-select-cell {
            position: absolute;
            top: .48rem;
            right: .65rem;
            display: flex;
            align-items: center;
            justify-content: center;
            width: auto;
            padding: 0 !important;
            margin: 0;
            z-index: 1;
        }
        #inspectionApprovalTable tbody td[colspan] {
            display: block;
            text-align: center;
        }
        #inspectionApprovalBatchActions {
            display: grid !important;
            grid-template-columns: repeat(2, minmax(0, 1fr));
            width: 100%;
        }
        #inspectionApprovalBatchActions .btn { min-width: 0; }
        #inspectionApprovalPagerTop, #inspectionApprovalPager {
            display:flex !important;
            flex-direction:column;
            align-items:stretch !important;
            gap:.45rem !important;
            width:100%;
        }
        #inspectionApprovalPagerTop > div:last-child,
        #inspectionApprovalPager > div:last-child {
            display:flex;
            flex-wrap:wrap;
            align-items:center;
            justify-content:flex-start;
            gap:.45rem !important;
            width:100%;
        }
        #inspectionApprovalPagerTop .btn-group,
        #inspectionApprovalPager .btn-group { flex:0 0 auto; }
        #inspectionApprovalPagerTop .btn-group .btn,
        #inspectionApprovalPager .btn-group .btn {
            flex:0 0 2.3rem;
            min-width:2.3rem;
            padding:.35rem .45rem;
        }
    }

    /* Keep inspection entry and supervisor approval usable on narrow phones. */
    .inspection-card, .inspection-item, .inspection-photo-panel { min-width: 0; }
    .inspection-item-label, .inspection-muted { overflow-wrap: anywhere; }
    .inspection-option-list { min-width: 0; }
    .inspection-option-choice { max-width: 100%; white-space: normal; }
    #inspectionApprovalDetailPanel,
    #inspectionApprovalParameters,
    #inspectionApprovalDetail { min-width: 0; overflow-wrap: anywhere; }
    #inspectionApprovalDetailPanel .table-responsive { max-width: 100%; }

    @media (max-width: 575.98px) {
        .inspection-card { padding: .75rem !important; }
        .inspection-approval-toolbar > .inspection-filter-control {
            flex: 1 1 calc(50% - .5rem);
            min-width: 0;
        }
        #inspectionApprovalDateFilters {
            flex: 1 1 100%;
            flex-wrap: wrap;
            min-width: 0;
        }
        #inspectionApprovalDateFilters .inspection-date-control {
            flex: 1 1 120px;
            min-width: 0;
        }
        .inspection-approval-tabs { flex: 0 0 auto; }
        #inspectionSubmittedFilters { flex: 0 0 auto !important; }
        #inspectionSubmittedFilters .inspection-date-control { flex: 0 0 115px; min-width: 115px; }
        #inspectionApprovalBatchActions { flex: 1 1 100%; }
        #inspectionApprovalBatchActions .btn { flex: 1 1 auto; }
        .inspection-photo-panel .d-flex.align-items-center.justify-content-between {
            flex-wrap: wrap;
        }
        #inspectionFollowUpPanel .btn-group.w-100 {
            flex-direction: column;
            gap: .35rem;
        }
        #inspectionFollowUpPanel .btn-group.w-100 > .btn {
            width: 100%;
            border-radius: .375rem !important;
        }
        #inspectionFormPanel > .d-flex.flex-wrap.gap-2 > .btn {
            flex: 1 1 100%;
        }
        #inspectionApprovalDetailPanel .d-flex.justify-content-end .btn {
            flex: 1 1 auto;
        }

        /* Technician Submitted filters sit below the tabs instead of extending the tab row off-screen. */
        .inspection-record-tabbar {
            display: flex !important;
            flex-wrap: wrap !important;
            align-items: stretch !important;
            overflow: visible !important;
            gap: .65rem !important;
        }
        #inspectionRecordTabs {
            display: flex;
            flex: 1 1 100%;
            width: 100%;
            overflow: visible;
        }
        #inspectionRecordTabs .nav-item { flex: 1 1 0; }
        #inspectionRecordTabs .nav-link {
            width: 100%;
            padding: .55rem .45rem;
            font-size: .82rem;
            text-align: center;
        }
        #inspectionSubmittedFilters:not(.d-none) {
            display: grid !important;
            grid-template-columns: repeat(2, minmax(0, 1fr));
            flex: 1 1 100% !important;
            width: 100%;
            min-width: 0;
            margin-left: 0;
            gap: .55rem !important;
            white-space: normal;
        }
        #inspectionSubmittedFilters .inspection-date-control {
            width: 100%;
            min-width: 0;
            flex: initial;
        }
        #inspectionSubmittedFilters input[type="text"] {
            width: 100%;
            min-width: 0;
        }
    }

    /* Draft and Submitted lists: turn the seven-column grid into readable cards on phones. */
    @media (max-width: 575.98px) {
        #inspectionDraftList,
        #inspectionSubmittedList,
        .inspection-record-table-wrap {
            width: 100%;
            max-width: 100%;
            min-width: 0;
        }
        .inspection-record-table-wrap {
            overflow: visible;
            margin: 0;
        }
        .inspection-record-table {
            display: block;
            width: 100%;
            border: 0;
            margin-bottom: 0;
        }
        .inspection-record-table thead { display: none; }
        .inspection-record-table tbody {
            display: flex;
            flex-direction: column;
            gap: .65rem;
        }
        .inspection-record-table tbody tr.inspection-record-main-row {
            display: block;
            width: 100%;
            padding: .55rem .7rem;
            border: 1px solid var(--bs-border-color);
            border-radius: .65rem;
            background: var(--bs-body-bg);
            box-shadow: 0 .1rem .25rem rgba(0,0,0,.04);
        }
        .inspection-record-table tbody tr.inspection-record-main-row td {
            display: grid;
            grid-template-columns: minmax(6.5rem, 38%) minmax(0, 1fr);
            align-items: start;
            gap: .5rem;
            width: 100%;
            min-width: 0;
            padding: .32rem 0 !important;
            border: 0;
            font-size: .82rem;
            white-space: normal;
            overflow-wrap: anywhere;
            word-break: break-word;
        }
        .inspection-record-table tbody tr.inspection-record-main-row td::before {
            content: attr(data-label);
            color: var(--bs-secondary-color);
            font-size: .74rem;
            font-weight: 600;
        }
        .inspection-record-table tbody tr.inspection-record-main-row td:first-child {
            display: block;
            padding-bottom: .45rem !important;
            margin-bottom: .2rem;
            border-bottom: 1px solid var(--bs-border-color);
            font-weight: 600;
        }
        .inspection-record-table tbody tr.inspection-record-main-row td:first-child::before {
            content: none;
        }
        .inspection-record-table tbody tr.inspection-record-main-row td:first-child button {
            display: inline-block;
            max-width: 100%;
            text-align: left;
            white-space: normal !important;
            overflow-wrap: anywhere;
        }
        .inspection-record-table tbody tr.inspection-record-main-row td[data-label="Technician"] button {
            max-width: 100%;
            white-space: normal;
        }
        .inspection-record-table tbody tr.inspection-grid-message-row {
            display: block;
            width: 100%;
            margin-top: -.55rem;
            padding: .45rem .7rem;
            border: 1px solid var(--bs-warning-border-subtle);
            border-radius: .55rem;
            background: var(--bs-warning-bg-subtle);
        }
        .inspection-record-table tbody tr.inspection-grid-message-row td {
            display: block;
            width: 100%;
            padding: 0 !important;
            border: 0;
            white-space: normal !important;
            overflow-wrap: anywhere;
            word-break: break-word;
        }
    }


    /* Samsung S25 / compact mobile inspection layout */
    .inspection-map-image { display:block; max-width:none; height:auto; user-select:none; -webkit-user-drag:none; }
    .inspection-image-preview { display:block; width:100%; max-height:70vh; object-fit:contain; background:#f8f9fa; }
    .inspection-coordinate-pdf[data-map-url] { display:block; }
    @media (max-width:575.98px) {
        .inspection-map-workspace { min-height:calc(100dvh - 108px); }
        .inspection-map-toolbar { align-items:center; gap:.4rem; padding:.55rem; }
        .inspection-map-title { font-size:.92rem; }
        .inspection-map-subtitle { font-size:.68rem; }
        .inspection-map-actions .btn { min-width:40px; min-height:40px; }
        .inspection-map-canvas { min-height:44dvh; max-height:58dvh; padding:4px; }
        .inspection-map-zoom-tools { top:6px; right:6px; gap:2px; padding:3px; }
        .inspection-map-zoom-tools .btn { min-width:40px; min-height:40px; padding:.25rem; }
        .inspection-map-zoom-label { min-width:40px; font-size:.7rem; }
        .inspection-map-point { width:44px; height:44px; }
        .inspection-map-point-dot { width:19px; height:19px; font-size:.5rem; }
        .inspection-map-point-label { top:30px; font-size:.56rem; }
        .inspection-map-legend { left:6px; right:6px; bottom:6px; max-width:none; gap:.35rem .55rem; padding:.4rem .5rem; font-size:.68rem; }
        .inspection-map-hint { display:block; }
        .inspection-point-list { min-height:0; max-height:none; padding:.5rem; }
        .inspection-point-list-row { min-height:56px; padding:.65rem; }
        .inspection-map-point-sheet { left:8px; right:8px; bottom:max(.5rem,env(safe-area-inset-bottom)); width:auto; transform:none; padding:.85rem; }
        .inspection-map-point-sheet .btn { min-height:44px; }
        #inspectionChecklistHost input, #inspectionChecklistHost select { min-height:44px; }
        #inspectionChecklistHost textarea { min-height:76px; }
        .inspection-item { padding:.75rem; margin-bottom:.6rem; }
        .inspection-option-choice { min-height:42px; }
        .inspection-photo-item { width:88px; height:88px; }
    }
.inspection-point-list-row.active{border-color:var(--bs-primary)!important;background:var(--bs-primary-bg-subtle)!important;box-shadow:inset 3px 0 0 var(--bs-primary)}

    .inspection-map-content{display:grid;grid-template-columns:minmax(0,2.2fr) minmax(260px,.8fr);align-items:stretch;min-width:0;gap:.65rem}
    .inspection-map-panel{display:flex;flex-direction:column;gap:.4rem;min-width:0}
    .inspection-map-panel>.inspection-map-canvas{height:min(72vh,760px);min-height:520px;min-width:0}
    .inspection-map-panel>.inspection-map-legend{position:static;left:auto;bottom:auto;max-width:none;z-index:auto}
    .inspection-map-panel>.inspection-map-hint{position:static;right:auto;bottom:auto;align-self:flex-start;max-width:100%;line-height:1.35}
    .inspection-map-panel>.inspection-map-hint{display:block}
    .inspection-map-content>.inspection-point-list{height:min(72vh,760px);min-height:0;max-height:min(72vh,760px);min-width:0;overflow-y:auto;overscroll-behavior:contain;scrollbar-gutter:stable}
    .inspection-point-list-row{gap:.4rem;padding:.38rem .48rem;margin-bottom:.2rem;border-radius:.5rem;min-height:42px}
    .inspection-point-list-row .inspection-map-point-dot{flex:0 0 24px;width:24px;height:24px;font-size:.58rem}
    .inspection-point-list-row .point-main{min-width:0;flex:1;line-height:1.15}
    .inspection-point-list-row .point-code{font-size:.62rem;line-height:1.08}
    .inspection-point-list-row .point-name-line{display:flex;align-items:center;gap:.25rem;min-width:0}
    .inspection-point-list-row .point-name{font-size:.72rem;font-weight:650;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;min-width:0}
    .inspection-point-list-row .badge{font-size:.6rem;white-space:nowrap;padding:.3em .45em}
    .inspection-point-list-row>.bi-chevron-right{font-size:.72rem;flex:0 0 auto}
    .point-info-button{display:inline-flex;align-items:center;justify-content:center;flex:0 0 24px;width:24px;height:24px;border:0;border-radius:50%;background:transparent;color:var(--bs-info-text-emphasis);font-size:.9rem;padding:0}
    .point-info-button:focus-visible{outline:2px solid var(--bs-primary);outline-offset:1px}
    .inspection-point-option-controls{margin-left:2rem!important}
    .inspection-point-option-controls .small{font-size:.68rem!important}
    .inspection-point-remark{margin-top:.3rem}
    .inspection-point-remark .form-control{max-width:100%;font-size:.72rem;padding:.2rem .4rem}
    .inspection-point-option-choice{padding:.2rem .45rem;font-size:.7rem}
    .tooltip .tooltip-inner{max-width:min(280px,calc(100vw - 32px));font-size:.78rem;text-align:left}
    .inspection-map-content>.inspection-map-panel>.inspection-map-canvas.d-none{display:none!important}
    .inspection-map-content.no-map{grid-template-columns:minmax(0,1fr)}
    .inspection-validation-stat{border:1px solid var(--bs-border-color);border-radius:.75rem;padding:.65rem .5rem;text-align:center;min-height:70px;display:flex;flex-direction:column;justify-content:center}
    .inspection-validation-stat strong{font-size:1.35rem;line-height:1.25;color:var(--bs-emphasis-color)}
    .inspection-validation-stat span{font-size:.72rem;color:var(--bs-secondary-color)}
    .inspection-validation-category{border:1px solid var(--bs-border-color);border-radius:.65rem;overflow:hidden}
    .inspection-validation-category>summary{cursor:pointer;list-style:none;display:flex;align-items:center;justify-content:space-between;gap:.75rem;padding:.75rem .85rem;font-weight:600}
    .inspection-validation-category>summary::-webkit-details-marker{display:none}
    .inspection-validation-category>summary:after{content:"+";font-size:1.1rem;color:var(--bs-secondary-color)}
    .inspection-validation-category[open]>summary:after{content:"−"}
    .inspection-validation-category-items{border-top:1px solid var(--bs-border-color)}
    .inspection-validation-issue{display:flex;align-items:center;justify-content:space-between;gap:.75rem;padding:.65rem .85rem;border-bottom:1px solid var(--bs-border-color)}
    .inspection-validation-issue:last-child{border-bottom:0}
    .inspection-validation-issue-text{min-width:0;display:flex;flex-direction:column;gap:.15rem;font-size:.85rem}
    .inspection-validation-issue-text strong{overflow-wrap:anywhere}
    .inspection-validation-issue-text span{color:var(--bs-secondary-color);overflow-wrap:anywhere}
    #inspectionChecklistHost .inspection-validation-error{border:1px solid var(--bs-danger)!important;background:var(--bs-danger-bg-subtle);box-shadow:0 0 0 .15rem rgba(var(--bs-danger-rgb),.08)}
    #inspectionBatchValidationNavigator{border-left:4px solid var(--bs-warning)}
    .inspection-point-list-row.validation-has-issues{border-color:rgba(var(--bs-danger-rgb),.45)}
    @media(max-width:767.98px){
        .inspection-map-content{grid-template-columns:minmax(0,1fr);gap:.5rem}
        .inspection-map-content>.inspection-map-panel{width:100%;min-width:0}
        .inspection-map-content>#inspectionPointList{display:none!important}
        .inspection-map-content>.inspection-map-panel>.inspection-map-canvas{height:42dvh;min-height:270px;max-height:440px}
        .inspection-map-content>.inspection-point-list{display:none!important;height:0;min-height:0;max-height:0;padding:0;overflow:hidden}
        .inspection-point-list-row{min-height:42px;padding:.38rem .42rem}
        .inspection-point-list-row .point-name{font-size:.72rem}
        .point-info-button{width:28px;height:28px;flex-basis:28px}
        .inspection-point-option-controls{margin-left:1.6rem!important}
    }

    /* Batch map-first workspace: reclaim vertical space from the page chrome. */
    #inspectionMapWorkspace{
        height:calc(100dvh - 148px);
        min-height:600px;
        display:flex;
        flex-direction:column;
        overflow:hidden;
        border-radius:.55rem;
    }
    #inspectionMapStickyStack>.inspection-map-toolbar{flex:0 0 auto;padding:.4rem .7rem;min-height:48px}
    #inspectionMapStickyStack>.inspection-map-summary{flex:0 0 auto;min-height:52px}
    #inspectionMapWorkspace>#inspectionMapSelectWrap{flex:0 0 auto;padding:.25rem .7rem!important}
    #inspectionMapWorkspace>.inspection-map-content{flex:1 1 auto;min-height:0;align-items:stretch;grid-template-columns:minmax(0,1fr) minmax(320px,340px);gap:.55rem}
    #inspectionMapWorkspace .inspection-map-panel{display:flex;flex-direction:column;min-height:0;height:100%;overflow:hidden}
    #inspectionMapWorkspace .inspection-map-panel>.inspection-map-canvas{
        flex:1 1 auto;height:auto!important;min-height:0!important;max-height:none!important;
        padding:4px!important;display:flex;align-items:flex-start;justify-content:center;
        position:relative;
    }
    /* Keep zoom controls floating over the map area without taking layout space. */
    #inspectionMapWorkspace .inspection-map-zoom-tools{
        position:absolute!important;top:6px!important;right:6px!important;
        z-index:20;margin:0!important;pointer-events:auto;
    }
    /* Start the floor plan at the top edge instead of vertically centering it. */
    #inspectionMapWorkspace .inspection-map-pdf-stage{
        flex:0 0 auto;align-self:center;min-width:0!important;max-width:none!important;max-height:none!important;
        margin-left:auto!important;margin-right:auto!important;
    }
    #inspectionMapWorkspace .inspection-map-pdf-stage canvas,
    #inspectionMapWorkspace .inspection-map-pdf-stage img{
        max-width:none!important;max-height:none!important;object-fit:contain;
    }
    #inspectionMapWorkspace .inspection-map-content>#inspectionPointList{
        align-self:stretch;width:100%;height:min(72vh,760px);min-height:0;max-height:min(72vh,760px);padding:.5rem;
        overflow-x:hidden;overflow-y:auto!important;overscroll-behavior:contain;
        scroll-behavior:smooth
    }
    #inspectionMapStickyStack>#inspectionMapSummaryHost{flex:0 0 auto;max-height:none;overflow:visible;padding-top:.25rem!important;padding-bottom:.35rem!important}
    #inspectionMapWorkspace>.d-flex.justify-content-end{flex:0 0 auto;padding:.35rem .55rem!important}
    @media(max-width:767.98px){
        #inspectionMapWorkspace{height:calc(100dvh - 142px);min-height:0}
        #inspectionMapStickyStack>.inspection-map-toolbar{min-height:44px;padding:.3rem .45rem}
        #inspectionMapStickyStack>.inspection-map-summary{min-height:46px}
        #inspectionMapWorkspace>.inspection-map-content{grid-template-columns:minmax(0,1fr);min-height:0}
        #inspectionMapWorkspace .inspection-map-panel>.inspection-map-canvas{
            height:100%!important;min-height:0!important;max-height:none!important;padding:2px!important
        }
        #inspectionMapWorkspace .inspection-map-content>#inspectionPointList{display:none!important}
        #inspectionPointListModal .modal-body{padding:.65rem;min-height:0}
        #inspectionPointListModal #inspectionPointList{
            display:block!important;width:100%;height:auto;min-height:0;max-height:calc(100dvh - 220px);
            overflow-y:auto;overflow-x:hidden;padding:.45rem;background:transparent;
        }
        #inspectionPointListModal .inspection-point-list-tools{top:0}
        #inspectionMapWorkspace .inspection-map-pdf-stage{max-width:none!important;max-height:none!important}
    }

    #inspectionMapWorkspace.inspection-dynamic-list-mode{height:calc(100dvh - 148px);min-height:420px}
    #inspectionMapWorkspace.inspection-dynamic-list-mode .inspection-map-content{display:block!important;overflow-y:auto}
    #inspectionMapWorkspace.inspection-dynamic-list-mode .inspection-map-content>#inspectionPointList{display:block!important;width:100%;height:auto;min-height:180px;max-height:none;overflow:visible;padding:.6rem}
    #inspectionMapWorkspace.inspection-dynamic-list-mode .inspection-point-list-entry{border:1px solid var(--bs-border-color);border-radius:.65rem;padding:.45rem;margin-bottom:.45rem;background:var(--bs-body-bg)}
    #inspectionDynamicPointEntry{background:var(--bs-body-bg)}
    @media(max-width:767.98px){
        #inspectionMapWorkspace.inspection-dynamic-list-mode{height:calc(100dvh - 142px);min-height:0}
        #inspectionMapWorkspace.inspection-dynamic-list-mode .inspection-map-content{height:100%;overflow-y:auto}
        #inspectionMapWorkspace.inspection-dynamic-list-mode .inspection-map-content>#inspectionPointList{display:block!important;max-height:none;padding:.5rem}
    }
    .inspection-map-svg-overlay{position:absolute;inset:0;width:100%;height:100%;overflow:visible;pointer-events:none}
    .inspection-map-svg-path{pointer-events:visiblePainted;cursor:pointer;stroke-linejoin:round;stroke-linecap:round}
    .inspection-map-svg-path.pending{fill:rgba(100,116,139,.16);stroke:#64748b}
    .inspection-map-svg-path.done{fill:rgba(25,135,84,.16);stroke:#198754}
    .inspection-map-svg-path.abnormal{fill:rgba(220,53,69,.18);stroke:#dc3545}
    .inspection-map-svg-path.incomplete{fill:rgba(255,193,7,.22);stroke:#b8860b}
    .inspection-map-svg-path.selected{stroke-width:1.8!important;filter:drop-shadow(0 0 2px rgba(13,110,253,.75))}

.inspection-map-option-summary-host{width:100%;overflow:visible;padding:.15rem 0 .25rem;scrollbar-width:thin}
.inspection-map-global-summary{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:.35rem;margin-bottom:.45rem}
.inspection-map-global-stat{min-width:0;padding:.35rem .4rem;border:1px solid var(--bs-border-color);border-radius:.5rem;background:var(--bs-secondary-bg);text-align:center}
.inspection-map-global-stat strong{display:block;font-size:.9rem;line-height:1.1;color:var(--bs-body-color)}
.inspection-map-global-stat span{display:block;margin-top:.12rem;font-size:.62rem;line-height:1.15;color:var(--bs-secondary-color);white-space:nowrap}
.inspection-map-global-stat-action{display:block;width:100%;font:inherit;color:inherit;border:1px solid var(--bs-border-color);cursor:pointer}
.inspection-map-global-stat-action:hover,.inspection-map-global-stat-action:focus-visible{border-color:var(--bs-primary);background:var(--bs-primary-bg-subtle);outline:0}
.inspection-lightning-workflow .card-body{min-width:0}
.inspection-lightning-workflow .card{min-width:0}
.inspection-map-option-summary{display:flex;flex-wrap:wrap;gap:.35rem;align-items:stretch;min-width:0}
.inspection-map-option-summary-card{min-width:0;max-width:none;width:100%;padding:.4rem .5rem;border:1px solid var(--bs-border-color);border-radius:.55rem;background:var(--bs-body-bg)}
.inspection-map-option-chip-row{display:flex;flex-wrap:wrap;gap:.3rem}
.inspection-map-option-chip{display:inline-flex;align-items:center;gap:.3rem;padding:.2rem .45rem;border-radius:999px;background:var(--bs-secondary-bg);font-size:.7rem;line-height:1.1;white-space:nowrap}
.inspection-map-option-chip strong{font-size:.76rem}
@media(max-width:767.98px){
    #inspectionMapStickyStack>#inspectionMapSummaryHost{max-height:none!important;overflow:visible!important}
    .inspection-map-global-summary{gap:.25rem;margin-bottom:.3rem}
    .inspection-map-global-stat{padding:.28rem .25rem}
    .inspection-map-option-summary-card{padding:.32rem .4rem}
}
.inspection-map-picker{background:var(--bs-body-bg);border-bottom:1px solid var(--bs-border-color)}
.inspection-map-picker-heading h5{font-size:1.05rem}
.inspection-map-choice-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(220px,1fr));gap:.75rem}
.inspection-map-choice-card{display:flex;flex-direction:column;gap:.45rem;min-height:150px;padding:1rem;text-align:left;border:1px solid var(--bs-border-color);border-radius:.8rem;background:var(--bs-body-bg);color:var(--bs-body-color);box-shadow:0 2px 8px rgba(15,23,42,.05);transition:transform .15s ease,border-color .15s ease,box-shadow .15s ease}
.inspection-map-choice-card:hover,.inspection-map-choice-card:focus{border-color:var(--bs-primary);box-shadow:0 8px 22px rgba(15,23,42,.10);transform:translateY(-2px);outline:0}
.inspection-map-choice-icon{display:flex;align-items:center;justify-content:center;width:38px;height:38px;border-radius:.65rem;background:var(--bs-primary-bg-subtle);color:var(--bs-primary);font-size:1.15rem}
.inspection-map-choice-title{font-weight:800;font-size:.95rem;line-height:1.25}
.inspection-map-choice-code{font-size:.68rem;color:var(--bs-secondary-color);letter-spacing:.035em}
.inspection-map-choice-description{font-size:.76rem;color:var(--bs-secondary-color);line-height:1.4;flex:1}
.inspection-map-choice-meta{display:flex;align-items:center;justify-content:space-between;gap:.5rem;padding-top:.45rem;border-top:1px solid var(--bs-border-color);font-size:.7rem;color:var(--bs-secondary-color)}
.inspection-map-choice-arrow{margin-left:auto;color:var(--bs-primary)}
@media(max-width:575.98px){.inspection-map-choice-grid{grid-template-columns:repeat(2,minmax(0,1fr));gap:.5rem}.inspection-map-choice-card{min-height:145px;padding:.75rem}.inspection-map-choice-title{font-size:.85rem}.inspection-map-choice-description{font-size:.7rem}}
@media(max-width:360px){.inspection-map-choice-grid{grid-template-columns:1fr}}


    /* Compact inspection map selector: keep the map as the visual priority. */
    .inspection-map-picker{padding:.55rem .7rem!important}
    .inspection-map-picker-heading{margin-bottom:.4rem!important}
    .inspection-map-picker-heading .inspection-map-eyebrow{font-size:.58rem}
    .inspection-map-picker-heading .small{font-size:.7rem}
    .inspection-map-choice-grid{grid-template-columns:repeat(auto-fit,minmax(min(100%,190px),1fr));gap:.4rem}
    .inspection-map-choice-card{min-height:0;padding:.45rem .55rem;gap:.16rem;border-radius:.55rem;box-shadow:none;transition:border-color .12s ease,background-color .12s ease}
    .inspection-map-choice-card:hover,.inspection-map-choice-card:focus{transform:none;box-shadow:0 2px 7px rgba(15,23,42,.08)}
    .inspection-map-choice-icon{width:25px;height:25px;border-radius:.4rem;font-size:.82rem}
    .inspection-map-choice-title{font-size:.78rem;line-height:1.15}
    .inspection-map-choice-code{font-size:.61rem;line-height:1.1}
    .inspection-map-choice-description{font-size:.65rem;line-height:1.2;display:-webkit-box;-webkit-line-clamp:1;-webkit-box-orient:vertical;overflow:hidden}
    .inspection-map-choice-meta{padding-top:.2rem;margin-top:.08rem;gap:.25rem;font-size:.58rem;line-height:1.15}
    @media(max-width:575.98px){
        .inspection-map-choice-grid{grid-template-columns:repeat(2,minmax(0,1fr));gap:.35rem}
        .inspection-map-choice-card{padding:.4rem .45rem}
        .inspection-map-choice-title{font-size:.73rem}
        .inspection-map-choice-meta{font-size:.54rem}
    }


    /* Inspection editor header and compact map selector */
    .inspection-form-header{padding:.35rem .55rem;border:1px solid var(--bs-border-color);border-radius:.55rem;background:var(--bs-body-bg)}
    .inspection-entry-header-actions{margin-left:auto}
    .inspection-entry-heading{font-size:.76rem;line-height:1.15;white-space:nowrap}
    .inspection-entry-heading .inspection-muted{font-size:.66rem}
    .inspection-form-header #inspectionFormTitle{font-size:.95rem;max-width:min(42vw,420px)}
    .inspection-map-picker{padding:.35rem .5rem!important}
    .inspection-map-picker-heading{display:none}
    .inspection-map-choice-grid{grid-template-columns:repeat(auto-fill,minmax(min(100%,205px),230px));gap:.35rem;justify-content:start}
    .inspection-map-choice-card{display:grid;grid-template-columns:25px minmax(0,1fr);grid-template-rows:auto auto;column-gap:.4rem;row-gap:.08rem;align-items:center;min-height:0;height:52px;padding:.35rem .45rem;border-radius:.5rem;box-shadow:none}
    .inspection-map-choice-card:hover,.inspection-map-choice-card:focus{transform:none;box-shadow:0 2px 6px rgba(15,23,42,.08)}
    .inspection-map-choice-icon{grid-column:1;grid-row:1/3;width:23px;height:23px;font-size:.78rem}
    .inspection-map-choice-title{grid-column:2;grid-row:1;font-size:.73rem;line-height:1.15;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
    .inspection-map-choice-code{grid-column:2;grid-row:2;font-size:.6rem;line-height:1.1}
    .inspection-map-choice-description,.inspection-map-choice-meta{display:none}
    @media(max-width:575.98px){
        .inspection-form-header{align-items:flex-start!important;padding:.35rem}
        .inspection-form-header #inspectionFormTitle{max-width:38vw;font-size:.82rem}
        .inspection-entry-heading{font-size:.68rem}
        .inspection-entry-heading .inspection-muted{font-size:.58rem}
        .inspection-entry-header-actions{gap:.3rem!important}
        .inspection-entry-header-actions .btn{font-size:.68rem;padding:.22rem .4rem}
        .inspection-map-choice-grid{grid-template-columns:repeat(2,minmax(0,1fr));gap:.3rem}
        .inspection-map-choice-card{height:48px;padding:.3rem}
        .inspection-map-choice-title{font-size:.67rem}
        .inspection-map-choice-code{font-size:.55rem}
    }


    /* Phone-first compact controls: keep the floor plan, not its chrome, dominant. */
    @media (max-width: 575.98px) {
        #inspectionMapStickyStack > .inspection-map-toolbar {
            display: flex;
            align-items: center;
            gap: .35rem;
            padding: .3rem .45rem;
        }
        #inspectionMapWorkspace .inspection-map-title-wrap { flex: 1 1 auto; min-width: 0; }
        #inspectionMapWorkspace .inspection-map-eyebrow { font-size: .55rem; line-height: 1.1; }
        #inspectionMapWorkspace .inspection-map-title { font-size: .78rem; line-height: 1.1; }
        #inspectionMapWorkspace .inspection-map-subtitle { font-size: .58rem; margin-top: .08rem; }
        #inspectionMapWorkspace .inspection-map-actions {
            display: grid;
            grid-template-columns: minmax(0,1fr) 30px minmax(0,1fr);
            flex: 0 0 58%;
            width: 58%;
            gap: .2rem;
        }
        #inspectionMapWorkspace .inspection-map-actions > .btn {
            width: 100%;
            min-width: 0;
            min-height: 28px;
            height: 28px;
            padding: .15rem .2rem;
            font-size: .58rem;
            line-height: 1;
            white-space: nowrap;
            border-radius: .35rem;
        }
        #inspectionMapWorkspace #btnInspectionMapReset {
            grid-column: 2;
            width: 30px;
            padding: .1rem;
        }
        #inspectionMapWorkspace #btnDeleteInspectionBatchDraft {
            grid-column: 3;
        }
        #inspectionMapWorkspace .inspection-map-summary {
            min-height: 34px;
            grid-template-columns: repeat(5,minmax(0,1fr));
        }
        #inspectionMapWorkspace .inspection-map-stat {
            padding: .18rem .08rem;
            font-size: .43rem;
            line-height: 1;
        }
        #inspectionMapWorkspace .inspection-map-stat-value {
            font-size: .78rem;
            line-height: 1;
            margin-bottom: 2px;
        }
        #inspectionMapWorkspace .inspection-map-stat-label {
            min-height: 0;
            font-size: .42rem;
            line-height: 1.05;
        }
        #inspectionMapWorkspace .inspection-map-zoom-tools {
            top: 4px;
            right: 4px;
            gap: 1px;
            padding: 2px;
            border-radius: .4rem;
            box-shadow: 0 1px 4px rgba(0,0,0,.12);
        }
        #inspectionMapWorkspace .inspection-map-zoom-tools .btn {
            width: 25px;
            min-width: 25px;
            height: 25px;
            padding: 0;
            display: inline-flex;
            align-items: center;
            justify-content: center;
            font-size: .68rem;
            border-radius: .3rem;
        }
        #inspectionMapWorkspace .inspection-map-zoom-label {
            min-width: 31px;
            font-size: .58rem;
        }
        #inspectionMapWorkspace .inspection-map-legend {
            gap: .25rem .4rem;
            font-size: .48rem;
            padding: .2rem .3rem;
        }
    }


    /* Keep the mobile map hint above the legend so it stays inside the S25 viewport. */
    @media (max-width: 575.98px) {
        .inspection-map-panel > .inspection-map-canvas { order: 0; }
        .inspection-map-panel > .inspection-map-hint {
            order: 1;
            align-self: flex-start;
            margin: 0 0 .1rem;
            padding: .32rem .48rem;
            font-size: .6rem;
            line-height: 1.25;
        }
        .inspection-map-panel > .inspection-map-legend { order: 2; }
    }


    /* Final mobile layout correction: keep compact controls, but never squeeze text out of buttons. */
    @media (max-width: 575.98px) {
        .inspection-form-header {
            flex-wrap: nowrap !important;
            align-items: center !important;
            gap: .25rem !important;
            padding: .3rem !important;
            overflow: hidden;
        }
        .inspection-form-header > .d-flex:first-child {
            flex: 1 1 auto;
            min-width: 0;
            gap: .25rem !important;
        }
        .inspection-form-header #inspectionFormTitle {
            flex: 1 1 auto;
            min-width: 0;
            max-width: none !important;
            font-size: .78rem !important;
            overflow: hidden;
            text-overflow: ellipsis;
            white-space: nowrap;
        }
        .inspection-form-header #btnInspectionFormInfo {
            flex: 0 0 27px;
            width: 27px;
            height: 27px;
            padding: 0 !important;
            display: inline-flex;
            align-items: center;
            justify-content: center;
        }
        .inspection-entry-header-actions {
            flex: 0 1 auto;
            min-width: 0;
            margin-left: auto !important;
            gap: .2rem !important;
            flex-wrap: nowrap !important;
        }
        .inspection-entry-heading {
            flex: 0 1 92px;
            min-width: 0;
            max-width: 92px;
            overflow: hidden;
            font-size: .62rem !important;
            line-height: 1.1;
        }
        .inspection-entry-heading .inspection-muted {
            font-size: .52rem !important;
            overflow: hidden;
            text-overflow: ellipsis;
            white-space: nowrap;
        }
        .inspection-entry-header-actions .btn {
            flex: 0 0 auto;
            width: auto !important;
            min-width: 0 !important;
            min-height: 27px;
            height: 27px;
            padding: .2rem .35rem !important;
            font-size: .6rem !important;
            line-height: 1;
            white-space: nowrap !important;
        }

        #inspectionMapStickyStack > .inspection-map-toolbar {
            display: flex !important;
            flex-wrap: nowrap !important;
            align-items: center;
            gap: .3rem;
            padding: .3rem .4rem;
        }
        #inspectionMapWorkspace .inspection-map-title-wrap {
            flex: 1 1 auto;
            min-width: 0;
        }
        #inspectionMapWorkspace .inspection-map-title {
            font-size: .76rem;
            line-height: 1.1;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }
        #inspectionMapWorkspace .inspection-map-subtitle {
            font-size: .55rem;
            line-height: 1.1;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }
        #inspectionMapWorkspace .inspection-map-actions {
            display: flex !important;
            flex: 0 0 auto !important;
            width: auto !important;
            min-width: 0;
            flex-wrap: nowrap !important;
            align-items: center;
            gap: .2rem !important;
        }
        /* Keep the point navigator reachable on phones; use a compact icon button
           so it cannot be pushed outside the toolbar by the other map actions. */
        #inspectionMapWorkspace #btnInspectionPointNavigator {
            display: inline-flex !important;
            align-items: center;
            justify-content: center;
            width: 30px !important;
            min-width: 30px !important;
            padding: .1rem !important;
        }
        #inspectionMapWorkspace #btnInspectionPointNavigator .inspection-point-navigator-button-label {
            display: none !important;
        }
        #inspectionMapWorkspace .inspection-map-actions > .btn {
            flex: 0 0 auto !important;
            width: auto !important;
            min-width: 0 !important;
            min-height: 28px;
            height: 28px;
            padding: .15rem .32rem !important;
            font-size: .58rem !important;
            line-height: 1;
            white-space: nowrap !important;
        }
        #inspectionMapWorkspace #btnInspectionNextPending {
            width: 76px !important;
        }
        #inspectionMapWorkspace #btnInspectionMapReset {
            width: 30px !important;
            min-width: 30px !important;
            padding: .1rem !important;
        }
        #inspectionMapWorkspace #btnDeleteInspectionBatchDraft {
            width: 101px !important;
        }
        #inspectionMapWorkspace .inspection-map-actions .bi {
            font-size: .68rem;
            margin-right: .12rem !important;
        }

        #inspectionMapWorkspace .inspection-map-summary {
            min-height: 48px;
            grid-template-columns: repeat(5, minmax(0, 1fr));
        }
        #inspectionMapWorkspace .inspection-map-stat {
            min-width: 0;
            padding: .3rem .12rem;
            font-size: .5rem;
            line-height: 1.05;
            display: flex;
            flex-direction: column;
            justify-content: center;
            align-items: center;
        }
        #inspectionMapWorkspace .inspection-map-stat-value {
            font-size: .86rem;
            line-height: 1;
            margin-bottom: .18rem;
        }
        #inspectionMapWorkspace .inspection-map-stat-label {
            min-height: 1.1em;
            font-size: .5rem;
            line-height: 1.05;
            white-space: normal;
            overflow-wrap: anywhere;
        }

        #inspectionMapWorkspace .inspection-map-legend {
            top: 6px !important;
            bottom: auto !important;
            left: 6px;
            right: auto;
            max-width: calc(100% - 12px);
            gap: .25rem .4rem;
            font-size: .52rem;
            line-height: 1.1;
            padding: .25rem .35rem;
        }
    }

    @media (max-width: 360px) {
        #inspectionMapWorkspace #btnInspectionNextPending { width: 72px !important; }
        #inspectionMapWorkspace #btnDeleteInspectionBatchDraft { width: 96px !important; }
        #inspectionMapWorkspace .inspection-map-actions > .btn { font-size: .55rem !important; }
        .inspection-entry-heading { flex-basis: 78px; max-width: 78px; }
        .inspection-entry-header-actions .btn { font-size: .57rem !important; padding-left: .28rem !important; padding-right: .28rem !important; }
    }

    /* Map tab mobile corrections: keep Navigator visible and remove the sticky-header offset. */
    @media (max-width: 767.98px) {
        body.inspection-map-mobile-active #contentbody #inspectionEditorStickyHeader {
            position: static !important;
            top: auto !important;
            margin-top: 0 !important;
            margin-bottom: 0 !important;
            padding-top: 0 !important;
            padding-bottom: 0 !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace {
            margin-top: 0 !important;
        }
    }
    @media (max-width: 575.98px) {
        body.inspection-map-mobile-active #contentbody #inspectionMapStickyStack > .inspection-map-toolbar {
            display: flex !important;
            flex-direction: column !important;
            align-items: stretch !important;
            gap: .35rem !important;
            padding: .35rem .45rem !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-toolbar .inspection-map-title-wrap {
            flex: 0 0 auto !important;
            width: 100% !important;
            max-width: none !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-toolbar .inspection-map-actions {
            display: flex !important;
            flex: 0 0 auto !important;
            flex-wrap: wrap !important;
            justify-content: flex-start !important;
            align-items: center !important;
            width: 100% !important;
            min-width: 0 !important;
            overflow: visible !important;
            gap: .3rem !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-actions #btnInspectionPointNavigator {
            display: inline-flex !important;
            visibility: visible !important;
            opacity: 1 !important;
            position: relative !important;
            flex: 0 0 auto !important;
            align-items: center !important;
            justify-content: center !important;
            width: 36px !important;
            min-width: 36px !important;
            max-width: 36px !important;
            height: 30px !important;
            min-height: 30px !important;
            padding: .15rem !important;
            order: 0 !important;
            font-size: .8rem !important;
            line-height: 1 !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-actions #btnInspectionPointNavigator .bi {
            display: inline-block !important;
            margin: 0 !important;
            font-size: .9rem !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-actions #btnInspectionPointNavigator .inspection-point-navigator-button-label {
            display: none !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-actions > .btn {
            flex: 0 0 auto !important;
        }
    }

    /* Explicit MAP-tab state: remove sticky offset and reserve a visible toolbar row for Navigator. */
    @media (max-width: 767.98px) {
        body.inspection-map-tab-active #inspectionEditorStickyHeader {
            position: static !important;
            top: auto !important;
            margin: 0 !important;
            padding: 0 !important;
            transform: none !important;
        }
        body.inspection-map-tab-active #inspectionMapWorkspace {
            margin-top: 0 !important;
        }
    }
    @media (max-width: 575.98px) {
        body.inspection-map-tab-active #inspectionMapStickyStack > .inspection-map-toolbar {
            display: flex !important;
            flex-direction: column !important;
            align-items: stretch !important;
            justify-content: flex-start !important;
            flex-wrap: nowrap !important;
            gap: .3rem !important;
            padding: .35rem .45rem !important;
        }
        body.inspection-map-tab-active #inspectionMapWorkspace .inspection-map-title-wrap {
            display: block !important;
            flex: 0 0 auto !important;
            width: 100% !important;
            max-width: none !important;
        }
        body.inspection-map-tab-active #inspectionMapWorkspace .inspection-map-actions {
            display: flex !important;
            flex: 0 0 auto !important;
            flex-wrap: wrap !important;
            justify-content: flex-start !important;
            width: 100% !important;
            min-width: 0 !important;
            overflow: visible !important;
            gap: .3rem !important;
        }
        body.inspection-map-tab-active #inspectionMapWorkspace #btnInspectionPointNavigator {
            display: inline-flex !important;
            visibility: visible !important;
            opacity: 1 !important;
            flex: 0 0 38px !important;
            width: 38px !important;
            min-width: 38px !important;
            max-width: 38px !important;
            height: 32px !important;
            min-height: 32px !important;
            align-items: center !important;
            justify-content: center !important;
            padding: 0 !important;
            margin: 0 !important;
            order: -1 !important;
            position: static !important;
        }
        body.inspection-map-tab-active #inspectionMapWorkspace #btnInspectionPointNavigator .bi {
            display: inline-block !important;
            margin: 0 !important;
            font-size: 1rem !important;
        }
        body.inspection-map-tab-active #inspectionMapWorkspace #btnInspectionPointNavigator .inspection-point-navigator-button-label {
            display: none !important;
        }
    }

    /* Phone full-height Batch/Lightning map workspace: keep Submit Batch visible. */
    @media (max-width: 767.98px) {
        body.inspection-map-mobile-active #pageStickyBar {
            display: none !important;
        }
        body.inspection-map-mobile-active #contentbody {
            display: flex;
            flex-direction: column;
            height: calc(100dvh - 44px);
            min-height: 0;
            flex: 1 1 auto;
            overflow: hidden;
            padding: .2rem .35rem 0 !important;
        }
        body.inspection-map-mobile-active #contentbody > .master-footer {
            display: none !important;
        }
        /* The ContentPlaceHolder wrapper must also stretch; otherwise the editor
           is trapped at its normal document-flow height instead of the viewport. */
        body.inspection-map-mobile-active #contentbody > .container-fluid.px-2.px-md-3.pb-4 {
            display: flex;
            flex: 1 1 0%;
            flex-direction: column;
            width: 100%;
            height: 100%;
            min-height: 0;
            overflow: hidden;
            padding-bottom: 0 !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionInputPanel {
            display: flex;
            flex: 1 1 0%;
            height: 100%;
            min-height: 0;
            flex-direction: column;
            overflow: hidden;
        }
        body.inspection-map-mobile-active #contentbody #inspectionEditorStickyHeader {
            flex: 0 0 auto;
            margin-top: 0 !important;
            margin-bottom: .08rem !important;
            padding-top: 0 !important;
            padding-bottom: .08rem !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionEditorStickyHeader > .inspection-form-header {
            margin-top: 0 !important;
            margin-bottom: .12rem !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace {
            display: flex;
            flex: 1 1 0;
            height: auto !important;
            min-height: 0 !important;
            margin-bottom: 0 !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace > .inspection-lightning-schedule-tabs,
        body.inspection-map-mobile-active #contentbody #inspectionMapStickyStack > .inspection-map-toolbar,
        body.inspection-map-mobile-active #contentbody #inspectionMapStickyStack > .inspection-map-summary,
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace > #inspectionMapSelectWrap,
        body.inspection-map-mobile-active #contentbody #inspectionMapStickyStack > #inspectionMapSummaryHost,
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace > #inspectionMapSubmitBar {
            flex: 0 0 auto;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace > .inspection-map-content:not(.d-none) {
            display: grid;
            flex: 1 1 0;
            min-height: 0;
            height: 100%;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-panel {
            display: flex;
            flex-direction: column;
            height: 100%;
            min-height: 0;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-panel > .inspection-map-canvas {
            display: flex;
            flex: 1 1 auto;
            height: 100% !important;
            min-height: 220px !important;
            max-height: none !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace > #inspectionMapSubmitBar {
            padding: .35rem .5rem calc(.35rem + env(safe-area-inset-bottom)) !important;
        }
        body.inspection-map-mobile-active #contentbody #btnSubmitInspectionBatch {
            min-height: 40px;
            padding: .45rem 1rem;
        }
    }


    /* Keep the status legend fully visible below the map on narrow screens. */
    @media (max-width: 767.98px) {
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-panel {
            min-height: 0;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-panel > .inspection-map-canvas {
            flex: 1 1 0 !important;
            height: auto !important;
            min-height: 180px !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-panel > .inspection-map-legend {
            position: static !important;
            inset: auto !important;
            display: flex;
            flex: 0 0 auto;
            flex-wrap: wrap;
            gap: .3rem .55rem;
            max-width: 100%;
            margin: .15rem 0 0;
            padding: .35rem .45rem;
            font-size: .62rem;
            line-height: 1.25;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-panel > .inspection-map-hint {
            display: none !important;
        }
    }


    /* Compact multi-map selector and lock the phone workspace to the viewport. */
    @media (max-width: 767.98px) {
        body.inspection-map-mobile-active {
            height: 100dvh !important;
            overflow: hidden !important;
        }
        body.inspection-map-mobile-active #contentbody {
            box-sizing: border-box !important;
            height: calc(100dvh - 44px) !important;
            max-height: calc(100dvh - 44px) !important;
            overflow: hidden !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace {
            box-sizing: border-box !important;
            min-height: 0 !important;
            overflow: hidden !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapStickyStack > #inspectionMapPicker {
            flex: 0 0 auto !important;
            width: 100%;
            max-height: 58px;
            min-height: 0;
            padding: .2rem .4rem !important;
            overflow: hidden;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapStickyStack > #inspectionMapPicker .inspection-map-choice-grid {
            display: flex !important;
            flex-wrap: nowrap !important;
            justify-content: flex-start !important;
            gap: .3rem !important;
            width: 100%;
            max-width: 100%;
            overflow-x: auto !important;
            overflow-y: hidden !important;
            padding: 0 0 .15rem;
            scrollbar-width: thin;
            -webkit-overflow-scrolling: touch;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-choice-card {
            display: flex !important;
            flex: 0 0 116px !important;
            align-items: center;
            justify-content: center;
            width: 116px !important;
            min-width: 116px !important;
            max-width: 116px !important;
            height: 38px !important;
            min-height: 38px !important;
            max-height: 38px !important;
            padding: .25rem .4rem !important;
            overflow: hidden;
            border-radius: .45rem;
            box-shadow: none !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-choice-title {
            display: block;
            width: 100%;
            font-size: .66rem !important;
            line-height: 1.15;
            text-align: center;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-option-summary-host > .small {
            font-size: .68rem;
            line-height: 1.15;
            margin-bottom: .35rem !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-global-stat strong {
            font-size: .82rem;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-global-stat span {
            font-size: .58rem;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-option-summary {
            flex-wrap: wrap;
            gap: .25rem;
            overflow: visible;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-option-summary-card {
            flex: 1 1 100%;
            min-width: 0;
            max-width: 100%;
            padding: .25rem .35rem;
            border-radius: .4rem;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-option-chip {
            padding: .14rem .32rem;
            font-size: .62rem;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapStickyStack > #inspectionMapSummaryHost {
            flex: 0 1 auto !important;
            max-height: 13dvh !important;
            min-height: 0 !important;
            overflow-y: auto !important;
            overflow-x: hidden !important;
            overscroll-behavior: contain;
            padding: .15rem .45rem !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace > .inspection-map-content:not(.d-none) {
            flex: 1 1 0 !important;
            min-height: 0 !important;
            height: auto !important;
            overflow: hidden !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-panel {
            flex: 1 1 0 !important;
            min-height: 0 !important;
            height: 100% !important;
            overflow: hidden !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-panel > .inspection-map-canvas {
            flex: 1 1 0 !important;
            height: auto !important;
            min-height: 0 !important;
            max-height: none !important;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-panel > .inspection-map-legend {
            position: static !important;
            inset: auto !important;
            flex: 0 0 auto !important;
            display: flex;
            flex-wrap: wrap;
            gap: .25rem .5rem;
            max-width: 100%;
            margin: .1rem 0 0;
            padding: .3rem .4rem;
            font-size: .6rem;
            line-height: 1.2;
        }
        body.inspection-map-mobile-active #contentbody #inspectionMapWorkspace .inspection-map-panel > .inspection-map-hint {
            display: none !important;
        }
    }

    /* Desktop keeps the two-column map + Point List layout. Mobile-only hiding
       is handled by the max-width media rules above. */

    /* Compact map toolbar: template option counts are shown on demand, not in the map layout. */
    .inspection-map-option-info{position:relative;display:flex;align-items:center}
    .inspection-map-option-info>#btnInspectionMapOptionInfo{width:30px;height:30px;padding:0;display:inline-flex;align-items:center;justify-content:center}
    .inspection-map-option-summary-host{
        position:absolute;top:calc(100% + .45rem);right:0;z-index:1080;
        width:min( min(86vw, 360px), 360px );max-height:min(48vh,360px);
        overflow:auto;padding:.65rem;border:1px solid var(--bs-border-color);
        border-radius:.7rem;background:var(--bs-body-bg);
        box-shadow:0 10px 28px rgba(0,0,0,.2)
    }
    .inspection-map-option-summary-host:not(.d-none){display:block!important}
    .inspection-map-option-summary-host .inspection-map-option-summary{display:flex;flex-direction:column;gap:.4rem}
    .inspection-map-option-summary-host .inspection-map-option-summary-card{min-width:0;max-width:none;width:100%}
    @media(max-width:767.98px){
        #inspectionMapStickyStack>.inspection-map-toolbar{min-height:36px!important;padding:.2rem .35rem!important}
        #inspectionMapWorkspace .inspection-map-actions{width:100%;justify-content:flex-end}
        #inspectionMapWorkspace .inspection-map-actions>.btn,
        #inspectionMapWorkspace .inspection-map-actions>.inspection-map-option-info>.btn{
            min-width:30px!important;width:30px!important;height:30px!important;padding:0!important;
            display:inline-flex;align-items:center;justify-content:center;font-size:0!important
        }
        #inspectionMapWorkspace .inspection-map-actions .bi{font-size:.9rem!important;margin:0!important}
        #inspectionMapWorkspace .inspection-map-actions .inspection-map-action-label{display:none!important}
        #inspectionMapWorkspace .inspection-map-option-summary-host{right:0;top:calc(100% + .35rem);width:min(88vw,340px);max-height:42dvh}
    }


    /* Desktop map workspace: constrain the grid track, not just the list child.
       This gives the Point List a real scrollport and reserves a separate row for Submit. */
    @media(min-width:768px){
        #inspectionMapWorkspace:not(.d-none){
            display:flex!important;
            flex-direction:column!important;
        }
        #inspectionMapWorkspace>.inspection-map-content:not(.d-none){
            display:grid!important;
            grid-template-columns:minmax(0,2.2fr) minmax(320px,340px)!important;
            grid-template-rows:minmax(0,1fr)!important;
            flex:1 1 0!important;
            min-height:0!important;
            height:0!important;
            max-height:none!important;
            overflow:hidden!important;
            align-items:stretch!important;
        }
        #inspectionMapWorkspace .inspection-map-content>.inspection-map-panel{
            display:flex!important;
            flex-direction:column!important;
            height:100%!important;
            min-height:0!important;
            max-height:100%!important;
            overflow:hidden!important;
        }
        #inspectionMapWorkspace .inspection-map-content>.inspection-map-panel>.inspection-map-canvas{
            flex:1 1 0!important;
            height:auto!important;
            min-height:0!important;
            max-height:none!important;
        }
        #inspectionMapWorkspace .inspection-map-content>#inspectionPointList{
            display:block!important;
            box-sizing:border-box!important;
            align-self:stretch!important;
            width:100%!important;
            height:100%!important;
            min-height:0!important;
            max-height:100%!important;
            overflow-x:hidden!important;
            overflow-y:auto!important;
            padding:.5rem .5rem 1.5rem!important;
            overscroll-behavior:contain;
            scroll-behavior:smooth;
            scroll-padding-bottom:1rem;
        }
        #inspectionMapWorkspace>#inspectionMapSubmitBar{
            position:relative;
            z-index:3;
            flex:0 0 auto!important;
            min-height:48px;
            background:var(--bs-body-bg);
            box-shadow:0 -2px 8px rgba(0,0,0,.06);
        }
    }
    /* Keep the legend in its own flex row below the floor plan on every viewport. */
    #inspectionMapWorkspace .inspection-map-panel>.inspection-map-legend{
        position:relative!important;
        inset:auto!important;
        z-index:2;
        display:flex!important;
        visibility:visible!important;
        flex:0 0 auto!important;
        flex-shrink:0!important;
        width:100%;
        max-width:100%;
        min-height:28px;
        margin:.15rem 0 0!important;
        align-items:center;
        gap:.3rem .6rem;
        flex-wrap:wrap;
    }
    #inspectionMapWorkspace .inspection-map-panel>.inspection-map-canvas{
        flex:1 1 0!important;
        min-height:0!important;
    }
    @media(max-width:767.98px){
        #inspectionMapWorkspace .inspection-map-panel>.inspection-map-legend{
            flex:0 0 auto!important;
            min-height:26px;
            padding:.3rem .4rem!important;
        }
    }


    /* Keep all three map chrome rows in one sticky stack. Individual sticky
       flex children were being constrained independently by the workspace. */
    #inspectionMapWorkspace{
        height:auto!important;
        max-height:none!important;
        overflow:visible!important;
    }
    body.inspection-map-tab-active #inspectionMapStickyStack{
        position:sticky!important;
        top:0!important;
        z-index:80!important;
        display:flex!important;
        flex:0 0 auto!important;
        flex-direction:column!important;
        align-self:stretch!important;
        width:100%;
        background:var(--bs-body-bg);
        isolation:isolate;
        box-shadow:0 2px 8px rgba(0,0,0,.07);
    }
    body.inspection-map-tab-active #inspectionMapStickyStack > .inspection-map-toolbar,
    body.inspection-map-tab-active #inspectionMapStickyStack > .inspection-map-summary,
    body.inspection-map-tab-active #inspectionMapStickyStack > #inspectionMapPicker,
    body.inspection-map-tab-active #inspectionMapStickyStack > #inspectionMapSummaryHost{
        position:relative!important;
        top:auto!important;
        z-index:auto!important;
        flex:0 0 auto!important;
    }
    @media(max-width:767.98px){
        /* In MAP mode the document is the scrollport. The old phone workspace
           locked #contentbody and every intermediate wrapper to the viewport,
           which prevented sticky positioning from following page scroll. */
        body.inspection-map-tab-active.inspection-map-mobile-active{
            height:auto!important;
            min-height:100dvh!important;
            overflow-x:clip!important;
            overflow-y:auto!important;
        }
        body.inspection-map-tab-active.inspection-map-mobile-active #contentbody{
            height:auto!important;
            max-height:none!important;
            min-height:calc(100dvh - 44px)!important;
            overflow:visible!important;
            flex:0 0 auto!important;
        }
        body.inspection-map-tab-active.inspection-map-mobile-active #contentbody > .container-fluid.px-2.px-md-3.pb-4{
            height:auto!important;
            max-height:none!important;
            min-height:0!important;
            overflow:visible!important;
            flex:0 0 auto!important;
        }
        body.inspection-map-tab-active.inspection-map-mobile-active #contentbody #inspectionInputPanel{
            height:auto!important;
            min-height:0!important;
            overflow:visible!important;
            flex:0 0 auto!important;
        }
        body.inspection-map-tab-active #inspectionMapStickyStack{
            top:0!important;
        }
        /* Match and override the older, more-specific mobile shell rule
           that still sets #inspectionMapWorkspace overflow:hidden. */
        body.inspection-map-tab-active.inspection-map-mobile-active #contentbody #inspectionMapWorkspace{
            height:auto!important;
            min-height:calc(100dvh - 142px)!important;
            max-height:none!important;
            overflow:visible!important;
            flex:0 0 auto!important;
        }
    }
    #inspectionMapPoints{z-index:4;pointer-events:none!important}
    #inspectionMapPoints > .inspection-map-svg-overlay{z-index:1;pointer-events:none!important}
    #inspectionMapPoints > .inspection-map-svg-overlay .inspection-map-svg-path,
    #inspectionMapPoints > .inspection-map-svg-overlay .inspection-map-svg-circle{
        pointer-events:visiblePainted!important;
        cursor:pointer!important;
    }
    #inspectionMapPoints > .inspection-map-svg-overlay .inspection-map-svg-path-hit-area{
        pointer-events:all!important;
        fill:transparent!important;
        stroke:none!important;
        cursor:pointer!important;
    }
    #inspectionMapPoints > .inspection-map-svg-overlay .inspection-map-svg-rect{
        pointer-events:all!important;
        cursor:pointer!important;
    }
    #inspectionMapPoints > .inspection-map-point{
        pointer-events:auto!important;
        z-index:4!important;
    }
    #inspectionPointListModal .modal-body{
        display:flex;
        flex-direction:column;
        min-height:0;
        overflow:hidden;
    }
    #inspectionPointListModal #inspectionPointList{
        display:block!important;
        flex:1 1 auto;
        width:100%;
        height:100%;
        min-height:0;
        max-height:none!important;
        overflow-y:auto!important;
        overflow-x:hidden!important;
        overscroll-behavior:contain;
    }

    /* Mobile map actions: remove the legacy Point List control and normalize
       action-button dimensions after the older per-button width overrides. */
    @media (max-width: 767.98px) {
        #inspectionMapWorkspace #btnInspectionMapPointList {
            display: none !important;
        }
        body.inspection-map-tab-active #inspectionMapWorkspace .inspection-map-actions > #btnInspectionPointNavigator,
        body.inspection-map-tab-active #inspectionMapWorkspace .inspection-map-actions > #btnInspectionNextPending,
        body.inspection-map-tab-active #inspectionMapWorkspace .inspection-map-actions > #btnInspectionMapReset,
        body.inspection-map-tab-active #inspectionMapWorkspace .inspection-map-actions > .inspection-map-option-info,
        body.inspection-map-tab-active #inspectionMapWorkspace .inspection-map-actions > .inspection-map-option-info > #btnInspectionMapOptionInfo,
        body.inspection-map-tab-active #inspectionMapWorkspace .inspection-map-actions > #btnDeleteInspectionBatchDraft {
            flex: 0 0 30px !important;
            width: 30px !important;
            min-width: 30px !important;
            max-width: 30px !important;
            height: 30px !important;
            min-height: 30px !important;
            max-height: 30px !important;
            padding: 0 !important;
            align-items: center !important;
            justify-content: center !important;
        }
        body.inspection-map-tab-active #inspectionMapWorkspace .inspection-map-actions > .inspection-map-option-info {
            display: flex !important;
            align-self: center !important;
        }
        body.inspection-map-tab-active #inspectionMapWorkspace #btnInspectionPointNavigator .bi,
        body.inspection-map-tab-active #inspectionMapWorkspace #btnInspectionMapOptionInfo .bi {
            margin: 0 !important;
            font-size: .9rem !important;
        }
        body.inspection-map-tab-active #inspectionMapWorkspace .inspection-map-option-summary-host {
            position: fixed !important;
            left: 8px;
            right: 8px;
            top: 86px;
            width: auto;
            max-width: 340px;
            max-height: 42dvh;
            z-index: 1090;
        }
        body.inspection-map-tab-active #inspectionMapWorkspace .inspection-map-actions .inspection-map-action-label {
            display: none !important;
        }
    }


    /* Keep the Point Navigator window fixed; only its result list scrolls. */
    #inspectionPointNavigatorModal .inspection-point-navigator-dialog {
        width: min(960px, calc(100vw - 2rem));
        max-width: 960px;
        height: min(88vh, 860px);
        height: min(88dvh, 860px);
        max-height: calc(100vh - 2rem);
        max-height: calc(100dvh - 2rem);
        margin: 1rem auto;
    }
    #inspectionPointNavigatorModal .modal-content {
        display: flex;
        flex-direction: column;
        height: 100%;
        max-height: 100%;
        min-height: 0;
        overflow: hidden;
    }
    #inspectionPointNavigatorModal .modal-header,
    #inspectionPointNavigatorModal .modal-footer {
        flex: 0 0 auto;
    }
    #inspectionPointNavigatorModal .modal-body {
        display: flex;
        flex: 1 1 auto;
        flex-direction: column;
        min-height: 0;
        overflow: hidden;
    }
    #inspectionPointNavigatorModal .modal-body > .row,
    #inspectionPointNavigatorModal #inspectionPointNavigatorSummary {
        flex: 0 0 auto;
    }
    #inspectionPointNavigatorModal #inspectionPointNavigatorList {
        flex: 1 1 auto;
        height: auto;
        min-height: 0;
        max-height: none !important;
        overflow-x: hidden;
        overflow-y: auto;
        overscroll-behavior: contain;
        scrollbar-gutter: stable;
    }
    #inspectionMapWorkspace > #inspectionApprovalWorkflowPanel {
        position: relative;
        z-index: 1;
        display: block;
        flex: 0 0 auto;
        min-width: 0;
        padding: .35rem .5rem .4rem !important;
        margin: .2rem .45rem .35rem !important;
        border-radius: .55rem;
    }
    .inspection-approval-workflow-heading {
        display: flex;
        align-items: center;
        gap: .35rem;
        min-height: 16px;
        margin-bottom: .3rem;
        color: var(--bs-body-color);
        font-size: .66rem;
        font-weight: 800;
        line-height: 1;
        letter-spacing: .035em;
    }
    .inspection-approval-workflow-heading .bi { font-size: .72rem; }
    .inspection-approval-workflow-mode {
        margin-left: auto;
        color: var(--bs-secondary-color);
        font-size: .55rem;
        font-weight: 600;
        letter-spacing: .02em;
    }
    #inspectionApprovalWorkflowPanelDetail {
        position: relative;
        min-width: 0;
        background: var(--bs-body-bg);
    }
    #inspectionApprovalWorkflowPanelDetail .inspection-approval-workflow-strip {
        grid-template-columns: repeat(3, minmax(0, 1fr));
        gap: .6rem;
    }
    #inspectionApprovalWorkflowPanelDetail .inspection-approval-workflow-card .card-body {
        padding: .7rem .8rem !important;
        min-height: 92px;
    }
    #inspectionApprovalWorkflowPanelDetail .inspection-approval-workflow-title {
        font-size: .72rem;
    }
    #inspectionApprovalWorkflowPanelDetail .inspection-approval-workflow-role {
        font-size: .68rem;
        white-space: normal;
    }
    #inspectionApprovalWorkflowPanelDetail .inspection-approval-workflow-person {
        font-size: .72rem;
        white-space: normal;
        overflow-wrap: anywhere;
    }
    #inspectionApprovalWorkflowPanelDetail .inspection-approval-workflow-date {
        font-size: .62rem;
        white-space: normal;
    }
    @media (max-width: 767.98px) {
        #inspectionApprovalWorkflowPanelDetail { padding: .7rem !important; }
        #inspectionApprovalWorkflowPanelDetail .inspection-approval-workflow-strip {
            grid-template-columns: 1fr;
        }
        #inspectionApprovalWorkflowPanelDetail .inspection-approval-workflow-card .card-body {
            min-height: 0;
        }
    }
    .inspection-approval-workflow-strip {
        display: grid;
        grid-template-columns: repeat(4, minmax(0, 1fr));
        gap: .35rem;
        min-width: 0;
    }
    .inspection-approval-workflow-card,
    .inspection-approval-workflow-card .card,
    .inspection-approval-workflow-card .card-body {
        min-width: 0;
    }
    .inspection-approval-workflow-card .card {
        height: 100%;
        border-radius: .45rem;
    }
    .inspection-approval-workflow-card .card-body {
        padding: .38rem .5rem !important;
        line-height: 1.15;
    }
    .inspection-approval-workflow-title {
        overflow: hidden;
        font-size: .64rem;
        font-weight: 800;
        line-height: 1.15;
        text-overflow: ellipsis;
        white-space: nowrap;
    }
    .inspection-approval-workflow-role {
        overflow: hidden;
        margin-top: .08rem;
        color: var(--bs-secondary-color);
        font-size: .58rem;
        line-height: 1.1;
        text-overflow: ellipsis;
        white-space: nowrap;
    }
    .inspection-approval-workflow-status {
        overflow: hidden;
        margin-top: .22rem;
        font-size: .61rem;
        line-height: 1.15;
        text-overflow: ellipsis;
        white-space: nowrap;
    }
    .inspection-approval-workflow-person {
        overflow: hidden;
        margin-top: .22rem;
        font-size: .62rem;
        font-weight: 700;
        line-height: 1.15;
        text-overflow: ellipsis;
        white-space: nowrap;
    }
    .inspection-approval-workflow-date {
        overflow: hidden;
        margin-top: .12rem;
        color: var(--bs-secondary-color);
        font-size: .55rem;
        line-height: 1.1;
        text-overflow: ellipsis;
        white-space: nowrap;
    }
    @media (max-width: 767.98px) {
        #inspectionMapWorkspace > #inspectionApprovalWorkflowPanel {
            padding: .3rem .4rem .35rem !important;
            margin: .15rem .35rem .25rem !important;
        }
        .inspection-approval-workflow-heading {
            min-height: 14px;
            margin-bottom: .22rem;
            font-size: .62rem;
        }
        .inspection-approval-workflow-strip {
            display: flex;
            flex-wrap: nowrap;
            gap: .3rem;
            overflow-x: auto;
            overflow-y: hidden;
            padding-bottom: .12rem;
            scrollbar-width: thin;
            scroll-snap-type: x proximity;
            -webkit-overflow-scrolling: touch;
        }
        .inspection-approval-workflow-card {
            flex: 0 0 158px;
            width: 158px;
            scroll-snap-align: start;
        }
        .inspection-approval-workflow-card .card-body {
            padding: .34rem .42rem !important;
        }
    }
    @media (max-width: 767.98px) {
        #inspectionPointNavigatorModal .inspection-point-navigator-dialog {
            width: calc(100vw - 1rem);
            max-width: none;
            height: calc(100vh - 1rem);
            height: calc(100dvh - 1rem);
            max-height: calc(100vh - 1rem);
            max-height: calc(100dvh - 1rem);
            margin: .5rem auto;
        }
        #inspectionPointNavigatorModal .modal-header {
            padding: .65rem .8rem;
        }
        #inspectionPointNavigatorModal .modal-body {
            padding: .65rem .75rem;
        }
        #inspectionPointNavigatorModal .modal-footer {
            padding: .5rem .75rem;
        }
        #inspectionPointNavigatorModal .modal-body > .row {
            margin-bottom: .55rem !important;
        }
    }
    @media (max-width: 380px) {
        #inspectionPointNavigatorModal .modal-body {
            padding: .5rem;
        }
        #inspectionPointNavigatorModal .modal-body > .row {
            --bs-gutter-x: .5rem;
            --bs-gutter-y: .4rem;
        }
    }


    /* Schedule tabs and map actions share one row; toolbar remains present for BATCH too. */
    #inspectionMapStickyStack > #inspectionMapScheduleToolbarRow{
        display:flex;align-items:center;justify-content:flex-end;gap:.55rem;
        flex:0 0 auto;min-width:0;padding:.3rem .5rem;
        border-bottom:1px solid var(--bs-border-color);background:var(--bs-tertiary-bg);
    }
    #inspectionMapScheduleToolbarRow > #inspectionLightningScheduleTabs{
        display:flex;flex:1 1 auto;min-width:0;max-width:100%;
        flex-wrap:nowrap;gap:.3rem;overflow-x:auto;overflow-y:hidden;
        margin:0!important;padding:0;border:0;scrollbar-width:thin;
    }
    #inspectionMapScheduleToolbarRow > .inspection-map-toolbar{
        display:flex;flex:0 0 auto;align-items:center;justify-content:flex-end;
        min-width:0;min-height:0!important;padding:0!important;
        border:0;background:transparent;
    }
    #inspectionMapScheduleToolbarRow .inspection-map-actions{
        display:flex;flex:0 0 auto;flex-wrap:nowrap;align-items:center;
        justify-content:flex-end;gap:.25rem;width:auto!important;
    }
    #inspectionMapScheduleToolbarRow .inspection-map-option-info{position:relative;flex:0 0 auto}
    #inspectionMapScheduleToolbarRow .inspection-map-actions>.btn,
    #inspectionMapScheduleToolbarRow .inspection-map-actions>.inspection-map-option-info>.btn{white-space:nowrap}

    /* Map selector uses compact one-tap buttons, not checklist-style toggle tiles. */
    #inspectionMapPicker{padding:.35rem .55rem!important}
    #inspectionMapPicker .inspection-map-picker-heading{display:flex;align-items:baseline;gap:.4rem;margin:0 0 .3rem!important}
    #inspectionMapPicker .inspection-map-picker-heading .inspection-map-eyebrow{font-size:.56rem;line-height:1}
    #inspectionMapPicker .inspection-map-picker-heading .small{font-size:.64rem;line-height:1}
    #inspectionMapPicker .inspection-map-choice-grid{
        display:flex!important;flex-wrap:wrap;align-items:center;gap:.3rem;
        min-width:0;overflow:visible;
    }
    #inspectionMapPicker .inspection-map-choice-card{
        display:inline-flex!important;flex:0 0 auto;align-items:center;justify-content:center;
        width:auto!important;min-width:0;height:30px;min-height:30px;
        padding:.22rem .55rem!important;gap:.28rem;border:1px solid var(--bs-border-color);
        border-radius:.45rem;background:var(--bs-body-bg);box-shadow:none!important;
        color:var(--bs-body-color);font-size:.69rem;font-weight:600;line-height:1;
        text-align:center;white-space:nowrap;transform:none!important;
    }
    #inspectionMapPicker .inspection-map-choice-card:hover,
    #inspectionMapPicker .inspection-map-choice-card:focus-visible{
        border-color:var(--bs-primary);background:var(--bs-primary-bg-subtle);outline:0;
    }
    #inspectionMapPicker .inspection-map-choice-card.selected{
        border-color:var(--bs-primary);background:var(--bs-primary-bg-subtle);
        color:var(--bs-primary);box-shadow:inset 0 0 0 1px var(--bs-primary)!important;
    }
    #inspectionMapPicker .inspection-map-choice-title{font-size:.69rem;font-weight:650;line-height:1}
    #inspectionMapPicker .inspection-map-choice-card .bi{font-size:.72rem;line-height:1}

    /* The info popover is the sole map-total summary. It covers every map,
       while every status is resolved against the currently active schedule. */
    .inspection-map-option-summary-host{width:min(360px,calc(100vw - 1.5rem));max-width:360px}
    .inspection-map-global-summary{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:.3rem;margin:.35rem 0}
    .inspection-map-global-stat{min-width:0;padding:.3rem .4rem;border:1px solid var(--bs-border-color);border-radius:.45rem;background:var(--bs-secondary-bg);text-align:center}
    .inspection-map-global-stat strong{display:block;font-size:.86rem;line-height:1.05;color:var(--bs-body-color)}
    .inspection-map-global-stat span{display:block;margin-top:.1rem;font-size:.61rem;line-height:1.1;color:var(--bs-secondary-color);white-space:nowrap}
    .inspection-map-global-stat-action{display:block;width:100%;font:inherit;color:inherit;border:1px solid var(--bs-border-color);cursor:pointer}
    .inspection-map-global-stat-action:hover,.inspection-map-global-stat-action:focus-visible{border-color:var(--bs-primary);background:var(--bs-primary-bg-subtle);outline:0}
    .inspection-map-option-summary{display:flex;flex-wrap:wrap;gap:.3rem;align-items:center;min-width:0}
    .inspection-map-option-summary-card{width:100%;padding:.25rem .35rem;border:1px solid var(--bs-border-color);border-radius:.45rem;background:var(--bs-body-bg)}
    .inspection-map-option-chip-row{display:flex;flex-wrap:wrap;gap:.25rem}
    .inspection-map-option-chip{display:inline-flex;align-items:center;gap:.25rem;padding:.16rem .38rem;border-radius:999px;background:var(--bs-secondary-bg);font-size:.65rem;line-height:1.1;white-space:nowrap}
    .inspection-map-option-chip strong{font-size:.7rem}

    @media(max-width:767.98px){
        #inspectionMapStickyStack > #inspectionMapScheduleToolbarRow{gap:.2rem;padding:.22rem .35rem}
        #inspectionMapScheduleToolbarRow > #inspectionLightningScheduleTabs{
            max-width:calc(100% - 126px);gap:.18rem;padding:.05rem 0;
        }
        #inspectionMapScheduleToolbarRow > #inspectionLightningScheduleTabs .nav-link{
            display:inline-flex;align-items:center;gap:.2rem;flex:0 0 auto;
            min-height:28px;padding:.22rem .4rem;border:1px solid var(--bs-border-color);
            border-radius:.42rem;font-size:.64rem;line-height:1;white-space:nowrap;
        }
        #inspectionMapScheduleToolbarRow > .inspection-map-toolbar{min-height:0!important;padding:0!important}
        #inspectionMapScheduleToolbarRow .inspection-map-actions{gap:.14rem;width:auto!important;flex:0 0 auto}
        #inspectionMapScheduleToolbarRow .inspection-map-actions>.btn,
        #inspectionMapScheduleToolbarRow .inspection-map-actions>.inspection-map-option-info>.btn{
            display:inline-flex;align-items:center;justify-content:center;
            width:28px!important;min-width:28px!important;height:28px!important;min-height:28px!important;
            padding:0!important;font-size:0!important;line-height:1;
        }
        #inspectionMapScheduleToolbarRow .inspection-map-actions .bi{font-size:.82rem!important;margin:0!important}
        #inspectionMapScheduleToolbarRow .inspection-map-action-label,
        #inspectionMapScheduleToolbarRow .inspection-point-navigator-button-label{display:none!important}
        #inspectionMapPicker{max-height:58px;min-height:0;overflow:hidden}
        #inspectionMapPicker .inspection-map-choice-grid{
            display:flex!important;flex-wrap:nowrap!important;gap:.25rem;
            width:100%;max-width:100%;overflow-x:auto!important;overflow-y:hidden!important;
            padding:0 0 .12rem;scrollbar-width:thin;
        }
        #inspectionMapPicker .inspection-map-choice-card{height:28px;min-height:28px;padding:.18rem .42rem!important}
        #inspectionMapPicker .inspection-map-choice-title{font-size:.64rem}
        .inspection-map-global-summary{gap:.25rem}
        .inspection-map-global-stat{padding:.27rem .3rem}
    }
    @media(max-width:380px){
        #inspectionMapScheduleToolbarRow > #inspectionLightningScheduleTabs{max-width:calc(100% - 116px)}
        #inspectionMapScheduleToolbarRow .inspection-map-actions>.btn,
        #inspectionMapScheduleToolbarRow .inspection-map-actions>.inspection-map-option-info>.btn{
            width:26px!important;min-width:26px!important;height:26px!important;min-height:26px!important;
        }
    }


    /* Desktop map selector: a single compact chip row with readable labels. */
    #inspectionMapPicker{
        flex:0 0 auto!important;min-height:0!important;max-height:44px;
        padding:.25rem .45rem!important;overflow:hidden!important;
    }
    #inspectionMapPicker .inspection-map-picker-heading{display:none!important}
    #inspectionMapPicker .inspection-map-choice-grid{
        display:flex!important;flex-direction:row!important;flex-wrap:nowrap!important;
        align-items:center;justify-content:flex-start;gap:.32rem;
        width:100%;min-width:0;max-width:100%;
        overflow-x:auto!important;overflow-y:hidden!important;
        padding:.05rem 0 .15rem;scrollbar-width:thin;
    }
    #inspectionMapPicker .inspection-map-choice-card{
        display:inline-flex!important;flex:0 0 auto!important;flex-direction:row!important;
        align-items:center!important;justify-content:flex-start!important;
        width:auto!important;min-width:0!important;max-width:260px!important;
        height:34px!important;min-height:34px!important;max-height:34px!important;
        padding:.25rem .58rem!important;gap:.38rem!important;
        border:1px solid var(--bs-border-color)!important;border-radius:.48rem!important;
        background:var(--bs-body-bg)!important;color:var(--bs-body-color)!important;
        box-shadow:none!important;text-align:left!important;
        font-size:.72rem!important;line-height:1!important;white-space:nowrap!important;
        transform:none!important;
    }
    #inspectionMapPicker .inspection-map-choice-card > .bi{
        display:inline-block!important;flex:0 0 auto!important;
        width:auto!important;height:auto!important;
        font-size:.8rem!important;line-height:1!important;
        color:var(--bs-secondary-color)!important;visibility:visible!important;opacity:1!important;
    }
    #inspectionMapPicker .inspection-map-choice-title{
        display:inline-block!important;flex:0 1 auto!important;
        grid-column:auto!important;grid-row:auto!important;
        width:auto!important;max-width:220px!important;min-width:0!important;
        margin:0!important;padding:0!important;
        overflow:hidden!important;text-overflow:ellipsis!important;
        white-space:nowrap!important;
        font-size:.72rem!important;font-weight:650!important;line-height:1!important;
        color:inherit!important;visibility:visible!important;opacity:1!important;
    }
    #inspectionMapPicker .inspection-map-choice-card.selected{
        border-color:var(--bs-primary)!important;
        background:var(--bs-primary-bg-subtle)!important;
        color:var(--bs-primary)!important;
        box-shadow:inset 0 0 0 1px var(--bs-primary)!important;
    }

    /* Mobile: schedule tabs get their own scroll row, actions get a separate
       right-aligned row. They never compete for the same horizontal space. */
    @media(max-width:767.98px){
        #inspectionMapStickyStack > #inspectionMapScheduleToolbarRow{
            display:flex!important;flex-direction:column!important;
            align-items:stretch!important;justify-content:flex-start!important;
            gap:.18rem!important;padding:.25rem .35rem!important;
        }
        #inspectionMapScheduleToolbarRow > #inspectionLightningScheduleTabs{
            display:flex;flex:0 0 auto!important;align-self:stretch!important;
            width:100%!important;max-width:100%!important;min-width:0!important;
            gap:.2rem;overflow-x:auto!important;overflow-y:hidden!important;
            padding:0 0 .08rem!important;
        }
        #inspectionMapScheduleToolbarRow > .inspection-map-toolbar{
            display:flex!important;flex:0 0 auto!important;align-self:stretch!important;
            width:100%!important;min-height:28px!important;
            justify-content:flex-end!important;padding:0!important;
        }
        #inspectionMapScheduleToolbarRow .inspection-map-actions{
            display:flex!important;flex:0 0 auto!important;flex-wrap:nowrap!important;
            width:auto!important;margin-left:auto!important;justify-content:flex-end!important;
            gap:.18rem!important;
        }
        #inspectionMapScheduleToolbarRow .inspection-map-actions>.btn,
        #inspectionMapScheduleToolbarRow .inspection-map-actions>.inspection-map-option-info>.btn{
            display:inline-flex!important;align-items:center!important;justify-content:center!important;
            width:28px!important;min-width:28px!important;height:28px!important;min-height:28px!important;
            padding:0!important;font-size:0!important;line-height:1!important;
        }
        #inspectionMapScheduleToolbarRow .inspection-map-actions .bi{
            display:inline-block!important;font-size:.82rem!important;margin:0!important;
        }
        #inspectionMapScheduleToolbarRow .inspection-map-action-label,
        #inspectionMapScheduleToolbarRow .inspection-point-navigator-button-label{display:none!important}
        #inspectionMapPicker{
            max-height:38px!important;height:38px!important;
            padding:.16rem .35rem!important;overflow:hidden!important;
        }
        #inspectionMapPicker .inspection-map-choice-grid{
            display:flex!important;flex-direction:row!important;flex-wrap:nowrap!important;
            width:100%;max-width:100%;min-width:0;gap:.24rem;
            overflow-x:auto!important;overflow-y:hidden!important;
            padding:0 0 .1rem;scrollbar-width:thin;
        }
        #inspectionMapPicker .inspection-map-choice-card{
            max-width:220px!important;height:28px!important;min-height:28px!important;max-height:28px!important;
            padding:.16rem .4rem!important;gap:.24rem!important;font-size:.65rem!important;
        }
        #inspectionMapPicker .inspection-map-choice-title{max-width:180px!important;font-size:.65rem!important}
    }
    @media(max-width:380px){
        #inspectionMapScheduleToolbarRow .inspection-map-actions>.btn,
        #inspectionMapScheduleToolbarRow .inspection-map-actions>.inspection-map-option-info>.btn{
            width:26px!important;min-width:26px!important;height:26px!important;min-height:26px!important;
        }
    }

    /* Final map-space tuning: readable desktop map chips and a taller canvas. */
    @media(min-width:768px){
        #inspectionMapWorkspace:not(.d-none){
            min-height:max(720px,calc(100dvh - 230px))!important;
        }
        #inspectionMapWorkspace>.inspection-map-content:not(.d-none){
            min-height:460px!important;
        }
        #inspectionMapWorkspace .inspection-map-content>.inspection-map-panel>.inspection-map-canvas{
            min-height:430px!important;
        }
        #inspectionMapPicker{
            height:50px!important;min-height:50px!important;max-height:50px!important;
            padding:.28rem .5rem!important;
        }
        #inspectionMapPicker .inspection-map-choice-card{
            height:40px!important;min-height:40px!important;max-height:40px!important;
            padding:.38rem .68rem!important;align-items:center!important;
        }
        #inspectionMapPicker .inspection-map-choice-title{
            font-size:.74rem!important;line-height:1.25!important;
        }
    }

    /* Make the selected schedule visually unmistakable on desktop and mobile. */
    #inspectionMapScheduleToolbarRow #inspectionLightningScheduleTabs .nav-link{
        display:inline-flex;align-items:center;justify-content:center;gap:.32rem;
        border:1px solid var(--bs-border-color)!important;
        border-radius:.48rem!important;
        background:var(--bs-body-bg)!important;
        color:var(--bs-secondary-color)!important;
        font-weight:650;
        transition:background-color .12s ease,color .12s ease,border-color .12s ease,box-shadow .12s ease;
    }
    #inspectionMapScheduleToolbarRow #inspectionLightningScheduleTabs .nav-link.active,
    #inspectionMapScheduleToolbarRow #inspectionLightningScheduleTabs .nav-link[aria-current="page"]{
        background:var(--bs-primary)!important;
        color:#fff!important;
        border-color:var(--bs-primary)!important;
        font-weight:850!important;
        box-shadow:0 2px 8px rgba(var(--bs-primary-rgb),.32),inset 0 0 0 1px rgba(255,255,255,.12)!important;
        text-shadow:0 1px 1px rgba(0,0,0,.12);
    }
    #inspectionMapScheduleToolbarRow #inspectionLightningScheduleTabs .nav-link.active .small,
    #inspectionMapScheduleToolbarRow #inspectionLightningScheduleTabs .nav-link[aria-current="page"] .small{
        color:#fff!important;opacity:.92!important;
    }
    #inspectionMapScheduleToolbarRow #inspectionLightningScheduleTabs .nav-link:not(.active):hover{
        background:var(--bs-primary-bg-subtle)!important;
        color:var(--bs-primary)!important;
        border-color:var(--bs-primary-border-subtle)!important;
    }

    /* Non-calculated REPEAT inputs stay on one desktop row, independent of
       the template's normal FIELDS columnCount / OBJECTS two-column layout. */
    @media (min-width: 768px) {
        .inspection-repeat-fields-single-row {
            display: grid !important;
            grid-template-columns: repeat(var(--inspection-repeat-field-count, 3), minmax(0, 1fr));
            gap: .5rem !important;
            width: 100%;
            margin: 0 !important;
        }
        .inspection-repeat-fields-single-row > .col,
        .inspection-repeat-fields-single-row > .col-12 {
            width: 100% !important;
            max-width: none !important;
            min-width: 0;
            flex: none !important;
            padding-left: 0 !important;
            padding-right: 0 !important;
        }
        .inspection-repeat-fields-single-row > .col-12.mt-2 {
            grid-column: 1 / -1;
        }
        .inspection-repeat-fields-single-row .form-control,
        .inspection-repeat-fields-single-row .form-select {
            min-width: 0;
        }
    }

    .repeat-result-grid {
        display: grid;
        grid-template-columns: repeat(2, minmax(0, 1fr));
        gap: .5rem;
    }
    .repeat-result-grid.repeat-result-grid-three {
        grid-template-columns: repeat(3, minmax(0, 1fr));
    }
    .repeat-result-field { min-width: 0; }
    @media (max-width: 767.98px) {
        .repeat-result-grid,
        .repeat-result-grid.repeat-result-grid-three {
            grid-template-columns: 1fr;
        }
    }

/* ============================================================
   INSPEC INSPECTION EXPERIENCE 2.0
   Presentation-only layer. Keep all existing workflow selectors,
   display states, sticky geometry, map sizing and JS hooks intact.
   Scoped to this page's content wrapper.
   ============================================================ */
.inspection-modern-shell{
    --inspec-accent:#087f78;
    --inspec-accent-rgb:8,127,120;
    --inspec-surface-soft:rgba(8,127,120,.045);
    --inspec-border:rgba(36,67,72,.11);
    --inspec-shadow:0 8px 24px rgba(24,52,57,.055);
    color:var(--bs-body-color);
}
.inspection-modern-shell .inspection-card{
    border:1px solid var(--inspec-border)!important;
    border-radius:17px!important;
    background:var(--bs-body-bg);
    box-shadow:var(--inspec-shadow);
}
.inspection-modern-shell #inspectionApprovalPanel,
.inspection-modern-shell #chiefBatchPanel,
.inspection-modern-shell #inspectionRecordsPanel{
    padding:1.1rem!important;
}
.inspection-modern-shell #inspectionApprovalListHeader,
.inspection-modern-shell #chiefBatchListView > .d-flex:first-child,
.inspection-modern-shell #inspectionRecordsPanel > .d-flex:first-child{
    gap:.85rem;
    padding:.2rem .1rem .9rem;
    margin-bottom:.85rem!important;
    border-bottom:1px solid var(--bs-border-color);
}
.inspection-modern-shell #inspectionApprovalListHeader h5,
.inspection-modern-shell #chiefBatchListView h5,
.inspection-modern-shell #inspectionRecordsPanel h6{
    color:var(--bs-emphasis-color);
    font-weight:800;
    letter-spacing:-.025em;
}
.inspection-modern-shell .inspection-muted{
    line-height:1.45;
}
.inspection-modern-shell .inspection-approval-toolbar,
.inspection-modern-shell .chief-batch-filters,
.inspection-modern-shell .chief-batch-detail-filters{
    border:1px solid var(--inspec-border);
    border-radius:14px;
    background:var(--inspec-surface-soft);
    padding:.8rem;
}
.inspection-modern-shell .inspection-filter-control .form-label,
.inspection-modern-shell .inspection-date-control .form-label{
    color:var(--bs-secondary-color);
    font-size:.68rem!important;
    font-weight:800;
    letter-spacing:.045em;
}
.inspection-modern-shell .form-control,
.inspection-modern-shell .form-select{
    border-color:var(--bs-border-color);
    border-radius:11px;
    min-height:40px;
    box-shadow:none;
}
.inspection-modern-shell .form-control:focus,
.inspection-modern-shell .form-select:focus{
    border-color:rgba(var(--inspec-accent-rgb),.65);
    box-shadow:0 0 0 .2rem rgba(var(--inspec-accent-rgb),.12);
}
.inspection-modern-shell .input-group > .form-control,
.inspection-modern-shell .input-group > .form-select,
.inspection-modern-shell .input-group > .input-group-text{
    border-radius:10px;
}
.inspection-modern-shell .btn:not(.btn-close){
    border-radius:10px;
    font-weight:650;
    transition:background-color .15s ease,border-color .15s ease,box-shadow .15s ease,transform .15s ease;
}
.inspection-modern-shell .btn-sm:not(.btn-close){
    min-height:35px;
    padding:.38rem .68rem;
}
.inspection-modern-shell .btn-primary,
.inspection-modern-shell .btn-success{
    box-shadow:0 4px 12px rgba(var(--inspec-accent-rgb),.13);
}
.inspection-modern-shell .nav-tabs{
    gap:.25rem;
    border-bottom-color:var(--bs-border-color);
}
.inspection-modern-shell .nav-tabs .nav-link{
    border-radius:10px 10px 0 0;
    color:var(--bs-secondary-color);
    font-size:.78rem;
    font-weight:750;
    padding:.62rem .85rem;
}
.inspection-modern-shell .nav-tabs .nav-link.active{
    color:var(--inspec-accent);
    background:var(--bs-body-bg);
    border-color:var(--bs-border-color) var(--bs-border-color) var(--bs-body-bg);
}
.inspection-modern-shell .table{
    --bs-table-bg:transparent;
    border-color:var(--bs-border-color);
}
.inspection-modern-shell .table thead th{
    color:var(--bs-secondary-color);
    background:var(--bs-tertiary-bg);
    font-size:.68rem;
    font-weight:800;
    letter-spacing:.035em;
    vertical-align:middle;
}
.inspection-modern-shell .table tbody td{
    vertical-align:middle;
}
.inspection-modern-shell .inspection-item{
    border-color:var(--inspec-border);
    border-radius:14px;
    background:var(--bs-body-bg);
    box-shadow:0 2px 8px rgba(24,52,57,.035);
}
.inspection-modern-shell .inspection-item.anomaly{
    border-width:1px;
    box-shadow:inset 3px 0 var(--bs-danger);
}
.inspection-modern-shell .inspection-checklist-section{
    border-radius:14px;
}
.inspection-modern-shell .inspection-photo-panel{
    border:1px solid var(--inspec-border);
    border-radius:14px;
    background:var(--bs-tertiary-bg);
    padding:.85rem;
}
.inspection-modern-shell .inspection-editor-sticky{
    background:color-mix(in srgb,var(--bs-body-bg) 94%,transparent);
    -webkit-backdrop-filter:blur(12px);
    backdrop-filter:blur(12px);
    border-bottom-color:var(--inspec-border);
}
.inspection-modern-shell #inspectionEditorTabs{
    scrollbar-width:thin;
}
.inspection-modern-shell .inspection-map-workspace{
    border-color:var(--inspec-border);
    border-radius:17px;
    box-shadow:var(--inspec-shadow);
}
.inspection-modern-shell .inspection-map-toolbar{
    border-bottom-color:var(--inspec-border);
}
.inspection-modern-shell .inspection-map-point-sheet{
    border-radius:18px 18px 0 0;
}
.inspection-modern-shell .chief-batch-queue-card,
.inspection-modern-shell .inspection-approval-workflow-card{
    border-color:var(--inspec-border);
    border-radius:13px;
    box-shadow:0 3px 12px rgba(24,52,57,.045);
}
.inspection-modern-shell .badge{
    font-weight:750;
    letter-spacing:.01em;
}
.inspection-modern-shell :focus-visible{
    outline-color:rgba(var(--inspec-accent-rgb),.75);
}
@media(max-width:767.98px){
    .inspection-modern-shell #inspectionApprovalPanel,
    .inspection-modern-shell #chiefBatchPanel,
    .inspection-modern-shell #inspectionRecordsPanel{
        padding:.85rem!important;
        border-radius:15px!important;
    }
    .inspection-modern-shell #inspectionApprovalListHeader,
    .inspection-modern-shell #chiefBatchListView > .d-flex:first-child,
    .inspection-modern-shell #inspectionRecordsPanel > .d-flex:first-child{
        align-items:flex-start!important;
        padding-bottom:.75rem;
    }
    .inspection-modern-shell .inspection-approval-toolbar,
    .inspection-modern-shell .chief-batch-filters,
    .inspection-modern-shell .chief-batch-detail-filters{
        padding:.65rem;
        border-radius:12px;
    }
    .inspection-modern-shell .inspection-editor-sticky{
        padding-top:.3rem;
        padding-bottom:.45rem;
    }
    .inspection-modern-shell #inspectionEditorTabs .nav-link{
        white-space:nowrap;
        padding:.55rem .7rem;
    }
    .inspection-modern-shell .inspection-photo-panel{
        padding:.7rem;
    }
}
@media(max-width:575.98px){
    .inspection-modern-shell .inspection-item{
        border-radius:12px;
    }
    .inspection-modern-shell .inspection-map-workspace{
        border-radius:13px;
    }
}
/* Dark theme: maintain contrast without changing existing dark-mode state logic. */
[data-bs-theme="dark"] .inspection-modern-shell{
    --inspec-border:rgba(210,231,233,.12);
    --inspec-surface-soft:rgba(76,190,177,.075);
    --inspec-shadow:0 8px 24px rgba(0,0,0,.16);
}
[data-bs-theme="dark"] .inspection-modern-shell .inspection-editor-sticky{
    background:rgba(25,32,36,.94);
}


    /* SPV approval desktop: four readable filter columns and a single horizontal action row. */
    @media (min-width: 768px) {
        #inspectionApprovalListView .inspection-approval-toolbar > .d-flex:first-child {
            display:grid !important;
            grid-template-columns:repeat(4,minmax(155px,1fr));
            align-items:end;
            gap:.7rem .8rem !important;
            margin-bottom:.75rem !important;
        }
        #inspectionApprovalListView .inspection-approval-toolbar .inspection-filter-control,
        #inspectionApprovalListView .inspection-approval-toolbar .inspection-date-control {
            width:100%; min-width:0; flex:none;
        }
        #inspectionApprovalListView .inspection-approval-toolbar .form-label {
            display:block; min-height:1.15rem; line-height:1.15;
            white-space:normal; overflow-wrap:normal; word-break:normal;
            font-size:.72rem; font-weight:750;
        }
        #inspectionApprovalListView .inspection-approval-toolbar select.form-select,
        #inspectionApprovalListView .inspection-approval-toolbar .form-control {
            min-height:42px; font-size:.82rem;
        }
        #inspectionApprovalDateFilters:not(.d-none) {
            display:contents !important;
        }
        #inspectionApprovalListView #inspectionApprovalBatchActions {
            display:flex !important; align-items:center; justify-content:flex-end;
            flex-wrap:wrap; gap:.5rem; padding:.55rem .65rem;
            border:1px solid var(--bs-border-color); border-radius:12px;
            background:var(--bs-tertiary-bg);
        }
        #inspectionApprovalListView #inspectionApprovalSelectedCount { font-variant-numeric:tabular-nums; }
        #inspectionApprovalListView #inspectionApprovalBatchActions .small { margin-right:auto !important; }
        #inspectionApprovalListView #inspectionApprovalBatchActions { flex-direction:row !important; }
        #inspectionApprovalListView .table-responsive { width:100%; overflow-x:auto; }
        #inspectionApprovalTable { min-width:1120px; width:100%; table-layout:fixed; }
        #inspectionApprovalTable th,#inspectionApprovalTable td { vertical-align:middle; }
        #inspectionApprovalTable th { white-space:nowrap; font-size:.69rem; letter-spacing:.025em; }
        #inspectionApprovalTable td { font-size:.78rem; overflow-wrap:anywhere; }
        #inspectionApprovalTable th:nth-child(1),#inspectionApprovalTable td:nth-child(1) { width:42px; }
        #inspectionApprovalTable th:nth-child(2),#inspectionApprovalTable td:nth-child(2) { width:38px; }
        #inspectionApprovalTable th:nth-child(3),#inspectionApprovalTable td:nth-child(3) { width:125px; }
        #inspectionApprovalTable th:nth-child(4),#inspectionApprovalTable td:nth-child(4) { width:265px; }
        #inspectionApprovalTable th:nth-child(5),#inspectionApprovalTable td:nth-child(5) { width:105px; }
        #inspectionApprovalTable th:nth-child(6),#inspectionApprovalTable td:nth-child(6) { width:65px; }
        #inspectionApprovalTable th:nth-child(7),#inspectionApprovalTable td:nth-child(7) { width:125px; }
        #inspectionApprovalTable th:nth-child(8),#inspectionApprovalTable td:nth-child(8) { width:145px; }
        #inspectionApprovalTable th:nth-child(9),#inspectionApprovalTable td:nth-child(9) { width:130px; }
        #inspectionApprovalTable th:nth-child(10),#inspectionApprovalTable td:nth-child(10) { width:100px; }

        #inspectionApprovalListView #inspectionApprovalBatchActions .btn {
            min-height:38px; padding-inline:.9rem; white-space:nowrap;
        }
        #inspectionApprovalListView .inspection-approval-tab-row { margin-top:.25rem; }
        #inspectionApprovalListView #inspectionApprovalQueueTabs { flex-wrap:wrap; }
    }
    @media (min-width:768px) and (max-width:1100px) {
        #inspectionApprovalListView .inspection-approval-toolbar > .d-flex:first-child {
            grid-template-columns:repeat(3,minmax(150px,1fr));
        }
    }
    @media (max-width:767.98px) {
        #inspectionApprovalListView #inspectionApprovalBatchActions {
            display:flex; flex-wrap:wrap; align-items:center; gap:.45rem;
        }
        #inspectionApprovalListView #inspectionApprovalBatchActions .small { flex:1 1 100%; }
    }
    .inspection-modern-shell { padding-top:.15rem; }
    .inspection-modern-shell .inspection-experience-hero { display:none !important; }

    /* SPV approval: keep filters, bulk actions and status tabs in separate rows.
       The workspace stylesheet sets the toolbar to display:flex; override that
       container so its three direct children cannot compete for one line. */
    #inspectionApprovalPanel #inspectionApprovalListView .inspection-approval-toolbar {
        display:block !important;
        width:100% !important;
        min-width:0 !important;
        overflow:visible !important;
    }
    #inspectionApprovalPanel #inspectionApprovalListView .inspection-approval-toolbar > .d-flex:first-child {
        display:grid !important;
        width:100% !important;
        grid-template-columns:repeat(4,minmax(0,1fr)) !important;
        align-items:end !important;
        gap:.7rem .8rem !important;
        margin:0 0 .85rem !important;
    }
    #inspectionApprovalPanel #inspectionApprovalListView .inspection-approval-toolbar > #inspectionApprovalBatchActions {
        display:flex !important;
        width:100% !important;
        min-width:0 !important;
        flex-direction:row !important;
        flex-wrap:wrap !important;
        justify-content:flex-start !important;
        align-items:center !important;
        gap:.5rem !important;
        clear:both;
        margin:0 0 .65rem !important;
        padding:.65rem .75rem !important;
        overflow:visible !important;
    }
    #inspectionApprovalPanel #inspectionApprovalListView #inspectionApprovalBatchActions .small {
        margin-right:auto !important;
        flex:0 0 auto !important;
        white-space:nowrap;
    }
    #inspectionApprovalPanel #inspectionApprovalListView .inspection-approval-tab-row {
        display:block !important;
        width:100% !important;
        min-width:0 !important;
        clear:both;
        margin:0 0 .8rem !important;
        overflow:visible !important;
    }
    #inspectionApprovalPanel #inspectionApprovalListView #inspectionApprovalQueueTabs {
        display:flex !important;
        width:100% !important;
        flex-wrap:wrap !important;
        gap:.25rem .35rem !important;
        overflow:visible !important;
        white-space:normal !important;
    }
    #inspectionApprovalPanel #inspectionApprovalListView #inspectionApprovalQueueTabs .nav-item {
        flex:0 0 auto !important;
    }
    #inspectionApprovalPanel #inspectionApprovalListView #inspectionApprovalQueueTabs .nav-link {
        white-space:nowrap !important;
        padding:.55rem .8rem !important;
    }
    @media (min-width:768px) and (max-width:1100px) {
        #inspectionApprovalPanel #inspectionApprovalListView .inspection-approval-toolbar > .d-flex:first-child {
            grid-template-columns:repeat(3,minmax(0,1fr)) !important;
        }
    }
    @media (max-width:767.98px) {
        #inspectionApprovalPanel #inspectionApprovalListView .inspection-approval-toolbar > .d-flex:first-child {
            grid-template-columns:repeat(2,minmax(0,1fr)) !important;
        }
        #inspectionApprovalPanel #inspectionApprovalListView #inspectionApprovalQueueTabs {
            flex-wrap:wrap !important;
        }
    }
    @media (max-width:420px) {
        #inspectionApprovalPanel #inspectionApprovalListView .inspection-approval-toolbar > .d-flex:first-child {
            grid-template-columns:minmax(0,1fr) !important;
        }
    }



    /* Chief batch controls: responsive layout without clipped borders or forced single-line rows. */
    #chiefBatchPanel .chief-batch-tab-row {
        min-width:0;
        overflow:visible;
        padding-bottom:1px;
    }
    #chiefBatchPanel #chiefBatchStatusTabs {
        display:flex;
        flex-wrap:wrap;
        width:100%;
        min-width:0;
        gap:.35rem;
        overflow:visible;
        border-bottom:1px solid var(--bs-border-color);
        padding-bottom:0;
    }
    #chiefBatchPanel #chiefBatchStatusTabs .nav-item {
        flex:1 1 180px;
        min-width:0;
    }
    #chiefBatchPanel #chiefBatchStatusTabs .nav-link {
        display:block;
        width:100%;
        min-height:42px;
        padding:.55rem .85rem;
        border-radius:.55rem .55rem 0 0;
        white-space:normal;
        text-align:center;
        line-height:1.25;
    }

    /* Keep the three Chief Batch tabs readable on phones: two tabs on the
       first row and Outstanding Inspection across the second row. */
    @media (max-width:575.98px) {
        #chiefBatchPanel #chiefBatchStatusTabs {
            display:grid !important;
            grid-template-columns:repeat(2,minmax(0,1fr)) !important;
            align-items:stretch;
            width:100% !important;
            min-width:0 !important;
            gap:.4rem !important;
            overflow:visible !important;
        }
        #chiefBatchPanel #chiefBatchStatusTabs .nav-item {
            flex:none !important;
            width:auto !important;
            min-width:0 !important;
        }
        #chiefBatchPanel #chiefBatchStatusTabs .nav-item:nth-child(3) {
            grid-column:1 / -1;
        }
        #chiefBatchPanel #chiefBatchStatusTabs .nav-link {
            display:flex !important;
            align-items:center;
            justify-content:center;
            width:100% !important;
            min-width:0 !important;
            min-height:46px;
            padding:.45rem .35rem !important;
            border-radius:.55rem !important;
            white-space:normal !important;
            overflow-wrap:anywhere;
            text-align:center;
            line-height:1.2;
        }
    }
    #chiefBatchPanel #btnRecoverChiefBatchReports {
        max-width:100%;
        white-space:normal;
        line-height:1.2;
        text-align:center;
    }
    #chiefBatchPanel .chief-batch-pager {
        display:flex;
        flex-direction:column;
        gap:.55rem;
        width:100%;
        min-width:0;
        padding:.7rem .75rem;
        border:1px solid var(--bs-border-color);
        border-radius:.7rem;
        background:var(--bs-tertiary-bg);
    }
    #chiefBatchPanel .chief-batch-pager-info {
        display:block;
        min-width:0;
        line-height:1.4;
        overflow-wrap:anywhere;
    }
    #chiefBatchPanel .chief-batch-pager-controls {
        display:grid;
        grid-template-columns:minmax(110px,.8fr) minmax(180px,1.2fr) auto;
        align-items:end;
        gap:.65rem;
        width:100%;
        min-width:0;
    }
    #chiefBatchPanel .chief-batch-page-size,
    #chiefBatchPanel .chief-batch-page-jump {
        display:flex;
        flex-direction:column;
        gap:.25rem;
        min-width:0;
    }
    #chiefBatchPanel .chief-batch-page-size label,
    #chiefBatchPanel .chief-batch-page-jump label {
        margin:0;
        color:var(--bs-secondary-color);
        font-size:.72rem;
        font-weight:600;
    }
    #chiefBatchPanel .chief-batch-page-size select {
        width:100%;
        min-width:0;
        border-radius:.5rem !important;
    }
    #chiefBatchPanel .chief-batch-page-jump-input {
        display:flex;
        align-items:center;
        gap:.35rem;
        min-width:0;
    }
    #chiefBatchPanel .chief-batch-page-jump-input input {
        flex:1 1 58px;
        width:58px;
        min-width:0;
        border-radius:.5rem !important;
    }
    #chiefBatchPanel .chief-batch-page-jump-input span {
        flex:0 0 auto;
        color:var(--bs-secondary-color);
        font-size:.78rem;
        white-space:nowrap;
    }
    #chiefBatchPanel .chief-batch-page-jump-input .btn {
        flex:0 0 auto;
        min-width:48px;
        border-radius:.5rem !important;
    }
    #chiefBatchPanel .chief-batch-page-navigation {
        display:flex;
        align-items:center;
        justify-content:flex-end;
        gap:.35rem;
        min-width:0;
    }
    #chiefBatchPanel .chief-batch-page-navigation .btn {
        display:inline-flex;
        align-items:center;
        justify-content:center;
        flex:0 0 38px;
        width:38px;
        min-height:36px;
        padding:.25rem;
        border-radius:.5rem !important;
        line-height:1;
    }
    @media(max-width:767.98px) {
        #chiefBatchPanel .chief-batch-pager-controls {
            grid-template-columns:minmax(0,.8fr) minmax(0,1.2fr);
            gap:.6rem;
        }
        #chiefBatchPanel .chief-batch-page-navigation {
            grid-column:1 / -1;
            display:grid;
            grid-template-columns:repeat(4,minmax(0,1fr));
            gap:.45rem;
        }
        #chiefBatchPanel .chief-batch-page-navigation .btn {
            width:100%;
            min-width:0;
            min-height:40px;
            font-size:1rem;
        }
    }
    @media(max-width:359.98px) {
        #chiefBatchPanel .chief-batch-pager { padding:.55rem; }
        #chiefBatchPanel .chief-batch-pager-controls { grid-template-columns:1fr; }
        #chiefBatchPanel .chief-batch-page-navigation { grid-column:1; }
    }


    /* Chief Outstanding Inspection: prioritize Detail Name and allow the
       semicolon-separated Schedule Time list to wrap naturally. */
    #chiefOutstandingInspectionPanel > .chief-outstanding-inspection-table {
        width: 100%;
        table-layout: fixed;
    }
    #chiefOutstandingInspectionPanel .chief-outstanding-inspection-table th,
    #chiefOutstandingInspectionPanel .chief-outstanding-inspection-table td {
        vertical-align: top;
        white-space: normal;
        overflow-wrap: anywhere;
    }
    #chiefOutstandingInspectionPanel .chief-outstanding-schedule-time {
        white-space: normal;
        overflow-wrap: anywhere;
        word-break: normal;
    }

    /* Chief batch desktop grids: fit the available content width and improve readability.
       Mobile card layouts and mobile typography remain unchanged. */
    @media (min-width: 768px) {
        #chiefBatchPanel #chiefBatchQueueGrid > table,
        #chiefBatchPanel #chiefBatchInspectionGrid > table {
            width: 100%;
            min-width: 900px;
            table-layout: fixed;
            font-size: .88rem;
        }
        #chiefBatchPanel #chiefBatchQueueGrid th,
        #chiefBatchPanel #chiefBatchQueueGrid td,
        #chiefBatchPanel #chiefBatchInspectionGrid th,
        #chiefBatchPanel #chiefBatchInspectionGrid td {
            padding: .45rem .5rem !important;
            vertical-align: middle;
            overflow-wrap: anywhere;
            word-break: normal;
        }
        #chiefBatchPanel #chiefBatchQueueGrid th,
        #chiefBatchPanel #chiefBatchInspectionGrid th {
            white-space: normal;
        }
        #chiefBatchPanel #chiefBatchQueueGrid th:nth-child(1),
        #chiefBatchPanel #chiefBatchQueueGrid td:nth-child(1) { width: 4%; }
        #chiefBatchPanel #chiefBatchQueueGrid th:nth-child(2),
        #chiefBatchPanel #chiefBatchQueueGrid td:nth-child(2) { width: 9%; }
        #chiefBatchPanel #chiefBatchQueueGrid th:nth-child(3),
        #chiefBatchPanel #chiefBatchQueueGrid td:nth-child(3) { width: 12%; }
        #chiefBatchPanel #chiefBatchQueueGrid th:nth-child(4),
        #chiefBatchPanel #chiefBatchQueueGrid td:nth-child(4) { width: 22%; }
        #chiefBatchPanel #chiefBatchQueueGrid th:nth-child(5),
        #chiefBatchPanel #chiefBatchQueueGrid td:nth-child(5) { width: 14%; }
        #chiefBatchPanel #chiefBatchQueueGrid th:nth-child(6),
        #chiefBatchPanel #chiefBatchQueueGrid td:nth-child(6) { width: 10%; }
        #chiefBatchPanel #chiefBatchQueueGrid th:nth-child(7),
        #chiefBatchPanel #chiefBatchQueueGrid td:nth-child(7) { width: 14%; }
        #chiefBatchPanel #chiefBatchQueueGrid th:nth-child(8),
        #chiefBatchPanel #chiefBatchQueueGrid td:nth-child(8) { width: 15%; }
        #chiefBatchPanel #chiefBatchQueueGrid td:nth-child(2) .btn,
        #chiefBatchPanel #chiefBatchInspectionGrid td:nth-child(3) .btn {
            white-space: normal;
            overflow-wrap: anywhere;
            text-align: left;
        }

        #chiefBatchPanel #chiefBatchInspectionGrid th:nth-child(1),
        #chiefBatchPanel #chiefBatchInspectionGrid td:nth-child(1) { width: 4%; }
        #chiefBatchPanel #chiefBatchInspectionGrid th:nth-child(2),
        #chiefBatchPanel #chiefBatchInspectionGrid td:nth-child(2) { width: 4%; }
        #chiefBatchPanel #chiefBatchInspectionGrid th:nth-child(3),
        #chiefBatchPanel #chiefBatchInspectionGrid td:nth-child(3) { width: 12%; }
        #chiefBatchPanel #chiefBatchInspectionGrid th:nth-child(4),
        #chiefBatchPanel #chiefBatchInspectionGrid td:nth-child(4) { width: 14%; }
        #chiefBatchPanel #chiefBatchInspectionGrid th:nth-child(5),
        #chiefBatchPanel #chiefBatchInspectionGrid td:nth-child(5) { width: 13%; }
        #chiefBatchPanel #chiefBatchInspectionGrid th:nth-child(6),
        #chiefBatchPanel #chiefBatchInspectionGrid td:nth-child(6) { width: 9%; }
        #chiefBatchPanel #chiefBatchInspectionGrid th:nth-child(7),
        #chiefBatchPanel #chiefBatchInspectionGrid td:nth-child(7) { width: 23%; }
        #chiefBatchPanel #chiefBatchInspectionGrid th:nth-child(8),
        #chiefBatchPanel #chiefBatchInspectionGrid td:nth-child(8) { width: 21%; }
    }


    /* Staff Motor mobile: restore a visible Lightning-style point navigator.
       Keep the selector in normal page flow; no bottom-sheet or horizontal rail. */
    @media (max-width: 767.98px) {
        #inspectionMotorWorkspace,
        #inspectionMotorApprovalWorkflowHost,
        #inspectionMotorPointList {
            width: 100% !important;
            max-width: 100% !important;
            min-width: 0 !important;
            box-sizing: border-box !important;
            overflow-x: hidden !important;
        }
        #inspectionMotorApprovalWorkflowHost #inspectionApprovalWorkflowPanel {
            width: 100% !important;
            max-width: 100% !important;
            min-width: 0 !important;
            margin: .15rem 0 .75rem !important;
            padding: .65rem !important;
            overflow: hidden !important;
            box-sizing: border-box !important;
        }
        #inspectionMotorApprovalWorkflowHost .inspection-approval-workflow-strip {
            display: grid !important;
            grid-template-columns: minmax(0, 1fr) !important;
            gap: .5rem !important;
            width: 100% !important;
            max-width: 100% !important;
            min-width: 0 !important;
            padding: 0 !important;
            overflow: visible !important;
        }
        #inspectionMotorApprovalWorkflowHost .inspection-approval-workflow-card {
            display: block !important;
            flex: none !important;
            width: 100% !important;
            max-width: 100% !important;
            min-width: 0 !important;
            margin: 0 !important;
            box-sizing: border-box !important;
        }
        #inspectionMotorApprovalWorkflowHost .inspection-approval-workflow-card .card {
            width: 100% !important;
            max-width: 100% !important;
            min-width: 0 !important;
        }
        #inspectionMotorApprovalWorkflowHost .inspection-approval-workflow-card .card-body {
            min-height: 0 !important;
            padding: .65rem .75rem !important;
        }

        .inspection-modern-shell .inspection-motor-mobile-navigator {
            width: 100%;
            min-width: 0;
            margin: .15rem 0 .8rem;
            padding: .65rem;
            border: 1px solid var(--bs-border-color);
            border-radius: .8rem;
            background: var(--bs-tertiary-bg);
            box-sizing: border-box;
        }
        .inspection-modern-shell .inspection-motor-mobile-navigator-heading {
            display: flex;
            align-items: center;
            justify-content: space-between;
            gap: .5rem;
            margin-bottom: .55rem;
            color: var(--bs-secondary-color);
            font-size: .67rem;
            letter-spacing: .055em;
        }
        .inspection-modern-shell .inspection-motor-mobile-navigator-heading strong {
            color: var(--bs-body-color);
            font-weight: 800;
        }
        .inspection-modern-shell .inspection-motor-mobile-navigator-heading span {
            white-space: nowrap;
        }
        .inspection-modern-shell .inspection-motor-mobile-navigator-grid {
            display: grid;
            grid-template-columns: repeat(2, minmax(0, 1fr));
            gap: .42rem;
            min-width: 0;
        }
        .inspection-modern-shell .inspection-motor-navigator-point {
            display: flex;
            flex-direction: column;
            align-items: flex-start;
            justify-content: center;
            gap: .18rem;
            min-width: 0;
            min-height: 66px;
            padding: .5rem .58rem;
            border: 1px solid var(--bs-border-color);
            border-radius: .65rem;
            background: var(--bs-body-bg);
            color: var(--bs-body-color);
            text-align: left;
            overflow: hidden;
        }
        .inspection-modern-shell .inspection-motor-navigator-point.is-active {
            border: 2px solid var(--bs-primary);
            padding: calc(.5rem - 1px) calc(.58rem - 1px);
            background: var(--bs-primary-bg-subtle);
            box-shadow: 0 0 0 2px rgba(var(--bs-primary-rgb), .08);
        }
        .inspection-modern-shell .inspection-motor-navigator-code {
            color: var(--bs-secondary-color);
            font-size: .59rem;
            font-weight: 800;
            letter-spacing: .04em;
        }
        .inspection-modern-shell .inspection-motor-navigator-point strong {
            display: block;
            width: 100%;
            min-width: 0;
            font-size: .76rem;
            line-height: 1.2;
            overflow-wrap: anywhere;
        }
        .inspection-modern-shell .inspection-motor-navigator-point .badge {
            max-width: 100%;
            font-size: .58rem;
            white-space: normal;
        }
        .inspection-modern-shell .inspection-motor-mobile-main {
            width: 100%;
            min-width: 0;
            margin-top: .65rem;
        }
        .inspection-modern-shell .inspection-motor-mobile-main > .inspection-motor-entry {
            width: 100%;
            min-width: 0;
            margin: 0;
            overflow: visible !important;
        }
    }

    /* Chief approval detail: full-width mobile workflow cards. Keep the step
       marker inside each card instead of reserving a wide left gutter. */
    @media (max-width: 767.98px) {
        .inspection-modern-shell #inspectionApprovalWorkflowPanelDetail {
            width: 100% !important;
            max-width: 100% !important;
            min-width: 0 !important;
            margin-left: 0 !important;
            margin-right: 0 !important;
            box-sizing: border-box !important;
        }
        .inspection-modern-shell #inspectionApprovalWorkflowCardsDetail {
            width: 100% !important;
            max-width: 100% !important;
            min-width: 0 !important;
            padding: 0 !important;
        }
        .inspection-modern-shell #inspectionApprovalWorkflowPanelDetail .inspection-approval-workflow-strip {
            display: grid !important;
            grid-template-columns: minmax(0, 1fr) !important;
            width: 100% !important;
            max-width: 100% !important;
            min-width: 0 !important;
            gap: .5rem !important;
            overflow: visible !important;
        }
        .inspection-modern-shell #inspectionApprovalWorkflowPanelDetail .inspection-approval-workflow-card {
            width: 100% !important;
            max-width: 100% !important;
            min-width: 0 !important;
            padding-left: 0 !important;
            margin: 0 !important;
            box-sizing: border-box !important;
        }
        .inspection-modern-shell #inspectionApprovalWorkflowPanelDetail .inspection-approval-workflow-card:not(:last-child)::before {
            left: .9rem !important;
        }
        .inspection-modern-shell #inspectionApprovalWorkflowPanelDetail .inspection-approval-workflow-card::after {
            left: .38rem !important;
        }
        .inspection-modern-shell #inspectionApprovalWorkflowPanelDetail .inspection-approval-workflow-card .card {
            width: 100% !important;
            max-width: 100% !important;
            min-width: 0 !important;
        }
        .inspection-modern-shell #inspectionApprovalWorkflowPanelDetail .inspection-approval-workflow-card .card-body {
            width: 100% !important;
            min-height: 0 !important;
            padding: .65rem .75rem .65rem 2rem !important;
            box-sizing: border-box !important;
        }
    }

</style>
<link rel="stylesheet" href="../CSSCus/inspection-workspace.css" />
</asp:Content>

<asp:Content ID="Content3" ContentPlaceHolderID="stickybar" runat="server">
<div class="sticky-bar-wrapper w-100"></div>
</asp:Content>

<asp:Content ID="Content2" ContentPlaceHolderID="ContentPlaceHolder1" runat="server">
<div class="container-fluid px-2 px-md-3 pb-4 inspection-modern-shell">
    <div id="inspectionApprovalPanel" class="inspection-card p-3 mb-3 d-none">
        <div id="inspectionApprovalListView">
        <div id="inspectionApprovalListHeader" class="d-flex justify-content-between align-items-center mb-3">
            <div>
                <div class="text-uppercase text-primary fw-bold inspection-muted">Supervisor</div>
                <h5 class="mb-0">Inspection Approval</h5>
                <div class="inspection-muted">Inspeksi Complete dari teknisi pada section yang menjadi tanggung jawab Anda.</div>
            </div>
            <div class="d-flex gap-2 flex-wrap"><button type="button" id="btnOpenChiefBatchApproval" class="btn btn-sm btn-outline-success d-none" aria-label="Switch to Chief Approval workspace" title="Switch to Chief Approval"><i class="bi bi-arrow-left-right me-1"></i>Chief</button><button type="button" id="btnRefreshInspectionApproval" class="btn btn-sm btn-outline-primary">Refresh</button></div>
        </div>
            <div class="inspection-approval-toolbar mb-3">
                <div class="d-flex flex-wrap align-items-end gap-2 mb-3">
            <div id="inspectionPreviewProfitCenterControl" class="inspection-filter-control d-none">
                <label for="selInspectionPreviewProfitCenter" class="form-label small mb-1">Profitcenter</label>
                <select id="selInspectionPreviewProfitCenter" class="form-select form-select-sm"><option value="ALL" selected>ALL</option></select>
            </div>
            <div class="inspection-filter-control">
                <label for="selApprovalSection" class="form-label small mb-1">Section</label>
                <select id="selApprovalSection" class="form-select form-select-sm"><option value="">All authorized sections</option></select>
            </div>
            <div class="inspection-filter-control">
                <label for="selApprovalBatchStatus" class="form-label small mb-1">Batch Status</label>
                <select id="selApprovalBatchStatus" class="form-select form-select-sm"><option value="" selected>All</option><option value="NOT_SENT">Not yet sent</option><option value="SENT">In CHIEF batch</option></select>
            </div>
            <div class="inspection-filter-control">
                <label for="selApprovalType" class="form-label small mb-1">Inspection Type Code</label>
                <select id="selApprovalType" class="form-select form-select-sm"><option value="">All types</option></select>
            </div>
            <div class="inspection-filter-control">
                <label for="selApprovalDetail" class="form-label small mb-1">Inspection Detail Code</label>
                <select id="selApprovalDetail" class="form-select form-select-sm"><option value="">All details</option></select>
            </div>
            <div class="inspection-filter-control">
                <label for="selApprovalScheduleTime" class="form-label small mb-1">Schedule Time</label>
                <select id="selApprovalScheduleTime" class="form-select form-select-sm"><option value="">All schedules</option></select>
            </div>
            <div class="inspection-filter-control">
                <label for="selApprovalTemplate" class="form-label small mb-1">Template</label>
                <select id="selApprovalTemplate" class="form-select form-select-sm"><option value="">All templates</option></select>
            </div>
            <div class="inspection-date-control"><label for="txtApprovalInspectionDateFrom" class="form-label small mb-1">Inspection Date From</label><div class="input-group input-group-sm"><input type="text" id="txtApprovalInspectionDateFrom" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="Inspection date from" title="Format: dd-MMM-yyyy" /><span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerApprovalInspectionDateFrom" class="inspection-native-date-overlay" aria-label="Open inspection date from calendar" /></span></div></div>
            <div class="inspection-date-control"><label for="txtApprovalInspectionDateThru" class="form-label small mb-1">Inspection Date Thru</label><div class="input-group input-group-sm"><input type="text" id="txtApprovalInspectionDateThru" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="Inspection date thru" title="Format: dd-MMM-yyyy" /><span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerApprovalInspectionDateThru" class="inspection-native-date-overlay" aria-label="Open inspection date thru calendar" /></span></div></div>
            <div id="inspectionApprovalDateFilters" class="d-none align-items-end gap-2">
                <div class="inspection-date-control"><label for="txtApprovalDateFrom" class="form-label small mb-1">Approved Date From</label><div class="input-group input-group-sm"><input type="text" id="txtApprovalDateFrom" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="Approved date from" title="Format: dd-MMM-yyyy" /><span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerApprovalDateFrom" class="inspection-native-date-overlay" aria-label="Open approved date from calendar" /></span></div></div>
                <div class="inspection-date-control"><label for="txtApprovalDateThru" class="form-label small mb-1">Approved Date Thru</label><div class="input-group input-group-sm"><input type="text" id="txtApprovalDateThru" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="Approved date thru" title="Format: dd-MMM-yyyy" /><span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerApprovalDateThru" class="inspection-native-date-overlay" aria-label="Open approved date thru calendar" /></span></div></div>
                </div>
                <div id="inspectionApprovalSubmittedDateFilters" class="d-none d-flex flex-wrap align-items-end gap-2">
                    <div class="inspection-date-control"><label for="txtApprovalSubmittedDateFrom" class="form-label small mb-1">Batch Sent Date From</label><div class="input-group input-group-sm"><input type="text" id="txtApprovalSubmittedDateFrom" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="Batch sent date from" title="Format: dd-MMM-yyyy" /><span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerApprovalSubmittedDateFrom" class="inspection-native-date-overlay" aria-label="Open batch sent date from calendar" /></span></div></div>
                    <div class="inspection-date-control"><label for="txtApprovalSubmittedDateThru" class="form-label small mb-1">Batch Sent Date Thru</label><div class="input-group input-group-sm"><input type="text" id="txtApprovalSubmittedDateThru" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="Batch sent date thru" title="Format: dd-MMM-yyyy" /><span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerApprovalSubmittedDateThru" class="inspection-native-date-overlay" aria-label="Open batch sent date thru calendar" /></span></div></div>
                </div>
                <div id="inspectionApprovalVoidDateFilters" class="d-none d-flex flex-wrap align-items-end gap-2">
                    <div class="inspection-date-control"><label for="txtApprovalVoidDateFrom" class="form-label small mb-1">Void Date From</label><div class="input-group input-group-sm"><input type="text" id="txtApprovalVoidDateFrom" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="Void date from" title="Format: dd-MMM-yyyy" /><span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerApprovalVoidDateFrom" class="inspection-native-date-overlay" aria-label="Open void date from calendar" /></span></div></div>
                    <div class="inspection-date-control"><label for="txtApprovalVoidDateThru" class="form-label small mb-1">Void Date Thru</label><div class="input-group input-group-sm"><input type="text" id="txtApprovalVoidDateThru" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="Void date thru" title="Format: dd-MMM-yyyy" /><span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerApprovalVoidDateThru" class="inspection-native-date-overlay" aria-label="Open void date thru calendar" /></span></div></div>
                </div>
                </div>
                <div id="inspectionApprovalBatchActions" class="inspection-approval-actions mb-2">
                    <span class="small text-muted align-self-center me-1">Selected: <strong id="inspectionApprovalSelectedCount">0</strong></span>
                    <button type="button" id="btnInspectionApprovalPreview" class="btn btn-sm btn-outline-primary" disabled title="Select inspections to enable Preview"><i class="bi bi-file-earmark-excel me-1"></i>Preview</button>
                    <button type="button" id="btnCreateStandardApprovalBatch" class="btn btn-sm btn-outline-success d-none" disabled title="Select SPV-approved STANDARD or BATCH/PARAM inspections in one workflow mode"><i class="bi bi-send me-1"></i>Send to CHIEF</button>
                    <button type="button" id="btnApprovalSelectAll" class="btn btn-sm btn-outline-secondary" title="Select all filtered inspections" aria-label="Select all filtered inspections">Select All</button>
                    <button type="button" id="btnBatchApproveInspection" class="btn btn-sm btn-success" title="Approve selected inspections" aria-label="Approve selected inspections">Approve</button>
                    <button type="button" id="btnBatchVoidInspection" class="btn btn-sm btn-outline-danger" title="Void selected inspections" aria-label="Void selected inspections">Void</button>
                </div>
                <div class="inspection-approval-tab-row mb-2">
                    <ul class="nav nav-tabs inspection-approval-tabs mb-0" id="inspectionApprovalQueueTabs" role="tablist">
                        <li class="nav-item" role="presentation"><button type="button" class="nav-link active" id="btnInspectionApprovalOutstanding" role="tab" aria-selected="true">Outstanding <span id="inspectionApprovalOutstandingCount" class="badge text-bg-secondary ms-1">0</span></button></li>
                        <li class="nav-item" role="presentation"><button type="button" class="nav-link" id="btnInspectionApprovalApproved" role="tab" aria-selected="false">Approved <span id="inspectionApprovalApprovedCount" class="badge text-bg-secondary ms-1">0</span></button></li>
                        <li class="nav-item" role="presentation"><button type="button" class="nav-link" id="btnInspectionApprovalBatchSubmitted" role="tab" aria-selected="false">Batch Submitted <span id="inspectionApprovalBatchSubmittedCount" class="badge text-bg-secondary ms-1">0</span></button></li>
                        <li class="nav-item" role="presentation"><button type="button" class="nav-link" id="btnInspectionApprovalVoid" role="tab" aria-selected="false">Void <span id="inspectionApprovalVoidCount" class="badge text-bg-secondary ms-1">0</span></button></li>
                    </ul>
                </div>
            </div>
        
        <div class="modal fade" id="inspectionReportDownloadModal" tabindex="-1" aria-labelledby="inspectionReportDownloadTitle" aria-hidden="true">
            <div class="modal-dialog modal-lg modal-dialog-centered">
                <div class="modal-content" style="max-height:90vh;display:flex;flex-direction:column;">
                    <div class="modal-header">
                        <div>
                            <h5 class="modal-title mb-1" id="inspectionReportDownloadTitle">
                                <i class="bi bi-file-earmark-excel me-2 text-success"></i>Download Inspection Report
                            </h5>
                            <div class="small text-muted" id="inspectionReportDownloadSubtitle">
                                Pilih report yang ingin di-download.
                            </div>
                        </div>
                        <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Tutup"></button>
                    </div>
                    <div class="modal-body" style="min-height:0;overflow:hidden;display:flex;flex-direction:column;">
                        <div id="inspectionReportDownloadList" class="d-flex flex-column gap-2" style="max-height:calc(90vh - 190px);overflow-y:auto;overflow-x:hidden;overscroll-behavior:contain;padding-right:.25rem;" aria-live="polite"></div>
                    </div>
                    <div class="modal-footer">
                        <button type="button" class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Tutup</button>
                    </div>
                </div>
            </div>
        </div>
        <div id="inspectionApprovalPagerTop" class="chief-batch-pager mt-2">
    <small id="inspectionApprovalPageInfoTop" class="chief-batch-pager-info text-muted">0-0 of 0 inspections • Page 1 of 1 • 0 selected</small>
    <div class="chief-batch-pager-controls">
        <div class="chief-batch-page-size">
            <label for="inspectionApprovalPageSizeTop">Rows per page</label>
            <select id="inspectionApprovalPageSizeTop" class="form-select form-select-sm" aria-label="Records per page">
                <option value="10">10</option>
                <option value="20" selected>20</option>
                <option value="50">50</option>
                <option value="100">100</option>
            </select>
        </div>
        <div class="chief-batch-page-jump">
            <label for="inspectionApprovalGoToPageTop">Go to page</label>
            <div class="chief-batch-page-jump-input">
                <input type="number" id="inspectionApprovalGoToPageTop" class="form-control form-control-sm text-center" min="1" step="1" value="1" inputmode="numeric" aria-label="Go to page" max="1" />
                <span id="inspectionApprovalPageCountLabelTop">/ 1</span>
                <button type="button" id="inspectionApprovalGoToPageButtonTop" class="btn btn-sm btn-outline-primary">Go</button>
            </div>
        </div>
        <div class="chief-batch-page-navigation" role="group" aria-label="Inspection approval pages">
            <button type="button" id="inspectionApprovalFirstPageTop" class="btn btn-sm btn-outline-secondary" title="Go to first page" aria-label="First page" disabled>«</button>
            <button type="button" id="inspectionApprovalPrevPageTop" class="btn btn-sm btn-outline-secondary" title="Previous page" aria-label="Previous page" disabled>‹</button>
            <button type="button" id="inspectionApprovalNextPageTop" class="btn btn-sm btn-outline-secondary" title="Next page" aria-label="Next page" disabled>›</button>
            <button type="button" id="inspectionApprovalLastPageTop" class="btn btn-sm btn-outline-secondary" title="Go to last page" aria-label="Last page" disabled>»</button>
        </div>
    </div>
</div>
        <div class="table-responsive">
            
            <table id="inspectionApprovalTable" class="table table-sm table-hover align-middle">
                <thead><tr>
                    <th class="text-center text-nowrap">No.</th>
                    <th id="thInspectionApprovalSelectAll"><input type="checkbox" id="chkAllInspectionApproval" class="form-check-input" aria-label="Select all filtered inspections"></th>
                    <th role="button" tabindex="0" data-approval-sort="InspectionNo" class="text-nowrap">TRANS NO. <span class="approval-sort-indicator"></span></th><th role="button" tabindex="0" data-approval-sort="InspectionTypeCombined">Inspection Type <span class="approval-sort-indicator"></span></th>
                    <th role="button" tabindex="0" data-approval-sort="InspectionDate" class="text-nowrap">Date <span class="approval-sort-indicator"></span></th><th role="button" tabindex="0" data-approval-sort="ScheduledTime">Time <span class="approval-sort-indicator"></span></th><th role="button" tabindex="0" data-approval-sort="StartDateTime" class="text-nowrap">Start – End <span class="approval-sort-indicator"></span></th><th role="button" tabindex="0" data-approval-sort="TechnicianName">Technician <span class="approval-sort-indicator"></span></th><th id="thInspectionApprovalActionDate" class="text-nowrap">Approved / Sent</th><th>Status</th>
                </tr></thead>
                <tbody id="inspectionApprovalQueue"><tr><td colspan="11" class="text-muted py-3">Memuat antrean...</td></tr></tbody>
            </table>
        </div>
        
<div id="inspectionApprovalPager" class="chief-batch-pager mt-2">
    <small id="inspectionApprovalPageInfo" class="chief-batch-pager-info text-muted">0-0 of 0 inspections • Page 1 of 1 • 0 selected</small>
    <div class="chief-batch-pager-controls">
        <div class="chief-batch-page-size">
            <label for="inspectionApprovalPageSize">Rows per page</label>
            <select id="inspectionApprovalPageSize" class="form-select form-select-sm" aria-label="Records per page">
                <option value="10">10</option>
                <option value="20" selected>20</option>
                <option value="50">50</option>
                <option value="100">100</option>
            </select>
            
        </div>
        <div class="chief-batch-page-jump">
            <label for="inspectionApprovalGoToPage">Go to page</label>
            <div class="chief-batch-page-jump-input">
                <input type="number" id="inspectionApprovalGoToPage" class="form-control form-control-sm text-center" min="1" step="1" value="1" inputmode="numeric" aria-label="Go to page" max="1" />
                <span id="inspectionApprovalPageCountLabel">/ 1</span>
                <button type="button" id="inspectionApprovalGoToPageButton" class="btn btn-sm btn-outline-primary">Go</button>
            </div>
        </div>
        <div class="chief-batch-page-navigation" role="group" aria-label="Inspection approval pages">
            <button type="button" id="inspectionApprovalFirstPage" class="btn btn-sm btn-outline-secondary" title="Go to first page" aria-label="First page" disabled>«</button>
            <button type="button" id="inspectionApprovalPrevPage" class="btn btn-sm btn-outline-secondary" title="Previous page" aria-label="Previous page" disabled>‹</button>
            <button type="button" id="inspectionApprovalNextPage" class="btn btn-sm btn-outline-secondary" title="Next page" aria-label="Next page" disabled>›</button>
            <button type="button" id="inspectionApprovalLastPage" class="btn btn-sm btn-outline-secondary" title="Go to last page" aria-label="Last page" disabled>»</button>
        </div>
    </div>
</div>
    </div>

    <div id="inspectionApprovalDetailPanel" class="d-none">
        <div id="inspectionApprovalStickyHeader" class="inspection-approval-sticky mb-3">
            <div class="d-flex justify-content-between align-items-start flex-wrap gap-2 mb-2">
                <div class="min-w-0">
                    <h5 class="mb-1">Inspection Detail</h5>
                    <div id="inspectionApprovalDetailSubtitle" class="inspection-muted"></div>
                </div>
                <button type="button" id="btnBackToInspectionApprovalList" class="btn btn-sm btn-outline-secondary text-nowrap flex-shrink-0"><i class="bi bi-arrow-left"></i> Back to List</button>
            </div>
            <ul class="nav nav-tabs mb-2" role="tablist">
                <li class="nav-item"><button class="nav-link active" id="inspectionApprovalParamTab" data-bs-toggle="tab" data-bs-target="#inspectionApprovalParamPane" type="button" role="tab">PARAMETERS</button></li>
                <li class="nav-item"><button class="nav-link" id="inspectionApprovalChecklistTab" data-bs-toggle="tab" data-bs-target="#inspectionApprovalChecklistPane" type="button" role="tab">CHECKLIST</button></li>
            </ul>
            <div id="inspectionApprovalSectionNavHost" class="inspection-section-nav-host d-none"></div>
        </div>
        <section id="inspectionApprovalWorkflowPanelDetail" class="inspection-card border rounded-3 p-3 mb-3 d-none" aria-label="Approval Workflow">
            <div class="inspection-approval-workflow-heading">
                <i class="bi bi-diagram-3-fill text-primary" aria-hidden="true"></i>
                <span>APPROVAL WORKFLOW</span>
                <span class="inspection-approval-workflow-mode">BATCH INSPECTION</span>
            </div>
            <div id="inspectionApprovalWorkflowCardsDetail"></div>
        </section>
        <div class="tab-content">
            <div class="tab-pane fade show active" id="inspectionApprovalParamPane"><div id="inspectionApprovalParameters"></div></div>
            <div class="tab-pane fade" id="inspectionApprovalChecklistPane"><div id="inspectionApprovalDetail" class="small"></div></div>
        </div>
        <div class="mt-4 border-top pt-3" id="inspectionApprovalRemarkPanel">
            <label for="txtInspectionApprovalRemark" class="form-label fw-semibold">Supervisor Remark (optional)</label>
            <textarea id="txtInspectionApprovalRemark" class="form-control" rows="3" maxlength="500" placeholder="Catatan supervisor..."></textarea>
        </div>
        <div class="d-flex flex-wrap justify-content-end gap-2 mt-3">
            <button type="button" id="btnApproveInspection" class="btn btn-success">Approve</button>
            <button type="button" id="btnVoidInspection" class="btn btn-outline-danger">Void</button>
        </div>
    </div>
</div>

    <div id="chiefBatchPanel" class="inspection-card p-3 mb-3 d-none">
        <div id="chiefBatchListView">
            <div class="d-flex justify-content-between align-items-start flex-wrap gap-2 mb-3">
                <div>
                    <div class="text-uppercase text-success fw-bold inspection-muted">CHIEF</div>
                    <h5 class="mb-0">STANDARD Inspection Approval Batches</h5>
                    <div class="inspection-muted">Review all inspections assigned to your ProfitCenter and approve each batch.</div>
                </div>
                <div class="d-flex gap-2 flex-wrap">
                    <button type="button" id="btnSwitchToSpvApproval" class="btn btn-sm btn-outline-primary d-none" aria-label="Switch to SPV Approval workspace" title="Switch to SPV Approval"><i class="bi bi-arrow-left-right me-1"></i>SPV</button>
                    <button type="button" id="btnRefreshChiefBatchQueue" class="btn btn-sm btn-outline-primary">Refresh</button>
                </div>
            </div>
            <div class="chief-batch-filters d-flex flex-wrap align-items-end gap-2 mb-2">
                <div id="chiefBatchProfitCenterControl" class="inspection-filter-control d-none">
                    <label for="selChiefBatchProfitCenter" class="form-label small mb-1">Profit Center</label>
                    <select id="selChiefBatchProfitCenter" class="form-select form-select-sm"><option value="">All Profit Centers</option></select>
                </div>
                <div class="inspection-filter-control">
                    <label for="selChiefBatchSection" class="form-label small mb-1">Section</label>
                    <select id="selChiefBatchSection" class="form-select form-select-sm"><option value="">All authorized sections</option></select>
                </div>
                <div id="chiefBatchSpvDateFromFilter" class="inspection-date-control">
                    <label for="txtChiefBatchDateFrom" class="form-label small mb-1">SPV Approved From</label>
                    <div class="input-group input-group-sm">
                        <input type="text" id="txtChiefBatchDateFrom" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="SPV approved date from" title="Format: dd-MMM-yyyy" />
                        <span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerChiefBatchDateFrom" class="inspection-native-date-overlay" aria-label="Open SPV approved date from calendar" /></span>
                    </div>
                </div>
                <div id="chiefBatchSpvDateThruFilter" class="inspection-date-control">
                    <label for="txtChiefBatchDateThru" class="form-label small mb-1">SPV Approved Thru</label>
                    <div class="input-group input-group-sm">
                        <input type="text" id="txtChiefBatchDateThru" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="SPV approved date thru" title="Format: dd-MMM-yyyy" />
                        <span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerChiefBatchDateThru" class="inspection-native-date-overlay" aria-label="Open SPV approved date thru calendar" /></span>
                    </div>
                </div>
                <div id="chiefBatchOutstandingDateFilter" class="inspection-date-control d-none">
                    <label for="txtChiefOutstandingInspectionDate" class="form-label small mb-1">Inspection Date</label>
                    <div class="input-group input-group-sm">
                        <input type="text" id="txtChiefOutstandingInspectionDate" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="Inspection Date" title="Format: dd-MMM-yyyy" />
                        <span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerChiefOutstandingInspectionDate" class="inspection-native-date-overlay" aria-label="Open Inspection Date calendar" /></span>
                    </div>
                </div>
                <div id="chiefBatchOutstandingTypeFilter" class="inspection-filter-control d-none">
                    <label for="selChiefOutstandingInspectionType" class="form-label small mb-1">Inspection Type</label>
                    <select id="selChiefOutstandingInspectionType" class="form-select form-select-sm">
                        <option value="">All Inspection Types</option>
                    </select>
                </div>
                <div id="chiefBatchOutstandingDetailFilter" class="inspection-filter-control d-none">
                    <label for="selChiefOutstandingInspectionDetail" class="form-label small mb-1">Detail Type</label>
                    <select id="selChiefOutstandingInspectionDetail" class="form-select form-select-sm" disabled>
                        <option value="">All Detail Types</option>
                    </select>
                </div>
                <div id="chiefBatchOutstandingStatusFilter" class="inspection-filter-control d-none" style="max-width:260px;">
                    <label for="selChiefOutstandingInspectionStatus" class="form-label small mb-1">Status</label>
                    <select id="selChiefOutstandingInspectionStatus" class="form-select form-select-sm">
                        <option value="ALL">All</option>
                        <option value="MISSING">Belum Ada Inspeksi</option>
                        <option value="PENDING_SPV">Pending SPV</option>
                    </select>
                </div>
                <div id="chiefBatchApprovedDateFilters" class="d-flex flex-wrap align-items-end gap-2 d-none">
                    <div id="chiefBatchApprovedDateFromFilter" class="inspection-date-control">
                        <label for="txtChiefBatchApprovedDateFrom" class="form-label small mb-1">Chief Approved From</label>
                        <div class="input-group input-group-sm">
                            <input type="text" id="txtChiefBatchApprovedDateFrom" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="Chief approved date from" title="Format: dd-MMM-yyyy" />
                            <span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerChiefBatchApprovedDateFrom" class="inspection-native-date-overlay" aria-label="Open Chief approved date from calendar" /></span>
                        </div>
                    </div>
                    <div id="chiefBatchApprovedDateThruFilter" class="inspection-date-control">
                        <label for="txtChiefBatchApprovedDateThru" class="form-label small mb-1">Chief Approved Thru</label>
                        <div class="input-group input-group-sm">
                            <input type="text" id="txtChiefBatchApprovedDateThru" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="Chief approved date thru" title="Format: dd-MMM-yyyy" />
                            <span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerChiefBatchApprovedDateThru" class="inspection-native-date-overlay" aria-label="Open Chief approved date thru calendar" /></span>
                        </div>
                    </div>
                </div>
            </div>
            <div class="chief-batch-tab-row mb-2">
                <ul class="nav nav-tabs mb-0" id="chiefBatchStatusTabs" role="tablist">
                    <li class="nav-item"><button type="button" class="nav-link active" id="btnChiefBatchPending" aria-selected="true">Outstanding Batch</button></li>
                    <li class="nav-item"><button type="button" class="nav-link" id="btnChiefBatchApproved" aria-selected="false">Batch Approved</button></li>
                    <li class="nav-item"><button type="button" class="nav-link" id="btnChiefOutstandingInspection" aria-selected="false">Outstanding Inspection</button></li>
                </ul>
            </div>
            <div id="chiefOutstandingInspectionPanel" class="d-none">
                <div id="chiefOutstandingInspectionPagerTop" class="chief-batch-pager mt-2 mb-2 d-none">
                    <small id="chiefOutstandingInspectionPageInfoTop" class="chief-batch-pager-info text-muted">0-0 of 0 inspections • Page 1 of 1</small>
                    <div class="chief-batch-pager-controls">
                        <div class="chief-batch-page-size">
                            <label for="selChiefOutstandingInspectionPageSizeTop">Rows per page</label>
                            <select id="selChiefOutstandingInspectionPageSizeTop" class="form-select form-select-sm" aria-label="Inspections per page">
                                <option value="10">10</option>
                                <option value="20" selected>20</option>
                                <option value="50">50</option>
                                <option value="100">100</option>
                            </select>
                        </div>
                        <div class="chief-batch-page-jump">
                            <label for="txtChiefOutstandingInspectionGoPageTop">Go to page</label>
                            <div class="chief-batch-page-jump-input">
                                <input type="number" id="txtChiefOutstandingInspectionGoPageTop" class="form-control form-control-sm text-center" min="1" step="1" value="1" inputmode="numeric" aria-label="Go to page" max="1">
                                <span id="chiefOutstandingInspectionPageCountLabelTop">/ 1</span>
                                <button type="button" id="btnChiefOutstandingInspectionGoPageTop" class="btn btn-sm btn-outline-primary">Go</button>
                            </div>
                        </div>
                        <div class="chief-batch-page-navigation" role="group" aria-label="Outstanding inspection pages">
                            <button type="button" id="btnChiefOutstandingInspectionFirstPageTop" class="btn btn-sm btn-outline-secondary" title="Go to first page" aria-label="First page" disabled>«</button>
                            <button type="button" id="btnChiefOutstandingInspectionPrevPageTop" class="btn btn-sm btn-outline-secondary" title="Previous page" aria-label="Previous page" disabled>‹</button>
                            <button type="button" id="btnChiefOutstandingInspectionNextPageTop" class="btn btn-sm btn-outline-secondary" title="Next page" aria-label="Next page" disabled>›</button>
                            <button type="button" id="btnChiefOutstandingInspectionLastPageTop" class="btn btn-sm btn-outline-secondary" title="Go to last page" aria-label="Last page" disabled>»</button>
                        </div>
                    </div>
                </div>
                <div class="table-responsive">
                    <table id="chiefOutstandingInspectionTable" class="table table-sm table-hover align-middle chief-outstanding-inspection-table">
                        <colgroup>
                            <col style="width:6%" />
                            <col style="width:37%" />
                            <col style="width:39%" />
                            <col style="width:18%" />
                        </colgroup>
                        <thead><tr>
                            <th class="text-center">No.</th>
                            <th role="button" tabindex="0" data-chief-outstanding-sort="InspectionType" aria-sort="ascending">Inspection Type / Detail <span class="chief-batch-sort-indicator">↑</span></th>
                            <th>Schedule Time</th>
                            <th class="text-center">Status</th>
                        </tr></thead>
                        <tbody id="chiefOutstandingInspectionRows"><tr><td colspan="4" class="text-muted text-center py-3">Pilih tanggal inspeksi.</td></tr></tbody>
                    </table>
                </div>
                <div id="chiefOutstandingInspectionPager" class="chief-batch-pager mt-2 d-none">
                    <small id="chiefOutstandingInspectionPageInfo" class="chief-batch-pager-info text-muted">0-0 of 0 inspections • Page 1 of 1</small>
                    <div class="chief-batch-pager-controls">
                        <div class="chief-batch-page-size">
                            <label for="selChiefOutstandingInspectionPageSize">Rows per page</label>
                            <select id="selChiefOutstandingInspectionPageSize" class="form-select form-select-sm" aria-label="Inspections per page">
                                <option value="10">10</option>
                                <option value="20" selected>20</option>
                                <option value="50">50</option>
                                <option value="100">100</option>
                            </select>
                        </div>
                        <div class="chief-batch-page-jump">
                            <label for="txtChiefOutstandingInspectionGoPage">Go to page</label>
                            <div class="chief-batch-page-jump-input">
                                <input type="number" id="txtChiefOutstandingInspectionGoPage" class="form-control form-control-sm text-center" min="1" step="1" value="1" inputmode="numeric" aria-label="Go to page" max="1">
                                <span id="chiefOutstandingInspectionPageCountLabel">/ 1</span>
                                <button type="button" id="btnChiefOutstandingInspectionGoPage" class="btn btn-sm btn-outline-primary">Go</button>
                            </div>
                        </div>
                        <div class="chief-batch-page-navigation" role="group" aria-label="Outstanding inspection pages">
                            <button type="button" id="btnChiefOutstandingInspectionFirstPage" class="btn btn-sm btn-outline-secondary" title="Go to first page" aria-label="First page" disabled>«</button>
                            <button type="button" id="btnChiefOutstandingInspectionPrevPage" class="btn btn-sm btn-outline-secondary" title="Previous page" aria-label="Previous page" disabled>‹</button>
                            <button type="button" id="btnChiefOutstandingInspectionNextPage" class="btn btn-sm btn-outline-secondary" title="Next page" aria-label="Next page" disabled>›</button>
                            <button type="button" id="btnChiefOutstandingInspectionLastPage" class="btn btn-sm btn-outline-secondary" title="Go to last page" aria-label="Last page" disabled>»</button>
                        </div>
                    </div>
                </div>
            </div>
            <div id="chiefBatchQueuePagerTop" class="chief-batch-pager mt-2 mb-2">
                <small id="chiefBatchQueuePageInfoTop" class="chief-batch-pager-info text-muted">0-0 of 0 batches • Page 1 of 1</small>
                <div class="chief-batch-pager-controls">
                    <div class="chief-batch-page-size">
                        <label for="selChiefBatchQueuePageSizeTop">Rows per page</label>
                        <select id="selChiefBatchQueuePageSizeTop" class="form-select form-select-sm" aria-label="Batches per page">
                            <option value="10">10</option>
                            <option value="20" selected>20</option>
                            <option value="50">50</option>
                            <option value="100">100</option>
                        </select>
                    </div>
                    <div class="chief-batch-page-jump">
                        <label for="txtChiefBatchQueueGoPageTop">Go to page</label>
                        <div class="chief-batch-page-jump-input">
                            <input type="number" id="txtChiefBatchQueueGoPageTop" class="form-control form-control-sm text-center" min="1" step="1" value="1" inputmode="numeric" aria-label="Go to page" max="1">
                            <span id="chiefBatchQueuePageCountLabelTop">/ 1</span>
                            <button type="button" id="btnChiefBatchQueueGoPageTop" class="btn btn-sm btn-outline-primary">Go</button>
                        </div>
                    </div>
                    <div class="chief-batch-page-navigation" role="group" aria-label="Chief batch list pages">
                        <button type="button" id="btnChiefBatchQueueFirstPageTop" class="btn btn-sm btn-outline-secondary" title="Go to first page" aria-label="First page" disabled>«</button>
                        <button type="button" id="btnChiefBatchQueuePrevPageTop" class="btn btn-sm btn-outline-secondary" title="Previous page" aria-label="Previous page" disabled>‹</button>
                        <button type="button" id="btnChiefBatchQueueNextPageTop" class="btn btn-sm btn-outline-secondary" title="Next page" aria-label="Next page" disabled>›</button>
                        <button type="button" id="btnChiefBatchQueueLastPageTop" class="btn btn-sm btn-outline-secondary" title="Go to last page" aria-label="Last page" disabled>»</button>
                    </div>
                </div>
            </div>
            <div id="chiefBatchQueueGrid" class="table-responsive">
                <table class="table table-sm table-hover align-middle">
                    <colgroup>
                        <col style="width:44px" />
                        <col style="width:80px" />
                        <col style="width:132px" />
                        <col style="width:160px" />
                        <col style="width:125px" />
                        <col style="width:112px" />
                        <col style="width:130px" />
                        <col style="width:110px" />
                    </colgroup>
                    <thead><tr>
                        <th class="text-center" style="width:44px">No.</th>
                        <th role="button" tabindex="0" data-chief-batch-sort="BatchNo" aria-sort="none">Batch <span class="chief-batch-sort-indicator">↕</span></th>
                        <th role="button" tabindex="0" data-chief-batch-sort="SectionID" aria-sort="none">Section <span class="chief-batch-sort-indicator">↕</span></th>
                        <th role="button" tabindex="0" data-chief-batch-sort="SPVApprovedDate" aria-sort="descending">SPV Approved <span class="chief-batch-sort-indicator">↕</span></th>
                        <th role="button" tabindex="0" data-chief-batch-sort="ChiefApprovedDate" aria-sort="none">Chief Approved <span class="chief-batch-sort-indicator">↕</span></th>
                        <th role="button" tabindex="0" data-chief-batch-sort="InspectionCount" aria-sort="none" class="text-end">Inspection <span class="chief-batch-sort-indicator">↕</span></th>
                                                <th role="button" tabindex="0" data-chief-batch-sort="SentDate" aria-sort="none">Sent <span class="chief-batch-sort-indicator">↕</span></th>
                        <th role="button" tabindex="0" data-chief-batch-sort="BatchStatus" aria-sort="none" class="text-center">Status <span class="chief-batch-sort-indicator">↕</span></th>
                    </tr></thead>
                    <tbody id="chiefBatchQueue"><tr><td colspan="8" class="text-muted text-center py-3">Loading...</td></tr></tbody>
                </table>
            </div>
            <div id="chiefBatchQueueCards" class="d-none" aria-label="Chief approval batches"></div>
            <div id="chiefBatchQueuePager" class="chief-batch-pager mt-2">
                <small id="chiefBatchQueuePageInfo" class="chief-batch-pager-info text-muted">0-0 of 0 batches • Page 1 of 1</small>
                <div class="chief-batch-pager-controls">
                    <div class="chief-batch-page-size">
                        <label for="selChiefBatchQueuePageSize">Rows per page</label>
                        <select id="selChiefBatchQueuePageSize" class="form-select form-select-sm" aria-label="Batches per page">
                            <option value="10">10</option>
                            <option value="20" selected>20</option>
                            <option value="50">50</option>
                            <option value="100">100</option>
                        </select>
                    </div>
                    <div class="chief-batch-page-jump">
                        <label for="txtChiefBatchQueueGoPage">Go to page</label>
                        <div class="chief-batch-page-jump-input">
                            <input type="number" id="txtChiefBatchQueueGoPage" class="form-control form-control-sm text-center" min="1" step="1" value="1" inputmode="numeric" aria-label="Go to page" max="1">
                            <span id="chiefBatchQueuePageCountLabel">/ 1</span>
                            <button type="button" id="btnChiefBatchQueueGoPage" class="btn btn-sm btn-outline-primary">Go</button>
                        </div>
                    </div>
                    <div class="chief-batch-page-navigation" role="group" aria-label="Chief batch list pages">
                        <button type="button" id="btnChiefBatchQueueFirstPage" class="btn btn-sm btn-outline-secondary" title="Go to first page" aria-label="First page" disabled>«</button>
                        <button type="button" id="btnChiefBatchQueuePrevPage" class="btn btn-sm btn-outline-secondary" title="Previous page" aria-label="Previous page" disabled>‹</button>
                        <button type="button" id="btnChiefBatchQueueNextPage" class="btn btn-sm btn-outline-secondary" title="Next page" aria-label="Next page" disabled>›</button>
                        <button type="button" id="btnChiefBatchQueueLastPage" class="btn btn-sm btn-outline-secondary" title="Go to last page" aria-label="Last page" disabled>»</button>
                    </div>
                </div>
            </div>
        </div>
        <div id="chiefBatchDetailView" class="d-none">
            <div class="chief-batch-detail-heading mb-2">
                <div>
                    <div class="text-uppercase text-success fw-bold inspection-muted">CHIEF BATCH DETAIL</div>
                    <h5 class="mb-1" id="chiefBatchDetailTitle">Approval Batch</h5>
                    <div id="chiefBatchDetailSubtitle" class="inspection-muted"></div>
                </div>
            </div>
            <div class="chief-batch-detail-primary-actions mb-2">
                <button type="button" id="btnBackToChiefBatchList" class="btn btn-sm btn-outline-secondary"><i class="bi bi-arrow-left me-1"></i>Back to Batches</button>
                <button type="button" id="btnPreviewChiefBatchReports" class="btn btn-sm btn-outline-primary"><i class="bi bi-file-earmark-excel me-1"></i>Preview Reports</button>
                <button type="button" id="btnRecoverChiefBatchReports" class="btn btn-sm btn-outline-warning d-none" title="Repair missing inspection reports" aria-label="Repair missing inspection reports"><i class="bi bi-arrow-repeat me-1"></i>Repair Reports</button>
            </div>
            <div class="d-flex flex-wrap gap-2 mb-3 chief-batch-detail-bulk-actions">
                <span class="small text-muted align-self-center">Selected: <strong id="chiefBatchVoidSelectionCount">0</strong></span>
                <button type="button" id="btnVoidSelectedChiefBatch" class="btn btn-sm btn-outline-danger d-none"><i class="bi bi-x-circle me-1"></i>Void Selected</button>
                <button type="button" id="btnVoidAllChiefBatch" class="btn btn-sm btn-danger d-none"><i class="bi bi-trash3 me-1"></i>Void All</button>
                <button type="button" id="btnApproveChiefBatch" class="btn btn-sm btn-success"><i class="bi bi-check-circle me-1"></i>Approve Batch</button>
            </div>
            <div class="chief-batch-detail-filters d-flex flex-wrap align-items-end gap-2 mb-2">
                <div class="inspection-filter-control">
                    <label for="selChiefBatchInspectionType" class="form-label small mb-1">Inspection Type</label>
                    <select id="selChiefBatchInspectionType" class="form-select form-select-sm"><option value="">All types</option></select>
                </div>
                <div class="inspection-filter-control">
                    <label for="selChiefBatchInspectionDetail" class="form-label small mb-1">Inspection Detail</label>
                    <select id="selChiefBatchInspectionDetail" class="form-select form-select-sm"><option value="">All details</option></select>
                </div>
            </div>
            <div id="chiefBatchInspectionGrid" class="table-responsive">
                <table class="table table-sm table-hover align-middle">
                    <thead><tr>
                        <th class="chief-batch-void-select-col"><input type="checkbox" id="chkSelectAllChiefBatchVoid" aria-label="Select all inspections on this page" /></th>
                        <th>No.</th>
                        <th role="button" tabindex="0" data-chief-inspection-sort="InspectionNo" aria-sort="ascending">Inspect No. <span class="chief-inspection-sort-indicator">↕</span></th>
                        <th role="button" tabindex="0" data-chief-inspection-sort="InspectionTypeCombined" aria-sort="none">Inspection Type <span class="chief-inspection-sort-indicator">↕</span></th>
                        <th role="button" tabindex="0" data-chief-inspection-sort="TechnicianName" aria-sort="none">Technician <span class="chief-inspection-sort-indicator">↕</span></th>
                        <th role="button" tabindex="0" data-chief-inspection-sort="ApprovedDate" aria-sort="none">SPV Approved <span class="chief-inspection-sort-indicator">↕</span></th>
                    </tr></thead>
                    <tbody id="chiefBatchInspectionRows"><tr><td colspan="6" class="text-muted text-center py-3">Select a batch.</td></tr></tbody>
                </table>
            </div>
            <div id="chiefBatchInspectionCards" aria-label="Chief batch inspections"></div>
            <div id="chiefBatchInspectionPager" class="chief-batch-pager mt-2">
                <small id="chiefBatchInspectionPageInfo" class="chief-batch-pager-info text-muted">0 inspections</small>
                <div class="chief-batch-pager-controls">
                    <div class="chief-batch-page-size">
                        <label for="selChiefBatchPageSize">Rows per page</label>
                        <select id="selChiefBatchPageSize" class="form-select form-select-sm" aria-label="Records per page">
                            <option value="10">10</option>
                            <option value="20" selected>20</option>
                            <option value="50">50</option>
                            <option value="100">100</option>
                        </select>
                    </div>
                    <div class="chief-batch-page-jump">
                        <label for="txtChiefBatchGoPage">Go to page</label>
                        <div class="chief-batch-page-jump-input">
                            <input type="number" id="txtChiefBatchGoPage" class="form-control form-control-sm text-center" min="1" step="1" value="1" inputmode="numeric" aria-label="Go to page" />
                            <span id="chiefBatchPageCountLabel">/ 1</span>
                            <button type="button" id="btnChiefBatchGoPage" class="btn btn-sm btn-outline-primary">Go</button>
                        </div>
                    </div>
                    <div class="chief-batch-page-navigation" role="group" aria-label="Chief batch inspection pages">
                        <button type="button" id="btnChiefBatchTopPage" class="btn btn-sm btn-outline-secondary" title="Go to first page" aria-label="First page" disabled>«</button>
                        <button type="button" id="btnChiefBatchPrevPage" class="btn btn-sm btn-outline-secondary" title="Previous page" aria-label="Previous page" disabled>‹</button>
                        <button type="button" id="btnChiefBatchNextPage" class="btn btn-sm btn-outline-secondary" title="Next page" aria-label="Next page" disabled>›</button>
                        <button type="button" id="btnChiefBatchBottomPage" class="btn btn-sm btn-outline-secondary" title="Go to last page" aria-label="Last page" disabled>»</button>
                    </div>
                </div>
            </div>
        </div>
    </div>

    <div class="modal fade" id="chiefBatchVoidModal" tabindex="-1" aria-hidden="true">
        <div class="modal-dialog modal-dialog-centered">
            <div class="modal-content">
                <div class="modal-header">
                    <h5 class="modal-title" id="chiefBatchVoidTitle">Void Inspeksi</h5>
                    <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button>
                </div>
                <div class="modal-body">
                    <div id="chiefBatchVoidDescription" class="small text-muted mb-3"></div>
                    <label for="txtChiefBatchVoidRemark" class="form-label">Alasan Void (wajib)</label>
                    <textarea id="txtChiefBatchVoidRemark" class="form-control" rows="4" maxlength="500" placeholder="Masukkan alasan pengembalian ke Staff..."></textarea>
                    <div id="chiefBatchVoidError" class="text-danger small mt-2 d-none"></div>
                    <div class="form-text">Inspeksi akan kembali menjadi DRAFT milik teknisi. Batch yang sudah Approved tidak dapat di-Void.</div>
                </div>
                <div class="modal-footer">
                    <button type="button" class="btn btn-outline-secondary" data-bs-dismiss="modal">Batal</button>
                    <button type="button" id="btnConfirmChiefBatchVoid" class="btn btn-danger">Konfirmasi Void</button>
                </div>
            </div>
        </div>
    </div>

    <div class="modal fade" id="inspectionReasonCancelModal" tabindex="-1" aria-hidden="true">
        <div class="modal-dialog modal-dialog-centered">
            <div class="modal-content">
                <div class="modal-header">
                    <h5 class="modal-title" id="inspectionReasonCancelTitle">Reason Cancel</h5>
                    <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button>
                </div>
                <div class="modal-body">
                    <label for="txtInspectionReasonCancel" class="form-label">Reason Cancel (wajib)</label>
                    <textarea id="txtInspectionReasonCancel" class="form-control" rows="4" maxlength="500" placeholder="Masukkan alasan pembatalan..."></textarea>
                    <div class="form-text">Maksimal 500 karakter.</div>
                    <div id="inspectionReasonCancelError" class="text-danger small mt-2 d-none"></div>
                </div>
                <div class="modal-footer">
                    <button type="button" class="btn btn-outline-secondary" data-bs-dismiss="modal">Batal</button>
                    <button type="button" id="btnConfirmInspectionReasonCancel" class="btn btn-danger">Lanjutkan</button>
                </div>
            </div>
        </div>
    </div>

    <div class="modal fade" id="inspectionApprovalActionModal" tabindex="-1" aria-hidden="true">
        <div class="modal-dialog"><div class="modal-content">
            <div class="modal-header"><h5 class="modal-title" id="inspectionApprovalActionTitle">Approval action</h5><button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button></div>
            <div class="modal-body">
                <div id="inspectionApprovalActionDescription" class="small text-muted mb-3"></div>
                <label for="txtInspectionApprovalActionRemark" class="form-label" id="lblInspectionApprovalActionRemark">Remark</label>
                <textarea id="txtInspectionApprovalActionRemark" class="form-control" rows="4" maxlength="500"></textarea>
                <div id="inspectionApprovalActionError" class="text-danger small mt-2 d-none"></div>
            </div>
            <div class="modal-footer"><button type="button" class="btn btn-outline-secondary" data-bs-dismiss="modal">Cancel</button><button type="button" id="btnConfirmInspectionApprovalAction" class="btn btn-primary">Confirm</button></div>
        </div></div>
    </div>

    <div id="inspectionScrollTools" aria-label="Quick scroll controls"
         style="position:fixed!important;right:14px;bottom:22px;top:auto;left:auto;z-index:2070;display:none;flex-direction:column;gap:.45rem;pointer-events:none;">
        <button type="button" id="inspectionScrollUp" class="btn btn-light border" title="Scroll to top" aria-label="Scroll to top"><i class="bi bi-chevron-up" aria-hidden="true"></i></button>
        <button type="button" id="inspectionScrollDown" class="btn btn-light border" title="Scroll to bottom" aria-label="Scroll to bottom"><i class="bi bi-chevron-down" aria-hidden="true"></i></button>
    </div>

    <div id="inspectionRecordsPanel" class="inspection-card p-3 mb-3">
        <div class="d-flex justify-content-between align-items-center mb-2">
            <div>
                <div class="text-uppercase text-primary fw-bold inspection-muted">Inspection Records</div>
                <h6 class="mb-0">Daftar inspeksi</h6>
            </div>
            <button type="button" class="btn btn-sm btn-primary" id="btnNewInspection">
                <i class="bi bi-plus-circle"></i> New
            </button>
        </div>
        <div class="inspection-record-tabbar mb-2">
            <ul class="nav nav-tabs mb-0" id="inspectionRecordTabs" role="tablist">
                <li class="nav-item" role="presentation">
                    <button class="nav-link active" id="inspectionDraftTab" data-bs-toggle="tab" data-bs-target="#inspectionDraftPane" type="button" role="tab">DRAFT</button>
                </li>
                <li class="nav-item" role="presentation">
                    <button class="nav-link" id="inspectionSubmittedTab" data-bs-toggle="tab" data-bs-target="#inspectionSubmittedPane" type="button" role="tab">SUBMITTED</button>
                </li>
            </ul>
        </div>
        <div id="inspectionSubmittedFilters" class="inspection-approval-toolbar d-none mb-3">
            <div class="d-flex flex-wrap align-items-end gap-2 mb-0">
                <div class="inspection-date-control">
                    <label for="txtSubmittedFrom" class="form-label small mb-1">From</label>
                    <div class="input-group input-group-sm"><input type="text" id="txtSubmittedFrom" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="Submitted date from" /><span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerSubmittedFrom" class="inspection-native-date-overlay" aria-label="Open submitted date from calendar" /></span></div>
                </div>
                <div class="inspection-date-control">
                    <label for="txtSubmittedThru" class="form-label small mb-1">Thru</label>
                    <div class="input-group input-group-sm"><input type="text" id="txtSubmittedThru" inputmode="text" placeholder="dd-MMM-yyyy" autocomplete="off" class="form-control" aria-label="Submitted date thru" /><span class="input-group-text inspection-date-picker-trigger"><i class="bi bi-calendar3" aria-hidden="true"></i><input type="date" id="pickerSubmittedThru" class="inspection-native-date-overlay" aria-label="Open submitted date thru calendar" /></span></div>
                </div>
                <div id="submittedSaProfitCenterWrap" class="inspection-filter-control d-none"><label for="selSubmittedProfitCenter" class="form-label small mb-1">Profit Center</label><select id="selSubmittedProfitCenter" class="form-select form-select-sm"><option value="">All profit centers</option></select></div>
                <div id="submittedSaSectionWrap" class="inspection-filter-control d-none"><label for="selSubmittedSection" class="form-label small mb-1">Section</label><select id="selSubmittedSection" class="form-select form-select-sm"><option value="">All sections</option></select></div>
                                <div class="inspection-filter-control"><label for="selSubmittedType" class="form-label small mb-1">Inspection Type</label><select id="selSubmittedType" class="form-select form-select-sm"><option value="">All types</option></select></div>
                <div class="inspection-filter-control"><label for="selSubmittedDetail" class="form-label small mb-1">Detail Code</label><select id="selSubmittedDetail" class="form-select form-select-sm"><option value="">All details</option></select></div>
                <div class="inspection-filter-control"><label for="selSubmittedScheduleTime" class="form-label small mb-1">Schedule Time</label><select id="selSubmittedScheduleTime" class="form-select form-select-sm"><option value="">All schedules</option></select></div>
            </div>
        </div>
        <div id="inspectionSubmittedActions" class="inspection-approval-actions mb-2 d-none">
            <span class="small text-muted align-self-center me-1">Selected: <strong id="staffSubmittedSelectedCount">0</strong></span>
            <button type="button" id="btnPreviewStaffSubmitted" class="btn btn-sm btn-outline-primary" disabled title="Select submitted inspections to enable Preview"><i class="bi bi-file-earmark-excel me-1"></i>Preview</button>
        </div>
        <div class="tab-content">
            <div class="tab-pane fade show active" id="inspectionDraftPane" role="tabpanel">
                <div id="inspectionDraftList" class="small">
                    <div class="text-muted py-2">Memuat draft...</div>
                </div>
            </div>
            <div class="tab-pane fade" id="inspectionSubmittedPane" role="tabpanel">
                <div id="inspectionSubmittedList" class="small">
                    <div class="text-muted py-2">Memuat inspeksi submitted...</div>
                </div>
            </div>
        </div>
    </div>

    <div id="inspectionInputPanel" class="d-none">
    <div id="inspectionEditorStickyHeader" class="inspection-editor-sticky mb-2"><div class="inspection-form-header d-flex align-items-center justify-content-between flex-wrap gap-2 mb-2">
        <div class="d-flex align-items-center gap-2 min-w-0">
            <h6 id="inspectionFormTitle" class="mb-0 text-truncate">Checklist</h6>
            <button type="button" id="btnInspectionFormInfo" class="btn btn-sm btn-outline-secondary py-0 px-2 flex-shrink-0" aria-label="Informasi inspeksi"><i class="bi bi-info-circle-fill"></i></button>
        </div>
        <div class="inspection-entry-header-actions d-flex align-items-center justify-content-end flex-wrap gap-2">
            <div class="inspection-entry-heading text-end"><div class="fw-semibold">Inspection Entry</div><div class="inspection-muted" id="inspectionConnectionLabel">Offline-ready</div></div>
            <button type="button" id="btnBackToInspectionRecords" class="btn btn-sm btn-outline-secondary d-none text-nowrap"><i class="bi bi-arrow-left"></i> Back to List</button>
        </div>
    </div><ul id="inspectionEditorTabs" class="nav nav-tabs mb-2 d-none" role="tablist"><li class="nav-item"><button type="button" id="btnInspectionParamTab" class="nav-link" role="tab">PARAM</button></li><li class="nav-item"><button type="button" id="btnInspectionChecklistTab" class="nav-link active" role="tab">CHECKLIST</button></li><li class="nav-item"><button type="button" id="btnInspectionMapTab" class="nav-link" role="tab"><i class="bi bi-map me-1"></i>MAP</button></li></ul><div id="inspectionSectionNavHost" class="inspection-section-nav-host d-none"></div></div>
    
    <div id="inspectionParamsPane">
    <div id="inspectionParameterNotice" class="alert alert-info d-flex align-items-start gap-2 py-2 px-3 mb-2 small" role="note">
        <i class="bi bi-info-circle-fill flex-shrink-0 mt-1" aria-hidden="true"></i>
        <div><strong>Petunjuk:</strong> Pilih Inspection Type, template, detail inspeksi, lalu jam jadwal. Data tersimpan di perangkat dan hanya disinkronkan oleh teknisi pemiliknya.</div>
    </div>
    <div id="inspectionStartPanel" class="inspection-card p-3 mb-3">
        <div class="inspection-step mb-3">
            <div class="fw-bold">1. Inspection Type</div>
            <div class="inspection-muted">Pilih jenis inspeksi sesuai Section login.</div>
        </div>
        <div class="mb-3">
            <label for="selInspectionType" class="form-label small fw-semibold">Inspection Type</label>
            <select id="selInspectionType" class="form-select form-select-sm">
                <option value="">Pilih Inspection Type...</option>
            </select>
        </div>

        <div class="inspection-step mb-3">
            <div class="fw-bold">2. Template</div>
            <div class="inspection-muted">Hanya template Inspection yang sesuai Type dan Section.</div>
        </div>
        <div class="mb-3">
            <label for="selInspectionTemplate" class="form-label small fw-semibold">Inspection Template</label>
            <select id="selInspectionTemplate" class="form-select form-select-sm" disabled>
                <option value="">Pilih template...</option>
            </select>
        </div>

        <div class="inspection-step mb-3">
            <div class="fw-bold">3. Inspection Detail</div>
            <div class="inspection-muted">Pilih lokasi atau objek yang akan diperiksa.</div>
        </div>
        <div class="mb-3">
            <label for="selInspectionDetailDropdownButton" class="form-label small fw-semibold">Inspection Detail</label>
            <div id="inspectionDetailDropdown" class="dropdown">
                <button type="button" id="selInspectionDetailDropdownButton"
                        class="form-select form-select-sm text-start"
                        data-bs-toggle="dropdown" data-bs-auto-close="outside"
                        aria-expanded="false" disabled>
                    Pilih detail...
                </button>
                <div class="dropdown-menu w-100 p-2" aria-labelledby="selInspectionDetailDropdownButton">
                    <input type="search" id="txtInspectionDetailSearch"
                           class="form-control form-control-sm mb-2"
                           placeholder="Cari Detail Code atau nama lokasi..."
                           autocomplete="off" disabled />
                    <div id="inspectionDetailDropdownOptions" class="overflow-auto" style="max-height: 280px;"></div>
                </div>
            </div>
            <select id="selInspectionDetail" class="d-none" aria-hidden="true" tabindex="-1">
                <option value="">Pilih detail...</option>
            </select>
        </div>
        <div id="inspectionAvailabilityPanel" class="mb-3">
            <label for="selInspectionAvailability" class="form-label small fw-semibold">Inspection Availability</label>
            <select id="selInspectionAvailability" class="form-select form-select-sm">
                <option value="AVAILABLE">Dapat dilakukan inspeksi</option>
                <option value="EXCEPTION">Tidak dapat dilakukan inspeksi (Exception)</option>
            </select>
        </div>
        <div id="inspectionExceptionDetailPanel" class="mb-3 d-none">
            <div class="row g-2">
                <div class="col-12">
                    <label for="selInspectionExceptionReason" class="form-label small fw-semibold">Exception Reason</label>
                    <select id="selInspectionExceptionReason" class="form-select form-select-sm">
                        <option value="">Pilih alasan...</option>
                        <option value="UNDER_REPAIR">Under Repair / Dalam Perbaikan</option>
                        <option value="OUT_OF_SERVICE">Out of Service / Breakdown</option>
                        <option value="ACCESS_RESTRICTED">Access Restricted</option>
                        <option value="OTHER">Other</option>
                    </select>
                </div>
            </div>
        </div>
        <div id="inspectionTenantPanel" class="mb-3 d-none">
            <div class="row g-2">
                <div class="col-12">
                    <label for="selInspectionTenantDropdownButton" class="form-label small fw-semibold">Tenant</label>
                    <div id="inspectionTenantDropdown" class="dropdown">
                        <button type="button" id="selInspectionTenantDropdownButton"
                                class="form-select form-select-sm text-start"
                                data-bs-toggle="dropdown" data-bs-auto-close="outside"
                                aria-expanded="false" disabled>
                            Pilih tenant...
                        </button>
                        <div class="dropdown-menu w-100 p-2" aria-labelledby="selInspectionTenantDropdownButton">
                            <input type="search" id="txtInspectionTenantSearch"
                                   class="form-control form-control-sm mb-2"
                                   placeholder="Cari Tenant ID atau nama tenant..."
                                   autocomplete="off" disabled />
                            <div id="inspectionTenantDropdownOptions" class="overflow-auto" style="max-height: 280px;"></div>
                        </div>
                    </div>
                    <select id="selInspectionTenant" class="d-none" aria-hidden="true" tabindex="-1">
                        <option value="">Pilih tenant...</option>
                    </select>
                </div>
                <div class="col-12">
                    <label for="selInspectionSuite" class="form-label small fw-semibold">Suite No</label>
                    <select id="selInspectionSuite" class="form-select form-select-sm" disabled>
                        <option value="">Pilih tenant terlebih dahulu...</option>
                    </select>
                </div>
            </div>
            <div class="inspection-muted mt-1">Tenant dan Suite No wajib dipilih untuk detail inspeksi per tenant.</div>
        </div>
        <div class="inspection-step mb-3">
            <div class="fw-bold">4. Schedule Time</div>
            <div class="inspection-muted">Pilih jam sesuai jadwal detail. Jika detail tidak memiliki jadwal, inspeksi akan dicatat sebagai Tanpa Jadwal.</div>
        </div>
        <div class="mb-3">
            <label for="selInspectionScheduleTime" class="form-label small fw-semibold">Schedule Time</label>
            <select id="selInspectionScheduleTime" class="form-select form-select-sm" disabled>
                <option value="">Pilih jam...</option>
            </select>
            <div id="inspectionScheduleHint" class="inspection-muted mt-1"></div>
        </div>

        <div class="mb-3">
            <label for="txtInspectionDate" class="form-label small fw-semibold">Tanggal inspeksi</label>
            <input id="txtInspectionDate" type="text" inputmode="text" placeholder="dd-MMM-yyyy" class="form-control form-control-sm" disabled readonly aria-readonly="true" />
        </div>
        <div id="inspectionStartButtonRow"><button type="button" id="btnStartInspection" class="btn btn-primary w-100" disabled><i class="bi bi-clipboard-check"></i> Start Checklist</button></div>
    </div>
    </div>
    <div id="inspectionMapWorkspace" class="inspection-map-workspace d-none">
        <section id="inspectionApprovalWorkflowPanel" class="inspection-card d-none" aria-label="Approval Workflow">
            <div class="inspection-approval-workflow-heading">
                <i class="bi bi-diagram-3-fill text-primary" aria-hidden="true"></i>
                <span>APPROVAL WORKFLOW</span>
                <span class="inspection-approval-workflow-mode">LIGHTNING DAILY</span>
            </div>
            <div id="inspectionApprovalWorkflowCards"></div>
        </section>
        <div id="inspectionMapStickyStack" class="inspection-map-sticky-stack">
        <div id="inspectionMapScheduleToolbarRow" class="inspection-map-schedule-toolbar-row">
            <div id="inspectionLightningScheduleTabs" class="inspection-lightning-schedule-tabs nav nav-tabs d-none" role="tablist" aria-label="Jadwal inspeksi harian"></div>
        <div class="inspection-map-toolbar">
            <div class="inspection-map-actions">
                <button type="button" id="btnInspectionPointNavigator" class="btn btn-sm btn-outline-primary" title="Cari dan navigasi semua Inspection Point"><i class="bi bi-list-ul me-1"></i><span class="inspection-point-navigator-button-label">Navigator</span></button>
                <button type="button" id="btnInspectionNextPending" class="btn btn-sm btn-outline-warning" title="Buka titik wajib berikutnya" aria-label="Next Wajib"><i class="bi bi-arrow-right-circle"></i><span class="inspection-map-action-label">Next Wajib</span></button>
                <button type="button" id="btnInspectionMapReset" class="btn btn-sm btn-outline-secondary" title="Reset map"><i class="bi bi-arrows-fullscreen"></i></button>
                <button type="button" id="btnDeleteInspectionBatchDraft" class="btn btn-sm btn-outline-danger d-none" title="Hapus draft batch dari perangkat" aria-label="Delete Draft Batch">
                    <i class="bi bi-trash"></i><span class="inspection-map-action-label">Delete Draft Batch</span>
                </button>
                <div class="inspection-map-option-info">
                    <button type="button" id="btnInspectionMapOptionInfo" class="btn btn-sm btn-outline-secondary d-none" title="Lihat ringkasan semua denah untuk jadwal aktif" aria-label="Ringkasan jadwal aktif" aria-expanded="false" aria-controls="inspectionMapOptionSummaryHost">
                        <i class="bi bi-info-circle"></i>
                    </button>
                    <div id="inspectionMapOptionSummaryHost" class="inspection-map-option-summary-host d-none" role="region" aria-label="Ringkasan semua denah untuk jadwal aktif">
                        <div class="small fw-semibold text-muted mb-1"><i class="bi bi-bar-chart-line me-1"></i>Ringkasan Semua Denah</div>
                        <div class="inspection-map-option-summary"></div>
                    </div>
                </div>
            </div>
        </div>
        </div>
        <div id="inspectionDynamicPointEntry" class="inspection-dynamic-point-entry d-none px-3 py-2 border-bottom">
            <div class="d-flex flex-wrap align-items-center justify-content-between gap-2">
                <div class="small text-muted">
                    <i class="bi bi-bicycle me-1 text-primary"></i>
                    <strong class="text-body">Daftar Motor</strong>
                    <span class="ms-1">Isi Nopol langsung pada baris kendaraan. Setiap motor memiliki checklist dan foto sendiri.</span>
                </div>
            </div>
        </div>
        <div id="inspectionMapSummaryHost" class="px-3 pb-2 d-none"></div>
        <div id="inspectionMapPicker" class="inspection-map-picker p-3">
            <div class="inspection-map-picker-heading mb-1 d-flex align-items-baseline gap-2">
                <span class="inspection-map-eyebrow">DENAH</span>
                <span class="small text-muted">Pilih lokasi inspeksi</span>
            </div>
            <div id="inspectionMapCards" class="inspection-map-choice-grid"></div>
        </div>
        </div>
        <div class="inspection-map-content d-none" id="inspectionMapContent">
            <div class="inspection-map-panel">
                <div id="inspectionMapCanvas" class="inspection-map-canvas" aria-label="Inspection map">
                    <div class="inspection-map-zoom-tools" aria-label="Map zoom controls">
                        <button type="button" id="btnInspectionMapZoomOut" class="btn btn-sm btn-light border" title="Zoom out" aria-label="Zoom out"><i class="bi bi-zoom-out"></i></button>
                        <span id="inspectionMapZoomLabel" class="inspection-map-zoom-label">100%</span>
                        <button type="button" id="btnInspectionMapZoomIn" class="btn btn-sm btn-light border" title="Zoom in" aria-label="Zoom in"><i class="bi bi-zoom-in"></i></button>
                        <button type="button" id="btnInspectionMapZoomReset" class="btn btn-sm btn-light border" title="Reset zoom" aria-label="Reset zoom"><i class="bi bi-arrows-fullscreen"></i></button>
                    </div>
                    <div id="inspectionMapPdfStage" class="inspection-map-pdf-stage">
                        <canvas id="inspectionMapPdfCanvas" aria-label="PDF floor plan"></canvas>
                        <div id="inspectionMapPoints" class="inspection-map-points"></div>
                        <div id="inspectionMapPdfMessage" class="inspection-map-pdf-message">Pilih map untuk menampilkan denah.</div>
                    </div>
                </div>
                <div class="inspection-map-legend" aria-label="Legenda status inspection point"><span><i class="inspection-map-dot pending"></i> <span id="inspectionMapPendingLegend">Belum diperiksa</span></span><span><i class="inspection-map-dot done"></i> Normal / Selesai</span><span id="inspectionMapAbnormalLegendItem"><i class="inspection-map-dot abnormal"></i> Abnormal</span><span><i class="inspection-map-dot incomplete"></i> Belum lengkap</span></div>
                <div class="inspection-map-hint"><i class="bi bi-hand-index-thumb me-1"></i>Pada HP, tap marker untuk membuka hasil cepat. Checklist lengkap tetap tersedia. Pada desktop, marker menyorot point di daftar.</div>
            </div>
        <div id="inspectionPointList" class="inspection-point-list"></div>
        </div>
        <div id="inspectionMapSubmitBar" class="d-flex justify-content-end gap-2 p-2 border-top d-none">
            <button type="button" id="btnSubmitInspectionBatch" class="btn btn-primary btn-sm"><i class="bi bi-send-check me-1"></i>Submit Batch</button>
        </div>
        <div id="inspectionMapPointSheetBackdrop" class="inspection-map-point-sheet-backdrop d-none" aria-hidden="true"></div>
        <div id="inspectionMapPointSheet" class="inspection-map-point-sheet d-none" role="dialog" aria-modal="true" aria-labelledby="inspectionMapPointName">
            <div class="inspection-map-sheet-handle"></div>
            <div class="d-flex align-items-start justify-content-between gap-2">
                <div class="min-w-0"><div id="inspectionMapPointCode" class="inspection-map-point-code">P-01</div><div id="inspectionMapPointName" class="inspection-map-point-name text-break">Inspection Point</div><div id="inspectionMapPointMeta" class="inspection-muted"></div></div>
                <button type="button" id="btnCloseInspectionMapPoint" class="btn btn-sm btn-light border rounded-circle flex-shrink-0" aria-label="Tutup"><i class="bi bi-x-lg"></i></button>
            </div>
            <div id="inspectionMapPointStatus" class="inspection-map-point-status"></div>
            <div id="inspectionMapPointDescription" class="small text-muted mt-2"></div>
            <div id="inspectionMapQuickOptions" class="inspection-map-quick-options mt-3"></div>
            <div id="inspectionMapQuickNote" class="inspection-map-quick-note text-muted mt-2"></div>
            <div id="inspectionMapPointChecklistScroll" class="inspection-map-point-checklist-scroll">
                <div id="inspectionMapPointChecklistMount"></div>
            </div>
            <div class="d-flex justify-content-end mt-2">
                <button type="button" id="btnOpenInspectionPointChecklist" class="btn btn-link btn-sm px-0 d-none"><i class="bi bi-clipboard-check me-1"></i>Checklist Lengkap</button>
            </div>
            <div class="inspection-map-quick-actions mt-2">
                <button type="button" id="btnCancelInspectionMapPoint" class="btn btn-light border">Batal</button>
                <button type="button" id="btnApplyInspectionMapPoint" class="btn btn-primary">Terapkan</button>
            </div>
        </div>
    </div>
    <section id="inspectionMotorWorkspace" class="inspection-motor-workspace inspection-card p-3 mb-3 d-none" aria-label="Motor inspection checklist">
        <div id="inspectionMotorApprovalWorkflowHost"></div>
        <div class="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-3">
            <div>
                <div class="fw-bold"><i class="bi bi-bicycle text-primary me-2"></i>DAFTAR MOTOR</div>
                <div class="small text-muted">Pilih baris motor untuk membuka checklist dan foto. Daftar tetap ringkas untuk area parkir dengan banyak kendaraan.</div>
            </div>
            <div class="inspection-motor-header-actions">
                <button type="button" id="btnDeleteInspectionMotorDraft" class="btn btn-outline-danger btn-sm d-none" title="Hapus draft Motor dari perangkat">
                    <i class="bi bi-trash me-1"></i>Delete Draft
                </button>
                <button type="button" id="btnSubmitInspectionMotorBatch" class="btn btn-primary btn-sm">
                    <i class="bi bi-send-check me-1"></i>Submit Semua Motor
                </button>
            </div>
        </div>
        <div id="inspectionMotorPointList"></div>
        <div id="inspectionMotorSummaryHost" class="d-none"></div>
    </section>
    <div class="modal fade" id="inspectionPointListModal" tabindex="-1" aria-labelledby="inspectionPointListTitle" aria-hidden="true">
        <div class="modal-dialog modal-lg modal-dialog-scrollable modal-fullscreen-md-down">
            <div class="modal-content">
                <div class="modal-header">
                    <h5 class="modal-title" id="inspectionPointListTitle"><i class="bi bi-list-ul me-2 text-primary"></i>Inspection Point List</h5>
                    <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Tutup"></button>
                </div>
                <div class="modal-body" id="inspectionPointListModalBody"></div>
            </div>
        </div>
    </div>
    <div id="inspectionChecklistPane" class="d-none">
    <div id="inspectionFormPanel" class="inspection-card p-3 mb-3 d-none">
        <div class="inspection-photo-panel mb-3"><div class="fw-bold mb-2"><i class="bi bi-camera-fill me-2"></i>FIELD DOCUMENTATION BEFORE</div><div id="inspectionPhotoBeforeList" class="d-flex flex-wrap gap-2 mb-2"></div><div class="d-flex align-items-center justify-content-between gap-2"><label class="inspection-muted mb-0">Ambil foto sebelum inspeksi</label><button type="button" id="btnAddInspectionBeforePhoto" class="btn btn-sm btn-outline-primary" onclick="document.getElementById('inspectionPhotoBeforeInput').click()"><i class="bi bi-camera"></i> Take Picture</button><input id="inspectionPhotoBeforeInput" type="file" accept="image/*" capture="environment" multiple hidden /></div><div id="inspectionBeforePhotoCount" class="inspection-muted mt-1">0 foto</div><div class="inspection-muted small">Tanggal dan jam pengambilan (HH:mm:ss) otomatis ditempel pada foto.</div></div>
        <div id="inspectionChecklistGateMessage" class="alert alert-warning py-2 small d-none"></div><div id="inspectionChecklistHost"></div>
        <div id="inspectionPointConditionPanel" class="d-none mt-3"></div>
        <div class="inspection-photo-panel mt-3" id="inspectionAfterPhotoPanel"><div class="fw-bold mb-2"><i class="bi bi-camera-fill me-2"></i>FIELD DOCUMENTATION AFTER</div><div id="inspectionPhotoAfterList" class="d-flex flex-wrap gap-2 mb-2"></div><div class="d-flex align-items-center justify-content-between gap-2"><label class="inspection-muted mb-0">Ambil foto setelah inspeksi</label><button type="button" id="btnAddInspectionAfterPhoto" class="btn btn-sm btn-outline-primary" onclick="document.getElementById('inspectionPhotoAfterInput').click()" disabled><i class="bi bi-camera"></i> Take Picture</button><input id="inspectionPhotoAfterInput" type="file" accept="image/*" capture="environment" multiple hidden /></div><div id="inspectionAfterPhotoCount" class="inspection-muted mt-1">0 foto</div><div class="inspection-muted small">Tanggal dan jam pengambilan (HH:mm:ss) otomatis ditempel pada foto.</div></div>
        <div class="accordion-item border-warning shadow-sm mt-3" id="inspectionFollowUpPanel">
            <div class="accordion-header"><div class="accordion-button bg-warning-subtle text-dark fw-bold">
                <i class="bi bi-lightbulb-fill fs-5 me-2 text-warning"></i><div class="d-flex flex-column">
                    <span>FOLLOW UP WORK ORDER RECOMMENDATION</span><small class="text-muted fw-normal">Tentukan apakah diperlukan Work Order lanjutan.</small>
                </div>
            </div></div>
            <div class="accordion-body p-3">
                <div class="alert alert-warning py-2 px-3 mb-3 small"><i class="bi bi-info-circle-fill me-1"></i>
                    Bila ditemukan kerusakan yang memerlukan pekerjaan lanjutan, pilih <strong>Recommend Follow Up</strong>, kemudian tentukan section yang bertanggung jawab dan isi WO Remark.
                </div>
                <div class="mb-3" data-role="followup">
                    <div class="btn-group w-100 shadow-sm" role="group" aria-label="Follow Up recommendation">
                        <input class="btn-check" type="radio" name="inspectionFollowUp" id="inspectionFollowUpNo" value="No Follow Up" checked>
                        <label class="btn btn-outline-primary" for="inspectionFollowUpNo">No Follow Up</label>
                        <input class="btn-check" type="radio" name="inspectionFollowUp" id="inspectionFollowUpYes" value="Recommend Follow Up">
                        <label class="btn btn-outline-primary" for="inspectionFollowUpYes">Recommend Follow Up</label>
                    </div>
                </div>
                <div id="inspectionFollowUpDetails" class="d-none">
                    <div class="card border-warning-subtle bg-light mb-3"><div class="card-body">
                        <label class="form-label small fw-semibold mb-2"><i class="bi bi-diagram-3-fill me-1"></i>Responsible Section</label>
                        <div id="inspectionFollowUpSectionGroup" class="d-flex flex-wrap gap-2"></div>
                        <select id="inspectionFollowUpSection" class="d-none" aria-hidden="true" tabindex="-1"><option value="">Pilih section tujuan...</option></select>
                    </div></div>
                    <div class="card border-warning-subtle bg-light"><div class="card-body">
                        <label class="form-label small fw-semibold mb-2" for="txtInspectionFollowUpRemark"><i class="bi bi-card-text me-1"></i>Follow Up Work Order Description</label>
                        <textarea id="txtInspectionFollowUpRemark" class="form-control" rows="3" maxlength="300" placeholder="Jelaskan pekerjaan lanjutan yang direkomendasikan..."></textarea>
                        <div class="d-flex justify-content-between align-items-center mt-2"><small class="text-muted">Maksimum 300 karakter.</small><small id="inspectionFollowUpRemarkCounter" class="text-muted">0 / 300</small></div>
                    </div></div>
                </div>
            </div>
        </div>
        <div class="accordion-item border-info shadow-sm mt-3" id="inspectionSummaryPanel">
            <div class="accordion-header"><div class="accordion-button bg-info-subtle text-dark fw-bold">
                <i class="bi bi-clipboard2-check-fill fs-5 me-2 text-info"></i><div class="d-flex flex-column">
                    <span>FINAL INSPECTION SUMMARY</span><small class="text-muted fw-normal">Ringkasan hasil inspeksi dan pekerjaan yang telah dilakukan.</small>
                </div>
            </div></div>
            <div class="accordion-body p-3">
                <div class="alert alert-info py-2 px-3 mb-3 small"><i class="bi bi-info-circle-fill me-1"></i>
                    Jelaskan secara singkat hasil pemeriksaan, tindakan yang dilakukan, serta kondisi akhir unit setelah pekerjaan selesai.
                </div>
                <textarea id="txtInspectionSummary" class="form-control" rows="5" maxlength="500" placeholder=""></textarea>
                <div class="d-flex justify-content-between align-items-center mt-2"><small class="text-muted">Maksimum 500 karakter.</small><small id="inspectionSummaryCounter" class="text-muted">0 / 500</small></div>
            </div>
        </div>
        <div class="d-flex flex-wrap gap-2 mt-3">
            <button type="button" id="btnSaveInspectionDraft" class="btn btn-outline-secondary flex-fill">
                <i class="bi bi-save"></i> Save Draft
            </button>
            <button type="button" id="btnDeleteInspectionDraft" class="btn btn-outline-danger flex-fill d-none">
                <i class="bi bi-trash"></i> Delete Draft
            </button>
            <button type="button" id="btnCompleteInspection" class="btn btn-primary flex-fill">
                <i class="bi bi-check-circle"></i> Submit
            </button>
        </div>
    </div>
    </div>
    </div>
</div>
    <div id="inspectionPhotoViewer" class="inspection-photo-viewer d-none" role="dialog" aria-modal="true" aria-hidden="true" aria-label="Preview foto Inspection">
        <div class="inspection-photo-viewer-header">
            <div id="inspectionPhotoViewerTitle" class="fw-semibold small">FIELD DOCUMENTATION BEFORE</div>
            <button type="button" id="inspectionPhotoViewerClose" class="btn btn-outline-light btn-sm" aria-label="Tutup preview foto"><i class="bi bi-x-lg"></i> Tutup</button>
        </div>
        <div id="inspectionPhotoViewerStage" class="inspection-photo-viewer-stage">
            <button type="button" id="inspectionPhotoViewerPrev" class="btn btn-outline-light inspection-photo-viewer-nav" aria-label="Foto sebelumnya">&#8249;</button>
            <img id="inspectionPhotoViewerImage" class="inspection-photo-viewer-image" alt="" />
            <button type="button" id="inspectionPhotoViewerNext" class="btn btn-outline-light inspection-photo-viewer-nav" aria-label="Foto berikutnya">&#8250;</button>
        </div>
        <div class="inspection-photo-viewer-footer"><span id="inspectionPhotoViewerCount">1 / 1</span><div class="small">Gunakan panah atau geser foto ke kiri/kanan</div></div>
    </div>
    <div class="modal fade" id="inspectionPointNavigatorModal" tabindex="-1" aria-labelledby="inspectionPointNavigatorTitle" aria-hidden="true">
        <div class="modal-dialog modal-lg modal-dialog-centered inspection-point-navigator-dialog">
            <div class="modal-content">
                <div class="modal-header">
                    <div>
                        <h5 class="modal-title mb-1" id="inspectionPointNavigatorTitle"><i class="bi bi-signpost-split me-2 text-primary"></i>Point Navigator</h5>
                        <div class="small text-muted" id="inspectionPointNavigatorSubtitle">Semua titik tetap ditampilkan, termasuk yang sudah diinspeksi.</div>
                    </div>
                    <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Tutup"></button>
                </div>
                <div class="modal-body">
                    <div class="row g-2 mb-2 inspection-point-navigator-filters">
                        <div class="col-6 col-md-3">
                            <label for="inspectionPointNavigatorMap" class="form-label small fw-semibold mb-1">Denah / Map</label>
                            <select id="inspectionPointNavigatorMap" class="form-select form-select-sm"></select>
                        </div>
                        <div class="col-6 col-md-3">
                            <label for="inspectionPointNavigatorStatusFilter" class="form-label small fw-semibold mb-1">Status</label>
                            <select id="inspectionPointNavigatorStatusFilter" class="form-select form-select-sm">
                                <option value="all">Semua</option>
                                <option value="unfilled">Belum diisi</option>
                                <option value="pending">Belum diinspeksi</option>
                                <option value="incomplete">Belum lengkap</option>
                                <option value="done">Selesai</option>
                                <option value="abnormal">Abnormal</option>
                            </select>
                        </div>
                        <div class="col-8 col-md-4">
                            <label for="inspectionPointNavigatorSearch" class="form-label small fw-semibold mb-1">Search Point</label>
                            <input type="search" id="inspectionPointNavigatorSearch" class="form-control form-control-sm" placeholder="Ketik Point Code / Point Name..." autocomplete="off" />
                        </div>
                        <div class="col-4 col-md-2">
                            <label for="inspectionPointNavigatorPageSize" class="form-label small fw-semibold mb-1">Rows / page</label>
                            <input type="number" id="inspectionPointNavigatorPageSize" class="form-control form-control-sm" min="1" max="500" step="1" value="20" />
                        </div>
                    </div>
                    <div id="inspectionPointNavigatorSummary" class="d-flex flex-wrap gap-2 align-items-center small text-muted mb-2"></div>
                    <div id="inspectionPointNavigatorList" class="inspection-point-navigator-list" aria-live="polite">
                        <div class="text-muted small text-center py-4">Pilih Inspection Detail.</div>
                    </div>
                </div>
                <div class="modal-footer">
                    <button type="button" class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Tutup</button>
                </div>
            </div>
        </div>
    </div>
<script type="text/javascript" src="../JSCus/inspection.js?v=20261229-submitted-gate-2"></script>
<script type="text/javascript" src="../JSCus/inspectionApprovalOffline.js"></script>
<script type="text/javascript" src="../JSCus/pdf.min.js"></script>
<script type="text/javascript" src="../JSCus/inspectionMapWorkspace.js"></script>
</asp:Content>