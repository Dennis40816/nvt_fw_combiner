// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Bootstrap.Tests.IcFiles;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Keeps generated AB synthetic oracles outside the canonical Golden census.</summary>
[Trait("Evidence", "SyntheticOracle")]
public sealed class SyntheticAbGoldenCensusTests(ITestOutputHelper output)
{
    /// <summary>Emits compiler-derived AB declaration fingerprints from the complete published catalog.</summary>
    [Fact]
    public void SyntheticLaneEmitsDeclaredAbPlanFingerprints()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcPublishedRoute[] routes = [.. catalog.PublishedRoutes.Where(static route =>
            route.Publication.Axes.WorkflowId == ExperienceIds.AbMerge &&
            route.Publication.Axes.IcId is "NT51950" or "NT51951")];
        Assert.NotEmpty(routes);
        foreach (IcPublishedRoute route in routes)
        {
            for (int index = 0; index < route.Publication.Selections.Length; index++)
            {
                IcCatalogSelectionDeclaration declaration = route.Publication.Selections[index];
                IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(catalog,
                    route.Publication.Axes.IcId, declaration.BindingId, declaration.Facts)).Value;
                ImmutableArray<IcResolvedInput> inputs = [.. selection.Plan.UsesInputs
                    .Where(slot => selection.Layout.Inputs[slot].Required || selection.Facts.ContainsKey(slot))
                    .Select(slot => new IcResolvedInput(slot, slot, slot == "dp-ab-input" ? selection.Layout.Size.Length!.Value
                        : selection.Layout.Inputs[slot].MinimumLength ?? selection.Layout.Inputs[slot].Sizes.DefaultIfEmpty(1).Min()))];
                ImmutableDictionary<string, IcResolvedProcessor> processors = selection.Plan.Steps
                    .Where(static step => step.Kind == IcStepKind.Integrity)
                    .ToImmutableDictionary(static step => step.Run!, step => IcRuleRouteComparisonFixture.ResolveManifestProcessor(
                        (IcExternalInvocation)catalog.Invocations[step.Run!]), StringComparer.Ordinal);
                IcRuleCompileRequest request = new(inputs, [], processors);
                IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                    IcRuleCompiler.Compile(catalog, selection, request)).Value;
                string fingerprint = CompiledComposition.FingerprintRulePlan(compiled.Plan);
                output.WriteLine(FormattableString.Invariant($"AB_PLAN|{route.RouteId}|{index}|{fingerprint}"));
                Assert.Equal(declaration.LayoutId, selection.Layout.Id);
                Assert.Equal(declaration.PlanId, selection.Plan.Id);
            }
        }
    }

    /// <summary>Only declared direct evidence and aliases enter the canonical AB inventory.</summary>
    [Fact]
    public void SyntheticSamplesAreExcludedFromGoldenCensus()
    {
        // Matches the named synthetic origin in SyntheticAbOverlayTests. No fixture
        // or manifest entry is created for those in-memory placement samples.
        const string syntheticOrigin = "synthetic-ldc-ab-placement-and-transport";
        using JsonDocument direct = CanonicalGoldenTestData.LoadDirectWorkflowManifest(ExperienceIds.AbMerge);
        Assert.DoesNotContain(direct.RootElement.GetProperty("cases").EnumerateArray(), static row =>
            row.GetProperty("caseId").GetString() == syntheticOrigin);
        Assert.DoesNotContain(CanonicalGoldenTestData.LoadWorkflowAliases(ExperienceIds.AbMerge),
            static row => row.CaseId == syntheticOrigin);
    }
}
