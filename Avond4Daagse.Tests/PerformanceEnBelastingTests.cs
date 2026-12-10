using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Xunit.Abstractions;
using Avond4Daagse.Controllers;
using Avond4DaagseEfCore.Controllers;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;

namespace Avond4Daagse.Tests
{
    public class PerformanceEnBelastingTests
    {
        private readonly ITestOutputHelper _output;

        public PerformanceEnBelastingTests(ITestOutputHelper output)
        {
            _output = output;
        }

        // Acceptatiecriterium 2: Gelijktijdige verzoeken verwerken zonder vastlopen
        [Fact]
        public async Task Inschrijven_VerwerktVeelGelijktijdigeVerzoeken_ZonderVastlopen()
        {
            string dbNaam = Guid.NewGuid().ToString();
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: dbNaam)
                .Options;

            using (var setupDb = new AppDbContext(options))
            {
                var evenement = new Evenement
                {
                    Id = 1,
                    Naam = "Avond4Daagse Piekbelasting 2026",
                    Organisatie = "Stichting Avond4Daagse",
                    Locatie = "Den Haag",
                    StartDatum = DateTime.UtcNow.AddDays(10),
                    EindDatum = DateTime.UtcNow.AddDays(13),
                    InschrijvingOpen = DateTime.UtcNow.AddDays(-5),
                    InschrijvingSluit = DateTime.UtcNow.AddDays(5),
                    IsGepubliceerd = true
                };
                setupDb.Evenementen.Add(evenement);
                setupDb.EvenementAfstanden.Add(new EvenementAfstand
                {
                    Id = 1,
                    EvenementId = 1,
                    Evenement = evenement,
                    AfstandKm = 5,
                    Prijs = 7.50m,
                    Starttijd = new TimeSpan(18, 0, 0)
                });
                await setupDb.SaveChangesAsync();
            }

            // Simuleer 50 deelnemers die tegelijk inschrijven
            int aantalGelijktijdigeGebruikers = 50;
            var stopwatch = Stopwatch.StartNew();

            var taken = Enumerable.Range(1, aantalGelijktijdigeGebruikers).Select(async i =>
            {
                using var requestDb = new AppDbContext(options);
                var controller = new InschrijvingenController(requestDb);

                return await controller.Inschrijven(new InschrijvingInput
                {
                    EvenementId = 1,
                    EvenementAfstandId = 1,
                    Naam = $"Deelnemer {i}",
                    Email = $"deelnemer{i}@piektest.nl",
                    AantalKeerMeegelopen = 1
                });
            });

            var resultaten = await Task.WhenAll(taken);
            stopwatch.Stop();

            _output.WriteLine($"50 gelijktijdige inschrijvingen verwerkt in: {stopwatch.ElapsedMilliseconds} ms");

            Assert.All(resultaten, r => Assert.IsType<OkObjectResult>(r));
            Assert.True(stopwatch.ElapsedMilliseconds < 2000, $"Te traag: duurde {stopwatch.ElapsedMilliseconds} ms");

            using var controleDb = new AppDbContext(options);
            Assert.Equal(aantalGelijktijdigeGebruikers, await controleDb.Inschrijvingen.CountAsync());
        }

        // Acceptatiecriterium 3: Responstijden blijven stabiel bij een toenemend aantal opgeslagen inschrijvingen
        [Fact]
        public async Task BackendResponstijd_BlijftStabielOnder2Seconden_Bij2500OpgeslagenInschrijvingen()
        {
            using var db = TestHelpers.MaakInMemoryDb();

            var evenement = new Evenement
            {
                Id = 1,
                Naam = "Grote Avond4Daagse 2026",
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

            for (int i = 1; i <= 2500; i++)
            {
                db.Deelnemers.Add(new Deelnemer
                {
                    Id = i,
                    Naam = $"Bestaande Loper {i}",
                    Email = $"loper{i}@avond4daagse.nl",
                    AfstandKm = 5,
                    AantalKeerMeegelopen = 1,
                    InschrijfDatum = DateTime.UtcNow
                });
                db.Inschrijvingen.Add(new Inschrijving
                {
                    Id = i,
                    DeelnemerId = i,
                    EvenementAfstandId = 1,
                    InschrijfDatum = DateTime.UtcNow,
                    Status = "Betaald"
                });
            }
            await db.SaveChangesAsync();

            var inschrijfController = new InschrijvingenController(db);
            var swInschrijven = Stopwatch.StartNew();
            var nieuwResult = await inschrijfController.Inschrijven(new InschrijvingInput
            {
                EvenementId = 1,
                EvenementAfstandId = 1,
                Naam = "Loper 2501",
                Email = "loper2501@avond4daagse.nl",
                AantalKeerMeegelopen = 2
            });
            swInschrijven.Stop();

            TestHelpers.StelGebruikerIn(inschrijfController, gebruikerId: 1, rol: "Beheerder");
            var swOphalen = Stopwatch.StartNew();
            var lijstResult = await inschrijfController.GetInschrijvingenVoorEvenement(1);
            swOphalen.Stop();

            _output.WriteLine($"Nieuwe inschrijving bij 2.500 records: {swInschrijven.ElapsedMilliseconds} ms");
            _output.WriteLine($"Ophalen van 2.501 inschrijvingen: {swOphalen.ElapsedMilliseconds} ms");

            Assert.IsType<OkObjectResult>(nieuwResult);
            Assert.IsType<OkObjectResult>(lijstResult);
            Assert.True(swInschrijven.ElapsedMilliseconds < 2000, $"Inschrijven te traag: {swInschrijven.ElapsedMilliseconds} ms");
            Assert.True(swOphalen.ElapsedMilliseconds < 2000, $"Ophalen te traag: {swOphalen.ElapsedMilliseconds} ms");
        }

        // Acceptatiecriterium 1: Publieke pagina-data laadt ruim binnen 2,0 seconden
        [Fact]
        public async Task PubliekeEvenementenEnRoutes_LadenBinnen2Seconden()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            db.Evenementen.Add(new Evenement
            {
                Id = 1,
                Naam = "Avond4Daagse Den Haag",
                Locatie = "Den Haag",
                IsGepubliceerd = true,
                StartDatum = DateTime.Today
            });
            await db.SaveChangesAsync();

            var evController = new EvenementenController(db);
            var beheerController = new BeheerController(db);

            var sw = Stopwatch.StartNew();
            var evResult = await evController.GetPubliekeEvenementen();
            var routeResult = await beheerController.GetDeelnemerRoutesApi();
            sw.Stop();

            _output.WriteLine($"Startpagina API-calls geladen in: {sw.ElapsedMilliseconds} ms");

            Assert.IsType<OkObjectResult>(evResult);
            Assert.IsType<OkObjectResult>(routeResult);
            Assert.True(sw.ElapsedMilliseconds < 2000, $"Paginadata laadt te traag: {sw.ElapsedMilliseconds} ms");
        }
    }
}