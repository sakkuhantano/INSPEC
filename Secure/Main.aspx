<%@ Page Title="" Language="C#" MasterPageFile="~/MasterPages/Site_BS_5.Master" AutoEventWireup="true" CodeBehind="Main.aspx.cs" Inherits="INSPEC.Secure.Main" %>
<%@ MasterType VirtualPath="~/MasterPages/Site_BS_5.Master" %>

<asp:Content ID="Content1" ContentPlaceHolderID="head" runat="server">
    <style type="text/css">
        .inspec-dashboard {
            --dash-ink:#18333d;
            --dash-muted:#71848b;
            --dash-line:#e3ecee;
            --dash-surface:#fff;
            --dash-canvas:#f5f8f8;
            color:var(--dash-ink);
            max-width:1600px;
            margin:0 auto;
            padding:clamp(.25rem,1.4vw,1.1rem) 0 2rem;
        }
        .inspec-dashboard * { box-sizing:border-box; }
        .inspec-dashboard-hero {
            position:relative;isolation:isolate;overflow:hidden;
            display:flex;align-items:center;justify-content:space-between;gap:2rem;
            min-height:250px;padding:clamp(1.5rem,4vw,3.2rem);
            border-radius:25px;color:#f4fbfb;
            background:linear-gradient(112deg,#102b38 0%,#174b55 54%,#087f80 100%);
            box-shadow:0 18px 45px rgba(15,57,66,.16);
        }
        .inspec-dashboard-hero:before,.inspec-dashboard-hero:after {
            content:"";position:absolute;z-index:-1;border:1px solid rgba(219,250,245,.13);
            border-radius:50%;pointer-events:none;
        }
        .inspec-dashboard-hero:before { width:470px;height:470px;right:2%;top:-290px; }
        .inspec-dashboard-hero:after { width:650px;height:650px;right:-4%;top:-380px; }
        .inspec-dashboard-hero-copy { position:relative;z-index:1;max-width:760px; }
        .inspec-dashboard-eyebrow {
            display:flex;align-items:center;gap:.6rem;color:#a9dcd5;
            font-size:.66rem;font-weight:800;letter-spacing:.17em;text-transform:uppercase;
        }
        .inspec-dashboard-live {
            width:8px;height:8px;border-radius:50%;background:#7ce0bc;
            box-shadow:0 0 0 4px rgba(124,224,188,.13);
        }
        .inspec-dashboard-title {
            margin:1.1rem 0 .7rem;color:#fff;
            font-size:clamp(2.1rem,5vw,3.8rem);font-weight:800;
            line-height:1.02;letter-spacing:-.065em;
        }
        .inspec-dashboard-title span { color:#82d9ca; }
        .inspec-dashboard-description {
            max-width:650px;margin:0;color:rgba(241,250,249,.76);
            font-size:clamp(.85rem,1.4vw,1rem);line-height:1.75;
        }
        .inspec-dashboard-hero-mark {
            display:flex;flex:0 0 112px;align-items:center;justify-content:center;
            width:112px;height:112px;border:1px solid rgba(224,250,246,.22);
            border-radius:28px;background:rgba(236,255,251,.08);
            color:#a9e8dc;transform:rotate(3deg);backdrop-filter:blur(8px);
        }
        .inspec-dashboard-hero-mark i { font-size:3.2rem; }
        .inspec-dashboard-hero-meta {
            display:flex;flex-wrap:wrap;gap:.55rem;margin-top:1.4rem;
        }
        .inspec-dashboard-hero-meta span {
            display:inline-flex;align-items:center;gap:.45rem;padding:.43rem .75rem;
            border:1px solid rgba(224,250,247,.18);border-radius:999px;
            background:rgba(232,255,251,.075);color:#e2f6f2;
            font-size:.69rem;font-weight:700;
        }
        .inspec-dashboard-section-head {
            display:flex;align-items:flex-end;justify-content:space-between;gap:1rem;
            margin:2rem 0 1rem;
        }
        .inspec-dashboard-section-kicker {
            margin:0 0 .35rem;color:#07828a;font-size:.64rem;
            font-weight:850;letter-spacing:.15em;text-transform:uppercase;
        }
        .inspec-dashboard-section-title {
            margin:0;color:var(--dash-ink);font-size:1.45rem;
            font-weight:780;letter-spacing:-.045em;
        }
        .inspec-dashboard-section-note { margin:0;color:var(--dash-muted);font-size:.78rem; }
        .inspec-dashboard-tools {
            display:flex;align-items:center;gap:.6rem;min-width:min(100%,330px);
        }
        .inspec-dashboard-search {
            width:100%;height:42px;padding:.55rem .9rem .55rem 2.45rem;
            border:1px solid var(--dash-line);border-radius:12px;
            background:#fff;color:var(--dash-ink);font-size:.82rem;
            outline:none;transition:border-color .15s,box-shadow .15s;
        }
        .inspec-dashboard-search:focus {
            border-color:#75bdb8;box-shadow:0 0 0 3px rgba(8,127,140,.09);
        }
        .inspec-dashboard-search-wrap { position:relative;flex:1; }
        .inspec-dashboard-search-wrap i {
            position:absolute;left:.9rem;top:50%;transform:translateY(-50%);
            color:#82959b;font-size:.9rem;
        }
        .inspec-dashboard-grid {
            display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:.9rem;
        }
        .inspec-dashboard-card {
            position:relative;display:flex;align-items:flex-start;gap:1rem;
            min-height:128px;padding:1.15rem;text-decoration:none!important;
            color:var(--dash-ink)!important;background:var(--dash-surface);
            border:1px solid var(--dash-line);border-radius:17px;
            box-shadow:0 4px 15px rgba(23,57,66,.035);
            transition:transform .18s ease,border-color .18s ease,box-shadow .18s ease;
        }
        .inspec-dashboard-card:hover,.inspec-dashboard-card:focus {
            transform:translateY(-3px);border-color:#a9d7d2;
            box-shadow:0 13px 28px rgba(22,70,76,.09);outline:none;
        }
        .inspec-dashboard-card-icon {
            display:flex;flex:0 0 46px;align-items:center;justify-content:center;
            width:46px;height:46px;border-radius:14px;
            color:#087f80;background:#e9f6f3;font-size:1.15rem;
        }
        .inspec-dashboard-card-body { min-width:0;flex:1; }
        .inspec-dashboard-card-title {
            display:block;margin:.1rem 0 .4rem;color:#203b44;
            font-size:.91rem;font-weight:780;line-height:1.35;
        }
        .inspec-dashboard-card-description {
            display:block;color:var(--dash-muted);font-size:.73rem;line-height:1.55;
        }
        .inspec-dashboard-card-arrow {
            flex:0 0 auto;margin:.25rem 0 0;color:#9aadb1;font-size:.9rem;
            transition:transform .18s,color .18s;
        }
        .inspec-dashboard-card:hover .inspec-dashboard-card-arrow {
            transform:translateX(3px);color:#087f80;
        }
        .inspec-dashboard-empty {
            grid-column:1/-1;padding:2rem 1rem;text-align:center;
            border:1px dashed #d5e2e4;border-radius:16px;color:var(--dash-muted);
            background:rgba(255,255,255,.65);font-size:.82rem;
        }
        .inspec-dashboard-footer-note {
            display:flex;align-items:center;gap:.65rem;margin-top:1.4rem;
            padding:.85rem 1rem;border:1px solid var(--dash-line);
            border-radius:13px;background:rgba(255,255,255,.72);
            color:var(--dash-muted);font-size:.72rem;
        }
        .inspec-dashboard-footer-note i { color:#07828a;font-size:1rem; }
        @media(max-width:991.98px) {
            .inspec-dashboard-grid { grid-template-columns:repeat(2,minmax(0,1fr)); }
            .inspec-dashboard-hero { min-height:220px; }
        }
        @media(max-width:575.98px) {
            .inspec-dashboard { padding-top:.15rem; }
            .inspec-dashboard-hero { min-height:0;padding:1.35rem 1.2rem;border-radius:19px; }
            .inspec-dashboard-title { margin-top:.85rem;font-size:2.2rem; }
            .inspec-dashboard-description { font-size:.8rem; }
            .inspec-dashboard-hero-mark { flex-basis:62px;width:62px;height:62px;border-radius:17px; }
            .inspec-dashboard-hero-mark i { font-size:1.8rem; }
            .inspec-dashboard-hero-meta { gap:.35rem;margin-top:1rem; }
            .inspec-dashboard-hero-meta span { padding:.36rem .55rem;font-size:.61rem; }
            .inspec-dashboard-section-head { display:block;margin:1.45rem 0 .85rem; }
            .inspec-dashboard-section-note { margin-top:.3rem; }
            .inspec-dashboard-tools { min-width:0;margin-top:.8rem; }
            .inspec-dashboard-grid { grid-template-columns:1fr;gap:.65rem; }
            .inspec-dashboard-card { min-height:98px;padding:.9rem; }
        }
        @media(max-width:380px) {
            .inspec-dashboard-hero-mark { display:none; }
        }
        [data-bs-theme="dark"] .inspec-dashboard {
            --dash-ink:#e5eff0;--dash-muted:#a8b9bf;--dash-line:rgba(196,220,225,.14);
            --dash-surface:#202d32;--dash-canvas:#182327;
        }
        [data-bs-theme="dark"] .inspec-dashboard-section-title,
        [data-bs-theme="dark"] .inspec-dashboard-card-title { color:#e5eff0; }
        [data-bs-theme="dark"] .inspec-dashboard-card { background:#202d32; }
        [data-bs-theme="dark"] .inspec-dashboard-card-icon { background:rgba(32,180,170,.13);color:#80d7ca; }
        [data-bs-theme="dark"] .inspec-dashboard-search,
        [data-bs-theme="dark"] .inspec-dashboard-footer-note,
        [data-bs-theme="dark"] .inspec-dashboard-empty { background:#202d32;color:#e5eff0;border-color:var(--dash-line); }
        [data-bs-theme="dark"] .inspec-dashboard-hero {
            background:linear-gradient(112deg,#0b1c26 0%,#123640 54%,#075e62 100%);
        }
    </style>
</asp:Content>

<asp:Content ID="Content2" ContentPlaceHolderID="ContentPlaceHolder1" runat="server">
    <main class="inspec-dashboard" aria-label="INSPEC dashboard">
        <section class="inspec-dashboard-hero">
            <div class="inspec-dashboard-hero-copy">
                <div class="inspec-dashboard-eyebrow">
                    <span class="inspec-dashboard-live"></span>
                    FIELD OPERATIONS <span style="opacity:.45;">/</span> INSPECTION CONTROL
                </div>
                <h1 class="inspec-dashboard-title">INSPEC <span>Workspace</span></h1>
                <p class="inspec-dashboard-description">
                    A connected workspace for inspection execution, operational follow-up,
                    approval workflows, and field assurance.
                </p>
                <div class="inspec-dashboard-hero-meta">
                    <span><i class="bi bi-clipboard2-check"></i> Inspection execution</span>
                    <span><i class="bi bi-diagram-3"></i> Approval workflow</span>
                    <span><i class="bi bi-arrow-repeat"></i> Field synchronization</span>
                </div>
            </div>
            <div class="inspec-dashboard-hero-mark" aria-hidden="true">
                <i class="bi bi-shield-check"></i>
            </div>
        </section>

        <section aria-labelledby="dashboardModulesTitle">
            <div class="inspec-dashboard-section-head">
                <div>
                    <p class="inspec-dashboard-section-kicker">Your workspace</p>
                    <h2 id="dashboardModulesTitle" class="inspec-dashboard-section-title">Applications &amp; modules</h2>
                    <p class="inspec-dashboard-section-note">Available modules are based on your assigned access.</p>
                </div>
                <div class="inspec-dashboard-tools">
                    <div class="inspec-dashboard-search-wrap">
                        <i class="bi bi-search" aria-hidden="true"></i>
                        <input id="inspecDashboardSearch" class="inspec-dashboard-search"
                               type="search" placeholder="Find a module..." autocomplete="off"
                               aria-label="Find a module" />
                    </div>
                </div>
            </div>
            <div id="inspecDashboardQuickAccess" class="inspec-dashboard-grid" aria-live="polite">
                <div class="inspec-dashboard-empty">
                    <i class="bi bi-grid-1x2 me-2"></i>Loading available modules...
                </div>
            </div>
        </section>

        <div class="inspec-dashboard-footer-note">
            <i class="bi bi-shield-lock"></i>
            <span>Only navigation items provided by your assigned application access are shown here. Use the sidebar to explore the full menu.</span>
        </div>
    </main>

    <script type="text/javascript">
        (function () {
            function textOf(node) {
                return (node && (node.innerText || node.textContent) || "").replace(/\s+/g, " ").trim();
            }

            function getIconClass(anchor) {
                var icon = anchor.querySelector("i, .fa, .fas, .far, .fab, .bi");
                if (!icon) return "bi-grid";
                var classes = icon.className || "";
                if (/clipboard|list-check|journal|file-text|tasks/i.test(classes)) return "bi-clipboard2-check";
                if (/gear|cog|setting|tools/i.test(classes)) return "bi-sliders";
                if (/chart|report|graph/i.test(classes)) return "bi-graph-up-arrow";
                if (/person|user|employee/i.test(classes)) return "bi-people";
                if (/calendar|schedule|clock/i.test(classes)) return "bi-calendar3";
                if (/wrench|tool|work/i.test(classes)) return "bi-wrench-adjustable";
                if (/map|geo|pin/i.test(classes)) return "bi-geo-alt";
                if (/book|master|template/i.test(classes)) return "bi-journal-richtext";
                return "bi-grid";
            }

            function buildCards() {
                var host = document.getElementById("inspecDashboardQuickAccess");
                var search = document.getElementById("inspecDashboardSearch");
                var nav = document.getElementById("main_navbar");
                if (!host) return;

                var links = [];
                var seen = {};
                if (nav) {
                    var anchors = nav.querySelectorAll("a[href]");
                    for (var i = 0; i < anchors.length; i++) {
                        var a = anchors[i];
                        var href = (a.getAttribute("href") || "").trim();
                        var title = textOf(a);
                        if (!href || href === "#" || /^javascript:/i.test(href) ||
                            !title || a.classList.contains("dropdown-toggle") ||
                            a.getAttribute("aria-disabled") === "true") continue;
                        var key = href.toLowerCase();
                        if (seen[key]) continue;
                        seen[key] = true;
                        links.push({
                            href: href,
                            title: title,
                            icon: getIconClass(a),
                            description: "Open this module in your INSPEC workspace."
                        });
                    }
                }

                host.innerHTML = "";
                if (!links.length) {
                    var empty = document.createElement("div");
                    empty.className = "inspec-dashboard-empty";
                    empty.innerHTML = '<i class="bi bi-info-circle me-2"></i>No direct module links are available in the current menu. Please use the application sidebar.';
                    host.appendChild(empty);
                    return;
                }

                function render(filter) {
                    host.innerHTML = "";
                    var count = 0;
                    var q = (filter || "").toLowerCase();
                    for (var j = 0; j < links.length; j++) {
                        var item = links[j];
                        if (q && item.title.toLowerCase().indexOf(q) < 0) continue;
                        var card = document.createElement("a");
                        card.className = "inspec-dashboard-card";
                        card.href = item.href;
                        var icon = document.createElement("span");
                        icon.className = "inspec-dashboard-card-icon";
                        var iconElement = document.createElement("i");
                        iconElement.className = "bi " + item.icon;
                        iconElement.setAttribute("aria-hidden", "true");
                        icon.appendChild(iconElement);

                        var body = document.createElement("span");
                        body.className = "inspec-dashboard-card-body";
                        var title = document.createElement("span");
                        title.className = "inspec-dashboard-card-title";
                        title.textContent = item.title;
                        var description = document.createElement("span");
                        description.className = "inspec-dashboard-card-description";
                        description.textContent = item.description;
                        body.appendChild(title);
                        body.appendChild(description);

                        var arrow = document.createElement("i");
                        arrow.className = "bi bi-arrow-up-right inspec-dashboard-card-arrow";
                        arrow.setAttribute("aria-hidden", "true");
                        card.appendChild(icon);
                        card.appendChild(body);
                        card.appendChild(arrow);
                        host.appendChild(card);
                        count++;
                    }
                    if (!count) {
                        var noMatch = document.createElement("div");
                        noMatch.className = "inspec-dashboard-empty";
                        noMatch.textContent = "No modules match your search.";
                        host.appendChild(noMatch);
                    }
                }

                render("");
                if (search) search.addEventListener("input", function () { render(search.value); });
            }

            if (document.readyState === "loading")
                document.addEventListener("DOMContentLoaded", buildCards);
            else
                buildCards();
        })();
    </script>
</asp:Content>
