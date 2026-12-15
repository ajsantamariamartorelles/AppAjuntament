// Mapa de les rutes senderistes: un traçat per ruta, sobre el mapa base comú (satèl·lit per defecte).
window.rutesMapa = (function () {
    let mapa = null;
    let capes = {};

    function destrueix() {
        if (mapa) { mapa.remove(); mapa = null; }
        capes = {};
    }

    return {
        // rutes: [{ slug, nom, color, punts: [[lat, lon], ...] }]
        init: function (containerId, rutes) {
            destrueix();
            if (!document.getElementById(containerId)) return false;

            mapa = L.map(containerId, { scrollWheelZoom: false }).setView([41.5197, 2.2539], 14);
            window.afegirCapesBaseMapa(mapa);

            const totes = [];
            rutes.forEach(function (r) {
                if (!r.punts || r.punts.length === 0) return;
                // Vora blanca sota el color, perquè el traçat es llegeixi sobre la imatge de satèl·lit.
                const vora = L.polyline(r.punts, { color: '#ffffff', weight: 8, opacity: 0.85 });
                const linia = L.polyline(r.punts, { color: r.color, weight: 4, opacity: 1 });
                const grup = L.featureGroup([vora, linia]).addTo(mapa);
                linia.bindTooltip(r.nom, { sticky: true });
                capes[r.slug] = grup;
                r.punts.forEach(function (p) { totes.push(p); });
            });

            if (totes.length > 0) mapa.fitBounds(L.latLngBounds(totes), { padding: [20, 20] });
            return true;
        },
        // Centra el mapa en una ruta i la porta al davant.
        focus: function (slug) {
            const grup = capes[slug];
            if (!mapa || !grup) return;
            document.getElementById('rutes-map')?.scrollIntoView({ behavior: 'smooth', block: 'center' });
            grup.bringToFront();
            mapa.fitBounds(grup.getBounds(), { padding: [30, 30] });
        },
        destrueix: destrueix
    };
})();
