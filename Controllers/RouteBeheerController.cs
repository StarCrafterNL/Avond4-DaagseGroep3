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
    // Formuliervelden voor "Route toevoegen".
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

        // US 5.3: de route hoort bij een evenement en een of meer dagen daarvan
        [Required(ErrorMessage = "Kies een evenement.")]
        public int? EvenementId { get; set; }

        public List<int> DagIds { get; set; } = new();
    }

    // Routebeheer (US: route toevoegen). Alleen de rol Routebeheerder;
    // zonder die rol geeft elk verzoek een 403 (niet ingelogd: 401).
    [ApiController]
    [Route("api/routes")]
    [Authorize(Roles = "Routebeheerder")]
    public class RouteBeheerController : ControllerBase
    {
        private const long MaxPdfBytes = 10 * 1024 * 1024; // 10 MB (NFR-03)
        private static readonly byte[] PdfHandtekening = "%PDF-"u8.ToArray();

        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;

        public RouteBeheerController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        // Routeoverzicht voor de routebeheerder
        [HttpGet]
        public async Task<IActionResult> GetRoutes()
        {
            var routes = await _context.Routes
                .OrderBy(r => r.StartTijd).ThenBy(r => r.Titel)
                .Select(r => new
                {
                    r.Id,
                    Naam = r.Titel,
                    r.AfstandKm,
                    StartTijd = r.StartTijd.ToString("HH:mm"),
                    r.Beschrijving,
                    Pdf = r.RouteBestandPad,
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
        // iets boven 10 MB, zodat een te groot bestand nog een nette foutmelding krijgt
        [RequestSizeLimit(MaxPdfBytes + 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxPdfBytes + 1024 * 1024)]
        public async Task<IActionResult> CreateRoute([FromForm] RouteInvoer invoer)
        {
            // [ApiController] stuurt al een 400 terug als de [Required]/[StringLength]-regels falen;
            // hieronder volgen de controles die niet met attributen kunnen.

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

            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            // Pas opslaan als alles klopt, zodat er bij een fout niets wordt bewaard
            string? pdfPad = null;
            if (invoer.Pdf != null)
            {
                pdfPad = await SlaPdfOpAsync(invoer.Pdf);
            }

            var route = new Route
            {
                Titel = invoer.Naam!.Trim(),
                AfstandKm = afstand,
                StartTijd = startTijd,
                Beschrijving = string.IsNullOrWhiteSpace(invoer.Beschrijving) ? null : invoer.Beschrijving.Trim(),
                RouteBestandPad = pdfPad,
                EvenementDagen = dagen
            };

            _context.Routes.Add(route);
            await _context.SaveChangesAsync();

            return Created($"/api/routes/{route.Id}", new
            {
                route.Id,
                Naam = route.Titel,
                route.AfstandKm,
                StartTijd = route.StartTijd.ToString("HH:mm"),
                route.Beschrijving,
                Pdf = route.RouteBestandPad
            });
        }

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
    }
}
