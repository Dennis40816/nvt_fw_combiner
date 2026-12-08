using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class CtrlRamIssueTests
{
    /// <summary>A short CtrlRAM inspection without a matching declared write cannot invent an output step.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShortCtrlRamInputWithoutWriteProofOmitsPlannedPlacements(bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadCtrlRamAsync();
        if (chinese) { host.Shell.SelectedLanguage = "Traditional Chinese"; }
        host.Render();
        MergeIssueProjection projection = host.Shell.Replace.Issues.Projection;
        ActiveSessionSnapshot session = host.Shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession!;
        CompositionIssueSnapshotIdentity identity = projection.Snapshot!.Identity;
        AuthoringInputSlotStatus original = session.InputSlotStatuses.Single(slot => slot.SlotId == "replace-ctrlram-nf");
        // Inspect against this fixed plan: reauthoring a zero-offset short replacement can legitimately compile a shorter slice.
        int shortLength = checked((int)original.Inspection!.RequiredEndExclusive - 1);
        AuthoringInputSlotStatus shortInput = AuthoringInputSlotInspectionService.Inspect(session.ExactCapability!,
            session.AuthoringRevision, original.SelectionReadiness, original.AddressSpaceId!, CreateHexPattern(shortLength));
        bool buildAvailable = host.Shell.Replace.CanBuildReplace;
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, host.Shell.Replace.BuildAvailability), [shortInput], memoryLayout: host.Shell.Replace.OutputLayout.Current.Layout);
        projection.Publish(snapshot, host.Shell.Text);
        CompositionIssueOccurrence issue = Assert.Single(snapshot.Occurrences);
        Assert.All(issue.Locations.Where(location => location.OutputWriteKey is null), location => Assert.Null(location.OperationId));
        Assert.All(issue.Locations, location => Assert.Null(location.OutputWriteKey));
        Assert.True(projection.SelectSlot(original.SlotId));
        host.Render();
        Assert.Same(projection.Model, List(host).Model);
        IssueListItem row = Assert.Single(projection.Model!.Issues, item => item.Key == projection.SelectedKey);
        string details = string.Join("\n", row.DetailLines);
        Assert.DoesNotContain(chinese ? "預定輸出範圍" : "Planned output range", details, StringComparison.Ordinal);
        Assert.DoesNotContain(chinese ? "作業：" : "Operation: ", details, StringComparison.Ordinal);
        Assert.Empty(row.HexLocations);
        Assert.Equal(buildAvailable, host.Shell.Replace.CanBuildReplace);
        Assert.Same(session, host.Shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
    }
}
