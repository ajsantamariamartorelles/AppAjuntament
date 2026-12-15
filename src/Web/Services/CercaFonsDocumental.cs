using AppAjuntament.Models;

namespace AppAjuntament.Services;

/// <summary>Cerca dins del fons documental.</summary>
public static class CercaFonsDocumental
{
    /// <summary>
    /// Els documents que porten el text al títol, a la descripció o a la transcripció; si el text és buit,
    /// tots. A MySQL no distingeix majúscules ni accents, per la intercalació de les columnes.
    /// </summary>
    public static IQueryable<ArxiuPatrimoni> Cercar(this IQueryable<ArxiuPatrimoni> arxius, string? text)
    {
        var cerca = text?.Trim();
        return string.IsNullOrEmpty(cerca)
            ? arxius
            : arxius.Where(a => a.Titol!.Contains(cerca)
                || a.Descripcio!.Contains(cerca)
                || a.Transcripcio!.Contains(cerca));
    }
}
