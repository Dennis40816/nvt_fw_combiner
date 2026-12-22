using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

public sealed partial class AuthoringInputSlotInspectionTests
{
    /// <summary>Only genuinely short compiled inputs publish required source geometry through the issue owner.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge, 0)]
    [InlineData(ExperienceIds.StandardMerge, 3)]
    [InlineData(ExperienceIds.StandardMerge, 4)]
    [InlineData(ExperienceIds.StandardMerge, 6)]
    [InlineData(ExperienceIds.DpReplace, 3)]
    [InlineData(ExperienceIds.DpReplace, 4)]
    [InlineData(ExperienceIds.DpReplace, 6)]
    public void RequiredHexRangeIsPublishedOnlyForShortInputs(string workflow, int length)
    {
        ResolvedCapability capability = CreateCapability(workflow);
        AuthoringInputSlotStatus slot = AuthoringInputSlotInspectionService.Inspect(capability, new AuthoringRevision(6),
            ReadySelection(), SourceSpace, new byte[length]);
        CompositionIssueSnapshotIdentity identity = new(slot.WorkflowId, slot.RouteId,
            slot.AuthoringRevision, slot.ResolutionToken, CompositionIssueStage.Authoring);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, new CapabilityActionAvailability([])), [slot]);
        if (length < 4)
        {
            Assert.True(slot.BlocksBuild);
            Assert.Null(slot.Inspection!.IssueOperationId);
            Assert.Null(slot.AcceptedBytes);
            Assert.Equal(new ByteRange(0, 4), slot.Inspection!.DiagnosticEvidence!.SourceRange);
            Assert.Equal(workflow == ExperienceIds.StandardMerge ? CompositionIssueCodes.InputSourceViewIncomplete :
                CompositionIssueCodes.InputAddressSpaceLengthMismatch, slot.Inspection.IssueCode);
            Assert.All(slot.InspectionFindings, finding => Assert.Equal(new ByteRange(0, 4), finding.Identity.SourceRange));
            Assert.All(snapshot.Occurrences.SelectMany(occurrence => occurrence.Locations), location =>
                Assert.Equal(new ByteRange(0, 4), location.SourceRange));
        }
        else
        {
            Assert.DoesNotContain(slot.InspectionFindings, finding => finding.Identity.SourceRange == new ByteRange(0, 4));
            Assert.DoesNotContain(snapshot.Occurrences.SelectMany(occurrence => occurrence.Locations),
                location => location.SourceRange == new ByteRange(0, 4));
        }
    }
}
