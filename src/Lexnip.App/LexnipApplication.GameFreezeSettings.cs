using Microsoft.UI.Xaml.Controls;

namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    void InitializeGameFreezeSettings(StackPanel panel)
    {
        var settings = new GameFreezeSettings();
        bool enabled = !uiPreview && !smoke && !settingsSmoke && settings.Load();
        Overlay!.SetFreezeGameDuringLookup(enabled);
        var card = new StackPanel { Spacing = 12 };
        var toggle = new ToggleSwitch { Header = "Freeze game during lookup", IsOn = enabled, IsEnabled = !uiPreview };
        var feedback = new InfoBar { IsClosable = true, Severity = InfoBarSeverity.Error };
        card.Children.Add(toggle);
        card.Children.Add(SettingsDesign.Text(
            "Temporarily suspends the foreground app during mouse and controller lookups. Use for offline games.", secondary: true));
        card.Children.Add(feedback);
        panel.Children.Add(SettingsDesign.Card(card));
        toggle.Toggled += (_, _) =>
        {
            if (quitting || toggle.IsOn == enabled) return;
            try
            {
                settings.Save(toggle.IsOn);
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
