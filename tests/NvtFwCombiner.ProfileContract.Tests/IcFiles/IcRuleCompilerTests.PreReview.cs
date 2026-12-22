// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks compiler refusal boundaries independently of unrelated IC declarations.</summary>
public sealed partial class IcRuleCompilerTests
{
    /// <summary>ReplaceExisting requires a complete previous write in the same output address space.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void ReplaceExistingWithoutCompleteEarlierWriteIsRefused(int earlierLength)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcStep replace = new(IcStepKind.Replace, "replace", new IcWhen([]), OverlapPolicy.ReplaceExisting, selection.Plan.Mark)
        {
            From = new IcEndpoint.Absolute("ctrlram-source", new ByteRange(0, 4), selection.Plan.Mark),
            To = new IcEndpoint.Absolute("output-image", new ByteRange(0, 4), selection.Plan.Mark),
        };
        ImmutableArray<IcStep> pre = earlierLength == 0 ? [] :
            [new IcStep(IcStepKind.Fill, "earlier", new IcWhen([]), OverlapPolicy.Reject, selection.Plan.Mark)
            {
                To = new IcEndpoint.Absolute("output-image", new ByteRange(0, earlierLength), selection.Plan.Mark),
                Fill = 0,
            }];
        IcRuleCompileRequest request = Request(selection, []) with { Processors = [] };
        selection = selection with { Plan = selection.Plan with { Pre = pre, Steps = [replace], Post = [], UserMappings = [] } };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            request), IcFileErrorCode.InvalidCompilation);

        Assert.Contains("ReplaceExisting", error.Subject ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>Operation-derived regions cannot grant map write authority.</summary>
    [Fact]
    public void MappingToOperationRegionIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcRegion normal = selection.Layout.Regions["normal-ctrlram"];
        selection = selection with
        {
            Layout = selection.Layout with
            {
                PhysicalRegions = [.. selection.Layout.Regions.Values.Where(static region => region.Origin == "map")],
                Regions = selection.Layout.Regions.SetItem(normal.Id, normal with { Origin = "operation" }),
            },
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, [NormalMapping(selection, new ByteRange(0, 4), "mapping")])), IcFileErrorCode.InvalidField);
    }

    /// <summary>A region in another address space cannot authorize an output mapping.</summary>
    [Fact]
    public void MappingToAnotherRegionAddressSpaceIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcRegion normal = selection.Layout.Regions["normal-ctrlram"];
        selection = selection with
        {
            Layout = selection.Layout with
            {
                PhysicalRegions = [.. selection.Layout.Regions.Values.Where(static region => region.Origin == "map")],
                Regions = selection.Layout.Regions.SetItem(normal.Id, normal with { Space = "other" }),
            },
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, [NormalMapping(selection, new ByteRange(0, 4), "mapping")])), IcFileErrorCode.UnsupportedPlan);
    }

    /// <summary>An allowed region outside the policy root cannot authorize a mapping.</summary>
    [Fact]
    public void MappingOutsidePolicyRootIsRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcMappingPolicy policy = selection.Plan.UserMappings[0] with { Root = "mp-ctrlram" };
        selection = selection with { Plan = selection.Plan with { UserMappings = [policy] } };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, [NormalMapping(selection, new ByteRange(0, 4), "mapping")])), IcFileErrorCode.InvalidField);
    }

    /// <summary>Several mapping policies for one input must not silently select the first.</summary>
    [Fact]
    public void SeveralPoliciesForOneMappingInputAreRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcMappingPolicy policy = selection.Plan.UserMappings[0];
        selection = selection with { Plan = selection.Plan with { UserMappings = [policy, policy] } };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, [NormalMapping(selection, new ByteRange(0, 4), "mapping")])), IcFileErrorCode.InvalidField);
    }

    /// <summary>Repeated mapping sequences are refused even when the ranges do not overlap.</summary>
    [Fact]
    public void RepeatedMappingSequencesAreRefused()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        long start = selection.Layout.Regions["normal-ctrlram"].Range.Start;
        ExplicitMapping first = Mapping("first", new ByteRange(0, 2), new ByteRange(start, 2));
        ExplicitMapping second = Mapping("second", new ByteRange(2, 2), new ByteRange(start + 2, 2));

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, [first, second])), IcFileErrorCode.InvalidCompilation);

        CompositionIssue issue = Assert.Single(error.CompilationIssues);
        Assert.Equal("profile.v2.runtime-reference-replace.mapping-invalid", error.Subject);
        Assert.Equal(error.Subject, issue.Code);
        Assert.Equal("Runtime reference-replace mappings must be uniquely ordered unaligned ReplaceRange writes to the output without caller-owned region authority.", issue.Message);
        Assert.Equal(second.MappingId, issue.OperationId);
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
    }

    /// <summary>Both larger and partial target overlaps must reach source-check admission.</summary>
    [Theory]
    [InlineData(-1, 6)]
    [InlineData(2, 4)]
    public void SourceCheckRefusesMappingThatCrossesItsTarget(int offset, int length)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = SourceCheckSelection();
        long start = selection.Layout.Regions[selection.Layout.SourceChecks[0].TargetRegion].Range.Start;
        ExplicitMapping mapping = Mapping("crossing", new ByteRange(0, length), new ByteRange(start + offset, length));
        IcRuleCompileRequest request = Request(selection, [mapping]) with
        {
            Inputs = [new IcResolvedInput("reference", "reference-base", 0x40000), new IcResolvedInput("source-a", "ctrlram-source", length)],
        };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);

        Assert.Equal("source-checks.mapping", error.Subject);
    }

    /// <summary>An exact source-check target retains its nonuniform validation.</summary>
    [Fact]
    public void ExactSourceCheckMappingRetainsValidation()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = SourceCheckSelection();
        ByteRange target = selection.Layout.Regions[selection.Layout.SourceChecks[0].TargetRegion].Range;
        IcRuleCompileRequest request = Request(selection, [Mapping("mapping", new ByteRange(0, 4), target)]);

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        CompiledUniformInputRangeValidation validation = Assert.Single(compiled.Validations.OfType<CompiledUniformInputRangeValidation>());
        Assert.Equal<ByteRange>([new ByteRange(0, 4)], validation.Ranges);
        Assert.Equal("source-a", validation.AddressSpaceId);
    }

    /// <summary>Processor range sections survive when mapping-based narrowing does not apply.</summary>
    [Fact]
    public void ProcessorWithoutNarrowingRetainsWriteSections()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcStep step = selection.Plan.Steps[0] with { Overlap = OverlapPolicy.Reject };
        IcRuleCompileRequest request = Request(selection, []);
        IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[step.Run!]);
        ByteRange range = IcRuleRanges.Resolve(selection.Layout, declaration.MayWrite[0]).Range;
        ExternalProcessorWriteRangeSection section = new("declared-section", range);
        selection = selection with { Plan = selection.Plan with { UserMappings = [], UsesInputs = [selection.Plan.Initial.Input!], Steps = [step] } };
        request = request with { Inputs = [.. request.Inputs.Where(input => input.SlotId == selection.Plan.Initial.Input)], Processors = request.Processors.SetItem(step.Run!, request.Processors[step.Run!] with { WriteSections = [section] }) };

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.Same(section, Assert.Single(Assert.Single(compiled.Plan.OrderedOperations).ExternalProcessorInvocation!.AllowedWriteRangeSections));
    }

    /// <summary>Initializer capacity follows admitted padding or truncation instead of raw input length.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void SourceSizedInitializerUsesNormalizedLength(int delta)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcRuleCompileRequest basis = Request(selection, []);
        IcInput reference = selection.Layout.Inputs["reference-base"] with { Padding = 0xFF, TooLong = "truncate-warning" };
        selection = selection with
        {
            Layout = selection.Layout with { Inputs = selection.Layout.Inputs.SetItem(reference.Id, reference) },
            Plan = selection.Plan with { Steps = [], UserMappings = [], Initial = selection.Plan.Initial with { Kind = IcInitialKind.Blank, Fill = 0xFF, SizeWithoutSource = new IcExtent(0x40000, null, null) } },
        };
        IcRuleCompileRequest request = basis with
        {
            Inputs = [new IcResolvedInput("reference", "reference-base", 0x40000 + delta), new IcResolvedInput("source-a", "ctrlram-source", 4)],
            Processors = [],
        };

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.Equal(0x40000, compiled.Plan.OutputInitialization.Capacity);
        Assert.Equal(0x40000, Assert.Single(compiled.Plan.AddressSpaces, static space => space.AddressSpaceId == "reference").Length);
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Selection) PreReviewSelection()
    {
        // Keep this unit fixture scoped to NT51926; invalid unrelated IC declarations
        // have their own loader regression and are not repaired by this fixture.
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()
            .Where(static source => !source.Path.StartsWith("ic/", StringComparison.Ordinal) || source.Path == "ic/nt51926.yaml")));
        return (catalog, Select(catalog, FullFlashBinding, RuntimeFacts()));
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Selection) SourceCheckSelection()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcRegion normal = selection.Layout.Regions["normal-ctrlram"];
        IcRegion target = normal with
        {
            Id = "source-check-target",
            Origin = "operation",
            Range = new ByteRange(normal.Range.Start + 4, 4),
        };
        IcSourceCheck check = new("ctrlram-source", target.Id, 4, [new ByteRange(0, 4)],
            CompositionIssueCodes.InputAddressSpaceLengthMismatch, "ctrlram.diffdlm.placeholder", selection.Plan.Mark);
        return (catalog, selection with
        {
            Plan = selection.Plan with
            {
                UserMappings = [selection.Plan.UserMappings[0] with
                {
                    AllowedRegions = [.. selection.Plan.UserMappings[0].AllowedRegions, target.Id],
                }],
            },
            Layout = selection.Layout with
            {
                SourceChecks = [check],
                PhysicalRegions = [.. selection.Layout.Regions.Values.Where(static region => region.Origin == "map")],
                Regions = selection.Layout.Regions.Add(target.Id, target),
            },
        });
    }
}
