using System.Globalization;
using Lexnip.Connection;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.System;

namespace Lexnip.App;

public sealed partial class LexnipApplication
{
    const double ProviderControlWidth = 192;

    sealed class LanguageRowViews
    {
        internal required Grid Root;
        internal required FontIcon Check;
        internal required TextBlock English;
        internal required TextBlock Native;
        internal required TextBlock Code;
    }

    DropDownButton translationLanguage = null!;
    TextBox languageSearch = null!;
    ListView languageList = null!;
    TextBlock translationLanguageLabel = null!;
    TextBlock translationLanguageText = null!;
    ComboBox providerSelector = null!;
    InfoBar providerFeedback = null!;

    CultureInfo CurrentTranslationLanguage() => TranslationLanguages.Resolve(providerChoice.TranslationLanguage);

    static string FormatLanguageTooltip(CultureInfo language) =>
        !string.IsNullOrWhiteSpace(language.NativeName) &&
        !language.NativeName.Equals(language.EnglishName, StringComparison.OrdinalIgnoreCase)
            ? $"{language.EnglishName} ({language.NativeName}, {language.Name})"
            : $"{language.EnglishName} ({language.Name})";

    static CultureInfo[] MatchTranslationLanguages(IReadOnlyList<CultureInfo> languages, string query)
    {
        if (query.Length == 0) return languages.ToArray();
        return languages
            .Select(language => (Language: language, Rank: RankTranslationLanguage(language, query)))
            .Where(item => item.Rank < int.MaxValue)
            .OrderBy(item => item.Rank)
            .ThenBy(item => item.Language.EnglishName, StringComparer.OrdinalIgnoreCase)
            .Select(item => item.Language)
            .ToArray();
    }

    static int RankTranslationLanguage(CultureInfo language, string query)
    {
        if (language.Name.Equals(query, StringComparison.OrdinalIgnoreCase) ||
            language.EnglishName.Equals(query, StringComparison.OrdinalIgnoreCase) ||
            language.NativeName.Equals(query, StringComparison.OrdinalIgnoreCase))
            return 0;
        if (language.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase))
            return 1;
        if (language.EnglishName.StartsWith(query, StringComparison.OrdinalIgnoreCase) ||
            language.NativeName.StartsWith(query, StringComparison.OrdinalIgnoreCase))
            return 2;
        if (language.EnglishName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            language.NativeName.Contains(query, StringComparison.OrdinalIgnoreCase))
            return 3;
        return int.MaxValue;
    }

    LanguageRowViews CreateLanguageRow()
    {
        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new() { Width = new(16) });
        row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });

        var check = new FontIcon
        {
            Glyph = "\uE73E",
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        row.Children.Add(check);

        var names = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        var english = SettingsDesign.Text("", 14);
        english.TextWrapping = TextWrapping.NoWrap;
        english.TextTrimming = TextTrimming.CharacterEllipsis;
        var native = SettingsDesign.Text("", 12, secondary: true);
        native.TextWrapping = TextWrapping.NoWrap;
        native.TextTrimming = TextTrimming.CharacterEllipsis;
        names.Children.Add(english);
        names.Children.Add(native);
        Grid.SetColumn(names, 1);
        row.Children.Add(names);

        var code = SettingsDesign.Text("", 12, secondary: true);
        code.TextWrapping = TextWrapping.NoWrap;
        code.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(code, 2);
        row.Children.Add(code);

        return new LanguageRowViews { Root = row, Check = check, English = english, Native = native, Code = code };
    }

    void UpdateTranslationLanguageDisplay()
    {
        var current = CurrentTranslationLanguage();
        translationLanguageText.Text = current.EnglishName;
        ToolTipService.SetToolTip(translationLanguage, FormatLanguageTooltip(current));
        AutomationProperties.SetName(translationLanguage, $"Translation language, {current.EnglishName}");
    }

    void SetProviderFeedback(string? message)
    {
        if (string.IsNullOrEmpty(message))
        {
            providerFeedback.IsOpen = false;
            providerFeedback.Visibility = Visibility.Collapsed;
            return;
        }
        providerFeedback.Message = message;
        providerFeedback.Visibility = Visibility.Visible;
        providerFeedback.IsOpen = true;
    }

    void SelectTranslationLanguage(CultureInfo language)
    {
        SetProviderFeedback(null);
        if (language.Name.Equals(providerChoice.TranslationLanguage, StringComparison.OrdinalIgnoreCase))
        {
            UpdateTranslationLanguageDisplay();
            return;
        }
        var choice = providerChoice with { TranslationLanguage = language.Name };
        try
        {
            providerSettings.Save(choice);
            Controller!.Dismiss();
            Controller.TranslationLanguage = language;
            providerChoice = choice;
            languageProvider!.Configure(choice);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SetProviderFeedback("Could not save the translation language. Try again.");
        }
        UpdateTranslationLanguageDisplay();
    }

    void InitializeTranslationLanguage(StackPanel content)
    {
        var languages = TranslationLanguages.All;
        translationLanguageText = new TextBlock
        {
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        translationLanguage = new DropDownButton
        {
            Width = ProviderControlWidth,
            MinHeight = 32,
            Padding = new Thickness(12, 5, 14, 6),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = translationLanguageText,
            IsEnabled = !AccountChangesDisabled
        };

        languageSearch = new TextBox
        {
            PlaceholderText = "Search name, native name, or code",
            Padding = new Thickness(32, 5, 6, 6)
        };
        AutomationProperties.SetName(languageSearch, "Search translation languages");
        var searchGlyph = new FontIcon
        {
            Glyph = "\uE721",
            FontSize = 13,
            Opacity = 0.65,
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(11, 0, 0, 0)
        };
        var searchBox = new Grid { Margin = new Thickness(8, 8, 8, 8) };
        searchBox.Children.Add(languageSearch);
        searchBox.Children.Add(searchGlyph);

        languageList = new ListView
        {
            MaxHeight = 276,
            Padding = new Thickness(4),
            SelectionMode = ListViewSelectionMode.Single,
            IsItemClickEnabled = true,
            SingleSelectionFollowsFocus = false
        };
        ScrollViewer.SetVerticalScrollBarVisibility(languageList, ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(languageList, ScrollBarVisibility.Disabled);
        AutomationProperties.SetName(languageList, "Translation languages");

        var emptyState = new StackPanel
        {
            Spacing = 2,
            Padding = new Thickness(16, 20, 16, 20),
            Visibility = Visibility.Collapsed
        };
        emptyState.Children.Add(SettingsDesign.Text("No matching languages"));
        emptyState.Children.Add(SettingsDesign.Text("Try a language name, native name, or code like vi or ja.", 12, secondary: true));

        var listArea = new Grid();
        listArea.Children.Add(languageList);
        listArea.Children.Add(emptyState);

        var flyoutLayout = new Grid { Width = 296 };
        flyoutLayout.RowDefinitions.Add(new() { Height = GridLength.Auto });
        flyoutLayout.RowDefinitions.Add(new() { Height = GridLength.Auto });
        flyoutLayout.RowDefinitions.Add(new() { Height = GridLength.Auto });
        flyoutLayout.Children.Add(searchBox);
        var searchDivider = new Border { Style = (Style)Resources["SettingsDividerStyle"] };
        Grid.SetRow(searchDivider, 1);
        flyoutLayout.Children.Add(searchDivider);
        Grid.SetRow(listArea, 2);
        flyoutLayout.Children.Add(listArea);

        var presenterStyle = new Style(typeof(FlyoutPresenter));
        presenterStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        presenterStyle.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 296.0));
        presenterStyle.Setters.Add(new Setter(FrameworkElement.MaxWidthProperty, 320.0));
        presenterStyle.Setters.Add(new Setter(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled));
        presenterStyle.Setters.Add(new Setter(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled));

        var flyout = new Flyout
        {
            Placement = FlyoutPlacementMode.BottomEdgeAlignedRight,
            ShouldConstrainToRootBounds = true,
            FlyoutPresenterStyle = presenterStyle,
            Content = flyoutLayout
        };
        translationLanguage.Flyout = flyout;

        CultureInfo[] currentMatches = [];
        bool resettingSearch = false;

        var rows = new Dictionary<CultureInfo, ListViewItem>();
        ListViewItem LanguageItem(CultureInfo culture)
        {
            if (rows.TryGetValue(culture, out var row)) return row;
            var views = CreateLanguageRow();
            bool isCurrent = culture.Name.Equals(providerChoice.TranslationLanguage, StringComparison.OrdinalIgnoreCase);
            views.Check.Opacity = isCurrent ? 1 : 0;
            views.English.Text = culture.EnglishName;
            views.English.FontWeight = isCurrent ? FontWeights.SemiBold : FontWeights.Normal;
            bool showNative = !string.IsNullOrWhiteSpace(culture.NativeName) &&
                !culture.NativeName.Equals(culture.EnglishName, StringComparison.OrdinalIgnoreCase);
            views.Native.Text = showNative ? culture.NativeName : "";
            views.Native.Visibility = showNative ? Visibility.Visible : Visibility.Collapsed;
            views.Code.Text = culture.Name;
            var item = new ListViewItem
            {
                Content = views.Root, Tag = culture,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(8, 6, 10, 6)
            };
            AutomationProperties.SetName(item, FormatLanguageTooltip(culture));
            return rows[culture] = item;
        }

        void ApplyFilter(string rawQuery)
        {
            var query = rawQuery.Trim();
            currentMatches = MatchTranslationLanguages(languages, query);
            languageList.ItemsSource = currentMatches.Select(LanguageItem).ToArray();
            bool hasMatches = currentMatches.Length > 0;
            languageList.Visibility = hasMatches ? Visibility.Visible : Visibility.Collapsed;
            emptyState.Visibility = hasMatches ? Visibility.Collapsed : Visibility.Visible;
            if (!hasMatches) return;
            if (query.Length == 0)
            {
                var current = CurrentTranslationLanguage();
                languageList.SelectedIndex = Array.IndexOf(currentMatches, current);
                languageList.ScrollIntoView(languageList.SelectedItem);
            }
            else
            {
                languageList.SelectedIndex = 0;
                languageList.ScrollIntoView(languageList.SelectedItem);
            }
        }

        languageSearch.TextChanged += (_, _) =>
        {
            if (resettingSearch || !flyout.IsOpen) return;
            ApplyFilter(languageSearch.Text);
        };

        languageSearch.KeyDown += (_, args) =>
        {
            if (args.Key == VirtualKey.Enter)
            {
                var chosen = (languageList.SelectedItem as ListViewItem)?.Tag as CultureInfo ?? currentMatches.FirstOrDefault();
                if (chosen is not null)
                {
                    SelectTranslationLanguage(chosen);
                    flyout.Hide();
                }
                args.Handled = true;
            }
            else if (args.Key == VirtualKey.Down && currentMatches.Length > 0)
            {
                if (languageList.SelectedIndex < 0) languageList.SelectedIndex = 0;
                if (languageList.ContainerFromIndex(languageList.SelectedIndex) is Control container)
                    container.Focus(FocusState.Keyboard);
                else
                    languageList.Focus(FocusState.Keyboard);
                args.Handled = true;
            }
        };

        languageList.KeyDown += (_, args) =>
        {
            if (args.Key == VirtualKey.Enter && languageList.SelectedItem is ListViewItem { Tag: CultureInfo chosen })
            {
                SelectTranslationLanguage(chosen);
                flyout.Hide();
                args.Handled = true;
            }
            else if (args.Key == VirtualKey.Up && languageList.SelectedIndex <= 0)
            {
                languageSearch.Focus(FocusState.Keyboard);
                args.Handled = true;
            }
        };

        languageList.ItemClick += (_, args) =>
        {
            if (args.ClickedItem is not ListViewItem { Tag: CultureInfo chosen }) return;
            SelectTranslationLanguage(chosen);
            flyout.Hide();
        };

        flyout.Closed += (_, _) =>
        {
            languageList.ItemsSource = null;
            rows.Clear();
        };

        flyout.Opened += (_, _) =>
        {
            resettingSearch = true;
            languageSearch.Text = "";
            resettingSearch = false;
            ApplyFilter("");
            _ = languageList.DispatcherQueue.TryEnqueue(() =>
            {
                if (flyout.IsOpen && string.IsNullOrEmpty(languageSearch.Text))
                    languageList.ScrollIntoView(languageList.SelectedItem);
            });
            languageSearch.Focus(FocusState.Programmatic);
        };

        UpdateTranslationLanguageDisplay();

        var labels = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        translationLanguageLabel = SettingsDesign.Text("Translation language");
        labels.Children.Add(translationLanguageLabel);
        labels.Children.Add(SettingsDesign.Text("Word and context translations", 12, secondary: true));

        var row = new Grid { ColumnSpacing = 16 };
        row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.Children.Add(labels);
        Grid.SetColumn(translationLanguage, 1);
        row.Children.Add(translationLanguage);
        content.Children.Add(row);
    }

    void InitializeProviderSettings(StackPanel content)
    {
        providerSelector = new ComboBox { Width = ProviderControlWidth, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(providerSelector, "Language provider");
        providerSelector.Items.Add("Gemini"); providerSelector.Items.Add("ChatGPT");
        providerSelector.SelectedIndex = providerChoice.Provider == "ChatGPT" ? 1 : 0;
        providerFeedback = new InfoBar
        {
            IsOpen = false,
            IsClosable = true,
            Severity = InfoBarSeverity.Error,
            Visibility = Visibility.Collapsed
        };
        providerFeedback.Closed += (_, _) => providerFeedback.Visibility = Visibility.Collapsed;
        providerSelector.SelectionChanged += (_, _) =>
        {
            var choice = providerChoice with { Provider = providerSelector.SelectedIndex == 1 ? "ChatGPT" : "Antigravity" };
            if (choice == providerChoice) return;
            try
            {
                providerSettings.Save(choice);
                Controller!.Dismiss(); providerChoice = choice; languageProvider!.Configure(choice);
                SetProviderFeedback(null);
                modelFeedback.IsOpen = false;
                UpdateSelectedAccount();
                RenderModelSettings();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                providerSelector.SelectedIndex = providerChoice.Provider == "ChatGPT" ? 1 : 0;
                SetProviderFeedback("Could not save the provider. Try again.");
            }
        };
        var row = new Grid { ColumnSpacing = 16 };
        row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var label = SettingsDesign.Text("Provider for definitions and translation");
        label.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(label);
        Grid.SetColumn(providerSelector, 1); row.Children.Add(providerSelector);
        var provider = new StackPanel { Spacing = 12 };
        provider.Children.Add(row);
        InitializeTranslationLanguage(provider);
        provider.Children.Add(providerFeedback);
        provider.Children.Add(new Border
        {
            Style = (Style)Resources["SettingsDividerStyle"],
            Margin = new Thickness(0, 4, 0, 0)
        });
        content.Children.Add(provider);
        providerSelector.IsEnabled = !AccountChangesDisabled;
    }
}
