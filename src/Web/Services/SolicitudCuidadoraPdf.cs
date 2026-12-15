using AppAjuntament.Models.Voluntariat.Dto;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AppAjuntament.Services;

/// <summary>
/// Annex III «Sol·licitud com a persona cuidadora» de les colònies felines amb les dades de la persona ja escrites.
/// Les tres pàgines del full oficial (en castellà, tal com les publica l'Ajuntament) són imatges incrustades a
/// l'aplicació: el text legal no es reescriu, només s'hi afegeixen les dades a les caselles de la capçalera.
///
/// IMPORTANT: com a <see cref="LiquidacioPdfDocument"/>, aquesta classe no exposa tipus de QuestPDF en membres
/// públics. Si <c>QuestPDF.dll</c> no arriba al servidor només falla la generació del PDF, no l'arrencada.
/// </summary>
public static class SolicitudCuidadoraPdf
{
    private const string Carpeta = "AnnexIII";
    private const int Pagines = 3;

    // Caselles de dades de la pàgina 1 (en punts, mesurades sobre la plantilla): dues columnes de valor i quatre files.
    private const float Valor1X = 191.5f;
    private const float Valor2X = 403.7f;
    private const float AmpleValor = 106f;
    private const float AltFila = 20.6f;
    private const float Marge = 3f;
    private static readonly float[] FilesY = { 163.7f, 184.3f, 205.0f, 225.6f };

    public static byte[] Genera(DadesSolicitudCuidadora dades)
    {
        PlantillaPdf.IniciaLlicencia();

        var document = Document.Create(container =>
        {
            for (var n = 1; n <= Pagines; n++)
            {
                var imatge = PlantillaPdf.Imatge(Carpeta, n);
                var primera = n == 1;
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(0);
                    page.Content().Layers(layers =>
                    {
                        layers.PrimaryLayer().Image(imatge).FitArea();
                        if (!primera) return;

                        // Fila 1: nom i DNI/NIE. Fila 2: adreça i codi postal. Fila 3: municipi i província. Fila 4: correu i telèfon.
                        Camp(layers, Valor1X, FilesY[0], dades.NomComplet);
                        Camp(layers, Valor2X, FilesY[0], dades.Dni);
                        Camp(layers, Valor1X, FilesY[1], dades.Adreca);
                        Camp(layers, Valor2X, FilesY[1], dades.CodiPostal);
                        Camp(layers, Valor1X, FilesY[2], dades.Municipi);
                        Camp(layers, Valor2X, FilesY[2], dades.Provincia);
                        Camp(layers, Valor1X, FilesY[3], dades.Email);
                        Camp(layers, Valor2X, FilesY[3], dades.Telefon);
                    });
                });
            }
        }).WithMetadata(new DocumentMetadata
        {
            Title = "Sol·licitud com a persona cuidadora (colònies felines)",
            Author = "Ajuntament de Santa Maria de Martorelles"
        });

        return document.GeneratePdf();
    }

    private static void Camp(LayersDescriptor layers, float x, float y, string? text) =>
        PlantillaPdf.Text(layers, x + Marge, y, AmpleValor - 2 * Marge, AltFila, text, midaMaxima: 9f);
}
