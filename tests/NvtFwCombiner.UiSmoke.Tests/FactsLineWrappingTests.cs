using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Facts keep related tokens together at the input card's narrow text width.</summary>
public sealed class FactsLineWrappingTests
{
    /// <summary>The shortfall label, number and unit stay on one rendered line.</summary>
    [AvaloniaTheory]
    [InlineData(false, 230)]
    [InlineData(false, 268)]
    [InlineData(true, 230)]
    [InlineData(true, 268)]
    public void ShortfallNumberAndUnitStayJoined(bool chinese, double width)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        string facts = text.GetInputIssueHelp("input.source-view.incomplete", "error",
            new("source", 100, 4096, null, null))!.Value.Detail.Split(Environment.NewLine)[0];
        string token = chinese ? "缺少：\u20603,996\u00a0位" : "Missing:\u00a03,996\u00a0bytes";

        AssertTokenOnOneLine(facts, token, width);
    }

    /// <summary>The offset token stays inside its parentheses on one rendered line.</summary>
    [AvaloniaTheory]
    [InlineData(false, 230)]
    [InlineData(false, 268)]
    [InlineData(true, 230)]
    [InlineData(true, 268)]
    public void ParenthesisedOffsetStaysJoined(bool chinese, double width)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        string facts = text.GetInputIssueHelp(InputArtifactInspectionIssueCodes.TpChipCountRequired,
            "error")!.Value.Detail.Split(Environment.NewLine)[0];
        string token = chinese ? "（位\u2060移\u00a00x17）" : "(offset\u00a00x17)";

        AssertTokenOnOneLine(facts, token, width);
    }

    private static void AssertTokenOnOneLine(string facts, string token, double width)
    {
        Assert.Contains(token, facts, StringComparison.Ordinal);
        var block = new TextBlock { Text = facts, FontSize = 14, TextWrapping = TextWrapping.Wrap };
        block.Measure(new Size(width, double.PositiveInfinity));
        block.Arrange(new Rect(0, 0, width, block.DesiredSize.Height));
        int start = facts.IndexOf(token, StringComparison.Ordinal);
        Assert.Contains(block.TextLayout.TextLines, line =>
            line.FirstTextSourceIndex <= start && line.FirstTextSourceIndex + line.Length >= start + token.Length);
    }
}
