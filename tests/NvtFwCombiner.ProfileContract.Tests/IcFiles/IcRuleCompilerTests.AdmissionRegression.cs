// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Retains range alignment and non-runtime ordering boundaries after V2 admission.</summary>
public sealed partial class IcRuleCompilerTests
{
    /// <summary>A primitive without runtime mappings still reaches the Domain source-range bounds check.</summary>
    [Fact]
    public void PrimitiveSourceRangeBeyondBoundInputFailsDomainPlanValidation()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcRuleCompileRequest request = Request(selection, []) with { Processors = [] };
        IcStep copy = new(IcStepKind.Copy, "source-past-end", new IcWhen([]), OverlapPolicy.Reject, selection.Plan.Mark)
        {
            From = new IcEndpoint.Absolute("ctrlram-source", new ByteRange(2, 4), selection.Plan.Mark),
            To = new IcEndpoint.Absolute(CompositionAddressSpaceIds.OutputImage,
                new ByteRange(selection.Layout.Regions["normal-ctrlram"].Range.Start, 4), selection.Plan.Mark),
        };
        selection = selection with { Plan = selection.Plan with { Steps = [copy], UserMappings = [] } };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidCompilation);

        Assert.Contains("source range is outside address space", error.Subject ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>Caller alignment one still refuses a range that violates the physical region alignment.</summary>
    [Theory]
    [InlineData(1, 4)]
    [InlineData(0, 3)]
    public void MappingRangeMustMeetDeclaredRegionAlignment(int offset, int length)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcRegion normal = selection.Layout.Regions["normal-ctrlram"];
        selection = selection with
        {
            Layout = selection.Layout with { Regions = selection.Layout.Regions.SetItem(normal.Id, normal with { Alignment = 4 }) },
        };
        ExplicitMapping mapping = Mapping("misaligned-range", new ByteRange(0, length), new ByteRange(normal.Range.Start + offset, length));

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, [mapping])), IcFileErrorCode.InvalidCompilation);

        Assert.NotEmpty(error.CompilationIssues);
        Assert.All(error.CompilationIssues, static issue => Assert.Equal("profile.v2.plan.region-access-denied", issue.Code));
    }

    /// <summary>V2 refuses a caller-owned alignment even when it equals the region alignment.</summary>
    [Fact]
    public void MappingCannotSupplyRegionAlignmentAuthority()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcRegion normal = selection.Layout.Regions["normal-ctrlram"];
        selection = selection with
        {
            Layout = selection.Layout with { Regions = selection.Layout.Regions.SetItem(normal.Id, normal with { Alignment = 4 }) },
        };
        ExplicitMapping mapping = new("caller-alignment", 0, ExplicitMappingOperationKind.ReplaceRange,
            "source-a", new ByteRange(0, 4), CompositionAddressSpaceIds.OutputImage, new ByteRange(normal.Range.Start, 4),
            OverlapPolicy.Reject, 4, "Caller alignment cannot grant region authority.");

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, [mapping])), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("profile.v2.runtime-reference-replace.mapping-invalid", error.Subject);
        Assert.Collection(error.CompilationIssues,
            issue =>
            {
                Assert.Equal(error.Subject, issue.Code);
                Assert.Equal("Runtime reference-replace compilation requires mappings for every concrete auxiliary source binding.", issue.Message);
                Assert.Equal("mappings", issue.OperationId);
                Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
            },
            issue =>
            {
                Assert.Equal(error.Subject, issue.Code);
                Assert.Equal("Runtime reference-replace mappings must be uniquely ordered unaligned ReplaceRange writes to the output without caller-owned region authority.", issue.Message);
                Assert.Equal(mapping.MappingId, issue.OperationId);
                Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
            });
    }

    /// <summary>A primitive at the final sequence still exercises the IC checked-overflow path without runtime mappings.</summary>
    [Fact]
    public void DefaultProcessorAfterFinalPrimitiveSequenceFailsOverflow()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcRuleCompileRequest request = Request(selection, []);
        IcStep processor = Assert.Single(selection.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        IcStep fill = new(IcStepKind.Fill, "last-primitive", new IcWhen([]), OverlapPolicy.Reject, selection.Plan.Mark)
        {
            To = new IcEndpoint.Absolute(CompositionAddressSpaceIds.OutputImage, new ByteRange(0, 1), selection.Plan.Mark),
            Fill = 0xFF,
            Sequence = int.MaxValue,
        };
        selection = selection with
        {
            Plan = selection.Plan with { Pre = [fill], Steps = [processor with { Sequence = null }], UserMappings = [] },
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.RangeOverflow);
    }

    private static void AssertCtrlRamTargetRefusal(IcFileResult<IcCompiledRulePlan> result, string mappingId)
    {
        IcFileError error = IcFileAssertions.Failure(result, IcFileErrorCode.InvalidCompilation);
        CompositionIssue issue = Assert.Single(error.CompilationIssues);
        Assert.Equal("profile.v2.runtime-reference-replace.ctrlram-target-invalid", error.Subject);
        Assert.Equal(error.Subject, issue.Code);
        Assert.Equal("DP/CtrlRAM Replace mappings must target one canonical TP-owned CtrlRAM region.", issue.Message);
        Assert.Equal(mappingId, issue.OperationId);
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
    }
}
