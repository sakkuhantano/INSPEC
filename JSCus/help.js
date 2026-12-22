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
        var articles = Array.prototype.slice.call(document.querySelectorAll(".help-article"));
        var categoryButtons = Array.prototype.slice.call(document.querySelectorAll("[data-help-category]"));
        var activeCategory = "all";
        var scrollRequestId = 0;

        function applyFilters() {
            var query = String(search && search.value || "").trim().toLowerCase();
            var visible = 0;

            articles.forEach(function (article) {
                var category = String(article.getAttribute("data-help-category") || "");
                var text = String(article.textContent || "").toLowerCase();
                var categoryMatch = activeCategory === "all" || category === activeCategory;
                var searchMatch = !query || text.indexOf(query) >= 0;
                var show = categoryMatch && searchMatch;
                article.hidden = !show;
                if (show) visible++;
            });

            if (empty) empty.classList.toggle("d-none", visible > 0);
            if (summary) {
                if (query) summary.textContent = visible + " artikel cocok dengan pencarian \"" + String(search.value).trim() + "\".";
                else summary.textContent = visible + " artikel ditampilkan.";
            }
            categoryButtons.forEach(function (button) {
                if (button.tagName.toLowerCase() !== "button") return;
                button.classList.toggle("active", String(button.getAttribute("data-help-category")) === activeCategory);
            });
        }

        function getHeaderOffset() {
            var header = document.getElementById("masterHeader");
            var height = header ? header.getBoundingClientRect().height : 0;
            return Math.ceil(height) + 12;
        }

        function alignArticle(target, behavior) {
            if (!target) return;
            var targetTop = window.pageYOffset + target.getBoundingClientRect().top;
            window.scrollTo({
                top: Math.max(0, targetTop - getHeaderOffset()),
                behavior: behavior || "auto"
            });
        }

        function navigateToArticle(target, updateAddress) {
            if (!target) return;

            // A TOC destination must remain reachable even when a search/category
            // filter previously hid its article.
            if (target.hidden) {
                if (search) search.value = "";
                activeCategory = "all";
                applyFilters();
            }

            if (updateAddress && target.id) {
                var hash = "#" + target.id;
                if (window.location.hash !== hash) {
                    window.history.pushState(null, "", hash);
                }
            }

            var requestId = ++scrollRequestId;
            var targetIndex = articles.indexOf(target);
            var pendingImages = [];

            // Images above the destination are lazy-loaded. Their late loading can
            // change the destination's vertical position after the first jump.
            // Start those requests now and realign automatically once they settle.
            if (targetIndex > 0) {
                articles.slice(0, targetIndex).forEach(function (article) {
                    if (article.hidden) return;
                    Array.prototype.forEach.call(article.querySelectorAll("img"), function (img) {
                        if (img.complete) return;
                        pendingImages.push(new Promise(function (resolve) {
                            var settled = false;
                            function finish() {
                                if (settled) return;
                                settled = true;
                                resolve();
                            }
                            img.addEventListener("load", finish, { once: true });
                            img.addEventListener("error", finish, { once: true });
                            img.setAttribute("loading", "eager");
                            if (img.complete) finish();
                        }));
                    });
                });
            }

            window.requestAnimationFrame(function () {
                if (requestId !== scrollRequestId) return;
                alignArticle(target, "smooth");

                if (pendingImages.length) {
                    Promise.all(pendingImages).then(function () {
                        window.requestAnimationFrame(function () {
                            if (requestId === scrollRequestId) alignArticle(target, "auto");
                        });
                    });
                }
            });
        }

        if (search) search.addEventListener("input", applyFilters);
        if (clearButton) {
            clearButton.addEventListener("click", function () {
                if (search) search.value = "";
                activeCategory = "all";
                applyFilters();
                if (search) search.focus();
            });
        }
        if (printButton) printButton.addEventListener("click", function () { window.print(); });

        categoryButtons.forEach(function (button) {
            if (button.tagName.toLowerCase() !== "button") return;
            button.addEventListener("click", function () {
                activeCategory = String(button.getAttribute("data-help-category") || "all");
                applyFilters();
            });
        });

        // Handle the TOC and in-article links to another Help article consistently.
        var helpPage = document.querySelector(".help-page");
        if (helpPage) {
            helpPage.addEventListener("click", function (event) {
                var link = event.target.closest ? event.target.closest("a[href^='#']") : null;
                if (!link) return;

                var hash = link.getAttribute("href") || "";
                if (hash.length < 2) return;

                var target = document.getElementById(hash.substring(1));
                if (!target || !target.classList.contains("help-article")) return;

                event.preventDefault();
                navigateToArticle(target, true);
            });
        }

        // Correct the initial position too when Help.aspx is opened with a hash.
        window.addEventListener("load", function () {
            var initialId = window.location.hash ? window.location.hash.substring(1) : "";
            var initialTarget = initialId ? document.getElementById(initialId) : null;
            if (initialTarget && initialTarget.classList.contains("help-article")) {
                navigateToArticle(initialTarget, false);
            }
        });

        window.addEventListener("popstate", function () {
            var id = window.location.hash ? window.location.hash.substring(1) : "";
            var target = id ? document.getElementById(id) : null;
            if (target && target.classList.contains("help-article")) {
                navigateToArticle(target, false);
            }
        });

        applyFilters();
    });
}());
