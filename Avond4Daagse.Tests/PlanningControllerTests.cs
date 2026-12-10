using Microsoft.AspNetCore.Mvc;
using Xunit;
using Avond4Daagse.Controllers;
using Avond4Daagse.Models;
using Avond4DaagseEfCore.Models;

namespace Avond4Daagse.Tests
{
    public class PlanningControllerTests
    {
        [Fact]
        public async Task PlanVerkeersregelaarIn_Geeft403_AlsGebruikerGeenRoutebeheerderIs() // test voor de situatie dat een gebruiker die geen routebeheerder is probeert een verkeersregelaar in te plannen, en dat dit wordt geblokkeerd met een 403 Forbidden status
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var controller = new PlanningController(db, new TestHelpers.NepWebHostEnvironment());
            TestHelpers.StelGebruikerIn(controller, gebruikerId: 1, rol: "Vrijwilliger", actiefEvenementId: 1);

            var result = await controller.PlanVerkeersregelaarIn(new InplanningAanmakenDto
            {
                GebruikerId = 10,
                RoutepostId = 1,
                TijdvakId = 1
            });

            var statusResult = Assert.IsType<ObjectResult>(result);
            Assert.Equal(403, statusResult.StatusCode);
        }

        [Fact]
        public async Task PlanVerkeersregelaarIn_BlokkeertVrijwilligerZonderGoedgekeurdCertificaat() // test voor de situatie dat een vrijwilliger zonder goedgekeurd verkeersregelaarcertificaat wordt ingepland, en dat dit wordt geblokkeerd
        {
            using var db = TestHelpers.MaakInMemoryDb();
            db.Evenementen.Add(new Evenement { Id = 1, Naam = "Avond4Daagse 2026" });
            db.EvenementGebruikers.Add(new EvenementGebruiker { EvenementId = 1, GebruikerId = 3, Rol = "Routebeheerder" });
            db.EvenementGebruikers.Add(new EvenementGebruiker { EvenementId = 1, GebruikerId = 10, Rol = "Vrijwilliger" });
            db.Routeposten.Add(new Routepost { Id = 1, EvenementId = 1, Naam = "Post 1" });
            db.Tijdvakken.Add(new Tijdvak { Id = 1, EvenementId = 1, DagNaam = "Dag 1", Tijdslot = "18:00 - 20:00" });
            await db.SaveChangesAsync();

            var controller = new PlanningController(db, new TestHelpers.NepWebHostEnvironment());
            TestHelpers.StelGebruikerIn(controller, gebruikerId: 3, rol: "Routebeheerder", actiefEvenementId: 1);

            var result = await controller.PlanVerkeersregelaarIn(new InplanningAanmakenDto
            {
                GebruikerId = 10,
                RoutepostId = 1,
                TijdvakId = 1
            });

            Assert.IsType<BadRequestObjectResult>(result);
        }

        [Fact]
        public async Task PlanVerkeersregelaarIn_BlokkeertDubbeleBoekingOpZelfdeTijdvak() // test voor de situatie dat een vrijwilliger al is ingepland op een bepaald tijdvak en dat een tweede poging om dezelfde vrijwilliger op hetzelfde tijdvak in te plannen wordt geblokkeerd
        {
            using var db = TestHelpers.MaakInMemoryDb();
            db.Evenementen.Add(new Evenement { Id = 1, Naam = "Avond4Daagse 2026" });
            db.EvenementGebruikers.Add(new EvenementGebruiker { EvenementId = 1, GebruikerId = 3, Rol = "Routebeheerder" });
            db.EvenementGebruikers.Add(new EvenementGebruiker { EvenementId = 1, GebruikerId = 10, Rol = "Vrijwilliger" });
            db.Routeposten.AddRange(
                new Routepost { Id = 1, EvenementId = 1, Naam = "Post 1" },
                new Routepost { Id = 2, EvenementId = 1, Naam = "Post 2" }
            );
            db.Tijdvakken.Add(new Tijdvak { Id = 1, EvenementId = 1, DagNaam = "Dag 1", Tijdslot = "18:00 - 20:00" });
            db.VerkeersregelaarCertificaten.Add(new VerkeersregelaarCertificaat
            {
                Id = 1,
                EvenementId = 1,
                GebruikerId = 10,
                Status = "Goedgekeurd",
                OrigineleBestandsnaam = "cert.pdf",
                OpgeslagenBestandspad = "cert.pdf"
            });
            db.VerkeersregelaarInplanningen.Add(new VerkeersregelaarInplanning
            {
                Id = 1,
                GebruikerId = 10,
                RoutepostId = 1,
                TijdvakId = 1
            });
            await db.SaveChangesAsync();

            var controller = new PlanningController(db, new TestHelpers.NepWebHostEnvironment());
            TestHelpers.StelGebruikerIn(controller, gebruikerId: 3, rol: "Routebeheerder", actiefEvenementId: 1);

            // Probeer dezelfde vrijwilliger op hetzelfde tijdvak op Post 2 in te plannen
            var result = await controller.PlanVerkeersregelaarIn(new InplanningAanmakenDto
            {
                GebruikerId = 10,
                RoutepostId = 2,
                TijdvakId = 1
            });

            Assert.IsType<BadRequestObjectResult>(result);
        }
    }
}