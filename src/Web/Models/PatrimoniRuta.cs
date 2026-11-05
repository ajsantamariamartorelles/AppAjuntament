using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace AppAjuntament.Models;

/// <summary>
/// Ruta senderista del municipi. El traçat és un fitxer GPX que viu a <c>wwwroot/rutes</c>;
/// les dades de la fitxa i l'enllaç d'accés directe a l'origen es guarden aquí.
/// </summary>
[Table("PATR_rutes")]
[Index(nameof(Slug), IsUnique = true)]
public class PatrimoniRuta
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Required, MaxLength(200)]
    [Column("nom")]
    public string Nom { get; set; } = string.Empty;

    /// <summary>Identificador curt i estable de la ruta (p. ex. <c>joc-dels-ibers</c>).</summary>
    [Required, MaxLength(100)]
    [Column("slug")]
    public string Slug { get; set; } = string.Empty;

    [Column("descripcio")]
    public string? Descripcio { get; set; }

    [Column("distancia_km", TypeName = "decimal(5,2)")]
    public decimal DistanciaKm { get; set; }

    [Column("durada_minuts")]
    public int DuradaMinuts { get; set; }

    /// <summary>Fàcil, Mitjana o Difícil.</summary>
    [MaxLength(20)]
    [Column("dificultat")]
    public string? Dificultat { get; set; }

    /// <summary>Desnivell acumulat, en metres.</summary>
    [Column("desnivell_m")]
    public int? DesnivellMetres { get; set; }

    /// <summary>Circular horari, circular antihorari, anada i tornada...</summary>
    [MaxLength(50)]
    [Column("tipus_circuit")]
    public string? TipusCircuit { get; set; }

    [MaxLength(200)]
    [Column("punt_inici")]
    public string? PuntInici { get; set; }

    /// <summary>Nom del fitxer GPX dins <c>wwwroot/rutes</c>.</summary>
    [MaxLength(200)]
    [Column("fitxer_gpx")]
    public string? FitxerGpx { get; set; }

    /// <summary>URL d'accés directe a la fitxa de la ruta a Natura Local.</summary>
    [MaxLength(500)]
    [Column("url_fitxa")]
    public string? UrlFitxa { get; set; }

    /// <summary>URL d'accés directe al GPX original.</summary>
    [MaxLength(500)]
    [Column("url_gpx_origen")]
    public string? UrlGpxOrigen { get; set; }

    [Column("ordre")]
    public int Ordre { get; set; }

    [Column("actiu")]
    public bool Actiu { get; set; } = true;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}
