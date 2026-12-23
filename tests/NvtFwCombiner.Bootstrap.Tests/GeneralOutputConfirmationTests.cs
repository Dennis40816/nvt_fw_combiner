using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>General Merge confirmation retains accepted source identities.</summary>
public sealed class GeneralOutputConfirmationTests
{
    /// <summary>Surviving General Merge files retain accepted identities without compiled slot-inspection statuses.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AcceptedGeneralFilesAppearInConfirmation(bool extraMappings)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-confirmation");
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        byte[] sourceBytes = [0xA5, 0x5A];
        string source = workspace.Write("source.bin", sourceBytes);
        List<GeneralMappingDraftRow> rows = [
            new GeneralMappingDraftRow("copy-source",
                ExplicitMappingOperationKind.CopyRange,
                GeneralMappingSource.File(source), new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage,
                new ByteRange(0, 2), OverlapPolicy.Reject, 1, "confirmation regression")];
        if (extraMappings)
        {
            rows.Add(new GeneralMappingDraftRow("same-source-again",
                ExplicitMappingOperationKind.CopyRange,
                GeneralMappingSource.File(source), new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage,
                new ByteRange(4, 2), OverlapPolicy.Reject, 1, "shared-file regression"));
        }
        var mappings = new GeneralMappingDraftState(rows);
        GeneralAuthoringSessionPreparation prepared =
            await host.GeneralAuthoring.PrepareMergeSessionAsync(new AuthoringSessionState(ExperienceIds.GeneralMerge),
                "NT51926", new GeneralMergeDraftState(new GeneralMergeOutputInitializer(16), mappings), TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, string.Join("; ", prepared.Issues.Select(issue => $"{issue.Code}: {issue.Message}")));
        Assert.Empty(prepared.AcceptedSession!.InputSlotStatuses);
        // Preparation must project accepted identities, never reread changed disk content.
        await File.WriteAllBytesAsync(source, [0xFF], TestContext.Current.CancellationToken);
        CompositionOutputBundleProposal proposal = (await host.CompositionOutputNaming.PrepareBundleProposalAsync(
            prepared.AcceptedSession, TestContext.Current.CancellationToken)).Proposal!;
        CompositionOutputConfirmationSummary summary = Assert.IsType<CompositionOutputConfirmationSummary>(proposal.Confirmation);
        _ = Assert.IsType<LogicalOutputV2CompilationContext>(prepared.AcceptedSession.ExactCapability!.CompiledComposition.V2Details.Provenance.Context);
        Assert.Null(summary.FlashMap);
        Assert.All(summary.Inputs, input => Assert.Equal(
            prepared.AcceptedSession.ExactCapability!.CompiledComposition.V2Details.InputContract.SpaceBindings
                .Single(binding => binding.AddressSpaceId == input.BindingId).SlotId, input.SlotId));
        Assert.Equal(extraMappings ? 2 : 1, summary.Inputs.Count);
        CompositionOutputInputSummary[] fileInputs = [.. summary.Inputs.Where(item => item.SourceFileName == "source.bin")];
        Assert.Equal(extraMappings ? 2 : 1, fileInputs.Length);
        Assert.All(fileInputs, input =>
        {
            Assert.Equal(2, input.SizeBytes);
            Assert.Equal(FileStamp.FromBytes(sourceBytes).Sha256, input.Sha256);
            Assert.Null(input.Inspection);
            Assert.Null(input.InspectionLifecycle);
            Assert.Empty(input.ExpectedLengths);
        });
        Assert.False(summary.HasGeneratedInputs);
        _ = Assert.Single(proposal.Sources);
        Assert.Equal(FileStamp.FromBytes(sourceBytes).Sha256,
            Assert.Single(proposal.Sources, item => item.OriginalFileName == "source.bin").Sha256);
    }
}
