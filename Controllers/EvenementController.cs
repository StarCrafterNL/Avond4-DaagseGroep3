/* using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;

namespace Avond4Daagse.Controllers;

[ApiController]
[Route("api/evenementen")]
public class EvenementController : ControllerBase
{
    private readonly AppDbContext _context;

    public EvenementController(AppDbContext context)
    {
        _context = context;
    }

    


[HttpGet("{id}")]
public async Task<IActionResult> GetEvenement(int id)
{
    var evenement = await _context.Evenementen
        .Where(e => e.Id == id)
        .Select(e => new
        {
            e.Id,
            e.Naam,
            e.Organisatie,
            e.Locatie,
            e.StartDatum,
            e.EindDatum,
            e.InschrijvingOpen,
            e.InschrijvingSluit,
            e.IsGepubliceerd,
            Afstanden = e.Afstanden.Select(a => new
            {
                a.Id,
                a.AfstandKm,
                a.Prijs,
                a.Starttijd
            }).ToList()
        })
        .FirstOrDefaultAsync();

    if (evenement == null)
    {
        return NotFound();
    }

    return Ok(evenement);
}
}*/