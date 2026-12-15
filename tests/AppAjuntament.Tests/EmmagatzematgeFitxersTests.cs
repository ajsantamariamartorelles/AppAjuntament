using System.Text;
using AppAjuntament.Models.Documents;
using AppAjuntament.Services;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AppAjuntament.Tests;

public sealed class EmmagatzematgeFitxersTests : IDisposable
{
    private readonly string _pare = Path.Combine(Path.GetTempPath(), "ajuntament-fitxers-" + Guid.NewGuid().ToString("N"));
    private readonly string _arrel;

    public EmmagatzematgeFitxersTests()
    {
        Directory.CreateDirectory(_pare);
        _arrel = Path.Combine(_pare, "arxiu");
    }

    public void Dispose()
    {
        if (Directory.Exists(_pare)) Directory.Delete(_pare, recursive: true);
    }

    private DiscStorageService Servei(bool protegeix = true) => new(_arrel, protegeix);

    private static MemoryStream Bytes(string text) => new(Encoding.UTF8.GetBytes(text));

    private static async Task<string> Llegeix(Stream? flux)
    {
        Assert.NotNull(flux);
        using var lector = new StreamReader(flux!, Encoding.UTF8);
        return await lector.ReadToEndAsync();
    }

    // ---------- Pujar, baixar i esborrar ----------

    [Fact]
    public async Task Un_fitxer_pujat_es_pot_baixar_igual()
    {
        var servei = Servei();

        await servei.UploadFileAsync("voluntaris/12/20261106_acord.pdf", Bytes("contingut de prova àèò"), "application/pdf");

        Assert.Equal("contingut de prova àèò", await Llegeix(await servei.GetFileAsync("voluntaris/12/20261106_acord.pdf")));
    }

    [Fact]
    public async Task Els_voluntaris_es_desen_a_voluntaris_carpeta_amb_el_seu_id()
    {
        var servei = Servei();
        var clau = $"{DocumentEntityType.Carpeta(DocumentEntityType.Voluntari)}/12/20261106_acord.pdf";

        await servei.UploadFileAsync(clau, Bytes("x"), "application/pdf");

        Assert.True(File.Exists(Path.Combine(_arrel, "voluntaris", "12", "20261106_acord.pdf")));
    }

    [Fact]
    public async Task Un_fitxer_que_no_existeix_es_dona_com_a_inexistent()
    {
        Assert.Null(await Servei().GetFileAsync("voluntaris/99/no-hi-es.pdf"));
    }

    [Fact]
    public async Task Esborrar_treu_el_fitxer_i_esborrar_un_que_no_hi_es_no_falla()
    {
        var servei = Servei();
        await servei.UploadFileAsync("voluntaris/1/a.pdf", Bytes("x"), "application/pdf");

        await servei.DeleteFileAsync("voluntaris/1/a.pdf");
        await servei.DeleteFileAsync("voluntaris/1/a.pdf");

        Assert.Null(await servei.GetFileAsync("voluntaris/1/a.pdf"));
    }

    [Fact]
    public async Task Pujar_amb_la_mateixa_clau_substitueix_el_fitxer()
    {
        var servei = Servei();
        await servei.UploadFileAsync("voluntaris/1/a.txt", Bytes("antic"), "text/plain");
        await servei.UploadFileAsync("voluntaris/1/a.txt", Bytes("nou"), "text/plain");

        Assert.Equal("nou", await Llegeix(await servei.GetFileAsync("voluntaris/1/a.txt")));
    }

    [Fact]
    public async Task Un_fitxer_baixat_no_queda_obert_i_es_pot_esborrar_tot_seguit()
    {
        var servei = Servei();
        await servei.UploadFileAsync("voluntaris/1/a.txt", Bytes("x"), "text/plain");
        var flux = await servei.GetFileAsync("voluntaris/1/a.txt");   // com a l'aplicació, sense tancar-lo

        await servei.DeleteFileAsync("voluntaris/1/a.txt");

        Assert.False(File.Exists(servei.RutaFisica("voluntaris/1/a.txt")));
        flux?.Dispose();
    }

    private sealed class FluxQueFalla : Stream
    {
        private bool _jaHaLlegit;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_jaHaLlegit) throw new IOException("Connexió tallada.");
            _jaHaLlegit = true;
            Array.Fill(buffer, (byte)65, offset, Math.Min(count, 10));
            return Math.Min(count, 10);
        }
    }

    [Fact]
    public async Task Una_pujada_tallada_no_deixa_cap_fitxer_a_mitges()
    {
        var servei = Servei();

        await Assert.ThrowsAsync<IOException>(() => servei.UploadFileAsync("voluntaris/1/a.pdf", new FluxQueFalla(), "application/pdf"));

        Assert.False(File.Exists(servei.RutaFisica("voluntaris/1/a.pdf")));
        Assert.Empty(Directory.GetFiles(Path.Combine(_arrel, "voluntaris", "1")));   // ni cap temporal
    }

    // ---------- Seguretat de les rutes ----------

    [Theory]
    [InlineData("../fora.txt")]
    [InlineData("a/../../fora.txt")]
    [InlineData("..\\fora.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("C:\\Windows\\system32\\fora.txt")]
    [InlineData("voluntaris/../../fora.txt")]
    [InlineData("....//fora.txt")]
    public async Task Una_clau_que_intenta_sortir_de_la_carpeta_es_queda_dins(string clau)
    {
        var servei = Servei();

        var ruta = servei.RutaFisica(clau);
        Assert.StartsWith(Path.GetFullPath(_arrel) + Path.DirectorySeparatorChar, ruta);

        await servei.UploadFileAsync(clau, Bytes("x"), "text/plain");
        Assert.False(File.Exists(Path.Combine(_pare, "fora.txt")));
        Assert.Empty(Directory.GetFiles(_pare));   // a la carpeta de dalt no hi ha res
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("/")]
    [InlineData("//")]
    public void Una_clau_buida_no_es_accepta(string clau)
    {
        Assert.Throws<ArgumentException>(() => Servei().RutaFisica(clau));
    }

    [Fact]
    public async Task Els_noms_amb_caracters_que_el_sistema_no_admet_funcionen_igualment()
    {
        var servei = Servei();
        const string clau = "voluntaris/5/20261106_doc:amb*caràcters?\"estranys<>|.pdf";

        await servei.UploadFileAsync(clau, Bytes("x"), "application/pdf");

        Assert.Equal("x", await Llegeix(await servei.GetFileAsync(clau)));
    }

    [Fact]
    public async Task Un_nom_molt_llarg_es_retalla_conservant_l_extensio_i_continua_funcionant()
    {
        var servei = Servei();
        var clau = "voluntaris/5/" + new string('x', 400) + ".pdf";

        await servei.UploadFileAsync(clau, Bytes("x"), "application/pdf");

        var ruta = servei.RutaFisica(clau);
        Assert.EndsWith(".pdf", ruta);
        Assert.True(Path.GetFileName(ruta).Length <= 100);
        Assert.Equal("x", await Llegeix(await servei.GetFileAsync(clau)));
    }

    [Theory]
    [InlineData("CON.pdf")]
    [InlineData("nul")]
    [InlineData("Com1.txt")]
    public async Task Els_noms_reservats_de_windows_es_poden_pujar(string nom)
    {
        var servei = Servei();

        await servei.UploadFileAsync("voluntaris/1/" + nom, Bytes("x"), "text/plain");

        Assert.Equal("x", await Llegeix(await servei.GetFileAsync("voluntaris/1/" + nom)));
    }

    [Fact]
    public void La_mateixa_clau_dona_sempre_la_mateixa_ruta()
    {
        var servei = Servei();
        Assert.Equal(servei.RutaFisica("voluntaris/1/a:b.pdf"), servei.RutaFisica("voluntaris/1/a:b.pdf"));
        Assert.Equal(servei.RutaFisica("voluntaris/1/a.pdf"), servei.RutaFisica("voluntaris\\1\\a.pdf"));
    }

    // ---------- Protecció contra l'accés per web ----------

    [Fact]
    public async Task La_carpeta_es_protegeix_perque_no_es_pugui_servir_per_web()
    {
        await Servei().UploadFileAsync("voluntaris/1/a.pdf", Bytes("x"), "application/pdf");

        var webConfig = await File.ReadAllTextAsync(Path.Combine(_arrel, "web.config"));
        Assert.StartsWith("<?xml", webConfig);                                  // la declaració ha de ser al principi
        Assert.Contains("fileExtensions allowUnlisted=\"false\"", webConfig);
        Assert.Contains("Require all denied", await File.ReadAllTextAsync(Path.Combine(_arrel, ".htaccess")));
    }

    [Fact]
    public async Task La_protecció_no_trepitja_un_web_config_que_ja_hi_era()
    {
        Directory.CreateDirectory(_arrel);
        await File.WriteAllTextAsync(Path.Combine(_arrel, "web.config"), "<configuration />");

        await Servei().UploadFileAsync("voluntaris/1/a.pdf", Bytes("x"), "application/pdf");

        Assert.Equal("<configuration />", await File.ReadAllTextAsync(Path.Combine(_arrel, "web.config")));
    }

    [Fact]
    public async Task La_proteccio_es_pot_desactivar()
    {
        await Servei(protegeix: false).UploadFileAsync("voluntaris/1/a.pdf", Bytes("x"), "application/pdf");

        Assert.False(File.Exists(Path.Combine(_arrel, "web.config")));
        Assert.False(File.Exists(Path.Combine(_arrel, ".htaccess")));
    }

    // ---------- Carpeta de cada tipus de document ----------

    [Theory]
    [InlineData(DocumentEntityType.Voluntari, "voluntaris")]
    [InlineData(DocumentEntityType.Tercer, "tercers")]
    [InlineData(DocumentEntityType.Arma, "armes")]
    [InlineData(DocumentEntityType.LicenciaArma, "llicencies-armes")]
    [InlineData(DocumentEntityType.Subvencio, "subvencions")]
    [InlineData(DocumentEntityType.Conveni, "convenis")]
    [InlineData(DocumentEntityType.Patrimoni, "patrimoni")]
    [InlineData("AltreTipus", "altretipus")]
    public void Cada_tipus_de_document_te_la_seva_carpeta(string tipus, string carpeta)
    {
        Assert.Equal(carpeta, DocumentEntityType.Carpeta(tipus));
    }

    // ---------- Disc o MinIO ----------

    private static IConfiguration Config(params (string, string?)[] valors) =>
        new ConfigurationBuilder().AddInMemoryCollection(valors.Select(v => new KeyValuePair<string, string?>(v.Item1, v.Item2))).Build();

    [Theory]
    [InlineData(null, null, null, false)]            // servidor sense MinIO (producció ara): disc
    [InlineData("", "", "", false)]
    [InlineData(null, "clau", "secret", true)]       // MinIO configurat: MinIO (desenvolupament)
    [InlineData("Automatic", "clau", "secret", true)]
    [InlineData(null, "clau", null, false)]          // a mitges: no n'hi ha prou
    [InlineData(null, null, "secret", false)]
    [InlineData("Disc", "clau", "secret", false)]    // forçat a disc encara que hi hagi MinIO
    [InlineData("disc", "clau", "secret", false)]
    [InlineData("MinIO", null, null, true)]          // forçat a MinIO
    [InlineData("minio", null, null, true)]
    [InlineData("Qualsevol cosa", null, null, false)]
    public void L_emmagatzematge_es_tria_per_configuracio(string? proveidor, string? accessKey, string? secretKey, bool esperaMinio)
    {
        var config = Config(("Emmagatzematge:Proveidor", proveidor), ("MinIO:AccessKey", accessKey), ("MinIO:SecretKey", secretKey));

        Assert.Equal(esperaMinio, EmmagatzematgeFitxers.UsaMinio(config));
    }
}
