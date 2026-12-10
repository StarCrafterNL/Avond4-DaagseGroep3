using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4Daagse.Services;
using Route = Avond4DaagseEfCore.Models.Route;

namespace Avond4Daagse.Controllers
{
    [Authorize]
    public class BeheerController : Controller
    {
        private readonly AppDbContext _context;

        public BeheerController(AppDbContext context)
        {
            _context = context;
        }

        [Authorize(Roles = "Beheerder,Voorzitter")]
        public IActionResult Index()
        {
            return Content($"Toegang verleend tot Beheerdersdashboard voor {User.Identity?.Name}.");
        }

        [Authorize(Roles = "Penningmeester,Beheerder")]
        public IActionResult Financieel()
        {
            return Content($"Toegang verleend tot Financieel Overzicht voor {User.Identity?.Name}.");
        }

        // Overzicht voor Routebeheerder (US 5.3)
        [HttpGet]
        [Authorize(Roles = "Routebeheerder,Beheerder")]
        public async Task<IActionResult> Routes()
        {
            var routes = await _context.Routes
                .Include(r => r.EvenementDagen)
                .ThenInclude(d => d.Evenement)
                .ToListAsync();

            ViewBag.Evenementen = await _context.Evenementen
                .Include(e => e.Dagen.OrderBy(d => d.DagNummer))
                .ToListAsync();

            return View(routes);
        }

        // Route koppelen of bestaande koppeling wijzigen (US 5.3)
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Routebeheerder,Beheerder")]
        public async Task<IActionResult> KoppelRoute(int routeId, int evenementId, List<int> dagIds)
        {
            var route = await _context.Routes
                .Include(r => r.EvenementDagen)
                .FirstOrDefaultAsync(r => r.Id == routeId);

            if (route == null) return NotFound();

            if (dagIds == null || !dagIds.Any())
            {
                TempData["Fout"] = "Selecteer minimaal één evenementdag om te koppelen.";
                return RedirectToAction(nameof(Routes));
            }

            var geselecteerdeDagen = await _context.EvenementDagen
                .Where(d => d.EvenementId == evenementId && dagIds.Contains(d.Id))
                .ToListAsync();

            route.EvenementDagen.Clear();
            foreach (var dag in geselecteerdeDagen)
            {
                route.EvenementDagen.Add(dag);
            }

            await _context.SaveChangesAsync();
            TempData["Succes"] = $"Route '{route.Titel}' is bijgewerkt.";
            return RedirectToAction(nameof(Routes));
        }

        // Koppeling volledig verwijderen (US 5.3)
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Routebeheerder,Beheerder")]
        public async Task<IActionResult> OntkoppelRoute(int routeId)
        {
            var route = await _context.Routes
                .Include(r => r.EvenementDagen)
                .FirstOrDefaultAsync(r => r.Id == routeId);

            if (route == null) return NotFound();

            route.EvenementDagen.Clear();
            await _context.SaveChangesAsync();

            TempData["Succes"] = $"Koppeling van '{route.Titel}' verwijderd (niet meer zichtbaar voor deelnemers).";
            return RedirectToAction(nameof(Routes));
        }

        // API voor Routebeheerder: alle routes inclusief ongekoppelde
        [HttpGet("/api/routes/beheer")]
        [Authorize(Roles = "Routebeheerder,Beheerder")]
        public async Task<IActionResult> GetBeheerRoutesApi()
        {
            var data = await _context.Routes
                .Select(r => new
                {
                    r.Id,
                    r.Titel,
                    r.AfstandKm,
                    Gekoppeld = r.EvenementDagen.Any(),
                    Evenement = r.EvenementDagen.Select(d => d.Evenement!.Naam).FirstOrDefault(),
                    Dagen = r.EvenementDagen.OrderBy(d => d.DagNummer).Select(d => new { d.Id, d.DagNummer, d.Datum })
                })
                .ToListAsync();

            return Ok(data);
        }

        // Publieke/Deelnemers API: filtert ongekoppelde en gearchiveerde routes weg (Acceptatiecriterium 4)
        [HttpGet("/api/routes/deelnemer")]
        [AllowAnonymous]
        public async Task<IActionResult> GetDeelnemerRoutesApi()
        {
            var zichtbareRoutes = await _context.Routes
                .Where(r => r.EvenementDagen.Any() && r.GearchiveerdOp == null)
                .OrderBy(r => r.StartTijd).ThenBy(r => r.AfstandKm)
                .Select(r => new
                {
                    r.Id,
                    r.Titel,
                    r.AfstandKm,
                    StartTijd = r.StartTijd.ToString("HH:mm"),
                    r.StartLocatie,
                    r.Beschrijving,
                    r.RouteBestandPad,
                    EvenementId = r.EvenementDagen.Select(d => d.EvenementId).FirstOrDefault(),
                    Evenement = r.EvenementDagen.Select(d => d.Evenement!.Naam).FirstOrDefault(),
                    Dagen = r.EvenementDagen.OrderBy(d => d.DagNummer).Select(d => new { d.DagNummer, d.Datum })
                })
                .ToListAsync();

            return Ok(zichtbareRoutes);
        }

        // Overzicht & formulier om handmatig schoolaccounts aan te maken (US 9.1)
        [HttpGet]
        [Authorize(Roles = "Beheerder,Voorzitter")]
        public async Task<IActionResult> Scholen()
        {
            var scholen = await _context.Gebruikers
                .Where(g => g.Rol == "Scholen")
                .OrderByDescending(g => g.AangemaaktOp)
                .ToListAsync();

            return View(scholen);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Beheerder,Voorzitter,Hoofdbeheerder")]
        public async Task<IActionResult> Scholen(string schoolNaam, string contactpersoon, string email, string wachtwoord)
        {
            if (string.IsNullOrWhiteSpace(schoolNaam) ||
                string.IsNullOrWhiteSpace(contactpersoon) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(wachtwoord))
            {
                TempData["Fout"] = "Alle velden (naam school, contactpersoon, e-mail en wachtwoord) zijn verplicht.";
                return RedirectToAction(nameof(Scholen));
            }

            if (wachtwoord.Trim().Length < 8)
            {
                TempData["Fout"] = "Het wachtwoord moet minimaal 8 tekens bevatten.";
                return RedirectToAction(nameof(Scholen));
            }

            var genormaliseerdEmail = email.Trim().ToLower();
            bool emailBestaat = await _context.Gebruikers
                .AnyAsync(g => g.Email.ToLower() == genormaliseerdEmail);

            if (emailBestaat)
            {
                TempData["Fout"] = "Dit e-mailadres is al geregistreerd.";
                return RedirectToAction(nameof(Scholen));
            }

            var schoolAccount = new Gebruiker
            {
                Naam = schoolNaam.Trim(),
                Contactpersoon = contactpersoon.Trim(),
                Email = genormaliseerdEmail,
                WachtwoordHash = PasswordService.Hash(wachtwoord.Trim()),
                Rol = "Scholen"
            };

            _context.Gebruikers.Add(schoolAccount);
            await _context.SaveChangesAsync();

            TempData["Succes"] = $"Schoolaccount voor '{schoolAccount.Naam}' ({schoolAccount.Email}) is aangemaakt.";
            return RedirectToAction(nameof(Scholen));
        }
    }
}