// seue.js - Gràfics de les pàgines de dades obertes de la seu electrònica

window.seuEGrafics = window.seuEGrafics || {};

function seuEFormat(valor, format, compacte) {
    if (valor == null) {
        return "";
    }
    const n = Number(valor);
    if (format === "euros") {
        const opcions = compacte ? { notation: "compact", maximumFractionDigits: 1 } : { maximumFractionDigits: 0 };
        return n.toLocaleString("ca-ES", opcions) + " €";
    }
    if (format === "dies") {
        return n.toLocaleString("ca-ES", { maximumFractionDigits: 1 }) + (n === 1 ? " dia" : " dies");
    }
    return n.toLocaleString("ca-ES");
}

function seuEDestrueix(clau) {
    const grafic = window.seuEGrafics[clau];
    if (grafic) {
        grafic.destroy();
        delete window.seuEGrafics[clau];
    }
}

window.destroySeuEGrafics = function () {
    for (const clau of Object.keys(window.seuEGrafics)) {
        seuEDestrueix(clau);
    }
};

// Escriu el valor al final de cada barra: qui mira el gràfic ha de poder llegir la xifra sense passar el ratolí per sobre.
const seuEValorsAlFinal = {
    id: "seuEValorsAlFinal",
    afterDatasetsDraw(chart, _args, opcions) {
        const { ctx } = chart;
        const horitzontal = chart.options.indexAxis === "y";
        ctx.save();
        ctx.font = "600 12px system-ui, sans-serif";
        ctx.fillStyle = "#212529";
        if (opcions.apilat) {
            // En barres apilades només s'escriu el total, al final de la pila: les xifres de cada tros es trepitjarien.
            const totals = [];
            chart.data.datasets.forEach((dataset, i) => {
                if (dataset.type === "line") {
                    return;
                }
                chart.getDatasetMeta(i).data.forEach((barra, j) => {
                    const valor = dataset.data[j];
                    if (valor == null || valor === 0) {
                        return;
                    }
                    const actual = totals[j] || { suma: 0, x: 0, y: barra.y };
                    actual.suma += Number(valor);
                    actual.x = Math.max(actual.x, barra.x, barra.base);
                    totals[j] = actual;
                });
            });
            ctx.textAlign = "left";
            ctx.textBaseline = "middle";
            totals.forEach(total => {
                if (total) {
                    ctx.fillText(seuEFormat(total.suma, opcions.format, true), total.x + 6, total.y);
                }
            });
            ctx.restore();
            return;
        }
        chart.data.datasets.forEach((dataset, i) => {
            if (dataset.type === "line") {
                return;
            }
            chart.getDatasetMeta(i).data.forEach((barra, j) => {
                const valor = dataset.data[j];
                if (valor == null) {
                    return;
                }
                const text = seuEFormat(valor, opcions.format, true);
                if (horitzontal) {
                    ctx.textAlign = "left";
                    ctx.textBaseline = "middle";
                    ctx.fillText(text, Math.max(barra.x, barra.base) + 6, barra.y);
                } else {
                    ctx.textAlign = "center";
                    ctx.textBaseline = valor < 0 ? "top" : "bottom";
                    ctx.fillText(text, barra.x, valor < 0 ? barra.y + 4 : barra.y - 4);
                }
            });
        });
        ctx.restore();
    }
};

// payload: { tipus: "barres"|"barresH", format: "euros"|"dies", etiquetes: [...], series: [{ nom, valors, colors }],
//            apilat, limit, etiquetaLimit }
window.renderSeuEGrafic = function (canvasId, payload) {
    if (!payload || !payload.etiquetes || !payload.series) {
        return;
    }

    // Els gràfics de canvas que ja no són al DOM (s'ha canviat de tema) s'alliberen.
    for (const clau of Object.keys(window.seuEGrafics)) {
        if (!document.getElementById(clau)) {
            seuEDestrueix(clau);
        }
    }

    const canvas = document.getElementById(canvasId);
    if (!canvas) {
        return;
    }
    seuEDestrueix(canvasId);

    const horitzontal = payload.tipus === "barresH";
    const datasets = payload.series.map(serie => ({
        type: "bar",
        label: serie.nom,
        data: serie.valors,
        backgroundColor: serie.colors.length === 1 ? serie.colors[0] : serie.colors,
        borderRadius: 3,
        maxBarThickness: 36,
        order: 2
    }));
    if (payload.limit != null) {
        datasets.push({
            type: "line",
            label: payload.etiquetaLimit || "Límit",
            data: payload.etiquetes.map(() => payload.limit),
            borderColor: "#dc3545",
            borderDash: [6, 4],
            borderWidth: 2,
            pointRadius: 0,
            pointHitRadius: 6,
            fill: false,
            order: 1
        });
    }

    const eixValor = {
        beginAtZero: true,
        stacked: !!payload.apilat,
        grace: "12%",
        ticks: { callback: v => seuEFormat(v, payload.format, true), precision: 0 }
    };
    const eixCategoria = { stacked: !!payload.apilat, ticks: { autoSkip: false } };

    window.seuEGrafics[canvasId] = new Chart(canvas, {
        type: "bar",
        data: { labels: payload.etiquetes, datasets },
        options: {
            indexAxis: horitzontal ? "y" : "x",
            responsive: true,
            maintainAspectRatio: false,
            layout: { padding: horitzontal ? { right: 70 } : { top: 22 } },
            plugins: {
                legend: { display: payload.series.length > 1 || payload.limit != null, position: "top" },
                tooltip: {
                    callbacks: {
                        label: ctx => ctx.dataset.label + ": " + seuEFormat(horitzontal ? ctx.parsed.x : ctx.parsed.y, payload.format, false)
                    }
                },
                seuEValorsAlFinal: { format: payload.format, apilat: !!payload.apilat }
            },
            scales: horitzontal ? { x: eixValor, y: eixCategoria } : { y: eixValor, x: eixCategoria }
        },
        plugins: [seuEValorsAlFinal]
    });
};
