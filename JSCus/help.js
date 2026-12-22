(function () {
    "use strict";

    function ready(fn) {
        if (document.readyState === "loading") {
            document.addEventListener("DOMContentLoaded", fn);
        } else {
            fn();
        }
    }

    ready(function () {
        var search = document.getElementById("helpSearch");
        var clearButton = document.getElementById("btnHelpClear");
        var printButton = document.getElementById("btnHelpPrint");
        var summary = document.getElementById("helpSearchSummary");
        var empty = document.getElementById("helpNoResults");
        var contentHost = document.getElementById("helpArticleContent");
        var toc = document.querySelector(".help-toc");
        var links = toc ? Array.prototype.slice.call(toc.querySelectorAll("a[data-help-file]")) : [];
        var categoryButtons = Array.prototype.slice.call(document.querySelectorAll("#helpCategoryFilters [data-help-category]"));
        var activeCategory = "all";
        var activeLink = null;
        var requestNumber = 0;

        function setActiveLink(link) {
            activeLink = link;
            links.forEach(function (item) {
                var isActive = item === link;
                item.classList.toggle("active", isActive);
                if (isActive) item.setAttribute("aria-current", "page");
                else item.removeAttribute("aria-current");
            });
        }

        function applyCategoryFilter() {
            var visible = 0;
            links.forEach(function (link) {
                var category = String(link.getAttribute("data-help-category") || "");
                var show = activeCategory === "all" || category === activeCategory;
                link.hidden = !show;
                if (show) visible++;
            });

            categoryButtons.forEach(function (button) {
                button.classList.toggle("active", String(button.getAttribute("data-help-category")) === activeCategory);
            });

            return visible;
        }

        function applySearch() {
            var article = contentHost ? contentHost.querySelector(".help-article") : null;
            var query = String(search && search.value || "").trim().toLowerCase();
            var matches = !query || (article && String(article.textContent || "").toLowerCase().indexOf(query) >= 0);

            if (article) article.hidden = !matches;
            if (empty) empty.classList.toggle("d-none", !query || matches);

            if (summary) {
                if (!article) summary.textContent = "Memuat panduan...";
                else if (!query) summary.textContent = "Sedang membaca: " + (activeLink ? activeLink.textContent.trim() : "panduan");
                else summary.textContent = matches ? "Kata kunci ditemukan dalam panduan ini." : "Kata kunci tidak ditemukan dalam panduan yang sedang dibuka.";
            }
        }

        function getHeaderOffset() {
            var header = document.getElementById("masterHeader");
            return Math.ceil(header ? header.getBoundingClientRect().height : 0) + 12;
        }

        function scrollToArticle() {
            var article = contentHost ? contentHost.querySelector(".help-article") : null;
            if (!article) return;
            var top = window.pageYOffset + article.getBoundingClientRect().top - getHeaderOffset();
            window.scrollTo({ top: Math.max(0, top), behavior: "smooth" });
        }

        function wireHelpScrollTools() {
            var tools = document.getElementById("helpScrollTools");
            var scrollUp = document.getElementById("helpScrollUp");
            var scrollDown = document.getElementById("helpScrollDown");
            if (!tools || !scrollUp || !scrollDown || tools.getAttribute("data-wired") === "1") return;

            tools.setAttribute("data-wired", "1");

            // Keep the fixed controls outside content containers so they are never clipped.
            if (document.body && tools.parentElement !== document.body) {
                document.body.appendChild(tools);
            }

            function getMetrics() {
                var docScroller = document.scrollingElement || document.documentElement;
                var html = document.documentElement;
                var body = document.body;
                var viewportHeight = window.innerHeight || html.clientHeight || 0;
                var max = Math.max(
                    0,
                    docScroller ? (docScroller.scrollHeight || 0) - (docScroller.clientHeight || viewportHeight) : 0,
                    html ? (html.scrollHeight || 0) - (html.clientHeight || viewportHeight) : 0,
                    body ? (body.scrollHeight || 0) - viewportHeight : 0
                );
                var position = Math.max(
                    window.pageYOffset || 0,
                    window.scrollY || 0,
                    docScroller ? docScroller.scrollTop || 0 : 0,
                    html ? html.scrollTop || 0 : 0,
                    body ? body.scrollTop || 0 : 0
                );

                if (max > 4) return { target: window, max: max, position: position };

                var candidates = [
                    document.getElementById("contentbody"),
                    document.getElementById("content"),
                    document.querySelector(".wrapper"),
                    body
                ].filter(Boolean);

                for (var i = 0; i < candidates.length; i++) {
                    var element = candidates[i];
                    if (element === docScroller || element === html) continue;
                    var style = window.getComputedStyle(element);
                    var overflowY = style.overflowY;
                    var elementMax = Math.max(0, element.scrollHeight - element.clientHeight);
                    if (elementMax > 4 && (overflowY === "auto" || overflowY === "scroll" || overflowY === "overlay")) {
                        return { target: element, max: elementMax, position: element.scrollTop || 0 };
                    }
                }

                return { target: window, max: max, position: position };
            }

            function update() {
                var metrics = getMetrics();
                var canScroll = metrics.max > 4;
                var atTop = metrics.position <= 4;
                var atBottom = metrics.max - metrics.position <= 4;

                tools.classList.toggle("is-visible", canScroll);
                tools.style.setProperty("display", canScroll ? "flex" : "none", "important");
                scrollUp.classList.toggle("is-edge", atTop);
                scrollDown.classList.toggle("is-edge", atBottom);
                scrollUp.setAttribute("aria-disabled", String(!canScroll || atTop));
                scrollDown.setAttribute("aria-disabled", String(!canScroll || atBottom));
            }

            function scrollTo(position) {
                var metrics = getMetrics();
                if (metrics.max <= 4) return;
                var top = position === "top" ? 0 : metrics.max;
                if (metrics.target === window) window.scrollTo({ top: top, behavior: "smooth" });
                else metrics.target.scrollTo({ top: top, behavior: "smooth" });
            }

            scrollUp.addEventListener("click", function () {
                if (scrollUp.getAttribute("aria-disabled") !== "true") scrollTo("top");
            });
            scrollDown.addEventListener("click", function () {
                if (scrollDown.getAttribute("aria-disabled") !== "true") scrollTo("bottom");
            });

            window.addEventListener("scroll", update, { passive: true });
            window.addEventListener("resize", update);
            window.addEventListener("load", update);
            document.addEventListener("scroll", update, true);

            if (window.MutationObserver && contentHost) {
                var mutationObserver = new MutationObserver(function () {
                    window.requestAnimationFrame(update);
                });
                mutationObserver.observe(contentHost, {
                    childList: true, subtree: true, characterData: true, attributes: true
                });
            }

            if (window.ResizeObserver) {
                var resizeObserver = new ResizeObserver(update);
                resizeObserver.observe(document.documentElement);
                if (document.body) resizeObserver.observe(document.body);
                if (contentHost) resizeObserver.observe(contentHost);
            }

            update();
            window.requestAnimationFrame(update);
            window.setTimeout(update, 250);
            window.setTimeout(update, 1000);
        }

        function loadArticle(link, updateHistory) {
            if (!link || !contentHost) return;

            var fileName = String(link.getAttribute("data-help-file") || "").trim();
            if (!fileName) return;

            var thisRequest = ++requestNumber;
            setActiveLink(link);
            if (search) search.value = "";
            if (empty) empty.classList.add("d-none");
            if (summary) summary.textContent = "Memuat " + link.textContent.trim() + "...";
            contentHost.innerHTML = '<div class="help-loading"><span class="spinner-border spinner-border-sm me-2" role="status" aria-hidden="true"></span>Memuat panduan...</div>';

            if (updateHistory) {
                var hash = link.getAttribute("href");
                if (hash && window.location.hash !== hash) window.history.pushState({ helpArticle: fileName }, "", hash);
            }

            var endpoint = window.location.pathname + "?article=" + encodeURIComponent(fileName);
            fetch(endpoint, {
                method: "GET",
                credentials: "same-origin",
                headers: { "X-Requested-With": "XMLHttpRequest" }
            }).then(function (response) {
                if (!response.ok) throw new Error("HTTP " + response.status);
                return response.text();
            }).then(function (html) {
                if (thisRequest !== requestNumber) return;
                contentHost.innerHTML = html;
                var article = contentHost.querySelector(".help-article");
                if (!article) throw new Error("Konten artikel tidak valid.");
                applySearch();
                window.requestAnimationFrame(scrollToArticle);
            }).catch(function (error) {
                if (thisRequest !== requestNumber) return;
                contentHost.innerHTML = '<div class="help-load-error"><i class="bi bi-exclamation-triangle me-2"></i>Gagal memuat panduan. Periksa koneksi lalu pilih kembali artikel ini.</div>';
                if (summary) summary.textContent = "Panduan gagal dimuat.";
                console.error("INSPEC Help article load failed:", error);
            });
        }

        function linkForHash(hash) {
            if (!hash) return null;
            return links.find(function (link) { return link.getAttribute("href") === hash; }) || null;
        }

        function loadDefaultArticle() {
            var initial = linkForHash(window.location.hash);
            if (!initial || initial.hidden) initial = links[0] || null;
            if (initial) loadArticle(initial, false);
        }

        if (search) search.addEventListener("input", applySearch);
        if (clearButton) {
            clearButton.addEventListener("click", function () {
                if (search) search.value = "";
                applySearch();
                if (search) search.focus();
            });
        }
        if (printButton) printButton.addEventListener("click", function () { window.print(); });

        categoryButtons.forEach(function (button) {
            button.addEventListener("click", function () {
                activeCategory = String(button.getAttribute("data-help-category") || "all");
                var visible = applyCategoryFilter();
                if (!activeLink || activeLink.hidden) {
                    var firstVisible = links.find(function (link) { return !link.hidden; });
                    if (firstVisible) loadArticle(firstVisible, true);
                }
                if (summary && visible === 0) summary.textContent = "Tidak ada panduan pada kategori ini.";
            });
        });

        if (toc) {
            toc.addEventListener("click", function (event) {
                var link = event.target.closest ? event.target.closest("a[data-help-file]") : null;
                if (!link) return;
                event.preventDefault();
                loadArticle(link, true);
            });
        }

        // Links inside an article may point to another Help article.
        if (contentHost) {
            contentHost.addEventListener("click", function (event) {
                var link = event.target.closest ? event.target.closest("a[href^='#']") : null;
                if (!link) return;
                var targetLink = linkForHash(link.getAttribute("href"));
                if (!targetLink) return;
                event.preventDefault();
                if (targetLink.hidden) {
                    activeCategory = "all";
                    applyCategoryFilter();
                }
                loadArticle(targetLink, true);
            });
        }

        window.addEventListener("popstate", function () {
            var target = linkForHash(window.location.hash) || links[0];
            if (target) loadArticle(target, false);
        });

        applyCategoryFilter();
        wireHelpScrollTools();
        loadDefaultArticle();
    });
}());
