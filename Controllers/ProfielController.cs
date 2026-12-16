using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4Daagse.Models;

namespace Avond4Daagse.Controllers
{
    public class ProfielController : Controller
    {
        private readonly AppDbContext _context;

        public ProfielController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet("/api/profiel")]
        public async Task<IActionResult> GetMijnProfiel()
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
            {
                return Unauthorized(new { melding = "Je moet ingelogd zijn om je profiel te bekijken." });
            }

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out int gebruikerId))
            {
                return BadRequest(new { melding = "Ongeldige gebruikerssessie." });
            }

            var gebruiker = await _context.Gebruikers.FindAsync(gebruikerId);
            string naam = gebruiker?.Naam ?? User.FindFirstValue(ClaimTypes.Name) ?? "Onbekend";
            string email = gebruiker?.Email ?? User.FindFirstValue(ClaimTypes.Email) ?? "";
            string systeemRol = gebruiker?.Rol ?? User.FindFirstValue(ClaimTypes.Role) ?? "Deelnemer";
            string actieveRol = User.FindFirstValue(ClaimTypes.Role) ?? systeemRol;

            string schoonEmail = email.Trim().ToLowerInvariant();
            var mijnWandelInschrijvingen = await (
                from i in _context.Inschrijvingen.AsNoTracking()
                join e in _context.Evenementen.AsNoTracking() on i.EvenementId equals e.Id
                join a in _context.EvenementAfstanden.AsNoTracking() on i.EvenementAfstandId equals a.Id
                where i.DeelnemerEmail == schoonEmail
                orderby i.InschrijfDatum descending
                select new
                {
                    inschrijvingId = i.Id,
                    evenementId = e.Id,
                    evenementNaam = e.Naam,
                    locatie = e.Locatie,
                    startDatum = e.StartDatum.ToString("dd-MM-yyyy"),
                    afstandKm = a.AfstandKm,
                    prijs = a.Prijs,
                    status = i.Status
                }
            ).ToListAsync();

            // Zorg dat elke betaalde inschrijving ook als Deelnemer-koppeling in EvenementGebruikers staat
            bool nieuweKoppelingToegevoegd = false;
            foreach (var inschrijving in mijnWandelInschrijvingen)
            {
                bool isBetaald = !string.Equals(inschrijving.status, "Openstaand", StringComparison.OrdinalIgnoreCase);
                if (isBetaald)
                {
                    bool koppelingBestaat = await _context.EvenementGebruikers
                        .AnyAsync(eg => eg.GebruikerId == gebruikerId
                                     && eg.EvenementId == inschrijving.evenementId
                                     && eg.Rol == "Deelnemer");

                    if (!koppelingBestaat)
                    {
                        _context.EvenementGebruikers.Add(new EvenementGebruiker
                        {
                            EvenementId = inschrijving.evenementId,
                            GebruikerId = gebruikerId,
                            Rol = "Deelnemer"
                        });
                        nieuweKoppelingToegevoegd = true;
                    }
                }
            }

            if (nieuweKoppelingToegevoegd)
            {
                await _context.SaveChangesAsync();
            }

            var alleEvenementen = await _context.Evenementen
                .OrderBy(e => e.StartDatum)
                .Select(e => new
                {
                    e.Id,
                    e.Naam,
                    e.Locatie,
                    e.Organisatie,
                    startDatum = e.StartDatum.ToString("dd-MM-yyyy"),
                    eindDatum = e.EindDatum.ToString("dd-MM-yyyy")
                })
                .ToListAsync();

            var mijnDeelnames = await _context.EvenementGebruikers
                .Where(eg => eg.GebruikerId == gebruikerId && eg.Rol != "Admin")
                .Include(eg => eg.Evenement)
                .OrderByDescending(eg => eg.GekoppeldOp)
                .Select(eg => new
                {
                    eg.Id,
                    eg.EvenementId,
                    evenementNaam = eg.Evenement != null ? eg.Evenement.Naam : "Onbekend evenement",
                    locatie = eg.Evenement != null ? eg.Evenement.Locatie : "",
                    startDatum = eg.Evenement != null ? eg.Evenement.StartDatum.ToString("dd-MM-yyyy") : "",
                    eg.Rol,
                    ingeschrevenOp = eg.GekoppeldOp.ToLocalTime().ToString("dd-MM-yyyy")
                })
                .ToListAsync();
            // Haal de contactvragen van de ingelogde gebruiker op
            string? contactSessieEmail = User.FindFirstValue(ClaimTypes.Email);

bool contactAccountGeldig =
    gebruiker != null &&
    !string.IsNullOrWhiteSpace(contactSessieEmail) &&
    string.Equals(gebruiker.Email, contactSessieEmail,
        StringComparison.OrdinalIgnoreCase);
var mijnContactvragen = await (
    from c in _context.ContactVragen.AsNoTracking()
    join e in _context.Evenementen.AsNoTracking()
        on c.EvenementId equals e.Id
    where contactAccountGeldig && c.GebruikerId == gebruikerId
    orderby c.Datum descending
    select new
    {
        c.Id,
        c.EvenementId,
        evenementNaam = e.Naam,
        locatie = e.Locatie,
        startDatum = e.StartDatum.ToString("dd-MM-yyyy"),
        c.Bericht,
        c.Status,
        c.Antwoord,
        c.Datum
    }
).ToListAsync();
            return Ok(new
{
    gebruikerId,
    naam,
    email,
    hoofdRol = actieveRol,
    systeemRol,
    alleEvenementen,
    mijnDeelnames,
    mijnWandelInschrijvingen,
    mijnContactvragen
});
        }

        [HttpPost("/api/profiel/inschrijven")]
        public async Task<IActionResult> SchrijfInVoorEvenement([FromBody] ProfielInschrijfDto dto)
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
            {
                return Unauthorized(new { melding = "Niet ingelogd." });
            }

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out int gebruikerId))
            {
                return BadRequest(new { melding = "Ongeldige sessie." });
            }

            if (dto == null || dto.EvenementId <= 0 || string.IsNullOrWhiteSpace(dto.Rol))
            {
                return BadRequest(new { melding = "Kies een evenement en een rol." });
            }

            var toegestaneZelfRollen = new[] { "Vrijwilliger" };
            string gekozenRol = dto.Rol.Trim();
            if (!toegestaneZelfRollen.Contains(gekozenRol))
            {
                return BadRequest(new { melding = "Je kunt jezelf via je profiel alleen inschrijven als Vrijwilliger." });
            }

            bool evenementBestaat = await _context.Evenementen.AnyAsync(e => e.Id == dto.EvenementId);
            if (!evenementBestaat)
            {
                return NotFound(new { melding = "Dit evenement bestaat niet." });
            }

            bool alIngeschreven = await _context.EvenementGebruikers
                .AnyAsync(eg => eg.EvenementId == dto.EvenementId && eg.GebruikerId == gebruikerId && eg.Rol == gekozenRol);

            if (alIngeschreven)
            {
                return BadRequest(new { melding = $"Je staat al ingeschreven als {gekozenRol} voor dit evenement." });
            }

            _context.EvenementGebruikers.Add(new EvenementGebruiker
            {
                EvenementId = dto.EvenementId,
                GebruikerId = gebruikerId,
                Rol = gekozenRol
            });

            await _context.SaveChangesAsync();
            return Ok(new { succes = true, melding = $"Je bent succesvol aangemeld als {gekozenRol}!" });
        }

        [HttpPost("/api/profiel/kies-koppeling/{koppelingId}")]
        public async Task<IActionResult> KiesActieveKoppeling(int koppelingId)
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
                return Unauthorized(new { melding = "Niet ingelogd." });

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out int gebruikerId))
                return BadRequest();

            var koppeling = await _context.EvenementGebruikers
                .Include(eg => eg.Evenement)
                .FirstOrDefaultAsync(eg => eg.Id == koppelingId && eg.GebruikerId == gebruikerId);

            if (koppeling == null)
                return StatusCode(403, new { melding = "Deze koppeling hoort niet bij jouw account." });

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, gebruikerId.ToString()),
                new Claim(ClaimTypes.Name, User.FindFirstValue(ClaimTypes.Name) ?? ""),
                new Claim(ClaimTypes.Email, User.FindFirstValue(ClaimTypes.Email) ?? ""),
                new Claim(ClaimTypes.Role, koppeling.Rol.Trim()),
                new Claim("ActiefEvenementId", koppeling.EvenementId.ToString()),
                new Claim("ActiefEvenementNaam", koppeling.Evenement?.Naam ?? "")
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = true, ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30) });

            return Ok(new
            {
                succes = true,
                evenementId = koppeling.EvenementId,
                evenementNaam = koppeling.Evenement?.Naam,
                rol = koppeling.Rol.Trim(),
                melding = $"Actief gezet op: {koppeling.Evenement?.Naam} als {koppeling.Rol.Trim()}"
            });
        }

        [HttpPost("/api/profiel/herstel-admin")]
        public async Task<IActionResult> HerstelOverkoepelendeAdminRol()
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
                return Unauthorized(new { melding = "Niet ingelogd." });

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out int gebruikerId))
                return BadRequest();

            var gebruiker = await _context.Gebruikers.FindAsync(gebruikerId);
            if (gebruiker == null || !string.Equals(gebruiker.Rol?.Trim(), "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(403, new { melding = "Je account heeft geen overkoepelende Admin-rechten." });
            }

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, gebruiker.Id.ToString()),
                new Claim(ClaimTypes.Name, gebruiker.Naam),
                new Claim(ClaimTypes.Email, gebruiker.Email),
                new Claim(ClaimTypes.Role, "Admin")
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = true, ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30) });

            return Ok(new
            {
                succes = true,
                rol = "Admin",
                melding = "Je bent weer actief als overkoepelende systeem-Admin."
            });
        }

        [HttpDelete("/api/profiel/uitschrijven/{koppelingId}")]
        public async Task<IActionResult> SchrijfUitVanEvenement(int koppelingId)
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
            {
                return Unauthorized();
            }

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out int gebruikerId))
            {
                return BadRequest();
            }

            var koppeling = await _context.EvenementGebruikers
                .FirstOrDefaultAsync(eg => eg.Id == koppelingId && eg.GebruikerId == gebruikerId);

            if (koppeling == null)
            {
                return NotFound(new { melding = "Inschrijving niet gevonden." });
            }

            _context.EvenementGebruikers.Remove(koppeling);
            await _context.SaveChangesAsync();
            return Ok(new { succes = true, melding = "Je bent uitgeschreven voor dit evenement." });
        }
    }

    public class ProfielInschrijfDto
    {
        public int EvenementId { get; set; }
        public string Rol { get; set; } = "Vrijwilliger";
    }
}