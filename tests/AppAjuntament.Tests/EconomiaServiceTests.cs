using System.Net;
using System.Text;
using AppAjuntament.Models;
using AppAjuntament.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AppAjuntament.Tests;

public class EconomiaServiceTests
{
    private static Dictionary<string, object> Registre(int any, int codi, string nom, string import,
        string partida = "D", string classif = "F", int nivell = 1) => new()
    {
        ["ANY_EXERCICI"] = any,
        ["TIPUS_PARTIDA"] = partida,
        ["TIPUS_CLASSIF"] = classif,
        ["CODI_PANTALLA"] = codi,
        ["NIVELL"] = nivell,
        ["DESCRIPCIO"] = nom,
        ["IMPORT_DRET_OBLIG"] = import
    };

    [Theory]
    [InlineData("62852,00", 62852.00)]
    [InlineData("999,60", 999.60)]
    [InlineData("1.234,56", 1234.56)]
    [InlineData("150.5", 150.5)]
    [InlineData("0,00", 0)]
    public void Els_imports_amb_coma_decimal_es_llegeixen_be(string text, double esperat)
    {
        Assert.True(EconomiaService.TryParseImport(text, out var import));
        Assert.Equal((decimal)esperat, import);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("None")]
    public void Els_imports_buits_o_invalids_es_descarten(string? text)
    {
        Assert.False(EconomiaService.TryParseImport(text, out _));
    }

    [Fact]
    public void Construeix_una_fila_per_any_amb_els_anys_mes_recents_primer()
    {
        var evolucio = EconomiaService.Construir(new[]
        {
            Registre(2023, 1, "Serveis bàsics", "100,00"),
            Registre(2024, 1, "Serveis bàsics", "120,00"),
            Registre(2024, 9, "General", "50,00"),
        });

        Assert.Equal(new[] { 2024, 2023 }, evolucio.Anys.Select(a => a.Any));
        Assert.Equal(170m, evolucio.Anys[0].Total);
        Assert.Equal(100m, evolucio.Anys[1].Total);
        Assert.Equal(120m, evolucio.Anys[0].ImportPerArea[1]);
    }

    [Fact]
    public void Nomes_es_consideren_les_arees_de_despesa_per_programes_de_nivell_1()
    {
        var evolucio = EconomiaService.Construir(new[]
        {
            Registre(2024, 1, "Serveis bàsics", "100,00"),
            Registre(2024, 1, "Impostos", "999,00", partida: "I", classif: "E"),
            Registre(2024, 1, "Per econòmica", "999,00", classif: "E"),
            Registre(2024, 15, "Subnivell", "999,00", nivell: 2),
        });

        var any = Assert.Single(evolucio.Anys);
        Assert.Equal(100m, any.Total);
        Assert.Single(evolucio.Arees);
    }

    [Fact]
    public void Les_arees_s_ordenen_per_codi_i_porten_el_nom_de_l_api_sense_agrupar()
    {
        var evolucio = EconomiaService.Construir(new[]
        {
            Registre(2024, 9, "General", "1,00"),
            Registre(2024, 4, "Econòmic", "1,00"),
            Registre(2024, 0, "Deute", "1,00"),
        });

        Assert.Equal(new[] { 0, 4, 9 }, evolucio.Arees.Select(a => a.Codi));
        Assert.Equal(new[] { "Deute", "Econòmic", "General" }, evolucio.Arees.Select(a => a.Nom));
    }

    [Fact]
    public void El_nom_de_l_area_es_el_de_l_any_mes_recent()
    {
        var evolucio = EconomiaService.Construir(new[]
        {
            Registre(2020, 1, "Nom antic", "1,00"),
            Registre(2024, 1, "Nom nou", "1,00"),
        });

        Assert.Equal("Nom nou", Assert.Single(evolucio.Arees).Nom);
    }

    [Fact]
    public void Un_any_sense_una_area_no_la_inventa()
    {
        var evolucio = EconomiaService.Construir(new[]
        {
            Registre(2023, 1, "A", "10,00"),
            Registre(2023, 2, "B", "20,00"),
            Registre(2024, 1, "A", "10,00"),
        });

        Assert.False(evolucio.Anys[0].ImportPerArea.ContainsKey(2));
    }

    [Fact]
    public void Les_series_per_grafica_van_de_l_any_mes_antic_al_mes_recent_i_deixen_buits_sense_dada()
    {
        var evolucio = EconomiaService.Construir(new[]
        {
            Registre(2024, 1, "A", "30,00"),
            Registre(2022, 1, "A", "10,00"),
            Registre(2022, 2, "B", "5,00"),
            Registre(2023, 1, "A", "20,00"),
        });

        Assert.Equal(new[] { 2022, 2023, 2024 }, evolucio.AnysAscendents());
        Assert.Equal(new decimal?[] { 10m, 20m, 30m }, evolucio.SerieArea(1));
        Assert.Equal(new decimal?[] { 5m, null, null }, evolucio.SerieArea(2));
        Assert.Equal(new decimal?[] { 15m, 20m, 30m }, evolucio.SerieTotal());
    }

    [Fact]
    public void L_import_d_una_area_i_any_que_no_existeixen_es_null()
    {
        var evolucio = EconomiaService.Construir(new[] { Registre(2024, 1, "A", "30,00") });

        Assert.Equal(30m, evolucio.Import(2024, 1));
        Assert.Null(evolucio.Import(2024, 9));
        Assert.Null(evolucio.Import(1999, 1));
        Assert.Null(evolucio.Total(1999));
    }

    [Fact]
    public void La_mitjana_es_fa_nomes_sobre_els_anys_amb_dada()
    {
        var evolucio = EconomiaService.Construir(new[]
        {
            Registre(2022, 1, "A", "10,00"),
            Registre(2022, 2, "B", "5,00"),
            Registre(2023, 1, "A", "20,00"),
            Registre(2024, 1, "A", "30,00"),
        });

        Assert.Equal(20m, evolucio.Mitjana(1));
        Assert.Equal(5m, evolucio.Mitjana(2));
        Assert.Null(evolucio.Mitjana(9));
        Assert.Equal((15m + 20m + 30m) / 3m, evolucio.MitjanaTotal());
    }

    private sealed class ControladorFals : HttpMessageHandler
    {
        public int Crides { get; private set; }
        public string Cos { get; set; } = "";
        public HttpStatusCode Estat { get; set; } = HttpStatusCode.OK;
        public string? UltimaUrl { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Crides++;
            UltimaUrl = request.RequestUri?.ToString();
            return Task.FromResult(new HttpResponseMessage(Estat) { Content = new StringContent(Cos, Encoding.UTF8, "application/json") });
        }
    }

    private const string CosOk = """
        {"success":true,"result":{"total":2,"fields":[],"records":[
          {"ANY_EXERCICI":2024,"TIPUS_PARTIDA":"D","TIPUS_CLASSIF":"F","CODI_PANTALLA":1,"NIVELL":1,"DESCRIPCIO":"Serveis","IMPORT_DRET_OBLIG":"100,50"},
          {"ANY_EXERCICI":2023,"TIPUS_PARTIDA":"D","TIPUS_CLASSIF":"F","CODI_PANTALLA":1,"NIVELL":1,"DESCRIPCIO":"Serveis","IMPORT_DRET_OBLIG":"90,00"}
        ]}}
        """;

    private static EconomiaService Servei(ControladorFals controlador, string codiEns = "P000070005") =>
        new(new CkanApiService(new HttpClient(controlador), NullLogger<CkanApiService>.Instance),
            new MemoryCache(new MemoryCacheOptions()),
            Options.Create(new AjuntamentSettings { CodiEns = codiEns }));

    [Fact]
    public async Task Consulta_l_api_amb_el_codi_numeric_de_l_ens_i_llegeix_la_resposta()
    {
        var controlador = new ControladorFals { Cos = CosOk };

        var evolucio = await Servei(controlador).ObtenirEvolucioDespesaAsync();

        Assert.NotNull(evolucio);
        Assert.Equal(2, evolucio!.Anys.Count);
        Assert.Equal(100.50m, evolucio.Anys[0].Total);
        Assert.Contains("\"CODI_ENS\":70005", Uri.UnescapeDataString(controlador.UltimaUrl!));
    }

    [Fact]
    public async Task La_segona_consulta_surt_de_la_cache()
    {
        var controlador = new ControladorFals { Cos = CosOk };
        var servei = Servei(controlador);

        await servei.ObtenirEvolucioDespesaAsync();
        await servei.ObtenirEvolucioDespesaAsync();

        Assert.Equal(1, controlador.Crides);
    }

    [Fact]
    public async Task Si_l_api_falla_retorna_null_i_no_ho_guarda_a_la_cache()
    {
        var controlador = new ControladorFals { Estat = HttpStatusCode.InternalServerError };
        var servei = Servei(controlador);

        Assert.Null(await servei.ObtenirEvolucioDespesaAsync());

        controlador.Estat = HttpStatusCode.OK;
        controlador.Cos = CosOk;
        Assert.NotNull(await servei.ObtenirEvolucioDespesaAsync());
    }

    [Fact]
    public async Task Sense_codi_d_ens_configurat_no_consulta_res()
    {
        var controlador = new ControladorFals { Cos = CosOk };

        Assert.Null(await Servei(controlador, codiEns: "").ObtenirEvolucioDespesaAsync());
        Assert.Equal(0, controlador.Crides);
    }
}
