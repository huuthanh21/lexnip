using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    ComboBox providerSelector = null!;
    InfoBar providerFeedback = null!;
    void InitializeProviderSettings(StackPanel panel)
    {
        var content = new StackPanel { Spacing = 12 };
        providerSelector = new ComboBox { Width = 180, HorizontalAlignment = HorizontalAlignment.Right };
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
                RenderModelSettings();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                providerSelector.SelectedIndex = providerChoice.Provider == "ChatGPT" ? 1 : 0;
                providerFeedback.Message = "Could not save the provider. Try again.";
                providerFeedback.IsOpen = true;
            }
        };
        content.Children.Add(SettingsDesign.Row("\uE8F2", "Definitions and translation", providerSelector));
        InitializeModelSettings(content);
        content.Children.Add(providerFeedback);
        panel.Children.Add(SettingsDesign.Card(content));
        providerSelector.IsEnabled = !AccountChangesDisabled;
    }
}
