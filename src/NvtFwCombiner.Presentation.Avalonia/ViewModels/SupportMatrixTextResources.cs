namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Plain Support Matrix labels, independent of developer disclosure text.</summary>
internal sealed class SupportMatrixTextResources(ShellLanguage language)
{
    private readonly ShellTextResources _text = ShellTextResources.For(language);

    public string Available => _text.Get("AvailableLabel");
    public string Experimental => _text.Get("SupportMatrixExperimental");
    public string DeveloperDetails => _text.Get("SupportMatrixDeveloperDetails");
}
