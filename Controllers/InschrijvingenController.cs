using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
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
    // Beschikbare basisscholen ophalen voor het inschrijfformulier (US 7.4 / US 9.2)
[HttpGet("scholen")]
[AllowAnonymous]
public async Task<IActionResult> GetScholen()
{
    var scholen = await _context.Gebruikers
        .AsNoTracking()
        .Where(g => g.Rol == "Scholen")
        .OrderBy(g => g.Naam)
        .Select(g => new
        {
            g.Id,
            g.Naam
        })
        .ToListAsync();

    return Ok(scholen);
}

    // Inschrijvingen bekijken van één specifiek evenement (geoptimaliseerd met AsNoTracking)
    [HttpGet("evenement/{evenementId:int}")]
    [Authorize(Roles = "Beheerder,Voorzitter,Hoofdbeheerder")]
    public async Task<IActionResult> GetInschrijvingenVoorEvenement(int evenementId)
    {
        var inschrijvingen = await (
            from inschrijving in _context.Inschrijvingen.AsNoTracking()
            join deelnemer in _context.Deelnemers.AsNoTracking()
                on inschrijving.DeelnemerId equals deelnemer.Id

            join afstand in _context.EvenementAfstanden.AsNoTracking()
                on inschrijving.EvenementAfstandId equals afstand.Id
                join betaling in _context.Betalingen.AsNoTracking()
    on inschrijving.Id equals betaling.InschrijvingId into betalingen
from betaling in betalingen.DefaultIfEmpty()
            where afstand.EvenementId == evenementId
            orderby inschrijving.InschrijfDatum descending
            select new
            {
                inschrijving.Id,
                inschrijving.DeelnemerId,
                inschrijving.EvenementAfstandId,
                inschrijving.InschrijfDatum,
                Status = betaling != null
    ? betaling.Status
    : inschrijving.Status,

                Deelnemer = new
                {
                    deelnemer.Naam,
                    deelnemer.Email,
                    deelnemer.AfstandKm,
                    deelnemer.Basisschool,
                    deelnemer.Groep,
                    deelnemer.AantalKeerMeegelopen,
                    deelnemer.AantalBegeleiders,
                    deelnemer.Herkenningsinformatie,
                    deelnemer.Telefoonnummer
                },

                Afstand = new
                {
                    afstand.AfstandKm,
                    afstand.Prijs,
                    afstand.Starttijd
                }
            }
        ).ToListAsync();

        return Ok(inschrijvingen);
    }

    // Publieke inschrijving (geoptimaliseerd voor piekbelasting & race-condition-veilig)
    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> Inschrijven([FromBody] InschrijvingInput input)
    {
        if (input.EvenementId <= 0)
        {
            return BadRequest(new { message = "Geen geldig evenement geselecteerd." });
        }

        if (input.EvenementAfstandId <= 0)
        {
            return BadRequest(new { message = "Kies een afstand." });
        }

        if (string.IsNullOrWhiteSpace(input.Naam))
        {
            return BadRequest(new { message = "Naam is verplicht." });
        }

        if (string.IsNullOrWhiteSpace(input.Email))
        {
            return BadRequest(new { message = "E-mailadres is verplicht." });
        }

        if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(input.Email))
        {
            return BadRequest(new { message = "Vul een geldig e-mailadres in." });
        }

        Gebruiker? school = null;

if (input.ViaBasisschool)
{
    if (!input.SchoolId.HasValue || input.SchoolId.Value <= 0)
    {
        return BadRequest(new { message = "Kies een basisschool." });
    }

    school = await _context.Gebruikers
        .AsNoTracking()
        .FirstOrDefaultAsync(g =>
            g.Id == input.SchoolId.Value &&
            g.Rol == "Scholen");

    if (school == null)
    {
        return BadRequest(new { message = "Deze basisschool bestaat niet." });
    }

    if (input.Groep < 1 || input.Groep > 8)
    {
        return BadRequest(new { message = "Vul een geldige groep in." });
    }
}

        if (input.AantalKeerMeegelopen <= 0)
        {
            return BadRequest(new { message = "Vul in voor de hoeveelste keer je meeloopt." });
        }

        // Evenement ophalen zonder EF ChangeTracker-overhead
        var evenement = await _context.Evenementen
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == input.EvenementId);

        if (evenement == null)
        {
            return BadRequest(new { message = "Evenement bestaat niet." });
        }

        // Controleer inschrijfperiode
        var nu = DateTime.Now;

        if (evenement.InschrijvingOpen.HasValue && nu < evenement.InschrijvingOpen.Value)
        {
            return BadRequest(new { message = "De inschrijving voor dit evenement is nog niet geopend." });
        }

        if (evenement.InschrijvingSluit.HasValue && nu > evenement.InschrijvingSluit.Value)
        {
            return BadRequest(new { message = "De inschrijving voor dit evenement is gesloten." });
        }

        // Gekozen afstand moet bij dit evenement horen
        var afstand = await _context.EvenementAfstanden
            .AsNoTracking()
            .FirstOrDefaultAsync(a =>
                a.Id == input.EvenementAfstandId &&
                a.EvenementId == input.EvenementId);

        if (afstand == null)
        {
            return BadRequest(new { message = "Deze afstand hoort niet bij het geselecteerde evenement." });
        }

        var email = input.Email.Trim();
        var genormaliseerdEmail = email.ToLowerInvariant();

        // Controle op bestaande inschrijving
        var bestaandeInschrijving = await (
            from i in _context.Inschrijvingen.AsNoTracking()
            join a in _context.EvenementAfstanden.AsNoTracking()
                on i.EvenementAfstandId equals a.Id
            where i.EvenementId == input.EvenementId && i.DeelnemerEmail == genormaliseerdEmail
            select new
            {
                i.Id,
                i.Status,
                a.Prijs,
                a.AfstandKm,
                a.Starttijd
            }
        ).FirstOrDefaultAsync();

        if (bestaandeInschrijving != null)
        {
            // Als de inschrijving nog openstaat (niet betaald), stuur door naar betalen
            if (string.Equals(bestaandeInschrijving.Status, "Openstaand", StringComparison.OrdinalIgnoreCase))
            {
                return Ok(new
                {
                    message = "Je hebt al een openstaande inschrijving. Je wordt doorgestuurd naar de betaalpagina.",
                    inschrijvingId = bestaandeInschrijving.Id,
                    status = bestaandeInschrijving.Status,
                    afstandKm = bestaandeInschrijving.AfstandKm,
                    prijs = bestaandeInschrijving.Prijs,
                    starttijd = bestaandeInschrijving.Starttijd
                });
            }

            return BadRequest(new { message = "Je bent al ingeschreven en hebt al betaald voor dit evenement." });
        }

        // Deelnemer opslaan
        var deelnemer = new Deelnemer
        {
            Naam = input.Naam.Trim(),
            Email = email,
            AfstandKm = afstand.AfstandKm,
            InschrijfDatum = DateTime.UtcNow,
            Basisschool = school?.Naam,
            Groep = input.ViaBasisschool ? input.Groep : 0,
            AantalKeerMeegelopen = input.AantalKeerMeegelopen,
            AantalBegeleiders = input.AantalBegeleiders,
            Herkenningsinformatie = input.Herkenningsinformatie?.Trim(),
            Telefoonnummer = input.Telefoonnummer?.Trim()
        };

        _context.Deelnemers.Add(deelnemer);
        await _context.SaveChangesAsync();

        // Inschrijving opslaan met database-level unique constraint tegen race conditions
        var inschrijving = new Inschrijving
{
    DeelnemerId = deelnemer.Id,
    EvenementId = input.EvenementId,
    DeelnemerEmail = genormaliseerdEmail,
    EvenementAfstandId = afstand.Id,
    GebruikerId = school?.Id,
    InschrijfDatum = DateTime.UtcNow,
    Status = "Openstaand"
};

        try
        {
            _context.Inschrijvingen.Add(inschrijving);
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            _context.ChangeTracker.Clear();

            var opgeslagenDeelnemer = await _context.Deelnemers.FindAsync(deelnemer.Id);
            if (opgeslagenDeelnemer != null)
            {
                _context.Deelnemers.Remove(opgeslagenDeelnemer);
                await _context.SaveChangesAsync();
            }

            return BadRequest(new { message = "Je bent al ingeschreven voor dit evenement." });
        }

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

    public bool ViaBasisschool { get; set; }
    public int? SchoolId { get; set; }
    public string? Basisschool { get; set; }
    public int Groep { get; set; }

    public int AantalKeerMeegelopen { get; set; }
    public int AantalBegeleiders { get; set; }

    public string? Herkenningsinformatie { get; set; }
    public string? Telefoonnummer { get; set; }
}