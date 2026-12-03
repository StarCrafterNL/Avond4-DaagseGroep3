using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;

namespace Avond4DaagseEfCore.Controllers;

[ApiController]
[Route("api/inschrijvingen")]
public class InschrijvingenController : ControllerBase
{
    private readonly AppDbContext _context;

    public InschrijvingenController(AppDbContext context)
    {
        _context = context;
    }

    [HttpPost]
    public async Task<IActionResult> Inschrijven([FromBody] InschrijvingInput input)
    {
        // Controleer evenement
        if (input.EvenementId <= 0)
        {
            return BadRequest(new
            {
                message = "Geen geldig evenement geselecteerd."
            });
        }

        // Controleer route
        if (input.RouteId <= 0)
        {
            return BadRequest(new
            {
                message = "Kies een route."
            });
        }

        // Controleer naam
        if (string.IsNullOrWhiteSpace(input.Naam))
        {
            return BadRequest(new
            {
                message = "Naam is verplicht."
            });
        }

        // Controleer e-mailadres
        if (string.IsNullOrWhiteSpace(input.Email))
        {
            return BadRequest(new
            {
                message = "E-mailadres is verplicht."
            });
        }

        if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute()
            .IsValid(input.Email))
        {
            return BadRequest(new
            {
                message = "Vul een geldig e-mailadres in."
            });
        }

        // Controleer of de route bij het gekozen evenement hoort
        var route = await _context.Routes
            .FirstOrDefaultAsync(r =>
                r.Id == input.RouteId &&
                r.EvenementDagen.Any(d =>
                    d.EvenementId == input.EvenementId));

        if (route == null)
        {
            return BadRequest(new
            {
                message = "Deze route hoort niet bij het geselecteerde evenement."
            });
        }

        // Controleer of dit e-mailadres al is ingeschreven
        // voor hetzelfde evenement
        var email = input.Email.Trim();

        var bestaatAl = await _context.Inschrijvingen
            .AnyAsync(i =>
                _context.Deelnemers.Any(d =>
                    d.Id == i.DeelnemerId &&
                    d.Email == email) &&
                _context.Routes.Any(r =>
                    r.Id == i.RouteId &&
                    r.EvenementDagen.Any(ed =>
                        ed.EvenementId == input.EvenementId)));

        if (bestaatAl)
        {
            return BadRequest(new
            {
                message = "Je bent al ingeschreven voor dit evenement."
            });
        }

        // Maak deelnemer aan
        var deelnemer = new Deelnemer
        {
            Naam = input.Naam.Trim(),
            Email = email,
            AfstandKm = route.AfstandKm,
            InschrijfDatum = DateTime.UtcNow
        };

        _context.Deelnemers.Add(deelnemer);
        await _context.SaveChangesAsync();

        // Maak inschrijving aan
        var inschrijving = new Inschrijving
        {
            DeelnemerId = deelnemer.Id,
            RouteId = route.Id,
            InschrijfDatum = DateTime.UtcNow,
            Status = "Openstaand"
        };

        _context.Inschrijvingen.Add(inschrijving);
        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Inschrijving succesvol.",
            inschrijvingId = inschrijving.Id,
            status = inschrijving.Status
        });
    }
}

public class InschrijvingInput
{
    public int EvenementId { get; set; }
    public int RouteId { get; set; }
    public string Naam { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}