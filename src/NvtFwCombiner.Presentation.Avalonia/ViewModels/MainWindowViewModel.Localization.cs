namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MainWindowViewModel
{
    private void ApplyTextResources(ShellLanguage language, bool notify = true)
    {
        Text = ShellTextResources.For(language);
        if (WorkflowSession.IsCanonicalCatalogReady)
        {
            ApplyCatalogBackedTextResources();
        }

        LoadedHexEditorWorkspace?.ApplyTextResources(Text);
        RunSession.ApplyLanguageChanged(language);
        MessageCenter.ApplyLanguageChanged();

        if (!notify)
        {
            return;
        }

        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(SettingsPreview));
        Navigation.UpdateState(textChanged: true);
        Reports.ApplyLanguageChanged();
        if (_deferredState.IsSettingsLoaded)
        {
            RefreshSettingsState();
        }
    }

    private void ApplyCatalogBackedTextResources()
    {
        Merge.ApplyLanguageChanged();
        Replace.ApplyLanguageChanged();
        // After the pages: the inspection sentences name the slot titles.
        WorkflowSession.ApplyLanguageChanged();
        OutputDelivery.ApplyLanguageChanged();
        Replace.NotifyCommandStateChanged();
    }
}
