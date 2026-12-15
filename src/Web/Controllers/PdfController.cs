using Microsoft.AspNetCore.Mvc;
using AppAjuntament.Services;
using AppAjuntament.Models;
using AppAjuntament.Models.Voluntariat;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

namespace AppAjuntament.Controllers
{
    [ApiController]
    [Route("api/pdf")]
    public class PdfController : ControllerBase
    {
        private readonly PdfService _pdfService;
        private readonly GestorSubvencionsContext _context;

        public PdfController(PdfService pdfService, GestorSubvencionsContext context)
        {
            _pdfService = pdfService;
            _context = context;
        }

        /// <summary>
        /// Annex III «Sol·licitud com a persona cuidadora» de les colònies felines, amb les dades del voluntari.
        /// Només per als voluntaris que tenen el subàmbit «Colònies felines».
        /// </summary>
        [HttpGet("volunteer-form/{voluntariId}")]
        public async Task<IActionResult> GetVolunteerForm(int voluntariId)
        {
            var subambit = await _context.SubambitsVoluntaris
                .FirstOrDefaultAsync(s => s.Nom == ReglesVoluntariat.NomSubambitColoniesFelines);

            if (subambit == null)
            {
                return NotFound($"Subàmbit '{ReglesVoluntariat.NomSubambitColoniesFelines}' no trobat");
            }

            var teColoniesFelines = await _context.VoluntarisAmbits
                .AnyAsync(va => va.VoluntariId == voluntariId && va.SubambitVoluntariId == subambit.Id);

            if (!teColoniesFelines)
            {
                return BadRequest($"El voluntari no té assignat el subàmbit '{ReglesVoluntariat.NomSubambitColoniesFelines}'");
            }

            var voluntari = await _context.Voluntaris
                .Include(v => v.Tercer)
                .FirstOrDefaultAsync(v => v.Id == voluntariId);

            if (voluntari == null)
            {
                return NotFound();
            }

            var pdf = _pdfService.GenerateFilledVolunteerForm(voluntari);
            return PdfEnLinia(pdf, NomFitxer(voluntari, PrefixSolicitud));
        }

        /// <summary>
        /// «Acord d'Incorporació de la Persona Voluntària» amb les dades del voluntari, per a qualsevol voluntari.
        /// </summary>
        [HttpGet("volunteer-agreement/{voluntariId}")]
        public async Task<IActionResult> GetVolunteerAgreement(int voluntariId)
        {
            var voluntari = await _context.Voluntaris
                .Include(v => v.Tercer)
                .Include(v => v.VoluntarisAmbits).ThenInclude(va => va.AmbitVoluntari)
                .Include(v => v.VoluntarisAmbits).ThenInclude(va => va.SubambitVoluntari)
                .FirstOrDefaultAsync(v => v.Id == voluntariId);

            if (voluntari == null)
            {
                return NotFound();
            }

            var pdf = _pdfService.GenerateVolunteerAgreement(voluntari);
            return PdfEnLinia(pdf, NomFitxer(voluntari, PrefixAcord));
        }

        /// <summary>
        /// El PDF s'obre directament al navegador (no es baixa); el nom només s'usa si la persona decideix desar-lo.
        /// </summary>
        private FileContentResult PdfEnLinia(byte[] pdf, string nom)
        {
            var disposicio = new ContentDispositionHeaderValue("inline");
            disposicio.SetHttpFileName(nom);
            Response.Headers[HeaderNames.ContentDisposition] = disposicio.ToString();
            return File(pdf, "application/pdf");
        }

        private const string PrefixSolicitud = "Solicitud_persona_cuidadora";
        private const string PrefixAcord = "Acord_incorporacio_voluntari";

        /// <summary>Nom de fitxer sense caràcters que els navegadors o els sistemes de fitxers no admeten.</summary>
        public static string NomFitxer(Voluntari voluntari, string prefix = PrefixSolicitud)
        {
            var nom = voluntari.Tercer?.NomComplet ?? $"voluntari-{voluntari.Id}";
            var net = string.Concat(nom.Select(c => char.IsLetterOrDigit(c) ? c : '_')).Trim('_');
            return $"{prefix}_{(net.Length == 0 ? voluntari.Id.ToString() : net)}.pdf";
        }
    }
}
