using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Text;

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
    internal static Border Card(UIElement content) => new()
    {
        Style = (Style)Application.Current.Resources["SettingsCardStyle"], Child = content
    };
    internal static Grid Row(string glyph, string title, FrameworkElement? action = null)
    {
        var row = new Grid { ColumnSpacing = 16 };
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var icon = new FontIcon { Glyph = glyph, FontSize = 20, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(icon);
        var labels = Heading(title, 16); labels.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(labels, 1); row.Children.Add(labels);
        if (action is not null) { Grid.SetColumn(action, 2); row.Children.Add(action); }
        return row;
    }
}
