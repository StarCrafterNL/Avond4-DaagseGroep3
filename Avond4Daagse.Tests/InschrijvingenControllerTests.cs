using Microsoft.AspNetCore.Mvc;
using Xunit;
using Avond4DaagseEfCore.Controllers;
using Avond4DaagseEfCore.Models;

namespace Avond4Daagse.Tests
{
    public class InschrijvingenControllerTests
    {
        [Fact]
        public async Task Inschrijven_SlaatDeelnemerEnInschrijvingOp_BijGeldigeGegevens() // test voor de situatie dat een deelnemer zich inschrijft voor een evenement met geldige gegevens, en dat de inschrijving correct wordt opgeslagen in de database
        {
            using var db = TestHelpers.MaakInMemoryDb();
            db.Evenementen.Add(new Evenement
            {
                Id = 1,
                Naam = "Avond4Daagse 2026",
                Locatie = "Den Haag",
                StartDatum = DateTime.Today.AddDays(10),
                EindDatum = DateTime.Today.AddDays(13),
                InschrijvingOpen = DateTime.Now.AddDays(-1),
                InschrijvingSluit = DateTime.Now.AddDays(5)
            });
            db.EvenementAfstanden.Add(new EvenementAfstand
            {
                Id = 1,
                EvenementId = 1,
                AfstandKm = 5,
                Prijs = 7.50m,
                Starttijd = new TimeSpan(18, 0, 0)
            });
            await db.SaveChangesAsync();

            var controller = new InschrijvingenController(db);

            var result = await controller.Inschrijven(new InschrijvingInput
            {
                EvenementId = 1,
                EvenementAfstandId = 1,
                Naam = "Jan Jansen",
                Email = "jan@voorbeeld.nl"
            });

            Assert.IsType<OkObjectResult>(result);
            Assert.Equal(1, db.Inschrijvingen.Count());
        }

        [Fact]
        public async Task Inschrijven_BlokkeertDubbeleInschrijvingVoorZelfdeEvenement() // test voor de situatie dat een deelnemer probeert zich twee keer in te schrijven voor hetzelfde evenement
        {
            using var db = TestHelpers.MaakInMemoryDb();
            db.Evenementen.Add(new Evenement { Id = 1, Naam = "Avond4Daagse 2026", Locatie = "Den Haag" });
            db.EvenementAfstanden.Add(new EvenementAfstand { Id = 1, EvenementId = 1, AfstandKm = 5, Prijs = 7.50m });
            await db.SaveChangesAsync();

            var controller = new InschrijvingenController(db);
            var invoer = new InschrijvingInput
            {
                EvenementId = 1,
                EvenementAfstandId = 1,
                Naam = "Jan Jansen",
                Email = "jan@voorbeeld.nl"
            };

            await controller.Inschrijven(invoer);
            var tweedeResult = await controller.Inschrijven(invoer);

            Assert.IsType<BadRequestObjectResult>(tweedeResult);
        }
    }
}