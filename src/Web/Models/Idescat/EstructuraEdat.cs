namespace AppAjuntament.Models.Idescat;

/// <summary>Un grup d'edat amb el seu pes (% de la població) al municipi, la comarca i Catalunya. Null = sense dada.</summary>
public sealed record FilaEstructuraEdat(string Grup, double? PercentMunicipi, double? PercentComarca, double? PercentCatalunya)
{
    /// <summary>Diferència entre el municipi i Catalunya, en punts percentuals.</summary>
    public double? DiferenciaPunts => PercentMunicipi - PercentCatalunya;
}

/// <summary>Estructura d'edat llesta per mostrar: les files, l'any de referència i si hi ha dades de comarca.</summary>
public sealed record EstructuraEdatResultat(string? Referencia, List<FilaEstructuraEdat> Files, bool TeComarca);

/// <summary>
/// Compara el pes de cada grup d'edat (0-14, 15-64, 65-84, 85+) al municipi i a Catalunya amb percentatges.
/// Els percentatges sí que són comparables entre territoris de mida molt diferent; els números absoluts no.
/// El percentatge és sobre la suma dels quatre grups del mateix territori, i si falta algun grup d'un territori
/// no se'n mostra cap percentatge (millor «sense dada» que un percentatge incomplet).
/// </summary>
public static class EstructuraEdat
{
    // Taula d'Idescat «Població. Per grups d'edat» (t25) i els seus indicadors.
    private const string Taula = "t25";
    private static readonly (string Nom, string Indicador)[] Grups =
    {
        ("0-14 anys", "f167"),
        ("15-64 anys", "f27"),
        ("65-84 anys", "f28"),
        ("85 anys i més", "f29"),
    };

    /// <summary>Torna null si no hi ha cap dada del municipi ni de Catalunya.</summary>
    public static EstructuraEdatResultat? Calcula(IdescatEmexData? dades)
    {
        if (dades?.Indicadors is null || dades.Indicadors.Count == 0) return null;

        var files = new List<IdescatEmexIndicatorRow?>();
        foreach (var (_, indicador) in Grups)
            files.Add(dades.Indicadors.FirstOrDefault(i => i.TaulaId == Taula && i.IndicadorId == indicador));

        var municipi = Percentatges(files, f => f?.ValorMunicipi);
        var comarca = Percentatges(files, f => f?.ValorComarca);
        var catalunya = Percentatges(files, f => f?.ValorCatalunya);

        if (municipi is null && catalunya is null) return null;

        var resultat = new List<FilaEstructuraEdat>();
        for (var i = 0; i < Grups.Length; i++)
            resultat.Add(new FilaEstructuraEdat(Grups[i].Nom, municipi?[i], comarca?[i], catalunya?[i]));

        var referencia = files.FirstOrDefault(f => !string.IsNullOrWhiteSpace(f?.ReferenciaTemporal))?.ReferenciaTemporal;
        return new EstructuraEdatResultat(referencia, resultat, comarca is not null);
    }

    private static double?[]? Percentatges(List<IdescatEmexIndicatorRow?> files, Func<IdescatEmexIndicatorRow?, decimal?> valor)
    {
        var valors = files.Select(valor).ToList();
        if (valors.Any(v => v is null)) return null;

        var total = valors.Sum(v => v!.Value);
        if (total <= 0) return null;

        return valors.Select(v => (double?)(double)(100m * v!.Value / total)).ToArray();
    }
}
