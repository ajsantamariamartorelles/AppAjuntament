using AppAjuntament.Models.Cursets;
using AppAjuntament.Services.Cursets;
using AppAjuntament.Tests.Infraestructura;
using Xunit;
using static AppAjuntament.Tests.Infraestructura.DadesCursets;

namespace AppAjuntament.Tests;

/// <summary>Treure una persona d'un curset i corregir-ne la data de baixa.</summary>
public class CursetsInscripcioGestioTests : IDisposable
{
    private readonly BdProves _bd = new();
    private CursetsCatalogService Servei() => new(_bd.NouContext());
    public void Dispose() => _bd.Dispose();

    private static readonly DateTime Alta = DateTime.Today.AddDays(-60);

    // ==================== Data de baixa ====================

    [Fact]
    public async Task Canvia_la_data_de_baixa_d_una_inscripcio_de_baixa()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dilluns", regidorId: null);
        var anna = Alumne(bd, "Anna");
        Inscripcio(bd, curset, anna, EstatInscripcio.Baixa, dataAlta: Alta, dataBaixa: DateTime.Today);

        var nova = DateTime.Today.AddDays(-20);
        await Servei().CanviarDataBaixaAsync(anna.Id, curset.Id, nova);

        using var c = _bd.NouContext();
        Assert.Equal(nova, c.AlumnesCursets.Single().DataBaixa);
    }

    [Fact]
    public async Task Nomes_es_pot_canviar_la_data_si_esta_de_baixa()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dilluns", regidorId: null);
        var anna = Alumne(bd, "Anna");
        Inscripcio(bd, curset, anna, EstatInscripcio.Admesa, dataAlta: Alta);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            Servei().CanviarDataBaixaAsync(anna.Id, curset.Id, DateTime.Today));
    }

    [Fact]
    public async Task Rebutja_una_data_anterior_a_l_alta_o_futura()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dilluns", regidorId: null);
        var anna = Alumne(bd, "Anna");
        Inscripcio(bd, curset, anna, EstatInscripcio.Baixa, dataAlta: Alta, dataBaixa: DateTime.Today);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            Servei().CanviarDataBaixaAsync(anna.Id, curset.Id, Alta.AddDays(-1)));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            Servei().CanviarDataBaixaAsync(anna.Id, curset.Id, DateTime.Today.AddDays(1)));
    }

    [Fact]
    public async Task No_deixa_avancar_la_baixa_per_darrere_d_una_liquidacio_vigent()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dilluns", regidorId: null);
        var anna = Alumne(bd, "Anna");
        Inscripcio(bd, curset, anna, EstatInscripcio.Baixa, dataAlta: Alta, dataBaixa: DateTime.Today);
        var liq = Liquidacio(bd, curset, anna, 20m);
        liq.PeriodeInici = Alta;
        liq.PeriodeFi = DateTime.Today.AddDays(-10);
        bd.SaveChanges();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            Servei().CanviarDataBaixaAsync(anna.Id, curset.Id, DateTime.Today.AddDays(-30)));

        // Una data posterior a la fi de la liquidació és correcta.
        await Servei().CanviarDataBaixaAsync(anna.Id, curset.Id, DateTime.Today.AddDays(-5));
    }

    [Fact]
    public async Task Una_liquidacio_anullada_no_impedeix_avancar_la_baixa()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dilluns", regidorId: null);
        var anna = Alumne(bd, "Anna");
        Inscripcio(bd, curset, anna, EstatInscripcio.Baixa, dataAlta: Alta, dataBaixa: DateTime.Today);
        var liq = Liquidacio(bd, curset, anna, 20m, EstatLiquidacio.Anullada);
        liq.PeriodeInici = Alta;
        liq.PeriodeFi = DateTime.Today.AddDays(-10);
        bd.SaveChanges();

        await Servei().CanviarDataBaixaAsync(anna.Id, curset.Id, DateTime.Today.AddDays(-30));
    }

    // ==================== Treure del curset ====================

    [Fact]
    public async Task Treu_una_inscripcio_sense_assistencies_ni_liquidacions()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dilluns", regidorId: null);
        var anna = Alumne(bd, "Anna");
        Inscripcio(bd, curset, anna, EstatInscripcio.Admesa);

        await Servei().EliminarInscripcioAsync(anna.Id, curset.Id);

        using var c = _bd.NouContext();
        Assert.Empty(c.AlumnesCursets);
        Assert.Single(c.CursetsAlumnes); // la persona continua existint
    }

    [Fact]
    public async Task No_treu_qui_te_assistencies_o_liquidacions_vigents()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dilluns", regidorId: null);
        var amb = Alumne(bd, "Amb assistencies");
        var liq = Alumne(bd, "Amb liquidacio");
        Inscripcio(bd, curset, amb, EstatInscripcio.Admesa);
        Inscripcio(bd, curset, liq, EstatInscripcio.Admesa);
        Sessio(bd, curset, DateTime.Today.AddDays(-7), EstatSessio.Tancada, (amb, true));
        Liquidacio(bd, curset, liq, 20m);

        await Assert.ThrowsAsync<ArgumentException>(() => Servei().EliminarInscripcioAsync(amb.Id, curset.Id));
        await Assert.ThrowsAsync<ArgumentException>(() => Servei().EliminarInscripcioAsync(liq.Id, curset.Id));

        using var c = _bd.NouContext();
        Assert.Equal(2, c.AlumnesCursets.Count());
    }

    [Fact]
    public async Task Treure_algu_de_la_llista_d_espera_renumera_la_resta()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dilluns", regidorId: null);
        var a = Alumne(bd, "A");
        var b = Alumne(bd, "B");
        var c3 = Alumne(bd, "C");
        Inscripcio(bd, curset, a, EstatInscripcio.LlistaEspera, ordreLlistaEspera: 1);
        Inscripcio(bd, curset, b, EstatInscripcio.LlistaEspera, ordreLlistaEspera: 2);
        Inscripcio(bd, curset, c3, EstatInscripcio.LlistaEspera, ordreLlistaEspera: 3);

        await Servei().EliminarInscripcioAsync(a.Id, curset.Id);

        using var c = _bd.NouContext();
        var ordres = c.AlumnesCursets.OrderBy(x => x.OrdreLlistaEspera).Select(x => x.OrdreLlistaEspera).ToList();
        Assert.Equal(new int?[] { 1, 2 }, ordres);
    }

    // ==================== Baixa programada ====================

    [Fact]
    public async Task Una_baixa_futura_deixa_la_persona_admesa_fins_aquell_dia()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dilluns", regidorId: null);
        var anna = Alumne(bd, "Anna");
        Inscripcio(bd, curset, anna, EstatInscripcio.Admesa, dataAlta: Alta);

        var futura = DateTime.Today.AddDays(30);
        await Servei().ProgramarBaixaAsync(anna.Id, curset.Id, futura);

        using var c = _bd.NouContext();
        var ac = c.AlumnesCursets.Single();
        Assert.Equal(EstatInscripcio.Admesa, ac.Estat);
        Assert.Equal(futura, ac.DataBaixa);
    }

    [Fact]
    public async Task Una_baixa_d_avui_o_passada_passa_a_baixa_ara()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dilluns", regidorId: null);
        var anna = Alumne(bd, "Anna");
        Inscripcio(bd, curset, anna, EstatInscripcio.Admesa, dataAlta: Alta);

        await Servei().ProgramarBaixaAsync(anna.Id, curset.Id, DateTime.Today.AddDays(-3));

        using var c = _bd.NouContext();
        Assert.Equal(EstatInscripcio.Baixa, c.AlumnesCursets.Single().Estat);
    }

    [Fact]
    public async Task Es_pot_treure_la_baixa_programada()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dilluns", regidorId: null);
        var anna = Alumne(bd, "Anna");
        Inscripcio(bd, curset, anna, EstatInscripcio.Admesa, dataAlta: Alta);
        await Servei().ProgramarBaixaAsync(anna.Id, curset.Id, DateTime.Today.AddDays(30));

        await Servei().ProgramarBaixaAsync(anna.Id, curset.Id, null);

        using var c = _bd.NouContext();
        Assert.Null(c.AlumnesCursets.Single().DataBaixa);
    }

    [Fact]
    public async Task El_proces_diari_nomes_passa_a_baixa_les_programades_ja_vencudes()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dilluns", regidorId: null);
        var vencuda = Alumne(bd, "Vencuda");
        var avui = Alumne(bd, "Avui");
        var futura = Alumne(bd, "Futura");
        var sense = Alumne(bd, "Sense");
        Inscripcio(bd, curset, vencuda, EstatInscripcio.Admesa, dataAlta: Alta, dataBaixa: DateTime.Today.AddDays(-1));
        Inscripcio(bd, curset, avui, EstatInscripcio.Admesa, dataAlta: Alta, dataBaixa: DateTime.Today);
        Inscripcio(bd, curset, futura, EstatInscripcio.Admesa, dataAlta: Alta, dataBaixa: DateTime.Today.AddDays(5));
        Inscripcio(bd, curset, sense, EstatInscripcio.Admesa, dataAlta: Alta);

        var n = await Servei().AplicarBaixesProgramadesAsync();

        Assert.Equal(1, n);
        using var c = _bd.NouContext();
        Assert.Equal(EstatInscripcio.Baixa, c.AlumnesCursets.Single(a => a.AlumneId == vencuda.Id).Estat);
        Assert.All(new[] { avui, futura, sense }, a =>
            Assert.Equal(EstatInscripcio.Admesa, c.AlumnesCursets.Single(x => x.AlumneId == a.Id).Estat));
    }

    [Fact]
    public async Task La_classe_d_un_dia_posterior_a_la_baixa_no_inclou_la_persona()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dilluns", regidorId: null);
        curset.ProfessoraId = 1;
        bd.SaveChanges();
        var queSeQueda = Alumne(bd, "Es queda");
        var marxa = Alumne(bd, "Marxa");
        Inscripcio(bd, curset, queSeQueda, EstatInscripcio.Admesa, dataAlta: Alta);
        Inscripcio(bd, curset, marxa, EstatInscripcio.Admesa, dataAlta: Alta, dataBaixa: DateTime.Today.AddDays(-1));

        var sessions = new CursetsSessionsService(_bd.NouContext(), new EmailNoop());
        var oberta = await sessions.ObrirSessioAsync(curset.Id, 1, DateTime.Today);

        var alumne = Assert.Single(oberta.Alumnes);
        Assert.Equal(queSeQueda.Id, alumne.AlumneId);
    }

    private sealed class EmailNoop : AppAjuntament.Services.IEmailService
    {
        public Task<bool> EnviarAsync(AppAjuntament.Services.EmailEnviamentParams parametres, string destinatari, string assumpte, string cosHtml)
            => Task.FromResult(true);
    }
}
