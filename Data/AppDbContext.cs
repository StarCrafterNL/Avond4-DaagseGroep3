using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Models;
using Route = Avond4DaagseEfCore.Models.Route; // Voorkomt verwarring met ASP.NET Route
using Avond4Daagse.Models;

namespace Avond4DaagseEfCore.Data;

public class Deelnemer
{
    public int Id { get; set; }
    public string Naam { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int AfstandKm { get; set; }
    public DateTime InschrijfDatum { get; set; } = DateTime.UtcNow;

    // Gegevens inschrijfformulier
    public string? Basisschool { get; set; }
    public int Groep { get; set; }
    public int AantalKeerMeegelopen { get; set; }
    public int AantalBegeleiders { get; set; }
    public string? Herkenningsinformatie { get; set; }
    public string? Telefoonnummer { get; set; }
}

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Deelnemer> Deelnemers => Set<Deelnemer>();
    public DbSet<Gebruiker> Gebruikers => Set<Gebruiker>();
    public DbSet<Rol> Rollen => Set<Rol>();
    public DbSet<Route> Routes => Set<Route>();
    public DbSet<Inschrijving> Inschrijvingen => Set<Inschrijving>();
    public DbSet<Betaling> Betalingen => Set<Betaling>();
    public DbSet<FinancieleMutatie> FinancieleMutaties => Set<FinancieleMutatie>();
    public DbSet<ContactVraag> ContactVragen => Set<ContactVraag>();
    public DbSet<Evenement> Evenementen => Set<Evenement>();
    public DbSet<EvenementDag> EvenementDagen => Set<EvenementDag>();
    public DbSet<EvenementAfstand> EvenementAfstanden => Set<EvenementAfstand>();
    public DbSet<Tijdvak> Tijdvakken { get; set; }
    public DbSet<VrijwilligerBeschikbaarheid> VrijwilligerBeschikbaarheden { get; set; }
    public DbSet<VerkeersregelaarCertificaat> VerkeersregelaarCertificaten { get; set; }
    public DbSet<Routepost> Routeposten { get; set; }
    public DbSet<VerkeersregelaarInplanning> VerkeersregelaarInplanningen { get; set; }
    public DbSet<EvenementGebruiker> EvenementGebruikers { get; set; }
    public DbSet<Taak> Taken { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Koppel contactvragen aan de gebruiker die ze heeft verstuurd
    modelBuilder.Entity<ContactVraag>()
    .HasOne(c => c.Gebruiker)
    .WithMany()
    .HasForeignKey(c => c.GebruikerId)
    .OnDelete(DeleteBehavior.SetNull);

        // Performance-indexen & unique constraint tegen dubbele gelijktijdige inschrijvingen
        modelBuilder.Entity<Deelnemer>()
            .HasIndex(d => d.Email);

        modelBuilder.Entity<Inschrijving>()
            .HasIndex(i => i.DeelnemerId);

        modelBuilder.Entity<Inschrijving>()
            .HasIndex(i => i.EvenementAfstandId);

        modelBuilder.Entity<Inschrijving>()
            .HasIndex(i => new { i.EvenementId, i.DeelnemerEmail })
            .IsUnique();

        modelBuilder.Entity<Evenement>()
            .HasIndex(e => e.IsGepubliceerd);
            // US 4.3 / FR-09 - Financiële mutaties
modelBuilder.Entity<FinancieleMutatie>()
    .HasOne(m => m.Evenement)
    .WithMany()
    .HasForeignKey(m => m.EvenementId)
    .OnDelete(DeleteBehavior.Restrict);

modelBuilder.Entity<FinancieleMutatie>()
    .ToTable(t =>
    {
        t.HasCheckConstraint(
            "CK_FinancieleMutatie_Bedrag",
            "[Bedrag] > 0");

        t.HasCheckConstraint(
            "CK_FinancieleMutatie_Type",
            "[Type] IN ('Inkomst', 'Uitgave')");
    });
    }
}