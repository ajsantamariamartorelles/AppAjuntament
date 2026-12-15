using System.Text;
using AppAjuntament.Controllers;
using AppAjuntament.Models;
using AppAjuntament.Services;
using AppAjuntament.Tests.Infraestructura;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace AppAjuntament.Tests;

/// <summary>Servei públic dels fitxers d'arxius de patrimoni (dades fictícies).</summary>
public class FonsDocumentalControllerTests : IDisposable
{
    private readonly BdProves _bd = new();

    public void Dispose() => _bd.Dispose();

    private (FonsDocumentalController, int id) Preparar(string mime, bool visible = true, string contingut = "<p>mapa</p>")
    {
        using (var db = _bd.NouContext())
        {
            var tipus = new TipusArxiu { Nom = "Proves" };
            db.TipusArxius.Add(tipus);
            db.SaveChanges();
            db.ArxiusPatrimoni.Add(new ArxiuPatrimoni
            {
                TipusArxiuId = tipus.Id,
                NomOriginal = "mapa.html",
                NomArxiu = "mapa.html",
                PathMinio = "patrimoni/1/mapa.html",
                MimeType = mime,
                VisiblePublic = visible,
            });
            db.SaveChanges();
        }
        var id = _bd.NouContext().ArxiusPatrimoni.Single().Id;
        var controlador = new FonsDocumentalController(_bd.NouContext(), new Magatzem(contingut))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        return (controlador, id);
    }

    [Fact]
    public async Task Els_fitxers_es_serveixen_amb_suport_de_rang_per_poder_veure_videos_grans()
    {
        var (controlador, id) = Preparar("video/mp4", contingut: "dades");

        var resultat = await controlador.GetFitxer(id);

        Assert.True(Assert.IsType<FileStreamResult>(resultat).EnableRangeProcessing);
    }

    [Fact]
    public async Task Una_pagina_html_es_serveix_tancada_en_una_sandbox()
    {
        var (controlador, id) = Preparar("text/html");

        var resultat = await controlador.GetFitxer(id);

        var fitxer = Assert.IsType<FileStreamResult>(resultat);
        Assert.Equal("text/html", fitxer.ContentType);
        var csp = controlador.Response.Headers["Content-Security-Policy"].ToString();
        Assert.StartsWith("sandbox allow-scripts", csp);
        Assert.DoesNotContain("allow-same-origin", csp);
        Assert.Equal("nosniff", controlador.Response.Headers["X-Content-Type-Options"].ToString());
    }

    [Fact]
    public async Task Una_imatge_no_porta_sandbox()
    {
        var (controlador, id) = Preparar("image/jpeg");

        Assert.IsType<FileStreamResult>(await controlador.GetFitxer(id));
        Assert.False(controlador.Response.Headers.ContainsKey("Content-Security-Policy"));
    }

    [Fact]
    public async Task Un_arxiu_ocult_no_es_serveix()
    {
        var (controlador, id) = Preparar("text/html", visible: false);

        Assert.IsType<NotFoundResult>(await controlador.GetFitxer(id));
    }

    [Theory]
    [InlineData("https://exemple.cat/a.pdf", "", true)]                    // adreça externa: editable
    [InlineData("api/fons-documental/7/fitxer", "patrimoni/1/a.pdf", false)] // fitxer desat: l'adreça és interna
    [InlineData(null, "patrimoni/1/a.pdf", false)]
    public void Nomes_una_adreca_sense_fitxer_desat_es_una_url_externa(string? url, string path, bool esperat)
    {
        var arxiu = new ArxiuPatrimoni { UrlMinio = url, PathMinio = path };

        Assert.Equal(esperat, arxiu.EsUrlExterna);
    }

    private sealed class Magatzem(string contingut) : IFileStorage
    {
        public string BucketName => "proves";
        public Task UploadFileAsync(string key, Stream fileStream, string contentType) => Task.CompletedTask;
        public Task<Stream?> GetFileAsync(string key) =>
            Task.FromResult<Stream?>(new MemoryStream(Encoding.UTF8.GetBytes(contingut)));
        public Task DeleteFileAsync(string key) => Task.CompletedTask;
    }
}
