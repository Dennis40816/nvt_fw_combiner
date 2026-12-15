using System.Globalization;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    private ShellTextResources(ShellLanguage language, CultureInfo culture)
    {
        Language = language;
        _culture = culture;
        FirmwareFactNotProvidedLabel = Get(nameof(FirmwareFactNotProvidedLabel));
        FirmwareFactNotProvidedDetail = Get(nameof(FirmwareFactNotProvidedDetail));
        CtrlRamTargetBanksLabel = Get(nameof(CtrlRamTargetBanksLabel));
        CtrlRamBothBanksLabel = Get(nameof(CtrlRamBothBanksLabel));
        CtrlRamSharedSourcesDetail = Get(nameof(CtrlRamSharedSourcesDetail));

        SettingsPreview = new(Get("SettingsPreviewTitle"), Get("SettingsPreviewDetail"));
        MergePreview = new(Get("MergePreviewTitle"), Get("MergePreviewDetail"));
        ReplacePreview = new(Get("ReplacePreviewTitle"), Get("ReplacePreviewDetail"));
    }
}
