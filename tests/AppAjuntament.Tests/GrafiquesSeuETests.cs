using System.Text.Json;
using AppAjuntament.Models.Api;
using Xunit;

namespace AppAjuntament.Tests;

public class GrafiquesSeuETests
{
    private static Dictionary<string, object> Registre(params (string Camp, object Valor)[] camps) =>
        camps.ToDictionary(c => c.Camp, c => c.Valor);

    private static object Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public void Nomes_tenen_grafica_les_apis_definides()
    {
        Assert.True(GrafiquesSeuE.Te(34));
        Assert.True(GrafiquesSeuE.Te(36));
        Assert.False(GrafiquesSeuE.Te(27));
        Assert.Null(GrafiquesSeuE.Construeix(27, new[] { Registre(("ANY", 2024)) }));
    }

    [Fact]
    public void El_padro_s_ordena_de_mes_antic_a_mes_recent_amb_homes_dones_i_total()
    {
        var registres = new[]
        {
            Registre(("ANY", 2026), ("HOMES", 435), ("DONES", 432), ("TOTAL", 867)),
            Registre(("ANY", 2024), ("HOMES", 444), ("DONES", 429), ("TOTAL", 873)),
            Registre(("ANY", 2025), ("HOMES", 435), ("DONES", 432), ("TOTAL", 867)),
        };

        var g = GrafiquesSeuE.Construeix(36, registres)!;

        Assert.Equal(new[] { "2024", "2025", "2026" }, g.Etiquetes);
        Assert.Equal(new[] { "Homes", "Dones", "Total" }, g.Series.Select(s => s.Nom));
        Assert.Equal(new double?[] { 444, 435, 435 }, g.Series[0].Valors);
        Assert.Equal(new double?[] { 873, 867, 867 }, g.Series[2].Valors);
        Assert.False(g.ComencaAZero);   // la població no cal que comenci a zero
    }

    [Fact]
    public void El_pmp_es_etiqueta_per_mes_i_any_i_s_ordena_per_data()
    {
        var registres = new[]
        {
            Registre(("DATA_ACTUALITZACIO", "2026-06-01T00:00:00"), ("PERIODE_MIG_PAGAMENT", 26)),
            Registre(("DATA_ACTUALITZACIO", "2025-03-01T00:00:00"), ("PERIODE_MIG_PAGAMENT", 70)),
            Registre(("DATA_ACTUALITZACIO", "2025-12-01T00:00:00"), ("PERIODE_MIG_PAGAMENT", 5)),
        };

        var g = GrafiquesSeuE.Construeix(34, registres)!;

        Assert.Equal(new[] { "03/2025", "12/2025", "06/2026" }, g.Etiquetes);
        Assert.Equal(new double?[] { 70, 5, 26 }, g.Series.Single().Valors);
        Assert.Equal("dies", g.EtiquetaEixY);
        Assert.True(g.ComencaAZero);    // dies de pagament: l'eix comença a zero
    }

    [Fact]
    public void Els_valors_poden_arribar_com_a_json_text_o_decimals()
    {
        var registres = new[]
        {
            Registre(("ANY", Json("2024")), ("HOMES", Json("444")), ("DONES", Json("\"429.5\"")), ("TOTAL", "873,0x")),
            Registre(("ANY", "2025"), ("HOMES", 435m), ("DONES", 432L), ("TOTAL", 867.25)),
        };

        var g = GrafiquesSeuE.Construeix(36, registres)!;

        Assert.Equal(new double?[] { 444, 435 }, g.Series[0].Valors);
        Assert.Equal(new double?[] { 429.5, 432 }, g.Series[1].Valors);
        Assert.Equal(new double?[] { null, 867.25 }, g.Series[2].Valors);   // text no numèric = sense dada
    }

    [Fact]
    public void Els_registres_sense_cap_dada_o_sense_eix_x_s_ometen()
    {
        var registres = new[]
        {
            Registre(("ANY", 2024), ("HOMES", 444)),                  // només una sèrie: es manté
            Registre(("ANY", 2025)),                                  // cap valor: s'omet
            Registre(("HOMES", 435), ("DONES", 432)),                 // sense any: s'omet
            Registre(("ANY", "no és un any"), ("HOMES", 1)),          // any il·legible: s'omet
        };

        var g = GrafiquesSeuE.Construeix(36, registres)!;

        Assert.Equal(new[] { "2024" }, g.Etiquetes);
        Assert.Equal(new double?[] { 444 }, g.Series[0].Valors);
        Assert.Equal(new double?[] { null }, g.Series[1].Valors);
    }

    [Fact]
    public void Sense_cap_punt_amb_dades_no_hi_ha_grafica()
    {
        Assert.Null(GrafiquesSeuE.Construeix(36, Array.Empty<Dictionary<string, object>>()));
        Assert.Null(GrafiquesSeuE.Construeix(34, new[] { Registre(("DATA_ACTUALITZACIO", "2025-03-01T00:00:00")) }));
    }

    [Fact]
    public void El_modul_de_javascript_de_la_grafica_existeix_al_projecte()
    {
        // La pàgina el carrega amb import("./js/seue-grafica.js").
        var cami = Path.Combine(AppAjuntament.Tests.Infraestructura.ArrelDelRepositori.Trobar(),
            "src", "Web", "wwwroot", "js", "seue-grafica.js");

        Assert.True(File.Exists(cami), "Falta wwwroot/js/seue-grafica.js");
    }
}
