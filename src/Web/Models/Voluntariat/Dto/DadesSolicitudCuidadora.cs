namespace AppAjuntament.Models.Voluntariat.Dto;

/// <summary>
/// Les dades de la persona que s'escriuen a l'Annex III («Sol·licitud com a persona cuidadora») de les colònies felines.
/// El que no es coneix es deixa en blanc perquè la persona ho ompli a mà.
/// </summary>
public sealed record DadesSolicitudCuidadora(
    string? NomComplet,
    string? Dni,
    string? Adreca,
    string? CodiPostal,
    string? Municipi,
    string? Provincia,
    string? Email,
    string? Telefon);
