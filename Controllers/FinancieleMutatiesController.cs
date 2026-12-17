using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;

namespace Avond4Daagse.Controllers;

[ApiController]
[Route("api/financiele-mutaties")]
[Authorize(Roles = "Penningmeester,Beheerder,Hoofdbeheerder")]
public class FinancieleMutatiesController : ControllerBase
{
    private readonly AppDbContext _context;

    public FinancieleMutatiesController(AppDbContext context)
    {
        _context = context;
    }

    // Haal evenementen op voor het financiële overzicht
    [HttpGet("evenementen")]
    public async Task<IActionResult> GetFinancieleEvenementen()
    {
        var evenementen = await _context.Evenementen
            .AsNoTracking()
            .OrderBy(e => e.Naam)
            .Select(e => new
            {
                e.Id,
                e.Naam
            })
            .ToListAsync();

        return Ok(evenementen);
    }

    // Bekijk alle financiële mutaties van een evenement
    [HttpGet("{evenementId:int}")]
    public async Task<IActionResult> GetMutaties(int evenementId)
    {
        if (!await _context.Evenementen.AnyAsync(e => e.Id == evenementId))
        {
            return NotFound("Evenement niet gevonden.");
        }

        var mutaties = await _context.FinancieleMutaties
            .AsNoTracking()
            .Where(m => m.EvenementId == evenementId)
            .OrderByDescending(m => m.Datum)
            .ThenByDescending(m => m.Id)
            .Select(m => new
            {
                m.Id,
                m.EvenementId,
                m.Omschrijving,
                m.Categorie,
                m.Type,
                m.Bedrag,
                m.Datum
            })
            .ToListAsync();

        return Ok(mutaties);
    }

    // Voeg een nieuwe inkomst of uitgave toe
    [HttpPost("{evenementId:int}")]
    public async Task<IActionResult> VoegMutatieToe(
        int evenementId,
        [FromBody] FinancieleMutatieInput input)
    {
        var fout = ValideerMutatie(input);

        if (fout != null)
        {
            return BadRequest(new { message = fout });
        }

        if (!await _context.Evenementen.AnyAsync(e => e.Id == evenementId))
        {
            return NotFound("Evenement niet gevonden.");
        }

        var mutatie = new FinancieleMutatie
        {
            EvenementId = evenementId,
            Omschrijving = input.Omschrijving.Trim(),
            Categorie = input.Categorie.Trim(),
            Type = input.Type,
            Bedrag = input.Bedrag,
            Datum = input.Datum!.Value.Date
        };

        _context.FinancieleMutaties.Add(mutatie);
        await _context.SaveChangesAsync();

        return Ok(mutatie);
    }

    // Wijzig een bestaande financiële mutatie
    [HttpPut("{evenementId:int}/{id:int}")]
    public async Task<IActionResult> WijzigMutatie(
        int evenementId,
        int id,
        [FromBody] FinancieleMutatieInput input)
    {
        var fout = ValideerMutatie(input);

        if (fout != null)
        {
            return BadRequest(new { message = fout });
        }

        var mutatie = await _context.FinancieleMutaties
            .FirstOrDefaultAsync(m =>
                m.Id == id && m.EvenementId == evenementId);

        if (mutatie == null)
        {
            return NotFound("Financiële mutatie niet gevonden.");
        }

        mutatie.Omschrijving = input.Omschrijving.Trim();
        mutatie.Categorie = input.Categorie.Trim();
        mutatie.Type = input.Type;
        mutatie.Bedrag = input.Bedrag;
        mutatie.Datum = input.Datum!.Value.Date;

        await _context.SaveChangesAsync();

        return Ok(mutatie);
    }

    // Controleer de invoer voordat deze wordt opgeslagen
    private static string? ValideerMutatie(FinancieleMutatieInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Omschrijving) ||
            input.Omschrijving.Trim().Length > 100)
        {
            return "Vul een geldige omschrijving in (maximaal 100 tekens).";
        }

        if (input.Type != "Inkomst" && input.Type != "Uitgave")
        {
            return "Kies Inkomst of Uitgave.";
        }

        if (input.Bedrag <= 0 || input.Bedrag > 99999999.99m)
        {
            return "Vul een geldig positief bedrag in.";
        }

        if (decimal.Round(input.Bedrag, 2) != input.Bedrag)
        {
            return "Het bedrag mag maximaal twee decimalen bevatten.";
        }

        if (!input.Datum.HasValue ||
            input.Datum.Value == DateTime.MinValue)
        {
            return "Vul een geldige datum in.";
        }

        var categorieen = input.Type == "Inkomst"
            ? new[] { "Sponsoring", "Donaties", "Overig" }
            : new[] { "Vergunningen", "Materiaal", "Promotie", "Overig" };

        if (string.IsNullOrWhiteSpace(input.Categorie) ||
            !categorieen.Contains(input.Categorie.Trim()))
        {
            return "Kies een geldige categorie.";
        }

        return null;
    }
}

public class FinancieleMutatieInput
{
    public string Omschrijving { get; set; } = string.Empty;
    public string Categorie { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public decimal Bedrag { get; set; }
    public DateTime? Datum { get; set; }
}