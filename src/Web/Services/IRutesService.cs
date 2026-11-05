using AppAjuntament.Models;
using AppAjuntament.Models.Rutes.Dto;

namespace AppAjuntament.Services;

/// <summary>Rutes senderistes del municipi i els seus traçats.</summary>
public interface IRutesService
{
    /// <summary>Rutes actives, en l'ordre en què s'han de mostrar.</summary>
    Task<List<PatrimoniRuta>> ObtenirActivesAsync(CancellationToken ct = default);

    /// <summary>
    /// Llegeix el traçat del GPX de la ruta. Retorna <c>null</c> si la ruta no té fitxer,
    /// no existeix o no és un GPX vàlid.
    /// </summary>
    Task<TracatRutaDto?> ObtenirTracatAsync(PatrimoniRuta ruta, CancellationToken ct = default);
}
