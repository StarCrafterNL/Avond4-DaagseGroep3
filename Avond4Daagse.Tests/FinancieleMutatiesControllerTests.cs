using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Avond4Daagse.Controllers;
using Avond4DaagseEfCore.Models;
using Avond4DaagseEfCore.Data;

namespace Avond4Daagse.Tests
{
    public class FinancieleMutatiesControllerTests
    {
        // Maak twee evenementen voor de tests
        private static async Task MaakTestEvenementen(AppDbContext db)
        {
            db.Evenementen.AddRange(
                new Evenement
                {
                    Id = 1,
                    Naam = "Avond4daagse Den Haag",
                    Organisatie = "Test organisatie",
                    Locatie = "Den Haag",
                    StartDatum = DateTime.UtcNow.AddDays(10),
                    EindDatum = DateTime.UtcNow.AddDays(13)
                },
                new Evenement
                {
                    Id = 2,
                    Naam = "Avond4daagse Leiden",
                    Organisatie = "Test organisatie",
                    Locatie = "Leiden",
                    StartDatum = DateTime.UtcNow.AddDays(20),
                    EindDatum = DateTime.UtcNow.AddDays(23)
                });

            await db.SaveChangesAsync();
        }

        // Maak een geldige financiële mutatie
        private static FinancieleMutatieInput MaakGeldigeMutatie()
        {
            return new FinancieleMutatieInput
            {
                Omschrijving = "Test sponsoring",
                Categorie = "Sponsoring",
                Type = "Inkomst",
                Bedrag = 250.00m,
                Datum = DateTime.Today
            };
        }

        // Test 1 - Inkomst toevoegen
        [Fact]
        public async Task VoegMutatieToe_SlaatInkomstOp()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestEvenementen(db);

            var controller = new FinancieleMutatiesController(db);

            var result = await controller.VoegMutatieToe(
                1, MaakGeldigeMutatie());

            Assert.IsType<OkObjectResult>(result);

            var mutatie = Assert.Single(db.FinancieleMutaties);

            Assert.Equal(1, mutatie.EvenementId);
            Assert.Equal("Test sponsoring", mutatie.Omschrijving);
            Assert.Equal("Sponsoring", mutatie.Categorie);
            Assert.Equal("Inkomst", mutatie.Type);
            Assert.Equal(250.00m, mutatie.Bedrag);
            Assert.Equal(DateTime.Today, mutatie.Datum);
        }

        // Test 2 - Uitgave toevoegen
        [Fact]
        public async Task VoegMutatieToe_SlaatUitgaveOp()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestEvenementen(db);

            var controller = new FinancieleMutatiesController(db);

            var input = new FinancieleMutatieInput
            {
                Omschrijving = "Test materiaal",
                Categorie = "Materiaal",
                Type = "Uitgave",
                Bedrag = 75.00m,
                Datum = DateTime.Today
            };

            var result = await controller.VoegMutatieToe(1, input);

            Assert.IsType<OkObjectResult>(result);

            var mutatie = Assert.Single(db.FinancieleMutaties);

            Assert.Equal(1, mutatie.EvenementId);
            Assert.Equal("Uitgave", mutatie.Type);
            Assert.Equal("Materiaal", mutatie.Categorie);
            Assert.Equal(75.00m, mutatie.Bedrag);
        }

        // Test 3 - Ongeldige bedragen weigeren
        [Theory]
        [InlineData("-50")]
        [InlineData("0")]
        [InlineData("10.123")]
        [InlineData("100000000")]
        public async Task VoegMutatieToe_WeigertOngeldigBedrag(
            string bedrag)
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestEvenementen(db);

            var controller = new FinancieleMutatiesController(db);

            var input = MaakGeldigeMutatie();

            input.Bedrag = decimal.Parse(
                bedrag,
                System.Globalization.CultureInfo.InvariantCulture);

            var result = await controller.VoegMutatieToe(1, input);

            Assert.IsType<BadRequestObjectResult>(result);
            Assert.Empty(db.FinancieleMutaties);
        }

        // Test 4 - Lege omschrijving weigeren
        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task VoegMutatieToe_WeigertLegeOmschrijving(
            string omschrijving)
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestEvenementen(db);

            var controller = new FinancieleMutatiesController(db);

            var input = MaakGeldigeMutatie();
            input.Omschrijving = omschrijving;

            var result = await controller.VoegMutatieToe(1, input);

            Assert.IsType<BadRequestObjectResult>(result);
            Assert.Empty(db.FinancieleMutaties);
        }

        // Test 5 - Ongeldig transactietype weigeren
        [Fact]
        public async Task VoegMutatieToe_WeigertOngeldigType()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestEvenementen(db);

            var controller = new FinancieleMutatiesController(db);

            var input = MaakGeldigeMutatie();
            input.Type = "Onbekend";

            var result = await controller.VoegMutatieToe(1, input);

            Assert.IsType<BadRequestObjectResult>(result);
            Assert.Empty(db.FinancieleMutaties);
        }

        // Test 6 - Ongeldige categorie weigeren
        [Theory]
        [InlineData("Onbekend")]
        [InlineData("Materiaal")]
        [InlineData("Inschrijvingen")]
        public async Task VoegMutatieToe_WeigertOngeldigeCategorie(
            string categorie)
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestEvenementen(db);

            var controller = new FinancieleMutatiesController(db);

            var input = MaakGeldigeMutatie();
            input.Categorie = categorie;

            var result = await controller.VoegMutatieToe(1, input);

            Assert.IsType<BadRequestObjectResult>(result);
            Assert.Empty(db.FinancieleMutaties);
        }

        // Test 7 - Ontbrekende datum weigeren
        [Fact]
        public async Task VoegMutatieToe_WeigertOntbrekendeDatum()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestEvenementen(db);

            var controller = new FinancieleMutatiesController(db);

            var input = MaakGeldigeMutatie();
            input.Datum = null;

            var result = await controller.VoegMutatieToe(1, input);

            Assert.IsType<BadRequestObjectResult>(result);
            Assert.Empty(db.FinancieleMutaties);
        }

        // Test 8 - Onbekend evenement weigeren
        [Fact]
        public async Task VoegMutatieToe_OnbekendEvenement_GeeftNotFound()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestEvenementen(db);

            var controller = new FinancieleMutatiesController(db);

            var result = await controller.VoegMutatieToe(
                999, MaakGeldigeMutatie());

            Assert.IsType<NotFoundObjectResult>(result);
            Assert.Empty(db.FinancieleMutaties);
        }

        // Test 9 - Mutaties per evenement ophalen
        [Fact]
        public async Task GetMutaties_GeeftAlleenMutatiesVanGekozenEvenement()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestEvenementen(db);

            var controller = new FinancieleMutatiesController(db);

            await controller.VoegMutatieToe(1, MaakGeldigeMutatie());

            var andereMutatie = MaakGeldigeMutatie();
            andereMutatie.Omschrijving = "Sponsoring Leiden";
            andereMutatie.Bedrag = 500.00m;

            await controller.VoegMutatieToe(2, andereMutatie);

            var result = await controller.GetMutaties(1);

            var ok = Assert.IsType<OkObjectResult>(result);

            var json = System.Text.Json.JsonSerializer.Serialize(
                ok.Value);

            using var document =
                System.Text.Json.JsonDocument.Parse(json);

            var mutaties = document.RootElement;

            Assert.Equal(1, mutaties.GetArrayLength());
            Assert.Equal(1, mutaties[0].GetProperty("EvenementId").GetInt32());
            Assert.Equal(250.00m, mutaties[0].GetProperty("Bedrag").GetDecimal());
        }

        // Test 10 - Bestaande mutatie wijzigen
        [Fact]
        public async Task WijzigMutatie_PastBestaandeMutatieAan()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestEvenementen(db);

            var controller = new FinancieleMutatiesController(db);

            await controller.VoegMutatieToe(1, MaakGeldigeMutatie());

            var bestaandeMutatie =
                await db.FinancieleMutaties.SingleAsync();

            var id = bestaandeMutatie.Id;

            var input = MaakGeldigeMutatie();
            input.Bedrag = 300.00m;
            input.Omschrijving = "Gewijzigde sponsoring";

            var result = await controller.WijzigMutatie(1, id, input);

            Assert.IsType<OkObjectResult>(result);

            var mutatie = Assert.Single(db.FinancieleMutaties);

            Assert.Equal(id, mutatie.Id);
            Assert.Equal(300.00m, mutatie.Bedrag);
            Assert.Equal("Gewijzigde sponsoring", mutatie.Omschrijving);
        }

        // Test 11 - Mutatie via verkeerd evenement weigeren
        [Fact]
        public async Task WijzigMutatie_VerkeerdEvenement_GeeftNotFound()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestEvenementen(db);

            var controller = new FinancieleMutatiesController(db);

            await controller.VoegMutatieToe(1, MaakGeldigeMutatie());

            var mutatie = await db.FinancieleMutaties.SingleAsync();

            var input = MaakGeldigeMutatie();
            input.Bedrag = 999.00m;

            var result = await controller.WijzigMutatie(
                2, mutatie.Id, input);

            Assert.IsType<NotFoundObjectResult>(result);
            Assert.Equal(250.00m, mutatie.Bedrag);
            Assert.Equal(1, mutatie.EvenementId);
        }

        // Test 12 - Ongeldige wijziging weigeren
        [Fact]
        public async Task WijzigMutatie_WeigertNegatiefBedrag()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestEvenementen(db);

            var controller = new FinancieleMutatiesController(db);

            await controller.VoegMutatieToe(1, MaakGeldigeMutatie());

            var mutatie = await db.FinancieleMutaties.SingleAsync();

            var input = MaakGeldigeMutatie();
            input.Bedrag = -100.00m;

            var result = await controller.WijzigMutatie(
                1, mutatie.Id, input);

            Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal(250.00m, mutatie.Bedrag);
        }

        // Test 13 - Financieel saldo correct berekenen
        [Fact]
        public async Task GetFinancieelOverzicht_BerekentCorrectSaldo()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            await MaakTestEvenementen(db);

            var controller = new FinancieleMutatiesController(db);

            await controller.VoegMutatieToe(1, MaakGeldigeMutatie());

            await controller.VoegMutatieToe(
                1,
                new FinancieleMutatieInput
                {
                    Omschrijving = "Test materiaal",
                    Categorie = "Materiaal",
                    Type = "Uitgave",
                    Bedrag = 75.00m,
                    Datum = DateTime.Today
                });

            // Inkomst van een ander evenement mag niet meetellen
            await controller.VoegMutatieToe(2, MaakGeldigeMutatie());

            var betalingenController = new BetalingenController(db);

            var result =
                await betalingenController.GetFinancieelOverzicht(1);

            var ok = Assert.IsType<OkObjectResult>(result);

            var json = System.Text.Json.JsonSerializer.Serialize(
                ok.Value);

            using var document =
                System.Text.Json.JsonDocument.Parse(json);

            var overzicht = document.RootElement;

            Assert.Equal(
                250.00m,
                overzicht.GetProperty("extraInkomsten").GetDecimal());

            Assert.Equal(
                250.00m,
                overzicht.GetProperty("totaleInkomsten").GetDecimal());

            Assert.Equal(
                75.00m,
                overzicht.GetProperty("totaleUitgaven").GetDecimal());

            Assert.Equal(
                175.00m,
                overzicht.GetProperty("saldo").GetDecimal());
        }
        // Test 14 - Betaalde inschrijvingen en financiële mutaties combineren
[Fact]
public async Task GetFinancieelOverzicht_CombineertInschrijvingenEnMutaties()
{
    using var db = TestHelpers.MaakInMemoryDb();
    await MaakTestEvenementen(db);

    db.Deelnemers.Add(new Deelnemer
    {
        Id = 1,
        Naam = "Test deelnemer",
        Email = "deelnemer@test.nl"
    });

    db.EvenementAfstanden.Add(new EvenementAfstand
    {
        Id = 1,
        EvenementId = 1,
        AfstandKm = 5,
        Prijs = 13.00m,
        Starttijd = new TimeSpan(18, 0, 0)
    });

    db.Inschrijvingen.Add(new Inschrijving
    {
        Id = 1,
        DeelnemerId = 1,
        EvenementAfstandId = 1,
        EvenementId = 1,
        DeelnemerEmail = "deelnemer@test.nl",
        Status = "Betaald"
    });

    db.Betalingen.Add(new Betaling
    {
        Id = 1,
        InschrijvingId = 1,
        Bedrag = 13.00m,
        Status = "Betaald",
        TransactieDatum = DateTime.UtcNow
    });

    await db.SaveChangesAsync();

    var controller = new FinancieleMutatiesController(db);

    await controller.VoegMutatieToe(1, MaakGeldigeMutatie());

    await controller.VoegMutatieToe(
        1,
        new FinancieleMutatieInput
        {
            Omschrijving = "Test materiaal",
            Categorie = "Materiaal",
            Type = "Uitgave",
            Bedrag = 75.00m,
            Datum = DateTime.Today
        });

    var betalingenController = new BetalingenController(db);

    var result =
        await betalingenController.GetFinancieelOverzicht(1);

    var ok = Assert.IsType<OkObjectResult>(result);

    var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);

    using var document =
        System.Text.Json.JsonDocument.Parse(json);

    var overzicht = document.RootElement;

    Assert.Equal(
        13.00m,
        overzicht.GetProperty("totaalOntvangen").GetDecimal());

    Assert.Equal(
        250.00m,
        overzicht.GetProperty("extraInkomsten").GetDecimal());

    Assert.Equal(
        263.00m,
        overzicht.GetProperty("totaleInkomsten").GetDecimal());

    Assert.Equal(
        75.00m,
        overzicht.GetProperty("totaleUitgaven").GetDecimal());

    Assert.Equal(
        188.00m,
        overzicht.GetProperty("saldo").GetDecimal());
}
    }
}