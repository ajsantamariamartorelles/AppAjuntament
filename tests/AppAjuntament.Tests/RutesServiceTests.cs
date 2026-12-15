using System.Text;
using AppAjuntament.Models;
using AppAjuntament.Services;
using AppAjuntament.Tests.Infraestructura;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AppAjuntament.Tests;

public class RutesServiceTests : IDisposable
{
    private readonly BdProves _bd = new();

    public void Dispose() => _bd.Dispose();

    private RutesService Servei() =>
        new(_bd.NovaFactoria(), new EntornFals(), NullLogger<RutesService>.Instance);

    private static MemoryStream Gpx(string trkpts) => new(Encoding.UTF8.GetBytes(
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
        "<gpx xmlns=\"http://www.topografix.com/GPX/1/1\" version=\"1.1\"><trk><trkseg>" + trkpts + "</trkseg></trk></gpx>"));

    [Fact]
    public void Llegeix_els_punts_i_calcula_la_distancia_en_km()
    {
        // Un grau de latitud són uns 111,2 km.
        using var gpx = Gpx(
            "<trkpt lat=\"41.0\" lon=\"2.0\"><ele>100</ele></trkpt>" +
            "<trkpt lat=\"42.0\" lon=\"2.0\"><ele>100</ele></trkpt>");

        var tracat = RutesService.LlegirGpx(gpx)!;

        Assert.Equal(2, tracat.Punts.Count);
        Assert.Equal(new[] { 41.0, 2.0 }, tracat.Punts[0]);
        Assert.InRange(tracat.DistanciaKm, 111.0, 111.4);
    }

    [Fact]
    public void El_desnivell_de_pujada_nomes_suma_els_trams_que_pugen()
    {
        using var gpx = Gpx(
            "<trkpt lat=\"41.000\" lon=\"2.0\"><ele>100</ele></trkpt>" +
            "<trkpt lat=\"41.001\" lon=\"2.0\"><ele>150</ele></trkpt>" +   // +50
            "<trkpt lat=\"41.002\" lon=\"2.0\"><ele>120</ele></trkpt>" +   // baixada, no compta
            "<trkpt lat=\"41.003\" lon=\"2.0\"><ele>140</ele></trkpt>");   // +20

        var tracat = RutesService.LlegirGpx(gpx)!;

        Assert.Equal(70, tracat.DesnivellPositiuMetres, precision: 3);
    }

    [Fact]
    public void Un_gpx_sense_altituds_te_desnivell_zero()
    {
        using var gpx = Gpx("<trkpt lat=\"41.0\" lon=\"2.0\"/><trkpt lat=\"41.001\" lon=\"2.0\"/>");

        var tracat = RutesService.LlegirGpx(gpx)!;

        Assert.Equal(0, tracat.DesnivellPositiuMetres);
        Assert.Equal(2, tracat.Punts.Count);
    }

    [Fact]
    public void Un_gpx_sense_tracat_retorna_null()
    {
        using var gpx = Gpx(string.Empty);

        Assert.Null(RutesService.LlegirGpx(gpx));
    }

    [Fact]
    public void Els_gpx_inclosos_al_projecte_es_llegeixen_i_son_del_municipi()
    {
        var carpeta = Path.Combine(ArrelDelRepositori.Trobar(), "src", "Web", "wwwroot", "rutes");
        var fitxers = Directory.GetFiles(carpeta, "*.gpx");
        Assert.Equal(3, fitxers.Length);

        foreach (var fitxer in fitxers)
        {
            using var stream = File.OpenRead(fitxer);
            var tracat = RutesService.LlegirGpx(stream);

            Assert.NotNull(tracat);
            Assert.True(tracat!.Punts.Count > 100, fitxer);
            Assert.All(tracat.Punts, p =>
            {
                Assert.InRange(p[0], 41.3, 41.7);
                Assert.InRange(p[1], 2.0, 2.5);
            });
            Assert.InRange(tracat.DistanciaKm, 3, 10);
        }
    }

    [Fact]
    public async Task Nomes_serveix_les_rutes_actives_i_per_ordre()
    {
        var bd = _bd.NouContext();
        bd.PatrimoniRutes.Add(new PatrimoniRuta { Nom = "Segona", Slug = "segona", Ordre = 2 });
        bd.PatrimoniRutes.Add(new PatrimoniRuta { Nom = "Primera", Slug = "primera", Ordre = 1 });
        bd.PatrimoniRutes.Add(new PatrimoniRuta { Nom = "Retirada", Slug = "retirada", Ordre = 0, Actiu = false });
        bd.SaveChanges();

        var rutes = await Servei().ObtenirActivesAsync();

        Assert.Equal(new[] { "primera", "segona" }, rutes.Select(r => r.Slug));
    }

    [Fact]
    public async Task Una_ruta_sense_fitxer_o_amb_fitxer_inexistent_no_te_tracat()
    {
        var servei = Servei();

        Assert.Null(await servei.ObtenirTracatAsync(new PatrimoniRuta { Slug = "a", FitxerGpx = null }));
        Assert.Null(await servei.ObtenirTracatAsync(new PatrimoniRuta { Slug = "b", FitxerGpx = "no-hi-es.gpx" }));
    }

    [Fact]
    public async Task El_nom_del_fitxer_no_pot_sortir_de_la_carpeta_de_rutes()
    {
        var ruta = new PatrimoniRuta { Slug = "x", FitxerGpx = @"..\..\appsettings.json" };

        Assert.Null(await Servei().ObtenirTracatAsync(ruta));
    }

    [Fact]
    public async Task Les_tres_rutes_reals_tenen_tracat()
    {
        var servei = Servei();
        foreach (var fitxer in new[] { "joc-dels-ibers.gpx", "joc-de-les-fonts.gpx", "enigma-castell-sant-miquel.gpx" })
        {
            var tracat = await servei.ObtenirTracatAsync(new PatrimoniRuta { Slug = fitxer, FitxerGpx = fitxer });
            Assert.NotNull(tracat);
        }
    }

    private sealed class EntornFals : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = Path.Combine(ArrelDelRepositori.Trobar(), "src", "Web", "wwwroot");
        public IFileProvider WebRootFileProvider { get; set; } = null!;
        public string ApplicationName { get; set; } = "Test";
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
        public string ContentRootPath { get; set; } = ArrelDelRepositori.Trobar();
        public string EnvironmentName { get; set; } = "Development";
    }
}
