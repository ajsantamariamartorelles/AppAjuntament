using System.Globalization;
using System.Text;
using AppAjuntament.Models;
using Microsoft.EntityFrameworkCore;

namespace AppAjuntament.Services;

/// <inheritdoc cref="IImportTranscripcionsService"/>
public class ImportTranscripcionsService(
    IDbContextFactory<GestorSubvencionsContext> factoria, IFileStorage magatzem) : IImportTranscripcionsService
{
    private static readonly string[] FormatsData = ["yyyy", "dd/MM/yyyy", "dd-MM-yyyy", "yyyy-MM-dd"];

    private static readonly Dictionary<string, string> TipusMime = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
    };

    public async Task<ResumTranscripcions> ImportarAsync(
        IReadOnlyList<FitxerCataleg> fitxers, string colleccio, int? patrimoniId, bool visible, bool simular)
    {
        colleccio = colleccio.Trim();
        if (colleccio.Length == 0) throw new ArgumentException("Cal indicar d'on són els documents.", nameof(colleccio));

        var avisos = new List<string>();
        int nous = 0, actualitzats = 0, desats = 0, transcripcions = 0;

        await using var db = await factoria.CreateDbContextAsync();
        if (patrimoniId != null && !await db.Patrimonis.AnyAsync(p => p.Id == patrimoniId))
            throw new ArgumentException($"No existeix la fitxa de patrimoni {patrimoniId}.", nameof(patrimoniId));

        // La clau d'un document és el nom sense extensió, que es desa com a «nom de sistema».
        var existents = (await db.ArxiusPatrimoni
                .Where(a => a.CodiReferencia == null && a.PatrimoniId == patrimoniId && a.NomArxiu != "")
                .ToListAsync())
            .GroupBy(a => a.NomArxiu, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        PatrimoniColeccio? coleccio = null;
        TipusArxiu? tipus = null;

        var valids = new List<FitxerCataleg>();
        foreach (var f in fitxers)
        {
            var ext = Path.GetExtension(f.Nom);
            if (ext.Equals(".txt", StringComparison.OrdinalIgnoreCase) || TipusMime.ContainsKey(ext)) valids.Add(f);
            else avisos.Add($"«{f.Nom}» no és ni un PDF, ni una imatge, ni un .txt: s'ignora.");
        }

        foreach (var grup in valids.GroupBy(f => Path.GetFileNameWithoutExtension(f.Nom), StringComparer.OrdinalIgnoreCase))
        {
            var clau = grup.Key;
            var document = grup.FirstOrDefault(f => TipusMime.ContainsKey(Path.GetExtension(f.Nom)));
            var fitxerText = grup.FirstOrDefault(f => Path.GetExtension(f.Nom).Equals(".txt", StringComparison.OrdinalIgnoreCase));

            var titol = clau;
            DateOnly? data = null;
            var descripcio = "";
            var text = "";
            if (fitxerText != null)
            {
                string contingut;
                using (var lector = new StreamReader(fitxerText.Obrir(), Encoding.UTF8))
                    contingut = await lector.ReadToEndAsync();
                (titol, data, descripcio, text) = Llegir(contingut, clau);
            }
            if (text.Length == 0 && document == null)
            {
                avisos.Add($"«{clau}» no té text ni document: s'ignora.");
                continue;
            }

            var esNou = !existents.TryGetValue(clau, out var arxiu);
            var calFitxer = document != null && string.IsNullOrEmpty(arxiu?.PathMinio);
            if (esNou) nous++; else actualitzats++;
            if (calFitxer) desats++;
            if (text.Length > 0) transcripcions++;
            if (simular) continue;

            arxiu ??= await CrearAsync(db, clau, titol, data, descripcio, patrimoniId, visible);
            if (esNou) existents[clau] = arxiu;
            if (esNou)
            {
                coleccio ??= await db.PatrimoniColeccions.FirstOrDefaultAsync(c => c.Nom == colleccio)
                    ?? new PatrimoniColeccio { Nom = colleccio };
                tipus ??= await TipusAsync(db);
                arxiu.Colleccio = coleccio;
                arxiu.TipusArxiu = tipus;
            }
            if (text.Length > 0) arxiu.Transcripcio = text;
            arxiu.UpdatedAt = DateTime.Now;

            // Document a document: si un falla, els anteriors queden desats i es pot tornar a passar.
            await db.SaveChangesAsync();

            if (calFitxer)
            {
                var extensio = Path.GetExtension(document!.Nom).ToLowerInvariant();
                var mime = TipusMime[extensio];
                var ruta = $"patrimoni/fons/{arxiu.Id}{extensio}";
                await using (var contingut = document.Obrir())
                    await magatzem.UploadFileAsync(ruta, contingut, mime);

                arxiu.NomOriginal = document.Nom;
                arxiu.PathMinio = ruta;
                arxiu.Bucket = magatzem.BucketName;
                arxiu.MimeType = mime;
                arxiu.MidaBytes = document.Mida;
                arxiu.UrlMinio = ImportCatalegService.RutaFitxer(arxiu.Id);
                await db.SaveChangesAsync();
            }
        }

        return new ResumTranscripcions(nous, actualitzats, desats, transcripcions, avisos);
    }

    private static Task<ArxiuPatrimoni> CrearAsync(
        GestorSubvencionsContext db, string clau, string titol, DateOnly? data, string descripcio, int? patrimoniId, bool visible)
    {
        var arxiu = new ArxiuPatrimoni
        {
            NomOriginal = clau,
            NomArxiu = clau,
            PathMinio = "",
            MimeType = "",
            MidaBytes = 0,
            Titol = Retallar(titol, 200),
            Descripcio = descripcio.Length == 0 ? null : descripcio,
            DataFotografia = data,
            PatrimoniId = patrimoniId,
            VisiblePublic = visible,
        };
        db.ArxiusPatrimoni.Add(arxiu);
        return Task.FromResult(arxiu);
    }

    /// <summary>Separa la capçalera opcional (Títol, Data, Descripció) del text.</summary>
    internal static (string Titol, DateOnly? Data, string Descripcio, string Text) Llegir(string contingut, string nomPerDefecte)
    {
        var linies = contingut.TrimStart('﻿').Replace("\r\n", "\n").Split('\n');
        string? titol = null, descripcio = null;
        DateOnly? data = null;
        var primeraDeText = linies.Length;

        for (var i = 0; i < linies.Length; i++)
        {
            var linia = linies[i].Trim();
            if (linia.Length == 0) { primeraDeText = i + 1; break; }

            var dosPunts = linia.IndexOf(':');
            var clau = dosPunts > 0 ? Normalitzar(linia[..dosPunts]) : "";
            var valor = dosPunts > 0 ? linia[(dosPunts + 1)..].Trim() : "";
            if (clau == "titol") titol = valor;
            else if (clau == "data") data = DateOnly.TryParseExact(valor, FormatsData,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
            else if (clau == "descripcio") descripcio = valor;
            else { primeraDeText = i; break; } // no és capçalera: d'aquí endavant tot és text
        }

        var text = string.Join('\n', linies.Skip(primeraDeText)).Trim();
        return (string.IsNullOrWhiteSpace(titol) ? nomPerDefecte : titol, data, descripcio ?? "", text);
    }

    private static string Normalitzar(string clau) =>
        clau.Trim().ToLowerInvariant().Replace("í", "i").Replace("ó", "o").Replace("ç", "c");

    private static async Task<TipusArxiu> TipusAsync(GestorSubvencionsContext db)
    {
        var tipus = await db.TipusArxius.ToListAsync();
        return tipus.FirstOrDefault(t => t.Nom.Contains("document hist", StringComparison.OrdinalIgnoreCase))
            ?? tipus.FirstOrDefault(t => t.Nom.Equals("Document", StringComparison.OrdinalIgnoreCase))
            ?? db.TipusArxius.Add(new TipusArxiu { Nom = "Document històric", MidaMaximaMb = 100 }).Entity;
    }

    private static string Retallar(string text, int maxim) =>
        text.Length <= maxim ? text : text[..(maxim - 1)].TrimEnd() + "…";
}
