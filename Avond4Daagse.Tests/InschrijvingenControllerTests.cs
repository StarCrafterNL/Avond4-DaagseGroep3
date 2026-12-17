using Microsoft.AspNetCore.Mvc;
using Xunit;
using Avond4DaagseEfCore.Controllers;
using Avond4DaagseEfCore.Models;
using Avond4DaagseEfCore.Data;
using System.Text.Json;

namespace Avond4Daagse.Tests
{
    public class InschrijvingenControllerTests
    {
        // Test voor een geldige individuele inschrijving.
        [Fact]
        public async Task Inschrijven_SlaatDeelnemerEnInschrijvingOp_BijGeldigeGegevens()
        {
            using var db = TestHelpers.MaakInMemoryDb();

            var evenement = new Evenement
            {
                Id = 1,
                Naam = "Avond4Daagse 2026",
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
            await db.SaveChangesAsync();

            var controller = new InschrijvingenController(db);

            var result = await controller.Inschrijven(new InschrijvingInput
            {
                EvenementId = 1,
                EvenementAfstandId = 1,
                Naam = "Jan Jansen",
                Email = "jan@voorbeeld.nl",
                AantalKeerMeegelopen = 1
            });

            Assert.IsType<OkObjectResult>(result);
            Assert.Equal(1, db.Inschrijvingen.Count());
        }

        // Test dat een openstaande inschrijving wordt hergebruikt
        // en een betaalde inschrijving niet opnieuw wordt aangemaakt.
        [Fact]
        public async Task Inschrijven_HergebruiktOpenstaandeInschrijving_EnBlokkeertBetaaldeInschrijving()
        {
            using var db = TestHelpers.MaakInMemoryDb();

            var evenement = new Evenement
            {
                Id = 1,
                Naam = "Avond4Daagse 2026",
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
            await db.SaveChangesAsync();

            var controller = new InschrijvingenController(db);

            var invoer = new InschrijvingInput
            {
                EvenementId = 1,
                EvenementAfstandId = 1,
                Naam = "Jan Jansen",
                Email = "jan@voorbeeld.nl",
                AantalKeerMeegelopen = 1
            };

            // Eerste inschrijving
            var eersteResult = await controller.Inschrijven(invoer);
            Assert.IsType<OkObjectResult>(eersteResult);

            var inschrijving = db.Inschrijvingen.Single();
            var oorspronkelijkeId = inschrijving.Id;

            // Openstaande inschrijving opnieuw gebruiken
            var tweedeResult = await controller.Inschrijven(invoer);
            var okResult = Assert.IsType<OkObjectResult>(tweedeResult);

            Assert.NotNull(okResult.Value);

            var teruggegevenId = okResult.Value.GetType()
                .GetProperty("inschrijvingId")!
                .GetValue(okResult.Value);

            Assert.Equal(
                oorspronkelijkeId,
                Assert.IsType<int>(teruggegevenId)
            );

            // Controleren dat er geen dubbele records zijn aangemaakt
            Assert.Equal(1, db.Inschrijvingen.Count());
            Assert.Equal(1, db.Deelnemers.Count());

            // Inschrijving markeren als betaald
            inschrijving.Status = "Betaald";
            await db.SaveChangesAsync();

            // Betaalde inschrijving mag niet opnieuw worden aangemaakt
            var derdeResult = await controller.Inschrijven(invoer);

            Assert.IsType<BadRequestObjectResult>(derdeResult);
            Assert.Equal(1, db.Inschrijvingen.Count());
            Assert.Equal(1, db.Deelnemers.Count());
        }

        // Testgegevens voor schoolinschrijvingen (US 7.4 / US 9.2)
        private static void VoegSchoolTestgegevensToe(AppDbContext db)
        {
            db.Gebruikers.AddRange(
                new Gebruiker
                {
                    Id = 1,
                    Naam = "School A",
                    Email = "schoola@test.nl",
                    Rol = "Scholen"
                },
                new Gebruiker
                {
                    Id = 2,
                    Naam = "Testbeheerder",
                    Email = "beheerder@test.nl",
                    Rol = "Beheerder"
                }
            );

            db.Evenementen.Add(new Evenement
            {
                Id = 1,
                Naam = "Testevenement",
                Organisatie = "Testorganisatie",
                Locatie = "Leiden",
                StartDatum = DateTime.Today.AddDays(10),
                EindDatum = DateTime.Today.AddDays(13),
                InschrijvingOpen = DateTime.Today.AddDays(-5),
                InschrijvingSluit = DateTime.Today.AddDays(5),
                IsGepubliceerd = true
            });

            db.EvenementAfstanden.Add(new EvenementAfstand
            {
                Id = 1,
                EvenementId = 1,
                AfstandKm = 5,
                Prijs = 7.50m,
                Starttijd = new TimeSpan(18, 0, 0)
            });

            db.SaveChanges();
        }

        private static InschrijvingInput MaakSchoolInvoer()
        {
            return new InschrijvingInput
            {
                EvenementId = 1,
                EvenementAfstandId = 1,
                Naam = "Testleerling",
                Email = "leerling@test.nl",
                ViaBasisschool = true,
                SchoolId = 1,
                Groep = 5,
                AantalKeerMeegelopen = 1
            };
        }

        // Een geldige schoolinschrijving wordt aan de juiste school gekoppeld.
        [Fact]
        public async Task Inschrijven_KoppeltLeerlingAanGeldigeSchool()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            VoegSchoolTestgegevensToe(db);

            var controller = new InschrijvingenController(db);
            var invoer = MaakSchoolInvoer();

            // De schoolnaam moet uit de database komen.
            invoer.Basisschool = "Onjuiste schoolnaam";

            var resultaat = await controller.Inschrijven(invoer);

            Assert.IsType<OkObjectResult>(resultaat);

            var inschrijving = Assert.Single(db.Inschrijvingen);
            var deelnemer = Assert.Single(db.Deelnemers);

            Assert.Equal(1, inschrijving.GebruikerId);
            Assert.Equal(deelnemer.Id, inschrijving.DeelnemerId);
            Assert.Equal("School A", deelnemer.Basisschool);
            Assert.Equal(5, deelnemer.Groep);
            Assert.Equal("Openstaand", inschrijving.Status);
        }

        // Een ontbrekend of ongeldig school-ID wordt geweigerd.
        [Theory]
        [InlineData(null)]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task Inschrijven_WeigertOntbrekendOfOngeldigSchoolId(
            int? schoolId)
        {
            using var db = TestHelpers.MaakInMemoryDb();
            VoegSchoolTestgegevensToe(db);

            var controller = new InschrijvingenController(db);
            var invoer = MaakSchoolInvoer();

            invoer.SchoolId = schoolId;

            var resultaat = await controller.Inschrijven(invoer);

            Assert.IsType<BadRequestObjectResult>(resultaat);
            Assert.Empty(db.Inschrijvingen);
            Assert.Empty(db.Deelnemers);
        }

        // Een onbekende school of gebruiker zonder schoolrol wordt geweigerd.
        [Theory]
        [InlineData(999)]
        [InlineData(2)]
        public async Task Inschrijven_WeigertOnbekendeOfOnjuisteSchool(
            int schoolId)
        {
            using var db = TestHelpers.MaakInMemoryDb();
            VoegSchoolTestgegevensToe(db);

            var controller = new InschrijvingenController(db);
            var invoer = MaakSchoolInvoer();

            invoer.SchoolId = schoolId;

            var resultaat = await controller.Inschrijven(invoer);

            Assert.IsType<BadRequestObjectResult>(resultaat);
            Assert.Empty(db.Inschrijvingen);
            Assert.Empty(db.Deelnemers);
        }

        // Alleen basisschoolgroepen 1 tot en met 8 zijn toegestaan.
        [Theory]
        [InlineData(0)]
        [InlineData(9)]
        public async Task Inschrijven_WeigertOngeldigeGroep(int groep)
        {
            using var db = TestHelpers.MaakInMemoryDb();
            VoegSchoolTestgegevensToe(db);

            var controller = new InschrijvingenController(db);
            var invoer = MaakSchoolInvoer();

            invoer.Groep = groep;

            var resultaat = await controller.Inschrijven(invoer);

            Assert.IsType<BadRequestObjectResult>(resultaat);
            Assert.Empty(db.Inschrijvingen);
            Assert.Empty(db.Deelnemers);
        }

        // Een individuele inschrijving heeft geen schoolkoppeling.
        [Fact]
        public async Task Inschrijven_Individueel_HeeftGeenSchoolkoppeling()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            VoegSchoolTestgegevensToe(db);

            var controller = new InschrijvingenController(db);
            var invoer = MaakSchoolInvoer();

            invoer.ViaBasisschool = false;

            var resultaat = await controller.Inschrijven(invoer);

            Assert.IsType<OkObjectResult>(resultaat);

            var inschrijving = Assert.Single(db.Inschrijvingen);
            var deelnemer = Assert.Single(db.Deelnemers);

            Assert.Null(inschrijving.GebruikerId);
            Assert.Null(deelnemer.Basisschool);
            Assert.Equal(0, deelnemer.Groep);
        }

        // De publieke scholenlijst toont alleen schoolaccounts
        // zonder vertrouwelijke accountgegevens.
        [Fact]
        public async Task GetScholen_ToontAlleenSchoolaccounts()
        {
            using var db = TestHelpers.MaakInMemoryDb();
            VoegSchoolTestgegevensToe(db);

            var controller = new InschrijvingenController(db);

            var resultaat = await controller.GetScholen();

            var ok = Assert.IsType<OkObjectResult>(resultaat);
            var gegevens = JsonSerializer.SerializeToElement(ok.Value);

            Assert.Equal(1, gegevens.GetArrayLength());

            var school = gegevens[0];

            Assert.Equal(1, school.GetProperty("Id").GetInt32());
            Assert.Equal("School A",
                school.GetProperty("Naam").GetString());

            Assert.False(school.TryGetProperty("Email", out _));
            Assert.False(school.TryGetProperty("WachtwoordHash", out _));
            Assert.False(school.TryGetProperty("Contactpersoon", out _));
        }
    }
}