using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;

namespace Avond4_DaagseGroep3.Controllers;

[ApiController]
[Route("api/contact")]
public class ContactController : ControllerBase
{
    private readonly AppDbContext _context;

    public ContactController(AppDbContext context)
    {
        _context = context;
    }

    [HttpPost]
    public async Task<IActionResult> Verstuur(ContactVraag contactVraag)
    {
        if (contactVraag.EvenementId <= 0 ||
            !await _context.Evenementen.AnyAsync(e => e.Id == contactVraag.EvenementId))
        {
            return BadRequest("Geen geldig evenement geselecteerd.");
        }

        _context.ContactVragen.Add(contactVraag);
        await _context.SaveChangesAsync();

        return Ok();
    }
    [Authorize(Roles = "Beheerder,Voorzitter,Hoofdbeheerder")]
    [HttpGet("evenement/{evenementId}")]
    public async Task<IActionResult> GetContactVragen(int evenementId)
    {
        var contactVragen = await _context.ContactVragen
            .Where(contactVraag => contactVraag.EvenementId == evenementId)
            .OrderByDescending(contactVraag => contactVraag.Datum)
            .Select(contactVraag => new
            {
                contactVraag.Id,
                contactVraag.Naam,
                contactVraag.Email,
                contactVraag.Bericht,
                contactVraag.Status,
                contactVraag.Datum,
                contactVraag.EvenementId,
                contactVraag.Antwoord
            })
            .ToListAsync();

        return Ok(contactVragen);
    }
    [Authorize(Roles = "Beheerder,Voorzitter,Hoofdbeheerder")]
    [HttpPut("{id}/antwoord")]
    public async Task<IActionResult> BeantwoordContactVraag(
        int id,
        [FromBody] string antwoord)
    {
        var contactVraag = await _context.ContactVragen.FindAsync(id);

        if (contactVraag == null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(antwoord))
        {
            return BadRequest("Antwoord is verplicht.");
        }

        contactVraag.Antwoord = antwoord.Trim();
        contactVraag.Status = "Beantwoord";

        await _context.SaveChangesAsync();

        return Ok();
    }
}