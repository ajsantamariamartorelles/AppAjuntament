using AppAjuntament.Models.Api;

namespace AppAjuntament.Services;

/// <summary>Registres d'un conjunt de la seu-e ja filtrats pel municipi.</summary>
public sealed record ResultatConjuntSeuE(int Total, IReadOnlyList<Dictionary<string, object>> Registres);

/// <summary>Carrega, per al municipi, les dades obertes de la seu-e d'un conjunt del <see cref="SeuECataleg"/>.</summary>
public interface ISeuEDadesService
{
    /// <summary>
    /// Torna els registres del conjunt (o cap registre si l'API no en té). Torna null quan l'API no respon o
    /// no hi ha codi d'ens configurat: així la pàgina pot distingir «el servei no respon» de «no n'hi ha».
    /// </summary>
    Task<ResultatConjuntSeuE?> ObtenirAsync(ConjuntSeuE conjunt);
}
