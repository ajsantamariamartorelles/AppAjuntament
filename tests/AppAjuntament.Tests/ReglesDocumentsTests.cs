using AppAjuntament.Models.Documents;
using Xunit;

namespace AppAjuntament.Tests;

public class ReglesDocumentsTests
{
    private static readonly (int Id, string Nom)[] Tipus =
    {
        (4, "Acord de voluntariat"),
        (7, "Acord colònies felines"),
        (6, "Altra documentació"),
    };

    [Fact]
    public void Sense_extres_els_obligatoris_son_els_del_tramit()
    {
        Assert.Equal(new[] { 4 }, ReglesDocuments.IdsObligatoris(new[] { 4 }, Tipus, null));
        Assert.Equal(new[] { 4 }, ReglesDocuments.IdsObligatoris(new[] { 4 }, Tipus, "  "));
    }

    [Fact]
    public void Un_voluntari_de_colonies_felines_ha_d_adjuntar_tambe_l_acord_de_les_colonies()
    {
        var obligatoris = ReglesDocuments.IdsObligatoris(new[] { 4 }, Tipus, ReglesDocuments.NomTipusAcordColoniesFelines);

        Assert.Equal(new[] { 4, 7 }, obligatoris.OrderBy(i => i));
    }

    [Theory]
    [InlineData("acord colonies felines")]
    [InlineData("ACORD COLÒNIES FELINES")]
    [InlineData("  Acord   colònies   felines ")]
    [InlineData("Altra cosa;Acord colonies felines")]
    public void El_nom_no_distingeix_majuscules_accents_ni_espais(string extra)
    {
        Assert.Contains(7, ReglesDocuments.IdsObligatoris(Array.Empty<int>(), Tipus, extra));
    }

    [Fact]
    public void Es_poden_demanar_diversos_tipus_extra()
    {
        var obligatoris = ReglesDocuments.IdsObligatoris(Array.Empty<int>(), Tipus, "Acord colònies felines; Altra documentació");

        Assert.Equal(new[] { 6, 7 }, obligatoris.OrderBy(i => i));
    }

    [Fact]
    public void Un_tipus_extra_que_no_existeix_s_ignora_i_no_repeteix_els_del_tramit()
    {
        var obligatoris = ReglesDocuments.IdsObligatoris(new[] { 4 }, Tipus, "Tipus inexistent; Acord de voluntariat");

        Assert.Equal(new[] { 4 }, obligatoris);
    }

    [Fact]
    public void Els_ids_del_tramit_originals_no_es_modifiquen()
    {
        var delTramit = new List<int> { 4 };

        ReglesDocuments.IdsObligatoris(delTramit, Tipus, ReglesDocuments.NomTipusAcordColoniesFelines);

        Assert.Equal(new[] { 4 }, delTramit);
    }

    [Theory]
    [InlineData("Acord Colònies  Felines", "acord colonies felines")]
    [InlineData("  ÀÈÒ ç  ", "aeo c")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Normalitzar_un_nom(string? nom, string esperat)
    {
        Assert.Equal(esperat, ReglesDocuments.NormalitzaNom(nom));
    }

    [Fact]
    public void El_nom_de_la_constant_es_el_que_porta_l_esquema()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (carpeta != null && !File.Exists(Path.Combine(carpeta.FullName, "db", "schema.sql"))) carpeta = carpeta.Parent;
        var esquema = File.ReadAllText(Path.Combine(carpeta!.FullName, "db", "schema.sql"));

        Assert.Contains($"('{ReglesDocuments.NomTipusAcordColoniesFelines}', NULL, 1)", esquema);
    }
}
