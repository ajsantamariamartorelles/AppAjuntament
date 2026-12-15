using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

/// <summary>Canvi d'idioma de la interfície (cookie de cultura) i retorn a la pàgina on era l'usuari.</summary>
public class CultureController : Controller
{
    /// <summary>Cultures que l'aplicació té configurades (vegeu UseRequestLocalization a Program.cs).</summary>
    public static readonly string[] CulturesSuportades = { "ca-ES", "es-ES" };

    // Ruta explícita: l'aplicació només activa controladors amb ruta per atributs (MapControllers),
    // sense ruta convencional; sense això, /Culture/SetCulture acaba a la pàgina "Not found" de Blazor.
    [HttpGet("Culture/SetCulture")]
    public IActionResult SetCulture(string culture, string? redirectUri)
    {
        // Només es desa una cultura suportada: una altra no faria res o provocaria errors de format.
        var suportada = CulturesSuportades.FirstOrDefault(c => string.Equals(c, culture, StringComparison.OrdinalIgnoreCase));
        if (suportada != null)
        {
            HttpContext.Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(suportada)),
                new CookieOptions
                {
                    Expires = DateTimeOffset.UtcNow.AddYears(1),
                    IsEssential = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = Request.IsHttps
                });
        }

        return LocalRedirect(RedireccioSegura(redirectUri));
    }

    /// <summary>Només es redirigeix a adreces del mateix lloc ("/cursos"); qualsevol altra cosa torna a l'inici.</summary>
    public static string RedireccioSegura(string? redirectUri)
    {
        if (string.IsNullOrEmpty(redirectUri) || redirectUri[0] != '/')
            return "/";
        if (redirectUri.Length > 1 && (redirectUri[1] == '/' || redirectUri[1] == '\\'))
            return "/";
        return redirectUri;
    }
}
