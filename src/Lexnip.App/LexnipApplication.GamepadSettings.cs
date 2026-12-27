using Lexnip.App.Platform;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    readonly GamepadSettings gamepadSettings = new();

    void InitializeGamepadSettings(StackPanel page)
    {
        var current = gamepadSettings.Load();
        var runtimeAvailable = !uiPreview && !smoke && !settingsSmoke && !selectionSmoke;
        var feedback = new InfoBar { IsOpen = false, IsClosable = true };
        void ShowFeedback(string message, InfoBarSeverity severity)
        { feedback.Message = message; feedback.Severity = severity; feedback.IsOpen = true; }

        if (runtimeAvailable && current.Enabled)
        {
            try { Overlay!.SetGamepadShortcut(current); }
            catch (InvalidOperationException) { ShowFeedback("Gamepad shortcut is unavailable on this system.", InfoBarSeverity.Error); }
        }

        var choices = new (string Name, GamepadButtons Button)[]
        {
            ("Guide", GamepadButtons.Guide), ("Up", GamepadButtons.Up), ("Down", GamepadButtons.Down),
            ("Left", GamepadButtons.Left), ("Right", GamepadButtons.Right), ("Start", GamepadButtons.Start),
            ("Back", GamepadButtons.Back), ("L3", GamepadButtons.L3), ("R3", GamepadButtons.R3),
            ("LB", GamepadButtons.LB), ("RB", GamepadButtons.RB), ("A", GamepadButtons.A),
            ("B", GamepadButtons.B), ("X", GamepadButtons.X), ("Y", GamepadButtons.Y)
        };

        var toggle = new ToggleSwitch
        {
            IsOn = current.Enabled,
            OnContent = "",
            OffContent = "",
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = runtimeAvailable
        };
        AutomationProperties.SetName(toggle, "Enable gamepad shortcut");

        var disclosure = new SettingsDisclosureBody { IsOpen = current.Enabled };
        var inner = new StackPanel { Spacing = 10, Margin = new Thickness(34, 12, 0, 0) };
        inner.Children.Add(new Border { Style = (Style)Resources["SettingsDividerStyle"] });

        var first = new ComboBox { Width = 148 };
        var second = new ComboBox { Width = 160 };
        second.Items.Add("None");
        foreach (var choice in choices) first.Items.Add(choice.Name);
        foreach (var choice in choices.Skip(1)) second.Items.Add(choice.Name);
        var selected = choices.Where(c => (current.Buttons & c.Button) != 0).ToArray();
        first.SelectedIndex = selected.Length > 0 ? Array.FindIndex(choices, c => c.Button == selected[0].Button) : 0;
        second.SelectedIndex = selected.Length > 1 ? Array.FindIndex(choices, c => c.Button == selected[1].Button) : 0;

        var firstField = new StackPanel { Spacing = 4 };
        firstField.Children.Add(SettingsDesign.Text("Button", 12, secondary: true));
        firstField.Children.Add(first);

        var secondField = new StackPanel { Spacing = 4 };
        secondField.Children.Add(SettingsDesign.Text("Second button (optional)", 12, secondary: true));
        secondField.Children.Add(second);

        var apply = new Button { Content = "Apply", VerticalAlignment = VerticalAlignment.Bottom, IsEnabled = runtimeAvailable };

        bool ApplyGamepad(bool enabled, bool showSuccess)
        {
            var firstButton = choices[first.SelectedIndex].Button;
            var secondButton = second.SelectedIndex == 0 ? GamepadButtons.None : choices[second.SelectedIndex].Button;
            var value = new GamepadShortcut(enabled, firstButton | secondButton);
            if ((secondButton != GamepadButtons.None && firstButton == secondButton) || !GamepadSettings.IsValid(value))
            {
                ShowFeedback("Choose Guide alone or one or two different ordinary buttons.", InfoBarSeverity.Error);
                return false;
            }
            try
            {
                Overlay!.SetGamepadShortcut(value, () => gamepadSettings.Save(value));
                current = value;
                if (showSuccess) ShowFeedback("Gamepad shortcut saved.", InfoBarSeverity.Success);
                else feedback.IsOpen = false;
                return true;
            }
            catch (InvalidOperationException) { ShowFeedback("Gamepad shortcut is unavailable on this system.", InfoBarSeverity.Error); }
            catch (IOException) { ShowFeedback("Could not save gamepad shortcut. Try again.", InfoBarSeverity.Error); }
            catch (UnauthorizedAccessException) { ShowFeedback("Settings storage is unavailable.", InfoBarSeverity.Error); }
            return false;
        }

        apply.Click += (_, _) => ApplyGamepad(toggle.IsOn, showSuccess: true);

        bool revertingToggle = false;
        toggle.Toggled += (_, _) =>
        {
            if (revertingToggle || quitting || !runtimeAvailable) return;
            disclosure.IsOpen = toggle.IsOn;
            if (!ApplyGamepad(toggle.IsOn, showSuccess: false) && !toggle.IsOn)
            {
                revertingToggle = true;
                toggle.IsOn = current.Enabled;
                disclosure.IsOpen = current.Enabled;
                revertingToggle = false;
            }
        };

        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.Children.Add(firstField);
        Grid.SetColumn(secondField, 1);
        row.Children.Add(secondField);
        Grid.SetColumn(apply, 3);
        row.Children.Add(apply);

        inner.Children.Add(row);
        inner.Children.Add(feedback);
        disclosure.Children.Add(inner);

        page.Children.Add(SettingsDesign.RowCard(
            "\uE7FC",
            "Gamepad shortcut",
            "Xbox controller",
            toggle,
            disclosure));
    }
}
