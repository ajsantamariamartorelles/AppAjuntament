using AppAjuntament.Models.Voluntariat.Dto;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AppAjuntament.Services;

/// <summary>
/// «Acord d'Incorporació de la Persona Voluntària» amb les dades de la persona i de l'activitat ja escrites. Serveix
/// per a qualsevol voluntari. El full oficial és una imatge incrustada a l'aplicació: el text legal no es reescriu,
/// només s'omplen les dades a les línies corresponents. La data i les signatures queden en blanc per signar-les a mà.
///
/// IMPORTANT: com <see cref="LiquidacioPdfDocument"/>, no exposa tipus de QuestPDF en membres públics.
/// </summary>
public static class AcordIncorporacioPdf
{
    private const string Carpeta = "AcordIncorporacio";

    // Les dades de la persona van just després de cada etiqueta (coordenades en punts, mesurades sobre la plantilla).
    // Cada casella és una mica més alta que la línia de la plantilla (11 pt) perquè hi càpiga el text, i puja el que sobra.
    private const float AltLinia = 14.5f;
    private const float AjustY = -3.5f;
    private const float MargeEtiqueta = 4f;
    private const float DretaPlantilla = 559f;

    public static byte[] Genera(DadesAcordIncorporacio dades)
    {
        PlantillaPdf.IniciaLlicencia();
        var imatge = PlantillaPdf.Imatge(Carpeta, 1);

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(0);
                page.Content().Layers(layers =>
                {
                    layers.PrimaryLayer().Image(imatge).FitArea();

                    // Dades de la persona voluntària.
                    Despres(layers, 113.4f, 140.7f, dades.NomComplet);
                    Despres(layers, 80.0f, 154.1f, dades.Dni);
                    Despres(layers, 128.8f, 167.5f, dades.DataNaixement);
                    Despres(layers, 77.8f, 181.0f, dades.Telefon);
                    Despres(layers, 121.4f, 194.3f, dades.Email);
                    Despres(layers, 75.4f, 207.7f, dades.Adreca);

                    // Àmbit: la plantilla porta una llista d'exemple entre claudàtors; si en sabem l'àmbit la substituïm.
                    if (!string.IsNullOrWhiteSpace(dades.Ambits))
                    {
                        PlantillaPdf.Tapa(layers, 67f, 350.5f, 275f, 12f);
                        Despres(layers, 66f, 350.9f, dades.Ambits);
                    }

                    // Activitat: pot ocupar dues línies (la plantilla en deixa dues en blanc).
                    PlantillaPdf.Text(layers, 81.4f + MargeEtiqueta, 364.4f + AjustY, DretaPlantilla - 81.4f - MargeEtiqueta, 2 * AltLinia,
                        dades.Activitat, midaMaxima: 10.5f, midaMinima: 8f, alineaDalt: true);

                    Despres(layers, 180.8f, 418.1f, dades.Horari);
                });
            });
        }).WithMetadata(new DocumentMetadata
        {
            Title = "Acord d'incorporació de la persona voluntària",
            Author = "Ajuntament de Santa Maria de Martorelles"
        });

        return document.GeneratePdf();
    }

    /// <summary>Escriu el valor a la mateixa línia que l'etiqueta, just a la seva dreta.</summary>
    private static void Despres(LayersDescriptor layers, float xFinalEtiqueta, float yLinia, string? text) =>
        PlantillaPdf.Text(layers, xFinalEtiqueta + MargeEtiqueta, yLinia + AjustY, DretaPlantilla - xFinalEtiqueta - MargeEtiqueta, AltLinia, text);
}
