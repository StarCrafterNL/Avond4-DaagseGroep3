using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;
using Avond4DaagseEfCore.Controllers;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;

namespace Avond4Daagse.Tests
{
    public class PerformanceEnBelastingTests : IDisposable
    {
        private readonly ITestOutputHelper _output;
        private readonly SqliteConnection _connection;
        private readonly DbContextOptions<AppDbContext> _sqlOptions;

        public PerformanceEnBelastingTests(ITestOutputHelper output)
        {
            _output = output;

            // Echte relationele SQL-database (ondersteunt indexen, SQL-joins en unique constraints)
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            _sqlOptions = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(_connection)
                .Options;

            using var db = new AppDbContext(_sqlOptions);
            db.Database.EnsureCreated();
        }

        public void Dispose()
        {
            _connection.Dispose();
        }

        // 1. Echte HTTP-test: pagina én API via de volledige ASP.NET Core webserver (< 2,0 s)
        [Fact]
        public async Task HttpPaginaEnPubliekeApi_LadenBinnen2Seconden()
        {
            await using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Testing");
                    builder.ConfigureServices(services =>
                    {
                        var descriptors = services
                            .Where(d =>
                                d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                                d.ServiceType == typeof(IDbContextOptionsConfiguration<AppDbContext>))
                            .ToList();

                        foreach (var d in descriptors)
                        {
                            services.Remove(d);
                        }

                        services.AddDbContext<AppDbContext>(opts => opts.UseSqlite(_connection));
                    });
                });

            // Program.cs seedt bij opstarten in 'Testing' al het standaard-evenement;
            // we voegen hier een extra gepubliceerd evenement toe zonder Id-conflict.
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.Evenementen.Add(new Evenement
                {
                    Naam = "Avond4Daagse Testevenement",
                    Locatie = "Den Haag",
                    IsGepubliceerd = true,
                    StartDatum = DateTime.Today
                });
                await db.SaveChangesAsync();
            }

            var client = factory.CreateClient();

            var sw = Stopwatch.StartNew();
            var paginaResponse = await client.GetAsync("/");
            var apiResponse = await client.GetAsync("/api/evenementen/publiek");
            sw.Stop();

            _output.WriteLine($"Echte HTTP-paginalaadtijd + API-call: {sw.ElapsedMilliseconds} ms");

            Assert.Equal(HttpStatusCode.OK, paginaResponse.StatusCode);
            Assert.Equal(HttpStatusCode.OK, apiResponse.StatusCode);
            Assert.True(sw.ElapsedMilliseconds < 2000, $"Te traag: {sw.ElapsedMilliseconds} ms");
        }

        // 2. Gelijktijdige dubbele inschrijvingen: verifieer dat zowel Inschrijvingen als Deelnemers op 1 blijven
        [Fact]
        public async Task Inschrijven_BlokkeertRaceCondition_BijGelijktijdigeIdentiekeAanvragen()
        {
            using (var setupDb = new AppDbContext(_sqlOptions))
            {
                var evenement = new Evenement
                {
                    Id = 1,
                    Naam = "Avond4Daagse 2026",
                    Organisatie = "Stichting",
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

            // 10 identieke requests op exact hetzelfde moment voor dezelfde persoon
            var taken = Enumerable.Range(1, 10).Select(async _ =>
            {
                using var db = new AppDbContext(_sqlOptions);
                var controller = new InschrijvingenController(db);
                return await controller.Inschrijven(new InschrijvingInput
                {
                    EvenementId = 1,
                    EvenementAfstandId = 1,
                    Naam = "Dubbele Loper",
                    Email = "dubbel@voorbeeld.nl",
                    AantalKeerMeegelopen = 1
                });
            });

            await Task.WhenAll(taken);

            using var controleDb = new AppDbContext(_sqlOptions);
            Assert.Equal(1, await controleDb.Inschrijvingen.CountAsync());
            Assert.Equal(1, await controleDb.Deelnemers.CountAsync());
        }

        // 3. Verifieer dat een database-level unique constraint fout (DbUpdateException)
        //    netjes BadRequest teruggeeft en de al opgeslagen Deelnemer weer opruimt
        [Fact]
        public async Task Inschrijven_RuimtDeelnemerOp_WanneerUniqueIndexDbUpdateExceptionGooit()
        {
            using (var setupDb = new AppDbContext(_sqlOptions))
            {
                var evenement = new Evenement
                {
                    Id = 1,
                    Naam = "Avond4Daagse 2026",
                    Organisatie = "Stichting",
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

                // Simuleer dat een andere thread precies tussen de AnyAsync-check en SaveChangesAsync
                // een inschrijving met hetzelfde (EvenementId, DeelnemerEmail) heeft weggeschreven
                var bestaandeDeelnemer = new Deelnemer
                {
                    Id = 1,
                    Naam = "Eerste Loper",
                    Email = "race@voorbeeld.nl",
                    AfstandKm = 5,
                    AantalKeerMeegelopen = 1
                };
                setupDb.Deelnemers.Add(bestaandeDeelnemer);
                setupDb.Inschrijvingen.Add(new Inschrijving
                {
                    Id = 1,
                    DeelnemerId = 1,
                    EvenementId = 1,
                    DeelnemerEmail = "race@voorbeeld.nl",
                    EvenementAfstandId = 1,
                    Status = "Openstaand"
                });
                await setupDb.SaveChangesAsync();
            }

            // Met hoofdletters passeert evt. hoofdlettergevoelige vergelijking in geheugen,
            // terwijl ToLowerInvariant() op de unique index in SQLite een DbUpdateException triggert
            // als dezelfde genormaliseerde key al bestaat.
            using var testDb = new AppDbContext(_sqlOptions);
            var controller = new InschrijvingenController(testDb);
            var result = await controller.Inschrijven(new InschrijvingInput
            {
                EvenementId = 1,
                EvenementAfstandId = 1,
                Naam = "Tweede Loper",
                Email = "RACE@voorbeeld.nl",
                AantalKeerMeegelopen = 1
            });

            Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal(1, await testDb.Inschrijvingen.CountAsync());
            Assert.Equal(1, await testDb.Deelnemers.CountAsync());
        }

        // 4. SQL-performancetest met indexen bij 2.500 bestaande records
        [Fact]
        public async Task SqlResponstijd_BlijftOnder2Seconden_Bij2500Records()
        {
            using (var seedDb = new AppDbContext(_sqlOptions))
            {
                var evenement = new Evenement
                {
                    Id = 1,
                    Naam = "Grote Avond4Daagse 2026",
                    Organisatie = "Stichting",
                    Locatie = "Den Haag",
                    StartDatum = DateTime.UtcNow.AddDays(10),
                    EindDatum = DateTime.UtcNow.AddDays(13),
                    InschrijvingOpen = DateTime.UtcNow.AddDays(-5),
                    InschrijvingSluit = DateTime.UtcNow.AddDays(5),
                    IsGepubliceerd = true
                };
                seedDb.Evenementen.Add(evenement);
                seedDb.EvenementAfstanden.Add(new EvenementAfstand
                {
                    Id = 1,
                    EvenementId = 1,
                    Evenement = evenement,
                    AfstandKm = 5,
                    Prijs = 7.50m,
                    Starttijd = new TimeSpan(18, 0, 0)
                });

                for (int i = 1; i <= 2500; i++)
                {
                    seedDb.Deelnemers.Add(new Deelnemer
                    {
                        Id = i,
                        Naam = $"Loper {i}",
                        Email = $"loper{i}@avond4daagse.nl",
                        AfstandKm = 5,
                        AantalKeerMeegelopen = 1
                    });
                    seedDb.Inschrijvingen.Add(new Inschrijving
                    {
                        Id = i,
                        DeelnemerId = i,
                        EvenementId = 1,
                        DeelnemerEmail = $"loper{i}@avond4daagse.nl",
                        EvenementAfstandId = 1,
                        Status = "Betaald"
                    });
                }
                await seedDb.SaveChangesAsync();
            }

            using var testDb = new AppDbContext(_sqlOptions);
            var controller = new InschrijvingenController(testDb);

            var sw = Stopwatch.StartNew();
            await controller.Inschrijven(new InschrijvingInput
            {
                EvenementId = 1,
                EvenementAfstandId = 1,
                Naam = "Loper 2501",
                Email = "loper2501@avond4daagse.nl",
                AantalKeerMeegelopen = 1
            });
            sw.Stop();

            _output.WriteLine($"SQL-inschrijving bij 2.500 geïndexeerde records: {sw.ElapsedMilliseconds} ms");
            Assert.True(sw.ElapsedMilliseconds < 2000);
        }
    }
}