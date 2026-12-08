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
        if (input.EvenementId <= 0)
        {
            return BadRequest(new
            {
                message = "Geen geldig evenement geselecteerd."
            });
        }

        if (input.EvenementAfstandId <= 0)
        {
            return BadRequest(new
            {
                message = "Kies een afstand."
            });
        }

        if (string.IsNullOrWhiteSpace(input.Naam))
        {
            return BadRequest(new
            {
                message = "Naam is verplicht."
            });
        }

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

        // Evenement ophalen
        var evenement = await _context.Evenementen
            .FirstOrDefaultAsync(e => e.Id == input.EvenementId);

        if (evenement == null)
        {
            return BadRequest(new
            {
                message = "Evenement bestaat niet."
            });
        }

        // Controleer inschrijfperiode
        var nu = DateTime.Now;

        if (evenement.InschrijvingOpen.HasValue &&
            nu < evenement.InschrijvingOpen.Value)
        {
            return BadRequest(new
            {
                message = "De inschrijving voor dit evenement is nog niet geopend."
            });
        }

        if (evenement.InschrijvingSluit.HasValue &&
            nu > evenement.InschrijvingSluit.Value)
        {
            return BadRequest(new
            {
                message = "De inschrijving voor dit evenement is gesloten."
            });
        }

        // Gekozen afstand moet bij dit evenement horen
        var afstand = await _context.EvenementAfstanden
            .FirstOrDefaultAsync(a =>
                a.Id == input.EvenementAfstandId &&
                a.EvenementId == input.EvenementId);

        if (afstand == null)
        {
            return BadRequest(new
            {
                message = "Deze afstand hoort niet bij het geselecteerde evenement."
            });
        }

        var email = input.Email.Trim();

        // Dezelfde deelnemer mag maar één keer per evenement inschrijven
        var bestaatAl = await _context.Inschrijvingen
            .AnyAsync(i =>
                _context.Deelnemers.Any(d =>
                    d.Id == i.DeelnemerId &&
                    d.Email == email) &&
                _context.EvenementAfstanden.Any(a =>
                    a.Id == i.EvenementAfstandId &&
                    a.EvenementId == input.EvenementId));

        if (bestaatAl)
        {
            return BadRequest(new
            {
                message = "Je bent al ingeschreven voor dit evenement."
            });
        }

        var deelnemer = new Deelnemer
        {
            Naam = input.Naam.Trim(),
            Email = email,
            AfstandKm = afstand.AfstandKm,
            InschrijfDatum = DateTime.UtcNow
        };

        _context.Deelnemers.Add(deelnemer);
        await _context.SaveChangesAsync();

        var inschrijving = new Inschrijving
        {
            DeelnemerId = deelnemer.Id,
            EvenementAfstandId = afstand.Id,
            InschrijfDatum = DateTime.UtcNow,
            Status = "Openstaand"
        };

        _context.Inschrijvingen.Add(inschrijving);
        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Inschrijving succesvol.",
            inschrijvingId = inschrijving.Id,
            status = inschrijving.Status,
            afstandKm = afstand.AfstandKm,
            prijs = afstand.Prijs,
            starttijd = afstand.Starttijd
        });
    }
}

public class InschrijvingInput
{
    public int EvenementId { get; set; }
    public int EvenementAfstandId { get; set; }
    public string Naam { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}