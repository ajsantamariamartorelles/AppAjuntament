using AppAjuntament.Jobs;
using AppAjuntament.Models.Base.Regidor;
using Xunit;

namespace AppAjuntament.Tests;

/// <summary>La importació de regidors ha d'actualitzar els existents, no duplicar-los.</summary>
public class RegidorsCoincidenciaTests
{
    private static Regidor R(int id, string nom, string? externId = null, string? hash = null) =>
        new() { Id = id, NomComplet = nom, ExternId = externId, PasswordHash = hash };

    [Fact]
    public void Troba_per_ExternId()
    {
        var existent = R(1, "Anna Prova", "E1");
        var c = new RegidorsCoincidencia(new[] { existent });

        Assert.Same(existent, c.Troba("E1", "Un altre nom", null));
    }

    [Fact]
    public void Troba_per_nom_encara_que_l_existent_ja_tingui_un_altre_ExternId()
    {
        var existent = R(1, "Anna  Prova", "E-ANTIC");
        var c = new RegidorsCoincidencia(new[] { existent });

        Assert.Same(existent, c.Troba("E-NOU", "ANNA PROVA", null));
    }

    [Fact]
    public void No_falla_amb_duplicats_i_tria_el_que_te_acces_a_l_app()
    {
        var sense = R(1, "Anna Prova", "E1");
        var amb = R(2, "Anna Prova", "E1", hash: "x");
        var c = new RegidorsCoincidencia(new[] { sense, amb });

        Assert.Same(amb, c.Troba("E1", "Anna Prova", null));
    }

    [Fact]
    public void Un_regidor_nou_afegit_es_troba_si_la_llista_el_repeteix()
    {
        var c = new RegidorsCoincidencia(Array.Empty<Regidor>());
        Assert.Null(c.Troba("E9", "Pere Prova", null));

        var nou = R(0, "Pere Prova", "E9");
        c.Afegeix(nou);

        Assert.Same(nou, c.Troba("E9", "Pere Prova", null));
    }
}
