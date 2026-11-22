using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;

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
    TextBlock? modelCatalogStatus;
    bool renderingModelSettings;

    void InitializeModelSettings(StackPanel content)
    {
        definitionModels = AddModelSection(content, "Word definition", translation: false);
        translationModels = AddModelSection(content, "Sentence translation", translation: true);
        modelCatalogStatus = SettingsDesign.Text("", secondary: true);
        content.Children.Add(modelCatalogStatus);
        RenderModelSettings();
    }

    ModelControls AddModelSection(StackPanel content, string title, bool translation)
    {
        var controls = new ModelControls(translation);
        var section = new StackPanel { Spacing = 8 };
        section.Children.Add(SettingsDesign.Heading(title, 14));
        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new() { Width = new(3, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = new(2, GridUnitType.Star) });
        row.Children.Add(controls.Model);
        Grid.SetColumn(controls.Reasoning, 1); row.Children.Add(controls.Reasoning);
        section.Children.Add(row);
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
        if (definitionModels is null || translationModels is null || modelCatalogStatus is null || renderingModelSettings) return;
        renderingModelSettings = true;
        try
        {
            var definition = GetModelPickerState(false);
            var translation = GetModelPickerState(true);
            RenderModelSection(definitionModels, definition);
            RenderModelSection(translationModels, translation);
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
