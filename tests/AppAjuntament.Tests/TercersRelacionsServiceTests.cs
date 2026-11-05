using AppAjuntament.Models.Armes;
using AppAjuntament.Models.Cursets;
using AppAjuntament.Models.Tercers;
using AppAjuntament.Models.Voluntariat;
using AppAjuntament.Services;
using AppAjuntament.Tests.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static AppAjuntament.Tests.Infraestructura.DadesCursets;

namespace AppAjuntament.Tests;

/// <summary>Relacions d'una persona amb els mòduls (voluntariat, cursets, armes) al llistat de tercers.</summary>
public class TercersRelacionsServiceTests : IDisposable
{
    private readonly BdProves _bd = new();

    private TercersRelacionsService Servei() => new(_bd.NouContext());

    public void Dispose() => _bd.Dispose();

    private Tercer NouTercer(string nom)
    {
        var bd = _bd.NouContext();
        var tercer = new Tercer { Nom = nom };
        bd.Tercers.Add(tercer);
        bd.SaveChanges();
        return tercer;
    }

    [Fact]
    public async Task Una_persona_sense_vincles_no_apareix_al_resultat()
    {
        var lliure = NouTercer("Persona Lliure");

        var r = await Servei().ObtenirAsync(new[] { lliure.Id });

        Assert.Empty(r);
    }

    [Fact]
    public async Task Marca_el_voluntari()
    {
        var tercer = NouTercer("Pere Prova");
        var bd = _bd.NouContext();
        bd.Voluntaris.Add(new Voluntari { TercerId = tercer.Id, Actiu = true });
        bd.SaveChanges();

        var r = await Servei().ObtenirAsync(new[] { tercer.Id });

        Assert.Equal(RelacioTercer.Voluntari, r[tercer.Id]);
    }

    [Fact]
    public async Task Marca_l_alumne_amb_inscripcio_vigent_i_no_el_qui_nomes_va_causar_baixa()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Pilates dimarts", regidorId: null);
        var vigent = Alumne(bd, "Anna");
        var baixa = Alumne(bd, "Berta");
        Inscripcio(bd, curset, vigent, EstatInscripcio.Admesa);
        Inscripcio(bd, curset, baixa, EstatInscripcio.Baixa);

        var r = await Servei().ObtenirAsync(new[] { vigent.TercerId, baixa.TercerId });

        Assert.Equal(RelacioTercer.Alumne, r[vigent.TercerId]);
        Assert.False(r.ContainsKey(baixa.TercerId));
    }

    [Fact]
    public async Task No_marca_l_alumne_si_el_curset_ja_no_esta_actiu()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Curs antic", regidorId: null, actiu: false);
        var alumne = Alumne(bd, "Carla");
        Inscripcio(bd, curset, alumne, EstatInscripcio.Admesa);

        var r = await Servei().ObtenirAsync(new[] { alumne.TercerId });

        Assert.Empty(r);
    }

    [Fact]
    public async Task Marca_el_titular_d_una_arma_en_alta_pero_no_si_l_arma_esta_de_baixa()
    {
        var titular = NouTercer("Titular Alta");
        var exTitular = NouTercer("Titular Baixa");
        var bd = _bd.NouContext();
        bd.Armes.Add(new Arma { TercerId = titular.Id, NumSerie = "SERIE-A" });
        bd.Armes.Add(new Arma { TercerId = exTitular.Id, NumSerie = "SERIE-B", DataBaixa = new DateTime(2025, 1, 1) });
        bd.SaveChanges();

        var r = await Servei().ObtenirAsync(new[] { titular.Id, exTitular.Id });

        Assert.Equal(RelacioTercer.Armes, r[titular.Id]);
        Assert.False(r.ContainsKey(exTitular.Id));
    }

    [Fact]
    public async Task Marca_qui_te_llicencia_d_armes()
    {
        var tercer = NouTercer("Llicenciat");
        var bd = _bd.NouContext();
        bd.ArmesLlicencies.Add(new ArmaLlicencia { TercerId = tercer.Id });
        bd.SaveChanges();

        var r = await Servei().ObtenirAsync(new[] { tercer.Id });

        Assert.Equal(RelacioTercer.Armes, r[tercer.Id]);
    }

    [Fact]
    public async Task Una_persona_pot_tenir_diversos_vincles_alhora()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Ioga", regidorId: null);
        var alumne = Alumne(bd, "Dolors");
        Inscripcio(bd, curset, alumne, EstatInscripcio.LlistaEspera, ordreLlistaEspera: 1);
        bd.Voluntaris.Add(new Voluntari { TercerId = alumne.TercerId, Actiu = true });
        bd.SaveChanges();

        var r = await Servei().ObtenirAsync(new[] { alumne.TercerId });

        Assert.Equal(RelacioTercer.Voluntari | RelacioTercer.Alumne, r[alumne.TercerId]);
    }

    [Fact]
    public async Task TercersAmb_serveix_de_filtre_a_la_base_de_dades()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Ioga", regidorId: null);
        var alumne = Alumne(bd, "Elena");
        Inscripcio(bd, curset, alumne, EstatInscripcio.Admesa);
        var altre = NouTercer("Sense vincle");

        var ctx = _bd.NouContext();
        var servei = new TercersRelacionsService(ctx);
        var alumnes = await ctx.Tercers
            .Where(t => servei.TercersAmb(RelacioTercer.Alumne).Contains(t.Id))
            .Select(t => t.Id).ToListAsync();

        Assert.Equal(new[] { alumne.TercerId }, alumnes);
        Assert.DoesNotContain(altre.Id, alumnes);
    }
}
