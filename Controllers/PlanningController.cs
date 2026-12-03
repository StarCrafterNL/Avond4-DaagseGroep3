using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4Daagse.Models;
using Avond4Daagse.Services;

namespace Avond4Daagse.Controllers
{
    public class PlanningController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;

        public PlanningController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        [HttpGet("/api/planning/certificaat-bestand/{id}")]
        public async Task<IActionResult> OpenCertificaatBestand(int id)
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
            {
                return Unauthorized();
            }

            if (!User.IsInRole("Routebeheerder"))
            {
                return StatusCode(403, new { melding = "Geen toegang: alleen de routebeheerder mag certificaten inzien." });
            }

            int? evId = await EvenementSessieHelper.GetActiefEvenementIdAsync(_context, User);

            var certificaat = await _context.VerkeersregelaarCertificaten.FindAsync(id);
            if (certificaat == null || certificaat.EvenementId != evId)
            {
                return NotFound(new { melding = "Certificaat niet gevonden binnen jouw gekozen Avond4daagse." });
            }

            string veiligeBestandsnaam = Path.GetFileName(certificaat.OpgeslagenBestandspad);
            string volledigPad = Path.Combine(_env.ContentRootPath, "App_Data", "Certificaten", veiligeBestandsnaam);

            if (!System.IO.File.Exists(volledigPad))
            {
                return NotFound(new { melding = "Bestand ontbreekt op de server." });
            }

            string ext = Path.GetExtension(volledigPad).ToLowerInvariant();
            string contentType = ext switch
            {
                ".pdf" => "application/pdf",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                _ => "application/octet-stream"
            };

            Response.Headers.ContentDisposition = $"inline; filename=\"{certificaat.OrigineleBestandsnaam}\"";
            return PhysicalFile(volledigPad, contentType);
        }

        [HttpGet("/api/planning/overzicht")]
        public async Task<IActionResult> GetPlanningOverzicht()
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
            {
                return Unauthorized(new { melding = "Niet ingelogd." });
            }

            bool isRoutebeheerder = User.IsInRole("Routebeheerder");
            bool isBestuur = User.IsInRole("Voorzitter") || User.IsInRole("Beheerder");

            if (!isRoutebeheerder && !isBestuur)
            {
                return StatusCode(403, new { melding = "Geen toegang tot de verkeersregelaarsplanning." });
            }

            int? evId = await EvenementSessieHelper.GetActiefEvenementIdAsync(_context, User);

            if (evId == null)
            {
                return StatusCode(403, new { melding = "Kies eerst een actieve Avond4daagse op je profielpagina." });
            }

            var alleCertificaten = await _context.VerkeersregelaarCertificaten
                .Include(c => c.Gebruiker)
                .Where(c => c.EvenementId == evId)
                .OrderByDescending(c => c.GeuploadOp)
                .ToListAsync();

            var certificatenVoorResponse = isRoutebeheerder
                ? alleCertificaten.Select(c => new
                {
                    c.Id,
                    c.GebruikerId,
                    vrijwilligerNaam = c.Gebruiker != null ? c.Gebruiker.Naam : "Onbekend",
                    vrijwilligerEmail = c.Gebruiker != null ? c.Gebruiker.Email : "",
                    c.OrigineleBestandsnaam,
                    downloadUrl = $"/api/planning/certificaat-bestand/{c.Id}",
                    c.Status,
                    c.AfkeurReden,
                    geuploadOp = c.GeuploadOp.ToLocalTime().ToString("dd-MM-yyyy HH:mm")
                }).Cast<object>().ToList()
                : new List<object>();

            var goedgekeurdeIds = alleCertificaten
                .Where(c => c.Status == "Goedgekeurd")
                .Select(c => c.GebruikerId)
                .Distinct()
                .ToList();

            var beschikbaarheden = await _context.VrijwilligerBeschikbaarheden
                .Include(b => b.Tijdvak)
                .Where(b => goedgekeurdeIds.Contains(b.GebruikerId) && b.IsBeschikbaar && b.Tijdvak != null && b.Tijdvak.EvenementId == evId)
                .ToListAsync();

            var goedgekeurdeRegelaars = alleCertificaten
                .Where(c => c.Status == "Goedgekeurd")
                .GroupBy(c => c.GebruikerId)
                .Select(g => g.First())
                .Select(c => new
                {
                    gebruikerId = c.GebruikerId,
                    naam = c.Gebruiker != null ? c.Gebruiker.Naam : "Onbekend",
                    email = c.Gebruiker != null ? c.Gebruiker.Email : "",
                    beschikbareTijdvakIds = beschikbaarheden
                        .Where(b => b.GebruikerId == c.GebruikerId)
                        .Select(b => b.TijdvakId)
                        .ToList()
                })
                .ToList();

            var routeposten = await _context.Routeposten
                .Where(r => r.EvenementId == evId)
                .OrderBy(r => r.Id)
                .ToListAsync();

            var beschikbareTijdvakIds = beschikbaarheden
                .Select(b => b.TijdvakId)
                .Distinct()
                .ToList();

            var tijdvakken = await _context.Tijdvakken
                .Where(t => t.EvenementId == evId && beschikbareTijdvakIds.Contains(t.Id))
                .OrderBy(t => t.Datum)
                .ThenBy(t => t.Id)
                .ToListAsync();

            var planning = await _context.VerkeersregelaarInplanningen
                .Include(p => p.Gebruiker)
                .Include(p => p.Routepost)
                .Include(p => p.Tijdvak)
                .Where(p => p.Tijdvak != null && p.Tijdvak.EvenementId == evId)
                .OrderBy(p => p.Tijdvak!.Datum)
                .ThenBy(p => p.TijdvakId)
                .ThenBy(p => p.RoutepostId)
                .Select(p => new
                {
                    p.Id,
                    p.GebruikerId,
                    regelaarNaam = p.Gebruiker != null ? p.Gebruiker.Naam : "Onbekend",
                    p.RoutepostId,
                    routepostNaam = p.Routepost != null ? p.Routepost.Naam : "",
                    p.TijdvakId,
                    dagNaam = p.Tijdvak != null ? p.Tijdvak.DagNaam : "",
                    tijdslot = p.Tijdvak != null ? p.Tijdvak.Tijdslot : ""
                })
                .ToListAsync();

            return Ok(new
            {
                certificaten = certificatenVoorResponse,
                goedgekeurdeRegelaars,
                routeposten,
                tijdvakken,
                planning
            });
        }

        [HttpPost("/api/planning/certificaat-status")]
        public async Task<IActionResult> WijzigCertificaatStatus([FromBody] CertificaatStatusDto dto)
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
            {
                return Unauthorized(new { melding = "Niet ingelogd." });
            }

            if (!User.IsInRole("Routebeheerder"))
            {
                return StatusCode(403, new { melding = "Alleen een routebeheerder mag certificaten beoordelen." });
            }

            if (dto == null || (dto.Status != "Goedgekeurd" && dto.Status != "Afgekeurd"))
            {
                return BadRequest(new { melding = "Ongeldige status." });
            }

            if (dto.Status == "Afgekeurd" && string.IsNullOrWhiteSpace(dto.AfkeurReden))
            {
                return BadRequest(new { melding = "Geef een korte reden op bij het afkeuren van een certificaat." });
            }

            int? evId = await EvenementSessieHelper.GetActiefEvenementIdAsync(_context, User);

            var certificaat = await _context.VerkeersregelaarCertificaten.FindAsync(dto.CertificaatId);
            if (certificaat == null || certificaat.EvenementId != evId)
            {
                return NotFound(new { melding = "Certificaat niet gevonden binnen jouw gekozen Avond4daagse." });
            }

            certificaat.Status = dto.Status;
            certificaat.AfkeurReden = dto.Status == "Afgekeurd" ? dto.AfkeurReden!.Trim() : null;
            await _context.SaveChangesAsync();

            return Ok(new { succes = true, melding = $"Certificaat is gemarkeerd als '{dto.Status}'." });
        }

        [HttpPost("/api/planning/inplannen")]
        public async Task<IActionResult> PlanVerkeersregelaarIn([FromBody] InplanningAanmakenDto dto)
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
            {
                return Unauthorized(new { melding = "Niet ingelogd." });
            }

            if (!User.IsInRole("Routebeheerder"))
            {
                return StatusCode(403, new { melding = "Alleen de routebeheerder mag verkeersregelaars inplannen." });
            }

            int? evId = await EvenementSessieHelper.GetActiefEvenementIdAsync(_context, User);

            if (evId == null)
            {
                return StatusCode(403, new { melding = "Kies eerst een actieve Avond4daagse op je profielpagina." });
            }

            if (dto == null || dto.GebruikerId <= 0 || dto.RoutepostId <= 0 || dto.TijdvakId <= 0)
            {
                return BadRequest(new { melding = "Selecteer een verkeersregelaar, routepost en tijdvak." });
            }

            bool postOk = await _context.Routeposten.AnyAsync(r => r.Id == dto.RoutepostId && r.EvenementId == evId);
            if (!postOk)
            {
                return StatusCode(403, new { melding = "Deze routepost hoort niet bij jouw gekozen Avond4daagse." });
            }

            bool tijdvakOk = await _context.Tijdvakken.AnyAsync(t => t.Id == dto.TijdvakId && t.EvenementId == evId);
            if (!tijdvakOk)
            {
                return StatusCode(403, new { melding = "Dit tijdvak hoort niet bij jouw gekozen Avond4daagse." });
            }

            bool vrijwilligerOk = await _context.EvenementGebruikers
                .AnyAsync(eg => eg.GebruikerId == dto.GebruikerId && eg.EvenementId == evId);
            if (!vrijwilligerOk)
            {
                return StatusCode(403, new { melding = "Deze vrijwilliger is nog niet aangemeld voor jouw gekozen Avond4daagse (laat hem dit doen via Mijn Profiel)." });
            }

            bool isGecertificeerd = await _context.VerkeersregelaarCertificaten
                .AnyAsync(c => c.GebruikerId == dto.GebruikerId && c.EvenementId == evId && c.Status == "Goedgekeurd");

            if (!isGecertificeerd)
            {
                return BadRequest(new { melding = "Deze vrijwilliger heeft nog geen goedgekeurd verkeersregelaar-certificaat voor dit evenement." });
            }

            bool alIngeplandOpTijdvak = await _context.VerkeersregelaarInplanningen
                .AnyAsync(p => p.GebruikerId == dto.GebruikerId && p.TijdvakId == dto.TijdvakId);

            if (alIngeplandOpTijdvak)
            {
                return BadRequest(new { melding = "Dubbele boeking geblokkeerd: deze verkeersregelaar staat al ingepland op dit tijdvak." });
            }

            _context.VerkeersregelaarInplanningen.Add(new VerkeersregelaarInplanning
            {
                GebruikerId = dto.GebruikerId,
                RoutepostId = dto.RoutepostId,
                TijdvakId = dto.TijdvakId
            });

            await _context.SaveChangesAsync();
            return Ok(new { succes = true, melding = "Verkeersregelaar succesvol ingepland op de routepost!" });
        }

        [HttpDelete("/api/planning/inplannen/{id}")]
        public async Task<IActionResult> VerwijderInplanning(int id)
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
            {
                return Unauthorized();
            }

            if (!User.IsInRole("Routebeheerder"))
            {
                return StatusCode(403, new { melding = "Geen rechten om inplanning te verwijderen." });
            }

            int? evId = await EvenementSessieHelper.GetActiefEvenementIdAsync(_context, User);

            var item = await _context.VerkeersregelaarInplanningen
                .Include(p => p.Tijdvak)
                .FirstOrDefaultAsync(p => p.Id == id && p.Tijdvak != null && p.Tijdvak.EvenementId == evId);

            if (item == null) return NotFound();

            _context.VerkeersregelaarInplanningen.Remove(item);
            await _context.SaveChangesAsync();
            return Ok(new { succes = true });
        }
    }

    public class CertificaatStatusDto
    {
        public int CertificaatId { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? AfkeurReden { get; set; }
    }

    public class InplanningAanmakenDto
    {
        public int GebruikerId { get; set; }
        public int RoutepostId { get; set; }
        public int TijdvakId { get; set; }
    }
}