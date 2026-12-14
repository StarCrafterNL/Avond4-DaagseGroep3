namespace Avond4DaagseEfCore.Models;

public class Betaling
{
    public int Id { get; set; }
    public int InschrijvingId { get; set; }
    public decimal Bedrag { get; set; }
    public string Status { get; set; } = "Openstaand"; // Openstaand, Betaald, Mislukt, Geannuleerd
    public DateTime TransactieDatum { get; set; } = DateTime.UtcNow;
}