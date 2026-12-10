using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;
using Route = Avond4DaagseEfCore.Models.Route;

namespace Avond4Daagse.Controllers
{
    [Authorize(Roles = "Scholen")]
    public class SchoolController : Controller
    {
        private readonly AppDbContext _context;

        public SchoolController(AppDbContext context)
        {
            _context = context;
        }

        private int? GetIngelogdeSchoolId()
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(idClaim, out var schoolId) ? schoolId : null;
        }

        // Overzicht van uitsluitend de eigen leerlingen (US 9.3)
        // Blokkeert directe URL-manipulatie zoals /School/Index/2 of /School?schoolId=2
        [HttpGet]
        public async Task<IActionResult> Index(int? id, int? schoolId)
        {
            var huidigeSchoolId = GetIngelogdeSchoolId();
            if (huidigeSchoolId == null) return Forbid();

            int? opgevraagdeSchoolId = id ?? schoolId;
            if (opgevraagdeSchoolId.HasValue && opgevraagdeSchoolId.Value != huidigeSchoolId.Value)
            {
                return Forbid();
            }

            var school = await _context.Gebruikers
                .FirstOrDefaultAsync(g => g.Id == huidigeSchoolId.Value && g.Rol == "Scholen");

            if (school == null) return Forbid();

            var eigenInschrijvingen = await _context.Inschrijvingen
                .Include(i => i.Route)
                .Where(i => i.GebruikerId == huidigeSchoolId.Value)
                .OrderByDescending(i => i.InschrijfDatum)
                .ToListAsync();

            ViewBag.School = school;
            ViewBag.Routes = await _context.Routes.OrderBy(r => r.AfstandKm).ToListAsync();

            return View(eigenInschrijvingen);
        }

        // Leerling inschrijven namens de ingelogde school (koppelt altijd aan cookie-ID)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Inschrijven(string leerlingNaam, string groep, int routeId, int? schoolId)
        {
            var huidigeSchoolId = GetIngelogdeSchoolId();
            if (huidigeSchoolId == null) return Forbid();

            if (schoolId.HasValue && schoolId.Value != huidigeSchoolId.Value)
            {
                return Forbid();
            }

            if (string.IsNullOrWhiteSpace(leerlingNaam) || string.IsNullOrWhiteSpace(groep) || routeId <= 0)
            {
                TempData["Fout"] = "Vul de naam van de leerling, de groep en een afstand in.";
                return RedirectToAction(nameof(Index));
            }

            bool routeBestaat = await _context.Routes.AnyAsync(r => r.Id == routeId);
            if (!routeBestaat)
            {
                TempData["Fout"] = "De gekozen route bestaat niet.";
                return RedirectToAction(nameof(Index));
            }

            var inschrijving = new Inschrijving
            {
                GebruikerId = huidigeSchoolId.Value,
                DeelnemerEmail = $"school-{huidigeSchoolId.Value}-{Guid.NewGuid():N}@school.local",
                RouteId = routeId,
                LeerlingNaam = leerlingNaam.Trim(),
                Groep = groep.Trim(),
                Status = "InAfwachting"
            };

            _context.Inschrijvingen.Add(inschrijving);
            await _context.SaveChangesAsync();

            TempData["Succes"] = $"Leerling '{inschrijving.LeerlingNaam}' (groep {inschrijving.Groep}) is ingeschreven.";
            return RedirectToAction(nameof(Index));
        }

        // Detailweergave met IDOR-controle op inschrijvings-ID (/School/Details/5)
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var huidigeSchoolId = GetIngelogdeSchoolId();
            if (huidigeSchoolId == null) return Forbid();

            var inschrijving = await _context.Inschrijvingen
                .Include(i => i.Route)
                .FirstOrDefaultAsync(i => i.Id == id);

            if (inschrijving == null) return NotFound();

            if (inschrijving.GebruikerId != huidigeSchoolId.Value)
            {
                return Forbid();
            }

            return View(inschrijving);
        }

        // Verwijderen met IDOR-controle op inschrijvings-ID
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Verwijder(int id)
        {
            var huidigeSchoolId = GetIngelogdeSchoolId();
            if (huidigeSchoolId == null) return Forbid();

            var inschrijving = await _context.Inschrijvingen
                .FirstOrDefaultAsync(i => i.Id == id);

            if (inschrijving == null) return NotFound();

            if (inschrijving.GebruikerId != huidigeSchoolId.Value)
            {
                return Forbid();
            }

            _context.Inschrijvingen.Remove(inschrijving);
            await _context.SaveChangesAsync();

            TempData["Succes"] = $"Inschrijving van '{inschrijving.LeerlingNaam}' is verwijderd.";
            return RedirectToAction(nameof(Index));
        }

        // JSON API-endpoints voor geautomatiseerde autorisatietests (retourneert exact HTTP 403)

        [HttpGet("/api/school/inschrijvingen")]
        public async Task<IActionResult> GetEigenInschrijvingenApi([FromQuery] int? schoolId)
        {
            var huidigeSchoolId = GetIngelogdeSchoolId();
            if (huidigeSchoolId == null) return StatusCode(403, new { melding = "Geen geldige schoolsessie." });

            if (schoolId.HasValue && schoolId.Value != huidigeSchoolId.Value)
            {
                return StatusCode(403, new { melding = "Toegang geweigerd: je mag geen gegevens van een andere school opvragen." });
            }

            var data = await _context.Inschrijvingen
                .Where(i => i.GebruikerId == huidigeSchoolId.Value)
                .Select(i => new
                {
                    i.Id,
                    SchoolId = i.GebruikerId,
                    i.LeerlingNaam,
                    i.Groep,
                    Route = i.Route != null ? i.Route.Titel : null,
                    AfstandKm = i.Route != null ? i.Route.AfstandKm : 0,
                    i.Status
                })
                .ToListAsync();

            return Ok(data);
        }

        [HttpGet("/api/school/inschrijvingen/{id:int}")]
        public async Task<IActionResult> GetInschrijvingDetailApi(int id)
        {
            var huidigeSchoolId = GetIngelogdeSchoolId();
            if (huidigeSchoolId == null) return StatusCode(403, new { melding = "Geen geldige schoolsessie." });

            var inschrijving = await _context.Inschrijvingen
                .Include(i => i.Route)
                .FirstOrDefaultAsync(i => i.Id == id);

            if (inschrijving == null) return NotFound();

            if (inschrijving.GebruikerId != huidigeSchoolId.Value)
            {
                return StatusCode(403, new { melding = "Toegang geweigerd: deze leerling hoort bij een andere school." });
            }

            return Ok(new
            {
                inschrijving.Id,
                SchoolId = inschrijving.GebruikerId,
                inschrijving.LeerlingNaam,
                inschrijving.Groep,
                Route = inschrijving.Route?.Titel,
                inschrijving.Status
            });
        }

        [HttpDelete("/api/school/inschrijvingen/{id:int}")]
        public async Task<IActionResult> VerwijderInschrijvingApi(int id)
        {
            var huidigeSchoolId = GetIngelogdeSchoolId();
            if (huidigeSchoolId == null) return StatusCode(403, new { melding = "Geen geldige schoolsessie." });

            var inschrijving = await _context.Inschrijvingen.FirstOrDefaultAsync(i => i.Id == id);
            if (inschrijving == null) return NotFound();

            if (inschrijving.GebruikerId != huidigeSchoolId.Value)
            {
                return StatusCode(403, new { melding = "Toegang geweigerd: deze leerling hoort bij een andere school." });
            }

            _context.Inschrijvingen.Remove(inschrijving);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}