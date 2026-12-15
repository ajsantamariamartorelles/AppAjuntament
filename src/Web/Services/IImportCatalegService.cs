namespace AppAjuntament.Services;

/// <summary>Un fitxer que acompanya la importació: el document digitalitzat o la seva transcripció.</summary>
/// <param name="Nom">Comença pel codi de referència: <c>ANC1-1-T-6879.pdf</c>, <c>ANC1-1-T-6879.txt</c>…</param>
/// <param name="Obrir">Obre el contingut; es crida només si cal desar-lo.</param>
public record FitxerCataleg(string Nom, long Mida, Func<Stream> Obrir);

/// <summary>Què ha fet (o faria, si és una simulació) una importació.</summary>
public record ResumImportacio(
    int Nous, int Existents, int FitxersDesats, int Transcripcions, IReadOnlyList<string> Avisos);

/// <summary>
/// Importa al patrimoni el llistat en JSON que es descarrega d'Arxius en Línia de la Generalitat.
/// </summary>
public interface IImportCatalegService
{
    /// <summary>
    /// Crea un arxiu per cada document del llistat que encara no hi sigui (es reconeix pel codi de referència)
    /// i hi adjunta els fitxers i les transcripcions. Tornar-hi a passar no duplica res ni trepitja els títols
    /// o la visibilitat que s'hagin canviat a mà.
    /// </summary>
    /// <param name="json">El contingut del fitxer descarregat.</param>
    /// <param name="fitxers">Documents (PDF o imatge) i transcripcions (.txt).</param>
    /// <param name="visible">Si els documents nous es publiquen.</param>
    /// <param name="simular">Només compta el que es faria, sense desar res.</param>
    Task<ResumImportacio> ImportarAsync(
        string json, IReadOnlyList<FitxerCataleg> fitxers, bool visible, bool simular);
}
