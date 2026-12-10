using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;
using Avond4Daagse.Models;

namespace Avond4Daagse.Controllers
{
    public class AdminController : Controller
    {
        private readonly AppDbContext _context;

        public AdminController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet("/api/admin/overzicht")]
        public async Task<IActionResult> GetAdminOverzicht()
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
                return Unauthorized(new { melding = "Niet ingelogd." });

            if (!User.IsInRole("Admin"))
                return StatusCode(403, new { melding = "Alleen een Admin heeft toegang tot dit overzicht." });

            var evenementen = await _context.Evenementen
                .OrderByDescending(e => e.StartDatum)
                .Select(e => new
                {
                    e.Id,
                    e.Naam,
                    e.Organisatie,
                    e.Locatie,
                    startDatum = e.StartDatum.ToString("yyyy-MM-dd"),
                    startDatumWeergave = e.StartDatum.ToString("dd-MM-yyyy"),
                    eindDatumWeergave = e.EindDatum.ToString("dd-MM-yyyy")
                })
                .ToListAsync();

            var gebruikers = await _context.Gebruikers
                .OrderBy(g => g.Naam)
                .Select(g => new
                {
                    g.Id,
                    g.Naam,
                    g.Email,
                    g.Rol
                })
                .ToListAsync();

            var koppelingen = await _context.EvenementGebruikers
                .Where(eg => eg.Rol != "Admin")
                .Include(eg => eg.Evenement)
                .Include(eg => eg.Gebruiker)
                .OrderByDescending(eg => eg.GekoppeldOp)
                .Select(eg => new
                {
                    eg.Id,
                    eg.EvenementId,
                    evenementNaam = eg.Evenement != null ? eg.Evenement.Naam : "Onbekend",
                    eg.GebruikerId,
                    gebruikerNaam = eg.Gebruiker != null ? eg.Gebruiker.Naam : "Onbekend",
                    gebruikerEmail = eg.Gebruiker != null ? eg.Gebruiker.Email : "",
                    eg.Rol
                })
                .ToListAsync();

            return Ok(new { evenementen, gebruikers, koppelingen });
        }

        [HttpPost("/api/admin/evenementen")]
        public async Task<IActionResult> MaakEvenementAan([FromBody] AdminEvenementDto dto)
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
                return Unauthorized(new { melding = "Niet ingelogd." });

            if (!User.IsInRole("Admin"))
                return StatusCode(403, new { melding = "Alleen een Admin mag nieuwe evenementen aanmaken." });

            if (dto == null || string.IsNullOrWhiteSpace(dto.Naam) || string.IsNullOrWhiteSpace(dto.Locatie) || dto.StartDatum == default)
                return BadRequest(new { melding = "Vul naam, locatie en startdatum in." });

            var start = dto.StartDatum.Date;
            var nieuwEvenement = new Evenement
            {
                Naam = dto.Naam.Trim(),
                Organisatie = string.IsNullOrWhiteSpace(dto.Organisatie) ? "Stichting Avond4Daagse" : dto.Organisatie.Trim(),
                Locatie = dto.Locatie.Trim(),
                StartDatum = start,
                EindDatum = start.AddDays(3),
                Dagen = new List<EvenementDag>
                {
                    new() { DagNummer = 1, Datum = start },
                    new() { DagNummer = 2, Datum = start.AddDays(1) },
                    new() { DagNummer = 3, Datum = start.AddDays(2) },
                    new() { DagNummer = 4, Datum = start.AddDays(3) }
                }
            };

            _context.Evenementen.Add(nieuwEvenement);
            await _context.SaveChangesAsync();

            // Maak direct standaard tijdvakken en routeposten aan voor deze nieuwe editie
            _context.Tijdvakken.AddRange(
                new Tijdvak { EvenementId = nieuwEvenement.Id, Datum = start, DagNaam = $"Avond 1 ({start:dd-MM})", Tijdslot = "17:00 - 19:30", TaakOmschrijving = "Startpost & Inschrijfbalie" },
                new Tijdvak { EvenementId = nieuwEvenement.Id, Datum = start, DagNaam = $"Avond 1 ({start:dd-MM})", Tijdslot = "19:30 - 21:30", TaakOmschrijving = "Verkeersregelaar & Finish" },
                new Tijdvak { EvenementId = nieuwEvenement.Id, Datum = start.AddDays(1), DagNaam = $"Avond 2 ({start.AddDays(1):dd-MM})", Tijdslot = "17:00 - 21:30", TaakOmschrijving = "Verkeersregelaar & Rustpost" },
                new Tijdvak { EvenementId = nieuwEvenement.Id, Datum = start.AddDays(2), DagNaam = $"Avond 3 ({start.AddDays(2):dd-MM})", Tijdslot = "17:00 - 21:30", TaakOmschrijving = "Verkeersregelaar & Route" },
                new Tijdvak { EvenementId = nieuwEvenement.Id, Datum = start.AddDays(3), DagNaam = $"Avond 4 ({start.AddDays(3):dd-MM} - Intocht)", Tijdslot = "17:00 - 22:00", TaakOmschrijving = "Begeleiding Intocht & Finish" }
            );

            _context.Routeposten.AddRange(
                new Routepost { EvenementId = nieuwEvenement.Id, Naam = "Post 1: Start- & Finishkruising", LocatieOmschrijving = dto.Locatie.Trim(), IsGevaarlijkKruispunt = true },
                new Routepost { EvenementId = nieuwEvenement.Id, Naam = "Post 2: Hoofdweg Oversteek", LocatieOmschrijving = "Doorgaande weg halverwege route", IsGevaarlijkKruispunt = true },
                new Routepost { EvenementId = nieuwEvenement.Id, Naam = "Post 3: Intocht & Finishgebied", LocatieOmschrijving = "Begeleiding publiek en wandelaars", IsGevaarlijkKruispunt = false }
            );

            await _context.SaveChangesAsync();

            return Ok(new { succes = true, evenementId = nieuwEvenement.Id, melding = $"Evenement '{nieuwEvenement.Naam}' is aangemaakt!" });
        }

        [HttpPost("/api/admin/koppelingen")]
        public async Task<IActionResult> KoppelGebruikerAanEvenement([FromBody] AdminKoppelingDto dto)
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
                return Unauthorized(new { melding = "Niet ingelogd." });

            if (!User.IsInRole("Admin"))
                return StatusCode(403, new { melding = "Alleen een Admin mag gebruikers met rollen koppelen." });

            if (dto == null || dto.EvenementId <= 0 || dto.GebruikerId <= 0 || string.IsNullOrWhiteSpace(dto.Rol))
                return BadRequest(new { melding = "Selecteer een evenement, gebruiker en rol." });

            string rol = dto.Rol.Trim();
            var toegestaneEvenementRollen = new[]
            {
                "Deelnemer",
                "Vrijwilliger",
                "Routebeheerder",
                "Penningmeester",
                "Voorzitter",
                "Beheerder"
            };

            if (!toegestaneEvenementRollen.Contains(rol))
                return BadRequest(new { melding = $"De rol '{rol}' is een overkoepelende systeemrol en kan niet aan een los evenement worden gekoppeld." });

            bool bestaatAl = await _context.EvenementGebruikers
                .AnyAsync(eg => eg.EvenementId == dto.EvenementId && eg.GebruikerId == dto.GebruikerId && eg.Rol == rol);

            if (bestaatAl)
                return BadRequest(new { melding = "Deze gebruiker heeft deze rol al binnen dit evenement." });

            _context.EvenementGebruikers.Add(new EvenementGebruiker
            {
                EvenementId = dto.EvenementId,
                GebruikerId = dto.GebruikerId,
                Rol = rol
            });

            await _context.SaveChangesAsync();
            return Ok(new { succes = true, melding = $"Gebruiker is als '{rol}' toegevoegd aan het evenement!" });
        }

        [HttpDelete("/api/admin/koppelingen/{id}")]
        public async Task<IActionResult> VerwijderAdminKoppeling(int id)
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
                return Unauthorized();

            if (!User.IsInRole("Admin"))
                return StatusCode(403, new { melding = "Geen rechten." });

            var koppeling = await _context.EvenementGebruikers.FindAsync(id);
            if (koppeling == null) return NotFound();

            _context.EvenementGebruikers.Remove(koppeling);
            await _context.SaveChangesAsync();
            return Ok(new { succes = true });
        }
    }

    public class AdminEvenementDto
    {
        public string Naam { get; set; } = string.Empty;
        public string Organisatie { get; set; } = string.Empty;
        public string Locatie { get; set; } = string.Empty;
        public DateTime StartDatum { get; set; }
    }

    public class AdminKoppelingDto
    {
        public int EvenementId { get; set; }
        public int GebruikerId { get; set; }
        public string Rol { get; set; } = "Deelnemer";
    }
}