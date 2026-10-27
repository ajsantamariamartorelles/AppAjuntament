using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AppAjuntament.Services;

/// <summary>
/// Còpia permanent de les respostes de les APIs de dades de la Diputació de Barcelona. Cada resposta correcta
/// (2xx) d'una petició GET es desa al disc; si més endavant la Diputació falla (error 5xx, timeout o xarxa), es
/// serveix l'última resposta bona en lloc de l'error. És un "stale-if-error": amb el servei sa sempre es fan
/// peticions de debò, i la còpia només entra en joc quan no n'hi ha cap altra.
///
/// Només actua sobre els servidors de <see cref="HostsDeDades"/> (no sobre imatges ni altres tercers), i la
/// resposta servida porta la capçalera <see cref="CapcaleraRespostaAntiga"/> amb la data en què es va desar.
/// </summary>
public class CachePermanentHandler : DelegatingHandler
{
    /// <summary>Servidors de dades de la Diputació. Les imatges (media.diba.cat) no hi són a propòsit.</summary>
    public static readonly string[] HostsDeDades =
    {
        "do.diba.cat", "api.diba.cat", "gissrv.diba.cat", "incendis.diba.cat"
    };

    public const string CapcaleraRespostaAntiga = "X-Resposta-Antiga";
    private const long MidaMaximaBytes = 20 * 1024 * 1024;

    private readonly string _carpeta;
    private readonly ILogger<CachePermanentHandler>? _logger;
    private readonly string[] _hosts;

    /// <param name="carpeta">On es desen les còpies; per defecte, App_Data/cache/http.</param>
    /// <param name="hosts">Servidors on s'aplica; per defecte, <see cref="HostsDeDades"/>.</param>
    public CachePermanentHandler(ILogger<CachePermanentHandler>? logger = null, string? carpeta = null, string[]? hosts = null)
    {
        _logger = logger;
        _carpeta = carpeta ?? Path.Combine(AppContext.BaseDirectory, "App_Data", "cache", "http");
        _hosts = hosts ?? HostsDeDades;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!ElsAplica(request))
            return await base.SendAsync(request, cancellationToken);

        HttpResponseMessage resposta;
        try
        {
            resposta = await base.SendAsync(request, cancellationToken);
        }
        catch (Exception ex) when (EsFalladaDelServidor(ex))
        {
            // Xarxa caiguda o timeout: provem la còpia.
            var antiga = LlegirCopia(request.RequestUri!);
            if (antiga is null) throw;
            _logger?.LogWarning(ex, "La Diputació no respon ({Url}): es serveix l'última resposta desada", request.RequestUri);
            return antiga;
        }

        if (resposta.IsSuccessStatusCode)
        {
            return await DesaICopia(request.RequestUri!, resposta, cancellationToken);
        }

        if ((int)resposta.StatusCode >= 500)
        {
            var antiga = LlegirCopia(request.RequestUri!);
            if (antiga is not null)
            {
                _logger?.LogWarning("La Diputació ha respost {Codi} ({Url}): es serveix l'última resposta desada",
                    (int)resposta.StatusCode, request.RequestUri);
                resposta.Dispose();
                return antiga;
            }
        }

        return resposta;   // 4xx (p. ex. 404) o un 5xx sense còpia: es deixa passar tal qual
    }

    /// <summary>
    /// Fallada del servidor o de la xarxa. També hi entra qualsevol cancel·lació: dins d'un handler el timeout de
    /// HttpClient arriba com un <see cref="TaskCanceledException"/> corrent, indistingible d'una cancel·lació de qui
    /// crida (la conversió a «timeout» passa després, fora del handler). Servir la còpia en aquest cas és inofensiu:
    /// qui ha cancel·lat ja no n'aprofitarà la resposta.
    /// </summary>
    private static bool EsFalladaDelServidor(Exception ex) =>
        ex is HttpRequestException or IOException or TimeoutException or TaskCanceledException;

    private bool ElsAplica(HttpRequestMessage request) =>
        request.Method == HttpMethod.Get
        && request.RequestUri is { IsAbsoluteUri: true } uri
        && _hosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);

    private string RutaBase(Uri uri)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(uri.AbsoluteUri))).ToLowerInvariant();
        return Path.Combine(_carpeta, hash[..32]);
    }

    private sealed record Meta(string Url, string? TipusContingut, DateTimeOffset Desada);

    private async Task<HttpResponseMessage> DesaICopia(Uri uri, HttpResponseMessage resposta, CancellationToken cancellationToken)
    {
        byte[] cos;
        try
        {
            cos = await resposta.Content.ReadAsByteArrayAsync(cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return resposta;   // no s'ha pogut llegir el cos: es deixa com estava (no es desa res)
        }

        // El cos ja és a memòria: es torna a posar perquè qui crida el pugui llegir.
        var tipus = resposta.Content.Headers.ContentType;
        resposta.Content = new ByteArrayContent(cos);
        if (tipus is not null) resposta.Content.Headers.ContentType = tipus;

        if (cos.Length > 0 && cos.Length <= MidaMaximaBytes)
        {
            try
            {
                Directory.CreateDirectory(_carpeta);
                var ruta = RutaBase(uri);
                var temporalCos = ruta + ".bin.tmp";
                var temporalMeta = ruta + ".json.tmp";
                await File.WriteAllBytesAsync(temporalCos, cos, cancellationToken);
                await File.WriteAllTextAsync(temporalMeta,
                    JsonSerializer.Serialize(new Meta(uri.AbsoluteUri, tipus?.ToString(), DateTimeOffset.UtcNow)), cancellationToken);
                File.Move(temporalCos, ruta + ".bin", overwrite: true);
                File.Move(temporalMeta, ruta + ".json", overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Sense disc la petició funciona igual; només es perd el recurs de darrera instància.
                _logger?.LogWarning(ex, "No s'ha pogut desar la còpia de {Url}", uri);
            }
        }

        return resposta;
    }

    private HttpResponseMessage? LlegirCopia(Uri uri)
    {
        try
        {
            var ruta = RutaBase(uri);
            if (!File.Exists(ruta + ".bin") || !File.Exists(ruta + ".json")) return null;

            var meta = JsonSerializer.Deserialize<Meta>(File.ReadAllText(ruta + ".json"));
            var resposta = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(File.ReadAllBytes(ruta + ".bin")) };
            if (meta?.TipusContingut is { } t && System.Net.Http.Headers.MediaTypeHeaderValue.TryParse(t, out var tipus))
                resposta.Content.Headers.ContentType = tipus;
            resposta.Headers.TryAddWithoutValidation(CapcaleraRespostaAntiga,
                (meta?.Desada ?? DateTimeOffset.UtcNow).ToString("o"));
            return resposta;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _logger?.LogWarning(ex, "No s'ha pogut llegir la còpia de {Url}", uri);
            return null;
        }
    }
}
