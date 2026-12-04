// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks selected structure C rules lower through the Domain composition model.</summary>
public sealed partial class IcRuleCompilerTests
{
    private const string FullFlashBinding =
        "nt51926-ctrlram-replace-fw141-runtime-single@nt51926-ctrlram-fw141-full-flash-256k";
    private const string TpWorkBinding =
        "nt51926-ctrlram-replace-fw141-runtime-single@nt51926-ctrlram-fw141-tp-work-240k";

    /// <summary>Verifies full flash compilation clones the reference before applying mappings and the processor in order.</summary>
    [Fact]
    public void FullFlashRuntimeSingleLowersCloneMappingAndProcessorInOrder()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = FullFlash();
        ExplicitMapping mapping = NormalMapping(selection, new ByteRange(0, 4), "map-normal");
        IcRuleCompileRequest request = Request(selection, [mapping]);

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.Equal(ImageInitializationKind.Reference, compiled.Plan.OutputInitialization.Kind);
        Assert.Equal("reference", compiled.Plan.OutputInitialization.ReferenceSpaceId);
        Assert.Equal(0x40000L, compiled.Plan.OutputInitialization.Capacity);
        Assert.Collection(compiled.Plan.OrderedOperations,
            operation =>
            {
                Assert.Equal(CompositionOperationKind.ReplaceRange, operation.Kind);
                Assert.Equal("source-a", operation.SourceSpaceId);
                Assert.Equal(mapping.TargetRange, operation.TargetRange);
                Assert.Same(mapping.Provenance, operation.Provenance);
            },
            operation =>
            {
                Assert.Equal(CompositionOperationKind.RunExternalProcessor, operation.Kind);
                Assert.Equal("synthetic-processor", operation.ExternalProcessorInvocation!.ProcessorId);
                Assert.Equal("synthetic-binding", operation.ExternalProcessorInvocation.ToolBindingId);
                Assert.Equal("synthetic", operation.ExternalProcessorInvocation.ProtocolPlan!.ProtocolId);
                // nt51926-ctrlram-replace-fw141-runtime-single.json declares no stagedArtifactBindings;
                // optional StagedFile artifact IDs do not create staging workspaces.
                Assert.Empty(operation.ExternalProcessorInvocation.StagedArtifactBindings);
            });
        _ = Assert.Single(compiled.Plan.Initializations);
    }

    /// <summary>Verifies processor write authority includes mapped bytes and excludes unmapped CtrlRAM bytes.</summary>
    [Fact]
    public void ProcessorAuthorityExcludesAdjacentUnmappedCtrlRamBytes()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = FullFlash();
        ExplicitMapping mapping = NormalMapping(selection, new ByteRange(0, 4), "map-normal");

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(
            catalog, selection, Request(selection, [mapping])));

        CompositionOperation processor = Assert.Single(
            compiled.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        Assert.Contains(processor.DeclaredWriteRanges, range => range.Contains(mapping.TargetRange));
        Assert.DoesNotContain(processor.DeclaredWriteRanges,
            range => range.Contains(new ByteRange(mapping.TargetRange.EndExclusive, 1)));
        Assert.DoesNotContain(processor.DeclaredWriteRanges,
            range => range.Contains(new ByteRange(selection.Layout.Regions["mp-ctrlram"].Range.Start, 1)));
    }

    /// <summary>Verifies V2 mapping admission rejects a source range beyond the bound immutable input.</summary>
    [Fact]
    public void SourceRangeBeyondBoundInputFailsDomainPlanValidation()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = FullFlash();
        ExplicitMapping mapping = NormalMapping(selection, new ByteRange(2, 4), "map-source-past-end");

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(
            catalog, selection, Request(selection, [mapping])), IcFileErrorCode.InvalidCompilation);

        CompositionIssue issue = Assert.Single(error.CompilationIssues);
        Assert.Equal("profile.v2.runtime-reference-replace.source-out-of-bounds", error.Subject);
        Assert.Equal(error.Subject, issue.Code);
        Assert.Equal("Runtime reference-replace mapping source range escapes its concrete immutable binding.", issue.Message);
        Assert.Equal(mapping.MappingId, issue.OperationId);
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
    }

    /// <summary>Verifies mapping admission rejects a target range beyond output capacity before the Domain plan exists.</summary>
    [Fact]
    public void TargetRangeBeyondOutputFailsMappingAdmission()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = FullFlash();
        IcRegion normal = selection.Layout.Regions["normal-ctrlram"];
        IcLayout syntheticLayout = selection.Layout with
        {
            Regions = selection.Layout.Regions.SetItem(normal.Id,
                normal with { Range = new ByteRange(selection.Layout.Size.Length!.Value, 4) }),
        };
        IcRuleSelection syntheticSelection = selection with { Layout = syntheticLayout };
        ExplicitMapping mapping = NormalMapping(syntheticSelection, new ByteRange(0, 4), "map-target-past-end");

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(
            catalog, syntheticSelection, Request(syntheticSelection, [mapping])), IcFileErrorCode.InvalidField);

        Assert.Equal("map-target-past-end", error.Subject);
    }

    /// <summary>Verifies Domain plan validation rejects overlapping mappings.</summary>
    [Fact]
    public void OverlappingMappingsFailDomainPlanValidation()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = FullFlash();
        ByteRange normal = selection.Layout.Regions["normal-ctrlram"].Range;
        ExplicitMapping first = Mapping("first", new ByteRange(0, 4), new ByteRange(normal.Start, 4));
        ExplicitMapping second = Mapping("second", new ByteRange(0, 2), new ByteRange(normal.Start + 2, 2), sequence: 1);

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(
            catalog, selection, Request(selection, [first, second])), IcFileErrorCode.InvalidCompilation);

        Assert.Contains("overlaps earlier operation", error.Subject ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>Verifies rule policy rejects a mapping into a protected header.</summary>
    [Fact]
    public void ProtectedHeaderTargetFailsRulePolicy()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = FullFlash();
        ExplicitMapping mapping = Mapping("header", new ByteRange(0, 4), new ByteRange(0x18, 4));

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(
            catalog, selection, Request(selection, [mapping])), IcFileErrorCode.InvalidField);
    }

    /// <summary>Verifies rule policy rejects a mapping into a non-CtrlRAM gap.</summary>
    [Fact]
    public void UnmappedNonCtrlRamTargetFailsRulePolicy()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = FullFlash();
        IcRegion gap = selection.Layout.Regions["gap-prefix-offset00"];
        ExplicitMapping mapping = Mapping("gap", new ByteRange(0, 4), new ByteRange(gap.Range.Start, 4));

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(
            catalog, selection, Request(selection, [mapping])), IcFileErrorCode.InvalidField);
    }

    /// <summary>Verifies mapping alignment must match the declared region alignment contract.</summary>
    [Fact]
    public void MappingUsesTheDeclaredRegionAlignmentContract()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = FullFlash();
        IcRegion normal = selection.Layout.Regions["normal-ctrlram"];
        selection = selection with
        {
            Layout = selection.Layout with { Regions = selection.Layout.Regions.SetItem(normal.Id, normal with { Alignment = 4 }) },
        };
        ExplicitMapping undeclaredAlignment = NormalMapping(selection, new ByteRange(0, 4), "unaligned-contract");
        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, [undeclaredAlignment])), IcFileErrorCode.InvalidField);
        ExplicitMapping declaredAlignment = new("aligned-contract", 0, ExplicitMappingOperationKind.ReplaceRange,
            "source-a", new ByteRange(0, 4), "output-image", new ByteRange(normal.Range.Start, 4),
            OverlapPolicy.Reject, 4, "Use the declared alignment");

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, [declaredAlignment])));

        Assert.Equal(declaredAlignment.TargetRange, compiled.Plan.OrderedOperations[0].TargetRange);
    }

    /// <summary>Verifies compilation rejects a missing processor resolution.</summary>
    [Fact]
    public void MissingProcessorResolutionFailsClosed()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = FullFlash();
        ExplicitMapping mapping = NormalMapping(selection, new ByteRange(0, 4), "map-normal");
        IcRuleCompileRequest request = Request(selection, [mapping]) with
        {
            Processors = [],
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.MissingFact);
    }

    /// <summary>Verifies V2 postbuild admission rejects stale placement before IC placement cross-checks or narrowing.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlacementCannotReachAuthorityNarrowingBeforeCanonicalAdmission(bool declared)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = FullFlash();
        IcRuleCompileRequest request = Request(selection, [NormalMapping(selection, new ByteRange(0, 4), "map-normal")]);
        string run = selection.Plan.Steps[0].Run!;
        IcResolvedProcessor resolution = request.Processors[run] with
        {
            Placement = new V2RuntimeReferenceReplacePostbuildPolicy("synthetic-policy", null, null, null,
                new ByteRange(0, 0x40000), new ByteRange(0, 4), 0, 4,
                "INVALID_PLACEMENT", "INACTIVE_MUTATION", "UNEXPECTED_PLACEMENT"),
        };
        if (declared)
        {
            IcExternalInvocation invocation = Assert.IsType<IcExternalInvocation>(catalog.Invocations[run]);
            catalog = catalog with
            {
                Invocations = catalog.Invocations.SetItem(run, invocation with
                {
                    Placement = new IcPlacement("synthetic-marker",
                        new IcEndpoint.Absolute("output-image", new ByteRange(0, 0x40000), selection.Plan.Mark),
                        4, [], "reject"),
                }),
            };
        }

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            request with { Processors = request.Processors.SetItem(run, resolution) }), IcFileErrorCode.InvalidCompilation);

        CompositionIssue issue = Assert.Single(error.CompilationIssues);
        Assert.Equal("profile.v2.runtime-reference-replace.processor-required", error.Subject);
        Assert.Equal(error.Subject, issue.Code);
        Assert.Equal("Postbuild policy 'synthetic-policy' has stale, overlapping, or undeclared processor authority.", issue.Message);
        Assert.Equal("synthetic-policy", issue.OperationId);
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
    }

    /// <summary>Verifies compilation rejects a reference length that differs from the TP work layout length.</summary>
    [Fact]
    public void TpWorkReferenceLengthDifferenceFailsClosed()
    {
        IcRuleCatalog catalog = LoadCatalog();
        IcRuleSelection selection = Select(catalog, TpWorkBinding, RuntimeFacts());
        IcRuleCompileRequest request = Request(selection, []);
        IcResolvedInput reference = Assert.Single(request.Inputs, static input => input.SlotId == "reference-base");
        request = request with { Inputs = request.Inputs.Replace(reference, reference with { Length = 0x40000 }) };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(
            catalog, selection, request), IcFileErrorCode.InvalidField);

        Assert.Equal("reference", error.Subject);
        Assert.Equal<long?>(0x3C000, selection.Layout.Size.Length);
        Assert.Equal<long>([0x3C000], selection.Layout.Inputs["reference-base"].Sizes);
    }

    /// <summary>Verifies a present reference and an in-range version select the runtime single-chip variant.</summary>
    [Fact]
    public void PresentReferenceAndVersionInsideIntervalSelectRuntimeSingle()
    {
        (IcRuleCatalog _, IcRuleSelection selection) = FullFlash();

        Assert.Equal(FullFlashBinding, selection.Binding.Id);
        Assert.Equal("ctrlram-replace", selection.Plan.Kind);
        Assert.Equal<long?>(0x40000, selection.Layout.Size.Length);
    }

    /// <summary>Verifies runtime single-chip selection rejects an absent reference fact.</summary>
    [Fact]
    public void AbsentReferenceHasNoRuntimeSingleVariant()
    {
        IcRuleCatalog catalog = LoadCatalog();
        Dictionary<string, IcFactValue> facts = RuntimeFacts();
        _ = facts.Remove("reference-base");

        _ = IcFileAssertions.Failure(IcRuleSelector.Select(catalog, "NT51926", FullFlashBinding, facts),
            IcFileErrorCode.NoVariant);
    }

    /// <summary>Verifies runtime single-chip selection excludes the version interval upper bound.</summary>
    [Fact]
    public void VersionAtExclusiveUpperBoundHasNoRuntimeSingleVariant()
    {
        IcRuleCatalog catalog = LoadCatalog();
        Dictionary<string, IcFactValue> facts = RuntimeFacts();
        facts["fields.common-fw-version"] = IcFactValue.String("2.0.0");

        _ = IcFileAssertions.Failure(IcRuleSelector.Select(catalog, "NT51926", FullFlashBinding, facts),
            IcFileErrorCode.NoVariant);
    }

    /// <summary>Verifies runtime single-chip selection rejects versions below the interval lower bound.</summary>
    [Fact]
    public void VersionBelowInclusiveLowerBoundHasNoRuntimeSingleVariant()
    {
        IcRuleCatalog catalog = LoadCatalog();
        Dictionary<string, IcFactValue> facts = RuntimeFacts();
        facts["fields.common-fw-version"] = IcFactValue.String("0.9.9");

        _ = IcFileAssertions.Failure(IcRuleSelector.Select(catalog, "NT51926", FullFlashBinding, facts),
            IcFileErrorCode.NoVariant);
    }

    /// <summary>Verifies runtime single-chip selection rejects a count outside its declared variant.</summary>
    [Fact]
    public void CountOutsideSingleChipVariantHasNoMatch()
    {
        IcRuleCatalog catalog = LoadCatalog();
        Dictionary<string, IcFactValue> facts = RuntimeFacts();
        facts["ic-count"] = IcFactValue.Integer(2);

        _ = IcFileAssertions.Failure(IcRuleSelector.Select(catalog, "NT51926", FullFlashBinding, facts),
            IcFileErrorCode.NoVariant);
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Selection) FullFlash()
    {
        IcRuleCatalog catalog = LoadCatalog();
        return (catalog, Select(catalog, FullFlashBinding, RuntimeFacts()));
    }

    private static IcRuleCatalog LoadCatalog()
    {
        return IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
    }

    private static IcRuleSelection Select(
        IcRuleCatalog catalog, string bindingId, IReadOnlyDictionary<string, IcFactValue> facts)
    {
        return IcFileAssertions.Success(IcRuleSelector.Select(catalog, "NT51926", bindingId, facts));
    }

    private static Dictionary<string, IcFactValue> RuntimeFacts()
    {
        return new Dictionary<string, IcFactValue>(StringComparer.Ordinal)
        {
            ["ic-count"] = IcFactValue.Integer(1),
            ["fields.common-fw-version"] = IcFactValue.String("1.4.1"),
            ["reference-base"] = IcFactValue.Boolean(true),
        };
    }

    private static IcRuleCompileRequest Request(IcRuleSelection selection, ImmutableArray<ExplicitMapping> mappings)
    {
        long length = selection.Layout.Size.Length!.Value;
        string run = selection.Plan.Steps[0].Run!;
        ExternalProcessorProtocolCommand command = new("synthetic-command", ["--synthetic"], [], false);
        ExternalProcessorProtocolPlan protocol = new("synthetic", "work.bin", [command]);
        IcResolvedProcessor processor = new("synthetic-processor", "synthetic-binding", protocol,
            OverlapPolicy.ReplaceExisting);
        return new IcRuleCompileRequest(
            [new IcResolvedInput("reference", "reference-base", length),
             new IcResolvedInput("source-a", "ctrlram-source", 4)],
            mappings,
            ImmutableDictionary<string, IcResolvedProcessor>.Empty.WithComparers(StringComparer.Ordinal)
                .Add(run, processor));
    }

    private static ExplicitMapping NormalMapping(IcRuleSelection selection, ByteRange sourceRange, string id)
    {
        long start = selection.Layout.Regions["normal-ctrlram"].Range.Start;
        return Mapping(id, sourceRange, new ByteRange(start, sourceRange.Length));
    }

    private static ExplicitMapping Mapping(string id, ByteRange sourceRange, ByteRange targetRange, int sequence = 0)
    {
        return new ExplicitMapping(id, sequence, ExplicitMappingOperationKind.ReplaceRange, "source-a", sourceRange,
            CompositionAddressSpaceIds.OutputImage, targetRange, OverlapPolicy.Reject, 1, "Synthetic rule mapping");
    }
}
