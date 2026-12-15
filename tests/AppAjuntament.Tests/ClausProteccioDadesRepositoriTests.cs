using System.Xml.Linq;
using AppAjuntament.Models;
using AppAjuntament.Services;
using AppAjuntament.Tests.Infraestructura;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AppAjuntament.Tests;

/// <summary>Claus de protecció de dades a la base de dades, amb còpia al disc (claus fictícies).</summary>
public class ClausProteccioDadesRepositoriTests : IDisposable
{
    private readonly BdProves _bd = new();
    private readonly string _carpeta = Path.Combine(Path.GetTempPath(), "claus-proves-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        _bd.Dispose();
        if (Directory.Exists(_carpeta)) Directory.Delete(_carpeta, recursive: true);
    }

    private FileSystemXmlRepository Disc() =>
        new(Directory.CreateDirectory(_carpeta), NullLoggerFactory.Instance);

    private ClausProteccioDadesRepositori Repositori(IDbContextFactory<GestorSubvencionsContext>? factoria = null) =>
        new(factoria ?? _bd.NovaFactoria(), Disc(), NullLogger<ClausProteccioDadesRepositori>.Instance);

    private static XElement Clau(string id) => new("key", new XAttribute("id", id), new XElement("dada", "secret-" + id));

    [Fact]
    public void Una_clau_nova_es_desa_a_la_base_de_dades_i_al_disc()
    {
        Repositori().StoreElement(Clau("k1"), "key-k1");

        using var db = _bd.NouContext();
        Assert.Equal("k1", Assert.Single(db.ClausProteccioDades).Nom);
        Assert.Single(Directory.GetFiles(_carpeta, "*.xml"));
        Assert.Equal("k1", Assert.Single(Repositori().GetAllElements()).Attribute("id")!.Value);
    }

    [Fact]
    public void Les_claus_antigues_nomes_al_disc_passen_a_la_base_de_dades_sense_perdre_cap()
    {
        Disc().StoreElement(Clau("antiga"), "key-antiga");

        var claus = Repositori().GetAllElements();

        Assert.Equal("antiga", Assert.Single(claus).Attribute("id")!.Value);
        using var db = _bd.NouContext();
        Assert.Equal("antiga", Assert.Single(db.ClausProteccioDades).Nom);
    }

    [Fact]
    public void Si_s_esborra_la_carpeta_les_claus_continuen_a_la_base_de_dades()
    {
        Repositori().StoreElement(Clau("k1"), "key-k1");
        Directory.Delete(_carpeta, recursive: true);

        var claus = Repositori().GetAllElements();

        Assert.Equal("k1", Assert.Single(claus).Attribute("id")!.Value);
        Assert.Equal("secret-k1", claus.Single().Element("dada")!.Value);
    }

    [Fact]
    public void No_es_dupliquen_les_claus_en_llegir_ni_en_tornar_a_desar()
    {
        var repositori = Repositori();
        repositori.StoreElement(Clau("k1"), "key-k1");
        repositori.StoreElement(Clau("k1"), "key-k1-bis"); // la mateixa clau amb un altre nom de fitxer
        repositori.GetAllElements();
        repositori.GetAllElements();

        using var db = _bd.NouContext();
        Assert.Single(db.ClausProteccioDades);
    }

    [Fact]
    public void Si_la_base_de_dades_falla_es_fa_servir_la_copia_del_disc_i_no_es_perd_en_desar()
    {
        var trencada = new FactoriaTrencada();
        var repositori = Repositori(trencada);

        repositori.StoreElement(Clau("k1"), "key-k1");   // no llança, queda al disc
        var claus = repositori.GetAllElements();

        Assert.Equal("k1", Assert.Single(claus).Attribute("id")!.Value);
    }

    private sealed class FactoriaTrencada : IDbContextFactory<GestorSubvencionsContext>
    {
        public GestorSubvencionsContext CreateDbContext() => throw new InvalidOperationException("BD no disponible");
    }
}
