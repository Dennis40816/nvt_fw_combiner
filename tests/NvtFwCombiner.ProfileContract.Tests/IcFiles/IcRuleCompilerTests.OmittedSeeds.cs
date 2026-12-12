using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks absent singleton seeds through the IC compiler boundary.</summary>
public sealed partial class IcRuleCompilerTests
{
    /// <summary>After the optional seed is omitted, the copy still has to fit the selected source file.</summary>
    [Fact]
    public void ShortOverlaySourceNamesTheOperationAndBinding()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcStep overlay = selection.Plan.Steps[1] with
        {
            From = new IcEndpoint.Absolute("ctrlram-source", new ByteRange(1, 4), selection.Plan.Mark),
        };
        selection = selection with { Plan = selection.Plan with { Steps = [selection.Plan.Steps[0], overlay] } };

        IcFileError error = IcFileAssertions.Failure(
            IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidCompilation);

        Assert.Equal("Operation 'overlay' source range is outside address space 'source-binding'. (Parameter 'operation')",
            error.Subject);
    }

    /// <summary>Only absence of an optional singleton seed permits an overlay first write.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OmittedSeedPreservesOverlayGeometryAndSelectedPolicy(bool present)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        selection = selection with { Facts = present ? selection.Facts.SetItem("seed-input", IcFactValue.Boolean(true)) : selection.Facts };
        request = request with { Inputs = present ? [.. request.Inputs, new IcResolvedInput("seed-binding", "seed-input", 8)] : request.Inputs };

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        CompositionOperation overlay = Assert.Single(compiled.Plan.OrderedOperations, static operation => operation.OperationId == "overlay");
        Assert.Equal(present ? OverlapPolicy.ReplaceExisting : OverlapPolicy.Reject, overlay.OverlapPolicy);
        Assert.Equal(new ByteRange(0, 4), overlay.TargetRange);
        Assert.Equal(new ByteRange(0, 4), overlay.SourceRange);
        Assert.Equal("source-binding", overlay.SourceSpaceId);
        Assert.Equal(CompositionAddressSpaceIds.OutputImage, overlay.TargetSpaceId);
        Assert.Equal(present ? 2 : 1, compiled.Plan.OrderedOperations.Count);
    }

    /// <summary>A required input cannot supply an omitted seed.</summary>
    [Fact]
    public void OmittedSeedWithRequiredInputIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcInput input = selection.Layout.Inputs["seed-input"] with { Required = true, MinimumCount = 1 };
        selection = selection with { Layout = selection.Layout with { Inputs = selection.Layout.Inputs.SetItem(input.Id, input) } };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.MissingFact);

        Assert.Equal("seed-input", error.Subject);
    }

    /// <summary>A plural optional input cannot supply an omitted singleton seed.</summary>
    [Fact]
    public void OmittedSeedWithCountZeroToTwoIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcInput input = selection.Layout.Inputs["seed-input"] with { MaximumCount = 2 };
        selection = selection with { Layout = selection.Layout with { Inputs = selection.Layout.Inputs.SetItem(input.Id, input) } };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>A complete seed region one byte short of the overlay cannot authorize its first write.</summary>
    [Fact]
    public void OmittedSeedOneByteShortOfOverlayIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcRegion region = selection.Layout.Regions["seed-region"] with { Range = new ByteRange(0, 3) };
        selection = selection with { Layout = selection.Layout with { Regions = selection.Layout.Regions.SetItem(region.Id, region) } };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>A seed declared after the overlay cannot authorize its first write.</summary>
    [Fact]
    public void OmittedSeedAfterOverlayIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        selection = selection with { Plan = selection.Plan with { Steps = [selection.Plan.Steps[1], selection.Plan.Steps[0]] } };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>A seed in another mutable address space cannot authorize output bytes.</summary>
    [Fact]
    public void OmittedSeedWritingAnotherSpaceIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcStep seed = selection.Plan.Steps[0] with
        {
            To = new IcEndpoint.Region("other-work", "seed-region", 0, null, selection.Plan.Mark),
        };
        IcStep initialize = new(IcStepKind.Initialize, "initialize-other", new IcWhen([]), null, selection.Plan.Mark)
        {
            InitializeTargetSpace = "other-work",
            Initial = new IcInitial(IcInitialKind.Blank, 0xFF, null, new IcExtent(8, null, null), null, null),
        };
        IcStep overlay = selection.Plan.Steps[1] with
        {
            To = new IcEndpoint.Region("other-work", "overlay-region", 0, null, selection.Plan.Mark),
        };
        selection = selection with { Plan = selection.Plan with { Pre = [initialize], Steps = [seed, overlay] } };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>A present input whose seed is skipped by another fact cannot authorize a first write.</summary>
    [Fact]
    public void OmittedSeedSkippedByFactWhileInputPresentIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcStep seed = selection.Plan.Steps[0] with
        {
            When = new IcWhen([new WhenCondition<IcFactValue>.EqualTo("enabled", IcFactValue.Boolean(true), selection.Plan.Mark)]),
        };
        selection = selection with
        {
            Plan = selection.Plan with { Steps = [seed, selection.Plan.Steps[1]] },
            Facts = selection.Facts.SetItem("seed-input", IcFactValue.Boolean(true)).SetItem("enabled", IcFactValue.Boolean(false)),
        };
        request = request with { Inputs = [.. request.Inputs, new IcResolvedInput("seed-binding", "seed-input", 8)] };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>An overlay without any seed remains a rejected ReplaceExisting operation.</summary>
    [Fact]
    public void OmittedSeedMissingFromPlanIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        selection = selection with { Plan = selection.Plan with { Steps = [selection.Plan.Steps[1]] } };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>Operation slice aliases of a whole canonical region retain the same admitted seed.</summary>
    [Fact]
    public void OmittedSeedWholeRegionAliasesAreAdmitted()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcRegion region = selection.Layout.Regions["seed-region"];
        IcStep seed = selection.Plan.Steps[0] with
        {
            From = new IcEndpoint.Region("seed-input", "source-alias", 0, null, selection.Plan.Mark),
            To = new IcEndpoint.Region("output-image", "target-alias", 0, null, selection.Plan.Mark),
        };
        selection = selection with
        {
            Plan = selection.Plan with { Steps = [seed, selection.Plan.Steps[1]] },
            Layout = selection.Layout with
            {
                Regions = selection.Layout.Regions
                    .Add("source-alias", region with { Id = "source-alias", Space = "seed-input", Origin = "operation", Access = null })
                    .Add("target-alias", region with { Id = "target-alias", Space = "output-image", Origin = "operation", Access = null }),
            },
        };

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.Equal(OverlapPolicy.Reject, Assert.Single(compiled.Plan.OrderedOperations).OverlapPolicy);
    }

    /// <summary>Every optional singleton cardinality fact is required even when input admission permits absence.</summary>
    [Theory]
    [InlineData(true, 0, 1L)]
    [InlineData(false, 1, 1L)]
    [InlineData(false, 0, null)]
    public void OmittedSeedWithoutOptionalSingletonFactIsRefused(bool required, long minimum, long? maximum)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcInput input = selection.Layout.Inputs["seed-input"] with { Required = required, MinimumCount = minimum, MaximumCount = maximum };
        selection = selection with { Layout = selection.Layout with { Inputs = selection.Layout.Inputs.SetItem(input.Id, input) } };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>A complete but unauthorized map region cannot supply seed write authority.</summary>
    [Fact]
    public void OmittedSeedWithoutWriteAuthorityIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcRegion region = selection.Layout.Regions["seed-region"] with { Access = "hidden" };
        selection = selection with { Layout = selection.Layout with { Regions = selection.Layout.Regions.SetItem(region.Id, region) } };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    /// <summary>Equal bytes in differently named canonical regions do not prove the same whole region.</summary>
    [Fact]
    public void OmittedSeedBetweenDifferentCanonicalRegionsIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request) = OmittedSeedFixture();
        IcRegion region = selection.Layout.Regions["seed-region"] with { Id = "different-region" };
        IcStep seed = selection.Plan.Steps[0] with { To = new IcEndpoint.Region("output-image", region.Id, 0, null, selection.Plan.Mark) };
        selection = selection with
        {
            Layout = selection.Layout with { Regions = selection.Layout.Regions.Add(region.Id, region) },
            Plan = selection.Plan with { Steps = [seed, selection.Plan.Steps[1]] },
        };

        AssertOmittedSeedOverlapRefused(catalog, selection, request);
    }

    private static void AssertOmittedSeedOverlapRefused(IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request)
    {
        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidCompilation);
        Assert.Contains("ReplaceExisting", error.Subject ?? string.Empty, StringComparison.Ordinal);
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Selection, IcRuleCompileRequest Request) OmittedSeedFixture()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        SourceMark mark = selection.Plan.Mark;
        IcInput input = new("seed-input", "auxiliary", false, [], 8, null, "reject", null, "reject", 0, 1, []);
        IcInput overlayInput = input with { Id = "ctrlram-source", Required = true, MinimumLength = 4, MinimumCount = 1 };
        IcRegion region = new("seed-region", "flash", new ByteRange(0, 8), "image", "system", null, "explicit", null, "map", mark);
        ImmutableDictionary<string, IcRegion> regions = ImmutableDictionary<string, IcRegion>.Empty
            .Add(region.Id, region).Add("overlay-region", region with { Id = "overlay-region", Range = new ByteRange(0, 4) });
        IcStep seed = new(IcStepKind.Copy, "seed", new IcWhen([new WhenCondition<IcFactValue>.Present(input.Id, mark)]), OverlapPolicy.Reject, mark)
        {
            From = new IcEndpoint.Region(input.Id, region.Id, 0, null, mark),
            To = new IcEndpoint.Region("output-image", region.Id, 0, null, mark),
        };
        IcStep overlay = new(IcStepKind.Copy, "overlay", new IcWhen([]), OverlapPolicy.ReplaceExisting, mark)
        {
            From = new IcEndpoint.Absolute(overlayInput.Id, new ByteRange(0, 4), mark),
            To = new IcEndpoint.Region("output-image", "overlay-region", 0, null, mark),
        };
        selection = selection with
        {
            Facts = [],
            Layout = selection.Layout with
            {
                Size = new IcExtent(8, null, null),
                Regions = regions,
                Inputs = ImmutableDictionary<string, IcInput>.Empty.Add(input.Id, input).Add(overlayInput.Id, overlayInput),
                SourceEnvelope = null,
                SourceChecks = [],
                Banks = [],
                BankProcessing = [],
                Recompute = null,
                RegionIssues = [],
            },
            Plan = selection.Plan with
            {
                Kind = ExperienceIds.AbMerge,
                UsesInputs = [input.Id, overlayInput.Id],
                Initial = new IcInitial(IcInitialKind.Blank, 0xFF, null, new IcExtent(8, null, null), null, null),
                Pre = [],
                Steps = [seed, overlay],
                Post = [],
                UserMappings = [],
            },
        };
        return (catalog, selection, new IcRuleCompileRequest([new IcResolvedInput("source-binding", overlayInput.Id, 4)], [], []));
    }
}
