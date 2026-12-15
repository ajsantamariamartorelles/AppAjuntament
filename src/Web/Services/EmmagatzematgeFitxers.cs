namespace AppAjuntament.Services;

/// <summary>
/// Tria on es desen els fitxers pujats. Configuració (<c>Emmagatzematge:Proveidor</c>):
/// <list type="bullet">
/// <item><c>Disc</c>: sempre al disc del servidor (<c>Emmagatzematge:RutaDisc</c>, per defecte <c>App_Data/fitxers</c>).</item>
/// <item><c>MinIO</c>: sempre a MinIO.</item>
/// <item><c>Automatic</c> (per defecte): a MinIO si hi ha clau d'accés i secret configurats; si no, al disc.</item>
/// </list>
/// Així el servidor sense MinIO funciona tal com està, i quan s'instal·li n'hi ha prou amb omplir-ne les claus.
/// Els fitxers que ja siguin al disc no es traslladen sols a MinIO.
/// </summary>
public static class EmmagatzematgeFitxers
{
    public const string Disc = "Disc";
    public const string MinIO = "MinIO";
    public const string Automatic = "Automatic";

    public static bool UsaMinio(IConfiguration config)
    {
        var proveidor = config["Emmagatzematge:Proveidor"]?.Trim();
        if (string.Equals(proveidor, MinIO, StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(proveidor, Disc, StringComparison.OrdinalIgnoreCase)) return false;

        // Automàtic: MinIO només si està realment configurat.
        return !string.IsNullOrWhiteSpace(config["MinIO:AccessKey"]) && !string.IsNullOrWhiteSpace(config["MinIO:SecretKey"]);
    }
}
