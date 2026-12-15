namespace AppAjuntament.Models.Api;

/// <summary>Com es mostra el valor d'una columna.</summary>
public enum TipusColumna
{
    Text,
    Data,
    Euros,
    Numero,
    Enllac,
    SiNo,
    /// <summary>Codi «I»/«D» dels pressupostos: Ingressos / Despeses.</summary>
    IngressosDespeses,
    /// <summary>Nom d'un servei municipal obligatori, que l'API publica en castellà.</summary>
    ServeiMunicipal
}

/// <summary>Una columna de la taula d'un conjunt: el camp de l'API i el nom que en veu la ciutadania.</summary>
public sealed record ColumnaSeuE(string Camp, string Etiqueta, TipusColumna Tipus = TipusColumna.Text);

/// <summary>
/// Una secció del menú de dades obertes, pensada per a qui no coneix la nomenclatura de la seu electrònica.
/// </summary>
public sealed record SeccioSeuE(string Slug, string Nom, string Icona, string Descripcio);

/// <summary>
/// Un conjunt de dades tal com es presenta a la ciutadania: títol i explicació en llenguatge planer i només les
/// columnes que s'entenen. Les columnes tècniques no hi surten (es poden veure a la pàgina «totes les dades»).
/// </summary>
/// <param name="ApiId">Id al <see cref="SeuApiCatalog"/>.</param>
/// <param name="Seccio">Slug de la <see cref="SeccioSeuE"/>.</param>
/// <param name="Titol">Títol en forma de pregunta o de frase quotidiana.</param>
/// <param name="Explicacio">Què són aquestes dades i per què importen, en una o dues frases.</param>
/// <param name="CampEns">Camp de l'API que conté el codi de l'ens (cada conjunt el diu diferent).</param>
/// <param name="Columnes">Les columnes que es mostren, en ordre.</param>
/// <param name="Ordre">Ordre de la consulta a l'API (sintaxi CKAN, p. ex. «DATA_PUB desc»).</param>
/// <param name="Files">Quantes files es demanen a l'API.</param>
/// <param name="FiltresExtra">Filtres afegits al de l'ens (p. ex. només capítols del pressupost).</param>
/// <param name="CampAny">Si és informat, només es mostren les files de l'any més recent.</param>
/// <param name="RutaPropia">Si és informada, el conjunt ja té pàgina pròpia i la secció només hi enllaça.</param>
public sealed record ConjuntSeuE(
    int ApiId,
    string Seccio,
    string Titol,
    string Explicacio,
    string CampEns,
    IReadOnlyList<ColumnaSeuE> Columnes,
    string? Ordre = null,
    int Files = 8,
    IReadOnlyDictionary<string, string>? FiltresExtra = null,
    string? CampAny = null,
    string? RutaPropia = null);

/// <summary>
/// El menú de dades obertes (seu-e) ordenat per temes. Afegir un conjunt és afegir una línia a <see cref="Conjunts"/>;
/// els conjunts que no hi són (o que <see cref="SeuApiCatalog"/> marca com a ocults) no surten enlloc.
/// </summary>
public static class SeuECataleg
{
    public static readonly IReadOnlyList<SeccioSeuE> Seccions = new List<SeccioSeuE>
    {
        new("govern", "Govern i normativa", "fa-landmark",
            "Com s'organitza l'Ajuntament, què s'ha decidit als plens i quines normes regeixen al municipi."),
        new("diners", "Pressupost i comptes", "fa-coins",
            "Quants diners té l'Ajuntament, en què els gasta, què deu i si paga a temps."),
        new("impostos", "Impostos i taxes", "fa-receipt",
            "Què cal pagar, quan, i quant recapta l'Ajuntament amb cada impost."),
        new("personal", "Feina a l'Ajuntament", "fa-briefcase",
            "Ofertes de feina, borses de treball i resultat dels processos de selecció."),
        new("subvencions", "Subvencions, contractes i convenis", "fa-handshake",
            "Ajuts que es convoquen, obres i serveis que s'adjudiquen i acords amb altres entitats."),
    };

    private static readonly ColumnaSeuE[] ColumnesDocument =
    {
        new("RESUM", "Document"),
        new("DATA_PUB", "Publicat el", TipusColumna.Data),
        new("VIGENT", "Vigent", TipusColumna.SiNo),
        new("ENLLAÇ", "Text oficial", TipusColumna.Enllac),
    };

    public static readonly IReadOnlyList<ConjuntSeuE> Conjunts = new List<ConjuntSeuE>
    {
        // ---- Govern i normativa ----
        new(4, "govern", "Com s'organitza el govern municipal",
            "El cartipàs reparteix les responsabilitats entre l'alcaldia i les regidories a cada mandat.",
            "CODI_ENS", ColumnesDocument, Ordre: "DATA_PUB desc"),
        new(6, "govern", "Plens municipals",
            "Als plens tots els regidors voten els assumptes importants del poble. Aquí hi ha l'acta de cada sessió.",
            "CODI_ENS", new ColumnaSeuE[]
            {
                new("DATA_ACORD", "Data del ple", TipusColumna.Data),
                new("TIPUS", "Tipus de sessió"),
                new("ENLLAÇ_ACTA", "Acta", TipusColumna.Enllac),
            }, Ordre: "DATA_ACORD desc"),
        new(13, "govern", "Ordenances, reglaments i plans",
            "Les normes pròpies del municipi: civisme, ús dels espais públics, serveis, llicències…",
            "CODI_ENS", ColumnesDocument, Ordre: "DATA_PUB desc"),
        new(30, "govern", "Entitats on participa l'Ajuntament",
            "Consorcis, mancomunitats i altres organismes que el municipi comparteix amb altres ajuntaments.",
            "CODI_ENS_PARE", new ColumnaSeuE[]
            {
                new("NOM_ENS_ON_PARTICIPA", "Entitat"),
                new("TIPUS_ENS_ON_PARTICIPA", "Tipus"),
                new("TIPUS_RELACIO", "Relació amb el municipi"),
            }, Files: 20),
        new(26, "govern", "Quina informació publica l'Ajuntament al portal de transparència",
            "Llista de les informacions que la llei obliga a publicar i de quan és l'última actualització de cadascuna.",
            "CODIINE", new ColumnaSeuE[]
            {
                new("NOMFAMILIA", "Tema"),
                new("NOMITEM", "Informació"),
                new("VISIBLE", "Publicada", TipusColumna.SiNo),
                new("DARRERAACTUALITZACIO", "Darrera actualització", TipusColumna.Data),
            }, Ordre: "NOMFAMILIA asc, NOMITEM asc", Files: 300),

        // ---- Pressupost i comptes ----
        new(23, "diners", "Pressupost: quants diners es preveu ingressar i gastar",
            "El pressupost és el pla de l'any: d'on vindran els diners (ingressos) i en què es gastaran (despeses). Es mostra per grans partides.",
            "CODI_ENS", new ColumnaSeuE[]
            {
                new("TIPUS_PARTIDA", "Tipus", TipusColumna.IngressosDespeses),
                new("DESCRIPCIO", "Partida"),
                new("IMPORT", "Previst", TipusColumna.Euros),
            }, Ordre: "ANY_EXERCICI desc, TIPUS_PARTIDA desc, CODI_PANTALLA asc", Files: 60,
            FiltresExtra: new Dictionary<string, string> { ["NIVELL"] = "1", ["TIPUS_CLASSIF"] = "E" },
            CampAny: "ANY_EXERCICI"),
        new(19, "diners", "En què s'ha gastat realment els diners",
            "La liquidació és el balanç final de l'any: el que s'ha ingressat i gastat de veritat.",
            "CODI_ENS", Array.Empty<ColumnaSeuE>(), RutaPropia: "/economia"),
        new(18, "diners", "Aprovació del pressupost i de la plantilla",
            "Expedients on es tramita el pressupost i la plantilla de treballadors de l'Ajuntament.",
            "CODI_ENS", ColumnesDocument, Ordre: "DATA_PUB desc"),
        new(37, "diners", "Quant deu l'Ajuntament",
            "El deute viu és el que l'Ajuntament encara ha de tornar als bancs. Zero vol dir que no deu res.",
            "CODI_ENS", new ColumnaSeuE[]
            {
                new("ANY", "Any"),
                new("DEUTE_VIU", "Deute viu", TipusColumna.Euros),
            }, Ordre: "ANY desc", Files: 10),
        new(38, "diners", "L'Ajuntament gasta més del que ingressa?",
            "L'estabilitat pressupostària comprova que no es gasta més del que es té. «Capacitat de finançament» vol dir que hi ha superàvit.",
            "CODI_ENS", new ColumnaSeuE[]
            {
                new("ANY", "Any"),
                new("COMPLIMENT_OBJECTIUS", "Resultat"),
                new("IMPORT_BALANC_NO_FINANCER", "Balanç", TipusColumna.Euros),
            }, Ordre: "ANY desc", Files: 10),
        new(34, "diners", "Quant triga l'Ajuntament a pagar els proveïdors",
            "El període mitjà de pagament són els dies que passen, de mitjana, entre que arriba una factura i es paga. La llei en fixa el màxim en 30 dies.",
            "CODI_ENS", new ColumnaSeuE[]
            {
                new("DATA_ACTUALITZACIO", "Dades de", TipusColumna.Data),
                new("PERIODE_MIG_PAGAMENT", "Dies de mitjana per pagar", TipusColumna.Numero),
                new("IMPORT_PAGAMENTS_REALITZATS", "Pagat", TipusColumna.Euros),
                new("IMPORT_PAGAMENTS_PENDENTS", "Pendent de pagar", TipusColumna.Euros),
            }, Ordre: "DATA_ACTUALITZACIO desc"),
        new(27, "diners", "Quant costa cada servei municipal",
            "El cost efectiu és el que costa de veritat mantenir cada servei durant l'any. Els serveis que gestiona el Consell Comarcal o la Diputació hi surten a zero.",
            "CODI_ENS", new ColumnaSeuE[]
            {
                new("DESCRIPCIO_SERVEI", "Servei", TipusColumna.ServeiMunicipal),
                new("COST_EFECTIU", "Cost de l'any", TipusColumna.Euros),
            }, Ordre: "ANY desc, COST_EFECTIU desc", Files: 60, CampAny: "ANY"),

        // ---- Impostos i taxes ----
        new(7, "impostos", "Ordenances fiscals: què cal pagar",
            "Les ordenances fiscals fixen els impostos i taxes municipals i el seu import.",
            "CODI_ENS", ColumnesDocument, Ordre: "DATA_PUB desc"),
        new(12, "impostos", "Calendari de cobrament: quan cal pagar",
            "Les dates en què es cobra cada impost o taxa de l'any (IBI, vehicles, escombraries…).",
            "CODI_ENS", ColumnesDocument, Ordre: "DATA_PUB desc"),
        new(33, "impostos", "Percentatges i tipus dels impostos",
            "Els tipus són els percentatges o imports que s'apliquen a cada impost, com el de l'IBI.",
            "CODI_ENS", new ColumnaSeuE[]
            {
                new("DESC_ESTRUCTURA", "Concepte"),
                new("IMPORT", "Valor", TipusColumna.Numero),
            }, Ordre: "ANY desc", Files: 40, CampAny: "ANY"),
        new(25, "impostos", "Quant es preveu recaptar amb cada impost",
            "Previsió d'ingressos dels impostos i taxes principals, i quant suposa per habitant.",
            "CODI_ENS", new ColumnaSeuE[]
            {
                new("DESC_ESTRUCTURA", "Impost o taxa"),
                new("IMPORT", "Previst", TipusColumna.Euros),
                new("EUROS_HABITANT", "Euros per habitant", TipusColumna.Euros),
            }, Ordre: "ANY desc, IMPORT desc", Files: 40, CampAny: "ANY"),
        new(20, "impostos", "Quant s'ha recaptat realment amb cada impost",
            "El que s'ha cobrat de veritat l'any passat, per impost, i quant suposa per habitant.",
            "CODI_ENS", new ColumnaSeuE[]
            {
                new("DESC_ESTRUCTURA", "Impost o taxa"),
                new("IMPORT", "Recaptat", TipusColumna.Euros),
                new("EUROS_HABITANT", "Euros per habitant", TipusColumna.Euros),
            }, Ordre: "ANY desc, IMPORT desc", Files: 40, CampAny: "ANY"),

        // ---- Feina a l'Ajuntament ----
        new(5, "personal", "Ofertes de feina i borses de treball",
            "Convocatòries obertes per cobrir places a l'Ajuntament, amb el termini per presentar-s'hi.",
            "CODI_ENS", new ColumnaSeuE[]
            {
                new("RESUM", "Oferta"),
                new("DATA_PUB", "Publicada el", TipusColumna.Data),
                new("TERMINI_PRESENTACIO", "Es pot demanar fins al", TipusColumna.Data),
                new("ENLLAÇ", "Bases", TipusColumna.Enllac),
            }, Ordre: "DATA_PUB desc"),
        new(8, "personal", "Resultat dels processos de selecció",
            "Com han acabat les convocatòries: si s'han resolt i qui ha obtingut la plaça.",
            "CODI_ENS", new ColumnaSeuE[]
            {
                new("RESUM", "Procés"),
                new("DATA_PUB", "Publicat el", TipusColumna.Data),
                new("ESTAT", "Estat"),
                new("ENLLAÇ", "Resultat", TipusColumna.Enllac),
            }, Ordre: "DATA_PUB desc"),

        // ---- Subvencions, contractes i convenis ----
        new(10, "subvencions", "Ajuts i subvencions que convoca l'Ajuntament",
            "Ajuts oberts a persones i entitats del municipi, amb el seu estat.",
            "CODI_ENS", new ColumnaSeuE[]
            {
                new("RESUM", "Ajut"),
                new("DATA_PUB", "Publicat el", TipusColumna.Data),
                new("TIPUS_SUBVENCIO", "Tipus"),
                new("ESTAT", "Estat"),
                new("ENLLAÇ", "Bases", TipusColumna.Enllac),
            }, Ordre: "DATA_PUB desc"),
        new(1, "subvencions", "Obres i serveis que ha contractat l'Ajuntament",
            "Contractes publicats al perfil del contractant: què s'ha encarregat i per quant.",
            "CODI_INE10", new ColumnaSeuE[]
            {
                new("DENOMINACIO", "Contracte"),
                new("TIPUS_CONTRACTE", "Tipus"),
                new("DATA_ADJUDICACIO_CONTRACTE", "Adjudicat el", TipusColumna.Data),
                new("IMPORT_ADJUDICACIO_AMB_IVA", "Import (IVA inclòs)", TipusColumna.Euros),
                new("ENLLAC_PUBLICACIO", "Detall", TipusColumna.Enllac),
            }, Ordre: "DATA_ADJUDICACIO_CONTRACTE desc"),
        new(22, "subvencions", "Convenis amb altres entitats",
            "Acords de col·laboració que l'Ajuntament signa amb altres administracions i entitats.",
            "CODI_ENS", Array.Empty<ColumnaSeuE>(), RutaPropia: "/convenis"),
    };

    public static SeccioSeuE? Seccio(string slug) =>
        Seccions.FirstOrDefault(s => string.Equals(s.Slug, slug, StringComparison.OrdinalIgnoreCase));

    public static ConjuntSeuE? Conjunt(int apiId) => Conjunts.FirstOrDefault(c => c.ApiId == apiId);

    /// <summary>Els conjunts visibles d'una secció, en l'ordre en què es declaren.</summary>
    public static IReadOnlyList<ConjuntSeuE> ConjuntsDe(string slug)
    {
        var visibles = SeuApiCatalog.GetVisibles().Select(a => a.Id).ToHashSet();
        return Conjunts
            .Where(c => string.Equals(c.Seccio, slug, StringComparison.OrdinalIgnoreCase) && visibles.Contains(c.ApiId))
            .ToList();
    }

    /// <summary>Seccions que tenen almenys un conjunt per mostrar.</summary>
    public static IReadOnlyList<SeccioSeuE> SeccionsAmbConjunts() =>
        Seccions.Where(s => ConjuntsDe(s.Slug).Count > 0).ToList();
}
