using Microsoft.AspNetCore.Mvc;
using Xunit;
using Avond4Daagse.Controllers;
using Avond4DaagseEfCore.Models;
using Route = Avond4DaagseEfCore.Models.Route;

namespace Avond4Daagse.Tests
{
    public class EvenementenEnRoutesTests
    {
        [Fact]
        public async Task GetPubliekeEvenementen_GeeftAlleenGepubliceerdeEvenementenTerug() // test voor de situatie dat er zowel gepubliceerde als concept-evenementen in de database staan, en dat alleen de gepubliceerde evenementen worden teruggegeven
        {
            using var db = TestHelpers.MaakInMemoryDb();
            db.Evenementen.AddRange(
                new Evenement { Id = 1, Naam = "Zichtbaar Evenement", Locatie = "Den Haag", IsGepubliceerd = true, StartDatum = DateTime.Today },
                new Evenement { Id = 2, Naam = "Concept Evenement", Locatie = "Den Haag", IsGepubliceerd = false, StartDatum = DateTime.Today }
            );
            await db.SaveChangesAsync();

            var controller = new EvenementenController(db);

            var result = await controller.GetPubliekeEvenementen();

            var okResult = Assert.IsType<OkObjectResult>(result);
            string json = System.Text.Json.JsonSerializer.Serialize(okResult.Value);

            Assert.Contains("Zichtbaar Evenement", json);
            Assert.DoesNotContain("Concept Evenement", json);
        }

        [Fact]
        public async Task DeleteRoute_GeeftConflict_AlsRouteBijAfgelopenDagHoort() // test voor de situatie dat een route wordt verwijderd die gekoppeld is aan een evenementdag die al is afgelopen
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var gisteren = new EvenementDag { Id = 1, EvenementId = 1, DagNummer = 1, Datum = DateTime.Today.AddDays(-1) };
            var route = new Route
            {
                Id = 1,
                Titel = "5 km Historische Route",
                AfstandKm = 5,
                StartTijd = new TimeOnly(18, 0),
                EvenementDagen = new List<EvenementDag> { gisteren }
            };
            db.EvenementDagen.Add(gisteren);
            db.Routes.Add(route);
            await db.SaveChangesAsync();

            var controller = new RouteBeheerController(db, new TestHelpers.NepWebHostEnvironment());
            TestHelpers.StelGebruikerIn(controller, gebruikerId: 3, rol: "Routebeheerder");

            var result = await controller.DeleteRoute(1);

            Assert.IsType<ConflictObjectResult>(result);
        }
    }
}