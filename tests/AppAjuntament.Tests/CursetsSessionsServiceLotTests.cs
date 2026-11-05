using AppAjuntament.Models.Cursets;
using AppAjuntament.Services;
using AppAjuntament.Services.Cursets;
using AppAjuntament.Tests.Infraestructura;
using Xunit;
using static AppAjuntament.Tests.Infraestructura.DadesCursets;

namespace AppAjuntament.Tests;

/// <summary>
/// CrearLlistesWebAsync: crear diverses llistes d'assistència d'una tirada, per posar
/// al dia sessions no registrades en el seu moment (p. ex. per justificar una factura
/// d'un proveïdor extern).
/// </summary>
public class CursetsSessionsServiceLotTests : IDisposable
{
    private sealed class EmailNoop : IEmailService
    {
        public Task<bool> EnviarAsync(EmailEnviamentParams parametres, string destinatari, string assumpte, string cosHtml)
            => Task.FromResult(true);
    }

    private readonly BdProves _bd = new();

    private CursetsSessionsService Servei() => new(_bd.NouContext(), new EmailNoop());

    public void Dispose() => _bd.Dispose();

    [Fact]
    public async Task Crea_una_sessio_tancada_per_cada_data_amb_qui_hi_constava_inscrit()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dimarts tarda", regidorId: null);
        var alta = Alumne(bd, "Anna");
        Inscripcio(bd, curset, alta, EstatInscripcio.Admesa, dataAlta: new DateTime(2026, 1, 1));

        var resultat = await Servei().CrearLlistesWebAsync(
            curset.Id, new List<DateTime> { new(2026, 4, 7), new(2026, 4, 14) }, "Pilates");

        Assert.Equal(2, resultat.Creades.Count);
        Assert.All(resultat.Creades, c => Assert.Equal(1, c.NumAlumnes));
        Assert.Empty(resultat.JaExistien);
        Assert.Empty(resultat.Errors);

        using var comprovacio = _bd.NouContext();
        var sessions = comprovacio.CursetsSessions.Where(s => s.CursetId == curset.Id).ToList();
        Assert.Equal(2, sessions.Count);
        Assert.All(sessions, s => Assert.Equal(EstatSessio.Tancada, s.Estat));
    }

    [Fact]
    public async Task No_duplica_una_data_que_ja_tenia_sessio_i_continua_amb_la_resta()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dimarts tarda", regidorId: null);
        var servei = Servei();

        await servei.CrearLlistesWebAsync(curset.Id, new List<DateTime> { new(2026, 4, 7) }, null);

        var resultat = await servei.CrearLlistesWebAsync(
            curset.Id, new List<DateTime> { new(2026, 4, 7), new(2026, 4, 14) }, null);

        var unica = Assert.Single(resultat.Creades);
        Assert.Equal(new DateTime(2026, 4, 14), unica.Data);
        var repetida = Assert.Single(resultat.JaExistien);
        Assert.Equal(new DateTime(2026, 4, 7), repetida);

        using var comprovacio = _bd.NouContext();
        Assert.Equal(2, comprovacio.CursetsSessions.Count(s => s.CursetId == curset.Id));
    }

    [Fact]
    public async Task Nomes_marca_presents_les_persones_que_hi_constaven_inscrites_aquell_dia()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dimarts tarda", regidorId: null);
        var abans = Alumne(bd, "Anna");
        Inscripcio(bd, curset, abans, EstatInscripcio.Admesa, dataAlta: new DateTime(2026, 1, 1));
        var despres = Alumne(bd, "Berta");
        Inscripcio(bd, curset, despres, EstatInscripcio.Admesa, dataAlta: new DateTime(2026, 5, 1));

        var resultat = await Servei().CrearLlistesWebAsync(
            curset.Id, new List<DateTime> { new(2026, 4, 7) }, null);

        Assert.Equal(1, Assert.Single(resultat.Creades).NumAlumnes);

        using var comprovacio = _bd.NouContext();
        var sessio = comprovacio.CursetsSessions.Single(s => s.CursetId == curset.Id);
        var assistent = Assert.Single(comprovacio.CursetsAssistencies.Where(a => a.SessioId == sessio.Id));
        Assert.Equal(abans.Id, assistent.AlumneId);
    }

    [Fact]
    public async Task Una_data_futura_queda_com_a_error_sense_interrompre_la_resta()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dimarts tarda", regidorId: null);
        Inscripcio(bd, curset, Alumne(bd, "Anna"), EstatInscripcio.Admesa, dataAlta: new DateTime(2026, 1, 1));

        var resultat = await Servei().CrearLlistesWebAsync(
            curset.Id, new List<DateTime> { new(2026, 4, 7), DateTime.Today.AddDays(5) }, null);

        Assert.Single(resultat.Creades);
        Assert.Single(resultat.Errors);
    }

    [Fact]
    public async Task Un_curset_inexistent_llanca_i_no_crea_res()
    {
        var resultat = () => Servei().CrearLlistesWebAsync(9999, new List<DateTime> { new(2026, 4, 7) }, null);

        await Assert.ThrowsAsync<ArgumentException>(resultat);
    }
}
