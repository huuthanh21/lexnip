using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace Lexnip.App;

// Use WinUI's theme resources so cards, text and controls follow Windows contrast/theme settings.
internal static class SettingsDesign
{
    internal static TextBlock Text(string text, double size = 14, bool secondary = false) => new()
    {
        Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap,
        Style = (Style)Application.Current.Resources[secondary ? "SettingsSecondaryTextStyle" : "SettingsTextStyle"]
    };

    internal static TextBlock Heading(string text, double size = 20)
    {
        var heading = Text(text, size); heading.FontWeight = FontWeights.SemiBold; return heading;
    }

    internal static StackPanel PageContainer(string title)
    {
        var page = new StackPanel
        {
            Spacing = 4,
            Padding = new Thickness(28, 20, 28, 28),
            MaxWidth = 720,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var heading = Heading(title, 24);
        heading.Margin = new Thickness(0, 0, 0, 14);
        page.Children.Add(heading);
        return page;
    }

    internal static TextBlock SectionLabel(string text, double topMargin = 20)
    {
        var label = Heading(text, 14);
        label.Margin = new Thickness(0, topMargin, 0, 6);
        return label;
    }

    internal static Border CardSurface(UIElement child, Thickness? padding = null) => new()
    {
        Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
        BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(6),
        Padding = padding ?? new Thickness(16, 13, 16, 13),
        Child = child
    };

    internal static Border RowCard(string? glyph, string title, string? description, FrameworkElement trailing, UIElement? bodyBelow = null, TextBlock? titleBlock = null, TextBlock? descriptionBlock = null)
    {
        var stack = new StackPanel { Spacing = 0 };
        var header = new Grid { ColumnSpacing = 14, MinHeight = 32 };
        if (glyph is not null)
        {
            header.ColumnDefinitions.Add(new() { Width = new(20) });
            var icon = new FontIcon { Glyph = glyph, FontSize = 16, VerticalAlignment = VerticalAlignment.Center };
            header.Children.Add(icon);
        }
        header.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });

        var labels = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        var titleText = titleBlock ?? Text(title, 14);
        if (titleBlock is not null) titleText.Text = title;
        labels.Children.Add(titleText);
        if (descriptionBlock is not null)
        {
            descriptionBlock.Text = description ?? "";
            descriptionBlock.Visibility = string.IsNullOrEmpty(description) ? Visibility.Collapsed : Visibility.Visible;
            labels.Children.Add(descriptionBlock);
        }
        else if (!string.IsNullOrEmpty(description))
        {
            labels.Children.Add(Text(description, 12, secondary: true));
        }

        int labelCol = glyph is not null ? 1 : 0;
        Grid.SetColumn(labels, labelCol);
        header.Children.Add(labels);

        Grid.SetColumn(trailing, labelCol + 1);
        header.Children.Add(trailing);
        stack.Children.Add(header);

        if (bodyBelow is not null) stack.Children.Add(bodyBelow);
        return CardSurface(stack);
    }

    // Crisp vector provider brand icons (Gemini 4-point star & ChatGPT hexagonal knot)
    internal static FrameworkElement ProviderIcon(string name, double size = 20)
    {
        const string geminiPath =
            "M12,1.5 C12,7.4 16.6,12 22.5,12 C16.6,12 12,16.6 12,22.5 C12,16.6 7.4,12 1.5,12 C7.4,12 12,7.4 12,1.5 Z";
        const string openAiPath =
            "M22.2819 9.8211a5.9847 5.9847 0 0 0-.5157-4.9108 6.0462 6.0462 0 0 0-6.5098-2.9A6.0651 6.0651 0 0 0 4.9807 4.1818a5.9847 5.9847 0 0 0-3.9977 2.9 6.0462 6.0462 0 0 0 .7427 7.0966 5.98 5.98 0 0 0 .511 4.9107 6.051 6.051 0 0 0 6.5146 2.9001A5.9847 5.9847 0 0 0 13.2599 24a6.0557 6.0557 0 0 0 5.7718-4.2058 5.9894 5.9894 0 0 0 3.9977-2.9001 6.0557 6.0557 0 0 0-.7475-7.0729zM13.2599 22.4292a4.4755 4.4755 0 0 1-2.8764-1.0408l.1419-.0804 4.7783-2.7582a.7948.7948 0 0 0 .3927-.6813v-6.7369l2.02 1.1686a.071.071 0 0 1 .038.052v5.5826a4.504 4.504 0 0 1-4.4945 4.4944zM3.5992 18.3038a4.4708 4.4708 0 0 1-.5346-3.0137l.142.0852 4.783 2.7582a.7712.7712 0 0 0 .7806 0l5.8428-3.3685v2.3324a.0804.0804 0 0 1-.0332.0615L9.74 19.9502a4.4992 4.4992 0 0 1-6.1408-1.6464zM2.3408 7.8956a4.485 4.485 0 0 1 2.3655-1.9728V11.6a.7664.7664 0 0 0 .3879.6765l5.8144 3.3543-2.0201 1.1685a.0757.0757 0 0 1-.071 0l-4.8303-2.7865A4.504 4.504 0 0 1 2.3408 7.872zM18.9371 11.7514L13.1038 8.364 15.1192 7.2a.0757.0757 0 0 1 .071 0l4.8303 2.7913a4.4944 4.4944 0 0 1-.6765 8.1042v-5.6772a.79.79 0 0 0-.407-.667zM20.9478 8.7283l-.142-.0852-4.7735-2.7818a.7759.7759 0 0 0-.7854 0L9.409 9.2297V6.8974a.0662.0662 0 0 1 .0284-.0615l4.8303-2.7866a4.4992 4.4992 0 0 1 6.6802 4.66zM8.3065 12.863l-2.02-1.1638a.0804.0804 0 0 1-.038-.0567V6.0742a4.4992 4.4992 0 0 1 7.3757-3.4537l-.142.0805L8.704 5.459a.7948.7948 0 0 0-.3927.6813zM9.4041 10.4976l2.602-1.4998 2.6069 1.4998v2.9994l-2.5974 1.4997-2.6067-1.4997Z";

        var data = name == "Gemini" ? geminiPath : openAiPath;
        var brush = name == "Gemini"
            ? new SolidColorBrush(Windows.UI.Color.FromArgb(255, 138, 180, 248))
            : (Brush)Application.Current.Resources["TextFillColorPrimaryBrush"];

        var path = (Microsoft.UI.Xaml.Shapes.Path)XamlReader.Load(
            $"<Path xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" Data=\"{data}\" Stretch=\"Uniform\" />");
        path.Fill = brush;
        return new Viewbox
        {
            Width = size,
            Height = size,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = path
        };
    }
}
