using System.Windows;
using System.Windows.Controls;
using Lexnip.Connection;

namespace ConnectionPrototype;

internal sealed class CheckWindow : Window
{
    private readonly ChatGptConnection connection;
    private readonly CancellationTokenSource lifetime = new();
    private readonly StackPanel content = new() { Margin = new Thickness(24) };
    private readonly ComboBox accounts = new() { MinWidth = 360 };
    private readonly ComboBox models = new() { MinWidth = 360 };
    private readonly ComboBox samples = new() { MinWidth = 360 };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock source = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBox definition = Output();
    private readonly TextBox translation = Output();
    private readonly TextBlock timing = new() { TextWrapping = TextWrapping.Wrap };
    private readonly List<Button> buttons = [];
    private bool busy;
    private bool definitionComplete;
    private const string TranslationModel = "gpt-6.1-sol";
    private bool translationAvailable;
    private Button translateButton = null!;
    private Button cancelButton = null!;
    private CancellationTokenSource? operation;

    internal CheckWindow(ChatGptConnection connection, bool startSignIn = false, string? preferredModel = null)
    {
        this.connection = connection;
        Title = "Lexnip · ChatGPT connection check"; Width = 720; Height = 850;
        MinWidth = 540; MinHeight = 600;
        Content = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Heading("Lexnip connection check", 24);
        Label("Sign in with your ChatGPT account and allow Lexnip to use your plan. Source samples below are synthetic; only the chosen word and nearby text are sent. Requests use your ChatGPT account/app limits.");
        Heading("Connection"); content.Children.Add(accounts);
        accounts.SelectionChanged += async (_, _) =>
        {
            if (busy || accounts.SelectedItem is not AccountStatus a) return;
            await RunAsync(async ct =>
            {
                await connection.SelectAccountAsync(a.ClientId, ct); models.ItemsSource = null;
                definitionComplete = false; definition.Clear(); translation.Clear(); await UpdateStatusAsync(ct);
            });
        };
        Button("Continue with ChatGPT", ct => ConnectAsync(false, ct));
        Button("Add another ChatGPT account", ct => ConnectAsync(true, ct));
        Button("Load available models", LoadModelsAsync);
        Button("Check token renewal", async ct =>
        {
            var result = await connection.RenewAsync(true, ct);
            Evidence.Write("token-renewal", new { result.Renewed, result.ExpiresAt, result.EarliestRefreshAt });
            timing.Text = result.Renewed ? "Renewed and saved replacement credentials." :
                $"Renewal not yet allowed/needed. Earliest: {result.EarliestRefreshAt?.ToLocalTime():g}; expiry: {result.ExpiresAt.ToLocalTime():g}.";
            await UpdateStatusAsync(ct);
        });
        content.Children.Add(status);
        Heading("Definition model"); content.Children.Add(models);
        models.DisplayMemberPath = nameof(AvailableModel.DisplayName);
        models.SelectionChanged += async (_, _) =>
        {
            if (busy || models.SelectedItem is not AvailableModel selected) return;
            await RunAsync(async ct =>
            {
                await connection.SelectModelAsync(selected.Slug, ct);
                status.Text = "Definition model saved. Translation uses GPT-6.1-Sol.";
            });
        };
        Label("Vietnamese translation uses GPT-6.1-Sol (low reasoning). Definitions use the selected model; GPT-6-Luna uses no reasoning for lower delay.");
        Heading("Sample source"); content.Children.Add(samples);
        foreach (var sample in Samples.All) samples.Items.Add(sample.Word);
        samples.SelectedIndex = 0;
        samples.SelectionChanged += (_, _) => { definitionComplete = false; definition.Clear(); translation.Clear(); ShowSource(); translateButton.IsEnabled = false; };
        content.Children.Add(source); ShowSource();
        Button("Request English definition / Retry", DefineAsync);
        Heading("English definition"); content.Children.Add(definition);
        translateButton = Button("Translate sentence", TranslateAsync); translateButton.IsEnabled = false;
        Heading("Vietnamese sentence translation"); content.Children.Add(translation);
        content.Children.Add(timing);
        cancelButton = new Button { Content = "Cancel current operation", Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(8), IsEnabled = false };
        cancelButton.Click += (_, _) => operation?.Cancel(); content.Children.Add(cancelButton);
        Label("Close this window to exit. Your encrypted connection stays available to later Lexnip processes. Closing during sign-in cancels that attempt. ChatGPT Settings → Usage controls provider limits.");
        Loaded += async (_, _) => await RunAsync(async ct =>
        {
            await UpdateStatusAsync(ct);
            if (startSignIn) await ConnectAsync(false, ct);
            else
            {
                var info = await connection.StatusAsync(ct);
                if (info.Accounts.Any(a => a.ClientId == info.ActiveClientId && a.PlanEnabled))
                {
                    if (preferredModel is not null) await connection.SelectModelAsync(preferredModel, ct);
                    await LoadModelsAsync(ct);
                }
            }
        });
        Closed += (_, _) => { lifetime.Cancel(); operation?.Cancel(); };
    }

    private LookupSample Sample => Samples.All[samples.SelectedIndex];
    private static TextBox Output() => new() { IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
        AcceptsReturn = true, MinHeight = 80, MaxHeight = 200, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private void Heading(string text, double size = 17) => content.Children.Add(new TextBlock { Text = text, FontSize = size,
        FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 8) });
    private void Label(string text) => content.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8) });
    private Button Button(string text, Func<CancellationToken, Task> action)
    {
        var button = new Button { Content = text, Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left };
        button.Click += async (_, _) => await RunAsync(action);
        buttons.Add(button); content.Children.Add(button); return button;
    }
    private void ShowSource() => source.Text = $"Word: {Sample.Word}\nSource sentence: {Sample.Sentence}\nNearby block: {Sample.Block}";

    private async Task RunAsync(Func<CancellationToken, Task> action)
    {
        if (busy) return; busy = true;
        foreach (var button in buttons) button.IsEnabled = false;
        accounts.IsEnabled = models.IsEnabled = samples.IsEnabled = false; cancelButton.IsEnabled = true;
        operation = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        status.Text = "Working…";
        try { await action(operation.Token); }
        catch (Exception ex) { status.Text = Evidence.SafeFailure(ex); }
        finally
        {
            busy = false; foreach (var button in buttons) button.IsEnabled = true;
            translateButton.IsEnabled = definitionComplete && translationAvailable; cancelButton.IsEnabled = false;
            accounts.IsEnabled = models.IsEnabled = samples.IsEnabled = true;
            operation.Dispose(); operation = null;
        }
    }

    private async Task ConnectAsync(bool newAccount, CancellationToken ct)
    {
        status.Text = "Complete official sign-in and Lexnip consent in your browser. This window will update after the callback.";
        await connection.SignInAsync(newAccount, ct);
        var info = await connection.StatusAsync(ct); var account = info.Accounts.Single(a => a.ClientId == info.ActiveClientId);
        Evidence.Write("sign-in-validated", new { account.ClientId, info.HostId, account.PlanEnabled, account.Renewable, account.ExpiresAt, account.EarliestRefreshAt });
        await UpdateStatusAsync(ct);
        if (account.PlanEnabled) await LoadModelsAsync(ct);
    }

    private async Task UpdateStatusAsync(CancellationToken ct)
    {
        var info = await connection.StatusAsync(ct);
        accounts.ItemsSource = info.Accounts; accounts.DisplayMemberPath = nameof(AccountStatus.Label);
        accounts.SelectedItem = info.Accounts.FirstOrDefault(a => a.ClientId == info.ActiveClientId);
        var active = info.Accounts.FirstOrDefault(a => a.ClientId == info.ActiveClientId);
        status.Text = active is null ? "Ready to connect. No Lexnip account is saved." :
            $"Active: {active.Email} · client {active.ClientId}\nPlan usage: {active.PlanEnabled}; renewable: {active.Renewable}; access expiry: {active.ExpiresAt.ToLocalTime():g}.";
    }

    private async Task LoadModelsAsync(CancellationToken ct)
    {
        var catalog = await connection.ModelsAsync(ct);
        translationAvailable = catalog.Any(m => m.Slug == TranslationModel);
        models.ItemsSource = catalog;
        var info = await connection.StatusAsync(ct); var saved = info.Accounts.First(a => a.ClientId == info.ActiveClientId).Model;
        models.SelectedItem = catalog.FirstOrDefault(m => m.Slug == saved) ?? catalog.FirstOrDefault();
        if (models.SelectedItem is AvailableModel selected) await connection.SelectModelAsync(selected.Slug, ct);
        Evidence.Write("models-discovered", new { models = catalog });
        status.Text = $"Loaded {catalog.Count} models from the connected account. Select a candidate, then request a definition.";
    }

    private async Task DefineAsync(CancellationToken ct)
    {
        if (models.SelectedItem is not AvailableModel model) throw new ConnectionFailure("inference", "model_not_selected", "Load models first.");
        var probe = new DefinitionProbe();
        await connection.SelectModelAsync(model.Slug, ct);
        definitionComplete = false; definition.Clear(); translation.Clear(); timing.Text = "Requesting definition…";
        var result = await connection.DefineAsync(Sample, chunk =>
        { probe.Append(chunk); Dispatcher.Invoke(() => definition.Text = probe.CurrentDefinition); }, ct, model.Slug);
        DefinitionProbe.Validate(result.Text, Sample.Word);
        definition.Text = result.Definition!.DisplayText();
        definitionComplete = true;
        Evidence.Result("definition", model.Slug, samples.SelectedIndex, result, probe.FirstDefinitionMs);
        timing.Text = $"First definition text: {probe.FirstDefinitionMs:F1} ms; first streamed text: {result.FirstTextMs:F1} ms; completed: {result.CompletedMs:F1} ms. Target: 3000 ms.";
        status.Text = "Definition completed. Judge the meaning in the supplied context; translation runs only when clicked.";
    }

    private async Task TranslateAsync(CancellationToken ct)
    {
        if (!definitionComplete) return;
        translation.Clear(); timing.Text = "Requesting translation…";
        if (!translationAvailable) throw new ConnectionFailure("inference", "model_not_available", "GPT-6.1-Sol is absent from this account's catalog; reload models.");
        var result = await connection.TranslateAsync(Sample, chunk => Dispatcher.Invoke(() => translation.AppendText(chunk)), ct, TranslationModel);
        Evidence.Result("translation", TranslationModel, samples.SelectedIndex, result);
        timing.Text = $"Translation first text: {result.FirstTextMs:F1} ms; completed: {result.CompletedMs:F1} ms.";
        status.Text = "Translation completed. Check that it translates only the displayed source sentence.";
    }

    internal bool SmokeReady => IsVisible && samples.Items.Count == Samples.All.Length &&
        source.Text.Contains(Samples.All[0].Sentence, StringComparison.Ordinal) &&
        buttons.Any(b => (string)b.Content == "Continue with ChatGPT") && !translateButton.IsEnabled;
}
