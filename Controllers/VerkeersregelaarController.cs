using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;

namespace Avond4Daagse.Controllers
{
    [Authorize(Roles = "Verkeersregelaar,Admin")]
    [Route("api/verkeersregelaar")]
    public class VerkeersregelaarController : Controller
    {
        private readonly AppDbContext _db;

        public VerkeersregelaarController(AppDbContext db)
        {
            _db = db;
        }

        // GET: /Verkeersregelaar/MijnPlanning
        [HttpGet("/Verkeersregelaar/MijnPlanning")]
        public IActionResult MijnPlanning()
        {
            return PhysicalFile(
                Path.Combine(Directory.GetCurrentDirectory(), "clientapp", "src", "pages", "mijn-planning.html"),
                "text/html");
        }

        // GET: /api/verkeersregelaar/mijn-indeling
        [HttpGet("mijn-indeling")]
        public async Task<IActionResult> GetMijnIndeling()
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdClaim, out int gebruikerId))
            {
                return Unauthorized(new { bericht = "Niet ingelogd." });
            }

            var indelingen = await _db.VerkeersregelaarInplanningen
                .AsNoTracking()
                .Where(i => i.GebruikerId == gebruikerId && i.Tijdvak != null && i.Routepost != null)
                .OrderBy(i => i.Tijdvak!.Datum)
                .ThenBy(i => i.Tijdvak!.Tijdslot)
                .Select(i => new
                {
                    id = i.Id,
                    datum = i.Tijdvak!.Datum,
                    dagNaam = i.Tijdvak!.DagNaam,
                    tijdslot = i.Tijdvak!.Tijdslot,
                    postNaam = i.Routepost!.Naam,
                    locatieOmschrijving = i.Routepost!.LocatieOmschrijving,
                    isGevaarlijkKruispunt = i.Routepost!.IsGevaarlijkKruispunt
                })
                .ToListAsync();

            return Ok(indelingen);
        }
    }
}