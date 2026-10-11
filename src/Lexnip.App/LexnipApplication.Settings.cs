using Lexnip.Connection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace Lexnip.App;

internal sealed partial class LexnipApplication
{
    readonly CancellationTokenSource settingsLifetime = new();
    readonly ShortcutSettings settings = new();
    TextBlock connectionStatus = null!, shortcutStatus = null!;
    Button signIn = null!, signOut = null!;
    bool connecting;
    ComboBox shortcutButton = null!;
    partial void InitializeSettings(StackPanel panel)
    {
        var shortcut = settings.Load(); Overlay!.SetShortcut(shortcut);
        shortcutStatus = new TextBlock { Text = "Activation: " + ShortcutSettings.Display(shortcut) };
        panel.Children.Add(shortcutStatus);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var button = new ComboBox { Width = 120 };
        shortcutButton = button;
        foreach (var name in new[] { "Left", "Right", "Middle", "Back", "Forward" }) button.Items.Add(name);
        button.SelectedIndex = shortcut.Button - 1;
        var ctrl = new CheckBox { Content = "Ctrl", IsChecked = shortcut.Control };
        var alt = new CheckBox { Content = "Alt", IsChecked = shortcut.Alt };
        var shift = new CheckBox { Content = "Shift", IsChecked = shortcut.Shift };
        var win = new CheckBox { Content = "Windows", IsChecked = shortcut.Windows };
        foreach (var child in new UIElement[] { button, ctrl, alt, shift, win }) row.Children.Add(child);
        panel.Children.Add(row);
        var apply = new Button { Content = "Apply shortcut" };
        apply.Click += (_, _) =>
        {
            var value = new ActivationShortcut(button.SelectedIndex + 1, ctrl.IsChecked == true, alt.IsChecked == true, shift.IsChecked == true, win.IsChecked == true);
            try { settings.Save(value); Overlay.SetShortcut(value); shortcutStatus.Text = "Activation: " + ShortcutSettings.Display(value); }
            catch (ArgumentException) { shortcutStatus.Text = "Choose a modifier with Left or Right."; }
            catch (IOException) { shortcutStatus.Text = "Could not save shortcut. Try again."; }
            catch (UnauthorizedAccessException) { shortcutStatus.Text = "Settings storage is unavailable."; }
        };
        panel.Children.Add(apply);
        connectionStatus = new TextBlock { Text = "Checking ChatGPT connection…", TextWrapping = TextWrapping.Wrap };
        panel.Children.Add(connectionStatus);
        signIn = new Button { Content = "Sign in with ChatGPT" };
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
        actions.Children.Add(signIn); actions.Children.Add(signOut); panel.Children.Add(actions);
        _ = RefreshConnectionAsync();
    }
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
