namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Presentation wording specific to source cards; contains no authoring policy.</summary>
internal sealed class SourceCardTextResources(ShellLanguage language)
{
    private bool Chinese => language == ShellLanguage.ChineseTraditional;
    public string EmptyFile => Chinese ? "未選取檔案" : "No file selected";
    public string RemoveSource => Chinese ? "移除來源" : "Remove source";
    public string Loaded => Chinese ? "✓ 已載入" : "✓ Loaded";
    public string OutputStart => Chinese ? "輸出起始" : "Output start";
    public string AddSource => Chinese ? "+ 新增來源" : "+ Add source";
    public string NoIssues => Chinese ? "沒有問題。" : "No issues.";
    public string NoSourceIssues => Chinese ? "沒有問題。來源範圍沒有重疊。" : "No issues. The sources do not overlap.";
    public string Source(int number)
    {
        return Chinese ? $"來源 {number}" : $"Source {number}";
    }
}
