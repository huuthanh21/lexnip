using Lexnip.App.Platform;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    static void RunGamepadStorageChecks()
    {
        var directory = Path.Combine(Path.GetTempPath(), "Lexnip-gamepad-check-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "gamepad.json");
            var settings = new GamepadSettings(path);
            var shortcut = new GamepadShortcut(true, GamepadButtons.LB | GamepadButtons.RB);
            settings.Save(shortcut);
            Check(new GamepadSettings(path).Load() == shortcut, "gamepad shortcut persists through a fresh settings instance");
            using (var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Check(settings.Load() == new GamepadShortcut(), "locked gamepad settings use the disabled Guide default");
            Check(settings.Load() == shortcut, "gamepad settings remain intact after a sharing violation");
            File.WriteAllText(path, "{broken");
            Check(settings.Load() == new GamepadShortcut(), "malformed gamepad settings use the disabled Guide default");
        }
        finally { Directory.Delete(directory, true); }
    }
}
