namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Text for the current IC file publication, independent of run reports.</summary>
internal sealed class IcFileTextResources(ShellLanguage language)
{
    public string Modified => language == ShellLanguage.ChineseTraditional ? "已修改" : "Modified";

    public string Warning => language == ShellLanguage.ChineseTraditional
        ? "此 IC 檔案已標記為使用者修改。"
        : "This IC file is marked as user-modified.";

    public string SeeChanges => language == ShellLanguage.ChineseTraditional ? "查看變更" : "See changes";
}
