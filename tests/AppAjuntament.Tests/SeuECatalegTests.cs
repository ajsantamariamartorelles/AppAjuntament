using System.Net;
using System.Text;
using AppAjuntament.Models;
using AppAjuntament.Models.Api;
using AppAjuntament.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AppAjuntament.Tests;

public class SeuECatalegTests
{
    [Fact]
    public void Tots_els_conjunts_apunten_a_una_api_i_a_una_seccio_que_existeixen()
    {
        var ids = SeuApiCatalog.GetAllApis().Select(a => a.Id).ToHashSet();

        foreach (var conjunt in SeuECataleg.Conjunts)
        {
            Assert.Contains(conjunt.ApiId, ids);
            Assert.NotNull(SeuECataleg.Seccio(conjunt.Seccio));
        }
    }

    [Fact]
    public void Un_conjunt_no_surt_dues_vegades()
    {
        Assert.Equal(SeuECataleg.Conjunts.Count, SeuECataleg.Conjunts.Select(c => c.ApiId).Distinct().Count());
    }

    [Theory]
    [InlineData(9)] [InlineData(11)] [InlineData(14)] [InlineData(21)] [InlineData(24)] [InlineData(28)]
    [InlineData(29)] [InlineData(31)] [InlineData(32)] [InlineData(35)] [InlineData(39)]
    public void Els_conjunts_sense_dades_del_municipi_no_surten_a_cap_seccio(int apiId)
    {
        Assert.NotNull(SeuApiCatalog.GetAllApis().Single(a => a.Id == apiId).MotiuOcult);
        Assert.DoesNotContain(SeuECataleg.Seccions.SelectMany(s => SeuECataleg.ConjuntsDe(s.Slug)), c => c.ApiId == apiId);
    }

    [Fact]
    public void El_padro_de_la_seu_e_no_es_mostra_perque_el_de_la_diputacio_es_la_font_de_referencia()
    {
        Assert.NotNull(SeuApiCatalog.GetAllApis().Single(a => a.Id == 36).MotiuOcult);
        Assert.DoesNotContain(SeuECataleg.Seccions.SelectMany(s => SeuECataleg.ConjuntsDe(s.Slug)), c => c.ApiId == 36);
    }

    [Fact]
    public void Els_conjunts_amb_pagina_propia_nomes_hi_enllacen_i_la_resta_defineix_columnes()
    {
        foreach (var conjunt in SeuECataleg.Conjunts)
        {
            if (conjunt.RutaPropia != null)
            {
                Assert.StartsWith("/", conjunt.RutaPropia);
                Assert.Empty(conjunt.Columnes);
            }
            else
            {
                Assert.NotEmpty(conjunt.Columnes);
                Assert.False(string.IsNullOrWhiteSpace(conjunt.CampEns));
            }
        }
    }

    [Fact]
    public void Tots_els_conjunts_porten_titol_i_explicacio_i_cap_nom_tecnic_en_majuscules()
    {
        foreach (var conjunt in SeuECataleg.Conjunts)
        {
            Assert.False(string.IsNullOrWhiteSpace(conjunt.Titol));
            Assert.False(string.IsNullOrWhiteSpace(conjunt.Explicacio));
            // Les etiquetes són per a persones: un camp de l'API com «IMPORT_REC_PAG» no hi pot sortir.
            Assert.All(conjunt.Columnes, c => Assert.DoesNotContain('_', c.Etiqueta));
        }
    }

    [Fact]
    public void Nomes_es_mostren_les_seccions_que_tenen_alguna_cosa()
    {
        var seccions = SeuECataleg.SeccionsAmbConjunts();
        Assert.NotEmpty(seccions);
        Assert.All(seccions, s => Assert.NotEmpty(SeuECataleg.ConjuntsDe(s.Slug)));
    }

    // ---------- Format ----------

    private static Dictionary<string, object> Registre(string camp, object valor) => new() { [camp] = valor };

    [Fact]
    public void Les_dates_es_mostren_en_format_catala()
    {
        var cela = SeuEFormat.Cela(new ColumnaSeuE("D", "Data", TipusColumna.Data), Registre("D", "2025-10-24T00:00:00"));
        Assert.Equal("24/10/2025", cela.Text);
    }

    [Theory]
    [InlineData("323922,19", "323.922 €")]
    [InlineData("75986.15", "75.986 €")]
    [InlineData("0.0", "0 €")]
    public void Els_imports_es_mostren_en_euros(string brut, string esperat)
    {
        var cela = SeuEFormat.Cela(new ColumnaSeuE("I", "Import", TipusColumna.Euros), Registre("I", brut));
        Assert.Equal(esperat, cela.Text);
    }

    [Theory]
    [InlineData("True", "Sí")]
    [InlineData("1", "Sí")]
    [InlineData("False", "No")]
    [InlineData("0", "No")]
    public void Els_booleans_es_mostren_com_si_o_no(string brut, string esperat)
    {
        var cela = SeuEFormat.Cela(new ColumnaSeuE("V", "Vigent", TipusColumna.SiNo), Registre("V", brut));
        Assert.Equal(esperat, cela.Text);
    }

    [Theory]
    [InlineData("I", "Ingressos")]
    [InlineData("D", "Despeses")]
    public void Els_codis_de_partida_es_tradueixen(string brut, string esperat)
    {
        var cela = SeuEFormat.Cela(new ColumnaSeuE("T", "Tipus", TipusColumna.IngressosDespeses), Registre("T", brut));
        Assert.Equal(esperat, cela.Text);
    }

    [Fact]
    public void Els_enllacos_http_s_obren_i_els_altres_esquemes_es_descarten()
    {
        var columna = new ColumnaSeuE("E", "Enllaç", TipusColumna.Enllac);

        Assert.Equal("https://exemple.cat/a", SeuEFormat.Cela(columna, Registre("E", "https://exemple.cat/a")).Enllac);
        Assert.Null(SeuEFormat.Cela(columna, Registre("E", "javascript:alert(1)")).Enllac);
        Assert.Null(SeuEFormat.Cela(columna, Registre("E", "no és una adreça")).Enllac);
    }

    [Theory]
    [InlineData("Alumbrado público", "Enllumenat públic")]
    [InlineData("alcantarillado", "Clavegueram")]
    [InlineData("Servei que no coneixem", "Servei que no coneixem")]
    public void Els_noms_de_servei_es_tradueixen_al_catala_i_els_desconeguts_es_deixen_tal_com_venen(string brut, string esperat)
    {
        var cela = SeuEFormat.Cela(new ColumnaSeuE("S", "Servei", TipusColumna.ServeiMunicipal), Registre("S", brut));
        Assert.Equal(esperat, cela.Text);
    }

    [Fact]
    public void Un_valor_buit_o_que_falta_es_mostra_amb_un_guio()
    {
        var columna = new ColumnaSeuE("X", "Valor");
        Assert.Equal("–", SeuEFormat.Cela(columna, Registre("X", "  ")).Text);
        Assert.Equal("–", SeuEFormat.Cela(columna, new Dictionary<string, object>()).Text);
    }

    // ---------- Servei ----------

    [Fact]
    public void Un_conjunt_anual_nomes_conserva_l_any_mes_recent()
    {
        var registres = new List<Dictionary<string, object>>
        {
            new() { ["ANY"] = "2023", ["N"] = "a" },
            new() { ["ANY"] = "2024", ["N"] = "b" },
            new() { ["ANY"] = "2024", ["N"] = "c" },
        };

        var resultat = SeuEDadesService.NomesUltimAny(registres, "ANY");

        Assert.Equal(new object[] { "b", "c" }, resultat.Select(r => r["N"]));
        Assert.Equal(3, SeuEDadesService.NomesUltimAny(registres, null).Count);
    }

    private sealed class ControladorFals : HttpMessageHandler
    {
        public List<string> Urls { get; } = new();
        public bool RebutjaCodiEnText { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = Uri.UnescapeDataString(request.RequestUri!.ToString());
            Urls.Add(url);

            // L'API de la seu-e respon 409 quan el tipus del filtre no coincideix amb el del camp.
            if (RebutjaCodiEnText && url.Contains("\"825670005\""))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict) { Content = new StringContent("{}") });

            const string cos = """{"success":true,"result":{"total":2,"fields":[],"records":[{"ANY":"2023"},{"ANY":"2024"}]}}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(cos, Encoding.UTF8, "application/json") });
        }
    }

    private static SeuEDadesService Servei(ControladorFals controlador, string codiEns = "825670005") =>
        new(new CkanApiService(new HttpClient(controlador), NullLogger<CkanApiService>.Instance),
            new MemoryCache(new MemoryCacheOptions()),
            Options.Create(new AjuntamentSettings { CodiEns = codiEns }));

    private static readonly ConjuntSeuE Conjunt37 = SeuECataleg.Conjunt(37)!;

    [Fact]
    public async Task Consulta_amb_el_codi_d_ens_i_l_ordre_del_conjunt()
    {
        var controlador = new ControladorFals();

        var resultat = await Servei(controlador).ObtenirAsync(Conjunt37);

        Assert.NotNull(resultat);
        Assert.Equal(2, resultat!.Registres.Count);
        Assert.Contains("\"CODI_ENS\":\"825670005\"", controlador.Urls[0]);
        Assert.Contains("sort=ANY desc", controlador.Urls[0]);
    }

    [Fact]
    public async Task Si_l_api_rebutja_el_codi_en_text_prova_el_numeric()
    {
        var controlador = new ControladorFals { RebutjaCodiEnText = true };

        var resultat = await Servei(controlador).ObtenirAsync(Conjunt37);

        Assert.NotNull(resultat);
        Assert.Equal(2, controlador.Urls.Count);
        Assert.Contains("\"CODI_ENS\":825670005", controlador.Urls[1]);
    }

    [Fact]
    public async Task La_segona_consulta_surt_de_la_cache()
    {
        var controlador = new ControladorFals();
        var servei = Servei(controlador);

        await servei.ObtenirAsync(Conjunt37);
        await servei.ObtenirAsync(Conjunt37);

        Assert.Single(controlador.Urls);
    }

    [Fact]
    public async Task Sense_codi_d_ens_o_amb_pagina_propia_no_consulta_res()
    {
        var controlador = new ControladorFals();

        Assert.Null(await Servei(controlador, codiEns: "").ObtenirAsync(Conjunt37));
        Assert.Null(await Servei(controlador).ObtenirAsync(SeuECataleg.Conjunt(19)!));
        Assert.Empty(controlador.Urls);
    }
}
