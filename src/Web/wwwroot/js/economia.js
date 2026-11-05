// economia.js - Gràfiques de la pàgina d'economia (despesa per àrea i any)

window.economiaCharts = window.economiaCharts || {};

function economiaEuros(value) {
    return value == null ? "" : Number(value).toLocaleString("ca-ES", { maximumFractionDigits: 0 }) + " €";
}

function economiaEurosCompacte(value) {
    return Number(value).toLocaleString("ca-ES", { notation: "compact", maximumFractionDigits: 1 }) + " €";
}

function economiaDestrueix(clau) {
    const chart = window.economiaCharts[clau];
    if (chart) {
        chart.destroy();
        delete window.economiaCharts[clau];
    }
}

window.destroyEconomiaCharts = function () {
    for (const clau of Object.keys(window.economiaCharts)) {
        economiaDestrueix(clau);
    }
};

// payload: { labels: [any...], series: [{ id, values: [import|null...], mitjana }] }
// Una barra per any; l'últim any, ressaltat; línia discontínua amb la mitjana. Cada gràfica té la seva escala (les àrees són de mides molt diferents).
window.renderEconomiaEvolucio = function (payload) {
    if (!payload || !payload.labels || !payload.series) {
        return;
    }

    const colors = payload.labels.map((_, i) =>
        i === payload.labels.length - 1 ? "#0d6efd" : "rgba(13, 110, 253, 0.4)");

    for (const serie of payload.series) {
        const canvas = document.getElementById("economiaArea-" + serie.id);
        if (!canvas) {
            continue;
        }

        economiaDestrueix(serie.id);
        window.economiaCharts[serie.id] = new Chart(canvas, {
            type: "bar",
            data: {
                labels: payload.labels,
                datasets: [
                    { type: "bar", label: "Import", data: serie.values, backgroundColor: colors, order: 2 },
                    {
                        type: "line", label: "Mitjana", order: 1,
                        data: serie.mitjana == null ? [] : payload.labels.map(() => serie.mitjana),
                        borderColor: "#dc3545", borderDash: [6, 4], borderWidth: 2, pointRadius: 0, pointHitRadius: 6, fill: false
                    }
                ]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: {
                    legend: { display: false },
                    tooltip: { callbacks: { label: ctx => ctx.dataset.label + ": " + economiaEuros(ctx.parsed.y) } }
                },
                scales: {
                    y: { beginAtZero: true, ticks: { callback: economiaEurosCompacte } },
                    x: { ticks: { maxRotation: 90, minRotation: 0, autoSkip: true } }
                }
            }
        });
    }
};

// payload: { labels: [àrea...], anyA, valuesA: [...], anyB, valuesB: [...] }
window.renderEconomiaComparativa = function (payload) {
    const canvas = document.getElementById("economiaComparativa");
    if (!canvas || !payload || !payload.labels) {
        return;
    }

    economiaDestrueix("comparativa");
    window.economiaCharts["comparativa"] = new Chart(canvas, {
        type: "bar",
        data: {
            labels: payload.labels,
            datasets: [
                { label: String(payload.anyA), data: payload.valuesA, backgroundColor: "rgba(108, 117, 125, 0.65)" },
                { label: String(payload.anyB), data: payload.valuesB, backgroundColor: "#0d6efd" }
            ]
        },
        options: {
            indexAxis: "y",
            responsive: true,
            maintainAspectRatio: false,
            plugins: {
                legend: { position: "top" },
                tooltip: { callbacks: { label: ctx => ctx.dataset.label + ": " + economiaEuros(ctx.parsed.x) } }
            },
            scales: {
                x: { beginAtZero: true, ticks: { callback: economiaEurosCompacte } }
            }
        }
    });
};
