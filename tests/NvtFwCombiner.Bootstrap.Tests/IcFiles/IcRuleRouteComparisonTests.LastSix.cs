// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Requires equality and typed negative coverage for the six remaining non-finalizer routes.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets the exact six route selections owned by this correction.</summary>
    public static TheoryData<string, string> LastSixCases => new()
    {
        { "NT51919", "nt51919-ab-merge-512k-ab-merge-ic-count1" },
        { "NT51929", "nt51929-ab-merge-512k-ab-merge-ic-count1" },
        { "NT51932", "nt51932-ab-merge-512k-ab-merge-ic-count1" },
        { "NT51926", "nt51926-ctrlram-fw141-tp-work-240k-ic-count2-nt51926-ctrlram-replace-fw141-cascade" },
        { "NT51926", "nt51926-ctrlram-fw141-full-flash-256k-ctrlram-replace-ic-count2-nt51926-ctrlram-replace-fw141-cascade" },
        { "NT51926", "nt51926-general-replace-full-flash-256k" },
    };

    /// <summary>Every corrected route must compare its complete product and IC plan contracts.</summary>
    [Theory]
    [MemberData(nameof(LastSixCases))]
    public void LastSixRouteMatchesProductPlan(string icId, string layoutId)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection(icId, layoutId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();

        IcRuleRouteComparisonResult comparison = CompareSelection(catalog, RouteIdentity(route.RouteId), route, seed);

        Assert.True(comparison.Compared, comparison.Detail);
        Assert.True(comparison.Status == "PASS", comparison.Detail);
    }

    /// <summary>A changed output naming fact produces DIFF on each of the same six compiler paths.</summary>
    [Theory]
    [MemberData(nameof(LastSixCases))]
    public void LastSixRouteDetectsChangedFact(string icId, string layoutId)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection(icId, layoutId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = LastSixRule(catalog, route, seed);
        rule = rule with { Naming = rule.Naming with { Template = rule.Naming.Template + ".changed" } };

        IcRuleRouteComparisonResult comparison = CompareLastSixRule(catalog, route, rule);

        Assert.True(comparison.Compared, comparison.Detail);
        Assert.Equal("DIFF", comparison.Status);
        Assert.Contains("naming", comparison.Detail, StringComparison.Ordinal);
    }

    /// <summary>Removing a required input fact fails closed with the typed MissingFact result on every route.</summary>
    [Theory]
    [MemberData(nameof(LastSixCases))]
    public void LastSixRouteRejectsMissingRequiredInput(string icId, string layoutId)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection(icId, layoutId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = LastSixRule(catalog, route, seed);
        IcRuleCompileRequest request = LastSixRequest(route, rule);
        string slot = rule.Plan.UsesInputs.First(slot => rule.Layout.Inputs[slot].Required);
        request = request with { Inputs = [.. request.Inputs.Where(input => input.SlotId != slot)] };

        IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
            IcRuleCompiler.Compile(catalog, rule, request)).Error;

        Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
        Assert.Equal(slot, error.Subject);
    }

    /// <summary>AB bank transforms retain the declared addend authority rather than matching only its number.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public void AbMergeDetectsChangedAddendAuthority(string icId)
    {
        ArgumentNullException.ThrowIfNull(icId);
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) =
            InventorySelection(icId, icId.ToLowerInvariant() + "-ab-merge-512k-ab-merge-ic-count1");
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = LastSixRule(catalog, route, seed);
        IcStep transform = rule.Plan.Steps.First(static step => step.Kind == IcStepKind.Transform);
        rule = rule with
        {
            Plan = rule.Plan with
            {
                Steps = rule.Plan.Steps.Replace(transform, transform with { AddendSource = ScalarTransformAddendSource.Fixed }),
            },
        };

        IcRuleRouteComparisonResult comparison = CompareLastSixRule(catalog, route, rule);

        Assert.Equal("DIFF", comparison.Status);
        Assert.Contains("scalarTransform.addendSource.kind", comparison.Detail, StringComparison.Ordinal);
    }

    /// <summary>AB bank transforms cannot lose the source fact and silently become a fixed addend.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public void AbMergeRejectsMissingAddendAuthority(string icId)
    {
        ArgumentNullException.ThrowIfNull(icId);
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) =
            InventorySelection(icId, icId.ToLowerInvariant() + "-ab-merge-512k-ab-merge-ic-count1");
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = LastSixRule(catalog, route, seed);
        IcRuleCompileRequest request = LastSixRequest(route, rule);
        IcStep transform = rule.Plan.Steps.First(static step => step.Kind == IcStepKind.Transform);
        rule = rule with { Plan = rule.Plan with { Steps = rule.Plan.Steps.Replace(transform, transform with { AddendSource = null }) } };

        IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
            IcRuleCompiler.Compile(catalog, rule, request)).Error;

        Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
        Assert.Equal("transform.addend-source", error.Subject);
    }

    /// <summary>Fixed-source staging stays in one Reject-overlap processor with five sources and no named artifacts.</summary>
    [Theory]
    [InlineData("nt51926-ctrlram-fw141-tp-work-240k-ic-count2-nt51926-ctrlram-replace-fw141-cascade")]
    [InlineData("nt51926-ctrlram-fw141-full-flash-256k-ctrlram-replace-ic-count2-nt51926-ctrlram-replace-fw141-cascade")]
    public void FixedCascadePreservesProductStaging(string layoutId)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection("NT51926", layoutId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = LastSixRule(catalog, route, seed);

        IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(catalog, rule, LastSixRequest(route, rule))).Value;

        CompositionOperation operation = Assert.Single(compiled.Plan.OrderedOperations);
        Assert.Equal(CompositionOperationKind.RunExternalProcessor, operation.Kind);
        Assert.Equal(OverlapPolicy.Reject, operation.OverlapPolicy);
        Assert.Equal(5, operation.ExternalProcessorInvocation!.StagedSourceBindings.Count);
        Assert.Empty(operation.ExternalProcessorInvocation.StagedArtifactBindings);
    }

    /// <summary>A changed stage overlap policy is a real contract difference even without a preceding write.</summary>
    [Theory]
    [InlineData("nt51926-ctrlram-fw141-tp-work-240k-ic-count2-nt51926-ctrlram-replace-fw141-cascade")]
    [InlineData("nt51926-ctrlram-fw141-full-flash-256k-ctrlram-replace-ic-count2-nt51926-ctrlram-replace-fw141-cascade")]
    public void FixedCascadeDetectsChangedStageOverlap(string layoutId)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection("NT51926", layoutId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = LastSixRule(catalog, route, seed);
        IcStep stage = rule.Plan.Steps[0];
        rule = rule with { Plan = rule.Plan with { Steps = [stage with { Overlap = OverlapPolicy.ReplaceExisting }] } };

        IcRuleRouteComparisonResult comparison = CompareLastSixRule(catalog, route, rule);

        Assert.Equal("DIFF", comparison.Status);
        Assert.Contains("overlapPolicy", comparison.Detail, StringComparison.Ordinal);
    }

    /// <summary>A missing fixed source declaration cannot turn an unused required replacement into a successful plan.</summary>
    [Theory]
    [InlineData("nt51926-ctrlram-fw141-tp-work-240k-ic-count2-nt51926-ctrlram-replace-fw141-cascade")]
    [InlineData("nt51926-ctrlram-fw141-full-flash-256k-ctrlram-replace-ic-count2-nt51926-ctrlram-replace-fw141-cascade")]
    public void FixedCascadeRejectsMissingStagingFact(string layoutId)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection("NT51926", layoutId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = LastSixRule(catalog, route, seed);
        string run = rule.Plan.Steps[0].Run!;
        IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[run]);
        declaration = declaration with { StagedSources = declaration.StagedSources.RemoveAt(0) };
        catalog = catalog with { Invocations = catalog.Invocations.SetItem(run, declaration) };

        IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
            IcRuleCompiler.Compile(catalog, rule, LastSixRequest(route, rule))).Error;

        Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
        Assert.Equal("staged-sources.normal-ctrlram-input", error.Subject);
    }

    /// <summary>A host resolution cannot authorize overlap with a write outside the declared processor stage.</summary>
    [Theory]
    [InlineData("nt51926-ctrlram-fw141-tp-work-240k-ic-count2-nt51926-ctrlram-replace-fw141-cascade")]
    [InlineData("nt51926-ctrlram-fw141-full-flash-256k-ctrlram-replace-ic-count2-nt51926-ctrlram-replace-fw141-cascade")]
    public void FixedCascadeRejectsOverlapFromAnotherStage(string layoutId)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection("NT51926", layoutId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = LastSixRule(catalog, route, seed);
        string run = rule.Plan.Steps[0].Run!;
        IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[run]);
        (IcEndpoint from, IcEndpoint to) = declaration.StagedSources[0];
        IcStep unrelated = new(IcStepKind.Copy, "another-stage", new IcWhen([]), OverlapPolicy.Reject, rule.Plan.Mark)
        {
            From = from,
            To = to,
        };
        rule = rule with { Plan = rule.Plan with { Pre = [unrelated] } };
        IcRuleCompileRequest request = LastSixRequest(route, rule);
        request = request with
        {
            Processors = request.Processors.SetItem(run, request.Processors[run] with { OverlapPolicy = OverlapPolicy.ReplaceExisting }),
        };

        IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
            IcRuleCompiler.Compile(catalog, rule, request)).Error;

        Assert.Equal(IcFileErrorCode.InvalidCompilation, error.Code);
        Assert.Contains("overlaps earlier operation", error.Subject ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>Exact AB DP container acceptance rejects an input one byte beyond the declared size.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public void AbMergeRejectsOversizedDpContainer(string icId)
    {
        ArgumentNullException.ThrowIfNull(icId);
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) =
            InventorySelection(icId, icId.ToLowerInvariant() + "-ab-merge-512k-ab-merge-ic-count1");
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = LastSixRule(catalog, route, seed);
        IcRuleCompileRequest request = LastSixRequest(route, rule);
        IcResolvedInput dp = request.Inputs.First(static input => input.SlotId == "dp-ab-input");
        request = request with { Inputs = request.Inputs.Replace(dp, dp with { Length = dp.Length + 1 }) };

        IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
            IcRuleCompiler.Compile(catalog, rule, request)).Error;

        Assert.Equal(IcFileErrorCode.InvalidField, error.Code);
        Assert.Equal(dp.BindingId, error.Subject);
    }

    /// <summary>The General DP route reports a missing physical authorization fact explicitly.</summary>
    [Fact]
    public void GeneralReplaceRejectsMissingDpFact()
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) =
            InventorySelection("NT51926", "nt51926-general-replace-full-flash-256k");
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = LastSixRule(catalog, route, seed);
        IcRuleCompileRequest request = LastSixRequest(route, rule);
        rule = rule with { Layout = rule.Layout with { Regions = rule.Layout.Regions.Remove("general-replace-full-flash-dp-code") } };

        IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
            IcRuleCompiler.Compile(catalog, rule, request)).Error;

        Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
        Assert.Equal("general-replace-full-flash-dp-code", error.Subject);
    }

    /// <summary>Both compilers refuse header, TP and unmapped targets outside the product's legal DP route.</summary>
    [Theory]
    [InlineData(0x18, nameof(IcFileErrorCode.InvalidCompilation))]
    [InlineData(0x22800, nameof(IcFileErrorCode.InvalidCompilation))]
    [InlineData(0x3C000, nameof(IcFileErrorCode.InvalidField))]
    public void GeneralReplaceCompilersRefuseUnauthorizedMapping(long start, string expectedCode)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) =
            InventorySelection("NT51926", "nt51926-general-replace-full-flash-256k");
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = LastSixRule(catalog, route, seed);
        ExplicitMapping mapping = GeneralMapping(ExplicitMappingOperationKind.ReplaceRange, new ByteRange(start, 2));
        IcRuleCompileRequest request = LastSixRequest(route, rule) with { Mappings = [mapping] };
        GeneralReplaceV2Registration registration = BuiltInV2RegistrationRegistry.GeneralReplaceByIc[route.IcId];

        V2CompositionPlanCompileResult existing = registration.Compile(rule.Layout.Size.Length!.Value,
            [new AddressSpace("source-1", 2, AddressSpaceMutability.Immutable)], [mapping]);
        IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(catalog, rule, request);

        Assert.Null(existing.CompiledComposition);
        Assert.NotEmpty(existing.Issues);
        Assert.Equal(Enum.Parse<IcFileErrorCode>(expectedCode),
            Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(candidate).Error.Code);
    }

    private static IcRuleSelection LastSixRule(IcRuleCatalog catalog, IcRuleInventoryRoute route, IcRuleInventorySelection seed)
    {
        return Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, route.IcId, seed.Binding, seed.Facts)).Value;
    }

    private static IcRuleRouteComparisonResult CompareLastSixRule(IcRuleCatalog catalog, IcRuleInventoryRoute route, IcRuleSelection rule)
    {
        CapabilityRouteIdentity identity = RouteIdentity(route.RouteId);
        return rule.Plan.Kind switch
        {
            ExperienceIds.AbMerge => CompareAbMerge(catalog, identity, rule),
            ExperienceIds.GeneralReplace => CompareGeneral(catalog, route, rule),
            ExperienceIds.CtrlRamReplace => CompareFixedCtrlRam(catalog, identity, route, rule,
                Assert.IsType<IcExternalInvocation>(catalog.Invocations[rule.Plan.Steps[0].Run!]), rule.Plan.Steps[0].Run!),
            _ => throw new InvalidDataException("Selection is outside the six corrected routes."),
        };
    }

    private static IcRuleCompileRequest LastSixRequest(IcRuleInventoryRoute route, IcRuleSelection rule)
    {
        if (rule.Plan.Kind == ExperienceIds.GeneralReplace)
        {
            IcRegion dp = rule.Layout.Regions["general-replace-full-flash-dp-code"];
            return new IcRuleCompileRequest(
                [new IcResolvedInput("reference-image", "reference-base", rule.Layout.Size.Length!.Value),
                 new IcResolvedInput("source-1", "source", 2)],
                [GeneralMapping(ExplicitMappingOperationKind.ReplaceRange, new ByteRange(dp.Range.Start, 2))], []);
        }

        CapabilityRouteIdentity identity = RouteIdentity(route.RouteId);
        CompiledComposition existing = rule.Plan.Kind == ExperienceIds.AbMerge
            ? IcRuleRouteComparisonFixture.CompileAb(identity, rule)
            : CompileFixedCtrlRam(identity, rule, "nt51926-ctrlram-replace-fw141-cascade", "0.7.0");
        ImmutableDictionary<string, IcResolvedProcessor> processors = [];
        if (rule.Plan.Kind == ExperienceIds.CtrlRamReplace)
        {
            CompositionOperation operation = Assert.Single(existing.Plan.OrderedOperations);
            ExternalProcessorInvocation invocation = operation.ExternalProcessorInvocation!;
            LegacyCombinerPostbuildProfile profile = BuiltInPostbuildProfileCatalog.GetProfiles(route.IcId)
                .First(item => item.ProcessorId == invocation.ProcessorId);
            LegacyCombinerPostbuildCommandPlan command = profile.ResolvePlan(profile.PlanSelectors
                .First(static selector => selector.Kind == LegacyCombinerPostbuildPlanSelectorKind.GenericCascade), 2);
            processors = processors.Add(rule.Plan.Steps[0].Run!, new IcResolvedProcessor(invocation.ProcessorId,
                invocation.ToolBindingId, command.ProtocolPlan, operation.OverlapPolicy));
        }

        return new IcRuleCompileRequest([.. existing.Plan.AddressSpaces
            .Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))], [], processors);
    }

    private static CompiledComposition CompileFixedCtrlRam(CapabilityRouteIdentity identity, IcRuleSelection rule,
        string profileId, string profileVersion)
    {
        CtrlRamV2Route route = CtrlRamV2RouteRegistry.All.First(item => item.Key.IcId == identity.IcId &&
            item.Key.Branch == LegacyCombinerPostbuildBranch.Cascade);
        BuiltInV2Bundle bundle = BuiltInV2BundleRegistry.All[route.BundleId];
        FirmwareFamilyResolutionDefinition family = bundle.GetFirmwareFamily(profileId, profileVersion);
        FirmwareImageMap map = family.ImageMaps.First(item => item.MapId == identity.MapVariant);
        if (!TryBuildReference(family, map, checked((int)map.CapacityBytes), rule.Facts, out byte[] reference, out string blocker))
        {
            throw new InvalidDataException(blocker);
        }

        V2CompositionPlanCompileResult result = bundle.Compile(profileId, profileVersion, identity.IcId,
            ExperienceIds.CtrlRamReplace, map.CapacityBytes,
            [new FirmwareArtifactPayload(CompositionAddressSpaceIds.ReferenceBase, reference)]);
        CompiledComposition existing = result.CompiledComposition ?? throw new InvalidDataException(
            "Existing fixed CtrlRAM compiler: " + string.Join(", ", result.Issues.Select(static issue => issue.Code)));
        return existing.V2Details.Provenance.ResolvedMap.ImageMap.MapId == identity.MapVariant
            ? existing : throw new InvalidDataException("Fixed-source compiler selected another canonical map.");
    }
}
