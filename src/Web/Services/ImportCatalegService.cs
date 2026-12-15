using System.Globalization;
using System.Text;
using System.Text.Json;
using AppAjuntament.Models;
using Microsoft.EntityFrameworkCore;

namespace AppAjuntament.Services;

/// <inheritdoc cref="IImportCatalegService"/>
public class ImportCatalegService(
    IDbContextFactory<GestorSubvencionsContext> factoria, IFileStorage magatzem) : IImportCatalegService
{
    private const string Colleccio = "Arxius en Línia (Generalitat de Catalunya)";

    private static readonly Dictionary<string, string> TipusMime = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
    };

    /// <summary>Adreça pública des d'on es serveix el fitxer d'un document importat.</summary>
    public static string RutaFitxer(int arxiuId) => $"api/fons-documental/{arxiuId}/fitxer";

    public async Task<ResumImportacio> ImportarAsync(
        string json, IReadOnlyList<FitxerCataleg> fitxers, bool visible, bool simular)
    {
        var fitxes = Llegir(json);
        var avisos = new List<string>();
        int nous = 0, existents = 0, desats = 0, transcripcions = 0;

        await using var db = await factoria.CreateDbContextAsync();
        var actuals = (await db.ArxiusPatrimoni.Where(a => a.CodiReferencia != null).ToListAsync())
            .GroupBy(a => a.CodiReferencia!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var usats = new HashSet<FitxerCataleg>();
        TipusArxiu? tipusImatge = null, tipusDocument = null;
        PatrimoniColeccio? colleccio = null;

        foreach (var fitxa in fitxes)
        {
            var seus = fitxers.Where(f => EsDe(f.Nom, fitxa.Codi)).ToList();
            usats.UnionWith(seus);
            var document = seus.FirstOrDefault(f => TipusMime.ContainsKey(Path.GetExtension(f.Nom)));
            var text = seus.FirstOrDefault(f => Path.GetExtension(f.Nom).Equals(".txt", StringComparison.OrdinalIgnoreCase));

            var esNou = !actuals.TryGetValue(fitxa.Codi, out var arxiu);
            if (esNou) nous++; else existents++;
            var calFitxer = document != null && string.IsNullOrEmpty(arxiu?.PathMinio);
            if (calFitxer) desats++;
            if (text != null) transcripcions++;
            if (simular) continue;

            var mime = calFitxer ? TipusMime[Path.GetExtension(document!.Nom)] : "";
            if (arxiu == null)
            {
                colleccio ??= await db.PatrimoniColeccions.FirstOrDefaultAsync(c => c.Nom == Colleccio)
                    ?? new PatrimoniColeccio { Nom = Colleccio };
                arxiu = new ArxiuPatrimoni
                {
                    CodiReferencia = fitxa.Codi,
                    Titol = Retallar(fitxa.Titol, 200),
                    Descripcio = fitxa.Descripcio,
                    Autor = fitxa.Autor.Length == 0 ? null : Retallar(fitxa.Autor, 100),
                    DataFotografia = fitxa.Data,
                    NomOriginal = fitxa.Codi,
                    NomArxiu = fitxa.Codi,
                    PathMinio = "",
                    MimeType = "",
                    MidaBytes = 0,
                    VisiblePublic = visible,
                    Colleccio = colleccio,
                };
                db.ArxiusPatrimoni.Add(arxiu);
                actuals[fitxa.Codi] = arxiu;
            }

            // Una importació anterior pot haver deixat la data buida.
            arxiu.DataFotografia ??= fitxa.Data;

            if (calFitxer)
            {
                var nom = fitxa.Codi + Path.GetExtension(document!.Nom).ToLowerInvariant();
                var clau = $"patrimoni/fons/{nom}";
                await using (var contingut = document.Obrir())
                    await magatzem.UploadFileAsync(clau, contingut, mime);

                arxiu.NomOriginal = nom;
                arxiu.NomArxiu = nom;
                arxiu.PathMinio = clau;
                arxiu.Bucket = magatzem.BucketName;
                arxiu.MimeType = mime;
                arxiu.MidaBytes = document.Mida;
            }

            // El tipus depèn del que hi ha desat: una fitxa sense fitxer és un document fins que en tingui.
            if (arxiu.MimeType.StartsWith("image/"))
                arxiu.TipusArxiu = tipusImatge ??= await TipusAsync(db, "Imatge", "imat", "foto");
            else if (esNou || calFitxer)
                arxiu.TipusArxiu = tipusDocument ??= await TipusAsync(db, "Document històric", "document hist");

            if (text != null)
            {
                using var lector = new StreamReader(text.Obrir(), Encoding.UTF8);
                arxiu.Transcripcio = (await lector.ReadToEndAsync()).Trim();
            }

            // Document a document: si un falla, els anteriors queden desats i es pot tornar a passar.
            await db.SaveChangesAsync();

            if (calFitxer)
            {
                arxiu.UrlMinio = RutaFitxer(arxiu.Id);
                await db.SaveChangesAsync();
            }

        }

        avisos.AddRange(fitxers.Where(f => !usats.Contains(f))
            .Select(f => $"«{f.Nom}» no correspon a cap codi de referència del llistat."));
        return new ResumImportacio(nous, existents, desats, transcripcions, avisos);
    }

    /// <summary>El nom és el codi seguit de «.» o «_»: així ANC1-1-T-1 no s'endú els fitxers d'ANC1-1-T-10.</summary>
    private static bool EsDe(string nom, string codi) =>
        nom.StartsWith(codi, StringComparison.OrdinalIgnoreCase)
        && nom.Length > codi.Length && nom[codi.Length] is '.' or '_';

    private static async Task<TipusArxiu> TipusAsync(
        GestorSubvencionsContext db, string nom, params string[] pistes)
    {
        var tipus = await db.TipusArxius.ToListAsync();
        return tipus.FirstOrDefault(t => pistes.Any(p => t.Nom.Contains(p, StringComparison.OrdinalIgnoreCase)))
            ?? db.TipusArxius.Add(new TipusArxiu { Nom = nom, MidaMaximaMb = 100 }).Entity;
    }

    private static string Retallar(string text, int maxim) =>
        text.Length <= maxim ? text : text[..(maxim - 1)].TrimEnd() + "…";

    private record Fitxa(string Codi, string Titol, string Autor, DateOnly? Data, string Descripcio);

    private static List<Fitxa> Llegir(string json)
    {
        using var doc = JsonDocument.Parse(json.TrimStart('﻿'));
        var fitxes = new List<Fitxa>();
        foreach (var entrada in doc.RootElement.EnumerateArray())
        {
            var e = entrada.GetProperty("element");
            string Camp(string nom) =>
                e.TryGetProperty(nom, out var v) ? v.ToString().Trim() : "";

            var codi = Camp("codi_referencia");
            if (codi.Length == 0) continue;

            // El llistat barreja «07-12-1092» i «01/11/1913».
            DateOnly? data = DateOnly.TryParseExact(Camp("data_inici"), ["dd-MM-yyyy", "dd/MM/yyyy"],
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

            var descripcio = new StringBuilder();
            foreach (var (etiqueta, valor) in new[]
            {
                ("Títol complet", Camp("titol_unitat_documental")),
                ("Data", Camp("cronologia")),
                ("Arxiu", Camp("arxiu")),
                ("Fons", Camp("fons")),
                ("Codi de referència", codi),
                ("Descripció", Camp("descripcio")),
                ("Observacions", Camp("observacions")),
            })
            {
                if (valor.Length > 0) descripcio.Append(etiqueta).Append(": ").Append(valor).Append('\n');
            }

            fitxes.Add(new Fitxa(codi, Camp("titol_unitat_documental"), Camp("autoria"),
                data, descripcio.ToString().TrimEnd()));
        }
        return fitxes;
    }
}
