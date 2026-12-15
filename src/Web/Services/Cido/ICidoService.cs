using AppAjuntament.Models.Cido.Dto;

namespace AppAjuntament.Services.Cido;

/// <summary>
/// Detall d'un anunci del CIDO (Diputació de Barcelona): ofertes de feina, ajuts i normes. Serveix perquè la ciutadania
/// llegeixi el contingut dins l'aplicació en lloc d'haver d'anar a una altra web.
/// </summary>
public interface ICidoService
{
    /// <summary>
    /// La fitxa de l'anunci, o null si el CIDO no respon o no el coneix (qui crida pot llavors oferir l'enllaç oficial).
    /// Les respostes es guarden unes hores perquè consultar el mateix anunci diverses vegades no torni a cridar l'API.
    /// </summary>
    Task<FitxaCidoDto?> ObtenirAsync(CidoReferencia referencia, CancellationToken cancellationToken = default);
}
