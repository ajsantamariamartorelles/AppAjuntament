namespace AppAjuntament.Models.Voluntariat.Dto;

/// <summary>
/// Les dades que s'escriuen a l'«Acord d'Incorporació de la Persona Voluntària». El que no es coneix es deixa en
/// blanc perquè s'ompli a mà.
/// </summary>
/// <param name="Ambits">Àmbits del voluntari en forma curta («Social, Ambiental»).</param>
/// <param name="Activitat">Subàmbits o activitats concretes («Colònies felines»).</param>
/// <param name="Horari">Disponibilitat o dedicació aproximada.</param>
public sealed record DadesAcordIncorporacio(
    string? NomComplet,
    string? Dni,
    string? DataNaixement,
    string? Telefon,
    string? Email,
    string? Adreca,
    string? Ambits,
    string? Activitat,
    string? Horari);
