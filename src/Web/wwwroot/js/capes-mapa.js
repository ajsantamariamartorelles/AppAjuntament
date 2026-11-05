// Capes base comunes dels mapes Leaflet: satèl·lit per defecte, amb el mapa de carrers com a alternativa.
window.afegirCapesBaseMapa = function (mapa) {
    const satelit = L.tileLayer(
        'https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}', {
            maxZoom: 19,
            attribution: 'Imatges © Esri, Maxar, Earthstar Geographics'
        });
    const carrers = L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
    });

    satelit.addTo(mapa);
    L.control.layers({ 'Satèl·lit': satelit, 'Mapa': carrers }, null, { position: 'topright' }).addTo(mapa);
};
