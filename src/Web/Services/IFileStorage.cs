namespace AppAjuntament.Services;

/// <summary>
/// On es desen els fitxers que la gent puja (documents de voluntaris, arxius de patrimoni, fotografies…): a MinIO
/// o, mentre no n'hi hagi, al disc del servidor. La resta de l'aplicació no sap quin dels dos és; vegeu
/// <see cref="EmmagatzematgeFitxers"/> per saber com es tria.
/// </summary>
public interface IFileStorage
{
    /// <summary>Nom del contenidor on es desa (el «bucket» de MinIO o «disc»); es guarda amb l'arxiu com a referència.</summary>
    string BucketName { get; }

    /// <summary>Desa el fitxer sota la clau (una ruta com <c>Voluntari/12/20261106_acord.pdf</c>); si ja existeix, el substitueix.</summary>
    Task UploadFileAsync(string key, Stream fileStream, string contentType);

    /// <summary>El contingut del fitxer, o null si no existeix. Qui el rep no n'ha de tancar res: ja és tot a memòria o és del client.</summary>
    Task<Stream?> GetFileAsync(string key);

    /// <summary>Esborra el fitxer; si no existeix no passa res.</summary>
    Task DeleteFileAsync(string key);
}
