using System.Globalization;
using System.Text.Json;
using CsvHelper;
using CsvHelper.Configuration;

namespace OtpVault.Core;

public record ImportItem(int Row, Account? Value, string Status)
{
    public bool Valid => Value != null;
    public override string ToString() => Value is null ? $"{Row}  ·  {Status}" :
        $"{Row}  ·  {Value.Issuer}  ·  {Value.Name}  ·  {Status}";
}

public static class Imports
{
    public const int MaxBytes = 8 * 1024 * 1024;
    public static List<ImportItem> Parse(string text, string extension, IEnumerable<Account> existing)
    {
        if (text.Length > MaxBytes) throw new InvalidDataException();
        var result = new List<ImportItem>();
        var seen = existing.Select(a => a.Secret).ToHashSet();
        var names = existing.Select(a => (a.Issuer, a.Name)).ToHashSet();
        void Add(int row, Func<Account> read)
        {
            if (result.Count >= 20000) throw new InvalidDataException();
            try
            {
                var a = read().Normalize();
                if (!seen.Add(a.Secret)) result.Add(new(row, null, "Bỏ qua khóa trùng"));
                else result.Add(new(row, a, names.Add((a.Issuer, a.Name)) ? "Hợp lệ" : "Trùng tên, khác khóa"));
            }
            catch (FormatException e) { result.Add(new(row, null, e.Message)); }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or CsvHelperException or KeyNotFoundException)
            { result.Add(new(row, null, "Sai định dạng")); }
        }
        text = text.Trim().TrimStart('\uFEFF');
        if (extension == ".json" || text.StartsWith('[') || text.StartsWith('{'))
        {
            using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 8 });
            var root = doc.RootElement;
            void Read(JsonElement e)
            {
                Add(result.Count + 1, () =>
                {
                    if (e.ValueKind != JsonValueKind.Object) throw new FormatException("Cần một đối tượng JSON.");
                    var fields = e.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.ToString(), StringComparer.OrdinalIgnoreCase);
                    return FromFields(fields);
                });
            }
            if (root.ValueKind == JsonValueKind.Array) foreach (var e in root.EnumerateArray()) Read(e);
            else if (root.TryGetProperty("secret", out _)) Read(root);
            else foreach (var p in root.EnumerateObject()) Read(p.Value);
        }
        else if (extension == ".csv")
        {
            using var csv = new CsvReader(new StringReader(text), new CsvConfiguration(CultureInfo.InvariantCulture)
            { MaxFieldSize = 4096, ExceptionMessagesContainRawData = false, DetectColumnCountChanges = true });
            if (!csv.Read()) throw new InvalidDataException();
            csv.ReadHeader();
            var header = csv.HeaderRecord!;
            if (!header.Contains("secret", StringComparer.OrdinalIgnoreCase)) throw new InvalidDataException();
            while (csv.Read()) Add(csv.Parser.Row, () => FromFields(header.ToDictionary(h => h, h => csv.GetField(h) ?? "", StringComparer.OrdinalIgnoreCase)));
        }
        else
        {
            using var reader = new StringReader(text);
            int n = 0;
            while (reader.ReadLine() is { } line)
            {
                if (++n > 20000) throw new InvalidDataException();
                if (string.IsNullOrWhiteSpace(line)) continue;
                Add(n, () => line.Trim().StartsWith("otpauth:", StringComparison.OrdinalIgnoreCase)
                    ? FromUri(line.Trim()) : new Account(Guid.NewGuid(), "", $"Tài khoản {n}", line));
            }
        }
        return result;
    }

    static Account FromFields(Dictionary<string, string> d)
    {
        string Get(string key, string fallback = "") => d.TryGetValue(key, out var s) && s != "" ? s : fallback;
        int Number(string key, int fallback) => !d.ContainsKey(key) ? fallback :
            int.TryParse(d[key], out var n) ? n : throw new FormatException("Thông số số học không hợp lệ.");
        if (d.ContainsKey("data") || !Get("encrypted", "false").Equals("false", StringComparison.OrdinalIgnoreCase))
            throw new FormatException("Bản sao mã hóa của tiện ích chưa được hỗ trợ.");
        if (!Get("type", "totp").Equals("totp", StringComparison.OrdinalIgnoreCase))
            throw new FormatException("Chỉ hỗ trợ TOTP.");
        return new Account(Guid.NewGuid(), Get("issuer"), Get("account", Get("name", Get("issuer"))), Get("secret"),
            Get("group"), Get("notes"), Get("algorithm", "SHA1"), Number("digits", 6), Number("period", 30),
            Get("pinned").Equals("true", StringComparison.OrdinalIgnoreCase));
    }

    public static Account FromUri(string input)
    {
        if (!Uri.TryCreate(input, UriKind.Absolute, out var uri) || uri.Scheme != "otpauth" || uri.Host != "totp"
            || uri.Fragment != "" || uri.UserInfo != "" || uri.Query.Length <= 1) throw new FormatException("Liên kết TOTP không hợp lệ.");
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in uri.Query[1..].Split('&'))
        {
            var pair = item.Split('=', 2);
            if (pair.Length != 2 || !fields.TryAdd(Uri.UnescapeDataString(pair[0]), Uri.UnescapeDataString(pair[1])))
                throw new FormatException("Tham số thiếu hoặc trùng lặp.");
        }
        var label = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')).Split(':', 2);
        if (label.Length == 2 && fields.TryGetValue("issuer", out var issuer) && issuer.Trim() != label[0].Trim())
            throw new FormatException("Dịch vụ trong nhãn và tham số không khớp.");
        if (label.Length == 2) fields["issuer"] = label[0];
        fields["account"] = label[^1];
        return FromFields(fields).Normalize();
    }
}
