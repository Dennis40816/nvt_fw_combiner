namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ShellTextResourceTests
{
    /// <summary>A line with one label and one value is a fact without a full stop.</summary>
    [Theory]
    [InlineData("ShellText.resx", ": ", ".")]
    [InlineData("ShellText.zh-Hant.resx", "：", "。")]
    public void HexEditorOneValueFactsHaveNoFullStop(string fileName, string labelSeparator, string fullStop)
    {
        string[][] messages = [.. ReadResources(fileName)
            .Where(static pair => pair.Key.StartsWith("HexEditor", StringComparison.Ordinal))
            .Select(static pair => pair.Value.ReplaceLineEndings("\n").Split('\n'))
            .Where(static lines => lines.Length > 1)];

        Assert.All(
            messages.SelectMany(static lines => lines.Skip(1)).Where(line =>
                line.Contains(labelSeparator, StringComparison.Ordinal) && !line.Contains(" · ", StringComparison.Ordinal) &&
                !line.Contains(';') && !line.Contains('；')),
            fact => Assert.False(fact.EndsWith(fullStop, StringComparison.Ordinal), fact));
    }
}
