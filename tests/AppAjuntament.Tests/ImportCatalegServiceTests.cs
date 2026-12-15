using System.Text;
using System.Text.Json;
using AppAjuntament.Services;
using AppAjuntament.Tests.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AppAjuntament.Tests;

/// <summary>Importació del llistat d'Arxius en Línia (dades fictícies).</summary>
public class ImportCatalegServiceTests : IDisposable
{
    private readonly BdProves _bd = new();
    private readonly MagatzemFals _magatzem = new();

    public void Dispose() => _bd.Dispose();

    private ImportCatalegService Servei() => new(_bd.NovaFactoria(), _magatzem);

    private static string Json(params string[] codis) => JsonSerializer.Serialize(codis.Select(c => new
    {
        element = new
        {
            codi_referencia = c,
            titol_unitat_documental = new string('a', 250),
            cronologia = "1900",
            data_inici = "01-02-1900",
        }
    }));

    private static FitxerCataleg Fitxer(string nom, string contingut = "x") =>
        new(nom, contingut.Length, () => new MemoryStream(Encoding.UTF8.GetBytes(contingut)));

    [Fact]
    public async Task Cada_fitxa_crea_un_arxiu_amb_origen_fitxer_i_transcripcio()
    {
        var resum = await Servei().ImportarAsync(Json("AB-1", "AB-10"),
            [Fitxer("AB-10.pdf"), Fitxer("AB-10.txt", " Hola ")], visible: true, simular: false);

        Assert.Equal((2, 1, 1), (resum.Nous, resum.FitxersDesats, resum.Transcripcions));
        using var db = _bd.NouContext();
        var sense = await db.ArxiusPatrimoni.SingleAsync(a => a.CodiReferencia == "AB-1");
        var amb = await db.ArxiusPatrimoni.SingleAsync(a => a.CodiReferencia == "AB-10");

        // AB-1 no s'endú els fitxers d'AB-10 i apunta a la fitxa d'origen.
        Assert.Equal("", sense.PathMinio);
        Assert.Null(sense.UrlMinio);
        Assert.EndsWith("/detallunitat/AB-1", sense.UrlFitxaOrigen);
        Assert.Equal(200, sense.Titol!.Length);
        Assert.Equal(new DateOnly(1900, 2, 1), sense.DataFotografia);

        Assert.Equal("Hola", amb.Transcripcio);
        Assert.Equal("application/pdf", amb.MimeType);
        Assert.Equal(ImportCatalegService.RutaFitxer(amb.Id), amb.UrlMinio);
        Assert.Equal(["patrimoni/fons/AB-10.pdf"], _magatzem.Claus);
    }

    [Fact]
    public async Task Tornar_a_importar_no_duplica_i_completa_el_que_faltava()
    {
        await Servei().ImportarAsync(Json("AB-1"), [], visible: false, simular: false);

        var resum = await Servei().ImportarAsync(Json("AB-1"), [Fitxer("AB-1_1.jpg")], visible: true, simular: false);

        Assert.Equal((0, 1, 1), (resum.Nous, resum.Existents, resum.FitxersDesats));
        using var db = _bd.NouContext();
        var arxiu = await db.ArxiusPatrimoni.Include(a => a.TipusArxiu).SingleAsync();
        Assert.False(arxiu.VisiblePublic);
        Assert.Equal("image/jpeg", arxiu.MimeType);
        Assert.Equal("Imatge", arxiu.TipusArxiu.Nom);
        Assert.Equal(1, await db.PatrimoniColeccions.CountAsync());
    }

    [Fact]
    public async Task La_transcripcio_es_pot_cercar_i_corregir_sense_desar_cap_fitxer()
    {
        await Servei().ImportarAsync(Json("AB-1", "AB-2"), [Fitxer("AB-1.txt", "esborrany")], visible: true, simular: false);
        await Servei().ImportarAsync(Json("AB-1", "AB-2"),
            [Fitxer("AB-1.txt", "Carta sobre clavegueres")], visible: true, simular: false);

        using var db = _bd.NouContext();
        var trobat = await db.ArxiusPatrimoni.Cercar(" clavegueres ").SingleAsync();
        Assert.Equal("AB-1", trobat.CodiReferencia);
        Assert.Equal(2, await db.ArxiusPatrimoni.Cercar("").CountAsync());
        Assert.Empty(_magatzem.Claus);
    }

    [Fact]
    public async Task La_data_amb_barres_tambe_es_llegeix_i_completa_la_que_faltava()
    {
        await Servei().ImportarAsync(Json("AB-1").Replace("01-02-1900", ""), [], visible: true, simular: false);

        await Servei().ImportarAsync(Json("AB-1").Replace("01-02-1900", "01/11/1913"), [], visible: true, simular: false);

        using var db = _bd.NouContext();
        Assert.Equal(new DateOnly(1913, 11, 1), (await db.ArxiusPatrimoni.SingleAsync()).DataFotografia);
    }

    [Fact]
    public async Task La_simulacio_no_desa_res_i_avisa_dels_fitxers_que_no_lliguen()
    {
        var resum = await Servei().ImportarAsync(Json("AB-1"),
            [Fitxer("AB-1.pdf"), Fitxer("altre.pdf")], visible: true, simular: true);

        Assert.Equal((1, 1), (resum.Nous, resum.FitxersDesats));
        Assert.Contains("altre.pdf", Assert.Single(resum.Avisos));
        Assert.Empty(_magatzem.Claus);
        using var db = _bd.NouContext();
        Assert.Empty(db.ArxiusPatrimoni);
    }

    private sealed class MagatzemFals : IFileStorage
    {
        public List<string> Claus { get; } = new();
        public string BucketName => "proves";

        public Task UploadFileAsync(string key, Stream fileStream, string contentType)
        {
            Claus.Add(key);
            return Task.CompletedTask;
        }

        public Task<Stream?> GetFileAsync(string key) => Task.FromResult<Stream?>(null);
        public Task DeleteFileAsync(string key) => Task.CompletedTask;
    }
}
