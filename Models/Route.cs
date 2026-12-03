using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Avond4DaagseEfCore.Models;

public class Route
{
    public int Id { get; set; }
    public string Titel { get; set; } = string.Empty;

    // decimal zodat ook bijv. 2,5 km kan
    [Precision(5, 2)]
    public decimal AfstandKm { get; set; }

    public TimeOnly StartTijd { get; set; }
    public string StartLocatie { get; set; } = string.Empty;
    public string? Beschrijving { get; set; }
    public string? RouteBestandPad { get; set; }

    // originele naam van de geüploade PDF, alleen om te tonen (het bestand zelf heeft een GUID als naam)
    [MaxLength(255)]
    public string? RouteBestandNaam { get; set; }

    // in UTC; nieuwe routes krijgen "nu", bij bewerken zet de server hem opnieuw
    public DateTime LaatstGewijzigd { get; set; } = DateTime.UtcNow;

    // in UTC; null = actief. Een gearchiveerde route staat niet meer op de publieke pagina,
    // maar blijft voor de routebeheerder in het archief (historie van afgelopen evenementen)
    public DateTime? GearchiveerdOp { get; set; }

    public ICollection<EvenementDag> EvenementDagen { get; set; } = new List<EvenementDag>();
}
