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

            // Koppel nieuwe deelnemer direct aan het actieve evenement
            var actiefEvenement = await _context.Evenementen
                .OrderByDescending(e => e.Id)
                .FirstOrDefaultAsync();

            if (actiefEvenement != null)
            {
                _context.EvenementGebruikers.Add(new EvenementGebruiker
                {
                    EvenementId = actiefEvenement.Id,
                    GebruikerId = nieuweGebruiker.Id,
                    Rol = nieuweGebruiker.Rol
                });
                await _context.SaveChangesAsync();
            }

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

            // 1. Vaste testaccounts (koppelt aan het echte database-ID op basis van e-mail)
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
                var dbTestGebruiker = await _context.Gebruikers
                    .FirstOrDefaultAsync(g => g.Email.ToLower() == schoonEmail);

                var gebruikerOmInTeLoggen = dbTestGebruiker ?? hardcodedMatch;
                await SignInGebruikerAsync(gebruikerOmInTeLoggen);
                return RedirectNaarRolPagina(gebruikerOmInTeLoggen.Rol);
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
                "Voorzitter" or "Bestuurslid" or "Hoofdbeheerder" or "Beheerder" => Redirect("/clientapp/src/pages/Dashboard.html"),
                _ => Redirect("/index.html")
            };
        }

        private async Task SignInGebruikerAsync(Gebruiker gebruiker, int? actiefEvenementId = null, string? actieveRol = null)
        {
            string rolVoorClaim = (actieveRol ?? gebruiker.Rol).Trim();
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, gebruiker.Id.ToString()),
                new Claim(ClaimTypes.Name, gebruiker.Naam),
                new Claim(ClaimTypes.Email, gebruiker.Email),
                new Claim(ClaimTypes.Role, rolVoorClaim)
            };

            if (actiefEvenementId.HasValue)
            {
                claims.Add(new Claim("ActiefEvenementId", actiefEvenementId.Value.ToString()));
            }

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

        private async Task<int?> GetActiefEvenementIdVoorGebruikerAsync(int gebruikerId)
        {
            string? claimEvId = User.FindFirstValue("ActiefEvenementId");
            if (int.TryParse(claimEvId, out int gekozenId))
            {
                bool heeftToegang = await _context.EvenementGebruikers
                    .AnyAsync(eg => eg.GebruikerId == gebruikerId && eg.EvenementId == gekozenId);
                if (heeftToegang) return gekozenId;
            }

            return await _context.EvenementGebruikers
                .Where(eg => eg.GebruikerId == gebruikerId)
                .OrderByDescending(eg => eg.GekoppeldOp)
                .Select(eg => (int?)eg.EvenementId)
                .FirstOrDefaultAsync();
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
                    rol = User.FindFirstValue(ClaimTypes.Role),
                    actiefEvenementId = User.FindFirstValue("ActiefEvenementId"),
                    actiefEvenementNaam = User.FindFirstValue("ActiefEvenementNaam")
                });
            }

            return Ok(new { ingelogd = false });
        }

        // ============================================================
        // MIJN PROFIEL & ZELF INSCHRIJVEN VOOR EVENEMENTEN
        // ============================================================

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
            string actieveRol = User.FindFirstValue(ClaimTypes.Role) ?? gebruiker?.Rol ?? "Deelnemer";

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
                .Where(eg => eg.GebruikerId == gebruikerId)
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

            return Ok(new
            {
                gebruikerId,
                naam,
                email,
                hoofdRol = actieveRol,
                alleEvenementen,
                mijnDeelnames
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

            var toegestaneZelfRollen = new[] { "Deelnemer", "Vrijwilliger" };
            string gekozenRol = dto.Rol.Trim();
            if (!toegestaneZelfRollen.Contains(gekozenRol))
            {
                return BadRequest(new { melding = "Je kunt jezelf alleen inschrijven als Deelnemer of Vrijwilliger." });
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

            var actiefEvenement = await _context.Evenementen
                .OrderByDescending(e => e.Id)
                .FirstOrDefaultAsync();

            if (actiefEvenement != null)
            {
                _context.EvenementGebruikers.Add(new EvenementGebruiker
                {
                    EvenementId = actiefEvenement.Id,
                    GebruikerId = vrijwilliger.Id,
                    Rol = vrijwilliger.Rol
                });
                await _context.SaveChangesAsync();
            }

            await SignInGebruikerAsync(vrijwilliger, actiefEvenement?.Id, "Vrijwilliger");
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

            int? evId = await GetActiefEvenementIdVoorGebruikerAsync(gebruikerId);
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

            int? evId = await GetActiefEvenementIdVoorGebruikerAsync(gebruikerId);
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

            int? evId = await GetActiefEvenementIdVoorGebruikerAsync(gebruikerId);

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

            int? evId = await GetActiefEvenementIdVoorGebruikerAsync(gebruikerId);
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

            if (!User.IsInRole("Routebeheerder"))
            {
                return StatusCode(403, new { melding = "Geen toegang: alleen de routebeheerder mag certificaten inzien." });
            }

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            int.TryParse(userIdStr, out int gebruikerId);
            int? evId = await GetActiefEvenementIdVoorGebruikerAsync(gebruikerId);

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

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            int.TryParse(userIdStr, out int gebruikerId);
            int? evId = await GetActiefEvenementIdVoorGebruikerAsync(gebruikerId);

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

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            int.TryParse(userIdStr, out int gebruikerId);
            int? evId = await GetActiefEvenementIdVoorGebruikerAsync(gebruikerId);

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

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            int.TryParse(userIdStr, out int routeBeheerderId);
            int? evId = await GetActiefEvenementIdVoorGebruikerAsync(routeBeheerderId);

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

            string? userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            int.TryParse(userIdStr, out int routeBeheerderId);
            int? evId = await GetActiefEvenementIdVoorGebruikerAsync(routeBeheerderId);

            var item = await _context.VerkeersregelaarInplanningen
                .Include(p => p.Tijdvak)
                .FirstOrDefaultAsync(p => p.Id == id && p.Tijdvak != null && p.Tijdvak.EvenementId == evId);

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

    public class ProfielInschrijfDto
    {
        public int EvenementId { get; set; }
        public string Rol { get; set; } = "Deelnemer";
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