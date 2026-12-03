using System.ComponentModel.DataAnnotations;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;

namespace Avond4Daagse.Models
{
    public class Tijdvak
    {
        public int Id { get; set; }

        public int? EvenementId { get; set; }
        public Evenement? Evenement { get; set; }

        [Required]
        public DateTime Datum { get; set; }

        [Required, MaxLength(50)]
        public string DagNaam { get; set; } = string.Empty;

        [Required, MaxLength(50)]
        public string Tijdslot { get; set; } = string.Empty;

        [MaxLength(100)]
        public string TaakOmschrijving { get; set; } = string.Empty;
    }

    public class VrijwilligerBeschikbaarheid
    {
        public int Id { get; set; }

        [Required]
        public int GebruikerId { get; set; }
        public Gebruiker? Gebruiker { get; set; }

        [Required]
        public int TijdvakId { get; set; }
        public Tijdvak? Tijdvak { get; set; }

        public bool IsBeschikbaar { get; set; }
    }

    public class VerkeersregelaarCertificaat
    {
        public int Id { get; set; }

        public int? EvenementId { get; set; }
        public Evenement? Evenement { get; set; }

        public int GebruikerId { get; set; }
        public Gebruiker? Gebruiker { get; set; }

        [Required]
        public string OrigineleBestandsnaam { get; set; } = string.Empty;

        [Required]
        public string OpgeslagenBestandspad { get; set; } = string.Empty;

        [Required]
        public string Status { get; set; } = "In afwachting";

        public string? AfkeurReden { get; set; }

        public DateTime GeuploadOp { get; set; } = DateTime.UtcNow;
    }

    public class Routepost
    {
        public int Id { get; set; }

        public int? EvenementId { get; set; }
        public Evenement? Evenement { get; set; }

        [Required, MaxLength(100)]
        public string Naam { get; set; } = string.Empty;

        [MaxLength(150)]
        public string LocatieOmschrijving { get; set; } = string.Empty;

        public bool IsGevaarlijkKruispunt { get; set; } = true;
    }

    public class VerkeersregelaarInplanning
    {
        public int Id { get; set; }

        [Required]
        public int GebruikerId { get; set; }
        public Gebruiker? Gebruiker { get; set; }

        [Required]
        public int RoutepostId { get; set; }
        public Routepost? Routepost { get; set; }

        [Required]
        public int TijdvakId { get; set; }
        public Tijdvak? Tijdvak { get; set; }

        public DateTime IngeplandOp { get; set; } = DateTime.UtcNow;
    }
}