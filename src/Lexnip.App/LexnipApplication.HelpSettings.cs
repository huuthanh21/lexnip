using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    TextBlock? helpDirectShortcutBadge;
    TextBlock? helpSelectionShortcutBadge;

    void UpdateHelpShortcutText(string shortcutText)
    {
        if (helpDirectShortcutBadge is not null) helpDirectShortcutBadge.Text = shortcutText;
        if (helpSelectionShortcutBadge is not null) helpSelectionShortcutBadge.Text = $"{shortcutText} away from text";
    }

    UIElement BuildHelpPage(string shortcutText)
    {
        var page = SettingsDesign.PageContainer("Help");

        var flip = new FlipView
        {
            Height = 400,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent)
        };

        flip.Items.Add(BuildHelpSlide(
            BuildTriggerVisual(shortcutText),
            "Look up a word",
            "Point at any English word on screen and press your mouse shortcut. Lexnip reads it locally without leaving your game."));

        flip.Items.Add(BuildHelpSlide(
            BuildSelectionModeVisual(shortcutText),
            "Selection mode",
            "Press your shortcut away from text to highlight every passage on screen. Click any word or drag across a phrase like \"bite the bullet\"."));

        flip.Items.Add(BuildHelpSlide(
            BuildLookupOverlayVisual(),
            "Read and translate",
            "Reveal the word translation, switch to Usage & examples, or click Translate context. Press Esc to close."));

        flip.Items.Add(BuildHelpSlide(
            BuildControllerVisual(),
            "Use a controller",
            "Enable Gamepad shortcut in Shortcuts. Point with the left stick, tap A for a word, hold A to drag a phrase, scroll with the right stick, and press B to go back."));

        var pager = new PipsPager
        {
            NumberOfPages = 4,
            SelectedPageIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        var prevBtn = new Button { Content = "Previous", IsEnabled = false };
        var nextBtn = new Button { Content = "Next" };

        void SyncControls()
        {
            var idx = Math.Clamp(flip.SelectedIndex, 0, 3);
            if (pager.SelectedPageIndex != idx) pager.SelectedPageIndex = idx;
            prevBtn.IsEnabled = idx > 0;
            nextBtn.IsEnabled = idx < 3;
        }

        flip.SelectionChanged += (_, _) => SyncControls();
        pager.SelectedIndexChanged += (_, _) =>
        {
            if (flip.SelectedIndex != pager.SelectedPageIndex)
                flip.SelectedIndex = pager.SelectedPageIndex;
        };
        prevBtn.Click += (_, _) => { if (flip.SelectedIndex > 0) flip.SelectedIndex--; };
        nextBtn.Click += (_, _) => { if (flip.SelectedIndex < 3) flip.SelectedIndex++; };

        var navRow = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        navRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        navRow.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        navRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        navRow.Children.Add(prevBtn);
        Grid.SetColumn(pager, 1);
        navRow.Children.Add(pager);
        Grid.SetColumn(nextBtn, 2);
        navRow.Children.Add(nextBtn);

        page.Children.Add(flip);
        page.Children.Add(navRow);
        return page;
    }

    static UIElement BuildHelpSlide(FrameworkElement visual, string title, string caption)
    {
        var grid = new Grid { RowSpacing = 14 };
        grid.RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new() { Height = GridLength.Auto });

        var stage = new Border
        {
            Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Child = visual
        };
        grid.Children.Add(stage);

        var copy = new StackPanel { Spacing = 4, Padding = new Thickness(4, 0, 4, 0) };
        copy.Children.Add(SettingsDesign.Heading(title, 16));
        copy.Children.Add(SettingsDesign.Text(caption, 13, secondary: true));
        Grid.SetRow(copy, 1);
        grid.Children.Add(copy);

        return grid;
    }

    FrameworkElement BuildTriggerVisual(string shortcutText)
    {
        var accentBrush = (Brush)Application.Current.Resources["AccentTextFillColorPrimaryBrush"];
        var highlightBg = new SolidColorBrush(Windows.UI.Color.FromArgb(65, 250, 204, 21));
        var highlightBorder = new SolidColorBrush(Windows.UI.Color.FromArgb(180, 250, 204, 21));

        var scene = new StackPanel
        {
            Spacing = 18,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Padding = new Thickness(28)
        };

        var dialogue = new Border
        {
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(140, 14, 17, 22)),
            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(20, 14, 20, 14)
        };
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        line.Children.Add(SettingsDesign.Text("It is here I shall plant my", 15, secondary: true));
        line.Children.Add(new Border
        {
            Background = highlightBg,
            BorderBrush = highlightBorder,
            BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 1, 6, 2),
            Child = SettingsDesign.Heading("eyrie", 15)
        });
        dialogue.Child = line;
        scene.Children.Add(dialogue);

        helpDirectShortcutBadge = SettingsDesign.Heading(shortcutText, 13);
        var actionRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center };
        actionRow.Children.Add(new FontIcon { Glyph = "\uE962", FontSize = 18, Foreground = accentBrush, VerticalAlignment = VerticalAlignment.Center });
        actionRow.Children.Add(new Border
        {
            Background = (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"],
            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(12, 5, 12, 5),
            Child = helpDirectShortcutBadge
        });
        scene.Children.Add(actionRow);

        return scene;
    }

    FrameworkElement BuildSelectionModeVisual(string shortcutText)
    {
        var dimBackdrop = new Border
        {
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(170, 10, 12, 16)),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(24)
        };

        var containerBg = new SolidColorBrush(Windows.UI.Color.FromArgb(230, 32, 36, 44));
        var containerBorder = new SolidColorBrush(Windows.UI.Color.FromArgb(110, 255, 255, 255));
        var highlightBg = new SolidColorBrush(Windows.UI.Color.FromArgb(88, 250, 204, 21));
        var highlightBorder = new SolidColorBrush(Windows.UI.Color.FromArgb(200, 250, 204, 21));

        var layout = new Grid { RowSpacing = 14 };
        layout.RowDefinitions.Add(new() { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new() { Height = GridLength.Auto });

        var topBox = new Border
        {
            Background = containerBg,
            BorderBrush = containerBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 8, 14, 8),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = SettingsDesign.Text("Harbor lamps flickered in the rain.", 13, secondary: true)
        };
        layout.Children.Add(topBox);

        var phraseLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
        phraseLine.Children.Add(SettingsDesign.Text("He had to", 14));
        phraseLine.Children.Add(new Border
        {
            Background = highlightBg,
            BorderBrush = highlightBorder,
            BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 1, 6, 2),
            Child = SettingsDesign.Heading("bite the bullet", 14)
        });
        phraseLine.Children.Add(SettingsDesign.Text("and face the storm.", 14));

        var mainBox = new Border
        {
            Background = containerBg,
            BorderBrush = containerBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16, 12, 16, 12),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = phraseLine
        };
        Grid.SetRow(mainBox, 1);
        layout.Children.Add(mainBox);

        helpSelectionShortcutBadge = SettingsDesign.Text($"{shortcutText} away from text", 12);
        var hintRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center };
        hintRow.Children.Add(new Border
        {
            Background = (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"],
            BorderBrush = containerBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(10, 4, 10, 4),
            Child = helpSelectionShortcutBadge
        });
        var arrow = SettingsDesign.Text("→", 12, secondary: true);
        arrow.VerticalAlignment = VerticalAlignment.Center;
        hintRow.Children.Add(arrow);
        hintRow.Children.Add(new Border
        {
            Background = (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"],
            BorderBrush = containerBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(10, 4, 10, 4),
            Child = SettingsDesign.Text("Click word or drag phrase", 12)
        });
        Grid.SetRow(hintRow, 2);
        layout.Children.Add(hintRow);

        dimBackdrop.Child = layout;
        return dimBackdrop;
    }

    static FrameworkElement BuildLookupOverlayVisual()
    {
        var assetPath = Path.Combine(AppContext.BaseDirectory, "Assets", "help-lookup.webp");
        if (File.Exists(assetPath))
        {
            var img = new Image
            {
                Source = new BitmapImage(new Uri(assetPath)),
                Stretch = Stretch.UniformToFill,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            return new Border
            {
                CornerRadius = new CornerRadius(7),
                Child = img
            };
        }

        var fallback = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        fallback.Children.Add(SettingsDesign.Heading("eyrie", 22));
        fallback.Children.Add(SettingsDesign.Text("A nest or home high up, especially on a cliff or mountain.", 13, secondary: true));
        return fallback;
    }

    static FrameworkElement BuildControllerVisual()
    {
        var canvas = new Canvas { Width = 430, Height = 216, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        var bodyPath = (Microsoft.UI.Xaml.Shapes.Path)XamlReader.Load(
            "<Path xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
            "Data=\"M 153,48 C 173,40 257,40 277,48 C 301,57 321,88 327,134 C 331,162 315,182 295,178 C 277,174 267,150 251,140 L 179,140 C 163,150 153,174 135,178 C 115,182 99,162 103,134 C 109,88 129,57 153,48 Z\" " +
            "StrokeThickness=\"1.8\" />");
        bodyPath.Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(45, 255, 255, 255));
        bodyPath.Stroke = new SolidColorBrush(Windows.UI.Color.FromArgb(140, 255, 255, 255));
        canvas.Children.Add(bodyPath);

        var accent = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 96, 205, 255));
        var green = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 108, 203, 95));
        var red = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 120, 130));
        var dim = new SolidColorBrush(Windows.UI.Color.FromArgb(70, 255, 255, 255));

        void AddCircle(double cx, double cy, double r, Brush fill, Brush? stroke = null, string? text = null)
        {
            var holder = new Grid { Width = r * 2, Height = r * 2 };
            var e = new Microsoft.UI.Xaml.Shapes.Ellipse { Fill = fill };
            if (stroke is not null) { e.Stroke = stroke; e.StrokeThickness = 1.6; }
            holder.Children.Add(e);
            if (text is not null)
            {
                holder.Children.Add(new TextBlock
                {
                    Text = text,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Microsoft.UI.Colors.Black),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Padding = new Thickness(0, 0, 0, 0.5)
                });
            }
            Canvas.SetLeft(holder, cx - r);
            Canvas.SetTop(holder, cy - r);
            canvas.Children.Add(holder);
        }

        AddCircle(215, 70, 9, dim, new SolidColorBrush(Windows.UI.Color.FromArgb(120, 255, 255, 255)));

        AddCircle(157, 88, 15, new SolidColorBrush(Windows.UI.Color.FromArgb(55, 96, 205, 255)), accent);
        AddCircle(157, 88, 7, accent);

        var dpadH = new Microsoft.UI.Xaml.Shapes.Rectangle { Width = 24, Height = 8, RadiusX = 2, RadiusY = 2, Fill = dim };
        Canvas.SetLeft(dpadH, 171); Canvas.SetTop(dpadH, 114); canvas.Children.Add(dpadH);
        var dpadV = new Microsoft.UI.Xaml.Shapes.Rectangle { Width = 8, Height = 24, RadiusX = 2, RadiusY = 2, Fill = dim };
        Canvas.SetLeft(dpadV, 179); Canvas.SetTop(dpadV, 106); canvas.Children.Add(dpadV);

        AddCircle(249, 118, 15, new SolidColorBrush(Windows.UI.Color.FromArgb(55, 96, 205, 255)), accent);
        AddCircle(249, 118, 7, accent);

        AddCircle(279, 70, 7, dim);
        AddCircle(263, 86, 7, dim);
        AddCircle(295, 86, 8.5, red, null, "B");
        AddCircle(279, 102, 8.5, green, null, "A");

        void AddTag(double left, double top, string title, string sub, Brush dot)
        {
            var stack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            stack.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 7, Height = 7, Fill = dot, VerticalAlignment = VerticalAlignment.Center });
            var txt = new StackPanel { Spacing = 0 };
            txt.Children.Add(SettingsDesign.Heading(title, 12));
            txt.Children.Add(SettingsDesign.Text(sub, 11, secondary: true));
            stack.Children.Add(txt);
            Canvas.SetLeft(stack, left);
            Canvas.SetTop(stack, top);
            canvas.Children.Add(stack);
        }

        AddTag(8, 66, "Left stick", "Point", accent);
        AddTag(340, 56, "B", "Back or close", red);
        AddTag(340, 108, "A", "Word, or hold", green);
        AddTag(172, 178, "Right stick", "Scroll", accent);

        return new Viewbox
        {
            Stretch = Stretch.Uniform,
            MaxHeight = 260,
            Margin = new Thickness(16, 12, 16, 8),
            Child = canvas
        };
    }
}
