using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;
using Avond4Daagse.Controllers;
using Avond4DaagseEfCore.Controllers;
using Avond4DaagseEfCore.Models;

namespace Avond4Daagse.Tests
{
    public class InvoerValidatieTests
    {
        // Hulpmethode om een nepbestand (IFormFile) te maken voor uploadtests
        private IFormFile MaakNepBestand(string bestandsnaam, string contentType, byte[] inhoud)
        {
            var stream = new MemoryStream(inhoud);
            return new FormFile(stream, 0, inhoud.Length, "bestand", bestandsnaam)
            {
                Headers = new HeaderDictionary(),
                ContentType = contentType
            };
        }

        // 1. VERPLICHTE VELDEN
        [Fact]
        public async Task Inschrijven_GeeftBadRequest_AlsVerplichteNaamOntbreekt() // test voor de situatie dat een deelnemer probeert zich in te schrijven zonder een naam op te geven, en dat dit wordt geblokkeerd
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var controller = new InschrijvingenController(db);

            var result = await controller.Inschrijven(new InschrijvingInput
            {
                EvenementId = 1,
                EvenementAfstandId = 1,
                Naam = "", // Verplicht veld leeg gelaten
                Email = "jan@voorbeeld.nl"
            });

            Assert.IsType<BadRequestObjectResult>(result);
        }

        [Fact]
        public async Task RegistreerVrijwilliger_GeeftBadRequest_AlsVerplichteVeldenLeegZijn() // test voor de situatie dat een vrijwilliger probeert zich te registreren met verplichte velden die leeg zijn, en dat dit wordt geblokkeerd
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var controller = new VrijwilligerController(db, new TestHelpers.NepWebHostEnvironment());

            var result = await controller.RegistreerVrijwilliger(new VrijwilligerRegistratieDto
            {
                Naam = "Jan",
                Email = "", // Verplicht veld leeg
                Wachtwoord = "" // Verplicht veld leeg
            });

            Assert.IsType<BadRequestObjectResult>(result);
        }

        // 2. E-MAILADRESSEN
        [Theory]
        [InlineData("geen-apenstaartje.nl")]
        [InlineData("jan@zonderpunt")]
        [InlineData("   ")]
        public async Task Inschrijven_GeeftBadRequest_BijOngeldigEmailadres(string ongeldigEmail)
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var controller = new InschrijvingenController(db);

            var result = await controller.Inschrijven(new InschrijvingInput
            {
                EvenementId = 1,
                EvenementAfstandId = 1,
                Naam = "Jan Jansen",
                Email = ongeldigEmail
            });

            Assert.IsType<BadRequestObjectResult>(result);
        }

        // 3. BESTANDSTYPEN (extensie én magic bytes / bestandsinhoud)
        [Fact]
        public async Task UploadCertificaat_WeigertOngeldigBestandstype_ZoalsTxtOfExe() // test voor de situatie dat een vrijwilliger probeert een bestand te uploaden dat geen PDF is, en dat dit wordt geblokkeerd
        {
            using var db = TestHelpers.MaakInMemoryDb();
            db.Evenementen.Add(new Evenement { Id = 1, Naam = "Avond4Daagse 2026" });
            await db.SaveChangesAsync();

            var controller = new VrijwilligerController(db, new TestHelpers.NepWebHostEnvironment());
            TestHelpers.StelGebruikerIn(controller, gebruikerId: 10, rol: "Vrijwilliger", actiefEvenementId: 1);

            var nepTekstBestand = MaakNepBestand(
                bestandsnaam: "virus.exe",
                contentType: "application/x-msdownload",
                inhoud: Encoding.UTF8.GetBytes("Dit is geen PDF of afbeelding"));

            var result = await controller.UploadCertificaat(nepTekstBestand);

            Assert.IsType<BadRequestObjectResult>(result);
        }

        [Fact]
        public async Task UploadCertificaat_WeigertNepPdf_MetVerkeerdeBestandsinhoud() // test voor de situatie dat een vrijwilliger probeert een bestand te uploaden dat de extensie .pdf heeft, maar waarvan de inhoud niet overeenkomt met een echte PDF (magic bytes check)
        {
            using var db = TestHelpers.MaakInMemoryDb();
            db.Evenementen.Add(new Evenement { Id = 1, Naam = "Avond4Daagse 2026" });
            await db.SaveChangesAsync();

            var controller = new VrijwilligerController(db, new TestHelpers.NepWebHostEnvironment());
            TestHelpers.StelGebruikerIn(controller, gebruikerId: 10, rol: "Vrijwilliger", actiefEvenementId: 1);

            // Extensie is .pdf, maar inhoud begint niet met %PDF- (magic bytes check)
            var vermomdBestand = MaakNepBestand(
                bestandsnaam: "certificaat.pdf",
                contentType: "application/pdf",
                inhoud: Encoding.UTF8.GetBytes("GEEN_ECHTE_PDF_HEADER"));

            var result = await controller.UploadCertificaat(vermomdBestand);

            Assert.IsType<BadRequestObjectResult>(result);
        }

        [Fact]
        public async Task CreateRoute_WeigertNietPdfBestand_BijRouteUpload() // test voor de situatie dat een routebeheerder probeert een routebestand te uploaden dat geen PDF is, en dat dit wordt geblokkeerd
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var dag = new EvenementDag { Id = 1, EvenementId = 1, DagNummer = 1, Datum = DateTime.Today.AddDays(5) };
            db.EvenementDagen.Add(dag);
            await db.SaveChangesAsync();

            var controller = new RouteBeheerController(db, new TestHelpers.NepWebHostEnvironment());
            TestHelpers.StelGebruikerIn(controller, gebruikerId: 3, rol: "Routebeheerder");

            var nepWordBestand = MaakNepBestand(
                bestandsnaam: "route.docx",
                contentType: "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                inhoud: Encoding.UTF8.GetBytes("PK... nep docx"));

            var result = await controller.CreateRoute(new RouteInvoer
            {
                Naam = "5 km Testroute",
                AfstandKm = "5",
                StartTijd = "18:00",
                EvenementId = 1,
                DagIds = new List<int> { 1 },
                Pdf = nepWordBestand
            });

            var objectResult = Assert.IsType<ObjectResult>(result);
            var problemDetails = Assert.IsType<ValidationProblemDetails>(objectResult.Value);
            Assert.Contains("Pdf", problemDetails.Errors.Keys);
            Assert.Contains("Alleen PDF-bestanden zijn toegestaan.", problemDetails.Errors["Pdf"]);
        }
    }
}