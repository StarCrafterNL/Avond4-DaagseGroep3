using Avond4DaagseEfCore.Data;

namespace Avond4DaagseEfCore.Models;

public class Inschrijving
{
    public int Id { get; set; }

    // Velden voor individuele inschrijvingen (US 7.4 / US 3.1)
    public int DeelnemerId { get; set; }
    public int EvenementAfstandId { get; set; }
    public int EvenementId { get; set; }
    public string DeelnemerEmail { get; set; } = string.Empty;

    // Velden voor schoolinschrijvingen (US 9.2 / 9.3)
    public int? GebruikerId { get; set; }
    public Gebruiker? Gebruiker { get; set; }
    public int? RouteId { get; set; }
    public Route? Route { get; set; }
    public string? LeerlingNaam { get; set; }
    public string? Groep { get; set; }

    public DateTime InschrijfDatum { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "Openstaand"; // Openstaand, Betaald, Geannuleerd
}
