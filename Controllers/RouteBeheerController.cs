using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;
using Route = Avond4DaagseEfCore.Models.Route;

namespace Avond4Daagse.Controllers
{
    // Formuliervelden voor "Route toevoegen" en "Route bewerken".
    // Afstand en starttijd komen binnen als tekst, zodat we ze zelf kunnen omzetten
    // (los van de taalinstelling van de server) en een Nederlandse foutmelding kunnen geven.
    public class RouteInvoer
    {
        [Required(ErrorMessage = "Vul een naam in.")]
        [StringLength(100, ErrorMessage = "De naam mag maximaal 100 tekens zijn.")]
        public string? Naam { get; set; }

        [Required(ErrorMessage = "Vul een afstand in.")]
        public string? AfstandKm { get; set; }

        [Required(ErrorMessage = "Vul een starttijd in.")]
        public string? StartTijd { get; set; }

        [StringLength(2000, ErrorMessage = "De routebeschrijving mag maximaal 2000 tekens zijn.")]
        public string? Beschrijving { get; set; }

        public IFormFile? Pdf { get; set; }

        // alleen bij bewerken: de huidige PDF weghalen zonder een nieuwe te kiezen
        public bool PdfVerwijderen { get; set; }

        // US 5.3: de route hoort bij een evenement en een of meer dagen daarvan
        [Required(ErrorMessage = "Kies een evenement.")]
        public int? EvenementId { get; set; }

        public List<int> DagIds { get; set; } = new();
    }

    // Routebeheer (US: route toevoegen en bewerken). Routebeheerder, en het bestuur (Voorzitter, Beheerder)
    // dat ook de verkeersregelaarsplanning op dezelfde pagina beheert; zonder die rollen volgt een 403 (niet ingelogd: 401).
    [ApiController]
    [Route("api/routes")]
    [Authorize(Roles = "Routebeheerder,Voorzitter,Beheerder")]
    public class RouteBeheerController : ControllerBase
    {
        private const long MaxPdfBytes = 10 * 1024 * 1024; // 10 MB (NFR-03)
        // iets boven 10 MB, zodat een te groot bestand nog een nette foutmelding krijgt
        private const long MaxVerzoekBytes = MaxPdfBytes + 1024 * 1024;
        private static readonly byte[] PdfHandtekening = "%PDF-"u8.ToArray();

        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;

        public RouteBeheerController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        // de omgezette invoer, als alle controles slagen
        private record GeldigeInvoer(decimal AfstandKm, TimeOnly StartTijd, List<EvenementDag> Dagen);

        // Routeoverzicht voor de routebeheerder (inclusief het archief)
        [HttpGet]
        public async Task<IActionResult> GetRoutes()
        {
            var vandaag = DateTime.Today;
            var routes = await _context.Routes
                .OrderBy(r => r.StartTijd).ThenBy(r => r.Titel)
                .Select(r => new
                {
                    r.Id,
                    Gearchiveerd = r.GearchiveerdOp != null,
                    // zelfde regel als in DeleteRoute, zodat de knop alleen staat waar verwijderen mag
                    KanVerwijderen = !r.EvenementDagen.Any(d => d.Datum < vandaag)
                        && !_context.Inschrijvingen.Any(i => i.Status != "Geannuleerd"
                            && _context.EvenementAfstanden.Any(a => a.Id == i.EvenementAfstandId
                                && a.AfstandKm == r.AfstandKm
                                && r.EvenementDagen.Any(d => d.EvenementId == a.EvenementId))),
                    Naam = r.Titel,
                    r.AfstandKm,
                    StartTijd = r.StartTijd.ToString("HH:mm"),
                    r.Beschrijving,
                    Pdf = r.RouteBestandPad,
                    PdfNaam = r.RouteBestandNaam,
                    // als UTC markeren, zodat de browser hem goed omrekent naar Nederlandse tijd
                    LaatstGewijzigd = DateTime.SpecifyKind(r.LaatstGewijzigd, DateTimeKind.Utc),
                    Evenement = r.EvenementDagen.Select(d => d.Evenement!.Naam).FirstOrDefault(),
                    Dagen = r.EvenementDagen.OrderBy(d => d.DagNummer).Select(d => new { d.Id, d.DagNummer, d.Datum })
                })
                .ToListAsync();

            return Ok(routes);
        }

        // Evenementen met hun dagen, voor de keuzelijsten in het formulier
        [HttpGet("evenementen")]
        public async Task<IActionResult> GetEvenementen()
        {
            var evenementen = await _context.Evenementen
                .OrderBy(e => e.StartDatum)
                .Select(e => new
                {
                    e.Id,
                    e.Naam,
                    Dagen = e.Dagen.OrderBy(d => d.DagNummer).Select(d => new { d.Id, d.DagNummer, d.Datum })
                })
                .ToListAsync();

            return Ok(evenementen);
        }

        // Route toevoegen (multipart/form-data, met optionele PDF)
        [HttpPost]
        [RequestSizeLimit(MaxVerzoekBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxVerzoekBytes)]
        public async Task<IActionResult> CreateRoute([FromForm] RouteInvoer invoer)
        {
            var geldig = await ValideerAsync(invoer);
            if (geldig == null)
            {
                return ValidationProblem(ModelState);
            }

            // pas opslaan als alles klopt, zodat er bij een fout niets wordt bewaard
            var route = new Route();
            if (invoer.Pdf != null)
            {
                await ZetNieuwePdfAsync(route, invoer.Pdf);
            }
            VulRoute(route, invoer, geldig);

            _context.Routes.Add(route);
            await _context.SaveChangesAsync();

            return Created($"/api/routes/{route.Id}", NaarAntwoord(route));
        }

        // Route bewerken. Zonder nieuwe PDF blijft de huidige staan, tenzij PdfVerwijderen aan staat.
        [HttpPut("{id:int}")]
        [RequestSizeLimit(MaxVerzoekBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxVerzoekBytes)]
        public async Task<IActionResult> UpdateRoute(int id, [FromForm] RouteInvoer invoer)
        {
            var route = await _context.Routes
                .Include(r => r.EvenementDagen)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (route == null)
            {
                return NotFound();
            }

            // dagen die al voorbij zijn blijven gekoppeld: anders kun je een gelopen route
            // eerst ontkoppelen en daarna alsnog verwijderen, en is de historie weg
            var verlopenDagIds = route.EvenementDagen
                .Where(d => d.Datum < DateTime.Today)
                .Select(d => d.Id);
            if (verlopenDagIds.Except(invoer.DagIds).Any())
            {
                ModelState.AddModelError(nameof(RouteInvoer.DagIds), "Dagen die al voorbij zijn kun je niet ontkoppelen.");
            }

            // ValideerAsync geeft ook null als de controle hierboven al een fout gaf
            var geldig = await ValideerAsync(invoer);
            if (geldig == null)
            {
                return ValidationProblem(ModelState);
            }

            var oudePdf = route.RouteBestandPad;
            if (invoer.Pdf != null)
            {
                await ZetNieuwePdfAsync(route, invoer.Pdf);
            }
            else if (invoer.PdfVerwijderen)
            {
                route.RouteBestandPad = null;
                route.RouteBestandNaam = null;
            }
            VulRoute(route, invoer, geldig);

            await _context.SaveChangesAsync();

            // het oude bestand pas weghalen als de wijziging echt is opgeslagen
            if (oudePdf != route.RouteBestandPad)
            {
                VerwijderGeuploadePdf(oudePdf);
            }

            return Ok(NaarAntwoord(route));
        }

        /* Archiveren en verwijderen (US: route verwijderen of archiveren).
           Alleen de routebeheerder; dit [Authorize] komt bovenop dat van de controller, dus Voorzitter
           en Beheerder krijgen hier een 403.
           Regel: verwijderen mag alleen als de route nog niet gelopen is (geen gekoppelde dag in het verleden)
           en niemand zich ervoor heeft ingeschreven. Anders alleen archiveren, zodat de historie van
           afgelopen evenementen intact blijft. */

        [HttpPost("{id:int}/archiveren")]
        [Authorize(Roles = "Routebeheerder")]
        public async Task<IActionResult> ArchiveerRoute(int id)
        {
            var route = await _context.Routes.FindAsync(id);
            if (route == null) return NotFound();

            route.GearchiveerdOp ??= DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return Ok(NaarAntwoord(route));
        }

        // terugzetten uit het archief, voor als er per ongeluk is gearchiveerd
        [HttpPost("{id:int}/herstellen")]
        [Authorize(Roles = "Routebeheerder")]
        public async Task<IActionResult> HerstelRoute(int id)
        {
            var route = await _context.Routes.FindAsync(id);
            if (route == null) return NotFound();

            route.GearchiveerdOp = null;
            await _context.SaveChangesAsync();
            return Ok(NaarAntwoord(route));
        }

        [HttpDelete("{id:int}")]
        [Authorize(Roles = "Routebeheerder")]
        public async Task<IActionResult> DeleteRoute(int id)
        {
            var route = await _context.Routes
                .Include(r => r.EvenementDagen)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (route == null) return NotFound();

            /* Deelnemers schrijven zich in voor een afstand van een evenement (EvenementAfstand), niet
               voor een route. Een route telt als "met inschrijvingen" als iemand actief is ingeschreven
               voor dezelfde afstand bij een evenement waar de route aan gekoppeld is. */
            var evenementIds = route.EvenementDagen.Select(d => d.EvenementId).Distinct().ToList();
            var heeftInschrijvingen = await _context.Inschrijvingen.AnyAsync(i => i.Status != "Geannuleerd"
                && _context.EvenementAfstanden.Any(a => a.Id == i.EvenementAfstandId
                    && a.AfstandKm == route.AfstandKm
                    && evenementIds.Contains(a.EvenementId)));

            if (route.EvenementDagen.Any(d => d.Datum < DateTime.Today) || heeftInschrijvingen)
            {
                return Conflict(new { melding = "Deze route hoort bij een afgelopen evenement of heeft inschrijvingen. Archiveer de route in plaats van hem te verwijderen." });
            }

            var pdf = route.RouteBestandPad;
            _context.Routes.Remove(route); // de koppelingen met evenementdagen gaan automatisch mee
            await _context.SaveChangesAsync();

            // pas na het verwijderen, zodat een mislukte verwijdering het bestand niet kwijtraakt
            await VerwijderPdfAlsOngebruiktAsync(pdf);

            return NoContent();
        }

        /* Alle controles voor toevoegen en bewerken op één plek.
           [ApiController] stuurt al een 400 terug als de [Required]/[StringLength]-regels falen;
           hier volgen de controles die niet met attributen kunnen. Geeft null terug bij een fout,
           de meldingen staan dan in ModelState. */
        private async Task<GeldigeInvoer?> ValideerAsync(RouteInvoer invoer)
        {
            // "2,5" en "2.5" allebei toestaan
            var afstandTekst = invoer.AfstandKm!.Trim().Replace(',', '.');
            if (!decimal.TryParse(afstandTekst, NumberStyles.Number, CultureInfo.InvariantCulture, out var afstand)
                || afstand < 0.1m || afstand > 100m)
            {
                ModelState.AddModelError(nameof(RouteInvoer.AfstandKm), "Vul een afstand in tussen 0,1 en 100 km.");
            }

            // 24-uursnotatie, "08:30" en "8:30" mogen allebei
            if (!TimeOnly.TryParseExact(invoer.StartTijd!.Trim(), ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var startTijd))
            {
                ModelState.AddModelError(nameof(RouteInvoer.StartTijd), "Vul een geldige starttijd in (uu:mm).");
            }

            if (invoer.Pdf != null)
            {
                var pdfFout = await ControleerPdfAsync(invoer.Pdf);
                if (pdfFout != null) ModelState.AddModelError(nameof(RouteInvoer.Pdf), pdfFout);
            }

            // minimaal één dag, en alle gekozen dagen moeten bij het gekozen evenement horen
            var dagen = new List<EvenementDag>();
            if (invoer.DagIds.Count == 0)
            {
                ModelState.AddModelError(nameof(RouteInvoer.DagIds), "Kies minimaal één evenementdag.");
            }
            else
            {
                var dagIds = invoer.DagIds.Distinct().ToList();
                dagen = await _context.EvenementDagen
                    .Where(d => d.EvenementId == invoer.EvenementId && dagIds.Contains(d.Id))
                    .ToListAsync();

                if (dagen.Count != dagIds.Count)
                {
                    ModelState.AddModelError(nameof(RouteInvoer.DagIds), "Kies alleen dagen van het gekozen evenement.");
                }
            }

            return ModelState.IsValid ? new GeldigeInvoer(afstand, startTijd, dagen) : null;
        }

        // zet de gecontroleerde invoer op de route (de PDF regelen CreateRoute/UpdateRoute zelf)
        private static void VulRoute(Route route, RouteInvoer invoer, GeldigeInvoer geldig)
        {
            route.Titel = invoer.Naam!.Trim();
            route.AfstandKm = geldig.AfstandKm;
            route.StartTijd = geldig.StartTijd;
            route.Beschrijving = string.IsNullOrWhiteSpace(invoer.Beschrijving) ? null : invoer.Beschrijving.Trim();
            route.LaatstGewijzigd = DateTime.UtcNow;

            route.EvenementDagen.Clear();
            foreach (var dag in geldig.Dagen)
            {
                route.EvenementDagen.Add(dag);
            }
        }

        private static object NaarAntwoord(Route route) => new
        {
            route.Id,
            Naam = route.Titel,
            route.AfstandKm,
            StartTijd = route.StartTijd.ToString("HH:mm"),
            route.Beschrijving,
            Pdf = route.RouteBestandPad,
            PdfNaam = route.RouteBestandNaam,
            LaatstGewijzigd = DateTime.SpecifyKind(route.LaatstGewijzigd, DateTimeKind.Utc)
        };

        // Alleen .pdf tot 10 MB. Naast de extensie controleren we de eerste bytes ("%PDF-"),
        // omdat een andere bestandsnaam of content-type makkelijk na te maken is.
        private static async Task<string?> ControleerPdfAsync(IFormFile bestand)
        {
            if (bestand.Length == 0)
                return "Het gekozen bestand is leeg.";

            if (bestand.Length > MaxPdfBytes)
                return "Het bestand is te groot (maximaal 10 MB).";

            if (!string.Equals(Path.GetExtension(bestand.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
                return "Alleen PDF-bestanden zijn toegestaan.";

            var begin = new byte[PdfHandtekening.Length];
            await using var stream = bestand.OpenReadStream();
            var gelezen = await stream.ReadAtLeastAsync(begin, begin.Length, throwOnEndOfStream: false);
            if (gelezen < begin.Length || !begin.AsSpan().SequenceEqual(PdfHandtekening))
                return "Alleen PDF-bestanden zijn toegestaan.";

            return null;
        }

        // Slaat de PDF op en onthoudt de originele naam om te tonen (alleen de naam, geen map uit de upload)
        private async Task ZetNieuwePdfAsync(Route route, IFormFile bestand)
        {
            route.RouteBestandPad = await SlaPdfOpAsync(bestand);

            var naam = Path.GetFileName(bestand.FileName).Trim();
            route.RouteBestandNaam = naam.Length > 255 ? naam[^255..] : naam; // achteraan houden, dan blijft ".pdf" staan
        }

        // Slaat de PDF op onder een willekeurige naam (nooit de naam van de gebruiker),
        // zodat bestanden elkaar niet overschrijven en er geen rare paden ontstaan.
        private async Task<string> SlaPdfOpAsync(IFormFile bestand)
        {
            var map = Path.Combine(_env.WebRootPath, "uploads", "routes");
            Directory.CreateDirectory(map);

            var bestandsnaam = $"{Guid.NewGuid()}.pdf";
            await using var doel = System.IO.File.Create(Path.Combine(map, bestandsnaam));
            await bestand.CopyToAsync(doel);

            return $"/uploads/routes/{bestandsnaam}";
        }

        /* Haalt een PDF weg die via dit scherm is geüpload. Alleen bestanden met een GUID als naam:
           de voorbeeld-PDFs (route-5km.pdf enz.) worden door meerdere routes gebruikt en blijven staan. */
        private void VerwijderGeuploadePdf(string? pad)
        {
            if (pad == null || !pad.StartsWith("/uploads/routes/")) return;

            var bestandsnaam = Path.GetFileName(pad);
            if (!Guid.TryParse(Path.GetFileNameWithoutExtension(bestandsnaam), out _)) return;

            var volledigPad = Path.Combine(_env.WebRootPath, "uploads", "routes", bestandsnaam);
            if (System.IO.File.Exists(volledigPad))
            {
                System.IO.File.Delete(volledigPad);
            }
        }

        /* Na het verwijderen van een route: de PDF weghalen zodat hij niet meer publiek bereikbaar is,
           behalve als een andere route nog hetzelfde bestand gebruikt (zoals de voorbeeld-PDFs). */
        private async Task VerwijderPdfAlsOngebruiktAsync(string? pad)
        {
            if (pad == null || !pad.StartsWith("/uploads/routes/")) return;
            if (await _context.Routes.AnyAsync(r => r.RouteBestandPad == pad)) return;

            // alleen de bestandsnaam gebruiken, zodat een pad nooit buiten uploads/routes kan wijzen
            var volledigPad = Path.Combine(_env.WebRootPath, "uploads", "routes", Path.GetFileName(pad));
            if (System.IO.File.Exists(volledigPad))
            {
                System.IO.File.Delete(volledigPad);
            }
        }
    }
}
