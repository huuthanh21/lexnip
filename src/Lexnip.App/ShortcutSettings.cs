using System.Text.Json;
namespace Lexnip.App;

internal sealed class ShortcutSettings(string? path = null)
{
    internal static string DefaultPath => Path.Combine(AppProfile.DataDirectory, "settings.json");
    readonly string path = path ?? DefaultPath;
    internal static bool IsValid(ActivationShortcut value) => value.Button is >= 1 and <= 5 &&
        (value.Button >= 3 || value.Control || value.Alt || value.Shift || value.Windows);
    internal ActivationShortcut Load()
    {
        if (!File.Exists(path)) return AppProfile.DefaultShortcut;
        try { var value = JsonSerializer.Deserialize<ActivationShortcut>(File.ReadAllText(path)); return value is not null && IsValid(value) ? value : AppProfile.DefaultShortcut; }
        catch (JsonException) { return AppProfile.DefaultShortcut; }
    }
    internal void Save(ActivationShortcut value)
    {
        if (!IsValid(value)) throw new ArgumentException("Left and Right require a modifier.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        try { File.WriteAllText(temp, JsonSerializer.Serialize(value)); File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    internal static string Display(ActivationShortcut value) => string.Join(" + ",
        new[] { value.Control ? "Ctrl" : null, value.Alt ? "Alt" : null, value.Shift ? "Shift" : null,
            value.Windows ? "Win" : null, new[] { "", "Left-click", "Right-click", "Middle-click", "Mouse Back", "Mouse Forward" }[value.Button] }.Where(x => x is not null));
}
