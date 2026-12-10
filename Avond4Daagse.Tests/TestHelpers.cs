using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Avond4DaagseEfCore.Data;

namespace Avond4Daagse.Tests
{
    public static class TestHelpers
    {
        public static AppDbContext MaakInMemoryDb()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            return new AppDbContext(options);
        }

        public static void StelGebruikerIn(ControllerBase controller, int? gebruikerId = null, string rol = "Deelnemer", int? actiefEvenementId = null)
        {
            if (!gebruikerId.HasValue)
            {
                controller.ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext()
                };
                return;
            }

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, gebruikerId.Value.ToString()),
                new Claim(ClaimTypes.Name, $"Test_{rol}"),
                new Claim(ClaimTypes.Role, rol)
            };

            if (actiefEvenementId.HasValue)
            {
                claims.Add(new Claim("ActiefEvenementId", actiefEvenementId.Value.ToString()));
            }

            var identity = new ClaimsIdentity(claims, "TestAuth");
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            };
        }

        public class NepWebHostEnvironment : IWebHostEnvironment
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