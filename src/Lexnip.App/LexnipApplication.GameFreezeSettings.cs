using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    void InitializeGameFreezeSettings(StackPanel page)
    {
        var freezeSettings = new GameFreezeSettings();
        bool enabled = !uiPreview && !smoke && !settingsSmoke && freezeSettings.Load();
        Overlay!.SetFreezeGameDuringLookup(enabled);

        page.Children.Add(SettingsDesign.SectionLabel("Games"));

        var toggle = new ToggleSwitch
        {
            IsOn = enabled,
            OnContent = "",
            OffContent = "",
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = !uiPreview
        };
        AutomationProperties.SetName(toggle, "Freeze game during lookup");

        var feedback = new InfoBar
        {
            IsOpen = false,
            IsClosable = true,
            Severity = InfoBarSeverity.Error,
            Margin = new Thickness(34, 8, 0, 0)
        };

        page.Children.Add(SettingsDesign.RowCard(
            "\uE769",
            "Freeze game during lookup",
            "Suspends the foreground app for offline games",
            toggle,
            feedback));

        toggle.Toggled += (_, _) =>
        {
            if (quitting || toggle.IsOn == enabled) return;
            try
            {
                freezeSettings.Save(toggle.IsOn);
                enabled = toggle.IsOn;
                Overlay.SetFreezeGameDuringLookup(enabled);
                feedback.IsOpen = false;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                toggle.IsOn = enabled;
                feedback.Message = "Could not save game freeze settings. Try again.";
                feedback.IsOpen = true;
            }
        };
    }
}
