namespace AppAjuntament.Services;

/// <summary>Què ha fet (o faria, si és una simulació) una importació de documents amb transcripció.</summary>
public record ResumTranscripcions(int Nous, int Actualitzats, int FitxersDesats, int Transcripcions, IReadOnlyList<string> Avisos);

/// <summary>
/// Carrega al fons documental documents escanejats (PDF o imatge) amb la seva transcripció (<c>.txt</c>):
/// per exemple, la lectura per OCR d'un expedient. El document es desa com a fitxer i el text, només a la
/// base de dades, on es pot cercar; la transcripció no es desa mai com a fitxer.
/// </summary>
public interface IImportTranscripcionsService
{
    /// <summary>
    /// Agrupa els fitxers pel nom sense extensió (<c>DOC 1.pdf</c> + <c>DOC 1.txt</c>) i crea un document per
    /// cada grup que encara no hi sigui. Tornar-hi a passar refà el text i hi afegeix el fitxer si faltava, però
    /// no duplica res ni trepitja els títols o la visibilitat que s'hagin canviat a mà.
    /// </summary>
    /// <remarks>
    /// El <c>.txt</c> pot començar amb una capçalera de línies <c>Títol:</c>, <c>Data:</c> i <c>Descripció:</c>,
    /// seguida d'una línia en blanc i del text. Sense capçalera, el títol és el nom del fitxer.
    /// </remarks>
    /// <param name="fitxers">PDF, imatges i transcripcions; els altres tipus s'avisen i s'ignoren.</param>
    /// <param name="colleccio">El conjunt al qual pertanyen, que es mostra com a font (p. ex. «Documentació municipal»).</param>
    /// <param name="patrimoniId">La fitxa de patrimoni de la qual pengen els documents, o <c>null</c> si no pengen de cap.</param>
    /// <param name="visible">Si els documents nous es publiquen.</param>
    /// <param name="simular">Només compta el que es faria, sense desar res.</param>
    Task<ResumTranscripcions> ImportarAsync(
        IReadOnlyList<FitxerCataleg> fitxers, string colleccio, int? patrimoniId, bool visible, bool simular);
}
