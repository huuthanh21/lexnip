using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;

namespace Lexnip.Connection;

// One encrypted document keeps host identity, account/client mappings and rotating credentials atomic.
// An exclusive file handle serializes reads/refreshes across processes, without thread-affine mutexes.
internal sealed class SecureStore
{
    internal static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "Local", "Lexnip", "Connection");
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Lexnip.Connection.v1");
    internal string DirectoryPath { get; }
    internal string DataPath => Path.Combine(DirectoryPath, "accounts.dpapi");

    internal SecureStore(string? directory = null)
    {
        DirectoryPath = directory ?? DefaultDirectory;
        Directory.CreateDirectory(DirectoryPath);
        var sid = WindowsIdentity.GetCurrent().User ?? throw new InvalidOperationException("Windows identity unavailable.");
        var acl = new DirectorySecurity();
        acl.SetOwner(sid);
        acl.SetAccessRuleProtection(true, false);
        acl.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(DirectoryPath).SetAccessControl(acl);
    }

    internal async Task<FileStream> LockAsync(CancellationToken ct)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            try { return new FileStream(Path.Combine(DirectoryPath, "session.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) when (DateTimeOffset.UtcNow < deadline) { await Task.Delay(100, ct); }
        }
    }

    internal SavedState Load()
    {
        if (!File.Exists(DataPath)) return new SavedState();
        var plaintext = ProtectedData.Unprotect(File.ReadAllBytes(DataPath), Entropy, DataProtectionScope.CurrentUser);
        try { return JsonSerializer.Deserialize<SavedState>(plaintext) ?? throw new InvalidDataException("Invalid connection store."); }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }

    internal void Save(SavedState state)
    {
        var plaintext = JsonSerializer.SerializeToUtf8Bytes(state);
        byte[] encrypted;
        try { encrypted = ProtectedData.Protect(plaintext, Entropy, DataProtectionScope.CurrentUser); }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
        var temp = Path.Combine(DirectoryPath, Guid.NewGuid() + ".tmp");
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            { file.Write(encrypted); file.Flush(true); }
            File.Move(temp, DataPath, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
