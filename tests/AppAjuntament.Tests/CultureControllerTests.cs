using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Xunit;

namespace AppAjuntament.Tests;

/// <summary>
/// El selector d'idioma navega a /Culture/SetCulture. Si el controlador no té ruta per atributs
/// (l'aplicació només fa MapControllers), la petició acaba a la pàgina "Not found" de Blazor.
/// </summary>
public class CultureControllerTests
{
    private static CultureController NouControlador(out DefaultHttpContext context)
    {
        context = new DefaultHttpContext();
        return new CultureController { ControllerContext = new ControllerContext { HttpContext = context } };
    }

    [Fact]
    public void L_accio_te_la_ruta_Culture_SetCulture()
    {
        var accio = typeof(CultureController).GetMethod(nameof(CultureController.SetCulture))!;

        var ruta = accio.GetCustomAttributes<HttpGetAttribute>().Single();

        Assert.Equal("Culture/SetCulture", ruta.Template);
    }

    [Fact]
    public void Desa_la_cultura_a_la_cookie_i_torna_a_la_pagina()
    {
        var c = NouControlador(out var context);

        var resultat = Assert.IsType<LocalRedirectResult>(c.SetCulture("es-ES", "/cursos"));

        Assert.Equal("/cursos", resultat.Url);
        Assert.Contains("c%3Des-ES", context.Response.Headers.SetCookie.ToString());
    }

    [Fact]
    public void Ignora_una_cultura_no_suportada()
    {
        var c = NouControlador(out var context);

        c.SetCulture("fr-FR", "/cursos");

        Assert.Equal(0, context.Response.Headers.SetCookie.Count);
    }

    [Theory]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("https://dolent.example/", "/")]
    [InlineData("//dolent.example/", "/")]
    [InlineData("/\\dolent.example", "/")]
    [InlineData("/cursos?x=1", "/cursos?x=1")]
    public void Nomes_redirigeix_a_adreces_del_mateix_lloc(string? entrada, string esperat)
    {
        Assert.Equal(esperat, CultureController.RedireccioSegura(entrada));
    }
}
