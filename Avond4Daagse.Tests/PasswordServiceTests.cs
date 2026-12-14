using Xunit;
using Avond4Daagse.Services;

namespace Avond4Daagse.Tests
{
    public class PasswordServiceTests
    {
        [Fact]
        public void Hash_MaaktVeiligeBCryptHash_EnSlaatGeenPlatteTekstOp()
        {
            string wachtwoord = "GeheimWachtwoord123!";

            string hash = PasswordService.Hash(wachtwoord);

            Assert.NotNull(hash);
            Assert.NotEqual(wachtwoord, hash);
            Assert.StartsWith("$2", hash); // BCrypt-formaat
        }

        [Fact]
        public void Verify_GeeftTrue_BijJuistWachtwoord_EnFalse_BijFoutWachtwoord()
        {
            string wachtwoord = "GeheimWachtwoord123!";
            string hash = PasswordService.Hash(wachtwoord);

            Assert.True(PasswordService.Verify(wachtwoord, hash));
            Assert.False(PasswordService.Verify("VerkeerdWachtwoord!", hash));
        }

        [Fact]
        public void Hash_GenereertUniekeSalt_PerAanroep()
        {
            string wachtwoord = "ZelfdeWachtwoord123!";

            string hash1 = PasswordService.Hash(wachtwoord);
            string hash2 = PasswordService.Hash(wachtwoord);

            Assert.NotEqual(hash1, hash2);
            Assert.True(PasswordService.Verify(wachtwoord, hash1));
            Assert.True(PasswordService.Verify(wachtwoord, hash2));
        }
    }
}