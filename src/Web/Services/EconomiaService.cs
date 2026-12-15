using System.Globalization;
using System.Text.Json;
using AppAjuntament.Models;
using AppAjuntament.Models.Economia.Dto;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AppAjuntament.Services;

public class EconomiaService : IEconomiaService
{
    /// <summary>Liquidació del pressupost (econòmic i per programes).</summary>
    private const string RecursLiquidacio = "5b96829f-d724-4059-a38a-abf514830558";
    private static readonly TimeSpan DuradaCache = TimeSpan.FromHours(24);

    private readonly CkanApiService _ckan;
    private readonly IMemoryCache _cache;
    private readonly IOptions<AjuntamentSettings> _settings;

    public EconomiaService(CkanApiService ckan, IMemoryCache cache, IOptions<AjuntamentSettings> settings)
    {
        _ckan = ckan;
        _cache = cache;
        _settings = settings;
    }

    public async Task<EvolucioDespesaDto?> ObtenirEvolucioDespesaAsync()
    {
        var digits = new string((_settings.Value.CodiEns ?? string.Empty).Where(char.IsDigit).ToArray());
        if (!long.TryParse(digits, out var codiEns)) return null;

        var clau = $"economia:evolucio-despesa:{codiEns}";
        if (_cache.TryGetValue(clau, out EvolucioDespesaDto? enCache) && enCache != null) return enCache;

        // Despesa (D) per programes (F), àrees de despesa (nivell 1): són 6 registres per exercici.
        var resultat = await _ckan.GetDatastoreSearch(RecursLiquidacio, limit: 1000, filters: new Dictionary<string, object>
        {
            ["CODI_ENS"] = codiEns,
            ["NIVELL"] = 1,
            ["TIPUS_PARTIDA"] = "D",
            ["TIPUS_CLASSIF"] = "F"
        });
        if (resultat == null) return null;

        var evolucio = Construir(resultat.Records);
        if (evolucio.Anys.Count == 0) return null;

        _cache.Set(clau, evolucio, DuradaCache);
        return evolucio;
    }

    /// <summary>
    /// Construeix l'evolució a partir dels registres de l'API. Només es consideren les àrees de despesa
    /// (despesa, classificació per programes, nivell 1) i no s'hi fa cap agrupació addicional.
    /// </summary>
    public static EvolucioDespesaDto Construir(IEnumerable<Dictionary<string, object>> registres)
    {
        var arees = new Dictionary<int, (int Any, string Nom)>();
        var anys = new Dictionary<int, DespesaAnyDto>();

        foreach (var r in registres)
        {
            if (Text(r, "TIPUS_PARTIDA") != "D" || Text(r, "TIPUS_CLASSIF") != "F" || Text(r, "NIVELL") != "1") continue;
            if (!int.TryParse(Text(r, "ANY_EXERCICI"), out var any)) continue;
            if (!int.TryParse(Text(r, "CODI_PANTALLA"), out var codi)) continue;
            if (!TryParseImport(Text(r, "IMPORT_DRET_OBLIG"), out var import)) continue;

            if (!anys.TryGetValue(any, out var dto)) anys[any] = dto = new DespesaAnyDto { Any = any };
            dto.ImportPerArea[codi] = dto.ImportPerArea.GetValueOrDefault(codi) + import;

            // El nom d'una àrea és el de l'exercici més recent on apareix.
            var nom = Text(r, "DESCRIPCIO") ?? string.Empty;
            if (!arees.TryGetValue(codi, out var actual) || any > actual.Any) arees[codi] = (any, nom);
        }

        return new EvolucioDespesaDto
        {
            Arees = arees.OrderBy(a => a.Key).Select(a => new AreaDespesaDto { Codi = a.Key, Nom = a.Value.Nom }).ToList(),
            Anys = anys.Values.OrderByDescending(a => a.Any).ToList()
        };
    }

    /// <summary>Les dades obertes porten els imports amb coma decimal ("62852,00").</summary>
    public static bool TryParseImport(string? text, out decimal import)
    {
        import = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var net = text.Trim();
        if (net.Contains(',')) net = net.Replace(".", "").Replace(',', '.');
        return decimal.TryParse(net, NumberStyles.Float, CultureInfo.InvariantCulture, out import);
    }

    private static string? Text(Dictionary<string, object> registre, string camp)
    {
        if (!registre.TryGetValue(camp, out var valor) || valor == null) return null;
        if (valor is JsonElement e)
        {
            return e.ValueKind switch
            {
                JsonValueKind.String => e.GetString(),
                JsonValueKind.Number => e.GetRawText(),
                JsonValueKind.Null => null,
                _ => e.GetRawText()
            };
        }
        return Convert.ToString(valor, CultureInfo.InvariantCulture);
    }
}
