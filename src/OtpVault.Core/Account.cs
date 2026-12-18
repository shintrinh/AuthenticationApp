using OtpNet;
using System.Security.Cryptography;
using System.Text;

namespace OtpVault.Core;

public sealed record Account(Guid Id, string Issuer, string Name, string Secret,
    string Group = "", string Notes = "", string Algorithm = "SHA1", int Digits = 6,
    int Period = 30, bool Favorite = false, long LastUsed = 0)
{
    public override string ToString() => "[TOTP]";
    public Account Normalize()
    {
        if (Id == Guid.Empty || string.IsNullOrWhiteSpace(Name) || Name.Length > 200 ||
            Issuer.Length > 100 || Group.Length > 80 || Notes.Length > 1000 ||
            Name.Concat(Issuer).Concat(Group).Any(char.IsControl))
            throw new FormatException("Kiểm tra tên tài khoản, dịch vụ, nhóm và ghi chú.");
        var algo = Algorithm.Trim().Replace("-", "").ToUpperInvariant();
        if (algo is not ("SHA1" or "SHA256" or "SHA512") || Digits is not (6 or 8)
            || Period is < 5 or > 3600)
            throw new FormatException("Cần SHA1/256/512, 6 hoặc 8 số, chu kỳ 5–3600 giây.");
        var s = Secret.Replace(" ", "").Trim().TrimEnd('=').ToUpperInvariant();
        if (s.Length is < 16 or > 1024 || s.Any(c => !(c is >= 'A' and <= 'Z' or >= '2' and <= '7'))
            || s.Length % 8 is 1 or 3 or 6)
            throw new FormatException("Khóa Base32 không hợp lệ hoặc dưới 80 bit.");
        var bytes = Base32Encoding.ToBytes(s);
        try
        {
            if (Base32Encoding.ToString(bytes).TrimEnd('=') != s)
                throw new FormatException("Kiểm tra các ký tự cuối khóa Base32.");
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
        return this with { Name = Name.Trim(), Issuer = Issuer.Trim(), Group = Group.Trim(), Secret = s, Algorithm = algo };
    }

    public string Code(DateTimeOffset time)
    {
        var key = Base32Encoding.ToBytes(Secret);
        try
        {
            return new Totp(key, Period, Enum.Parse<OtpHashMode>(Algorithm, true), Digits)
                .ComputeTotp(time.UtcDateTime);
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    public int Remaining(DateTimeOffset time) => Period - (int)(time.ToUnixTimeSeconds() % Period);
    public string SearchKey() => string.Join(' ', Issuer, Name, Notes, Group).Normalize(NormalizationForm.FormC);
}

public static class Samples
{
    public static List<Account> Generate(int count)
    {
        string[] names = ["GitHub", "Google", "Microsoft", "Figma", "Dropbox", "GitLab", "Notion", "Slack"];
        return Enumerable.Range(0, count).Select(i =>
            new Account(Guid.NewGuid(), names[i % names.Length], $"demo{i + 1}@example.org",
                Base32Encoding.ToString(RandomNumberGenerator.GetBytes(20)), i % 3 == 1 ? "Cá nhân" : "Công việc",
                Favorite: i is 0 or 3)).ToList();
    }
}
