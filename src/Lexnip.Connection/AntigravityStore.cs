using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Lexnip.Connection;

public sealed record AntigravityStatus(bool Connected, string? Email, DateTimeOffset? ExpiresAt);
internal sealed record AntigravityAccount(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt,
    string Project, string Endpoint, string? Email, string ClientId, string ClientSecret, string? GrantId = null);

// Separate from ChatGPT credentials; reuse the protected directory/locking implementation only.
internal sealed class AntigravityStore
{
    static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Lexnip.Antigravity.v1");
    readonly SecureStore protection;
    internal string DataPath => Path.Combine(protection.DirectoryPath, "antigravity.dpapi");
    internal AntigravityStore(string? directory = null) => protection = new(directory ?? Path.Combine(SecureStore.DefaultDirectory, "antigravity"), []);
    internal Task<FileStream> LockAsync(CancellationToken ct) => protection.LockAsync(ct);
    internal AntigravityAccount? Load()
    {
        if (!File.Exists(DataPath)) return null;
        var bytes = ProtectedData.Unprotect(File.ReadAllBytes(DataPath), Entropy, DataProtectionScope.CurrentUser);
        try { return JsonSerializer.Deserialize<AntigravityAccount>(bytes) ?? throw new InvalidDataException("Invalid Antigravity store."); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }
    internal void Save(AntigravityAccount account)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(account);
        byte[] encrypted;
        try { encrypted = ProtectedData.Protect(bytes, Entropy, DataProtectionScope.CurrentUser); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
        var temp = DataPath + "." + Guid.NewGuid() + ".tmp";
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            { file.Write(encrypted); file.Flush(true); }
            File.Move(temp, DataPath, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    internal void Clear() { if (File.Exists(DataPath)) File.Delete(DataPath); }
}
