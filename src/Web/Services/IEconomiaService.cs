using AppAjuntament.Models.Economia.Dto;

namespace AppAjuntament.Services;

/// <summary>
/// Dades econòmiques de l'ens, llegides del conjunt de dades obertes de la seu-e.
/// </summary>
public interface IEconomiaService
{
    /// <summary>
    /// Despesa liquidada de cada exercici per àrea de despesa, tal com la publica l'API (sense agrupacions pròpies).
    /// Retorna <c>null</c> si no es poden obtenir les dades o l'ens no està configurat.
    /// </summary>
    Task<EvolucioDespesaDto?> ObtenirEvolucioDespesaAsync();
}
