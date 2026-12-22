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
        loadDefaultArticle();
    });
}());
