using OtpVault.Core;
using OtpVault.Infrastructure;
using Xunit;

public class PortabilityTests
{
    [Fact]
    public void TransferPublicRfcVector()
    {
        const string testPassword = "public RFC test data only";
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(dir.FullName, "fixture.db");
            var sample = new Account(Guid.Parse("11111111-1111-1111-1111-111111111111"), "RFC 6238", "Thử nghiệm", "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ", Digits: 8);
            var backup = Environment.GetEnvironmentVariable("OTP_TEST_INPUT");
            if (string.IsNullOrEmpty(backup))
            {
                backup = Environment.GetEnvironmentVariable("OTP_TEST_OUTPUT") ?? path + ".backup";
                using var v = Vault.Create(path, testPassword);
                v.Save([sample], ["Cá nhân"]);
                v.Backup(backup, testPassword);
            }
            using var opened = Vault.Restore(backup, path + ".restored", testPassword);
            Assert.Equal(sample, opened.Accounts.Single());
            Assert.Equal("94287082", opened.Accounts.Single().Code(DateTimeOffset.FromUnixTimeSeconds(59)));
            Assert.Contains("Cá nhân", opened.Groups);
        }
        finally { dir.Delete(true); }
    }
}
