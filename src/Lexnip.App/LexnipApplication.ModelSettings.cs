using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Media;

namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    sealed class ModelControls(bool translation)
    {
        internal readonly bool Translation = translation;
        internal readonly ComboBox Model = new() { Header = "Model", HorizontalAlignment = HorizontalAlignment.Stretch };
        internal readonly ComboBox Reasoning = new() { Header = "Reasoning", HorizontalAlignment = HorizontalAlignment.Stretch };
        internal readonly Button Restore = new() { Content = "Restore defaults" };
    }

    ModelControls? definitionModels, translationModels;
    TextBlock modelHeading = null!, modelSummary = null!, modelCatalogStatus = null!;
    Expander modelSettings = null!;
    InfoBar modelFeedback = null!;
    bool renderingModelSettings;

    void InitializeModelSettings(StackPanel panel)
    {
        var header = new StackPanel { Spacing = 2, Padding = new Thickness(0, 8, 0, 8) };
        modelHeading = SettingsDesign.Heading("", 14);
        header.Children.Add(modelHeading);
        modelSummary = SettingsDesign.Text("", secondary: true);
        modelSummary.MaxLines = 2;
        modelSummary.TextTrimming = TextTrimming.CharacterEllipsis;
        header.Children.Add(modelSummary);

        var content = new StackPanel { Spacing = 16 };
        modelCatalogStatus = SettingsDesign.Text("", secondary: true);
        content.Children.Add(modelCatalogStatus);
        definitionModels = AddModelSection(content, "Word definition", translation: false);
        translationModels = AddModelSection(content, "Sentence translation", translation: true);
        modelFeedback = new InfoBar { IsOpen = false, IsClosable = true, Severity = InfoBarSeverity.Error };
        content.Children.Add(modelFeedback);

        var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        // Counter the native header inset so the disclosure text aligns with the account rows.
        const double headerInset = 16;
        modelSettings = new Expander
        {
            Header = header, Content = content,
            Template = (ControlTemplate)Resources["SettingsDisclosureTemplate"],
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(-headerInset, 0, -headerInset, 0),
            Padding = new Thickness(headerInset, 4, headerInset, 0)
        };
        modelSettings.Resources["ExpanderHeaderBackground"] = transparent;
        modelSettings.Resources["ExpanderHeaderBorderBrush"] = transparent;

        var section = new StackPanel { Spacing = 4 };
        section.Children.Add(new Border { Style = (Style)Resources["SettingsDividerStyle"] });
        section.Children.Add(modelSettings);
        panel.Children.Add(section);
        RenderModelSettings();
    }

    ModelControls AddModelSection(StackPanel content, string title, bool translation)
    {
        var controls = new ModelControls(translation);
        var section = new StackPanel { Spacing = 8 };
        section.Children.Add(SettingsDesign.Heading(title, 14));
        var fields = new Grid();
        fields.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        fields.ColumnDefinitions.Add(new() { Width = new(180) });
        fields.RowDefinitions.Add(new() { Height = GridLength.Auto });
        fields.RowDefinitions.Add(new() { Height = GridLength.Auto });
        fields.Children.Add(controls.Model);
        fields.Children.Add(controls.Reasoning);
        void ArrangeFields(double width)
        {
            bool stacked = width < 540;
            fields.ColumnSpacing = stacked ? 0 : 12;
            fields.RowSpacing = stacked ? 8 : 0;
            Grid.SetColumnSpan(controls.Model, stacked ? 2 : 1);
            Grid.SetColumnSpan(controls.Reasoning, stacked ? 2 : 1);
            Grid.SetColumn(controls.Reasoning, stacked ? 0 : 1);
            Grid.SetRow(controls.Reasoning, stacked ? 1 : 0);
        }
        ArrangeFields(0);
        fields.SizeChanged += (_, args) => ArrangeFields(args.NewSize.Width);
        section.Children.Add(fields);
        section.Children.Add(controls.Restore);
        content.Children.Add(section);

        AutomationProperties.SetName(controls.Model, title + " model");
        AutomationProperties.SetName(controls.Reasoning, title + " reasoning");
        AutomationProperties.SetName(controls.Restore, "Restore " + title.ToLowerInvariant() + " defaults");
        controls.Model.SelectionChanged += (_, _) =>
        {
            if (renderingModelSettings || controls.Model.SelectedItem is not ComboBoxItem { Tag: ModelPickerOption option }) return;
            SaveModelSettings(controls, new ModelPreference(option.Value));
        };
        controls.Reasoning.SelectionChanged += (_, _) =>
        {
            if (renderingModelSettings || controls.Reasoning.SelectedItem is not ComboBoxItem { Tag: ModelPickerOption option }) return;
            var preference = GetModelPickerState(controls.Translation).Preference;
            SaveModelSettings(controls, preference with { Reasoning = option.Value });
        };
        controls.Restore.Click += (_, _) => SaveModelSettings(controls, new ModelPreference());
        return controls;
    }

    void SaveModelSettings(ModelControls controls, ModelPreference preference)
    {
        if (AccountChangesDisabled) return;
        TrySaveModelPreference(controls.Translation, preference);
        RenderModelSettings();
    }

    void RenderModelSettings()
    {
        if (definitionModels is null || translationModels is null || renderingModelSettings) return;
        renderingModelSettings = true;
        try
        {
            var definition = GetModelPickerState(false);
            var translation = GetModelPickerState(true);
            RenderModelSection(definitionModels, definition);
            RenderModelSection(translationModels, translation);
            var providerName = providerChoice.Provider == "ChatGPT" ? "ChatGPT" : "Gemini";
            modelHeading.Text = $"Models for {providerName}";
            AutomationProperties.SetName(modelSettings, modelHeading.Text);
            var definitionLabel = definition.Models.First(option => option.Value == definition.Preference.Model).Label;
            var translationLabel = translation.Models.First(option => option.Value == translation.Preference.Model).Label;
            modelSummary.Text = definitionLabel == translationLabel
                ? definitionLabel + " for both actions"
                : $"Word definition: {definitionLabel}\nSentence translation: {translationLabel}";
            var status = definition.Status ?? translation.Status;
            modelCatalogStatus.Text = status ?? "";
            modelCatalogStatus.Visibility = string.IsNullOrEmpty(status) ? Visibility.Collapsed : Visibility.Visible;
        }
        finally { renderingModelSettings = false; }
    }

    void RenderModelSection(ModelControls controls, ModelPickerState state)
    {
        SetModelOptions(controls.Model, state.Models, state.Preference.Model);
        SetModelOptions(controls.Reasoning, state.Reasoning, state.Preference.Reasoning);
        controls.Model.IsEnabled = !AccountChangesDisabled && HasAlternative(state.Models, state.Preference.Model);
        controls.Reasoning.IsEnabled = !AccountChangesDisabled && HasAlternative(state.Reasoning, state.Preference.Reasoning);
        controls.Restore.IsEnabled = !AccountChangesDisabled &&
            (state.Preference.Model is not null || state.Preference.Reasoning is not null);
    }

    static bool HasAlternative(IReadOnlyList<ModelPickerOption> options, string? selected) =>
        options.Any(option => option.Value != selected);

    static void SetModelOptions(ComboBox selector, IReadOnlyList<ModelPickerOption> options, string? selected)
    {
        var unchanged = selector.Items.Count == options.Count &&
            selector.Items.Cast<ComboBoxItem>().Select(item => item.Tag).SequenceEqual(options);
        if (!unchanged)
        {
            selector.Items.Clear();
            foreach (var option in options)
                selector.Items.Add(new ComboBoxItem { Content = option.Label, Tag = option });
        }
        var selectedItem = selector.Items.Cast<ComboBoxItem>()
            .FirstOrDefault(item => item.Tag is ModelPickerOption option && option.Value == selected);
        if (selector.SelectedItem as ComboBoxItem != selectedItem) selector.SelectedItem = selectedItem;
    }
}
