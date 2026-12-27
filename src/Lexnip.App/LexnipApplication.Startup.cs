using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel;

namespace Lexnip.App;

public sealed partial class LexnipApplication
{
#if LEXNIP_DEV || LEXNIP_INSTALLER
    UIElement? BuildStartupPage() => null;
    Task RefreshStartupAsync() => Task.CompletedTask;
#else
    ToggleSwitch? startupToggle;
    TextBlock? startupStatus;
    StartupTask? startupTask;
    bool refreshingStartup;

    UIElement BuildStartupPage()
    {
        var page = SettingsDesign.PageContainer("Startup");
        startupToggle = new ToggleSwitch
        {
            OnContent = "",
            OffContent = "",
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = false
        };
        AutomationProperties.SetName(startupToggle, "Start Lexnip when I sign in");
        startupStatus = SettingsDesign.Text("Checking Windows startup settings…", 12, secondary: true);

        page.Children.Add(SettingsDesign.RowCard(
            "\uE7F4",
            "Start Lexnip when I sign in",
            "Checking Windows startup settings…",
            startupToggle,
            descriptionBlock: startupStatus));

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
            if (failure is not null && !quitting)
            {
                startupStatus.Text = failure;
                startupStatus.Visibility = Visibility.Visible;
            }
        };
        _ = RefreshStartupAsync();
        return page;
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
            var note = startupTask.State switch
            {
                StartupTaskState.DisabledByUser => "Disabled in Windows. Enable Lexnip in Windows Settings → Apps → Startup.",
                StartupTaskState.DisabledByPolicy or StartupTaskState.EnabledByPolicy => "Startup is managed by your organization.",
                _ => "Starts quietly in the system tray"
            };
            startupStatus.Text = note;
            startupStatus.Visibility = Visibility.Visible;
        }
        catch (Exception)
        {
            startupToggle.IsEnabled = false;
            startupStatus.Text = "Install or update Lexnip to configure startup.";
            startupStatus.Visibility = Visibility.Visible;
        }
        finally { refreshingStartup = false; }
    }
#endif
}
