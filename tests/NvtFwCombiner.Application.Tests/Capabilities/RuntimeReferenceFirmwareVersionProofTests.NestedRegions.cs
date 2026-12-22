// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.Capabilities;

/// <summary>Checks that nested configuration regions retain exact proof authority.</summary>
public sealed partial class RuntimeReferenceFirmwareVersionProofTests
{
    /// <summary>A legal TP configuration parent and child use the same terminal region for both fields.</summary>
    [Fact]
    public void ParentAndChildFirmwareConfigRegionsAreAccepted()
    {
        CompiledComposition composition = WithNestedFirmwareConfig();

        RuntimeReferenceCompilationProof proof = RuntimeReferenceCompilationProof.CreateLegacyPostbuild(
            composition, CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan());

        Assert.NotEmpty(proof.ValidateAndGetSemanticBindings(composition));
    }

    /// <summary>A shared parent cannot authorize fields in different terminal configuration regions.</summary>
    [Fact]
    public void ParentAndChildFieldsInDifferentTerminalRegionsAreRejected()
    {
        CompiledComposition composition = WithNestedFirmwareConfig(splitFields: true);

        CompilationContextRefusalException refusal = Assert.Throws<CompilationContextRefusalException>(() =>
            RuntimeReferenceCompilationProof.CreateLegacyPostbuild(composition,
                CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan()));

        Assert.Equal("compilation.context.firmware-version-region-invalid", refusal.Code);
        Assert.Equal("composition", refusal.ParamName);
    }

    /// <summary>Nested configuration regions preserve missing, extra and section-drift refusals.</summary>
    [Theory]
    [InlineData("missing")]
    [InlineData("extra")]
    [InlineData("section")]
    [InlineData("range")]
    [InlineData("split-section")]
    [InlineData("source")]
    public void ParentAndChildAuthorityOrSectionDriftIsRejected(string drift)
    {
        ArgumentNullException.ThrowIfNull(drift);
        CompiledComposition composition = WithNestedFirmwareConfig(drift);

        ArgumentException refusal = Assert.Throws<ArgumentException>(() =>
            RuntimeReferenceCompilationProof.CreateLegacyPostbuild(composition,
                CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan()));

        Assert.Equal("composition", refusal.ParamName);
        Assert.StartsWith("The compiled processor write ranges and sections do not match", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>A proof for nested regions remains bound to the exact compilation fingerprint.</summary>
    [Fact]
    public void ParentAndChildProofRejectsFingerprintDrift()
    {
        CompiledComposition baseline = WithNestedFirmwareConfig();
        CompiledComposition changed = WithNestedFirmwareConfig(version: 0x28);
        RuntimeReferenceCompilationProof proof = RuntimeReferenceCompilationProof.CreateLegacyPostbuild(
            baseline, CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan());

        ArgumentException refusal = Assert.Throws<ArgumentException>(() => proof.ValidateAndGetSemanticBindings(changed));

        Assert.NotEqual(baseline.CompilationFingerprint, changed.CompilationFingerprint);
        Assert.StartsWith("The runtime-reference proof is not bound", refusal.Message, StringComparison.Ordinal);
    }

    private static CompiledComposition WithNestedFirmwareConfig(string? drift = null, bool splitFields = false, byte version = 0x27)
    {
        ByteRange[] ranges = drift == "missing" ? [new ByteRange(1, 1)] :
            drift == "extra" ? [new ByteRange(0, 4)] : [new ByteRange(1, 2)];
        CompiledComposition original = WithAuthority(ranges, drift);
        FirmwareRegion root = new("root", null, FirmwareRegionOwner.Tp, FirmwareRegionKind.FirmwareConfig,
            new ByteRange(0, 4), FirmwareWriteConstraint.ExplicitRange);
        FirmwareRegion child = new("fw-config", "root", FirmwareRegionOwner.Tp, FirmwareRegionKind.FirmwareConfig,
            new ByteRange(1, splitFields ? 2 : 3), FirmwareWriteConstraint.ExplicitRange);
        FirmwareRegion[] suffix = splitFields
            ? [new FirmwareRegion("sub-config", "root", FirmwareRegionOwner.Tp, FirmwareRegionKind.FirmwareConfig,
                new ByteRange(3, 1), FirmwareWriteConstraint.ExplicitRange)]
            : [];
        FirmwareRegion[] regions =
        [
            root,
            new FirmwareRegion("prefix", "root", FirmwareRegionOwner.System, FirmwareRegionKind.Padding,
                new ByteRange(0, 1), FirmwareWriteConstraint.Forbidden),
            child,
            .. suffix,
        ];
        IcPhysicalMapCompilationContext context = new(IcCompilationContractTestFixture.Identity(), ExperienceIds.CtrlRamReplace,
            "map", new FirmwareMapGeometry("flash", 4, regions), [], allowsConditionalProcessor: true,
            processorWriteViewIds: ["processor-write"],
            topologyRequirement: ((IPhysicalCompilationContext)original.V2Details.Provenance.Context).TopologyRequirement);
        CompiledRegionAccessContract access = new(
            [new CompiledRegionAccessRequirement("fw-config", RegionAccessKind.ExplicitRange, "Synthetic configuration edit.", [], [root, child])],
            [new CompiledResolvedPhysicalView("processor-write", "output-image", new ByteRange(1, 2), [root, child])]);
        CompositionPlan plan = new(original.Plan.OutputInitialization, original.Plan.AddressSpaces,
            [
                original.Plan.OrderedOperations[0],
                CompositionOperation.PatchScalar("patch-version", 20, "output-image", new ByteRange(1, 2),
                    [version, unchecked((byte)~version)], OverlapPolicy.ReplaceExisting, "Edit the synthetic version."),
                CompositionOperation.PatchScalar("patch-sub-version", 30, "output-image", new ByteRange(3, 1),
                    [0x04], OverlapPolicy.Reject, "Edit the synthetic sub-version."),
                original.Plan.OrderedOperations[^1],
            ]);
        return IcCompilationContractTestFixture.Recontextualize(original, context, plan, regionAccessContract: access);
    }
}
