using OtpVault.Infrastructure;
using OtpVault.Core;
using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using Xunit;

public class VaultTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory().FullName;
    string Db => Path.Combine(dir, "test.db");
    const string Pw = "test only password", New = "new test password";
    public void Dispose() => Directory.Delete(dir, true);
    [Fact]
    public void BackupChangeAndRestore()
    {
        var a = Samples.Generate(1)[0];
        var copy = Db + ".bak";
        using (var v = Vault.Create(Db, Pw))
        {
            v.Save([a], ["Khác"]);
            v.Backup(copy, Pw);
            Assert.Throws<IOException>(() => v.Backup(copy, Pw));
            Assert.ThrowsAny<CryptographicException>(() => v.ChangePassword(New, Pw));
            v.ChangePassword(Pw, New);
            Assert.Throws<InvalidDataException>(() => v.Save([a, a with { Id = Guid.NewGuid() }], []));
        }
        var raw = File.ReadAllText(Db);
        Assert.DoesNotContain(a.Secret, raw);
        Assert.DoesNotContain(a.Name, raw);
        Assert.ThrowsAny<CryptographicException>(() => Vault.Open(Db, Pw));
        using var check = Vault.Open(Db, New);
        Assert.Equal(a, check.Accounts.Single());
        using var restored = Vault.Restore(copy, Db + ".new", Pw);
        Assert.Equal(a, restored.Accounts.Single());
        Assert.Contains("Khác", restored.Groups);
        Assert.Throws<IOException>(() => Vault.Restore(copy, Db, Pw));
    }
    [Theory]
    [InlineData("DELETE FROM accounts")]
    [InlineData("UPDATE accounts SET payload=randomblob(100)")]
    public void Corruption(string sql)
    {
        using (var v = Vault.Create(Db, Pw)) v.Save(Samples.Generate(1), []);
        using (var db = new SqliteConnection("Pooling=false;Data Source=" + Db))
        {
            db.Open(); using var cmd = db.CreateCommand(); cmd.CommandText = sql; cmd.ExecuteNonQuery();
        }
        Assert.ThrowsAny<CryptographicException>(() => Vault.Open(Db, Pw));
    }
    [Fact]
    public void ConcurrentEditRollsBack()
    {
        using var a = Vault.Create(Db, Pw);
        using var b = Vault.Open(Db, Pw);
        a.Save(Samples.Generate(1), []);
        Assert.Throws<InvalidOperationException>(() => b.Save(Samples.Generate(3), []));
        using var check = Vault.Open(Db, Pw);
        Assert.Single(check.Accounts);
    }
}
