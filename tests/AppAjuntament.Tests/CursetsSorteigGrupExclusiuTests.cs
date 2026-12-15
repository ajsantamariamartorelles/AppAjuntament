using AppAjuntament.Models;
using AppAjuntament.Models.Cursets;
using AppAjuntament.Services.Cursets;
using AppAjuntament.Tests.Infraestructura;
using Xunit;
using static AppAjuntament.Tests.Infraestructura.DadesCursets;

namespace AppAjuntament.Tests;

/// <summary>
/// Els cursets d'un mateix grup d'exclusivitat són excloents (p. ex. Pilates dilluns o dimarts): qui obté
/// plaça en un sorteig desapareix de les altres convocatòries del grup. Els cursets sense grup no s'afecten.
/// </summary>
public class CursetsSorteigGrupExclusiuTests : IDisposable
{
    private readonly BdProves _bd = new();
    private CursetsCatalogService Servei() => new(_bd.NouContext());
    public void Dispose() => _bd.Dispose();

    private static GrupExclusiu Grup(GestorSubvencionsContext bd, string nom = "Pilates 2026-27")
    {
        var grup = new GrupExclusiu { Nom = nom };
        bd.CursetsGrupsExclusius.Add(grup);
        bd.SaveChanges();
        return grup;
    }

    private static Curset CursetAmbPlaces(GestorSubvencionsContext bd, string nom, int? places, GrupExclusiu? grup,
        bool actiu = true, DateTime? dataFi = null)
    {
        var tipus = bd.TipusCursets.FirstOrDefault(t => t.Nom == "Pilates") ?? new TipusCurset { Nom = "Pilates" };
        var curset = new Curset
        {
            Nom = nom, TipusCurset = tipus, MaxPlaces = places,
            GrupExclusiuId = grup?.Id, Actiu = actiu, DataFi = dataFi
        };
        bd.Cursets.Add(curset);
        bd.SaveChanges();
        return curset;
    }

    private static void Sollicita(GestorSubvencionsContext bd, Curset curset, Alumne alumne, int dies = 0)
    {
        bd.AlumnesCursets.Add(new AlumneCurset
        {
            CursetId = curset.Id,
            AlumneId = alumne.Id,
            Estat = EstatInscripcio.Sollicitada,
            DataSollicitud = DateTime.Today.AddDays(-dies)
        });
        bd.SaveChanges();
    }

    private EstatInscripcio Estat(int cursetId, int alumneId)
    {
        using var bd = _bd.NouContext();
        return bd.AlumnesCursets.Single(a => a.CursetId == cursetId && a.AlumneId == alumneId).Estat;
    }

    [Fact]
    public async Task Qui_obte_placa_el_dilluns_es_retira_de_les_sollicituds_del_dimarts()
    {
        var bd = _bd.NouContext();
        var grup = Grup(bd);
        var dilluns = CursetAmbPlaces(bd, "Dilluns", places: 10, grup);
        var dimarts = CursetAmbPlaces(bd, "Dimarts", places: 10, grup);
        var anna = Alumne(bd, "Anna");
        Sollicita(bd, dilluns, anna);
        Sollicita(bd, dimarts, anna);

        var res = await Servei().FerSorteigAsync(dilluns.Id);

        Assert.Equal(1, res.NRetiradesAltresCursets);
        Assert.Equal(EstatInscripcio.Admesa, Estat(dilluns.Id, anna.Id));
        Assert.Equal(EstatInscripcio.Rebutjada, Estat(dimarts.Id, anna.Id));
    }

    [Fact]
    public async Task Qui_ja_te_placa_en_un_curset_no_entra_al_sorteig_d_un_altre_del_mateix_grup()
    {
        var bd = _bd.NouContext();
        var grup = Grup(bd);
        var dilluns = CursetAmbPlaces(bd, "Dilluns", places: 10, grup);
        var dimarts = CursetAmbPlaces(bd, "Dimarts", places: 10, grup);
        var anna = Alumne(bd, "Anna");
        var berta = Alumne(bd, "Berta");
        Inscripcio(bd, dilluns, anna, EstatInscripcio.Admesa);
        Sollicita(bd, dimarts, anna);
        Sollicita(bd, dimarts, berta);

        var res = await Servei().FerSorteigAsync(dimarts.Id);

        Assert.Single(res.Retirats);
        Assert.Equal(1, res.NAdmesos);
        Assert.Equal(EstatInscripcio.Rebutjada, Estat(dimarts.Id, anna.Id));
        Assert.Equal(EstatInscripcio.Admesa, Estat(dimarts.Id, berta.Id));
        Assert.Equal(EstatInscripcio.Admesa, Estat(dilluns.Id, anna.Id));
    }

    [Fact]
    public async Task Cursets_sense_grup_o_de_grups_diferents_no_s_afecten()
    {
        var bd = _bd.NouContext();
        var pilates = CursetAmbPlaces(bd, "Dilluns", places: 10, Grup(bd, "Pilates 2026-27"));
        var zumba = CursetAmbPlaces(bd, "Dimarts", places: 10, Grup(bd, "Zumba 2026-27"));
        var sense = CursetAmbPlaces(bd, "Dimecres", places: 10, grup: null);
        var anna = Alumne(bd, "Anna");
        Sollicita(bd, pilates, anna);
        Sollicita(bd, zumba, anna);
        Sollicita(bd, sense, anna);

        var res = await Servei().FerSorteigAsync(pilates.Id);

        Assert.Equal(0, res.NRetiradesAltresCursets);
        Assert.Equal(EstatInscripcio.Sollicitada, Estat(zumba.Id, anna.Id));
        Assert.Equal(EstatInscripcio.Sollicitada, Estat(sense.Id, anna.Id));
    }

    [Fact]
    public async Task Qui_queda_a_la_llista_d_espera_del_dilluns_continua_al_sorteig_del_dimarts()
    {
        var bd = _bd.NouContext();
        var grup = Grup(bd);
        var dilluns = CursetAmbPlaces(bd, "Dilluns", places: 1, grup);
        var dimarts = CursetAmbPlaces(bd, "Dimarts", places: 10, grup);
        var anna = Alumne(bd, "Anna");
        var berta = Alumne(bd, "Berta");
        foreach (var a in new[] { anna, berta })
        {
            Sollicita(bd, dilluns, a);
            Sollicita(bd, dimarts, a);
        }

        await Servei().FerSorteigAsync(dilluns.Id);

        // Només una ha entrat el dilluns; l'altra, a l'espera, continua demanant el dimarts.
        var admesa = new[] { anna, berta }.Single(a => Estat(dilluns.Id, a.Id) == EstatInscripcio.Admesa);
        var enEspera = new[] { anna, berta }.Single(a => a.Id != admesa.Id);
        Assert.Equal(EstatInscripcio.LlistaEspera, Estat(dilluns.Id, enEspera.Id));
        Assert.Equal(EstatInscripcio.Rebutjada, Estat(dimarts.Id, admesa.Id));
        Assert.Equal(EstatInscripcio.Sollicitada, Estat(dimarts.Id, enEspera.Id));
    }

    [Fact]
    public async Task Qui_entra_el_dimarts_surt_de_la_llista_d_espera_del_dilluns_i_es_renumera()
    {
        var bd = _bd.NouContext();
        var grup = Grup(bd);
        var dilluns = CursetAmbPlaces(bd, "Dilluns", places: 1, grup);
        var dimarts = CursetAmbPlaces(bd, "Dimarts", places: 10, grup);
        var plena = Alumne(bd, "Plena");
        var anna = Alumne(bd, "Anna");
        var berta = Alumne(bd, "Berta");
        Inscripcio(bd, dilluns, plena, EstatInscripcio.Admesa);
        Inscripcio(bd, dilluns, anna, EstatInscripcio.LlistaEspera, ordreLlistaEspera: 1);
        Inscripcio(bd, dilluns, berta, EstatInscripcio.LlistaEspera, ordreLlistaEspera: 2);
        Sollicita(bd, dimarts, anna);

        await Servei().FerSorteigAsync(dimarts.Id);

        using var comprovacio = _bd.NouContext();
        Assert.Equal(EstatInscripcio.Rebutjada, Estat(dilluns.Id, anna.Id));
        var bertaDilluns = comprovacio.AlumnesCursets.Single(a => a.CursetId == dilluns.Id && a.AlumneId == berta.Id);
        Assert.Equal(1, bertaDilluns.OrdreLlistaEspera);
    }

    [Fact]
    public async Task Si_totes_les_sollicituds_ja_tenen_placa_en_un_altre_curset_del_grup_es_retiren_i_avisa()
    {
        var bd = _bd.NouContext();
        var grup = Grup(bd);
        var dilluns = CursetAmbPlaces(bd, "Dilluns", places: 10, grup);
        var dimarts = CursetAmbPlaces(bd, "Dimarts", places: 10, grup);
        var anna = Alumne(bd, "Anna");
        Inscripcio(bd, dilluns, anna, EstatInscripcio.Admesa);
        Sollicita(bd, dimarts, anna);

        await Assert.ThrowsAsync<ArgumentException>(() => Servei().FerSorteigAsync(dimarts.Id));

        Assert.Equal(EstatInscripcio.Rebutjada, Estat(dimarts.Id, anna.Id));
    }

    [Fact]
    public async Task L_admissio_manual_tambe_retira_les_altres_sollicituds_del_grup()
    {
        var bd = _bd.NouContext();
        var grup = Grup(bd);
        var dilluns = CursetAmbPlaces(bd, "Dilluns", places: 10, grup);
        var dimarts = CursetAmbPlaces(bd, "Dimarts", places: 10, grup);
        var anna = Alumne(bd, "Anna");
        Sollicita(bd, dimarts, anna);

        await Servei().AfegirInscripcioAsync(anna.Id, dilluns.Id);

        Assert.Equal(EstatInscripcio.Admesa, Estat(dilluns.Id, anna.Id));
        Assert.Equal(EstatInscripcio.Rebutjada, Estat(dimarts.Id, anna.Id));
    }

    [Fact]
    public async Task Un_curset_inactiu_o_ja_acabat_del_grup_no_bloqueja_el_sorteig()
    {
        var bd = _bd.NouContext();
        var grup = Grup(bd);
        var antic = CursetAmbPlaces(bd, "Curs passat", places: 10, grup, dataFi: DateTime.Today.AddDays(-30));
        var baixa = CursetAmbPlaces(bd, "De baixa", places: 10, grup, actiu: false);
        var actual = CursetAmbPlaces(bd, "Dimarts", places: 10, grup);
        var anna = Alumne(bd, "Anna");
        var berta = Alumne(bd, "Berta");
        Inscripcio(bd, antic, anna, EstatInscripcio.Admesa);
        Inscripcio(bd, baixa, berta, EstatInscripcio.Admesa);
        Sollicita(bd, actual, anna);
        Sollicita(bd, actual, berta);

        var res = await Servei().FerSorteigAsync(actual.Id);

        Assert.Empty(res.Retirats);
        Assert.Equal(2, res.NAdmesos);
    }

    [Theory]
    [InlineData("pilates 2026-27")]
    [InlineData("  Pilates   2026-27 ")]
    [InlineData("PILATES 2026-27")]
    public async Task No_es_pot_crear_un_grup_repetit_amb_una_variant_d_escriptura(string variant)
    {
        await Servei().CrearGrupExclusiuAsync("Pilates 2026-27");

        await Assert.ThrowsAsync<ArgumentException>(() => Servei().CrearGrupExclusiuAsync(variant));
    }

    [Fact]
    public async Task Un_nom_de_grup_buit_es_rebutja_i_els_espais_es_netegen()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Servei().CrearGrupExclusiuAsync("   "));

        var grup = await Servei().CrearGrupExclusiuAsync("  Ioga   2026-27 ");
        Assert.Equal("Ioga 2026-27", grup.Nom);
    }

    [Fact]
    public async Task El_llistat_public_diu_amb_quins_cursos_es_excloent()
    {
        var bd = _bd.NouContext();
        var grup = Grup(bd);
        var dilluns = CursetAmbPlaces(bd, "Dilluns", places: 10, grup);
        var dimarts = CursetAmbPlaces(bd, "Dimarts", places: 10, grup);
        var lliure = CursetAmbPlaces(bd, "Dimecres", places: 10, grup: null);

        var publics = await Servei().GetCursetsPublicsAsync();

        Assert.Equal(new[] { "Pilates - Dimarts" }, publics.Single(p => p.Id == dilluns.Id).ExclusiuAmb);
        Assert.Equal(new[] { "Pilates - Dilluns" }, publics.Single(p => p.Id == dimarts.Id).ExclusiuAmb);
        Assert.Empty(publics.Single(p => p.Id == lliure.Id).ExclusiuAmb);
    }
}
