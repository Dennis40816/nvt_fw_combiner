using CommunityToolkit.Mvvm.ComponentModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MainWindowViewModel
{
    public SettingsViewModel Settings { get; }

    [ObservableProperty]
    public partial string SelectedTheme { get; set; } = ShellPreferenceSnapshot.Default.Theme;

    [ObservableProperty]
    public partial string SelectedLanguage { get; set; } = "English";

    [ObservableProperty]
    public partial bool IsReducedMotionEnabled { get; set; }

    [ObservableProperty]
    public partial bool ExpandInputDetailsByDefault { get; set; }

    public ShellPreferenceSnapshot ExportShellPreferences()
    {
        return new ShellPreferenceSnapshot(
            SelectedTheme,
            SelectedLanguage,
            IsReducedMotionEnabled,
            ExpandInputDetailsByDefault);
    }

    public void LoadShellPreferences(ShellPreferenceSnapshot preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        SelectedTheme = NormalizePreference(
            preferences.Theme,
            Settings.ThemeChoices.Select(static choice => choice.Value),
            SelectedTheme);
        SelectedLanguage = NormalizePreference(
            preferences.Language,
            Settings.LanguageChoices.Select(static choice => choice.Value),
            SelectedLanguage);
        IsReducedMotionEnabled = preferences.IsReducedMotionEnabled;
        ExpandInputDetailsByDefault = preferences.ExpandInputDetailsByDefault;
    }

    private void RefreshSettingsState()
    {
        Settings.Refresh(Text);
    }

    private static string NormalizePreference(
        string? value,
        IEnumerable<string> choices,
        string fallback)
    {
        return !string.IsNullOrWhiteSpace(value) && choices.Contains(value, StringComparer.Ordinal)
            ? value
            : fallback;
    }

    partial void OnSelectedLanguageChanged(string value)
    {
        IcFileEditor?.ChangeLanguage(string.Equals(value, "Traditional Chinese", StringComparison.Ordinal));
        if (!_isInitializing)
        {
            ApplyTextResources(ShellTextResources.LanguageFromPreference(value));
        }
    }

    partial void OnIsReducedMotionEnabledChanged(bool value)
    {
        RunSession.CompositionProgress.SetReducedMotion(value);
        Merge.InspectionLifecycles.ForEach(lifecycle => lifecycle.Loading.SetReducedMotion(value));
        Replace.InspectionLifecycles.ForEach(lifecycle => lifecycle.Loading.SetReducedMotion(value));
        RunSession.NotifyReducedMotionChanged();
    }
}
