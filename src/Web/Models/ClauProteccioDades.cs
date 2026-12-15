using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AppAjuntament.Models;

/// <summary>
/// Una clau de protecció de dades d'ASP.NET Core (les que xifren les cookies de login i els tokens antiforgery),
/// desada a la base de dades perquè no es perdi si s'esborra la carpeta de l'aplicació.
/// </summary>
[Table("proteccio_dades_claus")]
public class ClauProteccioDades
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    /// <summary>L'identificador de la clau (l'atribut <c>id</c> de l'XML); evita desar-la dues vegades.</summary>
    [Required]
    [MaxLength(100)]
    [Column("nom")]
    public string Nom { get; set; } = string.Empty;

    /// <summary>L'XML de la clau, tal com el genera ASP.NET Core.</summary>
    [Required]
    [Column("xml")]
    public string Xml { get; set; } = string.Empty;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
