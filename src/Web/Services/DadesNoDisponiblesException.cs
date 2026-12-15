namespace AppAjuntament.Services;

/// <summary>
/// El servei extern de dades (p. ex. l'API de la Diputació) no ha respost o ha donat error. Permet que la pàgina
/// distingeixi «el servei no funciona» de «el servei funciona i no hi ha dades», que no és el mateix: abans les dues
/// coses es veien com un «no s'han trobat resultats».
/// </summary>
public class DadesNoDisponiblesException : Exception
{
    public DadesNoDisponiblesException(string missatge, Exception? causa = null) : base(missatge, causa)
    {
    }
}
