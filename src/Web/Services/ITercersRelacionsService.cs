namespace AppAjuntament.Services;

/// <summary>Mòduls de l'Ajuntament amb què una persona (<c>Tercer</c>) té relació vigent.</summary>
[Flags]
public enum RelacioTercer
{
    Cap = 0,
    Voluntari = 1,
    Alumne = 2,
    Armes = 4
}

/// <summary>
/// Calcula amb quins mòduls està vinculada cada persona, per mostrar-ho al llistat de tercers
/// i protegir-les de l'esborrat.
/// </summary>
public interface ITercersRelacionsService
{
    /// <summary>
    /// Relacions de les persones indicades. Les que no en tenen cap no apareixen al resultat.
    /// Voluntari: qualsevol fitxa de voluntariat. Alumne: alumne actiu amb alguna inscripció
    /// vigent (sol·licitada, admesa o en llista d'espera) a un curset actiu. Armes: titular
    /// d'una arma en alta o amb alguna llicència.
    /// </summary>
    Task<Dictionary<int, RelacioTercer>> ObtenirAsync(IReadOnlyCollection<int> tercerIds, CancellationToken ct = default);

    /// <summary>
    /// Identificadors de les persones amb la relació indicada, com a consulta (no s'executa fins
    /// que es fa servir de subconsulta), per filtrar el llistat a la base de dades.
    /// </summary>
    IQueryable<int> TercersAmb(RelacioTercer relacio);
}
