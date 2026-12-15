using AppAjuntament.Models;
using AppAjuntament.Models.Base.Rol;
using AppAjuntament.Models.Base.Usuari;
using AppAjuntament.Models.Cursets;
using AppAjuntament.Models.Cursets.Dto;
using AppAjuntament.Services;
using AppAjuntament.Services.Cursets;
using AppAjuntament.Tests.Infraestructura;
using Xunit;
using static AppAjuntament.Tests.Infraestructura.DadesCursets;

namespace AppAjuntament.Tests;

/// <summary>
/// Un curset pot tenir diverses franges horàries (també dues el mateix dia), una data d'inici
/// i una de fi. Les classes del mateix dia són sessions diferents (camp Ordre) i no se'n poden
/// crear fora del període del curset.
/// </summary>
public class CursetsHorarisTests : IDisposable
{
    private sealed class EmailNoop : IEmailService
    {
        public Task<bool> EnviarAsync(EmailEnviamentParams parametres, string destinatari, string assumpte, string cosHtml)
            => Task.FromResult(true);
    }

    private readonly BdProves _bd = new();
    private CursetsSessionsService Sessions() => new(_bd.NouContext(), new EmailNoop());
    private CursetsCatalogService Catalog() => new(_bd.NouContext());
    public void Dispose() => _bd.Dispose();

    // 2026-04-06 és dilluns, 2026-04-07 és dimarts.
    private static readonly DateTime Dilluns = new(2026, 4, 6);
    private static readonly DateTime Dimarts = new(2026, 4, 7);

    private static HorariCursetDto Franja(DayOfWeek dia, string inici, string? fi) => new()
    {
        DiaSetmana = dia,
        HoraInici = TimeSpan.Parse(inici),
        HoraFi = fi is null ? null : TimeSpan.Parse(fi)
    };

    private Curset CursetAmbFranges(params HorariCurset[] franges)
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Dilluns", regidorId: null);
        foreach (var f in franges)
            bd.CursetsHoraris.Add(new HorariCurset { CursetId = curset.Id, DiaSetmana = f.DiaSetmana, HoraInici = f.HoraInici, HoraFi = f.HoraFi });
        bd.SaveChanges();
        return curset;
    }

    private static HorariCurset Fila(DayOfWeek dia, string inici, string fi) =>
        new() { DiaSetmana = dia, HoraInici = TimeSpan.Parse(inici), HoraFi = TimeSpan.Parse(fi) };

    // ==================== Regles i text ====================

    [Fact]
    public void Accepta_dues_franges_el_mateix_dia_en_horaris_diferents()
    {
        var (horaris, error) = HorarisCursets.Normalitza(
            new[] { Franja(DayOfWeek.Monday, "18:00", "19:00"), Franja(DayOfWeek.Monday, "10:00", "11:00") },
            null, null, null);

        Assert.Null(error);
        Assert.Equal(2, horaris.Count);
        Assert.Equal(TimeSpan.Parse("10:00"), horaris[0].HoraInici); // ordenades per hora
    }

    [Fact]
    public void Rebutja_franges_que_s_encavalquen_el_mateix_dia()
    {
        var (_, error) = HorarisCursets.Normalitza(
            new[] { Franja(DayOfWeek.Monday, "10:00", "11:30"), Franja(DayOfWeek.Monday, "11:00", "12:00") },
            null, null, null);

        Assert.NotNull(error);
    }

    [Fact]
    public void Rebutja_una_hora_de_fi_anterior_a_la_d_inici()
    {
        var (_, error) = HorarisCursets.Normalitza(
            new[] { Franja(DayOfWeek.Friday, "11:00", "10:00") }, null, null, null);

        Assert.NotNull(error);
    }

    [Fact]
    public void Sense_llista_fa_servir_els_camps_antics_com_a_unica_franja()
    {
        var (horaris, error) = HorarisCursets.Normalitza(null, DayOfWeek.Tuesday,
            TimeSpan.Parse("17:00"), TimeSpan.Parse("18:00"));

        Assert.Null(error);
        var unica = Assert.Single(horaris);
        Assert.Equal(DayOfWeek.Tuesday, unica.DiaSetmana);
    }

    [Fact]
    public void El_text_agrupa_les_franges_per_dia()
    {
        var text = HorarisCursets.Text(new[]
        {
            Franja(DayOfWeek.Wednesday, "10:00", "11:00"),
            Franja(DayOfWeek.Monday, "18:00", "19:00"),
            Franja(DayOfWeek.Monday, "10:00", "11:00")
        });

        Assert.Equal("Dilluns 10:00–11:00 i 18:00–19:00; Dimecres 10:00–11:00", text);
    }

    [Fact]
    public void El_periode_descriu_inici_fi_o_tots_dos()
    {
        Assert.Equal(" (del 01/10/2026 al 30/06/2027)", HorarisCursets.Periode(new(2026, 10, 1), new(2027, 6, 30)));
        Assert.Equal(" (des del 01/10/2026)", HorarisCursets.Periode(new(2026, 10, 1), null));
        Assert.Equal(" (fins al 30/06/2027)", HorarisCursets.Periode(null, new(2027, 6, 30)));
        Assert.Equal(string.Empty, HorarisCursets.Periode(null, null));
    }

    // ==================== Catàleg ====================

    private int NovaProfessora()
    {
        var bd = _bd.NouContext();
        var rol = new Rol { Nom = "Professora" };
        var usuari = new Usuari { Nom = "Professora Prova", Email = "professora@example.test" };
        bd.Add(rol);
        bd.Add(usuari);
        bd.SaveChanges();
        bd.Add(new UsuariRol { UsuariId = usuari.Id, RolId = rol.Id });
        bd.SaveChanges();
        return usuari.Id;
    }

    [Fact]
    public async Task Desa_les_franges_les_dates_i_copia_la_primera_als_camps_antics()
    {
        var professoraId = NovaProfessora();
        var bd = _bd.NouContext();
        var tipus = new TipusCurset { Nom = "Ioga" };
        bd.TipusCursets.Add(tipus);
        bd.SaveChanges();

        var creat = await Catalog().CrearCursetAsync(new CrearCursetRequest
        {
            Nom = "Dilluns",
            TipusCursetId = tipus.Id,
            ProfessoraId = professoraId,
            Horaris = { Franja(DayOfWeek.Monday, "18:00", "19:00"), Franja(DayOfWeek.Monday, "10:00", "11:00") },
            DataInici = new DateTime(2026, 10, 1, 13, 0, 0),
            DataFi = new DateTime(2027, 6, 30)
        });

        using var comprovacio = _bd.NouContext();
        var curset = comprovacio.Cursets.Single(c => c.Id == creat.Id);
        Assert.Equal(2, comprovacio.CursetsHoraris.Count(h => h.CursetId == creat.Id));
        Assert.Equal(DayOfWeek.Monday, curset.DiaSetmana);
        Assert.Equal(TimeSpan.Parse("10:00"), curset.HoraInici);
        Assert.Equal(new DateTime(2026, 10, 1), curset.DataInici);
        Assert.Equal(new DateTime(2027, 6, 30), curset.DataFi);
    }

    [Fact]
    public async Task Actualitzar_substitueix_les_franges_anteriors()
    {
        var professoraId = NovaProfessora();
        var bd = _bd.NouContext();
        var tipus = new TipusCurset { Nom = "Ioga" };
        bd.TipusCursets.Add(tipus);
        bd.SaveChanges();

        var peticio = new CrearCursetRequest
        {
            Nom = "Grup", TipusCursetId = tipus.Id, ProfessoraId = professoraId,
            Horaris = { Franja(DayOfWeek.Monday, "10:00", "11:00"), Franja(DayOfWeek.Wednesday, "10:00", "11:00") }
        };
        var creat = await Catalog().CrearCursetAsync(peticio);

        peticio.Horaris = new List<HorariCursetDto> { Franja(DayOfWeek.Friday, "09:00", "10:00") };
        await Catalog().ActualitzarCursetAsync(creat.Id, peticio);

        using var comprovacio = _bd.NouContext();
        var franja = Assert.Single(comprovacio.CursetsHoraris.Where(h => h.CursetId == creat.Id).ToList());
        Assert.Equal(DayOfWeek.Friday, franja.DiaSetmana);
    }

    [Fact]
    public async Task Rebutja_una_data_de_fi_anterior_a_la_d_inici()
    {
        var professoraId = NovaProfessora();
        var bd = _bd.NouContext();
        var tipus = new TipusCurset { Nom = "Ioga" };
        bd.TipusCursets.Add(tipus);
        bd.SaveChanges();

        await Assert.ThrowsAsync<ArgumentException>(() => Catalog().CrearCursetAsync(new CrearCursetRequest
        {
            Nom = "Grup", TipusCursetId = tipus.Id, ProfessoraId = professoraId,
            DataInici = new DateTime(2027, 1, 10), DataFi = new DateTime(2027, 1, 9)
        }));
    }

    // ==================== Sessions ====================

    [Fact]
    public async Task Un_dia_amb_dues_franges_crea_dues_llistes_i_no_una_tercera()
    {
        var curset = CursetAmbFranges(Fila(DayOfWeek.Monday, "10:00", "11:00"), Fila(DayOfWeek.Monday, "18:00", "19:00"));
        var servei = Sessions();

        var primera = await servei.CrearLlistesWebAsync(curset.Id, new List<DateTime> { Dilluns }, null);
        Assert.Equal(2, primera.Creades.Count);

        var repetida = await servei.CrearLlistesWebAsync(curset.Id, new List<DateTime> { Dilluns }, null);
        Assert.Empty(repetida.Creades);
        Assert.Single(repetida.JaExistien);

        using var comprovacio = _bd.NouContext();
        var ordres = comprovacio.CursetsSessions.Where(s => s.CursetId == curset.Id)
            .OrderBy(s => s.Ordre).Select(s => s.Ordre).ToList();
        Assert.Equal(new[] { 1, 2 }, ordres);
    }

    [Fact]
    public async Task Un_dia_sense_franja_continua_tenint_una_sola_llista()
    {
        var curset = CursetAmbFranges(Fila(DayOfWeek.Monday, "10:00", "11:00"), Fila(DayOfWeek.Monday, "18:00", "19:00"));

        var resultat = await Sessions().CrearLlistesWebAsync(curset.Id, new List<DateTime> { Dimarts }, null);

        Assert.Single(resultat.Creades);
    }

    [Fact]
    public async Task La_professora_obre_la_segona_classe_del_dia_un_cop_tancada_la_primera()
    {
        var curset = CursetAmbFranges(Fila(DayOfWeek.Monday, "10:00", "11:00"), Fila(DayOfWeek.Monday, "18:00", "19:00"));
        var servei = Sessions();

        var primera = await servei.ObrirSessioAsync(curset.Id, 1, Dilluns);
        // Mentre està oberta, tornar-la a demanar no en crea una altra.
        Assert.Equal(primera.SessioId, (await servei.ObrirSessioAsync(curset.Id, 1, Dilluns)).SessioId);

        await servei.TancarSessioAsync(primera.SessioId, new GuardarAssistenciaRequest());
        var segona = await servei.ObrirSessioAsync(curset.Id, 1, Dilluns);
        Assert.NotEqual(primera.SessioId, segona.SessioId);

        await servei.TancarSessioAsync(segona.SessioId, new GuardarAssistenciaRequest());
        // Ja n'hi ha tantes com franges: no se'n crea una tercera.
        Assert.Equal(segona.SessioId, (await servei.ObrirSessioAsync(curset.Id, 1, Dilluns)).SessioId);
    }

    [Fact]
    public async Task Un_curset_d_una_franja_es_comporta_com_abans()
    {
        var curset = CursetAmbFranges(Fila(DayOfWeek.Monday, "10:00", "11:00"));
        var servei = Sessions();

        var primera = await servei.ObrirSessioAsync(curset.Id, 1, Dilluns);
        await servei.TancarSessioAsync(primera.SessioId, new GuardarAssistenciaRequest());

        Assert.Equal(primera.SessioId, (await servei.ObrirSessioAsync(curset.Id, 1, Dilluns)).SessioId);
    }

    [Fact]
    public async Task No_es_creen_classes_despres_de_la_data_de_fi_ni_abans_de_la_d_inici()
    {
        var bd = _bd.NouContext();
        var curset = Curset(bd, "Trimestral", regidorId: null);
        curset.DataInici = new DateTime(2026, 4, 7);
        curset.DataFi = new DateTime(2026, 4, 7);
        bd.SaveChanges();
        var servei = Sessions();

        var resultat = await servei.CrearLlistesWebAsync(
            curset.Id, new List<DateTime> { Dilluns, Dimarts, new(2026, 4, 8) }, null);

        var creada = Assert.Single(resultat.Creades);
        Assert.Equal(Dimarts, creada.Data);
        Assert.Equal(2, resultat.Errors.Count);

        await Assert.ThrowsAsync<ArgumentException>(() => servei.ObrirSessioAsync(curset.Id, 1, new DateTime(2026, 4, 8)));
    }
}
