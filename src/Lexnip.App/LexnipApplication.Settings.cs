using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    readonly CancellationTokenSource settingsLifetime = new();
    readonly ShortcutSettings settings = new();
    TextBlock shortcutStatus = null!;
    InfoBar shortcutFeedback = null!;
    ComboBox shortcutButton = null!;
    partial void InitializeSettings(StackPanel panel)
    {
        InitializeAccountSettings(panel);
        var shortcut = settings.Load(); Overlay!.SetShortcut(shortcut);
        var activation = new StackPanel { Spacing = 16 };
        activation.Children.Add(SettingsDesign.Row("\uE962", "Lookup shortcut"));
        shortcutStatus = SettingsDesign.Text("Current shortcut: " + ShortcutSettings.Display(shortcut), secondary: true);
        activation.Children.Add(shortcutStatus);
        activation.Children.Add(SettingsDesign.Text("Use the shortcut away from text to enter selection mode. Click a word or drag to select a phrase.", secondary: true));
        var button = new ComboBox { Width = 180, Header = "Mouse button", HorizontalAlignment = HorizontalAlignment.Left };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, "Activation mouse button");
        shortcutButton = button;
        foreach (var name in new[] { "Left", "Right", "Middle", "Back", "Forward" }) button.Items.Add(name);
        button.SelectedIndex = shortcut.Button - 1;
        var ctrl = new CheckBox { Content = "Ctrl", IsChecked = shortcut.Control };
        var alt = new CheckBox { Content = "Alt", IsChecked = shortcut.Alt };
        var shift = new CheckBox { Content = "Shift", IsChecked = shortcut.Shift };
        var win = new CheckBox { Content = "Windows", IsChecked = shortcut.Windows };
        activation.Children.Add(button);
        var row = new Grid { ColumnSpacing = 12 };
        int column = 0;
        foreach (var child in new[] { ctrl, alt, shift, win })
        {
            row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
            Grid.SetColumn(child, column++); row.Children.Add(child);
        }
        activation.Children.Add(row);
        var apply = new Button { Content = "Apply shortcut" };
        shortcutFeedback = new InfoBar { IsOpen = false, IsClosable = true };
        apply.Click += (_, _) =>
        {
            var value = new ActivationShortcut(button.SelectedIndex + 1, ctrl.IsChecked == true, alt.IsChecked == true, shift.IsChecked == true, win.IsChecked == true);
            try
            {
                settings.Save(value); Overlay.SetShortcut(value); shortcutStatus.Text = "Current shortcut: " + ShortcutSettings.Display(value);
                ShortcutFeedback("Shortcut saved. It’s ready to use.", InfoBarSeverity.Success);
            }
            catch (ArgumentException) { ShortcutFeedback("Choose a modifier key with Left or Right to keep normal clicks available.", InfoBarSeverity.Error); }
            catch (IOException) { ShortcutFeedback("Could not save shortcut. Try again.", InfoBarSeverity.Error); }
            catch (UnauthorizedAccessException) { ShortcutFeedback("Settings storage is unavailable.", InfoBarSeverity.Error); }
        };
        activation.Children.Add(apply); activation.Children.Add(shortcutFeedback);
        panel.Children.Add(SettingsDesign.Card(activation));
        InitializeGamepadSettings(panel);
        InitializeGameFreezeSettings(panel);
        InitializeStartup(panel);
        if (uiPreview)
        {
            var help = new StackPanel { Spacing = 8 };
            panel.Children.Add(help);
            apply.IsEnabled = false;
            var preview = new Button { Content = "Preview definition overlay" };
            preview.Click += (_, _) =>
            {
                var bounds = Lexnip.App.Platform.Native.MonitorBounds(new(0, 0));
                var point = new Lexnip.App.Platform.Native.Point(bounds.Left + 80, bounds.Top + 180);
                Lexnip.App.Platform.Native.SendMessage(Overlay.Hwnd, DefinitionOverlay.ActivateMessage, point.X, point.Y);
            };
            help.Children.Add(preview);
            var previewMenu = new Button { Content = "Preview tray menu" };
            previewMenu.Click += (_, _) => Tray!.ShowMenu(); help.Children.Add(previewMenu);
        }
    }
    void ShortcutFeedback(string message, InfoBarSeverity severity)
    { shortcutFeedback.Message = message; shortcutFeedback.Severity = severity; shortcutFeedback.IsOpen = true; }
    partial void CloseSettings() => settingsLifetime.Cancel();
}
