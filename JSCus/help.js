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

        applyFilters();
    });
}());
