using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4Daagse.Models;
using Avond4Daagse.Services;

namespace Avond4Daagse.Controllers
{
    public class VrijwilligerController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;

        public VrijwilligerController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        [HttpPost("/api/vrijwilliger/registreer")]
        public async Task<IActionResult> RegistreerVrijwilliger([FromBody] VrijwilligerRegistratieDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Naam) || string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.Wachtwoord))
            {
                return BadRequest(new { melding = "Vul alle verplichte velden in (naam, e-mailadres en wachtwoord)." });
            }

            if (!dto.Email.Contains("@") || !dto.Email.Contains("."))
            {
                return BadRequest(new { melding = "Voer een geldig e-mailadres in." });
            }

            if (dto.Wachtwoord.Length < 8)
            {
                return BadRequest(new { melding = "Het wachtwoord moet minimaal 8 tekens lang zijn." });
            }

            string schoonEmail = dto.Email.Trim().ToLower();
            bool bestaatAl = await _context.Gebruikers.AnyAsync(g => g.Email.ToLower() == schoonEmail);
            if (bestaatAl)
            {
                return BadRequest(new { melding = "Dit e-mailadres is al geregistreerd. Log hiernaast in." });
            }

            var vrijwilliger = new Gebruiker
            {
                Naam = dto.Naam.Trim(),
                Email = schoonEmail,
                WachtwoordHash = PasswordService.Hash(dto.Wachtwoord),
                Rol = "Vrijwilliger"
            };

            _context.Gebruikers.Add(vrijwilliger);
            await _context.SaveChangesAsync();

            // Koppel nieuwe vrijwilliger alleen aan het eerste standaardevenement (nooit aan nieuw aangemaakte edities)
            var standaardEvenement = await _context.Evenementen
                .OrderBy(e => e.Id)
                .FirstOrDefaultAsync();

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, vrijwilliger.Id.ToString()),
                new Claim(ClaimTypes.Name, vrijwilliger.Naam),
                new Claim(ClaimTypes.Email, vrijwilliger.Email),
                new Claim(ClaimTypes.Role, "Vrijwilliger")
            };

            if (standaardEvenement != null)
            {
                _context.EvenementGebruikers.Add(new EvenementGebruiker
                {
                    EvenementId = standaardEvenement.Id,
                    GebruikerId = vrijwilliger.Id,
                    Rol = "Vrijwilliger"
                });
                await _context.SaveChangesAsync();

                claims.Add(new Claim("ActiefEvenementId", standaardEvenement.Id.ToString()));
                claims.Add(new Claim("ActiefEvenementNaam", standaardEvenement.Naam));
            }

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = true, ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30) });

            return Ok(new { succes = true, naam = vrijwilliger.Naam });
        }

        [HttpGet("/api/vrijwilliger/beschikbaarheid")]
        public async Task<IActionResult> GetBeschikbaarheid()
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
            {
                return Unauthorized(new { melding = "Je moet ingelogd zijn." });
            }

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out int gebruikerId))
            {
                return BadRequest(new { melding = "Ongeldige gebruikerssessie." });
            }

            int? evId = await EvenementSessieHelper.GetActiefEvenementIdAsync(_context, User);
            if (evId == null)
            {
                return BadRequest(new { melding = "Kies eerst een actieve Avond4daagse op je profielpagina." });
            }

            var tijdvakken = await _context.Tijdvakken
                .Where(t => t.EvenementId == evId)
                .OrderBy(t => t.Datum)
                .ThenBy(t => t.Id)
                .ToListAsync();

            var gekozenIds = await _context.VrijwilligerBeschikbaarheden
                .Where(b => b.GebruikerId == gebruikerId && b.IsBeschikbaar)
                .Select(b => b.TijdvakId)
                .ToListAsync();

            var resultaat = tijdvakken.Select(t => new
            {
                t.Id,
                datum = t.Datum.ToString("yyyy-MM-dd"),
                t.DagNaam,
                t.Tijdslot,
                t.TaakOmschrijving,
                isBeschikbaar = gekozenIds.Contains(t.Id)
            });

            return Ok(resultaat);
        }

        [HttpPost("/api/vrijwilliger/beschikbaarheid")]
        public async Task<IActionResult> SlaBeschikbaarheidOp([FromBody] BeschikbaarheidOpslaanDto dto)
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
            {
                return Unauthorized(new { melding = "Niet ingelogd." });
            }

            if (!User.IsInRole("Vrijwilliger") && !User.IsInRole("Voorzitter") && !User.IsInRole("Beheerder"))
            {
                return StatusCode(403, new { melding = "Alleen vrijwilligers kunnen beschikbaarheid doorgeven." });
            }

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out int gebruikerId))
            {
                return BadRequest(new { melding = "Ongeldige gebruikerssessie." });
            }

            int? evId = await EvenementSessieHelper.GetActiefEvenementIdAsync(_context, User);
            if (evId == null)
            {
                return BadRequest(new { melding = "Kies eerst een actieve Avond4daagse op je profielpagina." });
            }

            if (dto == null || dto.GeselecteerdeTijdvakIds == null)
            {
                return BadRequest(new { melding = "Ongeldige invoer ontvangen." });
            }

            var geldigeTijdvakIds = await _context.Tijdvakken
                .Where(t => t.EvenementId == evId)
                .Select(t => t.Id)
                .ToListAsync();

            if (dto.GeselecteerdeTijdvakIds.Any(id => !geldigeTijdvakIds.Contains(id)))
            {
                return BadRequest(new { melding = "Eén of meer geselecteerde tijdvakken behoren niet tot jouw gekozen Avond4daagse." });
            }

            var oudeKeuzes = await _context.VrijwilligerBeschikbaarheden
                .Include(b => b.Tijdvak)
                .Where(b => b.GebruikerId == gebruikerId && b.Tijdvak != null && b.Tijdvak.EvenementId == evId)
                .ToListAsync();

            _context.VrijwilligerBeschikbaarheden.RemoveRange(oudeKeuzes);

            foreach (int tijdvakId in dto.GeselecteerdeTijdvakIds.Distinct())
            {
                _context.VrijwilligerBeschikbaarheden.Add(new VrijwilligerBeschikbaarheid
                {
                    GebruikerId = gebruikerId,
                    TijdvakId = tijdvakId,
                    IsBeschikbaar = true
                });
            }

            await _context.SaveChangesAsync();
            return Ok(new { succes = true, melding = "Je beschikbaarheid voor deze Avond4daagse is succesvol opgeslagen!" });
        }

        [HttpGet("/api/vrijwilliger/certificaat")]
        public async Task<IActionResult> GetCertificaatStatus()
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
            {
                return Unauthorized(new { melding = "Niet ingelogd." });
            }

            if (!User.IsInRole("Vrijwilliger"))
            {
                return StatusCode(403, new { melding = "Geen toegang." });
            }

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out int gebruikerId))
            {
                return BadRequest(new { melding = "Ongeldige sessie." });
            }

            int? evId = await EvenementSessieHelper.GetActiefEvenementIdAsync(_context, User);

            var certificaat = await _context.VerkeersregelaarCertificaten
                .Where(c => c.GebruikerId == gebruikerId && c.EvenementId == evId)
                .OrderByDescending(c => c.GeuploadOp)
                .FirstOrDefaultAsync();

            if (certificaat == null)
            {
                return Ok(new { ingediend = false });
            }

            return Ok(new
            {
                ingediend = true,
                bestandsnaam = certificaat.OrigineleBestandsnaam,
                status = certificaat.Status,
                afkeurReden = certificaat.AfkeurReden,
                datum = certificaat.GeuploadOp.ToLocalTime().ToString("dd-MM-yyyy HH:mm")
            });
        }

        [HttpPost("/api/vrijwilliger/certificaat")]
        [RequestSizeLimit(5 * 1024 * 1024)]
        public async Task<IActionResult> UploadCertificaat(IFormFile? bestand)
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
            {
                return Unauthorized(new { melding = "Je moet ingelogd zijn om een certificaat te uploaden." });
            }

            if (!User.IsInRole("Vrijwilliger"))
            {
                return StatusCode(403, new { melding = "Alleen vrijwilligers kunnen een certificaat uploaden." });
            }

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out int gebruikerId))
            {
                return BadRequest(new { melding = "Ongeldige gebruikerssessie." });
            }

            int? evId = await EvenementSessieHelper.GetActiefEvenementIdAsync(_context, User);
            if (evId == null)
            {
                return BadRequest(new { melding = "Kies eerst een actieve Avond4daagse op je profielpagina." });
            }

            if (bestand == null || bestand.Length == 0)
            {
                return BadRequest(new { melding = "Selecteer eerst een bestand om te uploaden." });
            }

            const long maxGrootteBytes = 5 * 1024 * 1024;
            if (bestand.Length > maxGrootteBytes)
            {
                return BadRequest(new { melding = "Het bestand is te groot. De maximale bestandsgrootte is 5 MB." });
            }

            var toegestaneExtensies = new[] { ".pdf", ".jpg", ".jpeg", ".png" };
            var toegestaneContentTypes = new[] { "application/pdf", "image/jpeg", "image/png" };
            string extensie = Path.GetExtension(bestand.FileName).ToLowerInvariant();

            if (!toegestaneExtensies.Contains(extensie) || !toegestaneContentTypes.Contains(bestand.ContentType.ToLowerInvariant()))
            {
                return BadRequest(new { melding = "Ongeldig bestandsformaat. Alleen PDF, JPG en PNG zijn toegestaan." });
            }

            using (var stream = bestand.OpenReadStream())
            {
                byte[] header = new byte[4];
                int gelezen = await stream.ReadAsync(header, 0, 4);
                if (gelezen < 4)
                {
                    return BadRequest(new { melding = "Het bestand is beschadigd of te klein." });
                }

                bool isPdf = header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46;
                bool isJpg = header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
                bool isPng = header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;

                if (!isPdf && !isJpg && !isPng)
                {
                    return BadRequest(new { melding = "Beveiligingsmelding: de inhoud van het bestand komt niet overeen met een geldige PDF, JPG of PNG." });
                }
            }

            string priveMap = Path.Combine(_env.ContentRootPath, "App_Data", "Certificaten");
            Directory.CreateDirectory(priveMap);

            string veiligeNaam = $"{Guid.NewGuid()}{extensie}";
            string volledigPad = Path.Combine(priveMap, veiligeNaam);

            using (var fileStream = new FileStream(volledigPad, FileMode.Create))
            {
                await bestand.CopyToAsync(fileStream);
            }

            var bestaand = await _context.VerkeersregelaarCertificaten
                .FirstOrDefaultAsync(c => c.GebruikerId == gebruikerId && c.EvenementId == evId);

            string veiligeOrigineleNaam = Path.GetFileName(bestand.FileName);

            if (bestaand != null)
            {
                bestaand.OrigineleBestandsnaam = veiligeOrigineleNaam;
                bestaand.OpgeslagenBestandspad = veiligeNaam;
                bestaand.Status = "In afwachting";
                bestaand.AfkeurReden = null;
                bestaand.GeuploadOp = DateTime.UtcNow;
            }
            else
            {
                _context.VerkeersregelaarCertificaten.Add(new VerkeersregelaarCertificaat
                {
                    EvenementId = evId,
                    GebruikerId = gebruikerId,
                    OrigineleBestandsnaam = veiligeOrigineleNaam,
                    OpgeslagenBestandspad = veiligeNaam,
                    Status = "In afwachting",
                    GeuploadOp = DateTime.UtcNow
                });
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                succes = true,
                bestandsnaam = veiligeOrigineleNaam,
                status = "In afwachting",
                melding = "Certificaat succesvol geüpload en ingediend voor controle."
            });
        }

        [HttpGet("/api/vrijwilliger/mijn-indeling")]
        public async Task<IActionResult> GetMijnIndeling()
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
            {
                return Unauthorized(new { melding = "Je moet ingelogd zijn om je planning te bekijken." });
            }

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out int gebruikerId))
            {
                return BadRequest(new { melding = "Ongeldige gebruikerssessie." });
            }

            int? evId = await EvenementSessieHelper.GetActiefEvenementIdAsync(_context, User);

            var query = _context.VerkeersregelaarInplanningen
                .AsNoTracking()
                .Include(i => i.Tijdvak)
                .Include(i => i.Routepost)
                .Where(i => i.GebruikerId == gebruikerId && i.Tijdvak != null && i.Routepost != null);

            if (evId != null)
            {
                query = query.Where(i => i.Tijdvak!.EvenementId == evId || i.Routepost!.EvenementId == evId);
            }

            var inplanningen = await query
                .OrderBy(i => i.Tijdvak!.Datum)
                .ThenBy(i => i.Tijdvak!.Tijdslot)
                .ToListAsync();

            var gegroepeerdPerDag = inplanningen
                .GroupBy(i => new
                {
                    Datum = i.Tijdvak!.Datum.Date,
                    DagNaam = i.Tijdvak!.DagNaam
                })
                .Select(groep => new
                {
                    datum = groep.Key.Datum.ToString("yyyy-MM-dd"),
                    dagNaam = groep.Key.DagNaam,
                    datumWeergave = groep.Key.Datum.ToString("dd-MM-yyyy"),
                    diensten = groep.Select(d => new
                    {
                        id = d.Id,
                        tijdvak = d.Tijdvak!.Tijdslot,
                        routepost = d.Routepost!.Naam,
                        omschrijving = string.IsNullOrWhiteSpace(d.Routepost!.LocatieOmschrijving)
                            ? d.Tijdvak!.TaakOmschrijving
                            : d.Routepost!.LocatieOmschrijving,
                        isGevaarlijkKruispunt = d.Routepost!.IsGevaarlijkKruispunt
                    }).ToList()
                })
                .ToList();

            return Ok(new
            {
                heeftIndeling = gegroepeerdPerDag.Any(),
                dagen = gegroepeerdPerDag
            });
        }
    }

    public class VrijwilligerRegistratieDto
    {
        public string Naam { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Wachtwoord { get; set; } = string.Empty;
    }

    public class BeschikbaarheidOpslaanDto
    {
        public List<int> GeselecteerdeTijdvakIds { get; set; } = new();
    }
}