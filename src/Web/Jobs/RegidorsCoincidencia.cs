using AppAjuntament.Models.Base.Regidor;

namespace AppAjuntament.Jobs;

/// <summary>
/// Troba el regidor ja existent que correspon a un registre que arriba del SEU-e, perquè la
/// importació actualitzi la fila en lloc de crear-ne una de duplicada. Primer per ExternId i,
/// si no hi ha coincidència, pel nom complet (sense importar si l'existent té ExternId o no).
/// Tolera que la BD ja tingui duplicats: no falla i tria sempre la mateixa fila (la que té accés
/// a l'app, o si no, la de menor Id).
/// </summary>
public class RegidorsCoincidencia
{
    private readonly Dictionary<string, Regidor> _perExternId = new();
    private readonly Dictionary<string, Regidor> _perNom = new();

    public RegidorsCoincidencia(IEnumerable<Regidor> existents)
    {
        foreach (var r in existents
                     .OrderByDescending(r => r.PasswordHash != null)
                     .ThenBy(r => r.Id))
            Afegeix(r);
    }

    /// <summary>Registra un regidor (p. ex. un de nou) perquè un duplicat dins la mateixa llista el trobi.</summary>
    public void Afegeix(Regidor r)
    {
        if (!string.IsNullOrEmpty(r.ExternId))
            _perExternId.TryAdd(r.ExternId, r);

        var nom = NormalitzaNom(r.NomComplet ?? r.Nom);
        if (nom.Length > 0)
            _perNom.TryAdd(nom, r);
    }

    public Regidor? Troba(string? externId, string? nomComplet, string? nom)
    {
        if (!string.IsNullOrEmpty(externId) && _perExternId.TryGetValue(externId, out var perExtern))
            return perExtern;

        var clau = NormalitzaNom(nomComplet ?? nom);
        return clau.Length > 0 && _perNom.TryGetValue(clau, out var perNom) ? perNom : null;
    }

    public static string NormalitzaNom(string? nom) =>
        string.IsNullOrWhiteSpace(nom)
            ? string.Empty
            : string.Join(" ", nom.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}
