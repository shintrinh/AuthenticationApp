using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Konscious.Security.Cryptography;
using Microsoft.Data.Sqlite;
using OtpVault.Core;

namespace OtpVault.Infrastructure;

// All persistent payloads, including labels and the list of groups, are encrypted.
// The authenticated index binds every record to its version and prevents silent row removal.
public sealed class Vault : IDisposable
{
    const int MaxRows = 30000;
    const long MaxFile = 256L * 1024 * 1024;
    const string Version = "OTP1/argon2id/65536/3/2";
    readonly SqliteConnection db;
    readonly string path;
    byte[] key = [];
    byte[] salt = [];
    byte[] wrapped = [];
    byte[] index = [];
    string id = "";
    Dictionary<Guid, Account> rows = [];
    Dictionary<Guid, string> hashes = [];
    public IReadOnlyCollection<Account> Accounts => rows.Values;
    public IReadOnlyList<string> Groups { get; private set; } = [];
    record Manifest(Dictionary<Guid, string> Hashes, string[] Groups);

    Vault(string file, SqliteOpenMode mode)
    {
        path = Path.GetFullPath(file);
        db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false, DefaultTimeout = 3 }.ToString());
        try
        {
            db.Open();
            using var cmd = Query("PRAGMA trusted_schema=OFF; PRAGMA temp_store=MEMORY;");
            cmd.ExecuteNonQuery();
        }
        catch { db.Dispose(); throw; }
    }

    SqliteCommand Query(string sql, SqliteTransaction? tx = null, params object[] args)
    {
        var c = db.CreateCommand();
        c.CommandText = sql;
        c.Transaction = tx;
        for (int i = 0; i < args.Length; i++) c.Parameters.AddWithValue("$p" + i, args[i]);
        return c;
    }
    void Execute(string sql, SqliteTransaction tx, params object[] args)
    {
        using var cmd = Query(sql, tx, args);
        if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("Kho đã thay đổi. Vui lòng mở lại.");
    }

    static byte[] Derive(string password, byte[] salt)
    {
        if (password.Length is < 12 or > 512 || string.IsNullOrWhiteSpace(password) || salt.Length != 16)
            throw new ArgumentException("Mật khẩu cần 12–512 ký tự.");
        var bytes = Encoding.UTF8.GetBytes(password);
        try
        {
            using var kdf = new Argon2id(bytes) { Salt = salt, MemorySize = 65536, Iterations = 3, DegreeOfParallelism = 2 };
            return kdf.GetBytes(32);
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }
    byte[] Crypt(byte[] k, byte[] input, string purpose, bool encrypt)
    {
        using var gcm = new AesGcm(k, 16);
        var aad = Encoding.UTF8.GetBytes($"{Version}/{id}/{purpose}");
        if (encrypt)
        {
            var output = new byte[input.Length + 28];
            RandomNumberGenerator.Fill(output.AsSpan(0, 12));
            gcm.Encrypt(output.AsSpan(0, 12), input, output.AsSpan(28), output.AsSpan(12, 16), aad);
            return output;
        }
        if (input.Length < 28) throw new InvalidDataException();
        var plain = new byte[input.Length - 28];
        gcm.Decrypt(input.AsSpan(0, 12), input.AsSpan(28), input.AsSpan(12, 16), plain, aad);
        return plain;
    }
    byte[] Seal<T>(T data, string purpose)
    {
        var plain = JsonSerializer.SerializeToUtf8Bytes(data);
        try { return Crypt(key, plain, purpose, true); }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }
    T Read<T>(byte[] data, string purpose)
    {
        var plain = Crypt(key, data, purpose, false);
        try { return JsonSerializer.Deserialize<T>(plain) ?? throw new InvalidDataException(); }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    public static Vault Create(string path, string password)
    {
        using (var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        Vault? v = null;
        try
        {
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            v = new Vault(path, SqliteOpenMode.ReadWrite) { id = Guid.NewGuid().ToString("N"), salt = RandomNumberGenerator.GetBytes(16), key = RandomNumberGenerator.GetBytes(32) };
            var kek = Derive(password, v.salt);
            try { v.wrapped = v.Crypt(kek, v.key, "key", true); }
            finally { CryptographicOperations.ZeroMemory(kek); }
            v.index = v.Seal(new Manifest([], []), "index");
            using var tx = v.db.BeginTransaction();
            using var create = v.Query("""
                CREATE TABLE vault_meta(singleton INTEGER PRIMARY KEY CHECK(singleton=1),version TEXT,id TEXT,salt BLOB,wrapped BLOB,manifest BLOB);
                CREATE TABLE accounts(id TEXT PRIMARY KEY,payload BLOB NOT NULL);
                """, tx);
            create.ExecuteNonQuery();
            v.Execute("INSERT INTO vault_meta VALUES(1,$p0,$p1,$p2,$p3,$p4)", tx, Version, v.id, v.salt, v.wrapped, v.index);
            tx.Commit();
            return v;
        }
        catch { v?.Dispose(); File.Delete(path); throw; }
    }

    public static Vault Open(string path, string password, bool readOnly = false)
    {
        if (new FileInfo(path).Length is <= 0 or > MaxFile) throw new InvalidDataException();
        var v = new Vault(path, readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWrite);
        try
        {
            using var tx = v.db.BeginTransaction(deferred: true);
            using var schema = v.Query("SELECT count(*) FROM sqlite_schema WHERE sql IS NOT NULL AND (type<>'table' OR name NOT IN ('vault_meta','accounts') OR upper(sql) LIKE '%VIRTUAL%')", tx);
            if ((long)schema.ExecuteScalar()! != 0) throw new InvalidDataException();
            using (var cmd = v.Query("SELECT version,id,salt,wrapped,manifest FROM vault_meta WHERE singleton=1", tx))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read() || r.GetString(0) != Version || !Guid.TryParseExact(r.GetString(1), "N", out _)) throw new InvalidDataException();
                v.id = r.GetString(1); v.salt = (byte[])r[2]; v.wrapped = (byte[])r[3]; v.index = (byte[])r[4];
                if (v.wrapped.Length != 60 || v.index.Length > 12_000_000) throw new InvalidDataException();
            }
            var kek = Derive(password, v.salt);
            try { v.key = v.Crypt(kek, v.wrapped, "key", false); }
            finally { CryptographicOperations.ZeroMemory(kek); }
            var manifest = v.Read<Manifest>(v.index, "index");
            v.hashes = manifest.Hashes; v.Groups = manifest.Groups;
            if (v.hashes.Count > MaxRows) throw new InvalidDataException();
            using (var cmd = v.Query("SELECT id,payload FROM accounts", tx))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    var rid = Guid.ParseExact(r.GetString(0), "N");
                    var blob = (byte[])r[1];
                    if (!v.hashes.TryGetValue(rid, out var expected) || expected != Convert.ToHexString(SHA256.HashData(blob)))
                        throw new CryptographicException();
                    var a = v.Read<Account>(blob, "account/" + rid).Normalize();
                    if (a.Id != rid) throw new InvalidDataException();
                    v.rows.Add(rid, a);
                }
            }
            if (v.rows.Count != v.hashes.Count) throw new CryptographicException();
            tx.Commit();
            return v;
        }
        catch { v.Dispose(); throw; }
    }

    public void Save(IEnumerable<Account> accounts, IEnumerable<string> groups)
    {
        var next = accounts.Select(a => rows.TryGetValue(a.Id, out var old) && old == a ? a : a.Normalize()).ToDictionary(a => a.Id);
        if (next.Count > MaxRows || next.Values.DistinctBy(a => a.Secret).Count() != next.Count) throw new InvalidDataException();
        var labels = groups.Concat(next.Values.Select(a => a.Group)).Select(g => g.Trim()).Where(g => g != "").Distinct().ToArray();
        if (labels.Length > 5000 || labels.Any(g => g.Length > 80 || g.Any(char.IsControl))) throw new InvalidDataException();
        var updated = new Dictionary<Guid, string>(hashes);
        using var tx = db.BeginTransaction();
        foreach (var rid in rows.Keys.Except(next.Keys))
        {
            Execute("DELETE FROM accounts WHERE id=$p0", tx, rid.ToString("N"));
            updated.Remove(rid);
        }
        foreach (var (rid, a) in next)
        {
            if (rows.TryGetValue(rid, out var old) && a == old) continue;
            var blob = Seal(a, "account/" + rid);
            Execute("INSERT OR REPLACE INTO accounts VALUES($p0,$p1)", tx, rid.ToString("N"), blob);
            updated[rid] = Convert.ToHexString(SHA256.HashData(blob));
        }
        var enc = Seal(new Manifest(updated, labels), "index");
        Execute("UPDATE vault_meta SET manifest=$p0 WHERE manifest=$p1 AND wrapped=$p2", tx, enc, index, wrapped);
        using var size = Query("SELECT page_count*page_size FROM pragma_page_count(),pragma_page_size()", tx);
        if ((long)size.ExecuteScalar()! > MaxFile || enc.Length > 12_000_000) throw new InvalidDataException();
        tx.Commit();
        index = enc; rows = next; hashes = updated; Groups = labels;
    }

    public void ChangePassword(string current, string password)
    {
        var previous = Derive(current, salt);
        try { CryptographicOperations.ZeroMemory(Crypt(previous, wrapped, "key", false)); }
        finally { CryptographicOperations.ZeroMemory(previous); }
        var nextSalt = RandomNumberGenerator.GetBytes(16);
        var kek = Derive(password, nextSalt);
        byte[] next;
        try { next = Crypt(kek, key, "key", true); }
        finally { CryptographicOperations.ZeroMemory(kek); }
        using var tx = db.BeginTransaction();
        Execute("UPDATE vault_meta SET salt=$p0,wrapped=$p1 WHERE manifest=$p2 AND wrapped=$p3", tx, nextSalt, next, index, wrapped);
        tx.Commit();
        salt = nextSalt; wrapped = next;
    }

    // Validate the actual snapshot with the supplied password before exposing it.
    public void Backup(string destination, string password)
    {
        var target = Path.GetFullPath(destination);
        if (File.Exists(target) || target == path) throw new IOException();
        var temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temp, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            using (var output = new Vault(temp, SqliteOpenMode.ReadWrite)) db.BackupDatabase(output.db);
            using (var check = Open(temp, password, true))
                if (!index.SequenceEqual(check.index)) throw new InvalidDataException();
            File.Move(temp, target, false);
        }
        finally { File.Delete(temp); }
    }
    public static Vault Restore(string source, string destination, string password)
    {
        using var copy = Open(source, password, true);
        copy.Backup(destination, password);
        return Open(destination, password);
    }
    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(key);
        rows.Clear(); Groups = []; db.Dispose();
    }
}
