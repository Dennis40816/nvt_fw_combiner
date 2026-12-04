// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Capabilities;

/// <summary>Checks synthetic write-union equivalence without relaxing section or compilation identity.</summary>
public sealed class RuntimeReferenceFirmwareVersionProofTests
{
    /// <summary>A redundant subrange changes segmentation without adding writable bytes.</summary>
    [Fact]
    public void EquivalentCoverageIsAccepted()
    {
        CompiledComposition composition = WithAuthority([new ByteRange(1, 1), new ByteRange(1, 2)]);

        RuntimeReferenceCompilationProof proof = RuntimeReferenceCompilationProof.CreateLegacyPostbuild(
            composition, CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan());

        Assert.NotNull(proof);
    }

    /// <summary>Equivalent coverage does not let a proof escape its original compilation fingerprint.</summary>
    [Fact]
    public void EquivalentCoverageCannotReuseAnotherCompilationProof()
    {
        CompiledComposition baseline = WithAuthority([new ByteRange(1, 2)]);
        CompiledComposition changed = WithAuthority([new ByteRange(1, 1), new ByteRange(1, 2)]);
        RuntimeReferenceCompilationProof proof = RuntimeReferenceCompilationProof.CreateLegacyPostbuild(
            baseline, CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan());

        ArgumentException refusal = Assert.Throws<ArgumentException>(() => proof.ValidateAndGetSemanticBindings(changed));

        Assert.NotEqual(baseline.CompilationFingerprint, changed.CompilationFingerprint);
        Assert.StartsWith("The runtime-reference proof is not bound", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>Missing or extra bytes, section identity and copy-source drift remain refused.</summary>
    [Theory]
    [InlineData("missing")]
    [InlineData("extra")]
    [InlineData("section")]
    [InlineData("source")]
    public void CoverageOrSectionOrSourceDriftIsRejected(string drift)
    {
        ArgumentNullException.ThrowIfNull(drift);
        ByteRange[] ranges = drift == "missing" ? [new ByteRange(1, 1)] :
            drift == "extra" ? [new ByteRange(0, 4)] : [new ByteRange(1, 2)];
        CompiledComposition composition = WithAuthority(ranges, drift);

        ArgumentException refusal = Assert.Throws<ArgumentException>(() =>
            RuntimeReferenceCompilationProof.CreateLegacyPostbuild(composition,
                CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan()));

        Assert.Equal("composition", refusal.ParamName);
        Assert.StartsWith("The compiled processor write ranges and sections do not match", refusal.Message, StringComparison.Ordinal);
    }

    private static CompiledComposition WithAuthority(ByteRange[] ranges, string? drift = null)
    {
        CompiledComposition original = IcCompilationContractTestFixture.Runtime();
        CompositionOperation processor = original.Plan.OrderedOperations[^1];
        ExternalProcessorInvocation invocation = processor.ExternalProcessorInvocation!;
        ExternalProcessorWriteRangeSection[] sections = drift == "missing" ? [] :
            [.. invocation.AllowedWriteRangeSections.Select(section => new ExternalProcessorWriteRangeSection(
                drift == "section" ? "foreign-section" : section.SectionId, section.Range,
                drift == "source" ? new ByteRange(0, section.Range.Length) : section.SourceRange))];
        ExternalProcessorInvocation changed = new(invocation.ProcessorId, invocation.ToolBindingId,
            invocation.AllowedReadRanges, ranges, allowedWriteRangeSections: sections);
        CompositionPlan plan = new(original.Plan.OutputInitialization, original.Plan.AddressSpaces,
            [original.Plan.OrderedOperations[0], CompositionOperation.RunExternalProcessor(processor.OperationId,
                processor.Sequence, processor.TargetSpaceId, processor.TargetRange, changed,
                processor.OverlapPolicy, processor.Reason)]);
        return CompiledComposition.CreateV2(plan, original.V2Details);
    }
}
