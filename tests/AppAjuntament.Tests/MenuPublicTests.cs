using System.Text.RegularExpressions;
using AppAjuntament.Tests.Infraestructura;
using Xunit;

namespace AppAjuntament.Tests;

/// <summary>
/// El menú lateral que veu una persona sense sessió ha de portar a totes les pàgines públiques:
/// una pàgina amb [AllowAnonymous] que no surt al menú públic existeix, però la ciutadania no la troba.
/// </summary>
public class MenuPublicTests
{
    private static readonly Regex Ruta = new(@"@page\s+""(?<ruta>[^""]*)""", RegexOptions.Compiled);
    private static readonly Regex EnllacMenu = new(@"@Link\(\s*\$?""(?<ruta>[^""]*)""|href=""(?<ruta>[^""]*)""", RegexOptions.Compiled);

    /// <summary>Text del menú que es mostra sense sessió: tot el fitxer menys el bloc &lt;Authorized&gt;.</summary>
    private static string MenuSenseSessio(string arrel)
    {
        var text = File.ReadAllText(Path.Combine(arrel, "src", "Web", "Shared", "NavMenu.razor"));
        var inici = text.IndexOf("<Authorized>", StringComparison.Ordinal);
        var fi = text.LastIndexOf("</Authorized>", StringComparison.Ordinal); // n'hi ha un de niuat al peu del menú
        Assert.True(inici >= 0 && fi > inici, "No s'ha trobat el bloc <Authorized> de NavMenu.razor.");
        return text.Remove(inici, fi - inici);
    }

    private static string Normalitza(string ruta) => ruta.Trim().Trim('/').ToLowerInvariant();

    /// <summary>Rutes fixes (sense paràmetres) de les pàgines que es poden obrir sense sessió.</summary>
    private static IEnumerable<(string Ruta, string Fitxer)> RutesPubliques(string arrel)
    {
        var pagines = Path.Combine(arrel, "src", "Web", "Pages");
        foreach (var fitxer in Directory.EnumerateFiles(pagines, "*.razor", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(fitxer);
            if (!text.Contains("AllowAnonymous")) continue;
            foreach (Match m in Ruta.Matches(text))
            {
                var ruta = m.Groups["ruta"].Value;
                if (ruta.Contains('{')) continue; // fitxes de detall: s'hi arriba des d'una llista, no des del menú
                yield return (Normalitza(ruta), Path.GetRelativePath(arrel, fitxer).Replace('\\', '/'));
            }
        }
    }

    [Fact]
    public void Totes_les_pagines_publiques_tenen_enllac_al_menu_public()
    {
        var arrel = ArrelDelRepositori.Trobar();
        var enllacos = EnllacMenu.Matches(MenuSenseSessio(arrel))
            .Select(m => Normalitza(m.Groups["ruta"].Value))
            .ToHashSet();

        // Una pàgina pot tenir adreces antigues (p. ex. /seu-e-apis); n'hi ha prou que una surti al menú.
        var sensEnllac = RutesPubliques(arrel)
            .GroupBy(p => p.Fitxer)
            .Where(g => !g.Any(p => enllacos.Contains(p.Ruta)))
            .Select(g => $"{string.Join(", ", g.Select(p => "/" + p.Ruta))}  ({g.Key})")
            .ToList();

        Assert.True(sensEnllac.Count == 0,
            "Pàgines públiques que no surten al menú públic:\n" + string.Join("\n", sensEnllac));
    }

    [Fact]
    public void Ingressos_d_altres_ens_surt_a_dades_del_municipi()
    {
        var arrel = ArrelDelRepositori.Trobar();
        var text = File.ReadAllText(Path.Combine(arrel, "src", "Web", "Shared", "NavMenu.razor"));
        var inici = text.IndexOf("RenderFragment MunicipiItems", StringComparison.Ordinal);
        var fi = text.IndexOf("};", inici, StringComparison.Ordinal);
        Assert.True(inici >= 0 && fi > inici, "No s'ha trobat el fragment MunicipiItems de NavMenu.razor.");

        Assert.Contains(@"@Link(""ingressos-externs""", text[inici..fi]);
        // Només un cop al menú: el personal amb sessió també veu «Dades del municipi».
        Assert.Single(Regex.Matches(text, @"@Link\(""ingressos-externs"""));
    }
}
