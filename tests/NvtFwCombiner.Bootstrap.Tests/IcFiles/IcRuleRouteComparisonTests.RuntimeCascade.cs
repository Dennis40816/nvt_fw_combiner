// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains live cascade overlap and fixed replacement validation coverage.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>A live runtime stage still exposes an explicitly changed overlap policy.</summary>
        [Theory]
        [InlineData("nt51926-ctrlram-fw141-tp-work-240k-ic-count2-nt51926-ctrlram-replace-fw141-runtime-cascade")]
        [InlineData("nt51926-ctrlram-fw141-full-flash-256k-ctrlram-replace-ic-count2-nt51926-ctrlram-replace-fw141-runtime-cascade")]
        public void RuntimeCascadeDetectsChangedStageOverlap(string layoutId)
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection("NT51926", layoutId);
            IcRuleSelection rule = SelectInventoryRule(Comparison.Products.Catalog, route, seed);
            IcRuleRouteComparisonResult baseline = Comparison.CompareCtrlRam(Comparison.Products.Catalog, Comparison.RouteIdentity(route.RouteId), route, rule);
            Assert.True(baseline.Compared && baseline.Status == "PASS", baseline.Detail);
            IcStep stage = Assert.Single(rule.Plan.Steps);
            Assert.Equal(IcStepKind.Integrity, stage.Kind);
            rule = rule with { Plan = rule.Plan with { Steps = [stage with { Overlap = OverlapPolicy.Reject }] } };

            IcRuleRouteComparisonResult comparison = Comparison.CompareCtrlRam(Comparison.Products.Catalog, Comparison.RouteIdentity(route.RouteId), route, rule);

            Assert.True(comparison.Compared, comparison.Detail);
            Assert.Equal("DIFF", comparison.Status);
            Assert.Contains("overlapPolicy", comparison.Detail, StringComparison.Ordinal);
        }

        /// <summary>A fixed replacement without mappings must check processor overlap with another stage.</summary>
        [Fact]
        public void FixedReplacementWithoutMappingsRejectsOverlapFromAnotherStage()
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection("NT51926",
                "nt51926-ctrlram-fw141-tp-work-240k-ic-count2-nt51926-ctrlram-replace-fw141-runtime-cascade");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            IcStep integrity = Assert.Single(rule.Plan.Steps);
            string run = Assert.IsType<string>(integrity.Run);
            IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[run]);
            LegacyCombinerPostbuildProfile profile = BuiltInPostbuildProfileCatalog.GetProfiles("NT51926")
                .First(static profile => profile.ProcessorId == "nfc.nt51926.ctrlram-postbuild-fw1.4.1");
            LegacyCombinerPostbuildCommandPlan command = profile.ResolvePlan(Assert.Single(profile.PlanSelectors,
                static selector => selector.Kind == LegacyCombinerPostbuildPlanSelectorKind.GenericCascade), 2);
            rule = rule with { Plan = rule.Plan with { UserMappings = [], UsesInputs = [rule.Plan.Initial.Input!], Steps = [integrity with { Overlap = OverlapPolicy.Reject }] } };
            IcRuleCompileRequest request = new(
                [new IcResolvedInput("reference-base", "reference-base", rule.Layout.Size.Length!.Value)], [],
                ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(run,
                    new IcResolvedProcessor(declaration.InvocationId, declaration.ToolId + "-" + declaration.Tool.Version,
                        command.ProtocolPlan, OverlapPolicy.ReplaceExisting)));
            IcCompiledRulePlan baseline = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(IcRuleCompiler.Compile(catalog, rule, request)).Value;
            Assert.Equal(ExperienceIds.CtrlRamReplace, rule.Plan.Kind);
            Assert.Equal(IcInitialKind.Clone, rule.Plan.Initial.Kind);
            Assert.Empty(rule.Plan.UserMappings);
            Assert.Empty(request.Mappings);
            Assert.Empty(Assert.Single(baseline.Plan.OrderedOperations).ExternalProcessorInvocation!.StagedSourceBindings);
            IcAddressedRange write = IcRuleRanges.Resolve(rule.Layout, declaration.MayWrite[0]);
            IcStep unrelated = new(IcStepKind.Copy, "another-stage", new IcWhen([]), OverlapPolicy.Reject, integrity.Mark)
            {
                From = new IcEndpoint.Absolute("reference-base", write.Range, integrity.Mark),
                To = new IcEndpoint.Absolute(write.Space, write.Range, integrity.Mark),
            };
            rule = rule with { Plan = rule.Plan with { Pre = [unrelated] } };

            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(IcRuleCompiler.Compile(catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.InvalidCompilation, error.Code);
            Assert.Contains("overlaps earlier operation", error.Subject ?? string.Empty, StringComparison.Ordinal);
        }
    }
}
