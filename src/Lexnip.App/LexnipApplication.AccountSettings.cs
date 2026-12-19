using Lexnip.Connection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    sealed class AccountControls(string name)
    {
        internal readonly string Name = name;
        internal readonly TextBlock Heading = SettingsDesign.Heading(name, 14);
        internal readonly TextBlock Status = SettingsDesign.Text("Checking connection…", secondary: true);
        internal readonly Button SignIn = new() { Content = "Sign in" };
        internal readonly Button SignOut = new() { Content = "Sign out", Visibility = Visibility.Collapsed };
        internal bool Busy, Connected, CanSignOut;
        internal int Revision;
    }
    AccountControls geminiAccount = null!, chatGptAccount = null!;
    bool AccountChangesDisabled => uiPreview || smoke || settingsSmoke;

    void InitializeAccountSettings(StackPanel panel)
    {
        var content = new StackPanel { Spacing = 16 };
        content.Children.Add(SettingsDesign.Row("\uE77B", "Accounts"));
        geminiAccount = new("Gemini"); chatGptAccount = new("ChatGPT");
        InitializeProviderSettings(content);
        UpdateSelectedAccount();
        foreach (var account in new[] { geminiAccount, chatGptAccount })
        {
            var row = new Grid { ColumnSpacing = 16 };
            row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            var labels = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            labels.Children.Add(account.Heading); labels.Children.Add(account.Status);
            row.Children.Add(labels);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            actions.Children.Add(account.SignIn); actions.Children.Add(account.SignOut);
            Grid.SetColumn(actions, 1); row.Children.Add(actions); content.Children.Add(row);
            account.SignIn.Click += async (_, _) => await ChangeAccountAsync(account, signOut: false);
            account.SignOut.Click += async (_, _) => await ChangeAccountAsync(account, signOut: true);
            if (AccountChangesDisabled) account.Status.Text = "Account changes disabled in diagnostic mode";
            UpdateAccountActions(account);
        }
        InitializeModelSettings(content);
        panel.Children.Add(SettingsDesign.Card(content));
        if (!AccountChangesDisabled) _ = RefreshConnectionAsync();
    }

    void UpdateSelectedAccount()
    {
        bool chatGptSelected = providerChoice.Provider == "ChatGPT";
        geminiAccount.Heading.Text = chatGptSelected ? geminiAccount.Name : geminiAccount.Name + " (selected)";
        chatGptAccount.Heading.Text = chatGptSelected ? chatGptAccount.Name + " (selected)" : chatGptAccount.Name;
    }

    void UpdateAccountActions(AccountControls account)
    {
        var gemini = account == geminiAccount;
        account.SignIn.Content = gemini ? (account.Connected ? "Refresh" : "Connect") : (account.Connected ? "Reconnect" : "Sign in");
        account.SignOut.Content = gemini ? "Disconnect" : "Sign out";
        account.SignIn.IsEnabled = !AccountChangesDisabled && !account.Busy;
        account.SignOut.IsEnabled = !AccountChangesDisabled && !account.Busy && account.CanSignOut;
        account.SignOut.Visibility = account.CanSignOut ? Visibility.Visible : Visibility.Collapsed;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(account.SignIn,
            $"{account.SignIn.Content} {account.Name}");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(account.SignOut, $"{account.SignOut.Content} {account.Name}");
    }

    async Task ChangeAccountAsync(AccountControls account, bool signOut)
    {
        if (account.Busy || quitting || AccountChangesDisabled) return;
        account.Busy = true; account.Revision++; UpdateAccountActions(account);
        account.Status.Text = account == geminiAccount ? (signOut ? "Disconnecting…" : "Checking Antigravity sign-in…") :
            signOut ? "Signing out…" : "Complete sign-in in your browser…";
        string? failure = null;
        try
        {
            if (signOut) Controller!.Dismiss();
            if (account == geminiAccount)
            {
                if (signOut) await languageProvider!.SignOutAsync(settingsLifetime.Token);
                else await languageProvider!.SignInAsync(settingsLifetime.Token);
            }
            else
            {
                if (signOut) await Connection!.SignOutAsync(settingsLifetime.Token);
                else await Connection!.SignInAsync(ct: settingsLifetime.Token);
            }
        }
        catch (OperationCanceledException) { failure = signOut ? "Sign-out cancelled. Try again." : "Sign-in cancelled or timed out. Try again."; }
        catch (Exception error)
        {
            failure = error is ConnectionFailure f ? f.Message :
                signOut ? "Could not sign out. Try again." : "Sign-in could not complete. Try again.";
        }
        finally
        {
            account.Busy = false;
            if (!quitting)
            {
                if (failure is null)
                {
                    var provider = account == geminiAccount ? "Antigravity" : "ChatGPT";
                    if (signOut) Catalog(provider).Disconnect(() => ModelCatalogChanged(provider));
                    else RefreshModelCatalog(provider);
                }
                await RefreshAccountAsync(account);
                if (failure is not null) account.Status.Text = failure;
            }
        }
    }

    internal Task RefreshConnectionAsync() => AccountChangesDisabled ? Task.CompletedTask :
        Task.WhenAll(RefreshAccountAsync(geminiAccount), RefreshAccountAsync(chatGptAccount));

    async Task RefreshAccountAsync(AccountControls account)
    {
        if (account.Busy || quitting) return;
        var revision = account.Revision;
        try
        {
            bool connected, canSignOut;
            string? email;
            if (account == geminiAccount)
            {
                var status = await languageProvider!.StatusAsync(settingsLifetime.Token);
                connected = canSignOut = status.Connected; email = status.Email;
            }
            else
            {
                var status = await Connection!.StatusAsync(settingsLifetime.Token);
                var active = status.Accounts.FirstOrDefault(a => a.ClientId == status.ActiveClientId);
                connected = active is { PlanEnabled: true, Renewable: true }; email = active?.Email;
                canSignOut = status.Accounts.Any(a => a.Renewable || a.PlanEnabled);
            }
            if (quitting || account.Busy || revision != account.Revision) return;
            account.Connected = connected; account.CanSignOut = canSignOut;
            account.Status.Text = connected ? string.IsNullOrWhiteSpace(email) ? "Connected" : "Connected\n" + email : "Not connected";
            if (account == geminiAccount)
                account.Status.Text += connected ? "\nAntigravity saves lookup history." : "\nSign in with agy login, then select Connect.";
            UpdateAccountActions(account);
        }
        catch (OperationCanceledException) { }
        catch (Exception error)
        {
            if (!quitting && !account.Busy && revision == account.Revision)
            {
                account.Status.Text = error is ConnectionFailure failure ? failure.Message : "Could not check the connection. Try again.";
                UpdateAccountActions(account);
            }
        }
    }
}
