using System.Net;
using System.Text;
using AppAjuntament.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AppAjuntament.Tests;

public class CachePermanentHandlerTests : IDisposable
{
    private readonly string _carpeta = Path.Combine(Path.GetTempPath(), "cache_http_tests_" + Guid.NewGuid().ToString("N"));
    private const string UrlDades = "https://do.diba.cat/api/dataset/prova";

    public void Dispose()
    {
        if (Directory.Exists(_carpeta)) Directory.Delete(_carpeta, recursive: true);
    }

    /// <summary>Servidor de mentida: respon el que li diguem i compta les peticions que li arriben.</summary>
    private sealed class ServidorFals : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Resposta { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.OK);
        public int Peticions { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Peticions++;
            return Task.FromResult(Resposta(request));
        }
    }

    private static HttpResponseMessage Ok(string cos, string tipus = "application/json") =>
        new(HttpStatusCode.OK) { Content = new StringContent(cos, Encoding.UTF8, tipus) };

    private HttpClient Client(ServidorFals servidor, string[]? hosts = null) =>
        new(new CachePermanentHandler(null, _carpeta, hosts) { InnerHandler = servidor });

    [Fact]
    public async Task Amb_la_diputacio_sana_es_fan_peticions_de_debo_i_es_desa_la_copia()
    {
        var servidor = new ServidorFals { Resposta = _ => Ok("{\"n\":1}") };
        var client = Client(servidor);

        var r1 = await client.GetAsync(UrlDades);
        var r2 = await client.GetAsync(UrlDades);

        Assert.Equal("{\"n\":1}", await r1.Content.ReadAsStringAsync());   // el cos continua llegible després de desar-lo
        Assert.Equal("{\"n\":1}", await r2.Content.ReadAsStringAsync());
        Assert.Equal(2, servidor.Peticions);                                // no és una memòria cau: sempre pregunta
        Assert.False(r2.Headers.Contains(CachePermanentHandler.CapcaleraRespostaAntiga));
        Assert.NotEmpty(Directory.GetFiles(_carpeta, "*.bin"));
    }

    [Fact]
    public async Task Si_la_diputacio_dona_500_es_serveix_l_ultima_resposta_bona()
    {
        var servidor = new ServidorFals { Resposta = _ => Ok("{\"n\":42}") };
        var client = Client(servidor);
        await client.GetAsync(UrlDades);

        servidor.Resposta = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);
        var r = await client.GetAsync(UrlDades);

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("{\"n\":42}", await r.Content.ReadAsStringAsync());
        Assert.Equal("application/json", r.Content.Headers.ContentType?.MediaType);
        Assert.True(r.Headers.Contains(CachePermanentHandler.CapcaleraRespostaAntiga));
    }

    [Fact]
    public async Task Si_cau_la_xarxa_o_hi_ha_timeout_tambe_es_serveix_la_copia()
    {
        var servidor = new ServidorFals { Resposta = _ => Ok("dades") };
        var client = Client(servidor);
        await client.GetAsync(UrlDades);

        servidor.Resposta = _ => throw new HttpRequestException("xarxa caiguda");
        Assert.Equal("dades", await (await client.GetAsync(UrlDades)).Content.ReadAsStringAsync());

        servidor.Resposta = _ => throw new TaskCanceledException("timeout");
        Assert.Equal("dades", await (await client.GetAsync(UrlDades)).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Amb_un_timeout_de_debo_del_client_tambe_es_serveix_la_copia()
    {
        var servidor = new ServidorFals { Resposta = _ => Ok("dades") };
        await Client(servidor).GetAsync(UrlDades);

        // Ara el servidor "es queda penjat": no respon fins que HttpClient talla per timeout.
        var penjat = new PenjatFals();
        using var client2 = new HttpClient(new CachePermanentHandler(null, _carpeta, null) { InnerHandler = penjat })
            { Timeout = TimeSpan.FromMilliseconds(300) };

        var r = await client2.GetAsync(UrlDades);

        Assert.Equal("dades", await r.Content.ReadAsStringAsync());
        Assert.True(r.Headers.Contains(CachePermanentHandler.CapcaleraRespostaAntiga));
    }

    /// <summary>Servidor que no respon mai: només acaba quan se'l cancel·la.</summary>
    private sealed class PenjatFals : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task La_copia_sobreviu_a_un_reinici_de_l_aplicacio()
    {
        var servidor = new ServidorFals { Resposta = _ => Ok("de ahir") };
        await Client(servidor).GetAsync(UrlDades);

        // "Reinici": un handler i un client nous sobre la mateixa carpeta, i ara la Diputació no respon.
        var caigut = new ServidorFals { Resposta = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) };
        var r = await Client(caigut).GetAsync(UrlDades);

        Assert.Equal("de ahir", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Sense_cap_copia_l_error_passa_tal_qual()
    {
        var servidor = new ServidorFals { Resposta = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError) };

        var r = await Client(servidor).GetAsync(UrlDades);

        Assert.Equal(HttpStatusCode.InternalServerError, r.StatusCode);

        servidor.Resposta = _ => throw new HttpRequestException("xarxa caiguda");
        await Assert.ThrowsAsync<HttpRequestException>(() => Client(servidor).GetAsync(UrlDades));
    }

    [Fact]
    public async Task Un_404_no_es_substitueix_per_la_copia()
    {
        var servidor = new ServidorFals { Resposta = _ => Ok("existia") };
        var client = Client(servidor);
        await client.GetAsync(UrlDades);

        servidor.Resposta = _ => new HttpResponseMessage(HttpStatusCode.NotFound);
        var r = await client.GetAsync(UrlDades);

        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);   // el recurs ja no existeix: no s'amaga
    }

    [Fact]
    public async Task Cada_adreca_te_la_seva_copia()
    {
        var servidor = new ServidorFals { Resposta = r => Ok("per " + r.RequestUri!.AbsolutePath) };
        var client = Client(servidor);
        await client.GetAsync("https://do.diba.cat/api/dataset/a");
        await client.GetAsync("https://do.diba.cat/api/dataset/b");

        servidor.Resposta = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);

        Assert.Equal("per /api/dataset/a", await (await client.GetAsync("https://do.diba.cat/api/dataset/a")).Content.ReadAsStringAsync());
        Assert.Equal("per /api/dataset/b", await (await client.GetAsync("https://do.diba.cat/api/dataset/b")).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.InternalServerError, (await client.GetAsync("https://do.diba.cat/api/dataset/c")).StatusCode);
    }

    [Fact]
    public async Task No_toca_les_peticions_que_no_son_get_ni_els_servidors_que_no_son_de_dades()
    {
        var servidor = new ServidorFals { Resposta = _ => Ok("x") };
        var client = Client(servidor);

        await client.GetAsync("https://media.diba.cat/imatge.jpg");           // imatges: no
        await client.GetAsync("https://dadesobertes.seu-e.cat/api/x");        // altre tercer: no
        await client.PostAsync(UrlDades, new StringContent("{}"));            // no és GET: no

        Assert.False(Directory.Exists(_carpeta) && Directory.GetFiles(_carpeta).Length > 0);
    }

    [Fact]
    public async Task Si_no_es_pot_escriure_al_disc_la_peticio_funciona_igual()
    {
        // La "carpeta" és un fitxer: crear-hi dins és impossible.
        var fitxer = Path.Combine(Path.GetTempPath(), "no_es_carpeta_" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(fitxer, "x");
        try
        {
            var client = new HttpClient(new CachePermanentHandler(null, fitxer, null)
                { InnerHandler = new ServidorFals { Resposta = _ => Ok("dades") } });

            var r = await client.GetAsync(UrlDades);

            Assert.Equal("dades", await r.Content.ReadAsStringAsync());
        }
        finally { File.Delete(fitxer); }
    }

    [Fact]
    public void El_contenidor_d_injeccio_construeix_el_handler_i_s_aplica_a_tots_els_clients()
    {
        // Regressió: el registre de Program.cs (ConfigureHttpClientDefaults + AddTransient) ha de resoldre.
        var serveis = new ServiceCollection();
        serveis.AddLogging();
        serveis.AddTransient<CachePermanentHandler>();
        serveis.ConfigureHttpClientDefaults(http => http.AddHttpMessageHandler<CachePermanentHandler>());
        serveis.AddHttpClient("prova");

        using var proveidor = serveis.BuildServiceProvider(validateScopes: true);

        Assert.NotNull(proveidor.GetRequiredService<IHttpClientFactory>().CreateClient("prova"));
    }
}
