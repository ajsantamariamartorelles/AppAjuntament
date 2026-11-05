using System.Globalization;
using System.Xml.Linq;
using AppAjuntament.Models;
using AppAjuntament.Models.Rutes.Dto;
using Microsoft.EntityFrameworkCore;

namespace AppAjuntament.Services;

public class RutesService : IRutesService
{
    private const double RadiTerraKm = 6371.0088;

    private readonly IDbContextFactory<GestorSubvencionsContext> _factoria;
    private readonly IWebHostEnvironment _entorn;
    private readonly ILogger<RutesService> _logger;

    public RutesService(IDbContextFactory<GestorSubvencionsContext> factoria,
        IWebHostEnvironment entorn, ILogger<RutesService> logger)
    {
        _factoria = factoria;
        _entorn = entorn;
        _logger = logger;
    }

    public async Task<List<PatrimoniRuta>> ObtenirActivesAsync(CancellationToken ct = default)
    {
        await using var db = await _factoria.CreateDbContextAsync(ct);
        return await db.PatrimoniRutes
            .Where(r => r.Actiu)
            .OrderBy(r => r.Ordre).ThenBy(r => r.Nom)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public Task<TracatRutaDto?> ObtenirTracatAsync(PatrimoniRuta ruta, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(ruta.FitxerGpx)) return Task.FromResult<TracatRutaDto?>(null);

        // Només el nom del fitxer: el valor ve de la BD i no pot sortir de la carpeta de rutes.
        var cami = Path.Combine(_entorn.WebRootPath ?? "wwwroot", "rutes", Path.GetFileName(ruta.FitxerGpx));
        if (!File.Exists(cami))
        {
            _logger.LogWarning("No existeix el GPX de la ruta {Slug}: {Cami}", ruta.Slug, cami);
            return Task.FromResult<TracatRutaDto?>(null);
        }

        try
        {
            using var stream = File.OpenRead(cami);
            return Task.FromResult(LlegirGpx(stream));
        }
        catch (Exception ex) when (ex is System.Xml.XmlException or IOException)
        {
            _logger.LogWarning(ex, "GPX il·legible a la ruta {Slug}", ruta.Slug);
            return Task.FromResult<TracatRutaDto?>(null);
        }
    }

    /// <summary>Llegeix els punts del traçat d'un GPX i en calcula distància i desnivell de pujada.</summary>
    public static TracatRutaDto? LlegirGpx(Stream gpx)
    {
        var doc = XDocument.Load(gpx);
        var punts = doc.Descendants().Where(e => e.Name.LocalName == "trkpt").ToList();
        if (punts.Count == 0) return null;

        var resultat = new TracatRutaDto();
        double latAnterior = 0, lonAnterior = 0, altAnterior = 0;
        var hiHaAnterior = false;
        var hiHaAltitudAnterior = false;

        foreach (var p in punts)
        {
            if (!TryDouble(p.Attribute("lat")?.Value, out var lat)
                || !TryDouble(p.Attribute("lon")?.Value, out var lon))
                continue;

            resultat.Punts.Add(new[] { lat, lon });

            if (hiHaAnterior)
                resultat.DistanciaKm += Haversine(latAnterior, lonAnterior, lat, lon);

            var eleText = p.Elements().FirstOrDefault(e => e.Name.LocalName == "ele")?.Value;
            if (TryDouble(eleText, out var alt))
            {
                if (hiHaAltitudAnterior && alt > altAnterior)
                    resultat.DesnivellPositiuMetres += alt - altAnterior;
                altAnterior = alt;
                hiHaAltitudAnterior = true;
            }

            latAnterior = lat;
            lonAnterior = lon;
            hiHaAnterior = true;
        }

        return resultat.Punts.Count == 0 ? null : resultat;
    }

    private static bool TryDouble(string? text, out double valor) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out valor);

    private static double Haversine(double lat1, double lon1, double lat2, double lon2)
    {
        static double Rad(double g) => g * Math.PI / 180.0;
        var dLat = Rad(lat2 - lat1);
        var dLon = Rad(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * RadiTerraKm * Math.Asin(Math.Sqrt(a));
    }
}
