using System.ComponentModel.DataAnnotations;
using Avond4DaagseEfCore.Data;
namespace Avond4DaagseEfCore.Models;

public class ContactVraag
{
    public int Id { get; set; }

    public int EvenementId { get; set; }
    // Gebruiker die de contactvraag heeft verstuurd
    public int? GebruikerId { get; set; }

    [Required(ErrorMessage = "Naam is verplicht.")]
    [MaxLength(100, ErrorMessage = "Naam mag maximaal 100 tekens bevatten.")]
    public string Naam { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-mailadres is verplicht.")]
    [EmailAddress(ErrorMessage = "Voer een geldig e-mailadres in.")]
    [MaxLength(200, ErrorMessage = "E-mailadres mag maximaal 200 tekens bevatten.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Bericht is verplicht.")]
    [MaxLength(2000, ErrorMessage = "Bericht mag maximaal 2000 tekens bevatten.")]
    public string Bericht { get; set; } = string.Empty;

    public string Status { get; set; } = "Nieuw";

    public string? Antwoord { get; set; }

    public DateTime Datum { get; set; } = DateTime.UtcNow;

    public Evenement? Evenement { get; set; }
    public Gebruiker? Gebruiker { get; set; }
}