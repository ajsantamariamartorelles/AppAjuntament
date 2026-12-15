using AppAjuntament.Models.Api;
using Xunit;

namespace AppAjuntament.Tests;

public class SeuEResumsTests
{
    private static readonly DateOnly Avui = new(2026, 11, 5);

    private static Dictionary<string, object> R(params (string Camp, string Valor)[] camps) =>
        camps.ToDictionary(c => c.Camp, c => (object)c.Valor);

    private static ConjuntSeuE Conjunt(int apiId) => SeuECataleg.Conjunt(apiId)!;

    private static ResumSeuE? Resum(int apiId, List<Dictionary<string, object>> files, int? total = null) =>
        SeuEResums.Construeix(Conjunt(apiId), files, total ?? files.Count, Avui);

    // ---------- Pressupost ----------

    [Fact]
    public void El_pressupost_diu_quant_s_ingressa_i_quant_es_gasta_i_si_esta_equilibrat()
    {
        var resum = Resum(23, new()
        {
            R(("ANY_EXERCICI", "2026"), ("TIPUS_PARTIDA", "I"), ("DESCRIPCIO", "Impostos directes"), ("IMPORT", "600000")),
            R(("ANY_EXERCICI", "2026"), ("TIPUS_PARTIDA", "I"), ("DESCRIPCIO", "Taxes"), ("IMPORT", "400000")),
            R(("ANY_EXERCICI", "2026"), ("TIPUS_PARTIDA", "D"), ("DESCRIPCIO", "Despeses de personal"), ("IMPORT", "700000")),
            R(("ANY_EXERCICI", "2026"), ("TIPUS_PARTIDA", "D"), ("DESCRIPCIO", "Béns i serveis"), ("IMPORT", "300000")),
        });

        Assert.NotNull(resum);
        Assert.Contains("El 2026 l'Ajuntament preveu ingressar " + SeuEResums.Euros(1_000_000m), resum.Frase);
        Assert.Contains("gastar " + SeuEResums.Euros(1_000_000m), resum.Frase);
        Assert.Contains("equilibrat", resum.Frase);
        Assert.Equal("barresH", resum.Grafic!.Tipus);
        Assert.True(resum.Grafic.Apilat);
        Assert.Equal(4, resum.Grafic.Etiquetes.Count);
        // Cada barra pertany a una sola sèrie: ingressos o despeses.
        Assert.Equal(new double?[] { 600000, 400000, null, null }, resum.Grafic.Series[0].Valors);
        Assert.Equal(new double?[] { null, null, 700000, 300000 }, resum.Grafic.Series[1].Valors);
    }

    [Fact]
    public void El_pressupost_diu_quin_costat_pesa_mes_quan_no_quadra()
    {
        var resum = Resum(23, new()
        {
            R(("ANY_EXERCICI", "2026"), ("TIPUS_PARTIDA", "I"), ("DESCRIPCIO", "Taxes"), ("IMPORT", "900000")),
            R(("ANY_EXERCICI", "2026"), ("TIPUS_PARTIDA", "D"), ("DESCRIPCIO", "Personal"), ("IMPORT", "1000000")),
        });

        Assert.Contains("gastar " + SeuEResums.Euros(100_000m) + " més del que ingressarà", resum!.Frase);
    }

    // ---------- Deute ----------

    [Fact]
    public void Sense_deute_diu_que_no_es_deu_res_i_quants_anys_fa()
    {
        var files = Enumerable.Range(2016, 10).Reverse().Select(any => R(("ANY", any.ToString()), ("DEUTE_VIU", "0"))).ToList();

        var resum = Resum(37, files);

        Assert.Equal("A finals del 2025 l'Ajuntament no deu res als bancs, i fa 10 anys seguits que és així.", resum!.Frase);
        Assert.Equal(TintSeuE.Bo, resum.Tint);
        Assert.Null(resum.Grafic); // un gràfic de zeros no explica res
    }

    [Fact]
    public void Amb_deute_compara_amb_l_any_anterior_i_dibuixa_l_evolucio_en_ordre_cronologic()
    {
        var resum = Resum(37, new()
        {
            R(("ANY", "2025"), ("DEUTE_VIU", "80000")),
            R(("ANY", "2024"), ("DEUTE_VIU", "100000")),
        });

        Assert.Contains("deu " + SeuEResums.Euros(80_000m) + " als bancs", resum!.Frase);
        Assert.Contains(SeuEResums.Euros(20_000m) + " menys que el 2024", resum.Frase);
        Assert.Equal(TintSeuE.Bo, resum.Tint);
        Assert.Equal(new[] { "2024", "2025" }, resum.Grafic!.Etiquetes);
    }

    [Fact]
    public void Si_el_deute_puja_la_frase_demana_atencio()
    {
        var resum = Resum(37, new()
        {
            R(("ANY", "2025"), ("DEUTE_VIU", "150000")),
            R(("ANY", "2024"), ("DEUTE_VIU", "100000")),
        });

        Assert.Equal(TintSeuE.Atencio, resum!.Tint);
        Assert.Contains("més que el 2024", resum.Frase);
    }

    // ---------- Balanç ----------

    [Fact]
    public void El_balanc_positiu_es_superavit_i_avisa_dels_anys_sense_dades()
    {
        var resum = Resum(38, new()
        {
            R(("ANY", "2024"), ("COMPLIMENT_OBJECTIUS", "Desconegut")),
            R(("ANY", "2023"), ("COMPLIMENT_OBJECTIUS", "Capacitat de finançament"), ("IMPORT_BALANC_NO_FINANCER", "30672")),
            R(("ANY", "2022"), ("COMPLIMENT_OBJECTIUS", "Necessitat de finançament"), ("IMPORT_BALANC_NO_FINANCER", "-46848")),
        });

        Assert.Contains("El 2023 l'Ajuntament va ingressar " + SeuEResums.Euros(30_672m) + " més del que va gastar", resum!.Frase);
        Assert.Contains("superàvit", resum.Frase);
        Assert.Contains("El 2024 encara no té dades.", resum.Frase);
        Assert.Equal(TintSeuE.Bo, resum.Tint);
        // El gràfic va de més antic a més nou i pinta de vermell els anys amb dèficit.
        Assert.Equal(new[] { "2022", "2023" }, resum.Grafic!.Etiquetes);
        Assert.Equal(new[] { "#dc3545", "#198754" }, resum.Grafic.Series[0].Colors);
    }

    [Fact]
    public void El_balanc_negatiu_es_deficit()
    {
        var resum = Resum(38, new() { R(("ANY", "2022"), ("IMPORT_BALANC_NO_FINANCER", "-46848")) });

        Assert.Contains("va gastar " + SeuEResums.Euros(46_848m) + " més del que va ingressar", resum!.Frase);
        Assert.Contains("dèficit", resum.Frase);
        Assert.Equal(TintSeuE.Dolent, resum.Tint);
    }

    [Fact]
    public void Sense_cap_balanc_no_hi_ha_resum()
    {
        Assert.Null(Resum(38, new() { R(("ANY", "2024"), ("COMPLIMENT_OBJECTIUS", "Desconegut")) }));
    }

    // ---------- Període mitjà de pagament ----------

    [Theory]
    [InlineData("26", TintSeuE.Bo, "ho compleix")]
    [InlineData("30", TintSeuE.Bo, "ho compleix")]
    [InlineData("45", TintSeuE.Dolent, "ho supera")]
    public void El_pagament_es_compara_amb_el_maxim_legal_de_30_dies(string dies, TintSeuE tint, string veredicte)
    {
        var resum = Resum(34, new()
        {
            R(("DATA_ACTUALITZACIO", "2026-06-01T00:00:00"), ("PERIODE_MIG_PAGAMENT", dies)),
            R(("DATA_ACTUALITZACIO", "2025-09-01T00:00:00"), ("PERIODE_MIG_PAGAMENT", "5")),
        });

        Assert.Contains($"triga de mitjana {dies} dies", resum!.Frase);
        Assert.Contains(veredicte, resum.Frase);
        Assert.Contains("Dades de 06/2026", resum.Frase);
        Assert.Equal(tint, resum.Tint);
        Assert.Equal(SeuEResums.MaximLegalPagament, resum.Grafic!.Limit);
        Assert.Equal(new[] { "09/2025", "06/2026" }, resum.Grafic.Etiquetes);
    }

    [Fact]
    public void Un_pagament_negatiu_s_explica_sense_dir_que_triga_dies_negatius()
    {
        var resum = Resum(34, new() { R(("DATA_ACTUALITZACIO", "2026-06-01T00:00:00"), ("PERIODE_MIG_PAGAMENT", "-4")) });

        Assert.Contains("negatiu", resum!.Frase);
        Assert.DoesNotContain("triga", resum.Frase);
        Assert.Equal(TintSeuE.Bo, resum.Tint);
    }

    // ---------- Cost dels serveis ----------

    [Fact]
    public void El_cost_dels_serveis_ignora_els_zeros_tradueix_els_noms_i_diu_el_que_mes_costa()
    {
        var resum = Resum(27, new()
        {
            R(("ANY", "2024"), ("DESCRIPCIO_SERVEI", "Pavimentación de las vías públicas"), ("COST_EFECTIU", "75")),
            R(("ANY", "2024"), ("DESCRIPCIO_SERVEI", "Alumbrado público"), ("COST_EFECTIU", "25")),
            R(("ANY", "2024"), ("DESCRIPCIO_SERVEI", "Biblioteca pública"), ("COST_EFECTIU", "0")),
        });

        Assert.Contains("El 2024 l'Ajuntament va gastar " + SeuEResums.Euros(100m) + " a mantenir 2 serveis municipals", resum!.Frase);
        Assert.Contains("pavimentació de les vies públiques: " + SeuEResums.Euros(75m) + ", un 75% del total", resum.Frase);
        Assert.Equal(new[] { "Pavimentació de les vies públiques", "Enllumenat públic" }, resum.Grafic!.Etiquetes);
    }

    [Fact]
    public void El_cost_d_un_subservei_no_se_suma_si_ja_esta_dins_el_servei_que_el_conte()
    {
        var resum = Resum(27, new()
        {
            R(("ANY", "2024"), ("DESCRIPCIO_SERVEI", "Medio ambiente urbano"), ("COST_EFECTIU", "100")),
            R(("ANY", "2024"), ("DESCRIPCIO_SERVEI", "Medio ambiente urbano: Parques y jardines públicos"), ("COST_EFECTIU", "40")),
            R(("ANY", "2024"), ("DESCRIPCIO_SERVEI", "Alcantarillado"), ("COST_EFECTIU", "50")),
        });

        Assert.Contains(SeuEResums.Euros(150m), resum!.Frase);
        Assert.Equal(2, resum.Grafic!.Etiquetes.Count);
    }

    [Fact]
    public void Sense_cap_cost_la_frase_ho_diu_i_no_hi_ha_grafic()
    {
        var resum = Resum(27, new() { R(("ANY", "2024"), ("DESCRIPCIO_SERVEI", "Cementerio"), ("COST_EFECTIU", "0")) });

        Assert.Contains("cap servei municipal té cost registrat", resum!.Frase);
        Assert.Null(resum.Grafic);
    }

    // ---------- Recaptació ----------

    [Theory]
    [InlineData(25, "preveu recaptar")]
    [InlineData(20, "va recaptar")]
    public void La_recaptacio_diu_si_es_previsio_o_realitat_i_quin_impost_aporta_mes(int apiId, string verb)
    {
        var resum = Resum(apiId, new()
        {
            R(("ANY", "2026"), ("DESC_ESTRUCTURA", "Impost sobre béns immobles"), ("IMPORT", "300000"), ("EUROS_HABITANT", "300")),
            R(("ANY", "2026"), ("DESC_ESTRUCTURA", "Preus públics"), ("IMPORT", "100000"), ("EUROS_HABITANT", "100")),
        });

        Assert.Contains(verb + " " + SeuEResums.Euros(400_000m), resum!.Frase);
        Assert.Contains("uns " + SeuEResums.Euros(400m) + " per habitant", resum.Frase);
        Assert.Contains("«Impost sobre béns immobles»", resum.Frase);
        Assert.Equal("Impost sobre béns immobles", resum.Grafic!.Etiquetes[0]);
    }

    // ---------- Feina, plens, contractes ----------

    [Fact]
    public void Les_ofertes_obertes_es_compten_pel_termini_de_presentacio()
    {
        var resum = Resum(5, new()
        {
            R(("RESUM", "Oferta A"), ("DATA_PUB", "2026-10-20T00:00:00"), ("TERMINI_PRESENTACIO", "2026-11-20T00:00:00")),
            R(("RESUM", "Oferta B"), ("DATA_PUB", "2026-10-01T00:00:00"), ("TERMINI_PRESENTACIO", "2026-11-05T00:00:00")),
            R(("RESUM", "Oferta C"), ("DATA_PUB", "2026-06-01T00:00:00"), ("TERMINI_PRESENTACIO", "2026-06-30T00:00:00")),
        });

        Assert.Equal("Ara mateix hi ha 2 ofertes de feina obertes. El termini més proper per demanar-la acaba el 05/11/2026.", resum!.Frase);
        Assert.Equal(TintSeuE.Bo, resum.Tint);
    }

    [Fact]
    public void Sense_ofertes_obertes_diu_quan_es_va_publicar_l_ultima()
    {
        var resum = Resum(5, new() { R(("RESUM", "Oferta C"), ("DATA_PUB", "2026-06-01T00:00:00"), ("TERMINI_PRESENTACIO", "2026-06-30T00:00:00")) });

        Assert.Equal("Ara mateix no hi ha cap oferta de feina oberta. L'última es va publicar el 01/06/2026.", resum!.Frase);
        Assert.Equal(TintSeuE.Neutre, resum.Tint);
    }

    [Fact]
    public void L_ultim_ple_es_el_de_la_data_mes_recent()
    {
        var resum = Resum(6, new()
        {
            R(("DATA_ACORD", "2026-03-10T00:00:00"), ("TIPUS", "Ordinària")),
            R(("DATA_ACORD", "2026-09-29T00:00:00"), ("TIPUS", "Extraordinària")),
        });

        Assert.Equal("L'últim ple amb acta publicada va ser el 29/09/2026 (extraordinària). S'han publicat 2 actes en total.", resum!.Frase);
    }

    [Fact]
    public void Els_plens_es_llisten_amb_el_tipus_i_un_boto_per_llegir_l_acta()
    {
        var resum = Resum(6, new()
        {
            R(("DATA_ACORD", "2026-09-29T00:00:00"), ("TIPUS", "Extraordinària"), ("ENLLAÇ_ACTA", "https://exemple.cat/acta/1")),
            R(("DATA_ACORD", "2026-03-10T00:00:00"), ("TIPUS", "Ordinària"), ("ENLLAÇ_ACTA", "https://exemple.cat/acta/2")),
        });

        var element = resum!.Llista![0];
        Assert.Equal("Ple del 29/09/2026", element.Titol);
        Assert.Equal("Extraordinària", element.Etiquetes.Single().Text);
        Assert.Equal("https://exemple.cat/acta/1", element.Enllac);
        Assert.Equal("Llegeix l'acta", element.TextEnllac);
    }

    // ---------- Llistes visuals ----------

    [Fact]
    public void Els_documents_es_llisten_amb_l_etiqueta_vigent_o_anterior_i_un_boto_clar()
    {
        var resum = Resum(4, new()
        {
            R(("RESUM", "Cartipàs 2023-2027"), ("DATA_PUB", "2023-10-27T00:00:00"), ("VIGENT", "True"), ("ENLLAÇ", "https://exemple.cat/c1")),
            R(("RESUM", "Cartipàs 2019-2023"), ("DATA_PUB", "2022-01-11T00:00:00"), ("VIGENT", "False"), ("ENLLAÇ", "https://exemple.cat/c0")),
        });

        Assert.Equal(2, resum!.Llista!.Count);
        Assert.Equal("Vigent", resum.Llista[0].Etiquetes.Single().Text);
        Assert.Equal(TintSeuE.Bo, resum.Llista[0].Etiquetes.Single().Tint);
        Assert.Equal("Anterior", resum.Llista[1].Etiquetes.Single().Text);
        Assert.Equal("Llegeix el text oficial", resum.Llista[0].TextEnllac);
        Assert.Equal("Publicat el 27/10/2023", resum.Llista[0].Data);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,hola")]
    [InlineData("ftp://exemple.cat/a")]
    [InlineData("no és una adreça")]
    public void Un_enllac_que_no_es_http_no_es_converteix_en_boto(string enllac)
    {
        var resum = Resum(4, new() { R(("RESUM", "Cartipàs"), ("DATA_PUB", "2023-10-27T00:00:00"), ("VIGENT", "True"), ("ENLLAÇ", enllac)) });

        Assert.Null(resum!.Llista!.Single().Enllac);
    }

    [Fact]
    public void Una_oferta_oberta_mostra_fins_quan_i_avisa_quan_queden_pocs_dies()
    {
        var resum = Resum(5, new()
        {
            R(("RESUM", "Borsa de peó"), ("DATA_PUB", "2026-10-20T00:00:00"), ("TERMINI_PRESENTACIO", "2026-11-08T00:00:00")),
            R(("RESUM", "Plaça de tècnic"), ("DATA_PUB", "2026-09-01T00:00:00"), ("TERMINI_PRESENTACIO", "2026-09-30T00:00:00")),
        });

        var oberta = resum!.Llista![0].Etiquetes;
        Assert.Equal("Oberta fins al 08/11/2026", oberta[0].Text);
        Assert.Equal("Queden 3 dies", oberta[1].Text);
        Assert.Equal(TintSeuE.Atencio, oberta[1].Tint);
        Assert.Equal("Tancada", resum.Llista[1].Etiquetes.Single().Text);
    }

    [Fact]
    public void Una_oferta_recent_sense_termini_no_es_dona_per_tancada()
    {
        var resum = Resum(5, new()
        {
            R(("RESUM", "1 plaça de tècnic"), ("DATA_PUB", "2026-11-04T00:00:00"), ("TERMINI_PRESENTACIO", "None")),
            R(("RESUM", "Borsa antiga"), ("DATA_PUB", "2026-06-30T00:00:00"), ("TERMINI_PRESENTACIO", "2026-07-10T00:00:00")),
        });

        Assert.Contains("No hi ha cap oferta amb el termini obert", resum!.Frase);
        Assert.Contains("no indica el termini", resum.Frase);
        Assert.DoesNotContain("no hi ha cap oferta de feina oberta", resum.Frase);
        Assert.Equal(TintSeuE.Atencio, resum.Tint);
        Assert.Equal("Mira els detalls per al termini", resum.Llista![0].Etiquetes.Single().Text);
    }

    [Fact]
    public void Els_processos_de_seleccio_diuen_com_ha_acabat_l_ultim()
    {
        var resum = Resum(8, new()
        {
            R(("RESUM", "Borsa de peó de brigada"), ("DATA_PUB", "2026-04-29T00:00:00"), ("ESTAT", "Resolt")),
            R(("RESUM", "Borsa d'administratiu"), ("DATA_PUB", "2025-02-12T00:00:00"), ("ESTAT", "En curs")),
        }, total: 15);

        Assert.Equal("S'han publicat 15 processos de selecció. L'últim és «Borsa de peó de brigada» i està resolt.", resum!.Frase);
        Assert.Equal(TintSeuE.Bo, resum.Llista![0].Etiquetes.Single().Tint);
        Assert.Equal(TintSeuE.Neutre, resum.Llista[1].Etiquetes.Single().Tint);
    }

    [Fact]
    public void Els_ajuts_diuen_si_n_hi_ha_algun_amb_el_termini_obert()
    {
        var tancats = Resum(10, new()
        {
            R(("RESUM", "Ajuts de menjador"), ("DATA_PUB", "2026-06-08T00:00:00"), ("TIPUS_SUBVENCIO", "Ajut"), ("ESTAT", "Termini tancat")),
        }, total: 26);
        Assert.StartsWith("Ara mateix cap ajut té el termini obert.", tancats!.Frase);
        Assert.Contains("En total n'hi ha 26 de publicats.", tancats.Frase);

        var oberts = Resum(10, new()
        {
            R(("RESUM", "Ajuts de menjador"), ("DATA_PUB", "2026-10-08T00:00:00"), ("TIPUS_SUBVENCIO", "Ajut"), ("ESTAT", "Termini obert")),
            R(("RESUM", "Ajuts d'esport"), ("DATA_PUB", "2026-06-08T00:00:00"), ("TIPUS_SUBVENCIO", "Ajut"), ("ESTAT", "Termini tancat")),
        });
        Assert.StartsWith("Ara mateix hi ha 1 ajut amb el termini obert.", oberts!.Frase);
        Assert.Equal(TintSeuE.Bo, oberts.Tint);
        Assert.Equal(TintSeuE.Bo, oberts.Llista![0].Etiquetes[1].Tint);
        Assert.Equal(TintSeuE.Neutre, oberts.Llista[1].Etiquetes[1].Tint);
    }

    [Fact]
    public void Les_entitats_es_compten_per_tipus_i_es_dibuixen()
    {
        var files = new List<Dictionary<string, object>>();
        for (var i = 0; i < 5; i++) files.Add(R(("NOM_ENS_ON_PARTICIPA", $"Consorci {i}"), ("TIPUS_ENS_ON_PARTICIPA", "Consorcis")));
        for (var i = 0; i < 2; i++) files.Add(R(("NOM_ENS_ON_PARTICIPA", $"Mancomunitat {i}"), ("TIPUS_ENS_ON_PARTICIPA", "Mancomunitats")));

        var resum = Resum(30, files);

        Assert.Equal("L'Ajuntament participa en 7 entitats amb altres administracions: 5 consorcis i 2 mancomunitats.", resum!.Frase);
        Assert.Equal(new[] { "Consorcis", "Mancomunitats" }, resum.Grafic!.Etiquetes);
        Assert.Equal(new double?[] { 5, 2 }, resum.Grafic.Series[0].Valors);
        Assert.Equal(7, resum.Llista!.Count);
    }

    // ---------- Transparència i tipus d'impostos ----------

    [Fact]
    public void La_transparencia_diu_quantes_informacions_obligatories_son_publicades()
    {
        var files = new List<Dictionary<string, object>>();
        for (var i = 0; i < 18; i++) files.Add(R(("NOMFAMILIA", "Gestió econòmica"), ("VISIBLE", "1")));
        for (var i = 0; i < 2; i++) files.Add(R(("NOMFAMILIA", "Serveis i tràmits"), ("VISIBLE", "0")));

        var resum = Resum(26, files);

        Assert.Equal("L'Ajuntament publica 18 de les 20 informacions que la llei li obliga a publicar (90%). Falten 2 per publicar.", resum!.Frase);
        Assert.Equal(TintSeuE.Bo, resum.Tint);
        Assert.Equal(new double?[] { 18, 0 }, resum.Grafic!.Series[0].Valors);
        Assert.Equal(new double?[] { 0, 2 }, resum.Grafic.Series[1].Valors);
    }

    [Fact]
    public void La_transparencia_no_fa_recompte_si_les_dades_estan_tallades()
    {
        var files = new List<Dictionary<string, object>> { R(("NOMFAMILIA", "Gestió econòmica"), ("VISIBLE", "1")) };

        Assert.Null(Resum(26, files, total: 165));
    }

    [Fact]
    public void El_tipus_de_l_ibi_urbana_s_explica_amb_un_exemple_de_100_euros()
    {
        var resum = Resum(33, new()
        {
            R(("ANY", "2024"), ("DESC_ESTRUCTURA", "IVTM turismes de 8 a 11,99 cavalls fiscals"), ("IMPORT", "68.16")),
            R(("ANY", "2024"), ("DESC_ESTRUCTURA", "Impost de béns immobles: Urbana"), ("IMPORT", "0.55")),
        });

        Assert.Equal("El 2024 el tipus de l'IBI urbana és del 0,55%: per cada 100 € de valor cadastral es paguen 0,55 € a l'any.", resum!.Frase);
    }

    [Fact]
    public void Si_el_tipus_de_l_ibi_no_sembla_un_percentatge_no_s_explica()
    {
        Assert.Null(Resum(33, new() { R(("ANY", "2024"), ("DESC_ESTRUCTURA", "Impost de béns immobles: Urbana"), ("IMPORT", "55")) }));
    }

    [Fact]
    public void Els_contractes_diuen_quants_n_hi_ha_el_total_i_a_qui_s_ha_adjudicat_el_mes_recent()
    {
        var resum = Resum(1, new()
        {
            R(("DENOMINACIO", "Manteniment de l'enllumenat"), ("IMPORT_ADJUDICACIO_AMB_IVA", "20000"),
              ("DATA_ADJUDICACIO_CONTRACTE", "2022-06-10T00:00:00"), ("DENOMINACIO_ADJUDICATARI", "Llums, S.L.")),
            R(("DENOMINACIO", "Obres de la plaça"), ("IMPORT_ADJUDICACIO_AMB_IVA", "80000"),
              ("DATA_ADJUDICACIO_CONTRACTE", "2025-10-17T00:00:00"), ("DENOMINACIO_ADJUDICATARI", "Construccions Prova, S.A.")),
        });

        Assert.Equal("L'Ajuntament té 2 contractes publicats, per un total de " + SeuEResums.Euros(100_000m) +
                     " (IVA inclòs). El més recent és «Obres de la plaça», adjudicat a Construccions Prova, S.A., per " + SeuEResums.Euros(80_000m) + ".",
            resum!.Frase);
        Assert.Equal("Obres de la plaça", resum.Llista![0].Titol); // el més recent primer
    }

    [Fact]
    public void La_fitxa_d_un_contracte_porta_dins_l_aplicacio_tot_el_que_l_api_informa()
    {
        var resum = Resum(1, new()
        {
            R(("DENOMINACIO", "OBRES PER ARRANJAMENTS A LA VIA PÚBLICA"), ("OBJECTE_CONTRACTE", "Reparació i rehabilitació de voreres."),
              ("TIPUS_CONTRACTE", "Obres"), ("PROCEDIMENT", "Obert simplificat abreujat"), ("FASE_PUBLICACIO", "Formalització"),
              ("DENOMINACIO_ADJUDICATARI", "Empresa Prova, S.A."), ("TIPUS_EMPRESA", "No PIME"),
              ("IMPORT_ADJUDICACIO_AMB_IVA", "90334.23"), ("IMPORT_ADJUDICACIO_SENSE_IVA", "74656.39"),
              ("PRESSUPOST_LICITACIO_AMB_IVA", "100000"), ("OFERTES_REBUDES", "2"),
              ("DURADA_CONTRACTE", "06/10/2025 a 31/12/2025"), ("LLOC_EXECUCIO", "Santa Maria de Martorelles"),
              ("DATA_ADJUDICACIO_CONTRACTE", "2025-10-17T00:00:00"), ("DATA_FORMALITZACIO_CONTRACTE", "2025-10-24T00:00:00"),
              ("ENLLAC_PUBLICACIO", "https://exemple.cat/contracte")),
        });

        var fitxa = resum!.Llista!.Single();
        Assert.Equal("Obres per arranjaments a la via pública", fitxa.Titol); // les majúscules s'han passat a frase normal
        Assert.Equal("Reparació i rehabilitació de voreres.", fitxa.Explicacio);
        Assert.Equal("Adjudicat el 17/10/2025", fitxa.Data);
        Assert.Contains(fitxa.Etiquetes, e => e.Text == "Contracte signat" && e.Tint == TintSeuE.Bo);
        Assert.Equal("https://exemple.cat/contracte", fitxa.Enllac);

        string Valor(string etiqueta) => fitxa.Detalls!.Single(d => d.Etiqueta == etiqueta).Valor;
        Assert.Equal("Empresa Prova, S.A.", Valor("Adjudicat a"));
        Assert.Equal("No PIME", Valor("Tipus d'empresa"));
        Assert.Equal($"{SeuEResums.Euros(90_334.23m)} amb IVA ({SeuEResums.Euros(74_656.39m)} sense IVA)", Valor("Import adjudicat"));
        Assert.Equal($"{SeuEResums.Euros(100_000m)} amb IVA", Valor("Pressupost de sortida"));
        Assert.Equal($"S'ha adjudicat per {SeuEResums.Euros(9_665.77m)} menys (9,7% menys)", Valor("Respecte al pressupost de sortida"));
        Assert.Equal("2 empreses van presentar oferta", Valor("Ofertes rebudes"));
        Assert.StartsWith("Obert simplificat abreujat: versió encara més àgil", Valor("Com s'ha escollit l'empresa"));
        Assert.Equal("06/10/2025 a 31/12/2025", Valor("Durada"));
        Assert.Equal("24/10/2025", Valor("Contracte signat el"));
    }

    [Fact]
    public void Un_titol_en_majuscules_es_passa_a_frase_normal_pero_el_nom_del_municipi_conserva_la_seva_escriptura()
    {
        var resum = Resum(1, new()
        {
            R(("DENOMINACIO", "OBRES A LA VIA PÚBLICA DE SANTA MARIA DE MARTORELLES"), ("IMPORT_ADJUDICACIO_AMB_IVA", "1000"),
              ("NOM_ORGAN", "Ajuntament de Santa Maria de Martorelles")),
        });

        Assert.Equal("Obres a la via pública de Santa Maria de Martorelles", resum!.Llista!.Single().Titol);
        Assert.Contains("«Obres a la via pública de Santa Maria de Martorelles»", resum.Frase);
    }

    [Fact]
    public void La_fitxa_d_un_contracte_nomes_mostra_el_que_l_api_informa()
    {
        var resum = Resum(1, new()
        {
            R(("DENOMINACIO", "Anellat de la xarxa d'aigua"), ("FASE_PUBLICACIO", "Adjudicació"),
              ("IMPORT_ADJUDICACIO_AMB_IVA", "81679.32"), ("DATA_ADJUDICACIO_CONTRACTE", "2022-06-10T00:00:00")),
        });

        var fitxa = resum!.Llista!.Single();
        Assert.Null(fitxa.Explicacio);
        Assert.DoesNotContain(fitxa.Detalls!, d => d.Etiqueta is "Pressupost de sortida" or "Ofertes rebudes" or "Durada" or "On es fa");
        Assert.Contains(fitxa.Etiquetes, e => e.Text == "Empresa triada, pendent de signar" && e.Tint == TintSeuE.Atencio);
        Assert.StartsWith("L'únic contracte publicat és «Anellat de la xarxa d'aigua»", resum.Frase);
    }

    [Theory]
    [InlineData("Obert", "qualsevol empresa interessada pot presentar oferta")]
    [InlineData("Obert simplificat", "tràmits més àgils")]
    [InlineData("Negociat sense publicitat", "sense anunci públic")]
    [InlineData("Contracte menor", "adjudica directament")]
    public void Els_procediments_de_contractacio_s_expliquen_en_poques_paraules(string procediment, string explicacio)
    {
        var resum = Resum(1, new()
        {
            R(("DENOMINACIO", "Contracte de prova"), ("IMPORT_ADJUDICACIO_AMB_IVA", "1000"), ("PROCEDIMENT", procediment)),
        });

        Assert.Contains(explicacio, resum!.Llista!.Single().Detalls!.Single(d => d.Etiqueta == "Com s'ha escollit l'empresa").Valor);
    }

    [Fact]
    public void Un_procediment_desconegut_es_mostra_tal_com_ve()
    {
        var resum = Resum(1, new()
        {
            R(("DENOMINACIO", "Contracte de prova"), ("IMPORT_ADJUDICACIO_AMB_IVA", "1000"), ("PROCEDIMENT", "Diàleg competitiu")),
        });

        Assert.Equal("Diàleg competitiu", resum!.Llista!.Single().Detalls!.Single(d => d.Etiqueta == "Com s'ha escollit l'empresa").Valor);
    }

    // ---------- Documents ----------

    [Fact]
    public void En_una_llista_de_documents_es_destaca_el_vigent_i_no_el_darrer()
    {
        var resum = Resum(18, new()
        {
            R(("RESUM", "Pressupost 2027 (esborrany)"), ("DATA_PUB", "2026-10-30T00:00:00"), ("VIGENT", "false")),
            R(("RESUM", "Pressupost 2026"), ("DATA_PUB", "2026-08-25T00:00:00"), ("VIGENT", "true")),
        }, total: 24);

        Assert.Equal("S'han publicat 24 documents. El vigent és «Pressupost 2026», publicat el 25/08/2026.", resum!.Frase);
    }

    [Fact]
    public void Si_cap_document_no_te_indicador_de_vigencia_es_destaca_el_mes_recent()
    {
        var resum = Resum(18, new()
        {
            R(("RESUM", "Ajuts a l'esport"), ("DATA_PUB", "2026-05-01T00:00:00"), ("VIGENT", "false")),
            R(("RESUM", "Ajuts culturals"), ("DATA_PUB", "2026-07-01T00:00:00"), ("VIGENT", "false")),
        });

        Assert.Equal("S'han publicat 2 documents. El més recent és «Ajuts culturals», publicat el 01/07/2026.", resum!.Frase);
    }

    // ---------- Robustesa ----------

    [Fact]
    public void Sense_files_no_hi_ha_resum()
    {
        foreach (var conjunt in SeuECataleg.Conjunts.Where(c => c.RutaPropia == null))
            Assert.Null(SeuEResums.Construeix(conjunt, new List<Dictionary<string, object>>(), 0, Avui));
    }

    [Fact]
    public void Una_fila_incompleta_o_amb_valors_estranys_no_tomba_cap_conjunt()
    {
        var buida = new List<Dictionary<string, object>> { new() };
        var estranya = new List<Dictionary<string, object>>
        {
            R(("ANY", "no és un any"), ("IMPORT", "abc"), ("DATA_PUB", "ahir"), ("DATA_ACORD", "?"), ("PERIODE_MIG_PAGAMENT", "x"),
              ("DEUTE_VIU", ""), ("COST_EFECTIU", "--"), ("RESUM", "   "), ("TERMINI_PRESENTACIO", "demà"))
        };

        foreach (var conjunt in SeuECataleg.Conjunts.Where(c => c.RutaPropia == null))
        {
            var exBuida = Record.Exception(() => SeuEResums.Construeix(conjunt, buida, 1, Avui));
            var exEstranya = Record.Exception(() => SeuEResums.Construeix(conjunt, estranya, 1, Avui));
            Assert.Null(exBuida);
            Assert.Null(exEstranya);
        }
    }
}
