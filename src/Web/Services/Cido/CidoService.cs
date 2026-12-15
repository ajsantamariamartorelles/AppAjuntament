using System.Text.Json;
using AppAjuntament.Models.Cido.Dto;
using Microsoft.Extensions.Caching.Memory;

namespace AppAjuntament.Services.Cido;

public class CidoService : ICidoService
{
    private const string BaseApi = "https://api.diba.cat/dadesobertes/cido/v1";
    private static readonly TimeSpan DuradaCache = TimeSpan.FromHours(6);

    private readonly HttpClient _http;
    private readonly IMemoryCache _cache;
    private readonly ILogger<CidoService> _logger;

    public CidoService(HttpClient http, IMemoryCache cache, ILogger<CidoService> logger)
    {
        _http = http;
        _cache = cache;
        _logger = logger;
    }

    public async Task<FitxaCidoDto?> ObtenirAsync(CidoReferencia referencia, CancellationToken cancellationToken = default)
    {
        var clau = $"cido:{referencia.Entitat}:{referencia.Id}";
        if (_cache.TryGetValue(clau, out FitxaCidoDto? enCache) && enCache != null) return enCache;

        var arrel = $"{BaseApi}/{referencia.Entitat}/{referencia.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
        var esAjut = referencia.Tipus == TipusCido.Subvencio;

        // Les consultes són independents: es fan alhora. Si la principal falla no hi ha fitxa; si una de secundària falla, només en falta aquesta part.
        var principal = LlegeixAsync(arrel, cancellationToken);
        var documents = LlegeixAsync(arrel + "/documents", cancellationToken);
        var beneficiaris = esAjut ? LlegeixAsync(arrel + "/beneficiaris", cancellationToken) : Task.FromResult<JsonDocument?>(null);
        var materies = esAjut ? LlegeixAsync(arrel + "/materies", cancellationToken) : Task.FromResult<JsonDocument?>(null);
        await Task.WhenAll(principal, documents, beneficiaris, materies);

        using var p = await principal;
        using var d = await documents;
        using var b = await beneficiaris;
        using var m = await materies;
        if (p == null) return null;

        var fitxa = CidoFitxes.Construeix(referencia.Tipus, p.RootElement, d?.RootElement, b?.RootElement, m?.RootElement);
        if (fitxa != null) _cache.Set(clau, fitxa, DuradaCache);
        return fitxa;
    }

    private async Task<JsonDocument?> LlegeixAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            using var resposta = await _http.GetAsync(url, cancellationToken);
            if (!resposta.IsSuccessStatusCode)
            {
                _logger.LogWarning("El CIDO ha respost {Codi} a {Url}", (int)resposta.StatusCode, url);
                return null;
            }

            await using var flux = await resposta.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonDocument.ParseAsync(flux, cancellationToken: cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or IOException)
        {
            _logger.LogWarning(ex, "No s'ha pogut consultar el CIDO ({Url})", url);
            return null;
        }
    }
}
