using Avond4Daagse.Controllers;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using Xunit;

namespace Avond4Daagse.Tests;


public class SchoolControllerTests
{
    // Testgegevens voor twee scholen en een individuele deelnemer.
    private static void VoegTestgegevensToe(AppDbContext context)
    {
        context.Gebruikers.AddRange(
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
                Naam = "School B",
                Email = "schoolb@test.nl",
                Rol = "Scholen"
            }
        );

        context.Evenementen.Add(new Evenement
        {
            Id = 1,
            Naam = "Testevenement",
            Organisatie = "Testorganisatie",
            Locatie = "Leiden",
            StartDatum = DateTime.Today,
            EindDatum = DateTime.Today.AddDays(3),
            IsGepubliceerd = true
        });

        context.EvenementAfstanden.Add(new EvenementAfstand
        {
            Id = 1,
            EvenementId = 1,
            AfstandKm = 5,
            Prijs = 10
        });

        context.Deelnemers.AddRange(
            new Deelnemer
            {
                Id = 1,
                Naam = "Leerling School A",
                Email = "leerlinga@test.nl",
                Basisschool = "School A",
                Groep = 5,
                AfstandKm = 5
            },
            new Deelnemer
            {
                Id = 2,
                Naam = "Leerling School B",
                Email = "leerlingb@test.nl",
                Basisschool = "School B",
                Groep = 7,
                AfstandKm = 5
            },
            new Deelnemer
            {
                Id = 3,
                Naam = "Individuele deelnemer",
                Email = "individueel@test.nl",
                AfstandKm = 5
            }
        );

        context.Inschrijvingen.AddRange(
            new Inschrijving
            {
                Id = 1,
                DeelnemerId = 1,
                GebruikerId = 1,
                EvenementId = 1,
                EvenementAfstandId = 1,
                DeelnemerEmail = "leerlinga@test.nl",
                Status = "Betaald"
            },
            new Inschrijving
            {
                Id = 2,
                DeelnemerId = 2,
                GebruikerId = 2,
                EvenementId = 1,
                EvenementAfstandId = 1,
                DeelnemerEmail = "leerlingb@test.nl",
                Status = "Openstaand"
            },
            new Inschrijving
            {
                Id = 3,
                DeelnemerId = 3,
                GebruikerId = null,
                EvenementId = 1,
                EvenementAfstandId = 1,
                DeelnemerEmail = "individueel@test.nl",
                Status = "Betaald"
            }
        );

        context.SaveChanges();
    }

    // US 9.2 / 9.3 - Een school ziet alleen eigen leerlingen.
    [Theory]
    [InlineData(1, "Leerling School A")]
    [InlineData(2, "Leerling School B")]
    public async Task Overzicht_ToontAlleenEigenLeerlingen(
        int schoolId, string verwachteNaam)
    {
        using var context = TestHelpers.MaakInMemoryDb();
        VoegTestgegevensToe(context);

        var controller = new SchoolController(context);
        TestHelpers.StelGebruikerIn(controller, schoolId, "Scholen");

        var resultaat = await controller.GetEigenInschrijvingenApi(null);

        var ok = Assert.IsType<OkObjectResult>(resultaat);
        var gegevens = JsonSerializer.SerializeToElement(ok.Value);

        Assert.Equal(1, gegevens.GetArrayLength());
        Assert.Equal(
            verwachteNaam,
            gegevens[0].GetProperty("LeerlingNaam").GetString()
        );
        Assert.Equal(
            schoolId,
            gegevens[0].GetProperty("SchoolId").GetInt32()
        );
    }

    // US 9.2 - Individuele inschrijvingen zijn niet zichtbaar.
    [Fact]
    public async Task Overzicht_SluitIndividueleInschrijvingenUit()
    {
        using var context = TestHelpers.MaakInMemoryDb();
        VoegTestgegevensToe(context);

        var controller = new SchoolController(context);
        TestHelpers.StelGebruikerIn(controller, 1, "Scholen");

        var resultaat = await controller.GetEigenInschrijvingenApi(null);

        var ok = Assert.IsType<OkObjectResult>(resultaat);
        var gegevens = JsonSerializer.SerializeToElement(ok.Value);

        Assert.DoesNotContain(
            gegevens.EnumerateArray(),
            leerling => leerling.GetProperty("Id").GetInt32() == 3
        );
    }

    // US 9.2 - Details van een eigen leerling zijn beschikbaar.
    [Fact]
    public async Task DetailApi_ToontDetailsEigenLeerling()
    {
        using var context = TestHelpers.MaakInMemoryDb();
        VoegTestgegevensToe(context);

        var controller = new SchoolController(context);
        TestHelpers.StelGebruikerIn(controller, 1, "Scholen");

        var resultaat = await controller.GetInschrijvingDetailApi(1);

        var ok = Assert.IsType<OkObjectResult>(resultaat);
        var gegevens = JsonSerializer.SerializeToElement(ok.Value);

        Assert.Equal("Leerling School A",
            gegevens.GetProperty("LeerlingNaam").GetString());

        Assert.Equal("5",
            gegevens.GetProperty("Groep").GetString());

        Assert.Equal("Testevenement",
            gegevens.GetProperty("EvenementNaam").GetString());

        Assert.Equal(5,
            gegevens.GetProperty("AfstandKm").GetInt32());

        Assert.Equal("Betaald",
            gegevens.GetProperty("Status").GetString());
    }

    // US 9.3 - Details van een andere school worden geblokkeerd.
    [Fact]
    public async Task DetailApi_BlokkeertDetailsAndereSchool()
    {
        using var context = TestHelpers.MaakInMemoryDb();
        VoegTestgegevensToe(context);

        var controller = new SchoolController(context);
        TestHelpers.StelGebruikerIn(controller, 1, "Scholen");

        var resultaat = await controller.GetInschrijvingDetailApi(2);

        var fout = Assert.IsType<ObjectResult>(resultaat);
        Assert.Equal(403, fout.StatusCode);
    }

    // US 9.3 - Manipulatie van het school-ID wordt geblokkeerd.
    [Fact]
    public async Task Overzicht_BlokkeertGewijzigdeSchoolId()
    {
        using var context = TestHelpers.MaakInMemoryDb();
        VoegTestgegevensToe(context);

        var controller = new SchoolController(context);
        TestHelpers.StelGebruikerIn(controller, 1, "Scholen");

        var resultaat = await controller.GetEigenInschrijvingenApi(2);

        var fout = Assert.IsType<ObjectResult>(resultaat);
        Assert.Equal(403, fout.StatusCode);
    }

    // US 9.3 - Zonder geldige schoolsessie is toegang verboden.
    [Fact]
    public async Task Overzicht_BlokkeertOngeldigeSchoolsessie()
    {
        using var context = TestHelpers.MaakInMemoryDb();

        var controller = new SchoolController(context);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext()
        };

        var resultaat = await controller.GetEigenInschrijvingenApi(null);

        var fout = Assert.IsType<ObjectResult>(resultaat);
        Assert.Equal(403, fout.StatusCode);
    }

    // Een onbekende inschrijving geeft HTTP 404.
    [Fact]
    public async Task DetailApi_OnbekendeInschrijving_Geeft404()
    {
        using var context = TestHelpers.MaakInMemoryDb();
        VoegTestgegevensToe(context);

        var controller = new SchoolController(context);
        TestHelpers.StelGebruikerIn(controller, 1, "Scholen");

        var resultaat = await controller.GetInschrijvingDetailApi(999);

        Assert.IsType<NotFoundResult>(resultaat);
    }

    // US 9.3 - Directe toegang tot een andere school wordt geblokkeerd.
    [Fact]
    public async Task Index_BlokkeertAndereSchool()
    {
        using var context = TestHelpers.MaakInMemoryDb();
        VoegTestgegevensToe(context);

        var controller = new SchoolController(context);
        TestHelpers.StelGebruikerIn(controller, 1, "Scholen");

        var resultaat = await controller.Index(2, null);

        Assert.IsType<ForbidResult>(resultaat);
    }

    // US 9.3 - Directe toegang tot een leerling van een andere school.
    [Fact]
    public async Task Details_BlokkeertAndereSchool()
    {
        using var context = TestHelpers.MaakInMemoryDb();
        VoegTestgegevensToe(context);

        var controller = new SchoolController(context);
        TestHelpers.StelGebruikerIn(controller, 1, "Scholen");

        var resultaat = await controller.Details(2);

        Assert.IsType<ForbidResult>(resultaat);
    }
}