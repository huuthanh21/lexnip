using System.Text.Json;

namespace Lexnip.App;

internal sealed class GameFreezeSettings(string? path = null)
{
    readonly string path = path ?? Path.Combine(AppProfile.DataDirectory, "game-freeze.json");

    internal bool Load()
    {
        try { return File.Exists(path) && JsonSerializer.Deserialize<bool>(File.ReadAllText(path)); }
        catch (JsonException) { return false; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    internal void Save(bool enabled)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid() + ".tmp";
        try { File.WriteAllText(temporary, JsonSerializer.Serialize(enabled)); File.Move(temporary, path, true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
