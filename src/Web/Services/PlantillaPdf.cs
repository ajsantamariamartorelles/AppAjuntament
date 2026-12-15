using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AppAjuntament.Services;

/// <summary>
/// Eines comunes per omplir els fulls oficials de l'Ajuntament: cada full és una imatge incrustada a l'aplicació i
/// les dades de la persona s'hi escriuen a sobre, a les caselles. El text legal mai es reescriu.
///
/// Només per als PDF de <see cref="SolicitudCuidadoraPdf"/> i <see cref="AcordIncorporacioPdf"/>. Com ells, no exposa
/// tipus de QuestPDF en membres públics: si <c>QuestPDF.dll</c> no arriba al servidor només falla la generació del PDF.
/// </summary>
internal static class PlantillaPdf
{
    private static int _llicenciaOk;

    /// <summary>Llicència Community de QuestPDF (gratuïta per a administracions públiques).</summary>
    public static void IniciaLlicencia()
    {
        if (System.Threading.Interlocked.CompareExchange(ref _llicenciaOk, 1, 0) == 0)
            QuestPDF.Settings.License = LicenseType.Community;
    }

    /// <summary>La imatge d'una pàgina de la plantilla, incrustada a la DLL (<c>Plantilles.Carpeta.paginaN.jpg</c>).</summary>
    public static byte[] Imatge(string carpeta, int pagina)
    {
        var nom = $"Plantilles.{carpeta}.pagina{pagina}.jpg";
        using var flux = typeof(PlantillaPdf).Assembly.GetManifestResourceStream(nom)
            ?? throw new InvalidOperationException($"Falta la plantilla incrustada «{nom}».");
        using var memoria = new MemoryStream();
        flux.CopyTo(memoria);
        return memoria.ToArray();
    }

    /// <summary>
    /// Escriu un text dins una casella (coordenades en punts des de dalt a l'esquerra de la pàgina). Un text llarg
    /// es fa una mica més petit per no sortir-ne, sense baixar de <paramref name="midaMinima"/>.
    ///
    /// L'alçada de la casella ha de ser com a mínim la d'una línia de text (uns 1,2 cops la mida de la lletra): si no
    /// hi cap, QuestPDF descarta el text sense avisar i la dada no surt al full.
    /// </summary>
    public static void Text(LayersDescriptor layers, float x, float y, float amplada, float alcada, string? text,
        float midaMaxima = 10.5f, float midaMinima = 5.5f, bool alineaDalt = false)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        text = text.Trim();

        var casella = layers.Layer()
            .TranslateX(x)
            .TranslateY(y)
            .Width(amplada)
            .Height(alcada);

        (alineaDalt ? casella.AlignTop() : casella.AlignMiddle())
            .Text(text)
            .FontSize(MidaLletra(text, amplada, midaMaxima, midaMinima))
            .FontColor(Colors.Black);
    }

    /// <summary>Tapa amb blanc un tros de la plantilla (per exemple, un text d'exemple que se substitueix per la dada real).</summary>
    public static void Tapa(LayersDescriptor layers, float x, float y, float amplada, float alcada)
    {
        layers.Layer()
            .TranslateX(x)
            .TranslateY(y)
            .Width(amplada)
            .Height(alcada)
            .Background(Colors.White);
    }

    internal static float MidaLletra(string text, float amplada, float midaMaxima, float midaMinima) =>
        Math.Clamp(amplada / (text.Length * 0.52f), midaMinima, midaMaxima);
}
