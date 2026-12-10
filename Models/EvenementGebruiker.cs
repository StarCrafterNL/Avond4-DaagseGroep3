using System.ComponentModel.DataAnnotations;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;

namespace Avond4Daagse.Models
{
    public class EvenementGebruiker
    {
        public int Id { get; set; }

        public int EvenementId { get; set; }
        public Evenement? Evenement { get; set; }

        public int GebruikerId { get; set; }
        public Gebruiker? Gebruiker { get; set; }

        [Required]
        public string Rol { get; set; } = "Deelnemer";

        public DateTime GekoppeldOp { get; set; } = DateTime.UtcNow;
    }
}