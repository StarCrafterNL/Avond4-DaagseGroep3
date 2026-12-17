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

            // Koppel nieuwe deelnemer alleen aan het eerste standaardevenement (nooit aan nieuw aangemaakte edities)
            var standaardEvenement = await _context.Evenementen
                .OrderBy(e => e.Id)
                .FirstOrDefaultAsync();

            if (standaardEvenement != null)
            {
                _context.EvenementGebruikers.Add(new EvenementGebruiker
                {
                    EvenementId = standaardEvenement.Id,
                    GebruikerId = nieuweGebruiker.Id,
                    Rol = nieuweGebruiker.Rol
                });
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("Login");
        }

        [HttpPost("/verwerk-registratie")]
        public async Task<IActionResult> VerwerkRegistratie(string naam, string email, string wachtwoord)
        {
            if (string.IsNullOrWhiteSpace(naam) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(wachtwoord))
            {
                return Redirect("/clientapp/src/pages/aanmeldpagina.html?error=leeg");
            }

            string schoonEmail = email.Trim().ToLower();

            bool emailBestaat = await _context.Gebruikers
                .AnyAsync(g => g.Email.ToLower() == schoonEmail);

            if (emailBestaat)
            {
                return Redirect("/clientapp/src/pages/aanmeldpagina.html?error=bestaat");
            }

            var nieuweGebruiker = new Gebruiker
            {
                Naam = naam.Trim(),
                Email = schoonEmail,
                WachtwoordHash = PasswordService.Hash(wachtwoord),
                Rol = "Deelnemer"
            };

            _context.Gebruikers.Add(nieuweGebruiker);
            await _context.SaveChangesAsync();

            // Direct inloggen en doorsturen naar de profielpagina
            await SignInGebruikerAsync(nieuweGebruiker);
            return Redirect("/clientapp/src/pages/profiel.html");
        }

        [HttpPost("/api/registreer-en-login")]
        public async Task<IActionResult> RegistreerEnLogin([FromBody] SnelleRegistratieDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Naam) || string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.Wachtwoord))
            {
                return BadRequest(new { message = "Vul naam, e-mailadres en wachtwoord in om een account aan te maken." });
            }

            string schoonEmail = dto.Email.Trim().ToLower();

            bool emailBestaat = await _context.Gebruikers
                .AnyAsync(g => g.Email.ToLower() == schoonEmail);

            if (emailBestaat)
            {
                return BadRequest(new { message = "Dit e-mailadres heeft al een account. Log eerst in of gebruik een ander e-mailadres." });
            }

            var nieuweGebruiker = new Gebruiker
            {
                Naam = dto.Naam.Trim(),
                Email = schoonEmail,
                WachtwoordHash = PasswordService.Hash(dto.Wachtwoord),
                Rol = "Deelnemer"
            };

            _context.Gebruikers.Add(nieuweGebruiker);
            await _context.SaveChangesAsync();

            await SignInGebruikerAsync(nieuweGebruiker);
            return Ok(new { succes = true });
        }

        [HttpGet]
        public IActionResult Login()
        {
            return Redirect("/clientapp/src/pages/inlogpagina.html");
        }

        [HttpPost("/verwerk-login")]
public async Task<IActionResult> VerwerkLogin(
    string email, string wachtwoord, int? contactEvenementId = null)
{
    // Behoud het geselecteerde evenement bij een mislukte login
    string foutUrl = "/clientapp/src/pages/inlogpagina.html?error=ongeldig";

    if (contactEvenementId.HasValue && contactEvenementId.Value > 0)
    {
        foutUrl += $"&contactEvenementId={contactEvenementId.Value}";
    }

    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(wachtwoord))
    {
        return Redirect(foutUrl);
    }

    string schoonEmail = email.Trim().ToLower();
            // 1. Vaste testaccounts (koppelt aan het echte database-ID op basis van e-mail)
            var hardcodedAccounts = new List<Gebruiker>
            {
                new Gebruiker { Id = 1, Naam = "Tess Deelnemer", Email = "test@test.nl", Rol = "Deelnemer" },
                new Gebruiker { Id = 2, Naam = "Piet Penningmeester", Email = "penningmeester@test.nl", Rol = "Penningmeester" },
                new Gebruiker { Id = 3, Naam = "Rik Routebeheerder", Email = "route@test.nl", Rol = "Routebeheerder" },
                new Gebruiker { Id = 4, Naam = "Bram Voorzitter", Email = "bestuur@test.nl", Rol = "Voorzitter" },
                new Gebruiker { Id = 5, Naam = "Sanne Admin", Email = "admin@test.nl", Rol = "Admin" }
            };

            var hardcodedMatch = hardcodedAccounts.FirstOrDefault(a => a.Email == schoonEmail);
            if (hardcodedMatch != null && wachtwoord == "Test1234!")
            {
                var dbTestGebruiker = await _context.Gebruikers
                    .FirstOrDefaultAsync(g => g.Email.ToLower() == schoonEmail);

                var gebruikerOmInTeLoggen = dbTestGebruiker ?? hardcodedMatch;
                await SignInGebruikerAsync(gebruikerOmInTeLoggen);

// Terug naar het contactformulier van het gekozen evenement
if (contactEvenementId.HasValue && contactEvenementId.Value > 0)
{
    return Redirect(
        $"/clientapp/src/pages/contact.html?id={contactEvenementId.Value}");
}

return RedirectNaarRolPagina(gebruikerOmInTeLoggen.Rol);
            }

            // 2. Reguliere controle in de SQL Server database
            var gebruiker = await _context.Gebruikers
                .FirstOrDefaultAsync(g => g.Email.ToLower() == schoonEmail);

            if (gebruiker == null)
{
    return Redirect(foutUrl);
}

            string schoneHash = gebruiker.WachtwoordHash.Trim();
            bool wachtwoordKlopt = schoneHash.StartsWith("$2")
                ? PasswordService.Verify(wachtwoord, schoneHash)
                : (schoneHash == wachtwoord);

            if (!wachtwoordKlopt)
{
    return Redirect(foutUrl);
}

            await SignInGebruikerAsync(gebruiker);

// Terug naar het contactformulier van het gekozen evenement
if (contactEvenementId.HasValue && contactEvenementId.Value > 0)
{
    return Redirect(
        $"/clientapp/src/pages/contact.html?id={contactEvenementId.Value}");
}

return RedirectNaarRolPagina(gebruiker.Rol);
        }

        private IActionResult RedirectNaarRolPagina(string rol)
        {
            return rol.Trim() switch
            {
                "Admin" => Redirect("/clientapp/src/pages/admin.html"),
                "Vrijwilliger" => Redirect("/clientapp/src/pages/vrijwilligersportaal.html"),
                "Penningmeester" => Redirect("/clientapp/src/pages/penningmeester.html"),
                "Routebeheerder" => Redirect("/clientapp/src/pages/routebeheerder.html"),
                "Scholen" => Redirect("/School"),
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
                    rol = User.FindFirstValue(ClaimTypes.Role),
                    actiefEvenementId = User.FindFirstValue("ActiefEvenementId"),
                    actiefEvenementNaam = User.FindFirstValue("ActiefEvenementNaam")
                });
            }

            return Ok(new { ingelogd = false });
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

    public class SnelleRegistratieDto
    {
        public string Naam { get; set; } = "";
        public string Email { get; set; } = "";
        public string Wachtwoord { get; set; } = "";
    }
}