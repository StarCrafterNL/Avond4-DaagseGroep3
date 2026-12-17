using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Avond4DaagseEfCore.Models;

public class FinancieleMutatie
{
    public int Id { get; set; }

    public int EvenementId { get; set; }
    public Evenement? Evenement { get; set; }

    [Required]
    [MaxLength(100)]
    public string Omschrijving { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string Categorie { get; set; } = string.Empty;

    [Required]
    [MaxLength(20)]
    public string Type { get; set; } = string.Empty;

    [Precision(10, 2)]
    [Range(typeof(decimal), "0.01", "99999999.99")]
    public decimal Bedrag { get; set; }

    public DateTime Datum { get; set; } = DateTime.UtcNow;
}