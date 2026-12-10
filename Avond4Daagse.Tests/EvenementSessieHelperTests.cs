using System.Security.Claims;
using Xunit;
using Avond4Daagse.Models;
using Avond4Daagse.Services;

namespace Avond4Daagse.Tests
{
    public class EvenementSessieHelperTests
    {
        [Fact]
        public async Task GetActiefEvenementIdAsync_GeeftNull_AlsGebruikerNietIsIngelogd() // test voor de situatie dat er geen gebruiker is ingelogd en er dus geen actief evenement kan worden opgehaald
        {
            using var db = TestHelpers.MaakInMemoryDb();
            var legeUser = new ClaimsPrincipal(new ClaimsIdentity());

            var result = await EvenementSessieHelper.GetActiefEvenementIdAsync(db, legeUser);

            Assert.Null(result);
        }

        [Fact]
        public async Task GetActiefEvenementIdAsync_GeeftGekozenEvenement_AlsGebruikerToegangHeeft() // test voor de situatie dat een gebruiker is ingelogd en een actief evenement heeft gekozen waar hij toegang toe heeft
        {
            using var db = TestHelpers.MaakInMemoryDb();
            db.EvenementGebruikers.Add(new EvenementGebruiker
            {
                EvenementId = 2,
                GebruikerId = 10,
                Rol = "Routebeheerder"
            });
            await db.SaveChangesAsync();

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "10"),
                new Claim("ActiefEvenementId", "2")
            };
            var user = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));

            var result = await EvenementSessieHelper.GetActiefEvenementIdAsync(db, user);

            Assert.Equal(2, result);
        }

        [Fact]
        public async Task GetActiefEvenementIdAsync_ValtTerugOpGekoppeldEvenement_BijOngeldigeClaim() // test voor de situatie dat een gebruiker is ingelogd en een actief evenement heeft gekozen waar hij geen toegang toe heeft, en dat het systeem terugvalt op een gekoppeld evenement waar hij wel toegang toe heeft
        {
            using var db = TestHelpers.MaakInMemoryDb();
            db.EvenementGebruikers.Add(new EvenementGebruiker
            {
                EvenementId = 1,
                GebruikerId = 10,
                Rol = "Vrijwilliger"
            });
            await db.SaveChangesAsync();

            // Claim verwijst naar evenement 99 waar gebruiker 10 geen toegang toe heeft
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "10"),
                new Claim("ActiefEvenementId", "99")
            };
            var user = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));

            var result = await EvenementSessieHelper.GetActiefEvenementIdAsync(db, user);

            Assert.Equal(1, result);
        }
    }
}