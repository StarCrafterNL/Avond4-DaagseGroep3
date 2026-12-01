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
    public ICollection<EvenementDag> EvenementDagen { get; set; } = new List<EvenementDag>();
}
