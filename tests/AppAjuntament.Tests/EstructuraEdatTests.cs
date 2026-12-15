using AppAjuntament.Models.Idescat;
using Xunit;

namespace AppAjuntament.Tests;

public class EstructuraEdatTests
{
    private static IdescatEmexIndicatorRow Fila(string taula, string indicador, decimal? municipi, decimal? comarca, decimal? catalunya, string ref_ = "2025") =>
        new() { TaulaId = taula, IndicadorId = indicador, ValorMunicipi = municipi, ValorComarca = comarca, ValorCatalunya = catalunya, ReferenciaTemporal = ref_ };

    /// <summary>Dades reals d'Idescat (població 2025) del municipi i de Catalunya; la comarca sense dada, com a la realitat.</summary>
    private static IdescatEmexData SantaMaria() => new()
    {
        Indicadors =
        {
            Fila("t25", "f167", 116, null, 1079859),
            Fila("t25", "f27", 585, null, 5442280),
            Fila("t25", "f28", 144, null, 1356476),
            Fila("t25", "f29", 22, null, 245511),
        }
    };

    [Fact]
    public void Calcula_el_pes_de_cada_grup_d_edat_i_la_diferencia_amb_catalunya()
    {
        var r = EstructuraEdat.Calcula(SantaMaria())!;

        Assert.Equal(new[] { "0-14 anys", "15-64 anys", "65-84 anys", "85 anys i més" }, r.Files.Select(f => f.Grup));
        Assert.Equal(new[] { 13.4, 67.5, 16.6, 2.5 }, r.Files.Select(f => Math.Round(f.PercentMunicipi!.Value, 1)));
        Assert.Equal(new[] { 13.3, 67.0, 16.7, 3.0 }, r.Files.Select(f => Math.Round(f.PercentCatalunya!.Value, 1)));
        Assert.Equal(new[] { 0.1, 0.5, -0.1, -0.5 }, r.Files.Select(f => Math.Round(f.DiferenciaPunts!.Value, 1)));
        Assert.Equal("2025", r.Referencia);
    }

    [Fact]
    public void Els_percentatges_de_cada_territori_sumen_100()
    {
        var r = EstructuraEdat.Calcula(SantaMaria())!;

        Assert.Equal(100.0, r.Files.Sum(f => f.PercentMunicipi!.Value), 6);
        Assert.Equal(100.0, r.Files.Sum(f => f.PercentCatalunya!.Value), 6);
    }

    [Fact]
    public void Sense_dada_de_comarca_no_s_hi_inventa_res()
    {
        var r = EstructuraEdat.Calcula(SantaMaria())!;

        Assert.False(r.TeComarca);
        Assert.All(r.Files, f => Assert.Null(f.PercentComarca));
    }

    [Fact]
    public void Amb_dada_de_comarca_tambe_es_calcula()
    {
        var dades = new IdescatEmexData
        {
            Indicadors =
            {
                Fila("t25", "f167", 10, 100, 1000), Fila("t25", "f27", 60, 600, 6000),
                Fila("t25", "f28", 25, 250, 2500), Fila("t25", "f29", 5, 50, 500),
            }
        };

        var r = EstructuraEdat.Calcula(dades)!;

        Assert.True(r.TeComarca);
        Assert.Equal(new[] { 10.0, 60.0, 25.0, 5.0 }, r.Files.Select(f => Math.Round(f.PercentComarca!.Value, 6)));
    }

    [Fact]
    public void Si_falta_un_grup_d_un_territori_no_se_n_mostra_cap_percentatge_d_aquell_territori()
    {
        var dades = new IdescatEmexData
        {
            Indicadors =
            {
                Fila("t25", "f167", 116, null, 1079859), Fila("t25", "f27", 585, null, 5442280),
                Fila("t25", "f28", null, null, 1356476), Fila("t25", "f29", 22, null, 245511),   // municipi sense el grup 65-84
            }
        };

        var r = EstructuraEdat.Calcula(dades)!;

        Assert.All(r.Files, f => Assert.Null(f.PercentMunicipi));    // millor «sense dada» que un percentatge incomplet
        Assert.All(r.Files, f => Assert.NotNull(f.PercentCatalunya));
        Assert.All(r.Files, f => Assert.Null(f.DiferenciaPunts));
    }

    [Fact]
    public void Nomes_es_fan_servir_els_indicadors_de_la_taula_d_edat()
    {
        var dades = SantaMaria();
        // Un indicador amb el mateix identificador però d'una altra taula no ha d'interferir.
        dades.Indicadors.Insert(0, Fila("t999", "f167", 1, null, 1));

        var r = EstructuraEdat.Calcula(dades)!;

        Assert.Equal(13.4, Math.Round(r.Files[0].PercentMunicipi!.Value, 1));
    }

    [Fact]
    public void Sense_dades_no_hi_ha_estructura()
    {
        Assert.Null(EstructuraEdat.Calcula(null));
        Assert.Null(EstructuraEdat.Calcula(new IdescatEmexData()));
        Assert.Null(EstructuraEdat.Calcula(new IdescatEmexData { Indicadors = { Fila("t25", "f167", null, null, null) } }));
    }
}
