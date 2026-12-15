using System.Globalization;
using System.Text;

namespace AppAjuntament.Models.Documents;

/// <summary>Regles dels documents que s'adjunten, independents de la pantalla perquè es puguin provar.</summary>
public static class ReglesDocuments
{
    /// <summary>
    /// Tipus de document (<c>Aux_TipusDocument.Nom</c>) amb la sol·licitud de persona cuidadora signada. Només és
    /// obligatori per als voluntaris de colònies felines; per això no es marca com a obligatori al tràmit, que valdria
    /// per a tots els voluntaris.
    /// </summary>
    public const string NomTipusAcordColoniesFelines = "Acord colònies felines";

    /// <summary>
    /// Els tipus obligatoris d'un document: els del tràmit més els que, en aquest cas concret, també ho són.
    /// Els tipus extra s'indiquen pel nom (separats per «;»), sense distingir majúscules ni accents; un nom que no és entre
    /// els tipus disponibles s'ignora, perquè no hi ha cap tipus on es pugui adjuntar.
    /// </summary>
    /// <param name="delTramit">Ids obligatoris segons el tràmit.</param>
    /// <param name="tipusDisponibles">Tipus que el panell ofereix, amb el seu id i nom.</param>
    /// <param name="nomsExtraSeparatsPerPuntIComa">Noms dels tipus obligatoris addicionals, o null.</param>
    public static HashSet<int> IdsObligatoris(IEnumerable<int> delTramit,
        IEnumerable<(int Id, string Nom)> tipusDisponibles, string? nomsExtraSeparatsPerPuntIComa)
    {
        var obligatoris = new HashSet<int>(delTramit);
        if (string.IsNullOrWhiteSpace(nomsExtraSeparatsPerPuntIComa)) return obligatoris;

        var extra = nomsExtraSeparatsPerPuntIComa
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(NormalitzaNom)
            .ToHashSet();

        foreach (var (id, nom) in tipusDisponibles)
            if (extra.Contains(NormalitzaNom(nom))) obligatoris.Add(id);

        return obligatoris;
    }

    /// <summary>El nom sense accents, en minúscules i sense espais sobrants: «Acord Colònies  felines» = «acord colonies felines».</summary>
    public static string NormalitzaNom(string? nom)
    {
        if (string.IsNullOrWhiteSpace(nom)) return string.Empty;

        var descomposta = nom.Normalize(NormalizationForm.FormD);
        var sense = new StringBuilder(descomposta.Length);
        foreach (var c in descomposta)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sense.Append(c);

        return string.Join(' ', sense.ToString().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
