using Microsoft.AspNetCore.Mvc;
using Xunit;
using Avond4Daagse.Controllers;
using Avond4_DaagseGroep3.Controllers;
using Avond4DaagseEfCore.Models;
using System.Security.Claims;
using Avond4DaagseEfCore.Data;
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
public async Task ContactController_VerstuurEnBeantwoord_WerktCorrect()
{
    using var db = TestHelpers.MaakInMemoryDb();

    db.Evenementen.Add(new Evenement
    {
        Id = 1,
        Naam = "Avond4Daagse 2026",
        Locatie = "Den Haag"
    });

    var gebruiker = new Gebruiker
    {
        Id = 10,
        Naam = "Piet",
        Email = "piet@test.nl",
        Rol = "Deelnemer",
        WachtwoordHash = "test"
    };

    db.Gebruikers.Add(gebruiker);
    await db.SaveChangesAsync();

    var controller = new ContactController(db);

    // 1. Ingelogde deelnemer verstuurt vraag
    TestHelpers.StelGebruikerIn(controller, gebruikerId: 10, rol: "Deelnemer");

    ((ClaimsIdentity)controller.User.Identity!)
        .AddClaim(new Claim(ClaimTypes.Email, gebruiker.Email));

    var vraag = new ContactVraag
    {
        EvenementId = 1,
        Naam = "Piet",
        Email = "piet@test.nl",
        Bericht = "Hoe laat starten we?"
    };

    var postResult = await controller.Verstuur(vraag);

    Assert.IsType<OkResult>(postResult);

    var opgeslagenVraag = db.ContactVragen.Single();

    Assert.Equal(gebruiker.Id, opgeslagenVraag.GebruikerId);
    Assert.Equal(1, opgeslagenVraag.EvenementId);

    // 2. Beheerder beantwoordt vraag
    TestHelpers.StelGebruikerIn(controller, gebruikerId: 5, rol: "Beheerder");

    var putResult = await controller.BeantwoordContactVraag(
        opgeslagenVraag.Id, "Om 18:00 uur!");

    Assert.IsType<OkResult>(putResult);
    Assert.Equal("Beantwoord", opgeslagenVraag.Status);
    Assert.Equal("Om 18:00 uur!", opgeslagenVraag.Antwoord);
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

    var gebruiker = new Gebruiker
    {
        Id = 10,
        Naam = "Piet",
        Email = "piet@test.nl",
        Rol = "Deelnemer",
        WachtwoordHash = "test"
    };

    db.Gebruikers.Add(gebruiker);
    await db.SaveChangesAsync();

    var controller = new ContactController(db);

    TestHelpers.StelGebruikerIn(controller, gebruikerId: 10, rol: "Deelnemer");

    ((ClaimsIdentity)controller.User.Identity!)
        .AddClaim(new Claim(ClaimTypes.Email, gebruiker.Email));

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
    Assert.Equal(gebruiker.Id, opgeslagenVraag.GebruikerId);
    Assert.Equal("Nieuw", opgeslagenVraag.Status);
    Assert.Equal("Piet", opgeslagenVraag.Naam);
    Assert.Equal("piet@test.nl", opgeslagenVraag.Email);
    Assert.Equal("Waar is de start?", opgeslagenVraag.Bericht);
    Assert.Null(opgeslagenVraag.Antwoord);
}


[Fact]
public async Task ContactController_Verstuur_WeigertNietIngelogdeGebruiker()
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

    TestHelpers.StelGebruikerIn(controller, gebruikerId: null);

    var vraag = new ContactVraag
    {
        EvenementId = 1,
        Naam = "Piet",
        Email = "piet@test.nl",
        Bericht = "Hoe laat starten we?"
    };

    var result = await controller.Verstuur(vraag);

    Assert.IsType<UnauthorizedResult>(result);
Assert.Empty(db.ContactVragen);
}
    }
}
