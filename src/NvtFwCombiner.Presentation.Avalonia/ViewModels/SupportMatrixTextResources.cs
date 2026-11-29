namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Plain Support Matrix labels, independent of developer disclosure text.</summary>
internal sealed class SupportMatrixTextResources(ShellLanguage language)
{
    public string Available => language == ShellLanguage.ChineseTraditional ? "可用" : "Available";

    public string Experimental => language == ShellLanguage.ChineseTraditional ? "實驗中" : "Experimental";

    public string DeveloperDetails => language == ShellLanguage.ChineseTraditional ? "開發者資訊" : "Developer details";
}
