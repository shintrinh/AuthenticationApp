using System.Diagnostics;
using OtpVault.Core;
using OtpVault.Desktop;
using OtpVault.Infrastructure;
using Xunit;
using Xunit.Abstractions;

public class VolumeTests(ITestOutputHelper log)
{
    [Fact]
    public void TenThousandAccounts()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var file = Path.Combine(dir.FullName, "volume.db");
            const string pw = "only for testing";
            var accounts = Samples.Generate(10000);
            using (var v = Vault.Create(file, pw))
            {
                var t = Stopwatch.StartNew();
                v.Save(accounts, []);
                log.WriteLine($"Save {t.ElapsedMilliseconds} ms");
                v.Backup(file + ".backup", pw);
            }
            var watch = Stopwatch.StartNew();
            using var open = Vault.Restore(file + ".backup", file + ".restored", pw);
            log.WriteLine($"Restore with verification {watch.ElapsedMilliseconds} ms");
            Assert.Equal(10000, open.Accounts.Count);
            Assert.Equal(accounts.OrderBy(a => a.Id), open.Accounts.OrderBy(a => a.Id));
            var vm = new VaultViewModel(); vm.Load(open.Accounts, open.Groups);
            var times = new List<double>();
            for (int i = 0; i < 100; i++)
            {
                vm.Query = $"demo{i + 1}@";
                watch.Restart();
                var result = vm.Filter();
                times.Add(watch.Elapsed.TotalMilliseconds);
                Assert.Single(result);
            }
            log.WriteLine($"Filter P95 {times.Order().ElementAt(94):F2} ms (no rendering)");
        }
        finally { dir.Delete(true); }
    }
}
