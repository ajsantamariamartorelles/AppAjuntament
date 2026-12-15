using System.Xml.Linq;
using AppAjuntament.Models;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;

namespace AppAjuntament.Services;

/// <summary>
/// On es desen les claus de protecció de dades: a la base de dades (que és el que mana) i, com a còpia, a una
/// carpeta del disc. Si s'esborra la carpeta de l'aplicació, les claus continuen a la base de dades i ningú no
/// perd la sessió; si la base de dades no respon, es fa servir la còpia del disc.
/// </summary>
/// <remarks>
/// Les claus que només són al disc (les d'abans d'aquest canvi) es passen a la base de dades la primera vegada
/// que es llegeixen, de manera que el canvi no tanca cap sessió.
/// </remarks>
public sealed class ClausProteccioDadesRepositori(
    IDbContextFactory<GestorSubvencionsContext> factoria,
    IXmlRepository disc,
    ILogger<ClausProteccioDadesRepositori> log) : IXmlRepository
{
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        var delDisc = disc.GetAllElements();
        try
        {
            using var db = factoria.CreateDbContext();
            var desades = db.ClausProteccioDades.AsNoTracking().OrderBy(c => c.Id).ToList();
            var noms = desades.Select(c => c.Nom).ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Migració i reparació: el que és al disc i encara no és a la base de dades hi passa.
            var pendents = delDisc.Where(x => !noms.Contains(Nom(x)))
                .GroupBy(x => Nom(x)).Select(g => g.First()).ToList();
            foreach (var x in pendents) db.ClausProteccioDades.Add(Entitat(x, Nom(x)));
            if (pendents.Count > 0) db.SaveChanges();

            return desades.Select(c => XElement.Parse(c.Xml)).Concat(pendents).ToList();
        }
        catch (Exception ex)
        {
            log.LogError(ex, "No s'han pogut llegir les claus de protecció de dades de la base de dades; es fa servir la còpia del disc.");
            return delDisc;
        }
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        // Primer la còpia del disc, que no depèn de res més.
        disc.StoreElement(element, friendlyName);
        try
        {
            using var db = factoria.CreateDbContext();
            var nom = Nom(element, friendlyName);
            if (!db.ClausProteccioDades.Any(c => c.Nom == nom))
            {
                db.ClausProteccioDades.Add(Entitat(element, nom));
                db.SaveChanges();
            }
        }
        catch (Exception ex)
        {
            // No es perd: és al disc i es passarà a la base de dades a la propera lectura.
            log.LogError(ex, "No s'ha pogut desar la clau de protecció de dades a la base de dades.");
        }
    }

    private static string Nom(XElement element, string? alternatiu = null) =>
        element.Attribute("id")?.Value ?? alternatiu ?? Guid.NewGuid().ToString();

    private static ClauProteccioDades Entitat(XElement element, string nom) =>
        new() { Nom = nom, Xml = element.ToString(SaveOptions.DisableFormatting) };
}
