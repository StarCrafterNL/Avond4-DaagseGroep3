using System.ComponentModel.DataAnnotations;
using Avond4DaagseEfCore.Data;

namespace Avond4DaagseEfCore.Models;

// Draaiboektaak (US 11.2 / 11.3): de voorzitter maakt hem aan, de verantwoordelijke werkt de status bij
public class Taak
{
    // vaste statussen; de id's komen overeen met de kolommen van het takenbord
    public const string TeDoen = "te_doen";
    public const string Bezig = "bezig";
    public const string Klaar = "klaar";
    public static readonly string[] Statussen = [TeDoen, Bezig, Klaar];

    public int Id { get; set; }

    [MaxLength(80)]
    public string Titel { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Omschrijving { get; set; }

    public DateOnly? Deadline { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = TeDoen;

    public int VerantwoordelijkeId { get; set; }
    public Gebruiker? Verantwoordelijke { get; set; }

    // optioneel: een taak kan ook los van een evenement staan
    public int? EvenementId { get; set; }
    public Evenement? Evenement { get; set; }

    // in UTC
    public DateTime LaatstGewijzigd { get; set; } = DateTime.UtcNow;
}
