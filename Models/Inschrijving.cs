using Avond4DaagseEfCore.Data;

namespace Avond4DaagseEfCore.Models;

public class Inschrijving
{
    public int Id { get; set; }
    public int GebruikerId { get; set; }
    public Gebruiker? Gebruiker { get; set; }
    public int RouteId { get; set; }
    public Route? Route { get; set; }
    public string? LeerlingNaam { get; set; }
    public string? Groep { get; set; }
    public DateTime InschrijfDatum { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "InAfwachting"; // InAfwachting, Betaald, Geannuleerd
}