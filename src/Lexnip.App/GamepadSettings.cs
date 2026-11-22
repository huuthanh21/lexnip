using System.Numerics;
using System.Text.Json;
using Lexnip.App.Platform;

namespace Lexnip.App;

internal sealed record GamepadShortcut(bool Enabled = false, GamepadButtons Buttons = GamepadButtons.Guide);

internal sealed class GamepadSettings(string? path = null)
{
    internal static string DefaultPath => Path.Combine(AppProfile.DataDirectory, "gamepad.json");
    readonly string path = path ?? DefaultPath;
    const GamepadButtons Ordinary = GamepadButtons.Up | GamepadButtons.Down | GamepadButtons.Left | GamepadButtons.Right |
        GamepadButtons.Start | GamepadButtons.Back | GamepadButtons.L3 | GamepadButtons.R3 | GamepadButtons.LB |
        GamepadButtons.RB | GamepadButtons.A | GamepadButtons.B | GamepadButtons.X | GamepadButtons.Y;

    internal static bool IsValid(GamepadShortcut value)
    {
        if (value is null) return false;
        if (value.Buttons == GamepadButtons.Guide) return true;
        var buttons = (ushort)value.Buttons;
        return (value.Buttons & ~Ordinary) == 0 && BitOperations.PopCount((uint)buttons) is 1 or 2;
    }

    internal GamepadShortcut Load()
    {
        if (!File.Exists(path)) return new();
        try { var value = JsonSerializer.Deserialize<GamepadShortcut>(File.ReadAllText(path)); return value is not null && IsValid(value) ? value : new(); }
        catch (JsonException) { return new(); }
        catch (IOException) { return new(); }
        catch (UnauthorizedAccessException) { return new(); }
    }

    internal void Save(GamepadShortcut value)
    {
        if (!IsValid(value)) throw new ArgumentException("Choose Guide or one or two ordinary buttons.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        try { File.WriteAllText(temp, JsonSerializer.Serialize(value)); File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
