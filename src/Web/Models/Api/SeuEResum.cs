using System.Globalization;
using AppAjuntament.Models.Cido.Dto;
using AppAjuntament.Services;

namespace AppAjuntament.Models.Api;

/// <summary>Com s'ha de llegir la frase clau: ajuda a veure d'un cop d'ull si la notícia és bona o mereix atenció.</summary>
public enum TintSeuE
{
    Neutre,
    Bo,
    Atencio,
    Dolent
}

/// <summary>Una sèrie del gràfic. Un sol color serveix per a totes les barres; si en porta un per barra, es fa servir cadascun.</summary>
public sealed record SerieGraficSeuE(string Nom, IReadOnlyList<double?> Valors, IReadOnlyList<string> Colors);

/// <summary>
/// Gràfic de barres d'un conjunt. <c>barresH</c> són barres horitzontals (per comparar categories) i <c>barres</c>
/// verticals (per veure l'evolució en el temps). <paramref name="Format"/> és «euros» o «dies».
/// </summary>
public sealed record GraficSeuE(
    string Tipus,
    string Format,
    IReadOnlyList<string> Etiquetes,
    IReadOnlyList<SerieGraficSeuE> Series,
    bool Apilat = false,
    double? Limit = null,
    string? EtiquetaLimit = null);

/// <summary>Una etiqueta de color d'un element de llista («Vigent», «Oberta fins al…»).</summary>
public sealed record EtiquetaSeuE(string Text, TintSeuE Tint);

/// <summary>Una dada d'un element, amb el seu nom en llenguatge planer («Ofertes rebudes»: «2 empreses van presentar oferta»).</summary>
public sealed record DetallSeuE(string Etiqueta, string Valor);

/// <summary>
/// Un element d'una llista visual: títol, data, etiquetes d'estat i un botó amb el que fa l'enllaç. Si porta
/// <paramref name="Explicacio"/> o <paramref name="Detalls"/>, la fitxa es pot desplegar i no cal anar a cap altra web.
/// </summary>
public sealed record ElementLlistaSeuE(
    string Titol,
    string? Data,
    IReadOnlyList<EtiquetaSeuE> Etiquetes,
    string? Enllac,
    string? TextEnllac,
    string? Explicacio = null,
    IReadOnlyList<DetallSeuE>? Detalls = null,
    CidoReferencia? Cido = null);

/// <summary>
/// El que la ciutadania ha de llegir primer d'un conjunt: una frase que diu el que importa i, si escau, un gràfic i/o una
/// llista visual que substitueix la taula (que continua sent a la pàgina, plegada).
/// </summary>
public sealed record ResumSeuE(string Frase, TintSeuE Tint, GraficSeuE? Grafic, IReadOnlyList<ElementLlistaSeuE>? Llista = null);

/// <summary>
/// Converteix les files crues d'un conjunt de la seu-e en la frase i el gràfic que s'ensenyen abans de la taula.
/// La taula continua sent a la pàgina, per a qui vulgui el detall; però ningú no ha de «llegir» una taula per saber
/// si l'Ajuntament deu diners o triga massa a pagar.
/// </summary>
public static class SeuEResums
{
    private static readonly CultureInfo Ca = CultureInfo.GetCultureInfo("ca-ES");

    private const string ColorNeutre = "#0d6efd";
    private const string ColorBo = "#198754";
    private const string ColorDolent = "#dc3545";
    private const string ColorIngressos = "#198754";
    private const string ColorDespeses = "#fd7e14";

    /// <summary>Dies màxims de pagament a proveïdors que fixa la llei (Llei 15/2010).</summary>
    public const int MaximLegalPagament = 30;

    /// <summary>Quantes categories es dibuixen com a màxim en un gràfic de comparació.</summary>
    private const int MaximBarres = 8;

    public static ResumSeuE? Construeix(ConjuntSeuE conjunt, IReadOnlyList<Dictionary<string, object>> registres, int total, DateOnly avui)
    {
        if (registres.Count == 0) return null;

        return conjunt.ApiId switch
        {
            23 => Pressupost(registres),
            37 => Deute(registres),
            38 => Balanc(registres),
            34 => Pagament(registres),
            27 => CostServeis(registres),
            25 => Recaptacio(registres, previst: true),
            20 => Recaptacio(registres, previst: false),
            5 => Ofertes(registres, avui),
            8 => Processos(registres, total),
            10 => Ajuts(registres, total),
            6 => Plens(registres, total),
            1 => Contractes(registres),
            30 => Entitats(registres, total),
            26 => Transparencia(registres, total),
            33 => TipusImpostos(registres),
            _ when conjunt.Columnes.Any(c => c.Camp == "DATA_PUB") => Documents(conjunt, registres, total),
            _ => null
        };
    }

    // ---------- Pressupost ----------

    private static ResumSeuE? Pressupost(IReadOnlyList<Dictionary<string, object>> registres)
    {
        var files = registres
            .Select(r => (Tipus: SeuEFormat.Text(r, "TIPUS_PARTIDA")?.Trim().ToUpperInvariant(),
                          Nom: SeuEFormat.Text(r, "DESCRIPCIO")?.Trim(),
                          Import: Num(r, "IMPORT"),
                          Any: SeuEFormat.Text(r, "ANY_EXERCICI")))
            .Where(f => f.Nom != null && f.Import != null && f.Tipus is "I" or "D")
            .ToList();
        var ingressos = files.Where(f => f.Tipus == "I").OrderByDescending(f => f.Import).ToList();
        var despeses = files.Where(f => f.Tipus == "D").OrderByDescending(f => f.Import).ToList();
        if (ingressos.Count == 0 || despeses.Count == 0) return null;

        var totalIngressos = ingressos.Sum(f => f.Import!.Value);
        var totalDespeses = despeses.Sum(f => f.Import!.Value);
        var diferencia = Math.Abs(totalIngressos - totalDespeses);
        var any = files.Select(f => f.Any).FirstOrDefault(a => !string.IsNullOrEmpty(a));

        var frase = $"{(any == null ? "Enguany" : $"El {any}")} l'Ajuntament preveu ingressar {Euros(totalIngressos)} i gastar {Euros(totalDespeses)}.";
        if (diferencia <= Math.Max(totalIngressos, totalDespeses) * 0.01m)
            frase += " El pressupost està equilibrat: es gasta el que s'ingressa.";
        else if (totalIngressos > totalDespeses)
            frase += $" Té previst ingressar {Euros(diferencia)} més del que gastarà.";
        else
            frase += $" Té previst gastar {Euros(diferencia)} més del que ingressarà.";

        var etiquetes = ingressos.Concat(despeses).Select(f => Curta(f.Nom!)).ToList();
        var valorsIngressos = ingressos.Select(f => (double?)f.Import).Concat(despeses.Select(_ => (double?)null)).ToList();
        var valorsDespeses = ingressos.Select(_ => (double?)null).Concat(despeses.Select(f => (double?)f.Import)).ToList();
        var grafic = new GraficSeuE("barresH", "euros", etiquetes,
            new[]
            {
                new SerieGraficSeuE("Ingressos", valorsIngressos, new[] { ColorIngressos }),
                new SerieGraficSeuE("Despeses", valorsDespeses, new[] { ColorDespeses })
            }, Apilat: true);
        return new ResumSeuE(frase, TintSeuE.Neutre, grafic);
    }

    // ---------- Deute ----------

    private static ResumSeuE? Deute(IReadOnlyList<Dictionary<string, object>> registres)
    {
        var anys = registres
            .Select(r => (Any: Sencer(r, "ANY"), Valor: Num(r, "DEUTE_VIU")))
            .Where(x => x.Any != null && x.Valor != null)
            .Select(x => (Any: x.Any!.Value, Valor: x.Valor!.Value))
            .OrderByDescending(x => x.Any)
            .ToList();
        if (anys.Count == 0) return null;

        var ultim = anys[0];
        if (ultim.Valor == 0)
        {
            var seguits = anys.TakeWhile(x => x.Valor == 0).Count();
            var frase = $"A finals del {ultim.Any} l'Ajuntament no deu res als bancs";
            frase += seguits >= 2 ? $", i fa {seguits} anys seguits que és així." : ".";
            return new ResumSeuE(frase, TintSeuE.Bo, null);
        }

        decimal? valorPrevi = anys.Count > 1 ? anys[1].Valor : null;
        var anyPrevi = anys.Count > 1 ? anys[1].Any : 0;
        var fraseDeute = $"A finals del {ultim.Any} l'Ajuntament deu {Euros(ultim.Valor)} als bancs";
        var tint = TintSeuE.Neutre;
        if (valorPrevi is { } vp)
        {
            if (ultim.Valor < vp) { fraseDeute += $", {Euros(vp - ultim.Valor)} menys que el {anyPrevi}"; tint = TintSeuE.Bo; }
            else if (ultim.Valor > vp) { fraseDeute += $", {Euros(ultim.Valor - vp)} més que el {anyPrevi}"; tint = TintSeuE.Atencio; }
            else fraseDeute += $", igual que el {anyPrevi}";
        }
        fraseDeute += ".";

        var ascendents = anys.OrderBy(x => x.Any).ToList();
        var grafic = new GraficSeuE("barres", "euros", ascendents.Select(x => x.Any.ToString(CultureInfo.InvariantCulture)).ToList(),
            new[] { new SerieGraficSeuE("Deute viu", ascendents.Select(x => (double?)x.Valor).ToList(), new[] { ColorNeutre }) });
        return new ResumSeuE(fraseDeute, tint, grafic);
    }

    // ---------- Balanç (superàvit o dèficit) ----------

    private static ResumSeuE? Balanc(IReadOnlyList<Dictionary<string, object>> registres)
    {
        var tots = registres
            .Select(r => (Any: Sencer(r, "ANY"), Balanc: Num(r, "IMPORT_BALANC_NO_FINANCER")))
            .Where(x => x.Any != null)
            .Select(x => (Any: x.Any!.Value, x.Balanc))
            .OrderByDescending(x => x.Any)
            .ToList();
        var amb = tots.Where(x => x.Balanc != null).Select(x => (x.Any, Balanc: x.Balanc!.Value)).ToList();
        if (amb.Count == 0) return null;

        var (any, balanc) = amb[0];
        string frase;
        TintSeuE tint;
        if (balanc > 0)
        {
            frase = $"El {any} l'Ajuntament va ingressar {Euros(balanc)} més del que va gastar: va tancar l'any amb superàvit.";
            tint = TintSeuE.Bo;
        }
        else if (balanc < 0)
        {
            frase = $"El {any} l'Ajuntament va gastar {Euros(-balanc)} més del que va ingressar: va tancar l'any amb dèficit.";
            tint = TintSeuE.Dolent;
        }
        else
        {
            frase = $"El {any} l'Ajuntament va gastar exactament el que va ingressar.";
            tint = TintSeuE.Neutre;
        }

        var posteriors = tots.Where(x => x.Any > any).Select(x => x.Any).OrderBy(a => a).ToList();
        if (posteriors.Count > 0)
            frase += posteriors.Count == 1
                ? $" El {posteriors[0]} encara no té dades."
                : $" Del {posteriors[0]} al {posteriors[^1]} encara no hi ha dades.";

        var ascendents = amb.OrderBy(x => x.Any).ToList();
        var grafic = new GraficSeuE("barres", "euros", ascendents.Select(x => x.Any.ToString(CultureInfo.InvariantCulture)).ToList(),
            new[]
            {
                new SerieGraficSeuE("Balanç de l'any", ascendents.Select(x => (double?)x.Balanc).ToList(),
                    ascendents.Select(x => x.Balanc >= 0 ? ColorBo : ColorDolent).ToList())
            });
        return new ResumSeuE(frase, tint, grafic);
    }

    // ---------- Període mitjà de pagament ----------

    private static ResumSeuE? Pagament(IReadOnlyList<Dictionary<string, object>> registres)
    {
        var punts = registres
            .Select(r => (Data: Data(r, "DATA_ACTUALITZACIO"), Dies: Num(r, "PERIODE_MIG_PAGAMENT")))
            .Where(x => x.Data != null && x.Dies != null)
            .Select(x => (Data: x.Data!.Value, Dies: x.Dies!.Value))
            .OrderBy(x => x.Data)
            .ToList();
        if (punts.Count == 0) return null;

        var (data, dies) = punts[^1];
        string frase;
        TintSeuE tint;
        if (dies < 0)
        {
            frase = $"El període mitjà de pagament és de {Dies(dies)}; un valor negatiu vol dir que es paga abans del termini.";
            tint = TintSeuE.Bo;
        }
        else
        {
            var compleix = dies <= MaximLegalPagament;
            frase = $"L'Ajuntament triga de mitjana {Dies(dies)} a pagar una factura. El màxim que marca la llei són {MaximLegalPagament} dies, i " +
                    (compleix ? "ho compleix." : "ho supera.");
            tint = compleix ? TintSeuE.Bo : TintSeuE.Dolent;
        }
        frase += $" Dades de {data.ToString("MM/yyyy", Ca)}.";

        var recents = punts.TakeLast(12).ToList();
        var grafic = new GraficSeuE("barres", "dies", recents.Select(x => x.Data.ToString("MM/yyyy", Ca)).ToList(),
            new[]
            {
                new SerieGraficSeuE("Dies de mitjana per pagar", recents.Select(x => (double?)x.Dies).ToList(),
                    recents.Select(x => x.Dies <= MaximLegalPagament ? ColorBo : ColorDolent).ToList())
            }, Limit: MaximLegalPagament, EtiquetaLimit: $"Màxim legal: {MaximLegalPagament} dies");
        return new ResumSeuE(frase, tint, grafic);
    }

    // ---------- Cost dels serveis ----------

    private static ResumSeuE? CostServeis(IReadOnlyList<Dictionary<string, object>> registres)
    {
        var files = registres
            .Select(r => (Nom: SeuEFormat.Text(r, "DESCRIPCIO_SERVEI")?.Trim(), Cost: Num(r, "COST_EFECTIU"), Any: SeuEFormat.Text(r, "ANY")))
            .Where(f => !string.IsNullOrEmpty(f.Nom) && f.Cost != null)
            .Select(f => (Nom: f.Nom!, Cost: f.Cost!.Value, f.Any))
            .ToList();
        if (files.Count == 0) return null;

        var any = files.Select(f => f.Any).FirstOrDefault(a => !string.IsNullOrEmpty(a));
        var amb = files.Where(f => f.Cost > 0).ToList();
        // Un subservei («Medi ambient urbà: parcs…») pot estar ja comptat dins el servei que el conté: no se suma dues vegades.
        var pares = amb.Select(f => f.Nom).ToHashSet(StringComparer.OrdinalIgnoreCase);
        amb = amb.Where(f =>
        {
            var posicio = f.Nom.IndexOf(':');
            return posicio < 0 || !pares.Contains(f.Nom[..posicio].Trim());
        }).OrderByDescending(f => f.Cost).ToList();

        var queCosta = any == null ? "Aquest any" : $"El {any}";
        if (amb.Count == 0)
            return new ResumSeuE($"{queCosta} cap servei municipal té cost registrat.", TintSeuE.Neutre, null);

        var total = amb.Sum(f => f.Cost);
        var primer = amb[0];
        var nomPrimer = Servei(primer.Nom);
        var percentatge = (int)Math.Round(primer.Cost / total * 100m);
        var frase = amb.Count == 1
            ? $"{queCosta} l'Ajuntament va gastar {Euros(total)} en un sol servei municipal: {nomPrimer.ToLower(Ca)}."
            : $"{queCosta} l'Ajuntament va gastar {Euros(total)} a mantenir {amb.Count} serveis municipals. El que més costa és {nomPrimer.ToLower(Ca)}: {Euros(primer.Cost)}, un {percentatge}% del total.";

        var mostrats = amb.Take(MaximBarres).ToList();
        var grafic = new GraficSeuE("barresH", "euros", mostrats.Select(f => Curta(Servei(f.Nom))).ToList(),
            new[] { new SerieGraficSeuE("Cost de l'any", mostrats.Select(f => (double?)f.Cost).ToList(), new[] { ColorNeutre }) });
        return new ResumSeuE(frase, TintSeuE.Neutre, grafic);
    }

    // ---------- Recaptació (prevista o real) ----------

    private static ResumSeuE? Recaptacio(IReadOnlyList<Dictionary<string, object>> registres, bool previst)
    {
        var files = registres
            .Select(r => (Nom: SeuEFormat.Text(r, "DESC_ESTRUCTURA")?.Trim(), Import: Num(r, "IMPORT"), PerHabitant: Num(r, "EUROS_HABITANT"), Any: SeuEFormat.Text(r, "ANY")))
            .Where(f => !string.IsNullOrEmpty(f.Nom) && f.Import is > 0)
            .OrderByDescending(f => f.Import)
            .ToList();
        if (files.Count == 0) return null;

        var any = files.Select(f => f.Any).FirstOrDefault(a => !string.IsNullOrEmpty(a));
        var total = files.Sum(f => f.Import!.Value);
        var perHabitant = files.Where(f => f.PerHabitant != null).Sum(f => f.PerHabitant!.Value);
        var primer = files[0];

        var frase = $"{(any == null ? "Aquest any" : $"El {any}")} l'Ajuntament {(previst ? "preveu recaptar" : "va recaptar")} {Euros(total)} " +
                    "amb els impostos, taxes i preus públics principals" +
                    (perHabitant > 0 ? $", uns {Euros(perHabitant)} per habitant" : string.Empty) +
                    $". El que més hi aporta és «{primer.Nom}»: {Euros(primer.Import!.Value)}.";

        var mostrades = files.Take(MaximBarres).ToList();
        var grafic = new GraficSeuE("barresH", "euros", mostrades.Select(f => Curta(f.Nom!)).ToList(),
            new[] { new SerieGraficSeuE(previst ? "Previst" : "Recaptat", mostrades.Select(f => (double?)f.Import).ToList(), new[] { ColorNeutre }) });
        return new ResumSeuE(frase, TintSeuE.Neutre, grafic);
    }

    // ---------- Feina, plens, contractes, entitats, transparència ----------

    private static ResumSeuE? Ofertes(IReadOnlyList<Dictionary<string, object>> registres, DateOnly avui)
    {
        var ofertes = registres
            .Select(r => (Titol: SeuEFormat.Text(r, "RESUM")?.Trim(), Publicada: Data(r, "DATA_PUB"), Termini: Data(r, "TERMINI_PRESENTACIO"),
                          Enllac: Enllac(r, "ENLLAÇ")))
            .Where(o => !string.IsNullOrEmpty(o.Titol))
            .ToList();

        var llista = ofertes.Select(o =>
        {
            var etiquetes = new List<EtiquetaSeuE>();
            if (o.Termini is { } t)
            {
                var dies = DateOnly.FromDateTime(t).DayNumber - avui.DayNumber;
                if (dies >= 0)
                {
                    etiquetes.Add(new EtiquetaSeuE($"Oberta fins al {t.ToString("dd/MM/yyyy", Ca)}", TintSeuE.Bo));
                    if (dies <= 7) etiquetes.Add(new EtiquetaSeuE(dies == 0 ? "Acaba avui" : dies == 1 ? "Queda 1 dia" : $"Queden {dies} dies", TintSeuE.Atencio));
                }
                else etiquetes.Add(new EtiquetaSeuE("Tancada", TintSeuE.Neutre));
            }
            else etiquetes.Add(new EtiquetaSeuE("Mira els detalls per al termini", TintSeuE.Neutre));

            return new ElementLlistaSeuE(o.Titol!, o.Publicada is { } p ? $"Publicada el {p.ToString("dd/MM/yyyy", Ca)}" : null,
                etiquetes, o.Enllac, "Veure les bases", Cido: CidoReferencia.Desde(o.Enllac));
        }).ToList();

        var obertes = ofertes.Where(o => o.Termini is { } t && DateOnly.FromDateTime(t) >= avui)
            .Select(o => o.Termini!.Value).OrderBy(t => t).ToList();
        if (obertes.Count > 0)
        {
            var frase = obertes.Count == 1
                ? "Ara mateix hi ha 1 oferta de feina oberta."
                : $"Ara mateix hi ha {obertes.Count} ofertes de feina obertes.";
            frase += $" El termini més proper per demanar-la acaba el {obertes[0].ToString("dd/MM/yyyy", Ca)}.";
            return new ResumSeuE(frase, TintSeuE.Bo, null, llista);
        }

        // Una oferta recent pot no indicar el termini: no es pot dir que està tancada.
        var recentSenseTermini = ofertes
            .Where(o => o.Termini == null && o.Publicada is { } p && DateOnly.FromDateTime(p) >= avui.AddDays(-30))
            .OrderByDescending(o => o.Publicada).FirstOrDefault();
        if (recentSenseTermini.Titol != null)
        {
            var frase = $"No hi ha cap oferta amb el termini obert. L'última, «{Curta(recentSenseTermini.Titol, 90)}», es va publicar el " +
                        $"{recentSenseTermini.Publicada!.Value.ToString("dd/MM/yyyy", Ca)} i no indica el termini: mira'n els detalls.";
            return new ResumSeuE(frase, TintSeuE.Atencio, null, llista);
        }

        var ultima = ofertes.Where(o => o.Publicada != null).Select(o => o.Publicada!.Value).OrderByDescending(d => d).FirstOrDefault();
        var tancada = "Ara mateix no hi ha cap oferta de feina oberta.";
        if (ultima != default) tancada += $" L'última es va publicar el {ultima.ToString("dd/MM/yyyy", Ca)}.";
        return new ResumSeuE(tancada, TintSeuE.Neutre, null, llista);
    }

    private static ResumSeuE? Processos(IReadOnlyList<Dictionary<string, object>> registres, int total)
    {
        var processos = registres
            .Select(r => (Titol: SeuEFormat.Text(r, "RESUM")?.Trim(), Data: Data(r, "DATA_PUB"), Estat: SeuEFormat.Text(r, "ESTAT")?.Trim(),
                          Enllac: Enllac(r, "ENLLAÇ")))
            .Where(p => !string.IsNullOrEmpty(p.Titol))
            .OrderByDescending(p => p.Data)
            .ToList();
        if (processos.Count == 0) return null;

        var ultim = processos[0];
        var frase = $"S'han publicat {Math.Max(total, processos.Count)} processos de selecció. L'últim és «{Curta(ultim.Titol!, 90)}»" +
                    (string.IsNullOrEmpty(ultim.Estat) ? "." : $" i està {ultim.Estat.ToLower(Ca)}.");
        var llista = processos.Select(p => new ElementLlistaSeuE(p.Titol!,
            p.Data is { } d ? $"Publicat el {d.ToString("dd/MM/yyyy", Ca)}" : null,
            string.IsNullOrEmpty(p.Estat) ? Array.Empty<EtiquetaSeuE>()
                : new[] { new EtiquetaSeuE(p.Estat, p.Estat.Equals("Resolt", StringComparison.OrdinalIgnoreCase) ? TintSeuE.Bo : TintSeuE.Neutre) },
            p.Enllac, "Veure el resultat", Cido: CidoReferencia.Desde(p.Enllac))).ToList();
        return new ResumSeuE(frase, TintSeuE.Neutre, null, llista);
    }

    private static ResumSeuE? Ajuts(IReadOnlyList<Dictionary<string, object>> registres, int total)
    {
        var ajuts = registres
            .Select(r => (Titol: SeuEFormat.Text(r, "RESUM")?.Trim(), Data: Data(r, "DATA_PUB"), Tipus: SeuEFormat.Text(r, "TIPUS_SUBVENCIO")?.Trim(),
                          Estat: SeuEFormat.Text(r, "ESTAT")?.Trim(), Enllac: Enllac(r, "ENLLAÇ")))
            .Where(a => !string.IsNullOrEmpty(a.Titol))
            .OrderByDescending(a => a.Data)
            .ToList();
        if (ajuts.Count == 0) return null;

        static bool Oberta(string? estat) =>
            estat != null && estat.Contains("obert", StringComparison.OrdinalIgnoreCase) && !estat.Contains("tancat", StringComparison.OrdinalIgnoreCase);

        var obertes = ajuts.Count(a => Oberta(a.Estat));
        string frase;
        TintSeuE tint;
        if (obertes > 0)
        {
            frase = obertes == 1 ? "Ara mateix hi ha 1 ajut amb el termini obert." : $"Ara mateix hi ha {obertes} ajuts amb el termini obert.";
            tint = TintSeuE.Bo;
        }
        else
        {
            frase = $"Ara mateix cap ajut té el termini obert. L'últim publicat és «{Curta(ajuts[0].Titol!, 90)}»" +
                    (ajuts[0].Data is { } d ? $", del {d.ToString("dd/MM/yyyy", Ca)}." : ".");
            tint = TintSeuE.Neutre;
        }
        frase += $" En total n'hi ha {Math.Max(total, ajuts.Count)} de publicats.";

        var llista = ajuts.Select(a =>
        {
            var etiquetes = new List<EtiquetaSeuE>();
            if (!string.IsNullOrEmpty(a.Tipus)) etiquetes.Add(new EtiquetaSeuE(a.Tipus, TintSeuE.Neutre));
            if (!string.IsNullOrEmpty(a.Estat)) etiquetes.Add(new EtiquetaSeuE(a.Estat, Oberta(a.Estat) ? TintSeuE.Bo : TintSeuE.Neutre));
            return new ElementLlistaSeuE(a.Titol!, a.Data is { } dd ? $"Publicat el {dd.ToString("dd/MM/yyyy", Ca)}" : null, etiquetes, a.Enllac, "Veure les bases", Cido: CidoReferencia.Desde(a.Enllac));
        }).ToList();
        return new ResumSeuE(frase, tint, null, llista);
    }

    private static ResumSeuE? Plens(IReadOnlyList<Dictionary<string, object>> registres, int total)
    {
        var plens = registres
            .Select(r => (Data: Data(r, "DATA_ACORD"), Tipus: SeuEFormat.Text(r, "TIPUS")?.Trim(), Acta: Enllac(r, "ENLLAÇ_ACTA")))
            .Where(x => x.Data != null)
            .OrderByDescending(x => x.Data)
            .ToList();
        if (plens.Count == 0) return null;

        var ultim = plens[0];
        var frase = $"L'últim ple amb acta publicada va ser el {ultim.Data!.Value.ToString("dd/MM/yyyy", Ca)}";
        if (!string.IsNullOrEmpty(ultim.Tipus)) frase += $" ({ultim.Tipus.ToLower(Ca)})";
        frase += ".";
        if (total > 1) frase += $" S'han publicat {total} actes en total.";

        var llista = plens.Select(p => new ElementLlistaSeuE($"Ple del {p.Data!.Value.ToString("dd/MM/yyyy", Ca)}", null,
            string.IsNullOrEmpty(p.Tipus) ? Array.Empty<EtiquetaSeuE>() : new[] { new EtiquetaSeuE(p.Tipus, TintSeuE.Neutre) },
            p.Acta, "Llegeix l'acta")).ToList();
        return new ResumSeuE(frase, TintSeuE.Neutre, null, llista);
    }

    private static ResumSeuE? Contractes(IReadOnlyList<Dictionary<string, object>> registres)
    {
        var contractes = registres
            .Where(r => !string.IsNullOrWhiteSpace(SeuEFormat.Text(r, "DENOMINACIO")) && Num(r, "IMPORT_ADJUDICACIO_AMB_IVA") != null)
            .OrderByDescending(r => Data(r, "DATA_ADJUDICACIO_CONTRACTE"))
            .ToList();
        if (contractes.Count == 0) return null;

        var total = contractes.Sum(r => Num(r, "IMPORT_ADJUDICACIO_AMB_IVA")!.Value);
        var recent = contractes[0];
        var titolRecent = Curta(NormalitzaTitol(SeuEFormat.Text(recent, "DENOMINACIO")!, SeuEFormat.Text(recent, "NOM_ORGAN")), 110);
        var adjudicatari = SeuEFormat.Text(recent, "DENOMINACIO_ADJUDICATARI")?.Trim();
        var importRecent = Euros(Num(recent, "IMPORT_ADJUDICACIO_AMB_IVA")!.Value);
        var aQui = string.IsNullOrEmpty(adjudicatari) ? string.Empty : $", adjudicat a {adjudicatari}";

        var frase = contractes.Count == 1
            ? $"L'únic contracte publicat és «{titolRecent}»{aQui}, per {importRecent} (IVA inclòs)."
            : $"L'Ajuntament té {contractes.Count} contractes publicats, per un total de {Euros(total)} (IVA inclòs). " +
              $"El més recent és «{titolRecent}»{aQui}, per {importRecent}.";

        var llista = contractes.Select(FitxaContracte).ToList();
        return new ResumSeuE(frase, TintSeuE.Neutre, null, llista);
    }

    /// <summary>
    /// La fitxa d'un contracte, perquè ningú hagi d'anar a una altra web per saber què s'ha fet, qui ho fa i quant costa.
    /// Només es mostra el que l'API informa.
    /// </summary>
    private static ElementLlistaSeuE FitxaContracte(Dictionary<string, object> r)
    {
        var titol = NormalitzaTitol(SeuEFormat.Text(r, "DENOMINACIO")!.Trim(), SeuEFormat.Text(r, "NOM_ORGAN"));
        var adjudicat = Num(r, "IMPORT_ADJUDICACIO_AMB_IVA")!.Value;
        var adjudicatSenseIva = Num(r, "IMPORT_ADJUDICACIO_SENSE_IVA");
        var sortida = Num(r, "PRESSUPOST_LICITACIO_AMB_IVA");
        var tipus = SeuEFormat.Text(r, "TIPUS_CONTRACTE")?.Trim();
        var fase = SeuEFormat.Text(r, "FASE_PUBLICACIO")?.Trim();
        var signat = fase != null && fase.Contains("formalit", StringComparison.OrdinalIgnoreCase);
        var dataAdjudicacio = Data(r, "DATA_ADJUDICACIO_CONTRACTE");
        var dataFormalitzacio = Data(r, "DATA_FORMALITZACIO_CONTRACTE");

        var etiquetes = new List<EtiquetaSeuE> { new(Euros(adjudicat) + " amb IVA", TintSeuE.Neutre) };
        if (!string.IsNullOrEmpty(tipus)) etiquetes.Add(new EtiquetaSeuE(tipus, TintSeuE.Neutre));
        etiquetes.Add(signat ? new EtiquetaSeuE("Contracte signat", TintSeuE.Bo) : new EtiquetaSeuE("Empresa triada, pendent de signar", TintSeuE.Atencio));

        var detalls = new List<DetallSeuE>();
        void Afegeix(string etiqueta, string? valor)
        {
            if (!string.IsNullOrWhiteSpace(valor)) detalls.Add(new DetallSeuE(etiqueta, valor.Trim()));
        }

        Afegeix("Adjudicat a", SeuEFormat.Text(r, "DENOMINACIO_ADJUDICATARI"));
        var tipusEmpresa = SeuEFormat.Text(r, "TIPUS_EMPRESA")?.Trim();
        if (!string.IsNullOrEmpty(tipusEmpresa)) Afegeix("Tipus d'empresa", tipusEmpresa);

        Afegeix("Import adjudicat", adjudicatSenseIva != null
            ? $"{Euros(adjudicat)} amb IVA ({Euros(adjudicatSenseIva.Value)} sense IVA)"
            : $"{Euros(adjudicat)} amb IVA");

        if (sortida is > 0)
        {
            Afegeix("Pressupost de sortida", $"{Euros(sortida.Value)} amb IVA");
            var diferencia = sortida.Value - adjudicat;
            var percentatge = Math.Abs(diferencia) / sortida.Value * 100m;
            if (diferencia > 0)
                Afegeix("Respecte al pressupost de sortida", $"S'ha adjudicat per {Euros(diferencia)} menys ({percentatge.ToString("0.#", Ca)}% menys)");
            else if (diferencia < 0)
                Afegeix("Respecte al pressupost de sortida", $"S'ha adjudicat per {Euros(-diferencia)} més ({percentatge.ToString("0.#", Ca)}% més)");
            else
                Afegeix("Respecte al pressupost de sortida", "S'ha adjudicat pel mateix import");
        }

        var ofertes = Num(r, "OFERTES_REBUDES") is { } nOfertes ? (int?)Math.Round(nOfertes) : null;
        if (ofertes != null) Afegeix("Ofertes rebudes", ofertes == 1 ? "1 empresa va presentar oferta" : $"{ofertes} empreses van presentar oferta");

        var procediment = SeuEFormat.Text(r, "PROCEDIMENT")?.Trim();
        if (!string.IsNullOrEmpty(procediment))
        {
            var explicacio = ExplicaProcediment(procediment);
            Afegeix("Com s'ha escollit l'empresa", explicacio == null ? procediment : $"{procediment}: {explicacio}");
        }

        Afegeix("Durada", SeuEFormat.Text(r, "DURADA_CONTRACTE"));
        Afegeix("On es fa", SeuEFormat.Text(r, "LLOC_EXECUCIO"));
        if (dataAdjudicacio is { } da) Afegeix("Empresa triada el", da.ToString("dd/MM/yyyy", Ca));
        if (dataFormalitzacio is { } df) Afegeix("Contracte signat el", df.ToString("dd/MM/yyyy", Ca));

        return new ElementLlistaSeuE(titol,
            dataAdjudicacio is { } d ? $"Adjudicat el {d.ToString("dd/MM/yyyy", Ca)}" : null,
            etiquetes,
            Enllac(r, "ENLLAC_PUBLICACIO"),
            "Fitxa oficial",
            Explicacio: SeuEFormat.Text(r, "OBJECTE_CONTRACTE")?.Trim(),
            Detalls: detalls);
    }

    /// <summary>
    /// Què vol dir cada procediment de contractació, en poques paraules. Si no el coneixem, es mostra tal com ve de l'API.
    /// L'ordre importa: els noms més específics van abans dels que els contenen.
    /// </summary>
    private static string? ExplicaProcediment(string procediment)
    {
        var p = procediment.ToLowerInvariant();
        if (p.Contains("simplificat abreujat")) return "versió encara més àgil de l'obert, per a contractes de valor petit; qualsevol empresa pot presentar oferta";
        if (p.Contains("simplificat")) return "qualsevol empresa pot presentar oferta, amb tràmits més àgils";
        if (p.Contains("sense publicitat")) return "l'Ajuntament negocia directament amb una o més empreses, sense anunci públic";
        if (p.Contains("negociat")) return "l'Ajuntament negocia les condicions amb les empreses que presenten oferta";
        if (p.Contains("restringit")) return "només poden presentar oferta les empreses que l'Ajuntament convida després de seleccionar-les";
        if (p.Contains("menor")) return "contracte d'import molt petit que s'adjudica directament";
        if (p.Contains("obert")) return "qualsevol empresa interessada pot presentar oferta";
        return null;
    }

    /// <summary>
    /// Alguns títols arriben tot en majúscules; llegits en veu alta són un crit. Es passen a frase normal
    /// («OBRES PER ARRANJAMENTS…» → «Obres per arranjaments…») i el nom del municipi, que surt de l'òrgan contractant
    /// («Ajuntament de Santa Maria de Martorelles»), recupera la seva escriptura. Els que ja porten minúscules no es toquen.
    /// </summary>
    private static string NormalitzaTitol(string text, string? nomOrgan = null)
    {
        var lletres = text.Where(char.IsLetter).ToList();
        if (lletres.Count == 0 || lletres.Any(char.IsLower)) return text;

        var resultat = text.ToLower(Ca);
        const string prefix = "Ajuntament de ";
        if (nomOrgan != null && nomOrgan.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            var municipi = nomOrgan[prefix.Length..].Trim();
            if (municipi.Length > 0) resultat = resultat.Replace(municipi.ToLower(Ca), municipi, StringComparison.Ordinal);
        }
        return char.ToUpper(resultat[0], Ca) + resultat[1..];
    }

    private static ResumSeuE? Entitats(IReadOnlyList<Dictionary<string, object>> registres, int total)
    {
        var entitats = registres
            .Select(r => (Nom: SeuEFormat.Text(r, "NOM_ENS_ON_PARTICIPA")?.Trim(), Tipus: SeuEFormat.Text(r, "TIPUS_ENS_ON_PARTICIPA")?.Trim()))
            .Where(e => !string.IsNullOrEmpty(e.Nom))
            .ToList();
        if (entitats.Count == 0) return null;

        var perTipus = entitats.Where(e => !string.IsNullOrEmpty(e.Tipus)).GroupBy(e => e.Tipus!).OrderByDescending(g => g.Count()).ToList();
        var quants = Math.Max(total, entitats.Count);
        var frase = quants == 1
            ? "L'Ajuntament participa en 1 entitat amb altres administracions."
            : $"L'Ajuntament participa en {quants} entitats amb altres administracions";
        if (quants > 1)
        {
            var parts = perTipus.Select(g => $"{g.Count()} {g.Key.ToLower(Ca)}").ToList();
            frase += parts.Count == 0 ? "."
                : ": " + (parts.Count == 1 ? parts[0] : string.Join(", ", parts.Take(parts.Count - 1)) + " i " + parts[^1]) + ".";
        }

        GraficSeuE? grafic = perTipus.Count > 1
            ? new GraficSeuE("barresH", "numero", perTipus.Select(g => g.Key).ToList(),
                new[] { new SerieGraficSeuE("Entitats", perTipus.Select(g => (double?)g.Count()).ToList(), new[] { ColorNeutre }) })
            : null;
        var llista = entitats.Select(e => new ElementLlistaSeuE(e.Nom!, null,
            string.IsNullOrEmpty(e.Tipus) ? Array.Empty<EtiquetaSeuE>() : new[] { new EtiquetaSeuE(e.Tipus, TintSeuE.Neutre) }, null, null)).ToList();
        return new ResumSeuE(frase, TintSeuE.Neutre, grafic, llista);
    }

    /// <summary>
    /// Informacions que la llei obliga a publicar al portal de transparència, per tema: quantes ja són publicades.
    /// Només es calcula si es tenen totes les files; amb dades tallades el recompte enganyaria.
    /// </summary>
    private static ResumSeuE? Transparencia(IReadOnlyList<Dictionary<string, object>> registres, int total)
    {
        if (registres.Count < total) return null;

        var files = registres
            .Select(r => (Tema: SeuEFormat.Text(r, "NOMFAMILIA")?.Trim(), Publicada: EsSi(SeuEFormat.Text(r, "VISIBLE"))))
            .Where(f => !string.IsNullOrEmpty(f.Tema))
            .ToList();
        if (files.Count == 0) return null;

        var publicades = files.Count(f => f.Publicada);
        var percentatge = (int)Math.Round(publicades * 100.0 / files.Count);
        var frase = $"L'Ajuntament publica {publicades} de les {files.Count} informacions que la llei li obliga a publicar ({percentatge}%).";
        frase += files.Count == publicades ? " Ho té tot publicat." : $" Falten {files.Count - publicades} per publicar.";

        var temes = files.GroupBy(f => f.Tema!).OrderByDescending(g => g.Count()).ToList();
        var grafic = new GraficSeuE("barresH", "numero", temes.Select(g => Curta(g.Key)).ToList(),
            new[]
            {
                new SerieGraficSeuE("Publicades", temes.Select(g => (double?)g.Count(f => f.Publicada)).ToList(), new[] { ColorBo }),
                new SerieGraficSeuE("Pendents de publicar", temes.Select(g => (double?)g.Count(f => !f.Publicada)).ToList(), new[] { ColorDespeses })
            }, Apilat: true);
        return new ResumSeuE(frase, percentatge >= 90 ? TintSeuE.Bo : TintSeuE.Atencio, grafic);
    }

    /// <summary>
    /// El tipus de l'IBI urbana, que és el que més persones es pregunten: es dóna com a percentatge del valor cadastral.
    /// Només es mostra si el valor és un percentatge versemblant; altrament la taula parla per si sola.
    /// </summary>
    private static ResumSeuE? TipusImpostos(IReadOnlyList<Dictionary<string, object>> registres)
    {
        var ibi = registres
            .Select(r => (Nom: SeuEFormat.Text(r, "DESC_ESTRUCTURA")?.Trim(), Valor: Num(r, "IMPORT"), Any: SeuEFormat.Text(r, "ANY")))
            .FirstOrDefault(f => f.Nom != null && f.Valor is > 0 and <= 3
                                 && f.Nom.Contains("immobles", StringComparison.OrdinalIgnoreCase)
                                 && f.Nom.Contains("urbana", StringComparison.OrdinalIgnoreCase));
        if (ibi.Valor == null) return null;

        var valor = ibi.Valor.Value.ToString("0.##", Ca);
        var frase = $"{(string.IsNullOrEmpty(ibi.Any) ? "Enguany" : $"El {ibi.Any}")} el tipus de l'IBI urbana és del {valor}%: " +
                    $"per cada 100 € de valor cadastral es paguen {valor} € a l'any.";
        return new ResumSeuE(frase, TintSeuE.Neutre, null);
    }

    // ---------- Documents (normes, calendaris, expedients…) ----------

    private static ResumSeuE? Documents(ConjuntSeuE conjunt, IReadOnlyList<Dictionary<string, object>> registres, int total)
    {
        var teVigencia = conjunt.Columnes.Any(c => c.Camp == "VIGENT");
        var files = registres
            .Select(r => (Resum: SeuEFormat.Text(r, "RESUM")?.Trim(), Data: Data(r, "DATA_PUB"), Vigent: EsSi(SeuEFormat.Text(r, "VIGENT")),
                          Enllac: Enllac(r, "ENLLAÇ")))
            .Where(f => !string.IsNullOrEmpty(f.Resum) && f.Data != null)
            .OrderByDescending(f => f.Data)
            .ToList();
        if (files.Count == 0) return null;

        var quants = Math.Max(total, files.Count);
        var inici = quants == 1 ? "S'ha publicat 1 document." : $"S'han publicat {quants} documents.";

        var vigent = teVigencia ? files.FirstOrDefault(f => f.Vigent) : default;
        var (resum, data, esVigent, _) = vigent.Resum != null ? vigent : files[0];
        var frase = esVigent
            ? $"{inici} El vigent és «{Curta(resum!, 110)}», publicat el {data!.Value.ToString("dd/MM/yyyy", Ca)}."
            : $"{inici} El més recent és «{Curta(resum!, 110)}», publicat el {data!.Value.ToString("dd/MM/yyyy", Ca)}.";

        var llista = files.Select(f =>
        {
            var etiquetes = new List<EtiquetaSeuE>();
            if (teVigencia) etiquetes.Add(f.Vigent ? new EtiquetaSeuE("Vigent", TintSeuE.Bo) : new EtiquetaSeuE("Anterior", TintSeuE.Neutre));
            return new ElementLlistaSeuE(f.Resum!, $"Publicat el {f.Data!.Value.ToString("dd/MM/yyyy", Ca)}", etiquetes, f.Enllac, "Llegeix el text oficial", Cido: CidoReferencia.Desde(f.Enllac));
        }).ToList();
        return new ResumSeuE(frase, TintSeuE.Neutre, null, llista);
    }

    // ---------- Ajudants ----------

    /// <summary>Imports amb el format català: «1.069.141 €».</summary>
    public static string Euros(decimal import) => import.ToString("N0", Ca) + " €";

    private static string Dies(decimal dies) => dies.ToString("0.##", Ca) + (dies == 1 ? " dia" : " dies");

    private static decimal? Num(Dictionary<string, object> registre, string camp) =>
        EconomiaService.TryParseImport(SeuEFormat.Text(registre, camp), out var valor) ? valor : null;

    /// <summary>L'adreça d'un camp només si és http/https: l'API és externa i no s'hi confia cap altre esquema.</summary>
    private static string? Enllac(Dictionary<string, object> registre, string camp) =>
        SeuEFormat.EsUrlHttp(SeuEFormat.Text(registre, camp)?.Trim() ?? string.Empty, out var url) ? url : null;

    private static int? Sencer(Dictionary<string, object> registre, string camp) =>
        int.TryParse(SeuEFormat.Text(registre, camp)?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var valor) ? valor : null;

    private static DateTime? Data(Dictionary<string, object> registre, string camp) =>
        DateTime.TryParse(SeuEFormat.Text(registre, camp), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var data) ? data : null;

    private static bool EsSi(string? text) =>
        text != null && (text.Equals("true", StringComparison.OrdinalIgnoreCase) || text == "1" || text.Equals("sí", StringComparison.OrdinalIgnoreCase)
                         || text.Equals("si", StringComparison.OrdinalIgnoreCase) || text.Equals("s", StringComparison.OrdinalIgnoreCase));

    private static string Servei(string nom) => SeuEFormat.Cela(new ColumnaSeuE("N", "N", TipusColumna.ServeiMunicipal),
        new Dictionary<string, object> { ["N"] = nom }).Text;

    /// <summary>Etiquetes llargues retallades perquè càpiguen a l'eix del gràfic.</summary>
    private static string Curta(string text, int maxim = 46) =>
        text.Length <= maxim ? text : text[..(maxim - 1)].TrimEnd() + "…";
}
