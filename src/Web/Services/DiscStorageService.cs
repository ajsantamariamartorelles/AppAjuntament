namespace AppAjuntament.Services;

/// <summary>
/// Desa els fitxers al disc del propi servidor (per defecte a <c>App_Data/fitxers</c>), per a quan no hi ha MinIO.
/// <c>App_Data</c> no es serveix per web i els desplegaments incrementals no la toquen.
///
/// Les claus les construeix l'aplicació però inclouen noms de fitxer que posa la persona que puja el document, així
/// que cada part de la ruta es neteja (res de <c>..</c>, caràcters que el sistema de fitxers no admet, noms reservats
/// de Windows) i es comprova que el resultat és dins de la carpeta d'emmagatzematge. La mateixa clau dona sempre la
/// mateixa ruta, així que pujar, baixar i esborrar coincideixen.
/// </summary>
public class DiscStorageService : IFileStorage
{
    public const string RutaPerDefecte = "App_Data/fitxers";

    private const int MidaMaximaSegment = 100;
    private const int MidaMaximaExtensio = 10;

    private static readonly HashSet<string> NomsReservats = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    /// <summary>Bloqueja tot accés web a la carpeta amb IIS (cap extensió permesa).</summary>
    private const string WebConfigProtegit = """
        <?xml version="1.0" encoding="utf-8"?>
        <!-- Creat per l'aplicació: aquesta carpeta conté documents amb dades personals i no s'ha de servir per web. -->
        <configuration>
          <system.webServer>
            <security>
              <requestFiltering>
                <fileExtensions allowUnlisted="false" applyToWebDAV="false">
                  <clear />
                </fileExtensions>
              </requestFiltering>
            </security>
          </system.webServer>
        </configuration>
        """;

    /// <summary>Bloqueja tot accés web a la carpeta amb Apache.</summary>
    private const string HtaccessProtegit =
        "# Creat per l'aplicació: aquesta carpeta conté documents amb dades personals i no s'ha de servir per web.\n" +
        "Require all denied\n";

    private readonly string _arrel;
    private readonly bool _protegeixAccesWeb;
    private bool _protegida;

    public DiscStorageService(IConfiguration config, IWebHostEnvironment entorn)
        : this(ResolArrel(config["Emmagatzematge:RutaDisc"], entorn.ContentRootPath),
               !string.Equals(config["Emmagatzematge:ProtegeixAccesWeb"]?.Trim(), "false", StringComparison.OrdinalIgnoreCase))
    {
    }

    /// <param name="arrel">Carpeta on es desen els fitxers (es crea quan cal).</param>
    /// <param name="protegeixAccesWeb">
    /// Si és cert (per defecte), a la carpeta es deixen un <c>web.config</c> (IIS) i un <c>.htaccess</c> (Apache) que
    /// impedeixen servir-ne res per web, per si la carpeta és dins d'un lloc públic. Els documents mai s'han de baixar
    /// d'una adreça pública: l'aplicació els serveix només a qui ha iniciat sessió.
    /// </param>
    public DiscStorageService(string arrel, bool protegeixAccesWeb = true)
    {
        _arrel = Path.TrimEndingDirectorySeparator(Path.GetFullPath(arrel));
        _protegeixAccesWeb = protegeixAccesWeb;
    }

    public string BucketName => "disc";

    public async Task UploadFileAsync(string key, Stream fileStream, string contentType)
    {
        var ruta = RutaFisica(key);
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        ProtegeixCarpeta();

        // Es desa a un fitxer temporal i després es mou: una pujada tallada mai deixa un fitxer a mitges amb el nom bo.
        var temporal = $"{ruta}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var sortida = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await fileStream.CopyToAsync(sortida);
            }
            File.Move(temporal, ruta, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporal)) File.Delete(temporal);
        }
    }

    public async Task<Stream?> GetFileAsync(string key)
    {
        var ruta = RutaFisica(key);
        if (!File.Exists(ruta)) return null;

        // A memòria, perquè no quedi cap fitxer obert (a Windows, un fitxer obert no es pot esborrar després).
        return new MemoryStream(await File.ReadAllBytesAsync(ruta));
    }

    public Task DeleteFileAsync(string key)
    {
        var ruta = RutaFisica(key);
        if (File.Exists(ruta)) File.Delete(ruta);
        return Task.CompletedTask;
    }

    /// <summary>Deixa a l'arrel els fitxers que bloquegen l'accés web; no toca els que ja hi siguin.</summary>
    private void ProtegeixCarpeta()
    {
        if (!_protegeixAccesWeb || _protegida) return;

        void Desa(string nom, string contingut)
        {
            var ruta = Path.Combine(_arrel, nom);
            if (!File.Exists(ruta)) File.WriteAllText(ruta, contingut);
        }

        Desa("web.config", WebConfigProtegit.ReplaceLineEndings("\r\n"));
        Desa(".htaccess", HtaccessProtegit);
        _protegida = true;
    }

    /// <summary>La ruta del disc que correspon a una clau, sempre dins de la carpeta d'emmagatzematge.</summary>
    public string RutaFisica(string key)
    {
        var parts = (key ?? string.Empty).Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(NetejaSegment)
            .ToArray();
        if (parts.Length == 0) throw new ArgumentException("La clau del fitxer és buida.", nameof(key));

        var ruta = Path.GetFullPath(Path.Combine(new[] { _arrel }.Concat(parts).ToArray()));
        if (!ruta.StartsWith(_arrel + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("La clau del fitxer surt de la carpeta d'emmagatzematge.", nameof(key));
        return ruta;
    }

    private static string NetejaSegment(string segment)
    {
        var invalids = Path.GetInvalidFileNameChars();
        var net = new string(segment.Select(c => invalids.Contains(c) || c == ':' || char.IsControl(c) ? '_' : c).ToArray())
            .TrimEnd('.', ' ');

        if (net.Length == 0 || net.All(c => c == '.')) return "_";

        // Un nom massa llarg faria passar la ruta del límit de Windows (260): es retalla conservant l'extensió.
        if (net.Length > MidaMaximaSegment)
        {
            var extensio = Path.GetExtension(net);
            if (extensio.Length > MidaMaximaExtensio) extensio = extensio[..MidaMaximaExtensio];
            net = net[..(MidaMaximaSegment - extensio.Length)] + extensio;
        }

        var sense = Path.GetFileNameWithoutExtension(net);
        return NomsReservats.Contains(sense) ? "_" + net : net;
    }

    private static string ResolArrel(string? configurada, string arrelAplicacio)
    {
        var ruta = string.IsNullOrWhiteSpace(configurada) ? RutaPerDefecte : configurada.Trim();
        return Path.IsPathRooted(ruta) ? ruta : Path.Combine(arrelAplicacio, ruta);
    }
}
