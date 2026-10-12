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
#if LEXNIP_DEV
    const string ProfileDirectory = ".lexnip-dev";
#else
    const string ProfileDirectory = ".lexnip";
#endif
    internal static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ProfileDirectory, "connection");
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Lexnip.Connection.v1");
    internal string DirectoryPath { get; }
    internal string DataPath => Path.Combine(DirectoryPath, "accounts.dpapi");
    private readonly string[] legacyDirectories;

    internal SecureStore(string? directory = null, string[]? legacyDirectories = null)
    {
        DirectoryPath = directory ?? DefaultDirectory;
        this.legacyDirectories = legacyDirectories ?? (directory is null ? LegacyDirectories() : []);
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
        if (!File.Exists(DataPath)) return MigrateLegacy() ?? new SavedState();
        return Read(DataPath);
    }

    private static SavedState Read(string path)
    {
        var plaintext = ProtectedData.Unprotect(File.ReadAllBytes(path), Entropy, DataProtectionScope.CurrentUser);
        try { return JsonSerializer.Deserialize<SavedState>(plaintext) ?? throw new InvalidDataException("Invalid connection store."); }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }

    private static string[] LegacyDirectories()
    {
#if LEXNIP_DEV
        return [];
#else
        var local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "Local");
        var paths = new List<string> { Path.Combine(local, "Lexnip", "Connection") };
        var packages = Path.Combine(local, "Packages");
        if (Directory.Exists(packages))
            foreach (var package in Directory.EnumerateDirectories(packages, "OpenAI.Codex_*"))
                // Only Lexnip's dedicated legacy file, never the parent application's credentials.
                paths.Add(Path.Combine(package, "LocalCache", "Local", "Lexnip", "Connection"));
        return paths.ToArray();
#endif
    }

    private SavedState? MigrateLegacy()
    {
        SavedState? selected = null;
        DateTime selectedTime = DateTime.MinValue;
        var leases = new List<FileStream>();
        var seenEncryptedFiles = new List<byte[]>();
        try
        {
            foreach (var directory in legacyDirectories.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var path = Path.Combine(directory, "accounts.dpapi");
                if (!File.Exists(path) || Path.GetFullPath(path).Equals(Path.GetFullPath(DataPath), StringComparison.OrdinalIgnoreCase)) continue;
                // AppData virtualization can expose one legacy file through two names.
                // Identical encrypted documents need only one source lease.
                if (seenEncryptedFiles.Any(bytes => bytes.AsSpan().SequenceEqual(File.ReadAllBytes(path)))) continue;
                try { leases.Add(new FileStream(Path.Combine(directory, "session.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)); }
                catch (IOException)
                {
                    throw new ConnectionFailure("connection", "legacy_connection_busy", "Close the older Lexnip instance, then retry connection migration.");
                }
                var candidate = Read(path);
                seenEncryptedFiles.Add(File.ReadAllBytes(path));
                if (candidate.Accounts.Count == 0) continue;
                if (!candidate.HostId.StartsWith("urn:uuid:", StringComparison.Ordinal) ||
                    !Guid.TryParse(candidate.HostId[9..], out _) ||
                    candidate.Accounts.Any(a => string.IsNullOrWhiteSpace(a.ClientId) || string.IsNullOrWhiteSpace(a.Subject)) ||
                    candidate.Accounts.Select(a => a.ClientId).Distinct().Count() != candidate.Accounts.Count ||
                    !candidate.Accounts.Any(a => a.ClientId == candidate.ActiveClientId))
                    throw new ConnectionFailure("connection", "invalid_legacy_connection", "The saved Lexnip connection could not be validated. Preserve it and reconnect through Settings.");
                if (selected is not null && (selected.HostId != candidate.HostId ||
                    !selected.Accounts.Select(a => (a.ClientId, a.Subject)).OrderBy(a => a.ClientId)
                        .SequenceEqual(candidate.Accounts.Select(a => (a.ClientId, a.Subject)).OrderBy(a => a.ClientId))))
                    throw new ConnectionFailure("connection", "ambiguous_legacy_connection", "Multiple different legacy Lexnip connections exist. Choose the intended connection before migration.");
                var modified = File.GetLastWriteTimeUtc(path);
                if (selected is null || modified > selectedTime) { selected = candidate; selectedTime = modified; }
            }
            if (selected is not null) Save(selected);
            return selected;
        }
        finally { foreach (var lease in leases) lease.Dispose(); }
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
