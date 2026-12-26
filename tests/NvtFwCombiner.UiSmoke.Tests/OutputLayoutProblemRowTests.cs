// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using static NvtFwCombiner.UiSmoke.Tests.OutputLayoutTreeTestHost;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Protects the pure projection shared by output-layout problem buttons.</summary>
public sealed class OutputLayoutProblemRowTests
{
    /// <summary>Mirrored overlaps share a row; distinct ranges and other problems retain their order and paths.</summary>
    [Fact]
    public void OverlapSidesListOnceWhileDifferentProblemsKeepTheirDetails()
    {
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        string overlap = text.Get("OutputLayoutOverlap");
        string with = text.Get("OutputLayoutWith");
        IReadOnlyList<OutputLayoutNodeViewModel> nodes = Models(
        [
            Node("root", MemoryLayoutNodeKind.Input, 0, 60, children:
            [
                Node("z", MemoryLayoutNodeKind.Region, 0, 10, name: "Zeta"),
                Node("a", MemoryLayoutNodeKind.Region, 10, 20, name: "Alpha"),
                Node("z2", MemoryLayoutNodeKind.Region, 20, 30, name: "Zeta"),
                Node("a2", MemoryLayoutNodeKind.Region, 30, 40, name: "Alpha"),
                Node("plain", MemoryLayoutNodeKind.Region, 40, 50, name: "Plain"),
                Node("clean", MemoryLayoutNodeKind.Region, 50, 60, name: "Clean"),
            ]),
            Node("standalone", MemoryLayoutNodeKind.Input, 100, 110),
        ], text, new Dictionary<string, IReadOnlyList<MemoryRegionFact>>
        {
            ["z"] = [new(overlap, "range one"), new(with, "Alpha")],
            ["a"] = [new(overlap, "range one"), new(with, "Zeta")],
            ["z2"] = [new(overlap, "range two"), new(with, "Alpha")],
            ["a2"] = [new(overlap, "range two"), new(with, "Zeta")],
            ["plain"] = [new("Problem", "first")],
            ["standalone"] = [new("Problem", "second")],
        });

        IReadOnlyList<OutputLayoutProblemRow> rows = OutputLayoutProblemRow.Create(nodes, text);

        Assert.Equal(["z", "z2", "plain", "standalone"], rows.Select(row => row.Node.Id));
        Assert.Equal(
        [
            "range one · Alpha and Zeta",
            "range two · Alpha and Zeta",
            "Plain · first",
            "standalone · second",
        ], rows.Select(row => row.Detail));
        Assert.Equal(["root", "z"], rows[0].OpenPath);
        Assert.Equal(["root", "z2"], rows[1].OpenPath);
        Assert.Equal(["root", "plain"], rows[2].OpenPath);
        Assert.Equal(OutputLayoutPanelText.NodeRange(40, 50) + Environment.NewLine + text.Get("InputIssueCheckBin"), rows[2].Tooltip);
        Assert.Equal(["standalone"], rows[3].OpenPath);
    }

    /// <summary>A node with no fact of its own shows its label, not a message that still needs a file name.</summary>
    [Fact]
    public void ProblemBelowANodeUsesTheNodeLabel()
    {
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        IReadOnlyList<OutputLayoutNodeViewModel> nodes = Models(
        [
            Node("root", MemoryLayoutNodeKind.Input, 0, 10, children:
            [
                Node("group", MemoryLayoutNodeKind.Region, 0, 10, name: "Group", children:
                [Node("leaf", MemoryLayoutNodeKind.Region, 0, 10, name: "Leaf")]),
            ]),
        ], text, new Dictionary<string, IReadOnlyList<MemoryRegionFact>> { ["leaf"] = [new("Problem", "inner")] });

        OutputLayoutProblemRow row = Assert.Single(OutputLayoutProblemRow.Create(nodes, text));

        Assert.Equal("Group · " + text.Get("OutputLayoutConflict"), row.Detail);
    }
}
