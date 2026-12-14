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