using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;

namespace Avond4Daagse.Controllers;

/* Draaiboektaken (US 11.2 en 11.3).
   - Iedereen die taken kan krijgen, mag de lijst ophalen: de voorzitter ziet alles, de rest alleen de eigen taken.
   - Aanmaken, aanpassen, toewijzen en verwijderen: alleen de voorzitter.
   - Status bijwerken: alleen de eigen taken (de voorzitter mag alle taken). */
[ApiController]
[Route("api/taken")]
[Authorize(Roles = Rollen)]
public class TakenController : ControllerBase
{
    // bestuursleden en vrijwilligers: deze rollen kunnen taken toegewezen krijgen
    private const string Rollen = "Voorzitter,Penningmeester,Routebeheerder,Beheerder,Vrijwilliger";
    private static readonly string[] RollenLijst = Rollen.Split(',');

    private readonly AppDbContext _context;

    public TakenController(AppDbContext context)
    {
        _context = context;
    }

    public class TaakInvoer
    {
        public string? Titel { get; set; }
        public string? Omschrijving { get; set; }
        public DateOnly? Deadline { get; set; }
        public int? VerantwoordelijkeId { get; set; }
        public int? EvenementId { get; set; }
        public string? Status { get; set; }
    }

    public class StatusInvoer
    {
        public string? Status { get; set; }
    }

    private bool IsVoorzitter => User.IsInRole("Voorzitter");

    /* De ingelogde gebruiker in de database opzoeken op e-mail, niet op de id in de cookie:
       de hardcoded testaccounts in AccountController hebben een id (1 t/m 4) die niet bij hun
       databaseregel hoort. Geeft null als de gebruiker niet in de database staat. */
    private async Task<int?> HuidigeGebruikerIdAsync()
    {
        var email = User.FindFirstValue(ClaimTypes.Email)?.Trim().ToLower();
        if (email == null) return null;

        return await _context.Gebruikers
            .Where(g => g.Email.ToLower() == email)
            .Select(g => (int?)g.Id)
            .FirstOrDefaultAsync();
    }

    // de voorzitter krijgt alle taken, de rest alleen de eigen taken
    [HttpGet]
    public async Task<IActionResult> GetTaken()
    {
        var query = _context.Taken.AsQueryable();

        if (!IsVoorzitter)
        {
            var gebruikerId = await HuidigeGebruikerIdAsync();
            query = query.Where(t => t.VerantwoordelijkeId == gebruikerId);
        }

        var taken = await query
            .Include(t => t.Verantwoordelijke)
            .Include(t => t.Evenement)
            .OrderBy(t => t.Deadline == null).ThenBy(t => t.Deadline).ThenBy(t => t.Id)
            .ToListAsync();

        return Ok(new
        {
            MagBeheren = IsVoorzitter,
            Taken = taken.Select(NaarAntwoord)
        });
    }

    // keuzelijsten voor het formulier: wie een taak kan krijgen en bij welk evenement
    [HttpGet("opties")]
    [Authorize(Roles = "Voorzitter")]
    public async Task<IActionResult> GetOpties()
    {
        var verantwoordelijken = await _context.Gebruikers
            .Where(g => RollenLijst.Contains(g.Rol))
            .OrderBy(g => g.Naam)
            .Select(g => new { g.Id, g.Naam, g.Rol })
            .ToListAsync();

        var evenementen = await _context.Evenementen
            .OrderByDescending(e => e.StartDatum)
            .Select(e => new { e.Id, e.Naam })
            .ToListAsync();

        return Ok(new { Verantwoordelijken = verantwoordelijken, Evenementen = evenementen });
    }

    [HttpPost]
    [Authorize(Roles = "Voorzitter")]
    public async Task<IActionResult> CreateTaak([FromBody] TaakInvoer invoer)
    {
        if (!await ValideerAsync(invoer))
        {
            return ValidationProblem(ModelState);
        }

        var taak = new Taak();
        VulTaak(taak, invoer);
        _context.Taken.Add(taak);
        await _context.SaveChangesAsync();

        return Ok(await LaadAntwoordAsync(taak.Id));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Voorzitter")]
    public async Task<IActionResult> UpdateTaak(int id, [FromBody] TaakInvoer invoer)
    {
        var taak = await _context.Taken.FindAsync(id);
        if (taak == null) return NotFound();

        if (!await ValideerAsync(invoer))
        {
            return ValidationProblem(ModelState);
        }

        VulTaak(taak, invoer);
        await _context.SaveChangesAsync();

        return Ok(await LaadAntwoordAsync(taak.Id));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Voorzitter")]
    public async Task<IActionResult> DeleteTaak(int id)
    {
        var taak = await _context.Taken.FindAsync(id);
        if (taak == null) return NotFound();

        _context.Taken.Remove(taak);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    // US 11.3: de verantwoordelijke werkt de status van de eigen taak bij
    [HttpPut("{id:int}/status")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] StatusInvoer invoer)
    {
        var taak = await _context.Taken.FindAsync(id);
        if (taak == null) return NotFound();

        if (!IsVoorzitter && taak.VerantwoordelijkeId != await HuidigeGebruikerIdAsync())
        {
            return Forbid(); // taken van anderen mag je niet wijzigen
        }

        if (!Taak.Statussen.Contains(invoer.Status))
        {
            ModelState.AddModelError(nameof(StatusInvoer.Status), "Kies een geldige status (Te doen, Bezig of Klaar).");
            return ValidationProblem(ModelState);
        }

        taak.Status = invoer.Status!;
        taak.LaatstGewijzigd = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return Ok(await LaadAntwoordAsync(taak.Id));
    }

    // server-side validatie (NFR-02); meldingen komen per veld in ModelState
    private async Task<bool> ValideerAsync(TaakInvoer invoer)
    {
        var titel = invoer.Titel?.Trim() ?? "";
        if (titel.Length == 0)
        {
            ModelState.AddModelError(nameof(TaakInvoer.Titel), "Vul een titel in.");
        }
        else if (titel.Length > 80)
        {
            ModelState.AddModelError(nameof(TaakInvoer.Titel), "De titel mag maximaal 80 tekens zijn.");
        }

        if ((invoer.Omschrijving?.Trim().Length ?? 0) > 500)
        {
            ModelState.AddModelError(nameof(TaakInvoer.Omschrijving), "De omschrijving mag maximaal 500 tekens zijn.");
        }

        if (invoer.VerantwoordelijkeId == null)
        {
            ModelState.AddModelError(nameof(TaakInvoer.VerantwoordelijkeId), "Kies een verantwoordelijke.");
        }
        else if (!await _context.Gebruikers.AnyAsync(g => g.Id == invoer.VerantwoordelijkeId && RollenLijst.Contains(g.Rol)))
        {
            ModelState.AddModelError(nameof(TaakInvoer.VerantwoordelijkeId), "Kies een bestuurslid of vrijwilliger.");
        }

        if (invoer.EvenementId != null && !await _context.Evenementen.AnyAsync(e => e.Id == invoer.EvenementId))
        {
            ModelState.AddModelError(nameof(TaakInvoer.EvenementId), "Dit evenement bestaat niet.");
        }

        if (!Taak.Statussen.Contains(invoer.Status))
        {
            ModelState.AddModelError(nameof(TaakInvoer.Status), "Kies een geldige status (Te doen, Bezig of Klaar).");
        }

        return ModelState.IsValid;
    }

    private static void VulTaak(Taak taak, TaakInvoer invoer)
    {
        taak.Titel = invoer.Titel!.Trim();
        taak.Omschrijving = string.IsNullOrWhiteSpace(invoer.Omschrijving) ? null : invoer.Omschrijving.Trim();
        taak.Deadline = invoer.Deadline;
        taak.VerantwoordelijkeId = invoer.VerantwoordelijkeId!.Value;
        taak.EvenementId = invoer.EvenementId;
        taak.Status = invoer.Status!;
        taak.LaatstGewijzigd = DateTime.UtcNow;
    }

    private async Task<object> LaadAntwoordAsync(int id)
    {
        var taak = await _context.Taken
            .Include(t => t.Verantwoordelijke)
            .Include(t => t.Evenement)
            .FirstAsync(t => t.Id == id);
        return NaarAntwoord(taak);
    }

    private static object NaarAntwoord(Taak taak) => new
    {
        taak.Id,
        taak.Titel,
        taak.Omschrijving,
        taak.Deadline,
        taak.Status,
        // verlopen = deadline voorbij en nog niet klaar
        Verlopen = taak.Deadline < DateOnly.FromDateTime(DateTime.Today) && taak.Status != Taak.Klaar,
        Verantwoordelijke = taak.Verantwoordelijke == null ? null : new { taak.Verantwoordelijke.Id, taak.Verantwoordelijke.Naam },
        Evenement = taak.Evenement == null ? null : new { taak.Evenement.Id, taak.Evenement.Naam },
        LaatstGewijzigd = DateTime.SpecifyKind(taak.LaatstGewijzigd, DateTimeKind.Utc)
    };
}
