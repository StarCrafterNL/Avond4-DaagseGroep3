using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;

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
if (input.Status == "Betaald")
{
    var inschrijving = await _context.Inschrijvingen
        .FirstOrDefaultAsync(i => i.Id == betaling.InschrijvingId);

    if (inschrijving != null)
    {
        inschrijving.Status = "Betaald";
    }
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