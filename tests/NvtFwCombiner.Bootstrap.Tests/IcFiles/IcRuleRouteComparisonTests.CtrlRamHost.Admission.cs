// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains runtime reference admission across IC publication selection.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs current IC reference-selection proof through the shared fixture.</summary>
    public sealed partial class Group06
    {
        /// <summary>Publication can select the rule again without losing admission of the exact runtime request.</summary>
        [Fact]
        public void CtrlRamRuntimeReferenceSingleAdmissionSurvivesPublishedSelection()
        {
            IcBuiltInFirmwareSource source = Comparison.Products.DynamicSource;
            (IcPublishedRoute row, IcRuleSelection selection, IcRuleCompileRequest seed) =
                PinnedReferenceRequest(source, Comparison.PinnedReferenceIdentity());
            V2RuntimeReferenceReplaceCompileRequest request = new(
                seed.Inputs.Select(static input => new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)),
                seed.Mappings, processorProtocolPlan: Assert.Single(seed.Processors.Values).Protocol);
            IcRuntimeReferenceInputs inputs = IcDocument.Value(IcRuntimeReferenceInputs.Admit(selection, request));
            IcRuleSelection published = IcDocument.Value(IcRuleSelector.SelectPublished(
                source.Catalog.Require(), row, Assert.Single(row.Publication.Selections), []));
            IcRuleCompileRequest projected = new(inputs.Inputs, inputs.Mappings, seed.Processors) { PreparedReference = inputs };

            Assert.Same(request, inputs.Request);
            Assert.True(inputs.Matches(published, projected));

            IcTreeSourceIdentity tree = source.Capture.Capture!.Identity;
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            (IcCompiledRulePlan plan, IcPublishedPlanBinding binding) = IcDocument.Value(IcPublishedPlanBinding.Admit(
                row, declaration, source.Catalog.Require(), tree,
                new IcRuntimePlanAuthority(IcRuntimePlanKind.Reference, tree.TreeDigest, row.RouteId), projected));

            Assert.Equal(CompiledComposition.FingerprintRulePlan(plan.Plan), binding.PlanFingerprint);
            Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch,
                Assert.IsType<IcPublishedPlanRefusal>(IcPublishedPlanBinding.Admit(row, declaration, plan.Plan).Refusal).Kind);
        }
    }
}
