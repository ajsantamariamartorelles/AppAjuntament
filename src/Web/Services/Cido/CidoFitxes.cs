using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using AppAjuntament.Models.Api;
using AppAjuntament.Models.Cido.Dto;

namespace AppAjuntament.Services.Cido;

/// <summary>
/// Converteix les respostes JSON:API del CIDO en la fitxa que veu la ciutadania. És lògica pura (sense xarxa), així
/// es pot provar amb respostes reals. Les dades del CIDO arriben amb entitats HTML (<c>&amp;apos;</c>) i alguns camps
/// amb brossa; tot el text es neteja i només es mostra el que té valor.
/// </summary>
public static partial class CidoFitxes
{
    private static readonly CultureInfo Ca = CultureInfo.GetCultureInfo("ca-ES");
    private const int MaximDocuments = 30;

    /// <param name="principal">Resposta de <c>/entitat/id</c> (l'arrel, amb <c>data.attributes</c>).</param>
    /// <param name="documents">Resposta de <c>/entitat/id/documents</c>.</param>
    /// <param name="beneficiaris">Resposta de <c>/subvencions/id/beneficiaris</c> (només ajuts).</param>
    /// <param name="materies">Resposta de <c>/subvencions/id/materies</c> (només ajuts).</param>
    public static FitxaCidoDto? Construeix(TipusCido tipus, JsonElement principal, JsonElement? documents,
        JsonElement? beneficiaris = null, JsonElement? materies = null)
    {
        if (!principal.TryGetProperty("data", out var dada) || dada.ValueKind != JsonValueKind.Object
            || !dada.TryGetProperty("attributes", out var a) || a.ValueKind != JsonValueKind.Object)
            return null;

        var titol = Text(a, "titol");
        if (titol == null) return null;

        var detalls = new List<DetallSeuE>();
        void Afegeix(string etiqueta, string? valor)
        {
            if (!string.IsNullOrWhiteSpace(valor)) detalls.Add(new DetallSeuE(etiqueta, valor));
        }

        string? tramit = null;
        switch (tipus)
        {
            case TipusCido.Oposicio:
                Afegeix("Estat", Text(a, "estat"));
                Afegeix("Termini", Termini(a));
                Afegeix("Places", Places(a));
                if (Bool(a, "borsaTreball") == true) Afegeix("Tipus de procés", "Borsa de treball");
                Afegeix("Tipus de personal", Text(a, "tipusPersonal"));
                Afegeix("Sistema de selecció", Text(a, "sistemaSeleccio"));
                var titulacio = Text(a, "titulacioRequerida");
                var grup = Text(a, "grupTitulacio");
                Afegeix("Titulació requerida", titulacio == null ? null : grup == null ? titulacio : $"{titulacio} ({grup})");
                Afegeix("Altres requisits", Text(a, "altresRequisits"));
                Afegeix("Data de la prova", DataText(Text(a, "dataProva")));
                Afegeix("Observacions", Text(a, "observacions"));
                tramit = Enllac(a, "accesTramit");
                break;

            case TipusCido.Subvencio:
                Afegeix("Estat", Text(a, "estat"));
                Afegeix("Tipus", Text(a, "tipusSubvencio"));
                var dataLimit = DataText(Text(a, "dataFinalitzacio"));
                Afegeix("Data límit", dataLimit);
                Afegeix("Termini", Text(a, "observacionsTermini"));
                Afegeix("Qui ho pot demanar", Llista(beneficiaris, "beneficiari"));
                Afegeix("Matèria", Llista(materies, "materia"));
                Afegeix("Observacions", Text(a, "observacions"));
                tramit = Enllac(a, "accesTramit");
                break;

            default:
                var vigent = Bool(a, "esVigent");
                if (vigent != null) Afegeix("Vigent", vigent == true ? "Sí" : "No");
                Afegeix("Observacions", Text(a, "observacions"));
                break;
        }

        // No s'ofereix el tràmit d'una convocatòria que ja no admet sol·licituds.
        if (Text(a, "estat") is { } estat && estat.Contains("tancat", StringComparison.OrdinalIgnoreCase)) tramit = null;

        return new FitxaCidoDto(titol, detalls, Documents(documents), tramit, Enllac(a, "urlCido"));
    }

    private static IReadOnlyList<DocumentCidoDto> Documents(JsonElement? resposta)
    {
        if (resposta is not { } r || !r.TryGetProperty("data", out var llista) || llista.ValueKind != JsonValueKind.Array)
            return Array.Empty<DocumentCidoDto>();

        var documents = new List<(DateTime? Data, DocumentCidoDto Document)>();
        foreach (var element in llista.EnumerateArray())
        {
            if (!element.TryGetProperty("attributes", out var a) || a.ValueKind != JsonValueKind.Object) continue;
            var resum = Text(a, "resum");
            if (resum == null) continue;

            var data = Text(a, "dataPublicacio");
            var observacionsFase = Text(a, "observacionsFase");
            var fase = Text(a, "fase");
            if (fase != null && observacionsFase != null) fase = $"{fase}: {observacionsFase}";

            documents.Add((DateTime.TryParse(data, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null,
                new DocumentCidoDto(resum, DataText(data), fase, Enllac(a, "urlHtml") ?? Enllac(a, "urlPdf"), Bool(a, "esVigent"))));
        }

        return documents.OrderByDescending(x => x.Data).Take(MaximDocuments).Select(x => x.Document).ToList();
    }

    private static string? Termini(JsonElement a)
    {
        var fins = DataText(Text(a, "dataFinalitzacio"));
        var observacions = Text(a, "observacionsTermini");
        if (fins != null && observacions != null) return $"Fins al {fins}. {observacions}";
        if (fins != null) return $"Fins al {fins}";
        return observacions;
    }

    private static string? Places(JsonElement a)
    {
        var n = Sencer(a, "numPlaces");
        if (n is not > 0) return null;
        var text = n == 1 ? "1 plaça" : $"{n} places";
        if (Sencer(a, "placesReservadesDiscapacitat") is > 0 and var r)
            text += r == 1 ? ", 1 reservada a persones amb discapacitat" : $", {r} reservades a persones amb discapacitat";
        return text;
    }

    private static string? Llista(JsonElement? resposta, string camp)
    {
        if (resposta is not { } r || !r.TryGetProperty("data", out var llista) || llista.ValueKind != JsonValueKind.Array) return null;
        var valors = llista.EnumerateArray()
            .Select(e => e.TryGetProperty("attributes", out var a) && a.ValueKind == JsonValueKind.Object ? Text(a, camp) : null)
            .Where(v => v != null)
            .Distinct()
            .ToList();
        return valors.Count == 0 ? null : string.Join(", ", valors);
    }

    // ---------- Lectura segura del JSON ----------

    /// <summary>
    /// El text d'un camp, sense entitats HTML ni etiquetes i amb els espais normalitzats; null si és buit.
    /// El camp «anunciant» d'alguns anuncis porta HTML trencat: no s'utilitza enlloc.
    /// </summary>
    private static string? Text(JsonElement a, string camp)
    {
        if (!a.TryGetProperty(camp, out var v)) return null;
        var text = v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Number => v.GetRawText(),
            _ => null
        };
        if (string.IsNullOrWhiteSpace(text)) return null;

        text = WebUtility.HtmlDecode(Etiquetes().Replace(text, " "));
        text = Espais().Replace(text, " ").Trim();
        return text.Length == 0 ? null : text;
    }

    private static int? Sencer(JsonElement a, string camp) =>
        a.TryGetProperty(camp, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;

    private static bool? Bool(JsonElement a, string camp)
    {
        if (!a.TryGetProperty(camp, out var v)) return null;
        return v.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String => v.GetString() switch
            {
                var s when string.Equals(s, "true", StringComparison.OrdinalIgnoreCase) || s == "S" || s == "1" => true,
                var s when string.Equals(s, "false", StringComparison.OrdinalIgnoreCase) || s == "N" || s == "0" => false,
                _ => null
            },
            _ => null
        };
    }

    /// <summary>L'adreça d'un camp només si és http/https: l'API és externa i no s'hi confia cap altre esquema.</summary>
    private static string? Enllac(JsonElement a, string camp) =>
        a.TryGetProperty(camp, out var v) && v.ValueKind == JsonValueKind.String
        && SeuEFormat.EsUrlHttp(v.GetString()?.Trim() ?? string.Empty, out var url) ? url : null;

    private static string? DataText(string? data) =>
        data != null && DateTime.TryParse(data, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString("dd/MM/yyyy", Ca) : null;

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Etiquetes();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espais();
}
