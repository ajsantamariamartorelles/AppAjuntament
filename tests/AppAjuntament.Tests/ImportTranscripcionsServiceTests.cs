using System.Text;
using AppAjuntament.Services;
using AppAjuntament.Tests.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AppAjuntament.Tests;

/// <summary>Importació de textos transcrits al fons documental (dades fictícies).</summary>
public class ImportTranscripcionsServiceTests : IDisposable
{
    private readonly BdProves _bd = new();

    public void Dispose() => _bd.Dispose();

    private readonly Magatzem _magatzem = new();

    private ImportTranscripcionsService Servei() => new(_bd.NovaFactoria(), _magatzem);

    private static FitxerCataleg Fitxer(string nom, string contingut) =>
        new(nom, contingut.Length, () => new MemoryStream(Encoding.UTF8.GetBytes(contingut)));

    [Fact]
    public async Task La_capcalera_dona_titol_data_i_descripcio_i_el_text_queda_sense_ella()
    {
        var resum = await Servei().ImportarAsync(
            [Fitxer("DOC 1.txt", "Títol: Informe sobre la font\nData: 2001\nDescripció: Informe fictici.\n\n--- pàgina 1 ---\nText de la carta.")],
            "Documentació municipal", null, visible: true, simular: false);

        Assert.Equal((1, 0, 0, 1), (resum.Nous, resum.Actualitzats, resum.FitxersDesats, resum.Transcripcions));
        using var db = _bd.NouContext();
        var arxiu = await db.ArxiusPatrimoni.Include(a => a.Colleccio).SingleAsync();
        Assert.Equal("Informe sobre la font", arxiu.Titol);
        Assert.Equal(new DateOnly(2001, 1, 1), arxiu.DataFotografia);
        Assert.Equal("Informe fictici.", arxiu.Descripcio);
        Assert.Equal("--- pàgina 1 ---\nText de la carta.", arxiu.Transcripcio);
        Assert.Null(arxiu.CodiReferencia);
        Assert.Equal("", arxiu.PathMinio);
        Assert.Equal("Documentació municipal", arxiu.Colleccio!.Nom);
        Assert.True(arxiu.VisiblePublic);
    }

    [Fact]
    public async Task Sense_capcalera_el_titol_es_el_nom_del_fitxer_i_tot_el_text_es_conserva()
    {
        await Servei().ImportarAsync([Fitxer("Carta de prova.txt", "Estimat senyor: us escric per la font.")],
            "Proves", null, visible: false, simular: false);

        using var db = _bd.NouContext();
        var arxiu = await db.ArxiusPatrimoni.SingleAsync();
        Assert.Equal("Carta de prova", arxiu.Titol);
        Assert.Equal("Estimat senyor: us escric per la font.", arxiu.Transcripcio);
        Assert.False(arxiu.VisiblePublic);
    }

    [Fact]
    public async Task Tornar_a_importar_refa_el_text_sense_duplicar_ni_trepitjar_el_titol()
    {
        await Servei().ImportarAsync([Fitxer("a.txt", "Títol: Original\n\nesborrany")], "Proves", null, true, false);
        using (var db = _bd.NouContext())
        {
            var arxiu = await db.ArxiusPatrimoni.SingleAsync();
            arxiu.Titol = "Títol corregit a mà";
            await db.SaveChangesAsync();
        }

        var resum = await Servei().ImportarAsync([Fitxer("a.txt", "Títol: Original\n\nText bo")], "Proves", null, true, false);

        Assert.Equal((0, 1), (resum.Nous, resum.Actualitzats));
        using var db2 = _bd.NouContext();
        var final = await db2.ArxiusPatrimoni.SingleAsync();
        Assert.Equal("Títol corregit a mà", final.Titol);
        Assert.Equal("Text bo", final.Transcripcio);
        // El text es troba amb la cerca del fons documental.
        Assert.Single(db2.ArxiusPatrimoni.Cercar("Text bo"));
    }

    [Fact]
    public async Task El_pdf_es_desa_com_a_fitxer_amb_el_seu_text_i_la_transcripcio_no_es_desa_com_a_fitxer()
    {
        var resum = await Servei().ImportarAsync(
            [Fitxer("DOC 1.pdf", "%PDF"), Fitxer("DOC 1.txt", "Títol: Expedient\n\nCessió de la mina"), Fitxer("DOC 2.pdf", "%PDF")],
            "Proves", null, visible: true, simular: false);

        Assert.Equal((2, 0, 2, 1), (resum.Nous, resum.Actualitzats, resum.FitxersDesats, resum.Transcripcions));
        using var db = _bd.NouContext();
        var amb = await db.ArxiusPatrimoni.SingleAsync(a => a.Titol == "Expedient");
        Assert.Equal("application/pdf", amb.MimeType);
        Assert.Equal("DOC 1.pdf", amb.NomOriginal);
        Assert.Equal(ImportCatalegService.RutaFitxer(amb.Id), amb.UrlMinio);
        Assert.Equal("Cessió de la mina", amb.Transcripcio);
        var sense = await db.ArxiusPatrimoni.SingleAsync(a => a.Titol == "DOC 2");
        Assert.Null(sense.Transcripcio);
        // Només els PDF es desen al magatzem.
        Assert.Equal(2, _magatzem.Claus.Count);
        Assert.All(_magatzem.Claus, c => Assert.EndsWith(".pdf", c));

        // Tornar-hi a passar amb el fitxer que faltava no el duplica.
        var segon = await Servei().ImportarAsync([Fitxer("DOC 1.txt", "Cessió de la mina d'aigua")], "Proves", null, true, false);
        Assert.Equal((0, 1, 0), (segon.Nous, segon.Actualitzats, segon.FitxersDesats));
        Assert.Equal(2, await _bd.NouContext().ArxiusPatrimoni.CountAsync());
    }

    [Fact]
    public async Task Els_documents_pengen_de_la_fitxa_de_patrimoni_triada_i_una_fitxa_que_no_existeix_es_rebutja()
    {
        int id;
        using (var db = _bd.NouContext())
        {
            var tipus = new AppAjuntament.Models.TipusPatrimoni { Nom = "Proves" };
            db.TipusPatrimonis.Add(tipus);
            await db.SaveChangesAsync();
            var patrimoni = new AppAjuntament.Models.Patrimoni { CodiInventari = "T-1", Nom = "Mina fictícia", TipusPatrimoniId = tipus.Id };
            db.Patrimonis.Add(patrimoni);
            await db.SaveChangesAsync();
            id = patrimoni.Id;
        }

        await Servei().ImportarAsync([Fitxer("a.txt", "Cessió de la mina")], "Proves", id, true, false);
        // El mateix nom a una altra fitxa (o a cap) és un altre document.
        await Servei().ImportarAsync([Fitxer("a.txt", "Un altre")], "Proves", null, true, false);

        using var db2 = _bd.NouContext();
        Assert.Equal(2, await db2.ArxiusPatrimoni.CountAsync());
        Assert.Equal(id, (await db2.ArxiusPatrimoni.SingleAsync(a => a.Transcripcio == "Cessió de la mina")).PatrimoniId);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            Servei().ImportarAsync([Fitxer("b.txt", "x")], "Proves", 999, true, false));
    }

    [Fact]
    public async Task La_simulacio_no_desa_res_i_els_fitxers_que_no_son_txt_s_avisen()
    {
        var resum = await Servei().ImportarAsync(
            [Fitxer("a.txt", "Hola"), Fitxer("b.exe", "x"), Fitxer("buit.txt", "Títol: Només capçalera\n")],
            "Proves", null, true, simular: true);

        Assert.Equal((1, 0), (resum.Nous, resum.Actualitzats));
        Assert.Equal(2, resum.Avisos.Count);
        Assert.Empty(_magatzem.Claus);
        using var db = _bd.NouContext();
        Assert.Empty(db.ArxiusPatrimoni);
    }

    private sealed class Magatzem : IFileStorage
    {
        public List<string> Claus { get; } = new();
        public string BucketName => "proves";
        public Task UploadFileAsync(string key, Stream fileStream, string contentType) { Claus.Add(key); return Task.CompletedTask; }
        public Task<Stream?> GetFileAsync(string key) => Task.FromResult<Stream?>(null);
        public Task DeleteFileAsync(string key) => Task.CompletedTask;
    }
}
