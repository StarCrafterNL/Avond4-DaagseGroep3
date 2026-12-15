using Microsoft.AspNetCore.Mvc;
using Xunit;
using Avond4Daagse.Controllers;
using Avond4DaagseEfCore.Models;
using Avond4DaagseEfCore.Data;

namespace Avond4Daagse.Tests
{
    public class BetalingenControllerTests
    {
        private static async Task<Inschrijving> MaakTestInschrijving(
            Avond4DaagseEfCore.Data.AppDbContext db)
        {
            var deelnemer = new Deelnemer
            {
                Id = 1,
                Naam = "Jan Jansen",
                Email = "jan@test.nl"
            };

            var evenement = new Evenement
            {
                Id = 1,
                Naam = "Test evenement",
                Organisatie = "Test organisatie",
                Locatie = "Den Haag",
                StartDatum = DateTime.UtcNow.AddDays(10),
                EindDatum = DateTime.UtcNow.AddDays(13)
            };

            var afstand = new EvenementAfstand
            {
                Id = 1,
                EvenementId = 1,
                Evenement = evenement,
                AfstandKm = 5,
                Prijs = 13.00m,
                Starttijd = new TimeSpan(18, 0, 0)
            };

            var inschrijving = new Inschrijving
            {
                Id = 1,
                DeelnemerId = 1,
                EvenementAfstandId = 1,
                EvenementId = 1,
                DeelnemerEmail = "jan@test.nl",
                Status = "Openstaand"
            };

            db.Deelnemers.Add(deelnemer);
            db.Evenementen.Add(evenement);
            db.EvenementAfstanden.Add(afstand);
            db.Inschrijvingen.Add(inschrijving);

            await db.SaveChangesAsync();

            return inschrijving;
        }

        [Fact]
        public async Task MaakBetaling_MaaktOpenstaandeBetalingAan()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestInschrijving(db);

            var controller = new BetalingenController(db);

            var result = await controller.MaakBetaling(new BetalingInput
            {
                InschrijvingId = 1,
                Bedrag = 13.00m
            });

            Assert.IsType<OkObjectResult>(result);

            var betaling = Assert.Single(db.Betalingen);

            Assert.Equal(1, betaling.InschrijvingId);
            Assert.Equal(13.00m, betaling.Bedrag);
            Assert.Equal("Openstaand", betaling.Status);
        }

        [Fact]
        public async Task MaakBetaling_MaaktGeenDubbeleBetalingAan()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestInschrijving(db);

            var controller = new BetalingenController(db);

            var input = new BetalingInput
            {
                InschrijvingId = 1,
                Bedrag = 13.00m
            };

            await controller.MaakBetaling(input);
            await controller.MaakBetaling(input);

            Assert.Equal(1, db.Betalingen.Count());
        }

        [Fact]
        public async Task UpdateStatus_Betaald_WijzigtBetalingEnInschrijving()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestInschrijving(db);

            var betaling = new Betaling
            {
                Id = 1,
                InschrijvingId = 1,
                Bedrag = 13.00m,
                Status = "Openstaand",
                TransactieDatum = DateTime.UtcNow
            };

            db.Betalingen.Add(betaling);
            await db.SaveChangesAsync();

            var controller = new BetalingenController(db);

            var result = await controller.UpdateStatus(
                1,
                new BetalingStatusInput
                {
                    Status = "Betaald"
                });

            Assert.IsType<OkObjectResult>(result);

            Assert.Equal("Betaald", betaling.Status);

            var inschrijving = db.Inschrijvingen.Single();
            Assert.Equal("Betaald", inschrijving.Status);
        }

        [Theory]
        [InlineData("Mislukt")]
        [InlineData("Geannuleerd")]
        public async Task UpdateStatus_SynchroniseertNietGeslaagdeStatusMetInschrijving(
            string status)
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestInschrijving(db);

            var betaling = new Betaling
            {
                Id = 1,
                InschrijvingId = 1,
                Bedrag = 13.00m,
                Status = "Openstaand",
                TransactieDatum = DateTime.UtcNow
            };

            db.Betalingen.Add(betaling);
            await db.SaveChangesAsync();

            var controller = new BetalingenController(db);

            var result = await controller.UpdateStatus(
                1,
                new BetalingStatusInput
                {
                    Status = status
                });

            Assert.IsType<OkObjectResult>(result);

            Assert.Equal(status, betaling.Status);

            var inschrijving = db.Inschrijvingen.Single();
            Assert.Equal(status, inschrijving.Status);
        }
    }
}