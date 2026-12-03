namespace Avond4DaagseEfCore.Models;

public class Inschrijving
{
    public int Id { get; set; }
    public int DeelnemerId { get; set; }
    public int EvenementAfstandId { get; set; }
    public DateTime InschrijfDatum { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "Openstaand"; // openstaand,betaald, Geannuleerd
}
