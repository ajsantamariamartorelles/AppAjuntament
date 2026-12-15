using System.Net;
using System.Text;
using AppAjuntament.Services;
using AppAjuntament.Tests.Infraestructura;
using Xunit;

namespace AppAjuntament.Tests;

/// <summary>
/// El servei d'establiments ha de distingir «la Diputació no respon» (excepció, que la pàgina explica) de
/// «ha respost però no és vàlid» (null, un error propi).
/// </summary>
public class EstablimentsApiServiceTests : IDisposable
{
    private readonly BdProves _bd = new();

    public void Dispose() => _bd.Dispose();

    private sealed class DiputacioFalsa : HttpMessageHandler
    {
        public Func<HttpResponseMessage> Resposta { get; set; } = () => new HttpResponseMessage(HttpStatusCode.OK);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(Resposta());
    }

    private EstablimentsApiService Servei(DiputacioFalsa diputacio) =>
        new(new HttpClient(diputacio), RegistreFals.Crea(_bd));

    private static HttpResponseMessage Json(string cos) =>
        new(HttpStatusCode.OK) { Content = new StringContent(cos, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Si_la_diputacio_dona_500_es_diu_que_el_servei_no_esta_disponible()
    {
        // El client reintenta diverses vegades abans de rendir-se; per això aquest test no és instantani.
        var diputacio = new DiputacioFalsa { Resposta = () => new HttpResponseMessage(HttpStatusCode.InternalServerError) };

        await Assert.ThrowsAsync<DadesNoDisponiblesException>(() => Servei(diputacio).ObtindreEstablimentsAsync());
    }

    [Fact]
    public async Task Si_la_diputacio_respon_bé_sense_establiments_es_retorna_una_resposta_buida_sense_error()
    {
        var diputacio = new DiputacioFalsa { Resposta = () => Json("{\"elements\":[]}") };

        var resposta = await Servei(diputacio).ObtindreEstablimentsAsync();

        Assert.NotNull(resposta);
        Assert.Empty(resposta!.elements!);
    }

    [Fact]
    public async Task Si_la_resposta_no_te_la_forma_esperada_no_es_confon_amb_una_caiguda_del_servei()
    {
        var diputacio = new DiputacioFalsa { Resposta = () => Json("{\"altra_cosa\":1}") };

        var resposta = await Servei(diputacio).ObtindreEstablimentsAsync();

        Assert.Null(resposta);   // error propi, no «el servei no respon»
    }
}
