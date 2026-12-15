namespace AppAjuntament.Models.Voluntariat;

/// <summary>Regles de l'alta de voluntaris que no depenen de la pantalla, perquè es puguin provar.</summary>
public static class ReglesVoluntariat
{
    /// <summary>Nom de l'estat en què un voluntari ja participa.</summary>
    public const string NomEstatActiu = "Actiu";

    /// <summary>Nom del subàmbit dels voluntaris de gats; els identifica per descarregar-ne la sol·licitud.</summary>
    public const string NomSubambitColoniesFelines = "Colònies felines";

    public static bool EsEstatActiu(string? nomEstat) =>
        string.Equals(nomEstat?.Trim(), NomEstatActiu, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Es pot donar d'alta un voluntari sense la documentació signada (queda com a candidat, en procés…), però no
    /// posar-lo en estat Actiu. La comprovació només s'aplica en el moment de passar a Actiu: desar un voluntari que
    /// ja ho era no demana res de nou.
    /// </summary>
    /// <param name="estatNou">Estat que té el formulari en desar.</param>
    /// <param name="estatInicial">Estat que tenia abans d'editar (null si és un voluntari nou).</param>
    /// <param name="autoritzacioSignada">Si es dona per rebuda l'autorització de tractament de dades signada.</param>
    /// <param name="documentsPendents">Si falta algun document obligatori per pujar.</param>
    public static bool FaltaDocumentacioPerActivar(string? estatNou, string? estatInicial, bool autoritzacioSignada, bool documentsPendents) =>
        EsEstatActiu(estatNou) && !EsEstatActiu(estatInicial) && (!autoritzacioSignada || documentsPendents);

    /// <summary>
    /// La documentació només es pot donar per rebuda si no en falta cap d'obligatòria: «hem rebut» i «falten documents»
    /// no poden ser certs alhora. Si falten documents, el que estigui marcat com a rebut es mostra i es desa desmarcat.
    /// </summary>
    public static bool EsRebuda(bool marcatComARebut, bool documentsPendents) => marcatComARebut && !documentsPendents;

    public const string MissatgeFaltaDocumentacio =
        "Per posar el voluntari en estat Actiu cal haver pujat els documents obligatoris i confirmat que la persona ha signat " +
        "l'autorització de tractament de dades. Mentre falti, deixa'l com a Candidat.";
}
