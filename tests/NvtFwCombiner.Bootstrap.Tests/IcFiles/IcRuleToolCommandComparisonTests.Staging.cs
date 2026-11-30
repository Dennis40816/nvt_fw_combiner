// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Guards product-owned cascade staging independently of optional artifact identifiers.</summary>
public sealed partial class IcRuleToolCommandComparisonTests
{
    /// <summary>Every supported cascade count on the seven affected product routes.</summary>
    public static TheoryData<string, string, int> CascadeCounts => CreateCascadeCounts();

    /// <summary>A rule may pass only artifacts required by the product's typed protocol source kind.</summary>
    [Theory]
    [MemberData(nameof(CascadeCounts))]
    public void RulePlanDoesNotPassArtifactsForFirmwareProjectedStagedFiles(string ic, string binding, int count)
    {
        (IcRuleCatalog catalog, IcRuleSelection rule, IcExternalInvocation declaration,
            LegacyCombinerPostbuildCommandPlan command) = ResolveCascade(ic, binding, count);
        IcRegion normal = rule.Layout.Regions["normal-ctrlram"];
        ExplicitMapping mapping = new("map-normal", 0, ExplicitMappingOperationKind.ReplaceRange,
            "source", new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage,
            new ByteRange(normal.Range.Start, 2), OverlapPolicy.Reject, 1, "Synthetic normal prefix");
        V2RuntimeReferenceReplacePostbuildPolicy? placement =
            IcRuleRouteComparisonFixture.CreatePlacementPolicy(declaration, command.Profile, count);
        IcResolvedProcessor processor = new(command.Profile.ProcessorId, command.Profile.ToolBindingId,
            command.ProtocolPlan, OverlapPolicy.ReplaceExisting, placement);
        IcStep step = Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        IcRuleCompileRequest request = new(
            [new IcResolvedInput("reference-base", "reference-base", rule.Layout.Size.Length!.Value),
             new IcResolvedInput("source", "ctrlram-source", 2)], [mapping],
            ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(step.Run!, processor));

        IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(catalog, rule, request)).Value;

        // profiles/built-in/*-ctrlram-replace-candidate/profiles/*-cascade.json
        // declares stagedArtifactBindings: [] for each of these five product profiles.
        // GetStagedFileBlocks includes StagedFile for firmware projection; its optional
        // artifact ID is not a requirement. Only SourceKind.StagedArtifact requires bytes.
        // V2CompositionPlanCompiler.RuntimeReferenceReplace creates one reference initializer.
        string[] requiredArtifactIds = [.. command.ProtocolPlan.Commands.SelectMany(static item => item.Blocks)
            .Where(static block => block.SourceKind == ExternalProcessorProtocolBlockSourceKind.StagedArtifact)
            .Select(static block => block.StagedArtifactId!).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        CompositionOperation external = Assert.Single(compiled.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        Assert.Equal(requiredArtifactIds, external.ExternalProcessorInvocation!.StagedArtifactBindings
            .Select(static artifact => artifact.ArtifactId).Order(StringComparer.Ordinal));
        Assert.Empty(requiredArtifactIds);
        _ = Assert.Single(compiled.Plan.Initializations);
        Assert.DoesNotContain(compiled.Plan.AddressSpaces,
            static space => space.AddressSpaceId == "postbuild-diffdlm");
        Assert.Equal<CompositionOperationKind>(
            [CompositionOperationKind.ReplaceRange, CompositionOperationKind.RunExternalProcessor],
            compiled.Plan.OrderedOperations.Select(static operation => operation.Kind));
    }

    private static TheoryData<string, string, int> CreateCascadeCounts()
    {
        (string Ic, string Binding, int MaximumCount)[] bindings =
        [
            ("NT51919", "nt51919-ctrlram-replace-fw1x-cascade@nt51929-ctrlram-fw1x-cascade-full-flash", 8),
            ("NT51929", "nt51929-ctrlram-replace-fw1x-cascade@nt51929-ctrlram-fw1x-cascade-full-flash", 8),
            ("NT51932", "nt51932-ctrlram-replace-fw200-cascade@nt51932-ctrlram-fw200-cascade-full-flash", 8),
            ("NT51950", "nt51950-ctrlram-replace-fw1x-cascade@nt51950-ctrlram-fw1x-cascade-full-flash", 2),
            ("NT51950", "nt51950-ctrlram-replace-fw1x-cascade@nt51950-ctrlram-fw1x-cascade-tp-work", 2),
            ("NT51951", "nt51951-ctrlram-replace-fw1x-cascade@nt51951-ctrlram-fw1x-cascade-full-flash", 2),
            ("NT51951", "nt51951-ctrlram-replace-fw1x-cascade@nt51951-ctrlram-fw1x-cascade-tp-work", 2),
        ];
        TheoryData<string, string, int> cases = [];
        foreach ((string ic, string binding, int maximumCount) in bindings)
        {
            for (int count = 2; count <= maximumCount; count++)
            {
                cases.Add(ic, binding, count);
            }
        }

        return cases;
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Rule, IcExternalInvocation Declaration,
        LegacyCombinerPostbuildCommandPlan Command) ResolveCascade(string ic, string binding, int count)
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleInventorySelection seed = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes()
            .SelectMany(static route => route.Selections), seed => seed.Binding == binding);
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            catalog, ic, binding, seed.Facts.SetItem("ic-count", IcFactValue.Integer(count)))).Value;
        IcStep step = Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[step.Run!]);
        LegacyCombinerPostbuildProfile profile = Assert.Single(BuiltInPostbuildProfileCatalog.GetProfiles(ic),
            profile => profile.ProcessorId == declaration.InvocationId);
        LegacyCombinerPostbuildPlanSelector selector = Assert.Single(profile.PlanSelectors,
            selector => selector.MatchesReportedChipCount(count));
        return (catalog, rule, declaration, profile.ResolvePlan(selector, count));
    }
}
