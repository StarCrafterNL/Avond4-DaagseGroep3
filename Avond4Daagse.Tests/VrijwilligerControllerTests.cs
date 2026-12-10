using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Xunit;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;
using Avond4Daagse.Models;
using Avond4Daagse.Controllers;

namespace Avond4Daagse.Tests
{
    public class VrijwilligerControllerTests
    {
        // Hulpmethode: maakt voor elke test een schone in-memory database
        private AppDbContext MaakInMemoryDb()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            return new AppDbContext(options);
        }

        // Hulpmethode: maakt een VrijwilligerController met een ingelogde gebruiker
        private VrijwilligerController MaakController(AppDbContext db, int? gebruikerId = null, string rol = "Vrijwilliger")
        {
            var controller = new VrijwilligerController(db, new NepWebHostEnvironment());

            if (gebruikerId.HasValue)
            {
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, gebruikerId.Value.ToString()),
                    new Claim(ClaimTypes.Role, rol)
                };
                var identity = new ClaimsIdentity(claims, "TestAuth");
                controller.ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
                };
            }
            else
            {
                controller.ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext() // Niet ingelogd
                };
            }

            return controller;
        }

        [Fact]
        public async Task GetMijnIndeling_GeeftUnauthorized_AlsGebruikerNietIsIngelogd()
        {
            // Arrange
            using var db = MaakInMemoryDb();
            var controller = MaakController(db, gebruikerId: null);

            // Act
            var result = await controller.GetMijnIndeling();

            // Assert
            Assert.IsType<UnauthorizedObjectResult>(result);
        }

        [Fact]
        public async Task GetMijnIndeling_GeeftGeenIndeling_AlsVrijwilligerNogNietIsIngedeeld()
        {
            // Arrange
            using var db = MaakInMemoryDb();
            var controller = MaakController(db, gebruikerId: 42);

            // Act
            var result = await controller.GetMijnIndeling();

            // Assert
            var okResult = Assert.IsType<OkObjectResult>(result);
            using var doc = JsonDocument.Parse(JsonSerializer.Serialize(okResult.Value));

            Assert.False(doc.RootElement.GetProperty("heeftIndeling").GetBoolean());
            Assert.Empty(doc.RootElement.GetProperty("dagen").EnumerateArray());
        }

        [Fact]
        public async Task GetMijnIndeling_GeeftAlleenEigenIndeling_EnNietVanCollega()
        {
            // Arrange
            using var db = MaakInMemoryDb();

            var evenement = new Evenement { Id = 1, Naam = "Avond4Daagse Den Haag 2026" };
            var tijdvak = new Tijdvak
            {
                Id = 1,
                EvenementId = 1,
                Datum = new DateTime(2026, 6, 2),
                DagNaam = "Avond 1 (Dinsdag 2 juni)",
                Tijdslot = "17:00 - 19:30",
                TaakOmschrijving = "Verkeersregelaar"
            };
            var eigenPost = new Routepost
            {
                Id = 1,
                EvenementId = 1,
                Naam = "Post 1: Kruising Koningskade",
                LocatieOmschrijving = "Druk tramkruispunt",
                IsGevaarlijkKruispunt = true
            };
            var collegaPost = new Routepost
            {
                Id = 2,
                EvenementId = 1,
                Naam = "Post 5: Finish Malieveld",
                LocatieOmschrijving = "Begeleiding intocht",
                IsGevaarlijkKruispunt = false
            };

            db.Evenementen.Add(evenement);
            db.Tijdvakken.Add(tijdvak);
            db.Routeposten.AddRange(eigenPost, collegaPost);

            // Koppel gebruiker 10 aan het evenement
            db.EvenementGebruikers.Add(new EvenementGebruiker
            {
                EvenementId = 1,
                GebruikerId = 10,
                Rol = "Vrijwilliger"
            });

            // Plan zowel gebruiker 10 (ingelogd) als gebruiker 20 (collega) in
            db.VerkeersregelaarInplanningen.AddRange(
                new VerkeersregelaarInplanning { Id = 1, GebruikerId = 10, TijdvakId = 1, RoutepostId = 1 },
                new VerkeersregelaarInplanning { Id = 2, GebruikerId = 20, TijdvakId = 1, RoutepostId = 2 }
            );
            await db.SaveChangesAsync();

            var controller = MaakController(db, gebruikerId: 10);

            // Act
            var result = await controller.GetMijnIndeling();

            // Assert
            var okResult = Assert.IsType<OkObjectResult>(result);
            string json = JsonSerializer.Serialize(okResult.Value);
            using var doc = JsonDocument.Parse(json);

            Assert.True(doc.RootElement.GetProperty("heeftIndeling").GetBoolean());
            Assert.Contains("Avond 1 (Dinsdag 2 juni)", json);
            Assert.Contains("17:00 - 19:30", json);
            Assert.Contains("Post 1: Kruising Koningskade", json);
            Assert.Contains("Druk tramkruispunt", json);

            // Privacy-check: dienst van collega (GebruikerId = 20) mag NIET worden teruggegeven
            Assert.DoesNotContain("Post 5: Finish Malieveld", json);
        }

        [Fact]
        public async Task GetMijnIndeling_GroepeertDienstenPerEvenementdag_OpChronologischeVolgorde()
        {
            // Arrange
            using var db = MaakInMemoryDb();

            var evenement = new Evenement { Id = 1, Naam = "Avond4Daagse 2026" };
            var dag2Tijdvak = new Tijdvak
            {
                Id = 2,
                EvenementId = 1,
                Datum = new DateTime(2026, 6, 3),
                DagNaam = "Avond 2 (Woensdag 3 juni)",
                Tijdslot = "19:30 - 21:30"
            };
            var dag1Tijdvak = new Tijdvak
            {
                Id = 1,
                EvenementId = 1,
                Datum = new DateTime(2026, 6, 2),
                DagNaam = "Avond 1 (Dinsdag 2 juni)",
                Tijdslot = "17:00 - 19:30"
            };
            var post = new Routepost
            {
                Id = 1,
                EvenementId = 1,
                Naam = "Post 2: Zuid-Hollandlaan",
                LocatieOmschrijving = "Hoofdweg oversteek"
            };

            db.Evenementen.Add(evenement);
            db.Tijdvakken.AddRange(dag2Tijdvak, dag1Tijdvak); // Bewust omgekeerd toegevoegd
            db.Routeposten.Add(post);
            db.EvenementGebruikers.Add(new EvenementGebruiker { EvenementId = 1, GebruikerId = 10, Rol = "Vrijwilliger" });
            db.VerkeersregelaarInplanningen.AddRange(
                new VerkeersregelaarInplanning { Id = 1, GebruikerId = 10, TijdvakId = 2, RoutepostId = 1 },
                new VerkeersregelaarInplanning { Id = 2, GebruikerId = 10, TijdvakId = 1, RoutepostId = 1 }
            );
            await db.SaveChangesAsync();

            var controller = MaakController(db, gebruikerId: 10);

            // Act
            var result = await controller.GetMijnIndeling();

            // Assert
            var okResult = Assert.IsType<OkObjectResult>(result);
            using var doc = JsonDocument.Parse(JsonSerializer.Serialize(okResult.Value));
            var dagen = doc.RootElement.GetProperty("dagen").EnumerateArray().ToList();

            Assert.Equal(2, dagen.Count);
            Assert.Equal("Avond 1 (Dinsdag 2 juni)", dagen[0].GetProperty("dagNaam").GetString());
            Assert.Equal("Avond 2 (Woensdag 3 juni)", dagen[1].GetProperty("dagNaam").GetString());
        }

        // Eenvoudige dummy voor IWebHostEnvironment (nodig voor constructor van VrijwilligerController)
        private class NepWebHostEnvironment : IWebHostEnvironment
        {
            public string WebRootPath { get; set; } = Path.GetTempPath();
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string ApplicationName { get; set; } = "Avond4Daagse.Tests";
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
            public string ContentRootPath { get; set; } = Path.GetTempPath();
            public string EnvironmentName { get; set; } = "Testing";
        }
    }
}
