// Gràfica de les pàgines d'API del SEU-e (SeuEApiDetail.razor). Es carrega com a mòdul des de la pàgina, i fa servir
// Chart.js, que ja és carregat globalment a _Host.cshtml.
let grafica = null;

const COLORS = ['#0d6efd', '#d63384', '#198754', '#fd7e14'];

export function pinta(idCanvas, dades) {
    const canvas = document.getElementById(idCanvas);
    if (!canvas || typeof Chart === 'undefined') {
        return false;
    }

    destrueix();

    grafica = new Chart(canvas, {
        type: dades.tipus,
        data: {
            labels: dades.etiquetes,
            datasets: dades.series.map((serie, i) => ({
                label: serie.nom,
                data: serie.valors,
                borderColor: COLORS[i % COLORS.length],
                backgroundColor: COLORS[i % COLORS.length] + '33',
                tension: 0.25,
                spanGaps: true,
                pointRadius: 3,
                borderWidth: 2
            }))
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            interaction: { mode: 'index', intersect: false },
            plugins: {
                legend: { display: dades.series.length > 1, position: 'bottom' },
                title: { display: false }
            },
            scales: {
                y: {
                    beginAtZero: !!dades.comencaAZero,
                    title: { display: !!dades.etiquetaEixY, text: dades.etiquetaEixY || '' }
                }
            }
        }
    });

    return true;
}

export function destrueix() {
    if (grafica) {
        grafica.destroy();
        grafica = null;
    }
}
