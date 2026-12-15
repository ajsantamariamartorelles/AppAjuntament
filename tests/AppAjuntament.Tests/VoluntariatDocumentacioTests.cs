using System.Text;
using AppAjuntament.Controllers;
using AppAjuntament.Models.Tercers;
using AppAjuntament.Models.Voluntariat;
using AppAjuntament.Models.Voluntariat.Dto;
using AppAjuntament.Services;
using Xunit;

namespace AppAjuntament.Tests;

public class VoluntariatDocumentacioTests
{
    // ---------- Regla: la documentació només es demana per passar a Actiu ----------

    [Theory]
    //          estat nou        inicial      autoritzada  falten docs  no es pot activar
    [InlineData("Candidat", null, false, true, false)]       // es pot crear com a candidat sense res
    [InlineData("En procés", null, false, true, false)]
    [InlineData("Suspès temporalment", "Actiu", false, true, false)]
    [InlineData("Actiu", null, false, true, true)]           // nou i directament Actiu, sense documents: no
    [InlineData("Actiu", "Candidat", false, true, true)]
    [InlineData("Actiu", "Candidat", true, true, true)]      // autoritzada però falten documents: no (ja no pot ser rebuda)
    [InlineData("Actiu", "Candidat", false, false, true)]    // documents pujats però sense confirmar l'autorització: no
    [InlineData("Actiu", "Candidat", true, false, false)]    // documents pujats i autorització confirmada: sí
    [InlineData("Actiu", null, true, false, false)]
    [InlineData("Actiu", "Actiu", false, true, false)]       // ja ho era: desar-lo no demana res de nou
    [InlineData("actiu ", "Candidat", false, true, true)]    // el nom no distingeix majúscules ni espais
    [InlineData(null, null, false, true, false)]
    public void Per_passar_a_actiu_cal_tenir_els_documents_i_l_autoritzacio(string? nou, string? inicial, bool signada, bool docsPendents, bool falta)
    {
        Assert.Equal(falta, ReglesVoluntariat.FaltaDocumentacioPerActivar(nou, inicial, signada, docsPendents));
    }

    [Theory]
    [InlineData(true, false, true)]     // marcat i sense documents pendents: rebut
    [InlineData(true, true, false)]     // marcat però falten documents: no pot ser rebut
    [InlineData(false, false, false)]   // sense marcar: no rebut
    [InlineData(false, true, false)]
    public void La_documentacio_no_pot_estar_rebuda_si_en_falta_alguna(bool marcat, bool docsPendents, bool esperat)
    {
        Assert.Equal(esperat, ReglesVoluntariat.EsRebuda(marcat, docsPendents));
    }

    [Fact]
    public void El_missatge_explica_que_fer_sense_demanar_res_tecnic()
    {
        Assert.Contains("estat Actiu", ReglesVoluntariat.MissatgeFaltaDocumentacio);
        Assert.Contains("documents obligatoris", ReglesVoluntariat.MissatgeFaltaDocumentacio);
        Assert.Contains("Candidat", ReglesVoluntariat.MissatgeFaltaDocumentacio);
    }

    [Fact]
    public void Els_noms_que_identifiquen_els_voluntaris_de_gats_i_l_estat_actiu_coincideixen_amb_les_dades_de_base()
    {
        // db/schema.sql: subàmbit «Colònies felines» i estat «Actiu».
        var esquema = File.ReadAllText(LocalitzaEsquema());
        Assert.Contains($"'{ReglesVoluntariat.NomSubambitColoniesFelines}'", esquema);
        Assert.Contains($"'{ReglesVoluntariat.NomEstatActiu}'", esquema);
    }

    [Fact]
    public void L_esquema_porta_les_dades_que_omplen_els_desplegables_de_documents()
    {
        // Sense aquestes files, «Adjuntar document» no ofereix cap tipus de document (taules creades però buides).
        var esquema = File.ReadAllText(LocalitzaEsquema());

        Assert.Contains("INSERT IGNORE INTO `aux_tramit`", esquema);
        Assert.Contains("INSERT IGNORE INTO `aux_tipusdocument`", esquema);
        Assert.Contains("INSERT IGNORE INTO `rel_tramittipusdocument`", esquema);
        foreach (var tramit in new[] { "TERCER_ALTA", "VOLUNTARI_ALTA", "ARMA_INSPECCIO" })
            Assert.Contains($"'{tramit}'", esquema);
        // El de voluntaris demana l'acord (obligatori) i admet altra documentació.
        Assert.Contains("t.`Codi` = 'VOLUNTARI_ALTA' AND d.`Nom` = 'Acord de voluntariat'", esquema);
        Assert.Contains("t.`Codi` = 'VOLUNTARI_ALTA' AND d.`Nom` = 'Altra documentació'", esquema);
        // I els voluntaris de colònies felines poden adjuntar-hi la sol·licitud signada.
        Assert.Contains("('Acord colònies felines', NULL, 1)", esquema);
        Assert.Contains("t.`Codi` = 'VOLUNTARI_ALTA' AND d.`Nom` = 'Acord colònies felines'", esquema);
    }

    private static string LocalitzaEsquema()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (carpeta != null && !File.Exists(Path.Combine(carpeta.FullName, "db", "schema.sql"))) carpeta = carpeta.Parent;
        return Path.Combine(carpeta?.FullName ?? throw new FileNotFoundException("No es troba db/schema.sql"), "db", "schema.sql");
    }

    // ---------- Sol·licitud de persona cuidadora (PDF) ----------

    private static DadesSolicitudCuidadora Dades() => new(
        NomComplet: "Maria Exemple Prova", Dni: "00000000T", Adreca: "Carrer d'Exemple, 1", CodiPostal: "08106",
        Municipi: "Santa Maria de Martorelles", Provincia: null, Email: "maria@exemple.cat", Telefon: "600000000");

    [Fact]
    public void La_sollicitud_es_genera_com_un_pdf_de_tres_pagines()
    {
        var pdf = SolicitudCuidadoraPdf.Genera(Dades());

        Assert.True(pdf.Length > 10_000);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        Assert.Contains("/Count 3", Encoding.Latin1.GetString(pdf));

        // Per revisar el full a ull (posició de les dades a les caselles) cal definir SOLICITUD_PDF_SORTIDA.
        var sortida = Environment.GetEnvironmentVariable("SOLICITUD_PDF_SORTIDA");
        if (!string.IsNullOrEmpty(sortida)) File.WriteAllBytes(sortida, pdf);
    }

    [Fact]
    public void La_sollicitud_es_genera_tambe_sense_dades_i_amb_dades_molt_llargues()
    {
        var buida = SolicitudCuidadoraPdf.Genera(new DadesSolicitudCuidadora(null, null, null, null, null, null, null, null));
        Assert.Equal("%PDF", Encoding.ASCII.GetString(buida, 0, 4));

        var llarga = new string('x', 400);
        var llargues = SolicitudCuidadoraPdf.Genera(new DadesSolicitudCuidadora(llarga, llarga, llarga, llarga, llarga, llarga, llarga, llarga));
        Assert.Equal("%PDF", Encoding.ASCII.GetString(llargues, 0, 4));
    }

    [Fact]
    public void El_servei_omple_la_sollicitud_amb_les_dades_de_la_persona_del_voluntari()
    {
        var voluntari = new Voluntari
        {
            Id = 7,
            Tercer = new Tercer { Nom = "Maria", Cognoms = "Exemple Prova", DNI = "00000000T", Poblacio = "Santa Maria de Martorelles" }
        };

        var pdf = new PdfService(null!).GenerateFilledVolunteerForm(voluntari);

        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
    }

    // ---------- Acord d'incorporació (PDF, per a qualsevol voluntari) ----------

    private static Voluntari VoluntariDeProva() => new()
    {
        Id = 3,
        Disponibilitat = "Dissabtes al matí",
        Tercer = new Tercer
        {
            Nom = "Maria", Cognoms = "Exemple Prova", DNI = "00000000T", DataNaixement = new DateTime(1980, 3, 7),
            Telefon = "600000000", Email = "maria@exemple.cat", Adreca = "Carrer d'Exemple, 1", CodiPostal = "08106", Poblacio = "Santa Maria de Martorelles"
        },
        VoluntarisAmbits = new List<VoluntariAmbit>
        {
            new() { AmbitVoluntari = new AmbitVoluntari { Nom = "Àmbit ambiental" }, SubambitVoluntari = new SubambitVoluntari { Nom = "Colònies felines" } },
            new() { AmbitVoluntari = new AmbitVoluntari { Nom = "Àmbit ambiental" } },
            new() { AmbitVoluntari = new AmbitVoluntari { Nom = "Àmbit social" } },
        }
    };

    [Fact]
    public void L_acord_s_omple_amb_les_dades_de_la_persona_i_de_l_activitat()
    {
        var dades = PdfService.DadesAcord(VoluntariDeProva());

        Assert.Equal("Maria Exemple Prova", dades.NomComplet);
        Assert.Equal("00000000T", dades.Dni);
        Assert.Equal("07/03/1980", dades.DataNaixement);
        Assert.Equal("600000000", dades.Telefon);
        Assert.Equal("maria@exemple.cat", dades.Email);
        Assert.Equal("Carrer d'Exemple, 1, 08106 Santa Maria de Martorelles", dades.Adreca);
        Assert.Equal("Ambiental, Social", dades.Ambits);          // en la forma de l'acord i sense repetits
        Assert.Equal("Colònies felines", dades.Activitat);
        Assert.Equal("Dissabtes al matí", dades.Horari);
    }

    [Fact]
    public void Una_dada_que_no_es_te_queda_en_blanc_a_l_acord()
    {
        var dades = PdfService.DadesAcord(new Voluntari { Id = 1 });

        Assert.Null(dades.NomComplet);
        Assert.Null(dades.DataNaixement);
        Assert.Null(dades.Adreca);
        Assert.Null(dades.Ambits);
        Assert.Null(dades.Activitat);
        Assert.Null(dades.Horari);
    }

    [Theory]
    [InlineData("Àmbit social", "Social")]
    [InlineData("àmbit cultural", "Cultural")]
    [InlineData("Àmbit  ", "Àmbit")]
    [InlineData("Altres", "Altres")]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void L_ambit_es_mostra_en_la_forma_curta_de_l_acord(string? nom, string? esperat)
    {
        Assert.Equal(esperat, PdfService.NomAmbitCurt(nom));
    }

    [Fact]
    public void L_adreca_s_escriu_sense_comes_ni_espais_sobrants_quan_falten_parts()
    {
        Assert.Equal("Carrer d'Exemple, 1", PdfService.AdrecaCompleta(new Tercer { Adreca = " Carrer d'Exemple, 1 " }));
        Assert.Equal("08106 Santa Maria de Martorelles", PdfService.AdrecaCompleta(new Tercer { CodiPostal = "08106", Poblacio = "Santa Maria de Martorelles" }));
        Assert.Equal("Santa Maria de Martorelles", PdfService.AdrecaCompleta(new Tercer { Poblacio = "Santa Maria de Martorelles" }));
        Assert.Null(PdfService.AdrecaCompleta(new Tercer()));
        Assert.Null(PdfService.AdrecaCompleta(null));
    }

    [Fact]
    public void L_acord_es_genera_com_un_pdf_d_una_pagina()
    {
        var pdf = new PdfService(null!).GenerateVolunteerAgreement(VoluntariDeProva());

        Assert.True(pdf.Length > 10_000);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        Assert.Contains("/Count 1", Encoding.Latin1.GetString(pdf));

        // Per revisar el full a ull cal definir ACORD_PDF_SORTIDA.
        var sortida = Environment.GetEnvironmentVariable("ACORD_PDF_SORTIDA");
        if (!string.IsNullOrEmpty(sortida)) File.WriteAllBytes(sortida, pdf);
    }

    [Fact]
    public void L_acord_es_genera_tambe_per_a_un_voluntari_sense_dades_i_amb_dades_molt_llargues()
    {
        var servei = new PdfService(null!);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(servei.GenerateVolunteerAgreement(new Voluntari { Id = 1 }), 0, 4));

        var llarga = new string('x', 500);
        var voluntari = new Voluntari
        {
            Id = 2, Disponibilitat = llarga,
            Tercer = new Tercer { Nom = llarga, Cognoms = llarga, DNI = llarga, Email = llarga, Telefon = llarga, Adreca = llarga, Poblacio = llarga }
        };
        Assert.Equal("%PDF", Encoding.ASCII.GetString(servei.GenerateVolunteerAgreement(voluntari), 0, 4));
    }

    [Fact]
    public void El_nom_del_fitxer_porta_el_prefix_del_document()
    {
        var voluntari = new Voluntari { Id = 7, Tercer = new Tercer { Nom = "Maria", Cognoms = "Exemple" } };

        Assert.Equal("Acord_incorporacio_voluntari_Maria_Exemple.pdf", PdfController.NomFitxer(voluntari, "Acord_incorporacio_voluntari"));
    }

    [Fact]
    public void El_nom_del_fitxer_no_porta_caracters_conflictius()
    {
        var voluntari = new Voluntari { Id = 7, Tercer = new Tercer { Nom = "Maria Àngels", Cognoms = "d'Exemple/Prova" } };
        Assert.Equal("Solicitud_persona_cuidadora_Maria_Àngels_d_Exemple_Prova.pdf", PdfController.NomFitxer(voluntari));

        Assert.Equal("Solicitud_persona_cuidadora_voluntari_7.pdf", PdfController.NomFitxer(new Voluntari { Id = 7 }));
        Assert.Equal("Solicitud_persona_cuidadora_9.pdf", PdfController.NomFitxer(new Voluntari { Id = 9, Tercer = new Tercer { Nom = "///" } }));
    }
}
