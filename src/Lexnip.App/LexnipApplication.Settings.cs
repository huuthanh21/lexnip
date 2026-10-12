using Lexnip.Connection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    readonly CancellationTokenSource settingsLifetime = new();
    readonly ShortcutSettings settings = new();
    TextBlock connectionStatus = null!, shortcutStatus = null!;
    Button signIn = null!, signOut = null!;
    InfoBar shortcutFeedback = null!;
    bool connecting;
    ComboBox shortcutButton = null!;
    partial void InitializeSettings(StackPanel panel)
    {
        var shortcut = settings.Load(); Overlay!.SetShortcut(shortcut);
        var activation = new StackPanel { Spacing = 16 };
        activation.Children.Add(SettingsDesign.Row("\uE962", "Lookup shortcut"));
        shortcutStatus = SettingsDesign.Text("Current shortcut: " + ShortcutSettings.Display(shortcut), secondary: true);
        activation.Children.Add(shortcutStatus);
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
        var accountPanel = new StackPanel { Spacing = 16 };
        accountPanel.Children.Add(SettingsDesign.Row("\uE77B", "ChatGPT account"));
        connectionStatus = SettingsDesign.Text("Checking ChatGPT connection…", secondary: true);
        accountPanel.Children.Add(connectionStatus);
        signIn = new Button { Content = "Sign in with ChatGPT" };
        signIn.Style = (Style)Resources["AccentButtonStyle"];
        signOut = new Button { Content = "Sign out", IsEnabled = false };
        signIn.Click += async (_, _) =>
        {
            if (connecting || quitting) return;
            connecting = true; signIn.IsEnabled = false; signOut.IsEnabled = false;
            connectionStatus.Text = "Complete official ChatGPT sign-in in your browser.";
            string? failure = null;
            try { await Connection!.SignInAsync(ct: settingsLifetime.Token); }
            catch (OperationCanceledException) { failure = "Sign-in cancelled or timed out. Try reconnecting."; }
            catch (Exception error) { failure = error is ConnectionFailure f ? f.Message : "ChatGPT sign-in could not complete. Try reconnecting."; }
            finally { connecting = false; if (!quitting) { signIn.IsEnabled = true; await RefreshConnectionAsync(); if (failure is not null) connectionStatus.Text = failure; } }
        };
        signOut.Click += async (_, _) =>
        {
            signOut.IsEnabled = false; signIn.IsEnabled = false; Controller!.Dismiss();
            string? failure = null;
            try { await Connection!.SignOutAsync(settingsLifetime.Token); }
            catch (OperationCanceledException) { }
            catch (Exception) { failure = "Could not sign out. Try again."; }
            finally { if (!quitting) { signIn.IsEnabled = true; await RefreshConnectionAsync(); if (failure is not null) connectionStatus.Text = failure; } }
        };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        actions.Children.Add(signIn); actions.Children.Add(signOut); accountPanel.Children.Add(actions);
        panel.Children.Add(SettingsDesign.Card(accountPanel));
        InitializeStartup(panel);
        if (uiPreview)
        {
            var help = new StackPanel { Spacing = 8 };
            panel.Children.Add(help);
            apply.IsEnabled = false;
            connectionStatus.Text = "UI preview · no account or network requests";
            signIn.IsEnabled = signOut.IsEnabled = false;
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
        else _ = RefreshConnectionAsync();
    }
    void ShortcutFeedback(string message, InfoBarSeverity severity)
    { shortcutFeedback.Message = message; shortcutFeedback.Severity = severity; shortcutFeedback.IsOpen = true; }
    internal async Task RefreshConnectionAsync()
    {
        try
        {
            var status = await Connection!.StatusAsync(settingsLifetime.Token);
            if (quitting) return;
            var account = status.Accounts.FirstOrDefault(a => a.ClientId == status.ActiveClientId);
            var connected = account is { PlanEnabled: true, Renewable: true };
            connectionStatus.Text = connected ? "Connected to ChatGPT: " + account!.Email : "Disconnected. Sign in with ChatGPT to request definitions.";
            signIn.Content = account is null ? "Sign in with ChatGPT" : "Reconnect with ChatGPT";
            signOut.IsEnabled = status.Accounts.Any(a => a.Renewable || a.PlanEnabled);
        }
        catch (OperationCanceledException) { }
        catch (Exception) { if (!quitting) connectionStatus.Text = "Connection status unavailable. Try reconnecting."; }
    }
    partial void CloseSettings() => settingsLifetime.Cancel();
}
