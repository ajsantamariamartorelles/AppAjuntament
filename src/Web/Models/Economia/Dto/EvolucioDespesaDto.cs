namespace AppAjuntament.Models.Economia.Dto;

/// <summary>Àrea de despesa tal com la publica l'API de dades obertes (classificació per programes, nivell 1).</summary>
public class AreaDespesaDto
{
    public int Codi { get; set; }
    public string Nom { get; set; } = string.Empty;
}

/// <summary>Despesa liquidada d'un exercici, per àrea de despesa.</summary>
public class DespesaAnyDto
{
    public int Any { get; set; }

    /// <summary>Obligacions reconegudes per codi d'àrea. Una àrea sense registre no hi apareix.</summary>
    public Dictionary<int, decimal> ImportPerArea { get; set; } = new();

    public decimal Total => ImportPerArea.Values.Sum();
}

/// <summary>Evolució de la despesa liquidada de l'ens, de l'exercici més recent al més antic.</summary>
public class EvolucioDespesaDto
{
    public List<AreaDespesaDto> Arees { get; set; } = new();
    public List<DespesaAnyDto> Anys { get; set; } = new();

    /// <summary>Els exercicis disponibles, del més antic al més recent (l'ordre natural d'un gràfic).</summary>
    public List<int> AnysAscendents() => Anys.Select(a => a.Any).OrderBy(a => a).ToList();

    /// <summary>Import d'una àrea en un exercici, o <c>null</c> si l'API no en publica.</summary>
    public decimal? Import(int any, int codiArea) =>
        Anys.FirstOrDefault(a => a.Any == any)?.ImportPerArea is { } imports && imports.TryGetValue(codiArea, out var v) ? v : null;

    /// <summary>Total de la despesa d'un exercici, o <c>null</c> si no n'hi ha.</summary>
    public decimal? Total(int any) => Anys.FirstOrDefault(a => a.Any == any)?.Total;

    /// <summary>Import d'una àrea en cada exercici (del més antic al més recent); <c>null</c> on no hi ha dada.</summary>
    public decimal?[] SerieArea(int codiArea) => AnysAscendents().Select(a => Import(a, codiArea)).ToArray();

    /// <summary>Total de cada exercici (del més antic al més recent).</summary>
    public decimal?[] SerieTotal() => AnysAscendents().Select(Total).ToArray();

    /// <summary>Mitjana anual d'una àrea sobre els exercicis que en tenen dada; <c>null</c> si cap en té.</summary>
    public decimal? Mitjana(int codiArea)
    {
        var valors = SerieArea(codiArea).OfType<decimal>().ToList();
        return valors.Count == 0 ? null : valors.Average();
    }

    /// <summary>Mitjana anual de la despesa total sobre tots els exercicis; <c>null</c> si no n'hi ha cap.</summary>
    public decimal? MitjanaTotal() => Anys.Count == 0 ? null : Anys.Average(a => a.Total);
}
