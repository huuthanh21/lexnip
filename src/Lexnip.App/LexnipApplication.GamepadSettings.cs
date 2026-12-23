using Lexnip.App.Platform;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    readonly GamepadSettings gamepadSettings = new();

    void InitializeGamepadSettings(StackPanel panel)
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
        var card = new StackPanel { Spacing = 16 };
        card.Children.Add(SettingsDesign.Row("\uE7FC", "Gamepad shortcut"));
        card.Children.Add(SettingsDesign.Text("Connect one Xbox controller. Choose Guide alone, one button, or two buttons together. Pick a shortcut that does nothing in the game.", secondary: true));
        card.Children.Add(SettingsDesign.Text("If Guide opens Game Bar or Steam, disable its Guide handling.", secondary: true));
        card.Children.Add(SettingsDesign.Text("Press A to look up a word or hold A and move the left stick to select a phrase.", secondary: true));
        var enabled = new CheckBox { Content = "Enable gamepad shortcut", IsChecked = current.Enabled };
        var first = new ComboBox { Header = "Button", Width = 180, HorizontalAlignment = HorizontalAlignment.Left };
        var second = new ComboBox { Header = "Second button (optional)", Width = 180, HorizontalAlignment = HorizontalAlignment.Left };
        second.Items.Add("None");
        foreach (var choice in choices) first.Items.Add(choice.Name);
        foreach (var choice in choices.Skip(1)) second.Items.Add(choice.Name);
        var selected = choices.Where(c => (current.Buttons & c.Button) != 0).ToArray();
        first.SelectedIndex = Array.FindIndex(choices, c => c.Button == selected[0].Button);
        second.SelectedIndex = selected.Length > 1 ? Array.FindIndex(choices, c => c.Button == selected[1].Button) : 0;
        var apply = new Button { Content = "Apply gamepad shortcut", IsEnabled = !uiPreview && !smoke && !settingsSmoke && !selectionSmoke };
        apply.Click += (_, _) =>
        {
            var firstButton = choices[first.SelectedIndex].Button;
            var secondButton = second.SelectedIndex == 0 ? GamepadButtons.None : choices[second.SelectedIndex].Button;
            var value = new GamepadShortcut(enabled.IsChecked == true, firstButton | secondButton);
            if ((secondButton != GamepadButtons.None && firstButton == secondButton) || !GamepadSettings.IsValid(value))
            {
                ShowFeedback("Choose Guide alone or one or two different ordinary buttons.", InfoBarSeverity.Error);
                return;
            }
            try
            {
                Overlay!.SetGamepadShortcut(value, () => gamepadSettings.Save(value));
                ShowFeedback("Gamepad shortcut saved.", InfoBarSeverity.Success);
            }
            catch (InvalidOperationException) { ShowFeedback("Gamepad shortcut is unavailable on this system.", InfoBarSeverity.Error); }
            catch (IOException) { ShowFeedback("Could not save gamepad shortcut. Try again.", InfoBarSeverity.Error); }
            catch (UnauthorizedAccessException) { ShowFeedback("Settings storage is unavailable.", InfoBarSeverity.Error); }
        };
        card.Children.Add(enabled); card.Children.Add(first); card.Children.Add(second); card.Children.Add(apply); card.Children.Add(feedback);
        panel.Children.Add(SettingsDesign.Card(card));
    }
}
