using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    ComboBox providerSelector = null!;
    InfoBar providerFeedback = null!;
    void InitializeProviderSettings(StackPanel content)
    {
        providerSelector = new ComboBox { Width = 160, VerticalAlignment = VerticalAlignment.Center };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(providerSelector, "Language provider");
        providerSelector.Items.Add("Gemini"); providerSelector.Items.Add("ChatGPT");
        providerSelector.SelectedIndex = providerChoice.Provider == "ChatGPT" ? 1 : 0;
        providerFeedback = new InfoBar { IsOpen = false, IsClosable = true, Severity = InfoBarSeverity.Error };
        providerSelector.SelectionChanged += (_, _) =>
        {
            var choice = providerChoice with { Provider = providerSelector.SelectedIndex == 1 ? "ChatGPT" : "Antigravity" };
            if (choice == providerChoice) return;
            try
            {
                providerSettings.Save(choice);
                Controller!.Dismiss(); providerChoice = choice; languageProvider!.Configure(choice);
                providerFeedback.IsOpen = false;
                modelFeedback.IsOpen = false;
                UpdateSelectedAccount();
                RenderModelSettings();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                providerSelector.SelectedIndex = providerChoice.Provider == "ChatGPT" ? 1 : 0;
                providerFeedback.Message = "Could not save the provider. Try again.";
                providerFeedback.IsOpen = true;
            }
        };
        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var label = SettingsDesign.Text("Provider for definitions and translation");
        label.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(label);
        Grid.SetColumn(providerSelector, 1); row.Children.Add(providerSelector);
        var provider = new StackPanel { Spacing = 4 };
        provider.Children.Add(row);
        provider.Children.Add(providerFeedback);
        content.Children.Add(provider);
        providerSelector.IsEnabled = !AccountChangesDisabled;
    }
}
