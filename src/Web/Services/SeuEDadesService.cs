using System.Globalization;
using System.Text.Json;
using AppAjuntament.Models;
using AppAjuntament.Models.Api;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AppAjuntament.Services;

public class SeuEDadesService : ISeuEDadesService
{
    private static readonly TimeSpan DuradaCache = TimeSpan.FromHours(6);

    private readonly CkanApiService _ckan;
    private readonly IMemoryCache _cache;
    private readonly IOptions<AjuntamentSettings> _settings;

    public SeuEDadesService(CkanApiService ckan, IMemoryCache cache, IOptions<AjuntamentSettings> settings)
    {
        _ckan = ckan;
        _cache = cache;
        _settings = settings;
    }

    public async Task<ResultatConjuntSeuE?> ObtenirAsync(ConjuntSeuE conjunt)
    {
        var codiEns = new string((_settings.Value.CodiEns ?? string.Empty).Where(char.IsDigit).ToArray());
        if (codiEns.Length == 0) return null;

        var recurs = SeuApiCatalog.GetAllApis().FirstOrDefault(a => a.Id == conjunt.ApiId)?.ResourceId;
        if (string.IsNullOrEmpty(recurs) || conjunt.RutaPropia != null) return null;

        var clau = $"seue:{conjunt.ApiId}:{codiEns}";
        if (_cache.TryGetValue(clau, out ResultatConjuntSeuE? enCache) && enCache != null) return enCache;

        // Segons el conjunt, el camp de l'ens és de text o numèric i l'API respon error (409) si el tipus no
        // coincideix; es prova primer el text, que és el més habitual.
        CkanSearchResult? resposta = null;
        foreach (var valorEns in new object[] { codiEns, long.Parse(codiEns, CultureInfo.InvariantCulture) })
        {
            var filtres = new Dictionary<string, object> { [conjunt.CampEns] = valorEns };
            if (conjunt.FiltresExtra != null)
            {
                foreach (var (camp, valor) in conjunt.FiltresExtra) filtres[camp] = valor;
            }

            resposta = await _ckan.GetDatastoreSearch(recurs, limit: conjunt.Files, filters: filtres, sort: conjunt.Ordre);
            if (resposta != null) break;
        }
        if (resposta == null) return null;

        var resultat = new ResultatConjuntSeuE(resposta.Total, NomesUltimAny(resposta.Records, conjunt.CampAny));
        _cache.Set(clau, resultat, DuradaCache);
        return resultat;
    }

    /// <summary>
    /// Si el conjunt és anual (<paramref name="campAny"/>), es queda només amb les files de l'any més recent:
    /// la taula d'una pàgina divulgativa no ha de barrejar exercicis.
    /// </summary>
    public static IReadOnlyList<Dictionary<string, object>> NomesUltimAny(List<Dictionary<string, object>> registres, string? campAny)
    {
        if (string.IsNullOrEmpty(campAny)) return registres;

        var anys = registres
            .Select(r => (Registre: r, Any: int.TryParse(Text(r, campAny), NumberStyles.Integer, CultureInfo.InvariantCulture, out var a) ? a : (int?)null))
            .ToList();
        var ultim = anys.Max(x => x.Any);
        return ultim == null ? registres : anys.Where(x => x.Any == ultim).Select(x => x.Registre).ToList();
    }

    private static string? Text(Dictionary<string, object> registre, string camp)
    {
        if (!registre.TryGetValue(camp, out var valor) || valor == null) return null;
        if (valor is JsonElement e)
        {
            return e.ValueKind switch
            {
                JsonValueKind.String => e.GetString(),
                JsonValueKind.Null => null,
                _ => e.GetRawText()
            };
        }
        return Convert.ToString(valor, CultureInfo.InvariantCulture);
    }
}
