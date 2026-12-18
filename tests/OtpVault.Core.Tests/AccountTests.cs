using OtpNet;
using OtpVault.Core;
using Xunit;
using System.Text;

public class AccountTests
{
    [Theory]
    [InlineData(59, "94287082", "46119246", "90693936")]
    [InlineData(1111111109, "07081804", "68084774", "25091201")]
    [InlineData(1111111111, "14050471", "67062674", "99943326")]
    [InlineData(1234567890, "89005924", "91819424", "93441116")]
    [InlineData(2000000000, "69279037", "90698825", "38618901")]
    [InlineData(20000000000, "65353130", "77737706", "47863826")]
    public void Rfc6238(long t, string one, string two, string five)
    {
        foreach (var (len, algo, expected) in new[] { (20, "SHA1", one), (32, "SHA256", two), (64, "SHA512", five) })
        {
            var key = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("1234567890", 7))[..len]);
            var a = new Account(Guid.NewGuid(), "", "Test", Base32Encoding.ToString(key), Algorithm: algo, Digits: 8).Normalize();
            Assert.Equal(expected, a.Code(DateTimeOffset.FromUnixTimeSeconds(t)));
        }
    }
    [Fact]
    public void ParseSources()
    {
        const string key = "JBSWY3DPEHPK3PXP";
        var a = Imports.FromUri($"otpauth://totp/X%3Aa%40b?secret={key}&algorithm=SHA256&period=60&digits=8");
        Assert.Equal(("X", "a@b", 60, 8, "SHA256"), (a.Issuer, a.Name, a.Period, a.Digits, a.Algorithm));
        Assert.Equal(1, a.Remaining(DateTimeOffset.FromUnixTimeSeconds(59)));
        Assert.Equal(60, a.Remaining(DateTimeOffset.FromUnixTimeSeconds(60)));
        Assert.False(Imports.Parse(key, ".txt", [a]).Single().Valid);
        Assert.Single(Imports.Parse($"{key}\nbad\n{key}", ".txt", []), i => i.Valid);
        Assert.Equal("a,b", Imports.Parse($"issuer,account,secret\nExample,\"a,b\",{key}", ".csv", []).Single().Value!.Name);
        Assert.True(Imports.Parse("""{"abc":{"type":"totp","encrypted":false,"secret":"JBSWY3DPEHPK3PXP","account":"test","issuer":"Example","index":0}}""", ".json", []).Single().Valid);
        Assert.False(Imports.Parse("""[{"type":"hotp","account":"abc","secret":"JBSWY3DPEHPK3PXP"}]""", ".json", []).Single().Valid);
        Assert.False(Imports.Parse("""[{"encrypted":true,"secret":"JBSWY3DPEHPK3PXP","account":"test"}]""", ".json", []).Single().Valid);
        Assert.Throws<FormatException>(() => Imports.FromUri($"otpauth://totp/T?secret={key}&secret={key}"));
    }
}
