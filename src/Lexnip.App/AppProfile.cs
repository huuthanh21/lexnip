namespace Lexnip.App;

internal static class AppProfile
{
#if LEXNIP_DEV
    internal const string Name = "Lexnip Dev", DirectoryName = ".lexnip-dev";
    internal const string MutexName = "Local\\Lexnip.Dev", TrayClass = "LexnipDevTray";
    internal const bool DefaultShift = true;
#else
    internal const string Name = "Lexnip", DirectoryName = ".lexnip";
    // Retain the accepted release singleton and protected user profile.
    internal const string MutexName = "Local\\Lexnip.OverlayPrototype", TrayClass = "LexnipTray";
    internal const bool DefaultShift = false;
#endif
    internal static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), DirectoryName);
    internal static ActivationShortcut DefaultShortcut => new(Shift: DefaultShift);
    internal static string LogPath => Path.Combine(DataDirectory, "logs", "lexnip-diagnostics.log");
}
