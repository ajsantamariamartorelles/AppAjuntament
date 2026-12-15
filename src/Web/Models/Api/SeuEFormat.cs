using System.Globalization;
using System.Text.Json;
using AppAjuntament.Services;

namespace AppAjuntament.Models.Api;

/// <summary>Una cel·la ja llesta per mostrar: text i, si és un enllaç, la seva adreça.</summary>
public sealed record CelaSeuE(string Text, string? Enllac = null);

/// <summary>Converteix els valors crus de l'API de la seu-e en el text que veu la ciutadania.</summary>
public static class SeuEFormat
{
    private static readonly CultureInfo Ca = CultureInfo.GetCultureInfo("ca-ES");

    /// <summary>
    /// Els serveis municipals obligatoris (art. 26 de la Llei 7/1985) tal com els publica l'API, en castellà, i el seu
    /// nom en català. Són una llista tancada de 20; un nom que no hi sigui es mostra tal com ve.
    /// </summary>
    private static readonly Dictionary<string, string> ServeisMunicipals = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Abastecimiento domiciliario de agua potable"] = "Abastament domiciliari d'aigua potable",
        ["Acceso a los núcleos de población"] = "Accés als nuclis de població",
        ["Alcantarillado"] = "Clavegueram",
        ["Alumbrado público"] = "Enllumenat públic",
        ["Biblioteca pública"] = "Biblioteca pública",
        ["Cementerio"] = "Cementiri",
        ["Evaluación e información de situaciones de necesidad social y la atención inmediata a personas en situación o riesgo de exclusión social"]
            = "Avaluació i informació de situacions de necessitat social i atenció immediata a persones en situació o risc d'exclusió social",
        ["Instalaciones deportivas de uso público"] = "Instal·lacions esportives d'ús públic",
        ["Limpieza viaria"] = "Neteja viària",
        ["Medio ambiente urbano"] = "Medi ambient urbà",
        ["Medio ambiente urbano: Gestión de los residuos sólidos urbanos"] = "Medi ambient urbà: gestió dels residus sòlids urbans",
        ["Medio ambiente urbano: Parques y jardines públicos"] = "Medi ambient urbà: parcs i jardins públics",
        ["Medio ambiente urbano: Protección contra la contaminación acústica, lumínica y atmosférica en las zonas urbanas"]
            = "Medi ambient urbà: protecció contra la contaminació acústica, lumínica i atmosfèrica a les zones urbanes",
        ["Parque público"] = "Parc públic",
        ["Pavimentación de las vías públicas"] = "Pavimentació de les vies públiques",
        ["Prevención y extinción de incendios"] = "Prevenció i extinció d'incendis",
        ["Protección civil"] = "Protecció civil",
        ["Recogida de residuos"] = "Recollida de residus",
        ["Transporte colectivo urbano de viajeros"] = "Transport col·lectiu urbà de viatgers",
        ["Tratamiento de residuos"] = "Tractament de residus",
    };

    public static CelaSeuE Cela(ColumnaSeuE columna, Dictionary<string, object> registre)
    {
        var text = Text(registre, columna.Camp)?.Trim();
        if (string.IsNullOrEmpty(text)) return new CelaSeuE("–");

        switch (columna.Tipus)
        {
            case TipusColumna.Data:
                return new CelaSeuE(TryData(text, out var data) ? data.ToString("dd/MM/yyyy", Ca) : text);

            case TipusColumna.Euros:
                return new CelaSeuE(EconomiaService.TryParseImport(text, out var import)
                    ? import.ToString("N0", Ca) + " €"
                    : text);

            case TipusColumna.Numero:
                return new CelaSeuE(EconomiaService.TryParseImport(text, out var numero)
                    ? numero.ToString("0.##", Ca)
                    : text);

            case TipusColumna.SiNo:
                return new CelaSeuE(EsAfirmatiu(text) ? "Sí" : "No");

            case TipusColumna.IngressosDespeses:
                return new CelaSeuE(text.ToUpperInvariant() switch { "I" => "Ingressos", "D" => "Despeses", _ => text });

            case TipusColumna.ServeiMunicipal:
                return new CelaSeuE(ServeisMunicipals.TryGetValue(text, out var servei) ? servei : text);

            case TipusColumna.Enllac:
                return EsUrlHttp(text, out var url) ? new CelaSeuE("Obre", url) : new CelaSeuE("–");

            default:
                return new CelaSeuE(text);
        }
    }

    /// <summary>Només s'enllacen adreces http/https: l'API és externa i no s'hi confia cap altre esquema.</summary>
    public static bool EsUrlHttp(string text, out string url)
    {
        url = string.Empty;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;
        url = uri.ToString();
        return true;
    }

    private static bool EsAfirmatiu(string text) =>
        text.Equals("true", StringComparison.OrdinalIgnoreCase)
        || text.Equals("1", StringComparison.Ordinal)
        || text.Equals("s", StringComparison.OrdinalIgnoreCase)
        || text.Equals("sí", StringComparison.OrdinalIgnoreCase)
        || text.Equals("si", StringComparison.OrdinalIgnoreCase)
        || text.Equals("yes", StringComparison.OrdinalIgnoreCase);

    private static bool TryData(string text, out DateTime data) =>
        DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out data);

    /// <summary>El valor cru d'un camp com a text (null si no hi és o és buit).</summary>
    public static string? Text(Dictionary<string, object> registre, string camp)
    {
        if (!registre.TryGetValue(camp, out var valor) || valor == null) return null;
        if (valor is JsonElement e)
        {
            return e.ValueKind switch
            {
                JsonValueKind.String => e.GetString(),
                JsonValueKind.Null => null,
                _ => e.GetRawText()
            };
        }
        return Convert.ToString(valor, CultureInfo.InvariantCulture);
    }
}
