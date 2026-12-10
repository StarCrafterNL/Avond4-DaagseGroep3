using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Xunit;
using Avond4Daagse.Controllers;
using Avond4DaagseEfCore.Models;
using Route = Avond4DaagseEfCore.Models.Route;

namespace Avond4Daagse.Tests
{
    public class BeheerControllerTests
    {
        private BeheerController MaakBeheerController(Avond4DaagseEfCore.Data.AppDbContext db, string rol = "Beheerder")
        {
            var controller = new BeheerController(db);
            TestHelpers.StelGebruikerIn(controller, gebruikerId: 1, rol: rol);

            // TempData initialiseren voor MVC-acties
            controller.TempData = new TempDataDictionary(
                controller.HttpContext,
                new NepTempDataProvider());

            return controller;
        }

        [Fact]
        public async Task GetDeelnemerRoutesApi_ToontAlleenGekoppeldeNietGearchiveerdeRoutes() // test voor de situatie dat er routes zijn die gekoppeld zijn aan een evenement en routes die niet gekoppeld zijn, en dat alleen de gekoppelde en niet gearchiveerde routes worden weergegeven
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var evenement = new Evenement { Id = 1, Naam = "Avond4Daagse 2026" };
            var dag = new EvenementDag { Id = 1, EvenementId = 1, Evenement = evenement, DagNummer = 1, Datum = DateTime.Today };

            db.Routes.AddRange(
                new Route
                {
                    Id = 1,
                    Titel = "5 km Actieve Route",
                    AfstandKm = 5,
                    StartTijd = new TimeOnly(18, 0),
                    EvenementDagen = new List<EvenementDag> { dag }
                },
                new Route
                {
                    Id = 2,
                    Titel = "10 km Ongekoppelde Route",
                    AfstandKm = 10,
                    StartTijd = new TimeOnly(18, 0)
                },
                new Route
                {
                    Id = 3,
                    Titel = "15 km Gearchiveerde Route",
                    AfstandKm = 15,
                    StartTijd = new TimeOnly(17, 30),
                    GearchiveerdOp = DateTime.UtcNow,
                    EvenementDagen = new List<EvenementDag> { dag }
                }
            );
            await db.SaveChangesAsync();

            var controller = MaakBeheerController(db);

            var result = await controller.GetDeelnemerRoutesApi();

            var okResult = Assert.IsType<OkObjectResult>(result);
            string json = JsonSerializer.Serialize(okResult.Value);

            Assert.Contains("5 km Actieve Route", json);
            Assert.DoesNotContain("10 km Ongekoppelde Route", json);
            Assert.DoesNotContain("15 km Gearchiveerde Route", json);
        }

        [Fact]
        public async Task Scholen_MaaktSchoolAccountAan_EnBlokkeertDubbelEmail() // test voor de situatie dat een schoolaccount wordt aangemaakt en dat een tweede poging met hetzelfde e-mailadres wordt geblokkeerd
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var controller = MaakBeheerController(db, rol: "Beheerder");

            // 1. Geldig schoolaccount aanmaken
            var redirect = await controller.Scholen("De Regenboog", "Mevr. Jansen", "school@regenboog.nl", "Welkom123!");
            Assert.IsType<RedirectToActionResult>(redirect);

            var aangemaakt = db.Gebruikers.FirstOrDefault(g => g.Email == "school@regenboog.nl");
            Assert.NotNull(aangemaakt);
            Assert.Equal("Scholen", aangemaakt!.Rol);
            Assert.NotEqual("Welkom123!", aangemaakt.WachtwoordHash); // Wachtwoord moet gehasht zijn

            // 2. Zelfde e-mailadres nogmaals proberen
            await controller.Scholen("De Regenboog", "Mevr. Jansen", "school@regenboog.nl", "Welkom123!");
            Assert.Equal(1, db.Gebruikers.Count());
            Assert.True(controller.TempData.ContainsKey("Fout"));
        }

        private class NepTempDataProvider : ITempDataProvider
        {
            public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
            public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
        }
    }
}