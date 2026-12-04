(function () {
    var tabInput = document.getElementById("report-tab");
    document.querySelectorAll("[data-report-tab]").forEach(function (el) {
        el.addEventListener("shown.bs.tab", function () {
            var tab = el.getAttribute("data-report-tab");
            if (tabInput) tabInput.value = tab;
            var url = new URL(window.location.href);
            url.searchParams.set("tab", tab);
            history.replaceState(null, "", url);
            if (tab === "comparison") ensureChart();
        });
    });

    document.querySelectorAll("[data-print-report]").forEach(function (el) {
        el.addEventListener("click", function () { window.print(); });
    });

    var canvas = document.getElementById("billingComparisonChart");
    var chart = null;

    function readData() {
        var node = document.getElementById("billing-chart-data");
        if (!node) return null;
        try { return JSON.parse(node.textContent); }
        catch (e) { return null; }
    }

    function ensureChart() {
        if (!canvas || typeof Chart === "undefined") return;
        var data = readData();
        if (!data || !data.labels || !data.labels.length) return;
        if (chart) { chart.resize(); return; }
        chart = new Chart(canvas, {
            type: "bar",
            data: {
                labels: data.labels,
                datasets: [
                    { label: "Billed", data: data.billed, backgroundColor: "#046169" },
                    { label: "Collected", data: data.collected, backgroundColor: "#1a7f37" },
                    { label: "Outstanding", data: data.outstanding, backgroundColor: "#c2410c" }
                ]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: { legend: { position: "bottom" } },
                scales: {
                    y: {
                        beginAtZero: true,
                        ticks: { callback: function (v) { return Number(v).toLocaleString(); } }
                    }
                }
            }
        });
    }

    var comparisonPane = document.getElementById("tab-comparison");
    if (comparisonPane && comparisonPane.classList.contains("active"))
        ensureChart();
})();
