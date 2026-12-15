namespace AppAjuntament.Models.Documents;

/// <summary>
/// Constants pels valors de Document.EntityType.
/// Afegir una nova entrada quan s'incorpori un nou mòdul que adjunti documents.
/// </summary>
public static class DocumentEntityType
{
    public const string Tercer        = "Tercer";
    public const string Voluntari     = "Voluntari";
    public const string Arma          = "Arma";
    public const string LicenciaArma  = "LicenciaArma";
    public const string Subvencio     = "Subvencio";
    public const string Conveni       = "Conveni";
    public const string Patrimoni     = "Patrimoni";

    /// <summary>
    /// La carpeta on es desen els documents d'aquest tipus d'entitat: <c>voluntaris/12/fitxer.pdf</c>, <c>armes/3/…</c>.
    /// Un tipus que no coneixem fa servir el seu nom en minúscules.
    /// </summary>
    public static string Carpeta(string entityType) => entityType switch
    {
        Tercer => "tercers",
        Voluntari => "voluntaris",
        Arma => "armes",
        LicenciaArma => "llicencies-armes",
        Subvencio => "subvencions",
        Conveni => "convenis",
        Patrimoni => "patrimoni",
        _ => (entityType ?? string.Empty).Trim().ToLowerInvariant()
    };
}
