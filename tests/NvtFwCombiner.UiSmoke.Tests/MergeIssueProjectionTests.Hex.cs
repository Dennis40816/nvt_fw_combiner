using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class MergeIssueProjectionTests
{
    /// <summary>Equal warning ranges from two inputs retain distinct visible and accessible entry identities.</summary>
    [AvaloniaFact]
    public void GroupedHexEntriesRetainEachSourceFileName()
    {
        var projection = new MergeIssueProjection();
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        projection.Present(Project([Slot("a"), Slot("b")]), text, hexRange: location =>
            new IssueHexRangeViewModel(location.SlotId + ".bin", location.AddressSpaceId!, location.SourceRange!.Value,
                new(FileStamp.FromBytes(new byte[6]), new byte[6]), text, projection.CloseHex));
        IssueListItem item = Assert.Single(projection.Model!.Issues);
        Assert.Equal(["a.bin · [0x4, 0x6)", "b.bin · [0x4, 0x6)"], item.HexLocations.Select(location => location.Label));
        using var host = new IssueListTestHost(projection.Model, selectedKey: item.Key);
        Button[] eyes = [.. host.List.GetVisualDescendants().OfType<Button>().Where(button =>
            button.IsEffectivelyVisible && AutomationProperties.GetAutomationId(button) == "IssueList.ViewInHex")];
        Assert.Equal(["View in Hex · a.bin · [0x4, 0x6)", "View in Hex · b.bin · [0x4, 0x6)"],
            eyes.Select(AutomationProperties.GetName));
    }

    /// <summary>Any owner scope replacement retires an open capture even when issue wording survives.</summary>
    [Theory]
    [InlineData("workflow")]
    [InlineData("route")]
    [InlineData("revision")]
    [InlineData("publication")]
    [InlineData("refresh")]
    public void ScopePublicationClosesTheOpenHexDialog(string change)
    {
        var projection = new MergeIssueProjection();
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        projection.Present(Project([Slot("a")]), text, hexRange: location =>
            new IssueHexRangeViewModel("a.bin", location.AddressSpaceId!, location.SourceRange!.Value,
                new(FileStamp.FromBytes(new byte[6]), new byte[6]), text, projection.CloseHex));
        IssueListItem item = Assert.Single(projection.Model!.Issues);
        projection.SelectedKey = item.Key;
        Assert.Single(item.HexLocations).Open();
        Assert.True(projection.IsHexDialogOpen);
        CompositionIssueSnapshotIdentity identity = change switch
        {
            "workflow" => Identity with { WorkflowId = ExperienceIds.AbMerge },
            "route" => Identity with { RouteId = "other-route" },
            "revision" => Identity with { Revision = new AuthoringRevision(8) },
            "publication" => Identity with { Publication = new ResolutionToken("new-publication") },
            _ => Identity,
        };
        projection.Present(NamingSnapshot(identity), text);
        Assert.False(projection.IsHexDialogOpen);
    }
}
