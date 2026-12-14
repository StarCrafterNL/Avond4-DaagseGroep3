using Microsoft.AspNetCore.Mvc;
using Xunit;
using Avond4Daagse.Controllers;
using Avond4_DaagseGroep3.Controllers;
using Avond4DaagseEfCore.Models;

namespace Avond4Daagse.Tests
{
    public class AdminEnContactTests
    {
        [Fact]
        public async Task KoppelGebruikerAanEvenement_WeigertSysteemrolAdmin() // test voor de situatie dat een gebruiker met de systeemrol "Admin" wordt gekoppeld aan een evenement, wat niet is toegestaan
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var controller = new AdminController(db);
            TestHelpers.StelGebruikerIn(controller, gebruikerId: 5, rol: "Admin");

            var result = await controller.KoppelGebruikerAanEvenement(new AdminKoppelingDto
            {
                EvenementId = 1,
                GebruikerId = 2,
                Rol = "Admin"
            });

            Assert.IsType<BadRequestObjectResult>(result);
        }

        [Fact]
        public async Task ContactController_VerstuurEnBeantwoord_WerktCorrect() // test voor de situatie dat een bezoeker een vraag verstuurt en een beheerder deze vraag beantwoordt
        {
            using var db = TestHelpers.MaakInMemoryDb();
            db.Evenementen.Add(new Evenement { Id = 1, Naam = "Avond4Daagse 2026", Locatie = "Den Haag" });
            await db.SaveChangesAsync();

            var controller = new ContactController(db);

            // 1. Bezoeker verstuurt vraag
            var vraag = new ContactVraag
            {
                EvenementId = 1,
                Naam = "Piet",
                Email = "piet@test.nl",
                Bericht = "Hoe laat starten we?"
            };
            var postResult = await controller.Verstuur(vraag);
            Assert.IsType<OkResult>(postResult);

            // 2. Beheerder beantwoordt vraag
            var opgeslagenVraag = db.ContactVragen.First();
            var putResult = await controller.BeantwoordContactVraag(opgeslagenVraag.Id, "Om 18:00 uur!");
            Assert.IsType<OkResult>(putResult);
            Assert.Equal("Beantwoord", db.ContactVragen.First().Status);
        }
    [Fact]
public async Task ContactController_Verstuur_SlaatVraagOpMetJuisteEvenementEnStatusNieuw()
{
    using var db = TestHelpers.MaakInMemoryDb();

    db.Evenementen.Add(new Evenement
    {
        Id = 1,
        Naam = "Avond4Daagse 2026",
        Locatie = "Den Haag"
    });

    await db.SaveChangesAsync();

    var controller = new ContactController(db);

    var vraag = new ContactVraag
    {
        EvenementId = 1,
        Naam = "Piet",
        Email = "piet@test.nl",
        Bericht = "Waar is de start?"
    };

    var result = await controller.Verstuur(vraag);

    Assert.IsType<OkResult>(result);

    var opgeslagenVraag = db.ContactVragen.Single();

    Assert.Equal(1, opgeslagenVraag.EvenementId);
    Assert.Equal("Nieuw", opgeslagenVraag.Status);
    Assert.Equal("Piet", opgeslagenVraag.Naam);
    Assert.Equal("Waar is de start?", opgeslagenVraag.Bericht);
}  
    }
}
