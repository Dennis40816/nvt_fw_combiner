// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class IcRuleRouteComparisonFixture
{
    // IC identities and overlap are declaration facts. The host supplies only
    // its resolved protocol, dynamic placement policy and diagnostic sections.
    // Output assertions are not supplied by this authoring request.
    internal static IcResolvedProcessor ResolveDeclaredProcessor(IcExternalInvocation declaration, IcStep integrity,
        ExternalProcessorProtocolPlan protocol, NvtFwCombiner.Profiles.V2.V2RuntimeReferenceReplacePostbuildPolicy? placement = null,
        IReadOnlyList<ExternalProcessorWriteRangeSection>? hostSections = null)
    {
        string version = declaration.Tool.Version ?? throw new InvalidDataException("IC tool version is missing.");
        OverlapPolicy overlap = integrity.Overlap ?? throw new InvalidDataException("IC processor overlap policy is missing.");
        return new IcResolvedProcessor(declaration.InvocationId, declaration.ToolId + "-" + version, protocol, overlap, placement)
        {
            WriteSections = hostSections is null ? [] : [.. hostSections],
        };
    }

    internal static ImmutableArray<PlanDifference> CompareBeforeProcessorNarrowing(
        CompiledComposition product, CompositionProfileDefinition profile, IcRuleSelection rule, IcExternalInvocation declaration)
    {
        LegacyCombinerProfileProcessorStage stage = Assert.Single(profile.ProcessorStages.OfType<LegacyCombinerProfileProcessorStage>());
        CompositionOperation productOperation = Assert.Single(product.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        IReadOnlyList<CompiledResolvedPhysicalView> views = product.V2Details.RegionAccessContract.ResolvedViews;
        // These ranges are the compiler's resolved product views, before the
        // shared narrower subtracts CtrlRAM ranges. No IC geometry enters them.
        ExternalProcessorInvocation expected = new(stage.InvocationProfileId, stage.ToolBindingId,
            stage.AllowedReadViewIds.Select(id => Assert.Single(views, view => view.ViewId == id).Range),
            stage.AllowedWriteViewIds.Select(id => Assert.Single(views, view => view.ViewId == id).Range));
        IcAddressedRange target = IcRuleRanges.Resolve(rule.Layout, declaration.Stage);
        IcEndpoint[] writes = declaration.Placement is { } placement ? [.. declaration.MayWrite, placement.Within] : [.. declaration.MayWrite];
        ExternalProcessorInvocation actual = new(declaration.InvocationId, declaration.ToolId + "-" + declaration.Tool.Version,
            declaration.MayRead.Select(Resolve), writes.Select(Resolve));
        CompositionOperation expectedOperation = CompositionOperation.RunExternalProcessor("product-declared", 0,
            productOperation.TargetSpaceId, productOperation.TargetRange, expected, productOperation.OverlapPolicy, "Product authority before narrowing");
        IcStep integrity = Assert.Single(rule.Plan.Pre.Concat(rule.Plan.Steps).Concat(rule.Plan.Post),
            step => step.Kind == IcStepKind.Integrity && step.Run == declaration.Id && IcRuleSelector.Matches(step.When, rule.Facts, step.Mark));
        CompositionOperation actualOperation = CompositionOperation.RunExternalProcessor("ic-declared", 0,
            target.Space, target.Range, actual, integrity.Overlap ?? throw new InvalidDataException("Missing IC overlap policy."), "IC authority before narrowing");
        return [.. NeutralPlanComparison.Compare(NeutralPlanComparison.Project([expectedOperation]), NeutralPlanComparison.Project([actualOperation]))
            .Select(static difference => difference with { Path = "beforeNarrowing." + difference.Path })];

        ByteRange Resolve(IcEndpoint endpoint)
        {
            IcAddressedRange range = IcRuleRanges.Resolve(rule.Layout, endpoint);
            return range.Space == target.Space ? range.Range : throw new InvalidDataException("IC processor authority crosses address spaces.");
        }
    }
}
