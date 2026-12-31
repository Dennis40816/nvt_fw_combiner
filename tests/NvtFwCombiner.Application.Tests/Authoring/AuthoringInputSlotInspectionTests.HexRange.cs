using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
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
        ByteRange requiredRange = new(0, 4);
        if (length < 4)
        {
            Assert.True(slot.BlocksBuild);
            Assert.Null(slot.Inspection!.IssueOperationId);
            Assert.Null(slot.AcceptedBytes);
            Assert.Equal(requiredRange, slot.Inspection!.DiagnosticEvidence!.SourceRange);
            Assert.Equal(workflow == ExperienceIds.StandardMerge ? CompositionIssueCodes.InputSourceViewIncomplete :
                CompositionIssueCodes.InputAddressSpaceLengthMismatch, slot.Inspection.IssueCode);

            CompiledInputArtifactInspectionFinding finding = Assert.Single(slot.InspectionFindings);
            Assert.Equal(SourceSlot, finding.Identity.SlotId);
            Assert.Equal(requiredRange, finding.Identity.SourceRange);
            Assert.Equal<CompositionIssueLocation>(
                [new(SourceSpace, SourceSlot, sourceRange: requiredRange)],
                Assert.Single(snapshot.Occurrences).Locations);
        }
        else
        {
            Assert.DoesNotContain(slot.InspectionFindings, finding => finding.Identity.SourceRange == requiredRange);
            Assert.DoesNotContain(snapshot.Occurrences.SelectMany(occurrence => occurrence.Locations),
                location => location.SourceRange == requiredRange);
        }
    }
}
