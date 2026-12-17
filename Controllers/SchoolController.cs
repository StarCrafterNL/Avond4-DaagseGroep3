using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;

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

            ViewBag.School = school;

return View();
        }



        // Detailweergave van een leerling van de eigen school (US 9.3)
[HttpGet]
public async Task<IActionResult> Details(int id)
{
    var huidigeSchoolId = GetIngelogdeSchoolId();
    if (huidigeSchoolId == null) return Forbid();

    var inschrijving = await _context.Inschrijvingen
        .AsNoTracking()
        .Where(i => i.Id == id)
        .Select(i => new
        {
            i.Id,
            i.GebruikerId
        })
        .FirstOrDefaultAsync();

    if (inschrijving == null) return NotFound();

    if (inschrijving.GebruikerId != huidigeSchoolId.Value)
    {
        return Forbid();
    }

    var leerling = await (
        from i in _context.Inschrijvingen.AsNoTracking()

        join deelnemer in _context.Deelnemers.AsNoTracking()
            on i.DeelnemerId equals deelnemer.Id

        join afstand in _context.EvenementAfstanden.AsNoTracking()
            on i.EvenementAfstandId equals afstand.Id

        join evenement in _context.Evenementen.AsNoTracking()
            on i.EvenementId equals evenement.Id

        where i.Id == id
            && i.GebruikerId == huidigeSchoolId.Value
            && afstand.EvenementId == evenement.Id

        select new
        {
            i.Id,
            LeerlingNaam = deelnemer.Naam,
            Groep = deelnemer.Groep,
            EvenementNaam = evenement.Naam,
            AfstandKm = afstand.AfstandKm,
            i.Status,
            i.InschrijfDatum
        }
    ).FirstOrDefaultAsync();

    if (leerling == null) return NotFound();

    ViewBag.InschrijvingId = leerling.Id;
    ViewBag.LeerlingNaam = leerling.LeerlingNaam;
    ViewBag.Groep = leerling.Groep;
    ViewBag.EvenementNaam = leerling.EvenementNaam;
    ViewBag.AfstandKm = leerling.AfstandKm;
    ViewBag.Status = leerling.Status;
    ViewBag.InschrijfDatum = leerling.InschrijfDatum;

    return View();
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

            var data = await (
    from inschrijving in _context.Inschrijvingen.AsNoTracking()

    join deelnemer in _context.Deelnemers.AsNoTracking()
        on inschrijving.DeelnemerId equals deelnemer.Id

    join afstand in _context.EvenementAfstanden.AsNoTracking()
        on inschrijving.EvenementAfstandId equals afstand.Id

    join evenement in _context.Evenementen.AsNoTracking()
        on inschrijving.EvenementId equals evenement.Id

    where inschrijving.GebruikerId == huidigeSchoolId.Value
        && afstand.EvenementId == evenement.Id

    orderby inschrijving.InschrijfDatum descending

    select new
    {
        inschrijving.Id,
        SchoolId = inschrijving.GebruikerId,
        LeerlingNaam = deelnemer.Naam,
        Groep = deelnemer.Groep.ToString(),
        EvenementId = evenement.Id,
        EvenementNaam = evenement.Naam,
        AfstandKm = afstand.AfstandKm,
        inschrijving.Status
    }
).ToListAsync();

            return Ok(data);
        }

        [HttpGet("/api/school/inschrijvingen/{id:int}")]
public async Task<IActionResult> GetInschrijvingDetailApi(int id)
{
    var huidigeSchoolId = GetIngelogdeSchoolId();

    if (huidigeSchoolId == null)
        return StatusCode(403, new { melding = "Geen geldige schoolsessie." });

    var inschrijving = await _context.Inschrijvingen
        .AsNoTracking()
        .Where(i => i.Id == id)
        .Select(i => new
        {
            i.Id,
            i.GebruikerId
        })
        .FirstOrDefaultAsync();

    if (inschrijving == null) return NotFound();

    if (inschrijving.GebruikerId != huidigeSchoolId.Value)
    {
        return StatusCode(403, new
        {
            melding = "Toegang geweigerd: deze leerling hoort bij een andere school."
        });
    }

    var leerling = await (
        from i in _context.Inschrijvingen.AsNoTracking()

        join deelnemer in _context.Deelnemers.AsNoTracking()
            on i.DeelnemerId equals deelnemer.Id

        join afstand in _context.EvenementAfstanden.AsNoTracking()
            on i.EvenementAfstandId equals afstand.Id

        join evenement in _context.Evenementen.AsNoTracking()
            on i.EvenementId equals evenement.Id

        where i.Id == id
            && i.GebruikerId == huidigeSchoolId.Value
            && afstand.EvenementId == evenement.Id

        select new
        {
            i.Id,
            SchoolId = i.GebruikerId,
            LeerlingNaam = deelnemer.Naam,
            Groep = deelnemer.Groep.ToString(),
            EvenementId = evenement.Id,
            EvenementNaam = evenement.Naam,
            AfstandKm = afstand.AfstandKm,
            i.Status,
            i.InschrijfDatum
        }
    ).FirstOrDefaultAsync();

    if (leerling == null) return NotFound();

    return Ok(leerling);
}

    }
}