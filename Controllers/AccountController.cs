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
    public class AccountController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;

        public AccountController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            bool emailBestaat = await _context.Gebruikers
                .AnyAsync(g => g.Email.ToLower() == model.Email.ToLower());

            if (emailBestaat)
            {
                ModelState.AddModelError("Email", "Dit e-mailadres is al in gebruik.");
                return View(model);
            }

            string hash = PasswordService.Hash(model.Password);

            var nieuweGebruiker = new Gebruiker
            {
                Naam = model.Name.Trim(),
                Email = model.Email.Trim().ToLower(),
                WachtwoordHash = hash,
                Rol = "Deelnemer"
            };

            _context.Gebruikers.Add(nieuweGebruiker);
            await _context.SaveChangesAsync();

            return RedirectToAction("Login");
        }

        [HttpGet]
        public IActionResult Login()
        {
            return Redirect("/clientapp/src/pages/inlogpagina.html");
        }

        [HttpPost("/verwerk-login")]
        public async Task<IActionResult> VerwerkLogin(string email, string wachtwoord)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(wachtwoord))
            {
                return Redirect("/clientapp/src/pages/inlogpagina.html?error=ongeldig");
            }

            string schoonEmail = email.Trim().ToLower();

            // 1. Hardcoded testaccounts (werken altijd, ook zonder database-record)
            var hardcodedAccounts = new List<Gebruiker>
            {
                new Gebruiker { Id = 1, Naam = "Tess Deelnemer", Email = "test@test.nl", Rol = "Deelnemer" },
                new Gebruiker { Id = 2, Naam = "Piet Penningmeester", Email = "penningmeester@test.nl", Rol = "Penningmeester" },
                new Gebruiker { Id = 3, Naam = "Rik Routebeheerder", Email = "route@test.nl", Rol = "Routebeheerder" },
                new Gebruiker { Id = 4, Naam = "Bram Voorzitter", Email = "bestuur@test.nl", Rol = "Voorzitter" }
            };

            var hardcodedMatch = hardcodedAccounts.FirstOrDefault(a => a.Email == schoonEmail);
            if (hardcodedMatch != null && wachtwoord == "Test1234!")
            {
                await SignInGebruikerAsync(hardcodedMatch);
                return RedirectNaarRolPagina(hardcodedMatch.Rol);
            }

            // 2. Reguliere controle in de SQL Server database
            var gebruiker = await _context.Gebruikers
                .FirstOrDefaultAsync(g => g.Email.ToLower() == schoonEmail);

            if (gebruiker == null)
            {
                return Redirect("/clientapp/src/pages/inlogpagina.html?error=ongeldig");
            }

            string schoneHash = gebruiker.WachtwoordHash.Trim();
            bool wachtwoordKlopt = schoneHash.StartsWith("$2")
                ? PasswordService.Verify(wachtwoord, schoneHash)
                : (schoneHash == wachtwoord);

            if (!wachtwoordKlopt)
            {
                return Redirect("/clientapp/src/pages/inlogpagina.html?error=ongeldig");
            }

            await SignInGebruikerAsync(gebruiker);
            return RedirectNaarRolPagina(gebruiker.Rol);
        }

        private IActionResult RedirectNaarRolPagina(string rol)
        {
            return rol.Trim() switch
            {
                "Vrijwilliger" => Redirect("/clientapp/src/pages/vrijwilligersportaal.html"),
                "Penningmeester" => Redirect("/clientapp/src/pages/penningmeester.html"),
                "Routebeheerder" => Redirect("/clientapp/src/pages/routebeheerder.html"),
                "Voorzitter" or "Bestuurslid" or "Hoofdbeheerder" or "Beheerder" => Redirect("/clientapp/src/pages/dashboard.html"),
                _ => Redirect("/index.html")
            };
        }

        private async Task SignInGebruikerAsync(Gebruiker gebruiker)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, gebruiker.Id.ToString()),
                new Claim(ClaimTypes.Name, gebruiker.Naam),
                new Claim(ClaimTypes.Email, gebruiker.Email),
                new Claim(ClaimTypes.Role, gebruiker.Rol.Trim())
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            var authProperties = new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30)
            };

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                authProperties);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "Home");
        }

        [HttpGet("/api/huidige-gebruiker")]
        public IActionResult HuidigeGebruiker()
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                return Ok(new
                {
                    ingelogd = true,
                    naam = User.FindFirstValue(ClaimTypes.Name),
                    email = User.FindFirstValue(ClaimTypes.Email),
                    rol = User.FindFirstValue(ClaimTypes.Role)
                });
            }

            return Ok(new { ingelogd = false });
        }

        // ============================================================
        // VRIJWILLIGERSPORTAAL ENDPOINTS (Registratie & Beschikbaarheid)
        // ============================================================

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

            await SignInGebruikerAsync(vrijwilliger);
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

            var tijdvakken = await _context.Tijdvakken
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

            if (dto == null || dto.GeselecteerdeTijdvakIds == null)
            {
                return BadRequest(new { melding = "Ongeldige invoer ontvangen." });
            }

            var geldigeTijdvakIds = await _context.Tijdvakken.Select(t => t.Id).ToListAsync();
            if (dto.GeselecteerdeTijdvakIds.Any(id => !geldigeTijdvakIds.Contains(id)))
            {
                return BadRequest(new { melding = "Eén of meer geselecteerde tijdvakken zijn ongeldig." });
            }

            var oudeKeuzes = await _context.VrijwilligerBeschikbaarheden
                .Where(b => b.GebruikerId == gebruikerId)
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
            return Ok(new { succes = true, melding = "Je beschikbaarheid is succesvol opgeslagen!" });
        }

        // ============================================================
        // VERKEERSREGELAAR CERTIFICAAT UPLOADEN & STATUS OPHALEN
        // ============================================================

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

            var certificaat = await _context.VerkeersregelaarCertificaten
                .Where(c => c.GebruikerId == gebruikerId)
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

            // Controleer de echte bestandsinhoud (Magic Bytes) tegen spoofing
            using (var stream = bestand.OpenReadStream())
            {
                byte[] header = new byte[4];
                int gelezen = await stream.ReadAsync(header, 0, 4);
                if (gelezen < 4)
                {
                    return BadRequest(new { melding = "Het bestand is beschadigd of te klein." });
                }

                bool isPdf = header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46; // %PDF
                bool isJpg = header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
                bool isPng = header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;

                if (!isPdf && !isJpg && !isPng)
                {
                    return BadRequest(new { melding = "Beveiligingsmelding: de inhoud van het bestand komt niet overeen met een geldige PDF, JPG of PNG." });
                }
            }

            // Opslaan in afgeschermde App_Data map (NIET publiek bereikbaar via URL)
            string priveMap = Path.Combine(_env.ContentRootPath, "App_Data", "Certificaten");
            Directory.CreateDirectory(priveMap);

            string veiligeNaam = $"{Guid.NewGuid()}{extensie}";
            string volledigPad = Path.Combine(priveMap, veiligeNaam);

            using (var fileStream = new FileStream(volledigPad, FileMode.Create))
            {
                await bestand.CopyToAsync(fileStream);
            }

            var bestaand = await _context.VerkeersregelaarCertificaten
                .FirstOrDefaultAsync(c => c.GebruikerId == gebruikerId);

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

        // ============================================================
        // ROUTEBEHEERDER & BESTUUR (VOORZITTER): CERTIFICATEN & INPLANNING
        // ============================================================

        [HttpGet("/api/planning/certificaat-bestand/{id}")]
        public async Task<IActionResult> OpenCertificaatBestand(int id)
        {
            if (User.Identity == null || !User.Identity.IsAuthenticated)
            {
                return Unauthorized();
            }

            // DOR & DOD: Alleen de Routebeheerder mag certificaten inzien
            if (!User.IsInRole("Routebeheerder"))
            {
                return StatusCode(403, new { melding = "Geen toegang: alleen de routebeheerder mag certificaten inzien." });
            }

            var certificaat = await _context.VerkeersregelaarCertificaten.FindAsync(id);
            if (certificaat == null)
            {
                return NotFound(new { melding = "Certificaat niet gevonden." });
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

            var alleCertificaten = await _context.VerkeersregelaarCertificaten
                .Include(c => c.Gebruiker)
                .OrderByDescending(c => c.GeuploadOp)
                .ToListAsync();

            // Privacy/DOR: Alleen routebeheerder ontvangt de ingediende certificaten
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
                .Where(b => goedgekeurdeIds.Contains(b.GebruikerId) && b.IsBeschikbaar)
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

            var routeposten = await _context.Routeposten.OrderBy(r => r.Id).ToListAsync();
            var tijdvakken = await _context.Tijdvakken.OrderBy(t => t.Datum).ThenBy(t => t.Id).ToListAsync();

            var planning = await _context.VerkeersregelaarInplanningen
                .Include(p => p.Gebruiker)
                .Include(p => p.Routepost)
                .Include(p => p.Tijdvak)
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

            // Strikte DOR-check: Alleen Routebeheerder mag goedkeuren of afkeuren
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

            var certificaat = await _context.VerkeersregelaarCertificaten.FindAsync(dto.CertificaatId);
            if (certificaat == null)
            {
                return NotFound(new { melding = "Certificaat niet gevonden." });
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

            if (dto == null || dto.GebruikerId <= 0 || dto.RoutepostId <= 0 || dto.TijdvakId <= 0)
            {
                return BadRequest(new { melding = "Selecteer een verkeersregelaar, routepost en tijdvak." });
            }

            bool isGecertificeerd = await _context.VerkeersregelaarCertificaten
                .AnyAsync(c => c.GebruikerId == dto.GebruikerId && c.Status == "Goedgekeurd");

            if (!isGecertificeerd)
            {
                return BadRequest(new { melding = "Deze vrijwilliger heeft nog geen goedgekeurd verkeersregelaar-certificaat." });
            }

            bool alIngeplandOpTijdvak = await _context.VerkeersregelaarInplanningen
                .AnyAsync(p => p.GebruikerId == dto.GebruikerId && p.TijdvakId == dto.TijdvakId);

            if (alIngeplandOpTijdvak)
            {
                return BadRequest(new { melding = "Dubbele boeking geblokkeerd: deze verkeersregelaar staat al ingepland op dit tijdvak." });
            }

            bool postBestaat = await _context.Routeposten.AnyAsync(r => r.Id == dto.RoutepostId);
            bool tijdvakBestaat = await _context.Tijdvakken.AnyAsync(t => t.Id == dto.TijdvakId);
            if (!postBestaat || !tijdvakBestaat)
            {
                return BadRequest(new { melding = "Ongeldige routepost of tijdvak geselecteerd." });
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

            var item = await _context.VerkeersregelaarInplanningen.FindAsync(id);
            if (item == null) return NotFound();

            _context.VerkeersregelaarInplanningen.Remove(item);
            await _context.SaveChangesAsync();
            return Ok(new { succes = true });
        }

        [HttpGet("/uitloggen")]
        [HttpGet("/Account/Logout")]
        public async Task<IActionResult> LogoutHtml()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Redirect("/index.html");
        }

        [HttpGet]
        public IActionResult GeenToegang()
        {
            Response.StatusCode = 403;
            return Content("403 Geen Toegang: Je hebt niet de juiste rol om deze pagina te openen.");
        }

        [HttpGet]
        public async Task<IActionResult> TestRol(string rol = "Deelnemer")
        {
            if (!_env.IsDevelopment())
            {
                return NotFound();
            }

            var testGebruiker = new Gebruiker
            {
                Id = 999,
                Naam = $"Test_{rol}",
                Email = $"{rol.ToLower()}@avond4daagse.nl",
                Rol = rol
            };

            await SignInGebruikerAsync(testGebruiker);
            return Content($"Ingelogd met test-rol: {rol}");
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