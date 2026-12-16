using Microsoft.AspNetCore.Mvc;
using Xunit;
using Avond4DaagseEfCore.Controllers;
using Avond4DaagseEfCore.Models;

namespace Avond4Daagse.Tests
{
    public class InschrijvingenControllerTests
    {
        // Test voor de situatie dat een deelnemer zich inschrijft voor een evenement met geldige gegevens,
        // en dat de inschrijving correct wordt opgeslagen in de database
        [Fact]
        public async Task Inschrijven_SlaatDeelnemerEnInschrijvingOp_BijGeldigeGegevens()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var evenement = new Evenement
            {
                Id = 1,
                Naam = "Avond4Daagse 2026",
                Organisatie = "Stichting Avond4Daagse",
                Locatie = "Den Haag",
                StartDatum = DateTime.UtcNow.AddDays(10),
                EindDatum = DateTime.UtcNow.AddDays(13),
                InschrijvingOpen = DateTime.UtcNow.AddDays(-5),
                InschrijvingSluit = DateTime.UtcNow.AddDays(5),
                IsGepubliceerd = true
            };
            var afstand = new EvenementAfstand
            {
                Id = 1,
                EvenementId = 1,
                Evenement = evenement,
                AfstandKm = 5,
                Prijs = 7.50m,
                Starttijd = new TimeSpan(18, 0, 0)
            };

            db.Evenementen.Add(evenement);
            db.EvenementAfstanden.Add(afstand);
            await db.SaveChangesAsync();

            var controller = new InschrijvingenController(db);

            var result = await controller.Inschrijven(new InschrijvingInput
            {
                EvenementId = 1,
                EvenementAfstandId = 1,
                Naam = "Jan Jansen",
                Email = "jan@voorbeeld.nl",
                AantalKeerMeegelopen = 1
            });

            Assert.IsType<OkObjectResult>(result);
            Assert.Equal(1, db.Inschrijvingen.Count());
        }

// Test dat een openstaande inschrijving wordt hergebruikt
// en een betaalde inschrijving niet opnieuw kan worden aangemaakt.        [Fact]
[Fact]
public async Task Inschrijven_HergebruiktOpenstaandeInschrijving_EnBlokkeertBetaaldeInschrijving()        {
            using var db = TestHelpers.MaakInMemoryDb();
            var evenement = new Evenement
            {
                Id = 1,
                Naam = "Avond4Daagse 2026",
                Organisatie = "Stichting Avond4Daagse",
                Locatie = "Den Haag",
                StartDatum = DateTime.UtcNow.AddDays(10),
                EindDatum = DateTime.UtcNow.AddDays(13),
                InschrijvingOpen = DateTime.UtcNow.AddDays(-5),
                InschrijvingSluit = DateTime.UtcNow.AddDays(5),
                IsGepubliceerd = true
            };
            var afstand = new EvenementAfstand
            {
                Id = 1,
                EvenementId = 1,
                Evenement = evenement,
                AfstandKm = 5,
                Prijs = 7.50m,
                Starttijd = new TimeSpan(18, 0, 0)
            };

            db.Evenementen.Add(evenement);
            db.EvenementAfstanden.Add(afstand);
            await db.SaveChangesAsync();

            var controller = new InschrijvingenController(db);
            var invoer = new InschrijvingInput
            {
                EvenementId = 1,
                EvenementAfstandId = 1,
                Naam = "Jan Jansen",
                Email = "jan@voorbeeld.nl",
                AantalKeerMeegelopen = 1
            };

            // Eerste inschrijving
var eersteResult = await controller.Inschrijven(invoer);
Assert.IsType<OkObjectResult>(eersteResult);

var inschrijving = db.Inschrijvingen.Single();
var oorspronkelijkeId = inschrijving.Id;

// Openstaande inschrijving opnieuw gebruiken
var tweedeResult = await controller.Inschrijven(invoer);
var okResult = Assert.IsType<OkObjectResult>(tweedeResult);

Assert.NotNull(okResult.Value);

var teruggegevenId = okResult.Value.GetType()
    .GetProperty("inschrijvingId")!
    .GetValue(okResult.Value);

Assert.Equal(oorspronkelijkeId, Assert.IsType<int>(teruggegevenId));

// Controleren dat er geen dubbele records zijn aangemaakt
Assert.Equal(1, db.Inschrijvingen.Count());
Assert.Equal(1, db.Deelnemers.Count());

// Inschrijving markeren als betaald
inschrijving.Status = "Betaald";
await db.SaveChangesAsync();

// Betaalde inschrijving mag niet opnieuw worden aangemaakt
var derdeResult = await controller.Inschrijven(invoer);
Assert.IsType<BadRequestObjectResult>(derdeResult);

Assert.Equal(1, db.Inschrijvingen.Count());
Assert.Equal(1, db.Deelnemers.Count());
        }
    }
}
