using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    sealed class ModelControls(bool translation)
    {
        internal readonly bool Translation = translation;
        internal readonly ComboBox Model = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
        internal readonly ComboBox Reasoning = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
        internal readonly HyperlinkButton Reset = new()
        {
            Content = "Reset",
            FontSize = 12,
            Padding = new Thickness(6, 0, 2, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Visibility = Visibility.Collapsed
        };
    }

    ModelControls? definitionModels, translationModels;
    TextBlock modelHeading = null!, modelCatalogStatus = null!;
    InfoBar modelFeedback = null!;
    bool renderingModelSettings;

    void InitializeModelSettings(StackPanel page)
    {
        modelHeading = SettingsDesign.SectionLabel("");
        page.Children.Add(modelHeading);

        modelCatalogStatus = SettingsDesign.Text("", 12, secondary: true);
        modelCatalogStatus.Margin = new Thickness(0, 0, 0, 6);
        modelCatalogStatus.Visibility = Visibility.Collapsed;
        page.Children.Add(modelCatalogStatus);

        definitionModels = AddModelCard(page, "Word definition", translation: false);
        translationModels = AddModelCard(page, "Context translation", translation: true);

        modelFeedback = new InfoBar
        {
            IsOpen = false,
            IsClosable = true,
            Severity = InfoBarSeverity.Error,
            Margin = new Thickness(0, 4, 0, 0)
        };
        page.Children.Add(modelFeedback);

        RenderModelSettings();
    }

    ModelControls AddModelCard(StackPanel page, string title, bool translation)
    {
        var controls = new ModelControls(translation);

        var topRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        topRow.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        topRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });

        var heading = SettingsDesign.Heading(title, 14);
        heading.VerticalAlignment = VerticalAlignment.Top;
        topRow.Children.Add(heading);

        Grid.SetColumn(controls.Reset, 1);
        topRow.Children.Add(controls.Reset);

        var modelField = new StackPanel { Spacing = 4 };
        modelField.Children.Add(SettingsDesign.Text("Model", 12, secondary: true));
        modelField.Children.Add(controls.Model);

        var reasonField = new StackPanel { Spacing = 4 };
        reasonField.Children.Add(SettingsDesign.Text("Reasoning", 12, secondary: true));
        reasonField.Children.Add(controls.Reasoning);

        var fields = new Grid();
        fields.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        fields.ColumnDefinitions.Add(new() { Width = new(168) });
        fields.RowDefinitions.Add(new() { Height = GridLength.Auto });
        fields.RowDefinitions.Add(new() { Height = GridLength.Auto });
        fields.Children.Add(modelField);
        fields.Children.Add(reasonField);

        void ArrangeFields(double width)
        {
            bool stacked = width > 0 && width < 440;
            fields.ColumnSpacing = stacked ? 0 : 12;
            fields.RowSpacing = stacked ? 8 : 0;
            Grid.SetColumnSpan(modelField, stacked ? 2 : 1);
            Grid.SetColumnSpan(reasonField, stacked ? 2 : 1);
            Grid.SetColumn(reasonField, stacked ? 0 : 1);
            Grid.SetRow(reasonField, stacked ? 1 : 0);
        }
        ArrangeFields(500);
        fields.SizeChanged += (_, args) => ArrangeFields(args.NewSize.Width);

        var content = new StackPanel();
        content.Children.Add(topRow);
        content.Children.Add(fields);
        page.Children.Add(SettingsDesign.CardSurface(content, new Thickness(16, 12, 16, 14)));

        AutomationProperties.SetName(controls.Model, title + " model");
        AutomationProperties.SetName(controls.Reasoning, title + " reasoning");
        AutomationProperties.SetName(controls.Reset, "Reset " + title.ToLowerInvariant() + " defaults");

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
        controls.Reset.Click += (_, _) => SaveModelSettings(controls, new ModelPreference());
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
        bool isCustom = state.Preference.Model is not null || state.Preference.Reasoning is not null;
        controls.Reset.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
        controls.Reset.IsEnabled = !AccountChangesDisabled && isCustom;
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
