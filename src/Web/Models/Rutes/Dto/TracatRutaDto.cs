namespace AppAjuntament.Models.Rutes.Dto;

/// <summary>Traçat d'una ruta llegit d'un fitxer GPX.</summary>
public class TracatRutaDto
{
    /// <summary>Punts del traçat, cadascun com [latitud, longitud].</summary>
    public List<double[]> Punts { get; set; } = new();

    /// <summary>Longitud del traçat calculada sobre els punts, en km.</summary>
    public double DistanciaKm { get; set; }

    /// <summary>Suma dels trams de pujada, en metres. 0 si el GPX no porta altituds.</summary>
    public double DesnivellPositiuMetres { get; set; }
}
