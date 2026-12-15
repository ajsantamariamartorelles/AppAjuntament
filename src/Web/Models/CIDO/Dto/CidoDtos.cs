using AppAjuntament.Models.Api;

namespace AppAjuntament.Models.Cido.Dto;

/// <summary>Tipus d'anunci del CIDO (Cercador d'Informació i Documentació Oficials de la Diputació de Barcelona) que sabem explicar.</summary>
public enum TipusCido
{
    Oposicio,
    Subvencio,
    NormativaLocal
}

/// <summary>
/// Un anunci concret del CIDO. Les dades de la seu electrònica només en porten l'enllaç; d'aquí en traiem el tipus i
/// l'identificador per demanar-ne el detall a l'API i no haver d'enviar la gent a una altra web.
/// </summary>
public sealed record CidoReferencia(TipusCido Tipus, long Id)
{
    private const string HostCido = "cido.diba.cat";

    /// <summary>Nom de l'entitat a l'API del CIDO.</summary>
    public string Entitat => Tipus switch
    {
        TipusCido.Oposicio => "oposicions",
        TipusCido.Subvencio => "subvencions",
        _ => "normatives-locals"
    };

    /// <summary>
    /// La referència d'una adreça del CIDO (<c>https://cido.diba.cat/oposicions/22101089</c>); null si no és d'aquest
    /// servidor, no és d'un tipus conegut o l'identificador no és un número. Només es consulta l'API amb valors que
    /// hem validat nosaltres: mai s'hi posa text que vingui de fora.
    /// </summary>
    public static CidoReferencia? Desde(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return null;
        if (!uri.Host.Equals(HostCido, StringComparison.OrdinalIgnoreCase)) return null;

        var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || !long.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id) || id <= 0)
            return null;

        return parts[0].ToLowerInvariant() switch
        {
            "oposicions" => new CidoReferencia(TipusCido.Oposicio, id),
            "subvencions" => new CidoReferencia(TipusCido.Subvencio, id),
            "normativa_local" => new CidoReferencia(TipusCido.NormativaLocal, id),
            _ => null
        };
    }
}

/// <summary>Un anunci d'un procés (fase d'una oposició, convocatòria d'un ajut, text d'una norma) amb el seu enllaç oficial.</summary>
public sealed record DocumentCidoDto(string Titol, string? Data, string? Fase, string? Enllac, bool? Vigent);

/// <summary>Tot el que cal saber d'un anunci del CIDO, ja en llenguatge planer i llest per mostrar.</summary>
public sealed record FitxaCidoDto(
    string Titol,
    IReadOnlyList<DetallSeuE> Detalls,
    IReadOnlyList<DocumentCidoDto> Documents,
    string? EnllacTramit,
    string? EnllacFitxa);
