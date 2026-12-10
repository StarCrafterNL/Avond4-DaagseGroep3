using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using Avond4Daagse.Controllers;
using Avond4_DaagseGroep3.Controllers;

namespace Avond4Daagse.Tests
{
    public class AccountEnOverigeControllersTests
    {
        [Fact]
        public void AccountController_HuidigeGebruiker_GeeftIngelogdFalse_AlsNietIngelogd() // test voor de situatie dat er geen gebruiker is ingelogd
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var controller = new AccountController(db, new TestHelpers.NepWebHostEnvironment());
            TestHelpers.StelGebruikerIn(controller, gebruikerId: null);

            var result = controller.HuidigeGebruiker();

            var okResult = Assert.IsType<OkObjectResult>(result);
            using var doc = JsonDocument.Parse(JsonSerializer.Serialize(okResult.Value));
            Assert.False(doc.RootElement.GetProperty("ingelogd").GetBoolean());
        }

        [Fact]
        public void AccountController_HuidigeGebruiker_GeeftNaamEnRol_AlsIngelogd() // test voor de situatie dat er een gebruiker is ingelogd
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var controller = new AccountController(db, new TestHelpers.NepWebHostEnvironment());
            TestHelpers.StelGebruikerIn(controller, gebruikerId: 5, rol: "Admin");

            var result = controller.HuidigeGebruiker();

            var okResult = Assert.IsType<OkObjectResult>(result);
            using var doc = JsonDocument.Parse(JsonSerializer.Serialize(okResult.Value));
            Assert.True(doc.RootElement.GetProperty("ingelogd").GetBoolean());
            Assert.Equal("Admin", doc.RootElement.GetProperty("rol").GetString());
        }

        [Fact]
        public async Task AccountController_TestRol_GeeftNotFound_InProduction() // test voor de situatie dat er geen gebruiker is ingelogd en de omgeving is Production
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var env = new TestHelpers.NepWebHostEnvironment { EnvironmentName = "Production" };
            var controller = new AccountController(db, env);
            TestHelpers.StelGebruikerIn(controller, gebruikerId: null);

            var result = await controller.TestRol("Admin");

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public void DashboardController_Token_GeeftAntiforgeryTokenTerug() // test voor de situatie dat er een gebruiker is ingelogd en de antiforgery token wordt opgevraagd
        {
            var env = new TestHelpers.NepWebHostEnvironment();
            var controller = new DashboardController(env, new NepAntiforgery());
            TestHelpers.StelGebruikerIn(controller, gebruikerId: 4, rol: "Voorzitter");

            var result = controller.Token();

            var okResult = Assert.IsType<OkObjectResult>(result);
            using var doc = JsonDocument.Parse(JsonSerializer.Serialize(okResult.Value));
            Assert.Equal("nep-csrf-token-123", doc.RootElement.GetProperty("token").GetString());
        }

        [Fact]
        public void HomeController_En_PubliekeWebsiteController_GevenVerwachteResultaten()// test voor de situatie dat de HomeController en PubliekeWebsiteController worden aangeroepen
        {
            var homeController = new HomeController(NullLogger<HomeController>.Instance);
            Assert.IsType<ViewResult>(homeController.Index());
            Assert.IsType<ViewResult>(homeController.Privacy());

            var publiekeController = new PubliekeWebsiteController(new TestHelpers.NepWebHostEnvironment());
            var fileResult = Assert.IsType<PhysicalFileResult>(publiekeController.Homepage());
            Assert.Equal("text/html; charset=utf-8", fileResult.ContentType);
        }

        private class NepAntiforgery : IAntiforgery
        {
            public AntiforgeryTokenSet GetAndStoreTokens(HttpContext httpContext)
                => new("nep-csrf-token-123", "cookie-token", "RequestVerificationToken", "X-CSRF-TOKEN");

            public AntiforgeryTokenSet GetTokens(HttpContext httpContext)
                => new("nep-csrf-token-123", "cookie-token", "RequestVerificationToken", "X-CSRF-TOKEN");

            public Task<bool> IsRequestValidAsync(HttpContext httpContext) => Task.FromResult(true);
            public void SetCookieTokenAndHeader(HttpContext httpContext) { }
            public Task ValidateRequestAsync(HttpContext httpContext) => Task.CompletedTask;
        }
    }
}