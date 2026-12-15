using AppAjuntament.Models.Cursets.Dto;

namespace AppAjuntament.Models.Cursets
{
    /// <summary>Regles i text de l'horari d'un curset (una o més franges setmanals).</summary>
    public static class HorarisCursets
    {
        private static readonly string[] NomsDies =
            { "Diumenge", "Dilluns", "Dimarts", "Dimecres", "Dijous", "Divendres", "Dissabte" };

        public static string NomDia(DayOfWeek dia) => NomsDies[(int)dia];

        /// <summary>Ordre dilluns..diumenge, després per hora.</summary>
        public static List<HorariCursetDto> Ordena(IEnumerable<HorariCursetDto> horaris) =>
            horaris
                .OrderBy(h => h.DiaSetmana == DayOfWeek.Sunday ? 7 : (int)h.DiaSetmana)
                .ThenBy(h => h.HoraInici)
                .ToList();

        /// <summary>
        /// Franges definitives d'una petició: les de la llista; si no n'hi ha però hi ha els
        /// camps antics (dia + hora), una sola franja feta amb ells. Retorna també els errors de validació.
        /// </summary>
        public static (List<HorariCursetDto> Horaris, string? Error) Normalitza(
            IEnumerable<HorariCursetDto>? horaris, DayOfWeek? dia, TimeSpan? inici, TimeSpan? fi)
        {
            var llista = (horaris ?? Enumerable.Empty<HorariCursetDto>()).ToList();
            if (llista.Count == 0 && dia.HasValue && inici.HasValue)
                llista.Add(new HorariCursetDto { DiaSetmana = dia.Value, HoraInici = inici.Value, HoraFi = fi });

            var diaSencer = TimeSpan.FromHours(24);
            foreach (var h in llista)
            {
                if (h.HoraInici < TimeSpan.Zero || h.HoraInici >= diaSencer ||
                    (h.HoraFi.HasValue && (h.HoraFi < TimeSpan.Zero || h.HoraFi >= diaSencer)))
                    return (llista, "Les hores han d'estar entre 00:00 i 23:59.");
                if (h.HoraFi.HasValue && h.HoraFi <= h.HoraInici)
                    return (llista, "L'hora de fi ha de ser posterior a la d'inici.");
            }

            // Dues franges el mateix dia no es poden encavalcar (sense hora de fi, es compta com a puntual).
            foreach (var grup in llista.GroupBy(h => h.DiaSetmana))
            {
                var dia1 = grup.OrderBy(h => h.HoraInici).ToList();
                for (var i = 1; i < dia1.Count; i++)
                {
                    var anterior = dia1[i - 1];
                    var finsA = anterior.HoraFi ?? anterior.HoraInici;
                    if (dia1[i].HoraInici < finsA || dia1[i].HoraInici == anterior.HoraInici)
                        return (llista, $"Els horaris de {NomDia(grup.Key).ToLowerInvariant()} s'encavalquen.");
                }
            }

            return (Ordena(llista), null);
        }

        /// <summary>Nombre de classes previstes en un dia concret (mínim 1: un curset sense franja també pot tenir classe).</summary>
        public static int ClassesPrevistes(IEnumerable<HorariCursetDto> horaris, DateTime dia) =>
            Math.Max(1, horaris.Count(h => h.DiaSetmana == dia.DayOfWeek));

        /// <summary>Text curt de l'horari: "Dilluns 10:00–11:00 i 18:00–19:00; Dimecres 10:00–11:00".</summary>
        public static string Text(IEnumerable<HorariCursetDto> horaris, string separadorDies = "; ")
        {
            var parts = Ordena(horaris)
                .GroupBy(h => h.DiaSetmana)
                .Select(g => NomDia(g.Key) + " " + string.Join(" i ", g.Select(Hores)));
            return string.Join(separadorDies, parts);
        }

        /// <summary>Període del curset entre parèntesis, amb un espai al davant ("" si no hi ha dates).</summary>
        public static string Periode(DateTime? inici, DateTime? fi) =>
            inici.HasValue && fi.HasValue ? $" (del {inici.Value:dd/MM/yyyy} al {fi.Value:dd/MM/yyyy})"
            : inici.HasValue ? $" (des del {inici.Value:dd/MM/yyyy})"
            : fi.HasValue ? $" (fins al {fi.Value:dd/MM/yyyy})"
            : string.Empty;

        private static string Hores(HorariCursetDto h) =>
            h.HoraFi.HasValue
                ? $"{h.HoraInici:hh\\:mm}–{h.HoraFi.Value:hh\\:mm}"
                : h.HoraInici.ToString(@"hh\:mm");

        public static List<HorariCursetDto> ADto(IEnumerable<HorariCurset> horaris) =>
            Ordena(horaris.Select(h => new HorariCursetDto
            {
                DiaSetmana = h.DiaSetmana,
                HoraInici = h.HoraInici,
                HoraFi = h.HoraFi
            }));
    }
}
