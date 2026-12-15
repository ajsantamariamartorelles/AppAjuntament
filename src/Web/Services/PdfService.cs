using AppAjuntament.Models.Tercers;
using AppAjuntament.Models.Voluntariat;
using AppAjuntament.Models.Voluntariat.Dto;

namespace AppAjuntament.Services
{
    public class PdfService
    {
        private readonly IWebHostEnvironment _environment;

        public PdfService(IWebHostEnvironment environment)
        {
            _environment = environment;
        }

        /// <summary>
        /// Annex III «Sol·licitud com a persona cuidadora» de les colònies felines, amb les dades de la persona
        /// del voluntari (cal que <see cref="Voluntari.Tercer"/> estigui carregat).
        /// </summary>
        public byte[] GenerateFilledVolunteerForm(Voluntari voluntari)
        {
            var persona = voluntari.Tercer;
            var dades = new DadesSolicitudCuidadora(
                NomComplet: persona?.NomComplet,
                Dni: persona?.DNI,
                Adreca: persona?.Adreca,
                CodiPostal: persona?.CodiPostal,
                Municipi: persona?.Poblacio,
                Provincia: null,   // la persona no en té registrada: es deixa per omplir a mà
                Email: persona?.Email,
                Telefon: persona?.Telefon);

            return SolicitudCuidadoraPdf.Genera(dades);
        }

        /// <summary>
        /// «Acord d'Incorporació de la Persona Voluntària», per a qualsevol voluntari, amb les dades de la persona i
        /// l'àmbit, l'activitat i la disponibilitat. Cal que estiguin carregats <see cref="Voluntari.Tercer"/> i
        /// <see cref="Voluntari.VoluntarisAmbits"/> (amb l'àmbit i el subàmbit).
        /// </summary>
        public byte[] GenerateVolunteerAgreement(Voluntari voluntari) =>
            AcordIncorporacioPdf.Genera(DadesAcord(voluntari));

        /// <summary>Les dades que s'escriuen a l'acord: el que el voluntari no té registrat queda en blanc.</summary>
        public static DadesAcordIncorporacio DadesAcord(Voluntari voluntari)
        {
            var persona = voluntari.Tercer;
            return new DadesAcordIncorporacio(
                NomComplet: persona?.NomComplet,
                Dni: persona?.DNI,
                DataNaixement: persona?.DataNaixement?.ToString("dd/MM/yyyy"),
                Telefon: persona?.Telefon,
                Email: persona?.Email,
                Adreca: AdrecaCompleta(persona),
                Ambits: Llista(voluntari.VoluntarisAmbits.Select(a => NomAmbitCurt(a.AmbitVoluntari?.Nom))),
                Activitat: Llista(voluntari.VoluntarisAmbits.Select(a => a.SubambitVoluntari?.Nom)),
                Horari: voluntari.Disponibilitat);
        }

        /// <summary>«Carrer d'Exemple, 1, 08106 Santa Maria de Martorelles».</summary>
        public static string? AdrecaCompleta(Tercer? persona)
        {
            if (persona == null) return null;
            var poble = string.Join(' ', new[] { persona.CodiPostal, persona.Poblacio }.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()));
            var parts = new[] { persona.Adreca?.Trim(), poble }.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
            return parts.Count == 0 ? null : string.Join(", ", parts);
        }

        /// <summary>L'àmbit en la forma de l'acord: «Àmbit social» → «Social».</summary>
        public static string? NomAmbitCurt(string? nom)
        {
            if (string.IsNullOrWhiteSpace(nom)) return null;
            var net = nom.Trim();
            const string prefix = "Àmbit ";
            if (net.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && net.Length > prefix.Length) net = net[prefix.Length..];
            return char.ToUpperInvariant(net[0]) + net[1..];
        }

        private static string? Llista(IEnumerable<string?> noms)
        {
            var valors = noms.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!.Trim()).Distinct().ToList();
            return valors.Count == 0 ? null : string.Join(", ", valors);
        }
    }
}
