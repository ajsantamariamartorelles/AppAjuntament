using AppAjuntament.Models;
using AppAjuntament.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AppAjuntament.Controllers;

/// <summary>Serveix els fitxers del fons documental publicat.</summary>
[ApiController]
[Route("api/fons-documental")]
[AllowAnonymous]
public class FonsDocumentalController(GestorSubvencionsContext context, IFileStorage magatzem) : ControllerBase
{
    /// <summary>
    /// El fitxer (PDF, imatge, pàgina HTML...) d'un arxiu de patrimoni, només si és públic i actiu.
    /// Una pàgina HTML (com un mapa interactiu) es serveix tancada en una «sandbox»: pot executar el seu
    /// propi codi però no es pot fer passar per l'aplicació ni llegir-ne la sessió.
    /// </summary>
    [HttpGet("{id:int}/fitxer")]
    public async Task<IActionResult> GetFitxer(int id)
    {
        var arxiu = await context.ArxiusPatrimoni.AsNoTracking().FirstOrDefaultAsync(a =>
            a.Id == id && a.VisiblePublic && a.Actiu);
        if (arxiu == null || string.IsNullOrEmpty(arxiu.PathMinio)) return NotFound();

        var contingut = await magatzem.GetFileAsync(arxiu.PathMinio);
        if (contingut == null) return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        if (EsHtml(arxiu.MimeType))
            Response.Headers["Content-Security-Policy"] = "sandbox allow-scripts allow-popups allow-popups-to-escape-sandbox";
        return File(contingut, arxiu.MimeType, enableRangeProcessing: true);
    }

    /// <summary>Si el tipus de contingut és una pàgina web.</summary>
    public static bool EsHtml(string? mime) =>
        mime?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true;
}
