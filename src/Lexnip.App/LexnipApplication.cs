using Lexnip.Connection;
using Lexnip.App.Platform;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Lexnip.App.Platform.Native;

namespace Lexnip.App;

public sealed partial class LexnipApplication : Application
{
    readonly bool smoke, settingsSmoke, uiPreview, selectionSmoke, showSettings;
    internal LexnipApplication(bool smoke, bool settingsSmoke = false, bool uiPreview = false, bool selectionSmoke = false, bool showSettings = false)
    {
        this.smoke = smoke; this.settingsSmoke = settingsSmoke; this.uiPreview = uiPreview; this.selectionSmoke = selectionSmoke;
        this.showSettings = showSettings;
        InitializeComponent();
    }
    internal Window? Shell;
    internal ChatGptConnection? Connection;
    LanguageProvider? languageProvider;
    readonly ProviderSettings providerSettings = new();
    ProviderChoice providerChoice = new();
    internal LookupController? Controller;
    internal DefinitionOverlay? Overlay;
    internal DesktopCapture? Capture;
    internal TrayIcon? Tray;
    Grid settingsRoot = null!;
    NavigationView settingsNav = null!;
    readonly Dictionary<string, UIElement> settingsPages = new();
    bool quitting;
    SmokeDefinitions? smokeDefinitions;
    SmokeTranslations? smokeTranslations;
    string startupStage = "resources";

    static NavigationViewItem CreateNavItem(string tag, string label, string glyph) => new()
    {
        Tag = tag,
        Content = label,
        Icon = new FontIcon { Glyph = glyph }
    };

    void SelectSettingsTab(string tag)
    {
        if (!settingsPages.TryGetValue(tag, out var page)) return;
        CancelShortcutRecording();
        settingsNav.Content = page;
        var item = settingsNav.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(i => (string?)i.Tag == tag)
            ?? settingsNav.FooterMenuItems.OfType<NavigationViewItem>().FirstOrDefault(i => (string?)i.Tag == tag);
        if (item is not null && !ReferenceEquals(settingsNav.SelectedItem, item)) settingsNav.SelectedItem = item;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        if (selectionSmoke) { _ = SelectionSmokeAsync(); return; }
        if (settingsSmoke) UnhandledException += (_, e) => File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "settings-smoke.txt"), "FAIL UI at " + startupStage + ": " + e.Exception);
        Shell = new Window { Title = AppProfile.Name + " Settings", SystemBackdrop = new Microsoft.UI.Xaml.Media.MicaBackdrop() };
        Shell.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Lexnip.ico"));

        settingsRoot = new Grid();
        settingsRoot.RowDefinitions.Add(new() { Height = GridLength.Auto });
        settingsRoot.RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) });

        var titleBar = new TitleBar
        {
            Title = AppProfile.Name,
            IconSource = new ImageIconSource { ImageSource = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri("ms-appx:///Assets/logo.png")) }
        };
        settingsRoot.Children.Add(titleBar);

        settingsNav = new NavigationView
        {
            PaneDisplayMode = NavigationViewPaneDisplayMode.Auto,
            OpenPaneLength = 208,
            CompactModeThresholdWidth = 480,
            ExpandedModeThresholdWidth = 680,
            IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed,
            IsPaneToggleButtonVisible = false,
            IsSettingsVisible = false
        };
        settingsNav.MenuItems.Add(CreateNavItem("lookup", "Lookup", "\uE8C1"));
        settingsNav.MenuItems.Add(CreateNavItem("accounts", "Accounts", "\uE77B"));
        settingsNav.MenuItems.Add(CreateNavItem("shortcuts", "Shortcuts", "\uE962"));
#if !LEXNIP_DEV && !LEXNIP_INSTALLER
        settingsNav.MenuItems.Add(CreateNavItem("startup", "Startup", "\uE7F4"));
#endif
        settingsNav.FooterMenuItems.Add(CreateNavItem("help", "Help", "\uE897"));
        var quitItem = CreateNavItem("quit", "Quit " + AppProfile.Name, "\uE7E8");
        quitItem.SelectsOnInvoked = false;
        settingsNav.FooterMenuItems.Add(quitItem);

        settingsNav.ItemInvoked += (_, e) =>
        {
            if (e.InvokedItemContainer is NavigationViewItem { Tag: string tag })
            {
                if (tag == "quit") { Quit(); return; }
                SelectSettingsTab(tag);
            }
        };

        var status = SettingsDesign.Text("", secondary: true);
        status.Visibility = Visibility.Collapsed;
        status.Margin = new Thickness(28, 12, 28, 0);

        var bodyHost = new Grid();
        bodyHost.RowDefinitions.Add(new() { Height = GridLength.Auto });
        bodyHost.RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) });
        bodyHost.Children.Add(status);
        Grid.SetRow(settingsNav, 1);
        bodyHost.Children.Add(settingsNav);

        Grid.SetRow(bodyHost, 1);
        settingsRoot.Children.Add(bodyHost);

        Shell.Content = settingsRoot;
        Shell.ExtendsContentIntoTitleBar = true;
        Shell.SetTitleBar(titleBar);

        void UpdateCaptionColors()
        {
            var dark = settingsRoot.ActualTheme == ElementTheme.Dark;
            var caption = Shell.AppWindow.TitleBar;
            caption.ButtonBackgroundColor = caption.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
            caption.ButtonForegroundColor = dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black;
            caption.ButtonInactiveForegroundColor = Microsoft.UI.Colors.Gray;
            caption.ButtonHoverBackgroundColor = Windows.UI.Color.FromArgb(32, 128, 128, 128);
            caption.ButtonHoverForegroundColor = caption.ButtonForegroundColor;
        }
        settingsRoot.ActualThemeChanged += (_, _) => UpdateCaptionColors();
        UpdateCaptionColors();

        var shellHwnd = WinRT.Interop.WindowNative.GetWindowHandle(Shell);
        var scale = GetDpiForWindow(shellHwnd) / 96.0;
        var work = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(Shell.AppWindow.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Nearest).WorkArea;
        Shell.AppWindow.Resize(new Windows.Graphics.SizeInt32(Math.Min((int)(820 * scale), work.Width - 32), Math.Min((int)(660 * scale), work.Height - 32)));
        if (Shell.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter settingsPresenter)
            settingsPresenter.PreferredMinimumWidth = Math.Min((int)(520 * scale), work.Width - 32);

        try
        {
            startupStage = "connection and capture";
            Connection = new(); Capture = new();
            startupStage = "controller and overlay";
            providerChoice = providerSettings.Load();
            languageProvider = new(Connection); languageProvider.Configure(providerChoice);
            IDefinitionProvider definitions = languageProvider;
            Controller = uiPreview ? new(new PreviewCapture(), new PreviewDefinition()) : new(Capture, smoke ? smokeDefinitions = new(definitions) : definitions);
            if (!uiPreview) Controller.TranslationLanguage = TranslationLanguages.Resolve(providerChoice.TranslationLanguage);
            Overlay = new(Controller);
            Capture.Overlay = Overlay; Capture.ShellHwnd = WinRT.Interop.WindowNative.GetWindowHandle(Shell);
            Overlay.Start();
            startupStage = "settings controls";
            InitializeTranslation();
            InitializeSettings();
            if (uiPreview) Controller.TranslationProvider = new PreviewTranslation();
            if (smoke) Controller.TranslationProvider = smokeTranslations = new(languageProvider);
            SelectSettingsTab("lookup");
            startupStage = "tray";
            if (!settingsSmoke || FindWindow("Shell_TrayWnd", null) != 0) Tray = new(ShowSettings, Quit);
            startupStage = "ready";
            StartModelDiscovery();
        }
        catch (Exception error)
        { status.Text = error.Message; status.Visibility = Visibility.Visible; AppEvidence.Write("startup-prerequisite-failure", error.GetType().Name); Environment.ExitCode = 1; }
        Shell.AppWindow.Closing += (_, eventArgs) => { if (!quitting && Tray is { Added: true }) { CancelShortcutRecording(); eventArgs.Cancel = true; Shell.AppWindow.Hide(); } };
        Shell.Closed += (_, _) => Cleanup();
        if (Tray is null) Shell.Activate();
        if (smoke) _ = SmokeAsync();
        if (settingsSmoke) _ = SettingsSmokeAsync();
        if (uiPreview || showSettings) ShowSettings();
    }

    internal void ShowSettings() { if (quitting) return; Shell!.AppWindow.Show(); Shell.Activate(); _ = RefreshStartupAsync(); if (!uiPreview) _ = RefreshConnectionAsync(); }
    internal void Quit()
    {
        if (quitting) return;
        quitting = true;
        CloseSettings(); Controller?.Dispose();
        var idle = Capture?.WaitForIdleAsync() ?? Task.CompletedTask;
        if (idle.IsCompletedSuccessfully) CompleteQuit();
        else _ = FinishQuitAsync(idle);
    }
    async Task FinishQuitAsync(Task idle) { await idle; CompleteQuit(); }
    void CompleteQuit() { Cleanup(); Shell?.Close(); Exit(); }
    bool cleaned;
    void Cleanup()
    {
        if (cleaned) return; cleaned = true;
        CloseSettings(); Controller?.Dispose();
        try { Overlay?.Dispose(); }
        finally { languageProvider?.Dispose(); Connection?.Dispose(); Tray?.Dispose(); }
    }
    partial void InitializeTranslation();
    partial void InitializeSettings();
    partial void CloseSettings();
    async Task SelectionSmokeAsync()
    {
        Environment.ExitCode = await AgentChecks.RunSelectionSmokeAsync();
        Exit();
    }
    async Task SmokeAsync()
    {
        var reportPath = Path.Combine(AppContext.BaseDirectory, "integrated-smoke.txt");
        File.WriteAllText(reportPath, "RUNNING; no completed result for this run.\n");
        try
        {
            if (Overlay is null || Controller is null || Capture is null || Connection is null) throw new InvalidOperationException("App prerequisites failed.");
            ShowSettings(); await Task.Delay(500);
            ConnectionStatus? before = null;
            AccountStatus? account = null;
            if (providerChoice.Provider == "ChatGPT")
            {
                before = await Connection.StatusAsync();
                account = before.Accounts.SingleOrDefault(a => a.ClientId == before.ActiveClientId);
                if (account is not { PlanEnabled: true, Renewable: true })
                    throw new ConnectionFailure("connection", "no_saved_plan_connection", "Finish official ChatGPT consent before the integrated check.");
            }
            else await languageProvider!.WarmAsync(settingsLifetime.Token);
            GetCursorPos(out var cursor); var monitor = MonitorBounds(cursor);
            using var fixture = new LiveFixture(monitor) { OcrText = "Harbor lamps flickered in the rain.\nA weary detective watched the empty street." };
            fixture.ChangeColor(0x00FFFFFF);
            // Fixed synthetic target center from fixture font. No synthetic mouse/game input.
            var point = new Point(monitor.Left + 200, monitor.Top + 104);
            SendMessage(Overlay.Hwnd, DefinitionOverlay.ActivateMessage, point.X, point.Y);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (Controller.State.IsLoading && timer.Elapsed < TimeSpan.FromSeconds(100)) await Task.Delay(25);
            var state = Controller.State;
            if (state.Error is not null) throw new InvalidOperationException("Integrated lookup failed; consult safe diagnostic category.");
            if (state.Mode != LookupMode.Direct || state.Context?.Word != "detective" || state.Definition is null || Capture.Count != 1)
            {
                var fixtureWord = state.Snapshot?.Words.FirstOrDefault(w => w.Text.Equals("detective", StringComparison.OrdinalIgnoreCase));
                AppEvidence.Write("synthetic-fixture-target", fixtureWord is null ? "targetNotRecognized" : $"left={fixtureWord.Bounds.Left}; top={fixtureWord.Bounds.Top}; right={fixtureWord.Bounds.Right}; bottom={fixtureWord.Bounds.Bottom}; requested=({point.X},{point.Y}); mode={state.Mode}");
                throw new InvalidOperationException("Integrated fixture did not complete one direct detective lookup.");
            }
            if (state.Snapshot!.Words.Any(w => w.Text.Contains("Lexnip", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Own UI contaminated capture.");
            await Task.Delay(100);
            if (!IsWindowVisible(Overlay.Hwnd) || !IsWindowVisible(Capture.ShellHwnd)) throw new InvalidOperationException("Overlay or shell restoration missing.");
            if (smokeDefinitions!.Samples.Count != 1 || smokeTranslations!.Samples.Count != 0)
                throw new InvalidOperationException("Direct lookup made unexpected inference requests before translation click.");
            var directDefinition = state.Definition;
            var directSource = state.Context!.Text;
            var directCompletedMs = timer.Elapsed.TotalMilliseconds;
            var translationMs = await ClickSmokeTranslationAsync(directSource);
            if (Controller.State.Definition != directDefinition || Controller.State.Context?.Text != directSource)
                throw new InvalidOperationException("Direct translation replaced English definition or source.");

            // Explicit activation is the only second capture. The overlay and Settings are visible before capture.
            var away = new Point(monitor.Right - 30, monitor.Bottom - 30);
            SendMessage(Overlay.Hwnd, DefinitionOverlay.ActivateMessage, away.X, away.Y);
            await WaitSmokeAsync(() => !Controller.State.IsLoading, "selection OCR");
            if (Controller.State.Mode != LookupMode.Selection || Controller.State.Context is not null || Capture.Count != 2 || smokeDefinitions.Samples.Count != 1 || smokeTranslations.Samples.Count != 1)
                throw new InvalidOperationException("Away activation did not enter selection using exactly one fresh capture and no inference.");
            if (Controller.State.Snapshot!.Words.Any(w => w.Text.Contains("Lexnip", StringComparison.OrdinalIgnoreCase) || w.Text.Contains("Vietnamese", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Refreshed selection OCR captured own UI.");
            var selected = Controller.State.Snapshot.Words.Single(w => OcrSnapshot.CleanWord(w.Text).Equals("weary", StringComparison.OrdinalIgnoreCase));
            var selectedPoint = new Point((selected.Bounds.Left + selected.Bounds.Right) / 2, (selected.Bounds.Top + selected.Bounds.Bottom) / 2);
            SendMessage(Overlay.Hwnd, DefinitionOverlay.ClickMessage, selectedPoint.X, selectedPoint.Y);
            await WaitSmokeAsync(() => !Controller.State.IsLoading && Controller.State.Context is not null, "selected definition");
            if (Controller.State.Error is not null || Controller.State.Definition?.Word != "weary" || Controller.State.Mode != LookupMode.Selection || Capture.Count != 2 || smokeDefinitions.Samples.Count != 2 || smokeTranslations.Samples.Count != 1)
                throw new InvalidOperationException("Selecting a captured word did not complete its definition without recapture or translation.");
            var selectionDefinition = Controller.State.Definition;
            var selectionSource = Controller.State.Context!.Text;
            var selectionState = Controller.State;
            var selectionTranslationMs = await ClickSmokeTranslationAsync(selectionSource);
            if (Controller.State.Definition != selectionDefinition || Controller.State.Context?.Text != selectionSource || Controller.State.Mode != LookupMode.Selection || Capture.Count != 2 || smokeTranslations.Samples.Count != 2)
                throw new InvalidOperationException("Selection translation changed English definition, source, mode or capture count.");
            if (before is not null)
            {
                var after = await Connection.StatusAsync();
                var afterAccount = after.Accounts.Single(a => a.ClientId == after.ActiveClientId);
                if (before.HostId != after.HostId || before.ActiveClientId != after.ActiveClientId || account!.Email != afterAccount.Email || account.Model != afterAccount.Model || account.ReasoningEffort != afterAccount.ReasoningEffort)
                    throw new InvalidOperationException("Application/account identity changed.");
            }
            var definitionModel = ModelSelection.Resolve(providerChoice, false, []);
            var translationModel = ModelSelection.Resolve(providerChoice, true, []);
            var report = $"PASS real integrated direct and selection definitions plus clicked {Controller.TranslationLanguage.EnglishName} translations; provider={providerChoice.Provider}; 4 real requests; own-process controlled text; exactly two monitor captures/OCR; no inference on away activation; no translation before click; existing provider sign-in reused without consent.\n" +
                $"Definition model={definitionModel.Id}; effort={definitionModel.Effort ?? "automatic"}; directCaptureMs={state.Snapshot.CaptureMs:F1}; directOcrMs={state.Snapshot.OcrMs:F1}; directTotalOcrMs={state.Snapshot.TotalMs:F1}; directFirstMeaningMs={state.FirstMeaningMs:F1}; directCompletedMs={directCompletedMs:F1}; selectionTotalOcrMs={selectionState.Snapshot!.TotalMs:F1}; selectionFirstMeaningMs={selectionState.FirstMeaningMs:F1}.\n" +
                "Validated definition fields and original synthetic sentence rendered in the controlled fixture. Overall V1 acceptance is recorded in docs/v1-release.md.\n";
            report += $"Translation model={translationModel.Id}; effort={translationModel.Effort ?? "automatic"}; directMs={translationMs:F1}; selectionMs={selectionTranslationMs:F1}; English definitions/source unchanged in both modes.\n";
            SendMessage(Overlay.Hwnd, DefinitionOverlay.DismissMessage, 0, 0);
            await Task.Delay(100);
            if (Controller.State.IsOpen || IsWindowVisible(Overlay.Hwnd)) throw new InvalidOperationException("Selection dismissal failed.");
            Quit();
            if (!Overlay.HooksRemoved || IsWindow(Overlay.Hwnd) || Tray is null || Tray.Added || IsWindow(Tray.Hwnd)) throw new InvalidOperationException("Quit hooks/window/tray cleanup failed.");
            report += "PASS native selection dismissal; actual Quit removes tray, mouse and keyboard hooks and overlay.\n";
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "integrated-smoke.txt"), report);
            AppEvidence.Write("integrated-smoke", "PASS; controlled synthetic text only; credentials preserved");
        }
        catch (Exception error)
        {
            Environment.ExitCode = 1;
            var safe = error is ConnectionFailure f ? f.Category + "/" + f.Code + ": " + f.Message : error.Message;
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "integrated-smoke.txt"), "FAIL " + safe);
            AppEvidence.Write("integrated-smoke", "FAIL " + safe);
        }
        finally { Quit(); }
    }
}
