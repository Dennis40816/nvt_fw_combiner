// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Tests.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.MemoryLayout;

public sealed partial class MemoryLayoutCompositeAccessTests
{
    /// <summary>A short DiffDLM prefix in a smaller local map preserves complete A/B coverage and both bank tails.</summary>
    [Theory]
    [InlineData("A", 1)]
    [InlineData("B", 1)]
    [InlineData("Both", 2)]
    public void ShortDiffDlmAndSmallerLocalMapRetainFullBankCoverage(string selection, int selectedCount)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ProjectionFixture fixture = BankPrefixFixture(selection);
        ActiveSessionSnapshot session = CreateSession(fixture,
            Slot("reference-base", AuthoringSlotLifecycle.Verified, 32),
            Slot("source-a", AuthoringSlotLifecycle.Verified, 2));
        CtrlRamRegion prefix = DiffPrefix();

        MemoryLayoutSnapshot snapshot = MemoryLayoutProjector.Project(
            fixture.Capability, session, fixture.Composition, [prefix]);

        Assert.Equal(32, snapshot.Capacity);
        Assert.Equal("flash", snapshot.AddressSpaceId);
        Assert.Equal([new ByteRange(0, 16), new ByteRange(16, 16)], snapshot.Banks.Select(static bank => bank.Range));
        Assert.Equal(selectedCount, Assert.IsType<RuntimeReferenceBankReplaceV2CompilationContext>(
            fixture.Composition.V2Details.Provenance.Context).Banks.Count);
        Assert.Equal([new ByteRange(0, 4), new ByteRange(4, 4), new ByteRange(8, 8),
            new ByteRange(16, 4), new ByteRange(20, 4), new ByteRange(24, 8)],
            snapshot.BeforeSegments.Select(static segment => segment.Range));
        Assert.Equal(32, snapshot.AfterSegments.Sum(static segment => segment.Range.Length));
        Assert.Equal(0, snapshot.AfterSegments[0].Range.Start);
        Assert.Equal(32, snapshot.AfterSegments[^1].Range.EndExclusive);
        Assert.Equal(snapshot.AfterSegments.Skip(1).Select(static segment => segment.Range.Start),
            snapshot.AfterSegments.SkipLast(1).Select(static segment => segment.Range.EndExclusive));
        Assert.All(snapshot.BeforeSegments.Concat(snapshot.AfterSegments), static segment => Assert.Equal("flash", segment.AddressSpaceId));
        Assert.All(snapshot.AfterSegments.Where(static segment => segment.BankRegion is not null), segment =>
        {
            MemoryLayoutBankRegion attribution = Assert.IsType<MemoryLayoutBankRegion>(segment.BankRegion);
            Assert.Same(fixture.TpRegion, attribution.LocalRegion);
            Assert.Equal(8, attribution.LocalGeometry.CapacityBytes);
            Assert.Equal(16, attribution.Bank.Range.Length);
            Assert.Equal(new ByteRange(attribution.Bank.Range.Start + 4, 4), attribution.Range);
            Assert.Equal(CtrlRamRegionRole.DiffDlm, segment.CtrlRamRegionRole);
        });
        Assert.Equal([new ByteRange(8, 8), new ByteRange(24, 8)], snapshot.AfterSegments
            .Where(static segment => segment.Range.Start is 8 or 24).Select(static segment => segment.Range));
        Assert.All(snapshot.AfterSegments.Where(static segment => segment.Range.Start is 8 or 24), static segment =>
        {
            Assert.Equal(MemoryWorkflowDisposition.Kept, segment.Disposition);
            Assert.Null(segment.BankRegion);
            Assert.Empty(segment.ContributingOperations);
        });
        Assert.Equal(selection == "B" ? [new ByteRange(20, 2)] : selection == "A"
                ? [new ByteRange(4, 2)] : new[] { new ByteRange(4, 2), new ByteRange(20, 2) },
            snapshot.AfterSegments.Where(static segment => segment.Disposition == MemoryWorkflowDisposition.WillReplace)
                .Select(static segment => segment.Range));
        ByteRange[] attributedRanges = selection == "A"
            ? [new ByteRange(4, 2), new ByteRange(6, 2), new ByteRange(20, 4)]
            : selection == "B"
                ? [new ByteRange(4, 4), new ByteRange(20, 2), new ByteRange(22, 2)]
                : [new ByteRange(4, 2), new ByteRange(6, 2), new ByteRange(20, 2), new ByteRange(22, 2)];
        Assert.Equal(attributedRanges, snapshot.AfterSegments
            .Where(static segment => segment.BankRegion is not null).Select(static segment => segment.Range));
    }

    /// <summary>Two short annotations for one local allocation cannot be published as ambiguous bank details.</summary>
    [Fact]
    public void BankProjectionRejectsDuplicateShortDiffDlmPrefix()
    {
        ProjectionFixture fixture = BankPrefixFixture("Both");
        ActiveSessionSnapshot session = CreateSession(fixture,
            Slot("reference-base", AuthoringSlotLifecycle.Verified, 32),
            Slot("source-a", AuthoringSlotLifecycle.Verified, 2));

        _ = Assert.Throws<MemoryLayoutDisplayProjectionException>(() => MemoryLayoutProjector.Project(
            fixture.Capability, session, fixture.Composition, [DiffPrefix(), DiffPrefix()]));
    }

    /// <summary>A complete smaller-map projection cannot reattribute its CtrlRAM to another output address space.</summary>
    [Fact]
    public void ProjectedSmallerLocalMapRejectsWrongOutputAddressSpace()
    {
        ProjectionFixture fixture = BankPrefixFixture("B");
        ActiveSessionSnapshot session = CreateSession(fixture,
            Slot("reference-base", AuthoringSlotLifecycle.Verified, 32),
            Slot("source-a", AuthoringSlotLifecycle.Verified, 2));
        MemoryLayoutSnapshot snapshot = MemoryLayoutProjector.Project(
            fixture.Capability, session, fixture.Composition, [DiffPrefix()]);
        MemoryLayoutSegment segment = Assert.Single(snapshot.AfterSegments,
            static candidate => candidate.Range == new ByteRange(20, 2));
        MemoryLayoutBankRegion original = Assert.IsType<MemoryLayoutBankRegion>(segment.BankRegion);
        MemoryLayoutBankRegion wrong = new(new MemoryLayoutBankLocator(original.Bank.BankId,
            "wrong-output", original.Bank.Range), original.LocalMap, original.LocalRegion);

        Assert.Equal(segment.Range, Reattribute(original).Range);
        _ = Assert.Throws<MemoryLayoutDisplayProjectionException>(() => Reattribute(wrong));

        MemoryLayoutSegment Reattribute(MemoryLayoutBankRegion attribution)
        {
            return new MemoryLayoutSegment(segment.SegmentId, segment.AddressSpaceId, segment.Range,
                segment.RegionId, segment.CanonicalRegion, segment.ContentRole, segment.Disposition, segment.Endpoint, segment.Bank,
                segment.ProcessorEffect, segment.DiagnosticSeverity, segment.ObservedChange, segment.Selection,
                segment.Focus, segment.SourceSpaceId, segment.SourceSlotId, segment.ContributingOperations,
                segment.PreservationDetails, segment.LogicalCoverageGroupId, segment.RegionGroup,
                segment.CtrlRamRegionRole, segment.ContentSource, attribution);
        }
    }

    private static CtrlRamRegion DiffPrefix()
    {
        return new("diff-display", "DiffDLM", 4, 2, true, ReplaceRegionGroup.Cascade, CtrlRamRegionRole.DiffDlm);
    }

    private static ProjectionFixture BankPrefixFixture(string selection)
    {
        CompiledComposition layout = Parent(32, runtime: false);
        CompiledComposition localMap = Parent(8, runtime: true, ctrlRam: true);
        CompiledComposition localSource = CreateRuntimeReferenceCandidate(
            processorId: "nfc.synthetic.postbuild", processorWriteRange: new ByteRange(4, 2),
            useNestedCtrlRamMap: true,
            resolvedMapOverride: localMap.V2Details.Provenance.ResolvedMap);
        V2CompiledCompositionDetails localDetails = localSource.V2Details;
        CompiledComposition local = CompiledComposition.CreateV2(localSource.Plan,
            new V2CompiledCompositionDetails(localMap.V2Details.ProfileId, localDetails.ProfileVersion,
                localDetails.ExperienceId, localDetails.CompositionKind, localDetails.Provenance,
                localDetails.InputContract, localDetails.RegionAccessContract, localDetails.OutputNamingRequirement));
        BankReferenceReplaceDefinition definition = new(layout, local);
        FirmwareArtifactPayload reference = new("reference-base", new byte[32]);
        int[] indices = selection == "Both" ? [0, 1] : selection == "A" ? [0] : [1];
        CompiledReferenceBank[] banks = [.. indices.Select(index => new CompiledReferenceBank(
            index == 0 ? "a-bank" : "b-bank", $"bank-{index}-work", new ByteRange(index * 16, 8),
            new FirmwareArtifactPayload($"ab-replace/bank-{index}/reference", new byte[8]).Identity, local))];
        CompositionPlan plan = IcCompilationContractTestFixture.BankPlan(reference.Identity, banks);
        RuntimeReferenceBankReplaceV2CompilationContext context = new(layout, reference.Identity, definition, plan, banks);
        V2CompiledCompositionDetails source = layout.V2Details;
        V2CompilationProvenance provenance = new(source.Provenance.Bundle, source.Provenance.ProfileEntry,
            context, IcCompilationContractTestFixture.Bank().V2Details.Provenance.Promotion,
            ["synthetic-evidence"], [], []);
        CompiledInputContract referenceInputs = Inputs(32);
        CompiledInputContract inputs = new(
            [.. referenceInputs.Slots, localDetails.InputContract.Slots.Single(static slot => slot.SlotId == "source-slot")],
            [.. referenceInputs.SpaceBindings, .. localDetails.InputContract.SpaceBindings.Where(static binding => binding.AddressSpaceId == "source-a")]);
        CompiledComposition composition = CompiledComposition.CreateV2(plan, new V2CompiledCompositionDetails(
            definition.DefinitionId, definition.Version, ExperienceIds.CtrlRamReplace, CompositionKind.Replace,
            provenance, inputs, source.RegionAccessContract, source.OutputNamingRequirement));
        LegacyCombinerPostbuildCommandPlan postbuild = CreateSyntheticPostbuildPlan(new ByteRange(4, 2));
        RuntimeReferenceCompilationProof proof = RuntimeReferenceCompilationProof.CreateBankReplace(composition,
            banks.ToDictionary(static bank => bank.BankId, _ => postbuild, StringComparer.Ordinal));
        ResolvedCapabilityRoute resolvedRoute = IcCompilationContractTestFixture.Route(composition,
            proof.ValidateAndGetSemanticBindings(composition));
        ResolvedCapability capability = resolvedRoute.BindCompilation(composition, runtimeReferenceProof: proof);
        CapabilityRouteIdentity route = capability.Identity;
        FirmwareRegion ctrlRam = Assert.Single(local.V2Details.Provenance.ResolvedMap.ImageMap.Regions,
            static region => region.Kind == FirmwareRegionKind.CtrlRam);
        return new(route, capability, capability.CompiledComposition, context.ResolvedMap,
            layout.V2Details.Provenance.ResolvedMap.ImageMap.Regions[0], ctrlRam);
    }
}
