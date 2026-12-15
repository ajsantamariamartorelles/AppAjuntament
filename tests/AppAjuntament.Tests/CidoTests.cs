using System.Net;
using System.Text;
using System.Text.Json;
using AppAjuntament.Models.Api;
using AppAjuntament.Models.Cido.Dto;
using AppAjuntament.Services.Cido;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AppAjuntament.Tests;

public class CidoTests
{
    // ---------- Referència: només es consulta l'API amb valors que hem validat ----------

    [Theory]
    [InlineData("https://cido.diba.cat/oposicions/22101089", TipusCido.Oposicio, 22101089)]
    [InlineData("https://cido.diba.cat/subvencions/21735388", TipusCido.Subvencio, 21735388)]
    [InlineData("https://cido.diba.cat/normativa_local/15722277", TipusCido.NormativaLocal, 15722277)]
    [InlineData("http://CIDO.diba.cat/oposicions/7?x=1", TipusCido.Oposicio, 7)]
    public void Una_adreca_del_cido_es_converteix_en_tipus_i_identificador(string url, TipusCido tipus, long id)
    {
        Assert.Equal(new CidoReferencia(tipus, id), CidoReferencia.Desde(url));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no és una adreça")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://exemple.cat/oposicions/22101089")]
    [InlineData("https://cido.diba.cat.maliciós.cat/oposicions/22101089")]
    [InlineData("https://cido.diba.cat/oposicions/abc")]
    [InlineData("https://cido.diba.cat/oposicions/-5")]
    [InlineData("https://cido.diba.cat/oposicions/0")]
    [InlineData("https://cido.diba.cat/oposicions/1/../../x")]
    [InlineData("https://cido.diba.cat/altres/22101089")]
    [InlineData("https://cido.diba.cat/oposicions")]
    public void Una_adreca_que_no_es_del_cido_o_no_es_valida_no_es_consulta(string? url)
    {
        Assert.Null(CidoReferencia.Desde(url));
    }

    [Fact]
    public void L_entitat_de_l_api_correspon_al_tipus()
    {
        Assert.Equal("oposicions", new CidoReferencia(TipusCido.Oposicio, 1).Entitat);
        Assert.Equal("subvencions", new CidoReferencia(TipusCido.Subvencio, 1).Entitat);
        Assert.Equal("normatives-locals", new CidoReferencia(TipusCido.NormativaLocal, 1).Entitat);
    }

    // ---------- Fitxes (respostes reals, abreujades) ----------

    private const string Oposicio = """
        {"data":{"id":"22101089","type":"oposicions","attributes":{
          "institucioDesenvolupat":"Ajuntament de Santa Maria de Martorelles",
          "titol":"1 plaça de Tècnic de gestió d&apos;administració general","borsaTreball":true,
          "observacionsTermini":"El termini s'obrirà l'endemà de la publicació de la convocatòria al DOGC o al BOE, i serà de 20 dies hàbils",
          "dataFinalitzacio":null,"sistemaSeleccio":"Oposició o prova","tipusPersonal":"Funcionari",
          "grupTitulacio":"A2 - Grau universitari","titulacioRequerida":"Llicenciat o grau universitari en ciències jurídiques",
          "altresRequisits":"Nivell C1 de català","numPlaces":1,"placesReservadesDiscapacitat":null,"dataProva":null,
          "observacions":null,"accesTramit":null,"estat":"Pendent de termini","urlCido":"https://cido.diba.cat/oposicions/22101089"}}}
        """;

    private const string DocumentsOposicio = """
        {"data":[
          {"attributes":{"dataPublicacio":"2026-08-25","resum":"Aprovació de l&apos;oferta d&apos;ocupació pública","fase":"Oferta pública",
                         "urlPdf":"http://bop.diba.cat/anunci/1","urlHtml":"http://bop.diba.cat/anunci/1h"}},
          {"attributes":{"dataPublicacio":"2026-11-04","resum":"Aprovació de les bases i convocatòria","fase":"Bases específiques. Convocatòria. Temari",
                         "urlPdf":"http://bop.diba.cat/anunci/2"}}
        ]}
        """;

    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement.Clone();

    [Fact]
    public void Una_oferta_es_converteix_en_una_fitxa_amb_els_requisits_i_el_termini()
    {
        var fitxa = CidoFitxes.Construeix(TipusCido.Oposicio, Json(Oposicio), Json(DocumentsOposicio));

        Assert.NotNull(fitxa);
        Assert.Equal("1 plaça de Tècnic de gestió d'administració general", fitxa.Titol); // &apos; descodificat
        string Valor(string etiqueta) => fitxa.Detalls.Single(d => d.Etiqueta == etiqueta).Valor;
        Assert.Equal("Pendent de termini", Valor("Estat"));
        Assert.StartsWith("El termini s'obrirà l'endemà", Valor("Termini"));
        Assert.Equal("1 plaça", Valor("Places"));
        Assert.Equal("Borsa de treball", Valor("Tipus de procés"));
        Assert.Equal("Funcionari", Valor("Tipus de personal"));
        Assert.Equal("Oposició o prova", Valor("Sistema de selecció"));
        Assert.Equal("Llicenciat o grau universitari en ciències jurídiques (A2 - Grau universitari)", Valor("Titulació requerida"));
        Assert.Equal("Nivell C1 de català", Valor("Altres requisits"));
        Assert.DoesNotContain(fitxa.Detalls, d => d.Etiqueta is "Data de la prova" or "Observacions"); // buits: no surten
        Assert.Null(fitxa.EnllacTramit);
        Assert.Equal("https://cido.diba.cat/oposicions/22101089", fitxa.EnllacFitxa);
    }

    [Fact]
    public void Els_anuncis_surten_del_mes_nou_al_mes_antic_amb_el_text_net_i_l_enllac_html_si_n_hi_ha()
    {
        var fitxa = CidoFitxes.Construeix(TipusCido.Oposicio, Json(Oposicio), Json(DocumentsOposicio))!;

        Assert.Equal(2, fitxa.Documents.Count);
        Assert.Equal("04/11/2026", fitxa.Documents[0].Data);
        Assert.Equal("Bases específiques. Convocatòria. Temari", fitxa.Documents[0].Fase);
        Assert.Equal("http://bop.diba.cat/anunci/2", fitxa.Documents[0].Enllac);
        Assert.Equal("Aprovació de l'oferta d'ocupació pública", fitxa.Documents[1].Titol);
        Assert.Equal("http://bop.diba.cat/anunci/1h", fitxa.Documents[1].Enllac); // urlHtml abans que urlPdf
    }

    [Fact]
    public void Un_ajut_diu_qui_el_pot_demanar_la_materia_i_on_fer_el_tramit()
    {
        const string ajut = """
            {"data":{"attributes":{"titol":"Ajuts de menjador escolar, curs 2026-2027","estat":"Termini tancat","tipusSubvencio":"Ajut",
              "dataFinalitzacio":"2026-06-30","observacionsTermini":null,"accesTramit":"https://santamariademartorelles.eadministracio.cat/",
              "urlCido":"https://cido.diba.cat/subvencions/21735388"}}}
            """;
        const string beneficiaris = """{"data":[{"attributes":{"beneficiari":"Estudiants"}},{"attributes":{"beneficiari":"Infants i famílies"}},{"attributes":{"beneficiari":"Estudiants"}}]}""";
        const string materies = """{"data":[{"attributes":{"materia":"Menjadors escolars"}}]}""";
        const string documents = """
            {"data":[{"attributes":{"dataPublicacio":"2026-06-08","resum":"Convocatòria oberta per sol·licitar els ajuts","fase":"Convocatòria",
                       "esVigent":"True","anunciant":"\"html\">Santa Maria -- Notícies</title><link rel=\"alternate\"","urlPdf":"javascript:alert(1)"}}]}
            """;

        var fitxa = CidoFitxes.Construeix(TipusCido.Subvencio, Json(ajut), Json(documents), Json(beneficiaris), Json(materies))!;

        string Valor(string etiqueta) => fitxa.Detalls.Single(d => d.Etiqueta == etiqueta).Valor;
        Assert.Equal("Termini tancat", Valor("Estat"));
        Assert.Equal("30/06/2026", Valor("Data límit"));
        Assert.Equal("Estudiants, Infants i famílies", Valor("Qui ho pot demanar")); // sense repetits
        Assert.Equal("Menjadors escolars", Valor("Matèria"));
        Assert.Null(fitxa.EnllacTramit); // convocatòria tancada: no s'ofereix el tràmit
        // Un enllaç que no és http(s) no es converteix en enllaç i el camp «anunciant» (amb HTML trencat) no surt enlloc.
        Assert.Null(fitxa.Documents.Single().Enllac);
        Assert.DoesNotContain("html", fitxa.Documents.Single().Titol);
        Assert.True(fitxa.Documents.Single().Vigent);
    }

    [Fact]
    public void Un_ajut_amb_el_termini_obert_ofereix_el_tramit_i_un_de_tancat_no()
    {
        static string Ajut(string estat) =>
            "{\"data\":{\"attributes\":{\"titol\":\"Ajuts\",\"estat\":\"" + estat + "\",\"accesTramit\":\"https://exemple.cat/tramit\"}}}";

        Assert.Equal("https://exemple.cat/tramit", CidoFitxes.Construeix(TipusCido.Subvencio, Json(Ajut("Termini obert")), null)!.EnllacTramit);
        Assert.Null(CidoFitxes.Construeix(TipusCido.Subvencio, Json(Ajut("Termini tancat")), null)!.EnllacTramit);
    }

    [Fact]
    public void Una_norma_diu_si_es_vigent_i_llista_els_textos_que_inclou()
    {
        const string norma = """{"data":{"attributes":{"titol":"Cartipàs municipal per al mandat 2023-2027","esVigent":true,"observacions":null}}}""";
        const string documents = """
            {"data":[
              {"attributes":{"dataPublicacio":"2023-07-06","resum":"Delegació d&apos;atribucions de l&apos;Alcaldia","fase":"Exposició al públic","observacionsFase":"Delegació en les regidories","esVigent":"True","urlHtml":"http://bop.diba.cat/anunci/3483805"}},
              {"attributes":{"dataPublicacio":"2023-07-20","resum":"Règim de retribucions","fase":"Exposició al públic","esVigent":"True"}}
            ]}
            """;

        var fitxa = CidoFitxes.Construeix(TipusCido.NormativaLocal, Json(norma), Json(documents))!;

        Assert.Equal("Sí", fitxa.Detalls.Single(d => d.Etiqueta == "Vigent").Valor);
        Assert.Equal(new[] { "Règim de retribucions", "Delegació d'atribucions de l'Alcaldia" }, fitxa.Documents.Select(d => d.Titol));
        Assert.Equal("Exposició al públic: Delegació en les regidories", fitxa.Documents[1].Fase);
        Assert.All(fitxa.Documents, d => Assert.True(d.Vigent));
    }

    [Fact]
    public void Les_etiquetes_html_i_els_espais_estranys_es_netegen()
    {
        const string oposicio = """{"data":{"attributes":{"titol":"  Plaça   de <b>peó</b>  ","observacions":"<p>Presentar&nbsp;instància</p>"}}}""";

        var fitxa = CidoFitxes.Construeix(TipusCido.Oposicio, Json(oposicio), null)!;

        Assert.Equal("Plaça de peó", fitxa.Titol);
        Assert.Equal("Presentar instància", fitxa.Detalls.Single(d => d.Etiqueta == "Observacions").Valor.Replace(' ', ' '));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"data":null}""")]
    [InlineData("""{"data":{"attributes":{}}}""")]
    [InlineData("""{"data":{"attributes":{"titol":"  "}}}""")]
    public void Sense_titol_o_amb_una_resposta_inesperada_no_hi_ha_fitxa(string json)
    {
        Assert.Null(CidoFitxes.Construeix(TipusCido.Oposicio, Json(json), null));
    }

    // ---------- Servei ----------

    private sealed class ServidorFals : HttpMessageHandler
    {
        public List<string> Peticions { get; } = new();
        public Func<string, HttpStatusCode> Estat { get; set; } = _ => HttpStatusCode.OK;
        public Func<string, string> Cos { get; set; } = _ => "{}";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.AbsoluteUri;
            lock (Peticions) Peticions.Add(url);
            var estat = Estat(url);
            var resposta = new HttpResponseMessage(estat) { Content = new StringContent(Cos(url), Encoding.UTF8, "application/vnd.api+json") };
            return Task.FromResult(resposta);
        }
    }

    private static (CidoService Servei, ServidorFals Servidor) Servei()
    {
        var servidor = new ServidorFals
        {
            Cos = url => url.EndsWith("/documents") ? DocumentsOposicio : url.EndsWith("/beneficiaris") || url.EndsWith("/materies") ? """{"data":[]}""" : Oposicio
        };
        return (new CidoService(new HttpClient(servidor), new MemoryCache(new MemoryCacheOptions()), NullLogger<CidoService>.Instance), servidor);
    }

    [Fact]
    public async Task El_servei_consulta_nomes_la_fitxa_i_els_anuncis_d_una_oferta_i_guarda_la_resposta()
    {
        var (servei, servidor) = Servei();
        var referencia = new CidoReferencia(TipusCido.Oposicio, 22101089);

        var primera = await servei.ObtenirAsync(referencia);
        var segona = await servei.ObtenirAsync(referencia);

        Assert.NotNull(primera);
        Assert.Same(primera, segona); // la segona vegada surt de la còpia
        Assert.Equal(
            new[]
            {
                "https://api.diba.cat/dadesobertes/cido/v1/oposicions/22101089",
                "https://api.diba.cat/dadesobertes/cido/v1/oposicions/22101089/documents"
            },
            servidor.Peticions.OrderBy(p => p.Length));
    }

    [Fact]
    public async Task Per_a_un_ajut_es_consulten_tambe_els_beneficiaris_i_la_materia()
    {
        var (servei, servidor) = Servei();

        await servei.ObtenirAsync(new CidoReferencia(TipusCido.Subvencio, 21735388));

        Assert.Equal(4, servidor.Peticions.Count);
        Assert.Contains(servidor.Peticions, p => p.EndsWith("/subvencions/21735388/beneficiaris"));
        Assert.Contains(servidor.Peticions, p => p.EndsWith("/subvencions/21735388/materies"));
    }

    [Fact]
    public async Task Si_el_cido_falla_no_hi_ha_fitxa_i_no_es_desa_l_error()
    {
        var (servei, servidor) = Servei();
        servidor.Estat = _ => HttpStatusCode.InternalServerError;
        var referencia = new CidoReferencia(TipusCido.Oposicio, 1);

        Assert.Null(await servei.ObtenirAsync(referencia));

        servidor.Estat = _ => HttpStatusCode.OK;   // el servei es recupera
        Assert.NotNull(await servei.ObtenirAsync(referencia));
    }

    [Fact]
    public async Task Si_nomes_fallen_els_anuncis_la_fitxa_surt_igualment_sense_anuncis()
    {
        var (servei, servidor) = Servei();
        servidor.Estat = url => url.EndsWith("/documents") ? HttpStatusCode.InternalServerError : HttpStatusCode.OK;

        var fitxa = await servei.ObtenirAsync(new CidoReferencia(TipusCido.Oposicio, 22101089));

        Assert.NotNull(fitxa);
        Assert.Empty(fitxa.Documents);
        Assert.NotEmpty(fitxa.Detalls);
    }

    [Fact]
    public async Task Una_resposta_que_no_es_json_no_tomba_el_servei()
    {
        var (servei, servidor) = Servei();
        servidor.Cos = _ => "<html>Error</html>";

        Assert.Null(await servei.ObtenirAsync(new CidoReferencia(TipusCido.Oposicio, 1)));
    }

    // ---------- Enllaç amb la llista de la seu electrònica ----------

    [Fact]
    public void Els_elements_amb_enllac_al_cido_porten_la_referencia_per_consultar_els_detalls()
    {
        var conjunt = SeuECataleg.Conjunt(5)!;
        var files = new List<Dictionary<string, object>>
        {
            new() { ["RESUM"] = "Borsa de peó", ["DATA_PUB"] = "2026-06-30T00:00:00", ["TERMINI_PRESENTACIO"] = "2026-07-10T00:00:00", ["ENLLAÇ"] = "https://cido.diba.cat/oposicions/21837813" },
            new() { ["RESUM"] = "Altra oferta", ["DATA_PUB"] = "2026-05-30T00:00:00", ["ENLLAÇ"] = "https://exemple.cat/oferta" },
        };

        var llista = SeuEResums.Construeix(conjunt, files, files.Count, new DateOnly(2026, 11, 5))!.Llista!;

        Assert.Equal(new CidoReferencia(TipusCido.Oposicio, 21837813), llista[0].Cido);
        Assert.Null(llista[1].Cido); // un enllaç que no és del CIDO no es consulta
    }

    [Fact]
    public void Les_normes_i_els_ajuts_tambe_porten_la_referencia()
    {
        var norma = SeuEResums.Construeix(SeuECataleg.Conjunt(4)!, new List<Dictionary<string, object>>
        {
            new() { ["RESUM"] = "Cartipàs", ["DATA_PUB"] = "2023-10-27T00:00:00", ["VIGENT"] = "True", ["ENLLAÇ"] = "https://cido.diba.cat/normativa_local/15722277" }
        }, 1, new DateOnly(2026, 11, 5))!;
        Assert.Equal(new CidoReferencia(TipusCido.NormativaLocal, 15722277), norma.Llista![0].Cido);

        var ajut = SeuEResums.Construeix(SeuECataleg.Conjunt(10)!, new List<Dictionary<string, object>>
        {
            new() { ["RESUM"] = "Ajuts de menjador", ["DATA_PUB"] = "2026-06-08T00:00:00", ["ESTAT"] = "Termini tancat", ["ENLLAÇ"] = "https://cido.diba.cat/subvencions/21735388" }
        }, 1, new DateOnly(2026, 11, 5))!;
        Assert.Equal(new CidoReferencia(TipusCido.Subvencio, 21735388), ajut.Llista![0].Cido);
    }
}
