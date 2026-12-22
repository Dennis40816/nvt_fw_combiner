namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Presentation wording specific to source cards; contains no authoring policy.</summary>
internal sealed class SourceCardTextResources(ShellLanguage language)
{
    private readonly ShellTextResources _text = ShellTextResources.For(language);

    public string EmptyFile => _text.Get("SourceCardEmptyFile");
    public string RemoveSource => _text.Get("SourceCardRemoveSource");
    public string Loaded => _text.Get("SourceCardLoaded");
    public string OutputStart => _text.Get("SourceCardOutputStart");
    public string AddSource => _text.Get("SourceCardAddSource");
    public string NoIssues => _text.Get("SourceCardNoIssues");
    public string NoSourceIssues => _text.Get("SourceCardNoSourceIssues");

    public string Source(int number)
    {
        return _text.Format("SourceCardNumber", number);
    }
}
