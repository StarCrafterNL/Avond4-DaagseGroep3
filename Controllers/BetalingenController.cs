using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;
using System.Security.Claims;

namespace Avond4Daagse.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class BetalingenController : ControllerBase
    {
        private readonly AppDbContext _context;

        public BetalingenController(AppDbContext context)
        {
            _context = context;
        }
        // Overzicht van alle inschrijvingen en betaalstatussen voor de penningmeester
[HttpGet("overzicht")]
[Authorize(Roles = "Penningmeester,Beheerder,Hoofdbeheerder")]
public async Task<IActionResult> GetBetalingenOverzicht()
{
    var overzicht = await (
        from inschrijving in _context.Inschrijvingen
        join deelnemer in _context.Deelnemers
            on inschrijving.DeelnemerId equals deelnemer.Id
        join afstand in _context.EvenementAfstanden
            on inschrijving.EvenementAfstandId equals afstand.Id
        join betaling in _context.Betalingen
            on inschrijving.Id equals betaling.InschrijvingId into betalingen
        from betaling in betalingen.DefaultIfEmpty()
        orderby inschrijving.InschrijfDatum descending
        select new
        {
            inschrijvingId = inschrijving.Id,
            evenementId = inschrijving.EvenementId,
            naam = deelnemer.Naam,
            email = deelnemer.Email,
            afstandKm = afstand.AfstandKm,
            bedrag = afstand.Prijs,
            betaalstatus = betaling != null
                ? betaling.Status
                : "Openstaand",
            betaaldatum = betaling != null
                ? betaling.TransactieDatum
                : (DateTime?)null
        }
    ).ToListAsync();

    return Ok(overzicht);
}       

        // Financieel overzicht voor de penningmeester
[HttpGet("financieel-overzicht/{evenementId:int}")]
[Authorize(Roles = "Penningmeester,Beheerder,Hoofdbeheerder")]
public async Task<IActionResult> GetFinancieelOverzicht(int evenementId)
{
        
    var inschrijvingen = await (
        from inschrijving in _context.Inschrijvingen
        join deelnemer in _context.Deelnemers
            on inschrijving.DeelnemerId equals deelnemer.Id
        join afstand in _context.EvenementAfstanden
            on inschrijving.EvenementAfstandId equals afstand.Id
        join betaling in _context.Betalingen
            on inschrijving.Id equals betaling.InschrijvingId into betalingen
        from betaling in betalingen.DefaultIfEmpty()
        where inschrijving.EvenementId == evenementId
        select new
        {
            Bedrag = afstand.Prijs,

            Betaalstatus = betaling != null
                ? betaling.Status
                : "Openstaand",

            ViaBasisschool = deelnemer.Basisschool != null
                && deelnemer.Basisschool != ""
        }
    ).ToListAsync();

    // Hoofdgetallen
    var totaalOntvangen = inschrijvingen
        .Where(i => i.Betaalstatus == "Betaald")
        .Sum(i => i.Bedrag);

    var openstaandeBetalingen = inschrijvingen
        .Count(i => i.Betaalstatus == "Openstaand");

    var verwachtEindbedrag = inschrijvingen
        .Sum(i => i.Bedrag);
        // FR-09 - Financiële mutaties van het geselecteerde evenement
var mutaties = await _context.FinancieleMutaties
    .AsNoTracking()
    .Where(m => m.EvenementId == evenementId)
    .ToListAsync();

var extraInkomsten = mutaties
    .Where(m => m.Type == "Inkomst")
    .Sum(m => m.Bedrag);

var totaleUitgaven = mutaties
    .Where(m => m.Type == "Uitgave")
    .Sum(m => m.Bedrag);

var totaleInkomsten = totaalOntvangen + extraInkomsten;

var saldo = totaleInkomsten - totaleUitgaven;

    // Inkomsten per type inschrijving
    var inkomstenBasisschool = inschrijvingen
        .Where(i => i.ViaBasisschool && i.Betaalstatus == "Betaald")
        .Sum(i => i.Bedrag);

    var inkomstenIndividueel = inschrijvingen
        .Where(i => !i.ViaBasisschool && i.Betaalstatus == "Betaald")
        .Sum(i => i.Bedrag);

    // Aantal inschrijvingen per type
    var aantalBasisschool = inschrijvingen
        .Count(i => i.ViaBasisschool);

    var aantalIndividueel = inschrijvingen
        .Count(i => !i.ViaBasisschool);

    // Betaalstatussen
    var aantalBetaald = inschrijvingen
        .Count(i => i.Betaalstatus == "Betaald");

    var aantalOpenstaand = inschrijvingen
        .Count(i => i.Betaalstatus == "Openstaand");

    var aantalMislukt = inschrijvingen
        .Count(i => i.Betaalstatus == "Mislukt");

    var aantalGeannuleerd = inschrijvingen
        .Count(i => i.Betaalstatus == "Geannuleerd");

    return Ok(new
{
    evenementId,

    totaalOntvangen,
    openstaandeBetalingen,
    verwachtEindbedrag,

    extraInkomsten,
    totaleUitgaven,
    totaleInkomsten,
    saldo,
        inkomstenPerType = new
        {
            basisschool = inkomstenBasisschool,
            individueel = inkomstenIndividueel
        },

        inschrijvingenPerType = new
        {
            basisschool = aantalBasisschool,
            individueel = aantalIndividueel
        },

        betaalstatussen = new
        {
            betaald = aantalBetaald,
            openstaand = aantalOpenstaand,
            mislukt = aantalMislukt,
            geannuleerd = aantalGeannuleerd
        }
    });
}
// Opbrengst voor het normale evenementdashboard
[HttpGet("opbrengst/{evenementId:int}")]
[Authorize(Roles = "Voorzitter,Beheerder,Hoofdbeheerder,Penningmeester")]
public async Task<IActionResult> GetOpbrengst(int evenementId)
{
    var totaalOntvangen = await (
        from inschrijving in _context.Inschrijvingen
        join afstand in _context.EvenementAfstanden
            on inschrijving.EvenementAfstandId equals afstand.Id
        join betaling in _context.Betalingen
            on inschrijving.Id equals betaling.InschrijvingId
        where inschrijving.EvenementId == evenementId
              && betaling.Status == "Betaald"
        select afstand.Prijs
    ).SumAsync();

    return Ok(new
    {
        totaalOntvangen
    });
}
// Openstaande betaling terugvinden met inschrijvingsnummer en e-mail
[AllowAnonymous]
[HttpGet("hervatten/{inschrijvingId:int}")]
public async Task<IActionResult> HervatBetaling(
    int inschrijvingId,
    [FromQuery] string email)
{
    var inschrijving = await (
        from i in _context.Inschrijvingen
        join d in _context.Deelnemers
            on i.DeelnemerId equals d.Id
        join a in _context.EvenementAfstanden
            on i.EvenementAfstandId equals a.Id
        where i.Id == inschrijvingId
        select new
        {
            Inschrijving = i,
            Email = d.Email,
            Bedrag = a.Prijs
        }
    ).FirstOrDefaultAsync();

    if (inschrijving == null ||
        !string.Equals(
            inschrijving.Email,
            email,
            StringComparison.OrdinalIgnoreCase))
    {
        return NotFound(new
        {
            message = "Geen inschrijving gevonden met dit nummer en e-mailadres."
        });
    }

    if (inschrijving.Inschrijving.Status == "Betaald")
    {
        return BadRequest(new
        {
            message = "Deze inschrijving is al betaald."
        });
    }

    return Ok(new
    {
        inschrijvingId = inschrijving.Inschrijving.Id,
        bedrag = inschrijving.Bedrag,
        status = inschrijving.Inschrijving.Status
    });
}
        // Maak een betaling aan voor een bestaande inschrijving
        [AllowAnonymous]
        [HttpPost]
        public async Task<IActionResult> MaakBetaling([FromBody] BetalingInput input)
        {
            var inschrijving = await _context.Inschrijvingen
                .FirstOrDefaultAsync(i => i.Id == input.InschrijvingId);

            if (inschrijving == null)
            {
                return NotFound("Inschrijving niet gevonden.");
            }

            // Voorkom dubbele betaling voor dezelfde inschrijving
            var bestaandeBetaling = await _context.Betalingen
                .FirstOrDefaultAsync(b => b.InschrijvingId == input.InschrijvingId);

            if (bestaandeBetaling != null)
            {
                return Ok(bestaandeBetaling);
            }

            var betaling = new Betaling
            {
                InschrijvingId = input.InschrijvingId,
                Bedrag = input.Bedrag,
                Status = "Openstaand",
                TransactieDatum = DateTime.UtcNow
            };

            _context.Betalingen.Add(betaling);
            await _context.SaveChangesAsync();

            return Ok(betaling);
        }


        // Wijzig de status van een betaling
        [AllowAnonymous]
        [HttpPut("{id:int}/status")]
        public async Task<IActionResult> UpdateStatus(
            int id,
            [FromBody] BetalingStatusInput input)
        {
            var betaling = await _context.Betalingen
                .FirstOrDefaultAsync(b => b.Id == id);

            if (betaling == null)
            {
                return NotFound("Betaling niet gevonden.");
            }

            var toegestaneStatussen = new[]
            {
                "Betaald",
                "Mislukt",
                "Geannuleerd"
            };

            if (!toegestaneStatussen.Contains(input.Status))
            {
                return BadRequest("Ongeldige betaalstatus.");
            }

            betaling.Status = input.Status;
betaling.TransactieDatum = DateTime.UtcNow;

// Bij een succesvolle betaling wordt ook de inschrijving definitief
var inschrijving = await _context.Inschrijvingen
    .FirstOrDefaultAsync(i => i.Id == betaling.InschrijvingId);

if (inschrijving != null)
{
    inschrijving.Status = input.Status;
}

await _context.SaveChangesAsync();
            return Ok(betaling);
        }
    }


    public class BetalingInput
    {
        public int InschrijvingId { get; set; }
        public decimal Bedrag { get; set; }
    }


    public class BetalingStatusInput
    {
        public string Status { get; set; } = string.Empty;
    }
}