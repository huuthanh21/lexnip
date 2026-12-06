using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel;

namespace Lexnip.App;

public sealed partial class LexnipApplication
{
#if LEXNIP_DEV || LEXNIP_INSTALLER
    void InitializeStartup(StackPanel panel) { }
    Task RefreshStartupAsync() => Task.CompletedTask;
#else
    ToggleSwitch? startupToggle;
    TextBlock? startupStatus;
    StartupTask? startupTask;
    bool refreshingStartup;

    void InitializeStartup(StackPanel panel)
    {
        var card = new StackPanel { Spacing = 12 };
        card.Children.Add(SettingsDesign.Row("\uE7E8", "Startup"));
        startupToggle = new ToggleSwitch { Header = "Start Lexnip when I sign in", IsEnabled = false };
        startupStatus = SettingsDesign.Text("Checking Windows startup settings…", secondary: true);
        card.Children.Add(startupToggle); card.Children.Add(startupStatus);
        panel.Children.Add(SettingsDesign.Card(card));
        startupToggle.Toggled += async (_, _) =>
        {
            if (refreshingStartup || startupTask is null || quitting) return;
            startupToggle.IsEnabled = false;
            string? failure = null;
            try
            {
                if (startupToggle.IsOn) await startupTask.RequestEnableAsync();
                else startupTask.Disable();
            }
            catch (Exception) { failure = "Could not update startup. Check Windows Settings → Apps → Startup."; }
            await RefreshStartupAsync();
            if (failure is not null && !quitting) startupStatus.Text = failure;
        };
        _ = RefreshStartupAsync();
    }

    async Task RefreshStartupAsync()
    {
        if (startupToggle is null || startupStatus is null || quitting || refreshingStartup) return;
        refreshingStartup = true;
        try
        {
            startupTask ??= await StartupTask.GetAsync("LexnipStartup");
            if (quitting) return;
            startupToggle.IsOn = startupTask.State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
            startupToggle.IsEnabled = !uiPreview && (startupTask.State is StartupTaskState.Enabled or StartupTaskState.Disabled);
            startupStatus.Text = startupTask.State switch
            {
                StartupTaskState.DisabledByUser => "Disabled in Windows. Enable Lexnip in Windows Settings → Apps → Startup.",
                StartupTaskState.DisabledByPolicy or StartupTaskState.EnabledByPolicy => "Startup is managed by your organization.",
                _ => "Lexnip starts quietly in the tray."
            };
        }
        catch (Exception)
        {
            startupToggle.IsEnabled = false;
            startupStatus.Text = "Install or update Lexnip to configure startup.";
        }
        finally { refreshingStartup = false; }
    }
#endif
}
