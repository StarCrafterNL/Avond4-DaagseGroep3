using Microsoft.AspNetCore.Mvc;
using Xunit;
using Avond4Daagse.Controllers;
using Avond4Daagse.Models;
using Avond4DaagseEfCore.Models;

namespace Avond4Daagse.Tests
{
    public class ProfielControllerTests
    {
        [Fact]
        public async Task GetMijnProfiel_GeeftUnauthorized_AlsNietIngelogd() // test voor de situatie dat een gebruiker die niet is ingelogd probeert zijn profielgegevens op te vragen, en dat dit wordt geblokkeerd met een 401 Unauthorized status
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var controller = new ProfielController(db);
            TestHelpers.StelGebruikerIn(controller, gebruikerId: null);

            var result = await controller.GetMijnProfiel();

            Assert.IsType<UnauthorizedObjectResult>(result);
        }

        [Fact]
        public async Task SchrijfInVoorEvenement_WeigertBeheerdersrolBijZelfInschrijving() // test voor de situatie dat een gebruiker probeert zichzelf in te schrijven voor een evenement met de rol "Beheerder", wat niet is toegestaan
        {
            using var db = TestHelpers.MaakInMemoryDb();
            db.Evenementen.Add(new Evenement { Id = 1, Naam = "Avond4Daagse 2026" });
            await db.SaveChangesAsync();

            var controller = new ProfielController(db);
            TestHelpers.StelGebruikerIn(controller, gebruikerId: 10, rol: "Deelnemer");

            var result = await controller.SchrijfInVoorEvenement(new ProfielInschrijfDto
            {
                EvenementId = 1,
                Rol = "Routebeheerder"
            });

            Assert.IsType<BadRequestObjectResult>(result);
        }

        [Fact]
        public async Task SchrijfInVoorEvenement_SlaatGeldigeDeelnameOp_EnBlokkeertDubbele() // test voor de situatie dat een gebruiker zich inschrijft voor een evenement met een geldige rol, en dat een tweede poging om dezelfde gebruiker in te schrijven voor hetzelfde evenement wordt geblokkeerd
        {
            using var db = TestHelpers.MaakInMemoryDb();
            db.Evenementen.Add(new Evenement { Id = 1, Naam = "Avond4Daagse 2026" });
            await db.SaveChangesAsync();

            var controller = new ProfielController(db);
            TestHelpers.StelGebruikerIn(controller, gebruikerId: 10, rol: "Deelnemer");

            var dto = new ProfielInschrijfDto { EvenementId = 1, Rol = "Vrijwilliger" };

            var eerste = await controller.SchrijfInVoorEvenement(dto);
            Assert.IsType<OkObjectResult>(eerste);
            Assert.Single(db.EvenementGebruikers);

            var tweede = await controller.SchrijfInVoorEvenement(dto);
            Assert.IsType<BadRequestObjectResult>(tweede);
        }

        [Fact]
        public async Task SchrijfUitVanEvenement_KanGeenKoppelingVanAndereGebruikerVerwijderen() // test voor de situatie dat een gebruiker probeert zich uit te schrijven van een evenement waar hij niet aan gekoppeld is, en dat dit wordt geblokkeerd
        {
            using var db = TestHelpers.MaakInMemoryDb();
            db.EvenementGebruikers.Add(new EvenementGebruiker
            {
                Id = 1,
                EvenementId = 1,
                GebruikerId = 99, // Andere gebruiker
                Rol = "Deelnemer"
            });
            await db.SaveChangesAsync();

            var controller = new ProfielController(db);
            TestHelpers.StelGebruikerIn(controller, gebruikerId: 10, rol: "Deelnemer");

            var result = await controller.SchrijfUitVanEvenement(1);

            Assert.IsType<NotFoundObjectResult>(result);
            Assert.Single(db.EvenementGebruikers); // Koppeling blijft bestaan
        }
    }
}