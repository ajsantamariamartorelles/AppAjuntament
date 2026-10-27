using System.Net;
using System.Text;
using AppAjuntament.Models;
using AppAjuntament.Services;
using AppAjuntament.Tests.Infraestructura;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Xunit;

namespace AppAjuntament.Tests;

/// <summary>
/// El servei ha de distingir «la Diputació no funciona» (excepció) de «el municipi no té equipaments» (llista buida):
/// abans les dues coses es veien com un «no s'han trobat equipaments».
/// </summary>
public class EquipamentsEsportiusServiceTests : IDisposable
{
    private readonly BdProves _bd = new();

    public void Dispose() => _bd.Dispose();

    private sealed class DiputacioFalsa : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Resposta { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.OK);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(Resposta(request));
    }

    private sealed class EntornFals : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "prova";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private EquipamentsEsportiusService Servei(DiputacioFalsa diputacio)
    {
        var registre = new DatabaseLoggerService(_bd.NovaFactoria(), new HttpContextAccessor(), new EntornFals(),
            new ConfigurationBuilder().Build());
        var opcions = Options.Create(new AjuntamentSettings { CodiDiba = "00000" });
        return new EquipamentsEsportiusService(new HttpClient(diputacio), registre, opcions);
    }

    private static HttpResponseMessage Json(string cos) =>
        new(HttpStatusCode.OK) { Content = new StringContent(cos, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Si_la_diputacio_dona_500_es_diu_que_el_servei_no_esta_disponible()
    {
        var diputacio = new DiputacioFalsa { Resposta = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError) };

        await Assert.ThrowsAsync<DadesNoDisponiblesException>(() => Servei(diputacio).GetComplexosAsync());
    }

    [Fact]
    public async Task Si_cau_la_xarxa_tambe_es_diu_que_el_servei_no_esta_disponible()
    {
        var diputacio = new DiputacioFalsa { Resposta = _ => throw new HttpRequestException("xarxa caiguda") };

        await Assert.ThrowsAsync<DadesNoDisponiblesException>(() => Servei(diputacio).GetComplexosAsync());
    }

    [Fact]
    public async Task Si_hi_ha_timeout_tambe_es_diu_que_el_servei_no_esta_disponible()
    {
        var diputacio = new DiputacioFalsa { Resposta = _ => throw new TaskCanceledException("timeout") };

        await Assert.ThrowsAsync<DadesNoDisponiblesException>(() => Servei(diputacio).GetComplexosAsync());
    }

    [Fact]
    public async Task Si_la_diputacio_respon_be_i_no_hi_ha_equipaments_la_llista_es_buida_sense_error()
    {
        var diputacio = new DiputacioFalsa { Resposta = _ => Json("{\"elements\":[]}") };

        var complexos = await Servei(diputacio).GetComplexosAsync();

        Assert.Empty(complexos);
    }

    [Fact]
    public async Task Si_la_diputacio_respon_be_amb_equipaments_es_retornen_ordenats_pel_nom()
    {
        var diputacio = new DiputacioFalsa
        {
            Resposta = r => r.RequestUri!.AbsolutePath.Contains("puntesports_detall")
                ? Json("{\"elements\":[]}")
                : Json("{\"elements\":[{\"punt_id\":\"2\",\"adreca_nom\":\"Pista Poliesportiva\"},{\"punt_id\":\"1\",\"adreca_nom\":\"Camp de Futbol\"}]}")
        };

        var complexos = await Servei(diputacio).GetComplexosAsync();

        Assert.Equal(new[] { "Camp de Futbol", "Pista Poliesportiva" }, complexos.Select(c => c.Nom));
    }
}
