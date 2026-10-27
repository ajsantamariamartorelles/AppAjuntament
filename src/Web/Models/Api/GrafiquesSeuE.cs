using System.Globalization;
using System.Text.Json;

namespace AppAjuntament.Models.Api;

/// <summary>Una sèrie de la gràfica (una línia): el seu nom i un valor per etiqueta (null = sense dada).</summary>
public sealed record SerieGrafica(string Nom, List<double?> Valors);

/// <summary>Dades llestes per pintar una gràfica de Chart.js a la pàgina d'una API del SEU-e.</summary>
public sealed record DadesGrafica(
    string Titol,
    string Tipus,
    List<string> Etiquetes,
    List<SerieGrafica> Series,
    string? EtiquetaEixY,
    bool ComencaAZero);

/// <summary>
/// Quines APIs del SEU-e tenen gràfica i com es construeix a partir dels registres. Afegir una gràfica nova és
/// afegir una línia a <see cref="Definicions"/>; no cal tocar la pàgina.
/// </summary>
public static class GrafiquesSeuE
{
    private sealed record Definicio(
        string Titol,
        string CampX,
        bool XEsData,
        string Tipus,
        (string Camp, string Nom)[] Series,
        string? EtiquetaEixY,
        bool ComencaAZero);

    private static readonly Dictionary<int, Definicio> Definicions = new()
    {
        // Període mitjà de pagament a proveïdors (PMP): un valor per trimestre, en dies.
        [34] = new("Període mitjà de pagament a proveïdors", "DATA_ACTUALITZACIO", true, "line",
            new[] { ("PERIODE_MIG_PAGAMENT", "Període mitjà de pagament") }, "dies", true),

        // Padró municipal d'habitants: homes, dones i total per any.
        [36] = new("Població per any i sexe", "ANY", false, "line",
            new[] { ("HOMES", "Homes"), ("DONES", "Dones"), ("TOTAL", "Total") }, "habitants", false),
    };

    /// <summary>Si aquesta API té gràfica definida.</summary>
    public static bool Te(int apiId) => Definicions.ContainsKey(apiId);

    /// <summary>
    /// Construeix les dades de la gràfica ordenades de més antic a més recent. Torna null si l'API no té gràfica
    /// o no hi ha cap punt amb dades.
    /// </summary>
    public static DadesGrafica? Construeix(int apiId, IEnumerable<Dictionary<string, object>> registres)
    {
        if (!Definicions.TryGetValue(apiId, out var def)) return null;

        var punts = new List<(double Ordre, string Etiqueta, double?[] Valors)>();
        foreach (var registre in registres)
        {
            if (!registre.TryGetValue(def.CampX, out var brutX)) continue;

            double ordre;
            string etiqueta;
            if (def.XEsData)
            {
                if (!TryData(brutX, out var data)) continue;
                ordre = data.Ticks;
                etiqueta = data.ToString("MM/yyyy", CultureInfo.InvariantCulture);
            }
            else
            {
                if (!TryNumero(brutX, out var x)) continue;
                ordre = x;
                etiqueta = x.ToString("0", CultureInfo.InvariantCulture);
            }

            var valors = def.Series
                .Select(s => registre.TryGetValue(s.Camp, out var brut) && TryNumero(brut, out var v) ? (double?)v : null)
                .ToArray();
            if (valors.All(v => v is null)) continue;

            punts.Add((ordre, etiqueta, valors));
        }

        if (punts.Count == 0) return null;

        var ordenats = punts.OrderBy(p => p.Ordre).ToList();
        var series = def.Series
            .Select((s, i) => new SerieGrafica(s.Nom, ordenats.Select(p => p.Valors[i]).ToList()))
            .ToList();

        return new DadesGrafica(def.Titol, def.Tipus, ordenats.Select(p => p.Etiqueta).ToList(), series,
            def.EtiquetaEixY, def.ComencaAZero);
    }

    private static bool TryNumero(object? brut, out double valor)
    {
        valor = 0;
        switch (brut)
        {
            case null:
                return false;
            case JsonElement { ValueKind: JsonValueKind.Number } e:
                return e.TryGetDouble(out valor);
            case JsonElement { ValueKind: JsonValueKind.String } e:
                return double.TryParse(e.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out valor);
            case JsonElement:
                return false;
            case string s:
                return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out valor);
            case IConvertible c:
                try { valor = c.ToDouble(CultureInfo.InvariantCulture); return true; }
                catch { return false; }
            default:
                return false;
        }
    }

    private static bool TryData(object? brut, out DateTime data)
    {
        data = default;
        var text = brut switch
        {
            JsonElement { ValueKind: JsonValueKind.String } e => e.GetString(),
            DateTime d => d.ToString("o", CultureInfo.InvariantCulture),
            string s => s,
            _ => null
        };
        return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out data);
    }
}
