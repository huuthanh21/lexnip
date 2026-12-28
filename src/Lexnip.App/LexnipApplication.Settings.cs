using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI.Core;

namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    readonly CancellationTokenSource settingsLifetime = new();
    readonly ShortcutSettings settings = new();
    ActivationShortcut savedShortcut = null!;
    TextBlock mouseShortcutLabel = null!;
    Button mouseShortcutButton = null!;
    StackPanel mouseShortcutIdleContent = null!;
    SettingsDisclosureBody mouseShortcutDisclosure = null!;
    TextBlock mouseCapturePrompt = null!;
    InfoBar mouseShortcutFeedback = null!;
    bool recordingShortcut;

    static ScrollViewer WrapPage(UIElement content)
    {
        var host = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch };
        host.Children.Add(content);
        return new ScrollViewer
        {
            Content = host,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Disabled
        };
    }

    partial void InitializeSettings()
    {
        savedShortcut = settings.Load();
        Overlay!.SetShortcut(savedShortcut);

        // 1. Lookup page (provider, translation language, models)
        var lookupPage = SettingsDesign.PageContainer("Lookup");
        InitializeProviderSettings(lookupPage);
        InitializeModelSettings(lookupPage);
        settingsPages["lookup"] = WrapPage(lookupPage);

        // 2. Accounts page
        var accountsPage = SettingsDesign.PageContainer("Accounts");
        InitializeAccountSettings(accountsPage);
        settingsPages["accounts"] = WrapPage(accountsPage);

        // 3. Shortcuts page (mouse shortcut, gamepad shortcut, games/freeze)
        var shortcutsPage = SettingsDesign.PageContainer("Shortcuts");
        InitializeMouseShortcutSettings(shortcutsPage);
        InitializeGamepadSettings(shortcutsPage);
        InitializeGameFreezeSettings(shortcutsPage);

        if (uiPreview)
        {
            shortcutsPage.Children.Add(SettingsDesign.SectionLabel("Preview"));
            var previewRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var preview = new Button { Content = "Preview definition overlay" };
            preview.Click += (_, _) =>
            {
                var bounds = Lexnip.App.Platform.Native.MonitorBounds(new(0, 0));
                var point = new Lexnip.App.Platform.Native.Point(bounds.Left + 80, bounds.Top + 180);
                Lexnip.App.Platform.Native.SendMessage(Overlay.Hwnd, DefinitionOverlay.ActivateMessage, point.X, point.Y);
            };
            var previewMenu = new Button { Content = "Preview tray menu" };
            previewMenu.Click += (_, _) => Tray!.ShowMenu();
            previewRow.Children.Add(preview);
            previewRow.Children.Add(previewMenu);
            shortcutsPage.Children.Add(SettingsDesign.CardSurface(previewRow));
        }
        settingsPages["shortcuts"] = WrapPage(shortcutsPage);

        // 4. Startup page (packaged release only)
        var startupPage = BuildStartupPage();
        if (startupPage is not null) settingsPages["startup"] = WrapPage(startupPage);

        // 5. Help carousel page
        settingsPages["help"] = WrapPage(BuildHelpPage(ShortcutSettings.Display(savedShortcut)));
    }

    void InitializeMouseShortcutSettings(StackPanel page)
    {
        mouseShortcutLabel = SettingsDesign.Heading(ShortcutSettings.Display(savedShortcut), 13);
        mouseShortcutLabel.VerticalAlignment = VerticalAlignment.Center;

        var editGlyph = new FontIcon
        {
            Glyph = "\uE70F",
            FontSize = 12,
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            VerticalAlignment = VerticalAlignment.Center
        };

        mouseShortcutIdleContent = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center
        };
        mouseShortcutIdleContent.Children.Add(mouseShortcutLabel);
        mouseShortcutIdleContent.Children.Add(editGlyph);

        mouseShortcutButton = new Button
        {
            Content = mouseShortcutIdleContent,
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(12, 6, 12, 6),
            IsEnabled = !uiPreview
        };
        ToolTipService.SetToolTip(mouseShortcutButton, "Click to change mouse shortcut");
        AutomationProperties.SetName(mouseShortcutButton, "Change mouse shortcut");

        mouseShortcutDisclosure = new SettingsDisclosureBody { IsOpen = false };
        var inner = new StackPanel { Spacing = 10, Margin = new Thickness(34, 12, 0, 0) };
        inner.Children.Add(new Border { Style = (Style)Resources["SettingsDividerStyle"] });

        mouseCapturePrompt = SettingsDesign.Text("Hold any modifier keys (optional) and click a mouse button here", 13);
        mouseCapturePrompt.HorizontalAlignment = HorizontalAlignment.Center;
        var padHint = SettingsDesign.Text("Press Esc to cancel", 11, secondary: true);
        padHint.HorizontalAlignment = HorizontalAlignment.Center;

        var padStack = new StackPanel { Spacing = 3, HorizontalAlignment = HorizontalAlignment.Center };
        padStack.Children.Add(mouseCapturePrompt);
        padStack.Children.Add(padHint);

        var capturePad = new Border
        {
            Background = (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"],
            BorderBrush = (Brush)Application.Current.Resources["AccentFillColorDefaultBrush"],
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14, 14, 14, 14),
            Child = padStack
        };

        mouseShortcutFeedback = new InfoBar
        {
            IsOpen = false,
            IsClosable = true,
            Severity = InfoBarSeverity.Error
        };

        mouseShortcutButton.Click += (_, _) => SetShortcutRecording(!recordingShortcut);

        settingsRoot.PreviewKeyDown += (_, e) =>
        {
            if (!recordingShortcut) return;
            if (e.Key == VirtualKey.Escape)
            {
                SetShortcutRecording(false);
                e.Handled = true;
                return;
            }
            UpdateLiveModifiers();
        };
        settingsRoot.PreviewKeyUp += (_, _) =>
        {
            if (!recordingShortcut) return;
            UpdateLiveModifiers();
        };

        capturePad.PointerPressed += (_, e) =>
        {
            if (!recordingShortcut || uiPreview) return;
            var props = e.GetCurrentPoint(capturePad).Properties;
            int button =
                props.IsLeftButtonPressed ? 1 :
                props.IsRightButtonPressed ? 2 :
                props.IsMiddleButtonPressed ? 3 :
                props.IsXButton1Pressed ? 4 :
                props.IsXButton2Pressed ? 5 : 0;
            if (button == 0) return;

            bool ctrl = IsKeyDown(VirtualKey.Control);
            bool alt = IsKeyDown(VirtualKey.Menu);
            bool shift = IsKeyDown(VirtualKey.Shift);
            bool win = IsKeyDown(VirtualKey.LeftWindows) || IsKeyDown(VirtualKey.RightWindows);
            var candidate = new ActivationShortcut(button, ctrl, alt, shift, win);

            try
            {
                settings.Save(candidate);
                savedShortcut = candidate;
                Overlay!.SetShortcut(candidate);
                var display = ShortcutSettings.Display(candidate);
                mouseShortcutLabel.Text = display;
                UpdateHelpShortcutText(display);
                SetShortcutRecording(false);
            }
            catch (ArgumentException)
            {
                var buttonName = button == 1 ? "Left-click" : "Right-click";
                ShowMouseShortcutError($"Hold Ctrl, Alt, Shift, or Win with {buttonName} to keep normal clicks available.");
            }
            catch (IOException)
            {
                ShowMouseShortcutError("Could not save shortcut. Try again.");
            }
            catch (UnauthorizedAccessException)
            {
                ShowMouseShortcutError("Settings storage is unavailable.");
            }
            e.Handled = true;
        };

        inner.Children.Add(capturePad);
        inner.Children.Add(mouseShortcutFeedback);
        mouseShortcutDisclosure.Children.Add(inner);

        page.Children.Add(SettingsDesign.RowCard(
            "\uE962",
            "Mouse shortcut",
            "Word lookup or selection mode",
            mouseShortcutButton,
            mouseShortcutDisclosure));
    }

    static bool IsKeyDown(VirtualKey key) =>
        (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;

    void UpdateLiveModifiers()
    {
        if (!recordingShortcut) return;
        var mods = new List<string>();
        if (IsKeyDown(VirtualKey.Control)) mods.Add("Ctrl");
        if (IsKeyDown(VirtualKey.Menu)) mods.Add("Alt");
        if (IsKeyDown(VirtualKey.Shift)) mods.Add("Shift");
        if (IsKeyDown(VirtualKey.LeftWindows) || IsKeyDown(VirtualKey.RightWindows)) mods.Add("Win");
        mouseCapturePrompt.Text = mods.Count > 0
            ? $"{string.Join(" + ", mods)} + click a mouse button here"
            : "Hold any modifier keys (optional) and click a mouse button here";
    }

    void SetShortcutRecording(bool active)
    {
        if (mouseShortcutButton is null || mouseShortcutDisclosure is null) return;
        recordingShortcut = active;
        mouseShortcutButton.Content = active ? "Cancel" : mouseShortcutIdleContent;
        mouseShortcutDisclosure.IsOpen = active;
        if (!active)
        {
            mouseShortcutFeedback.IsOpen = false;
            mouseCapturePrompt.Text = "Hold any modifier keys (optional) and click a mouse button here";
        }
        else
        {
            UpdateLiveModifiers();
        }
    }

    void CancelShortcutRecording()
    {
        if (recordingShortcut) SetShortcutRecording(false);
    }

    void ShowMouseShortcutError(string message)
    {
        mouseShortcutFeedback.Message = message;
        mouseShortcutFeedback.Severity = InfoBarSeverity.Error;
        mouseShortcutFeedback.IsOpen = true;
    }

    partial void CloseSettings() => settingsLifetime.Cancel();
}
