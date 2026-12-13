// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares concrete runtime binding and source-range boundaries against V2.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Oversized sources and escaped source mappings preserve every V2 issue at both IC boundaries.</summary>
        [Theory]
        [InlineData(2147483648L, 3)]
        [InlineData(3L, 4)]
        public void RuntimeReferenceRangeRefusalMatchesCompleteV2Issues(long sourceLength, int mappingLength)
        {
            (V2CompositionPlanCompileResult expected, BuiltInFirmwareSourceResult<CompiledComposition> actual,
                IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> binding) =
                Comparison.CompileReferenceRangeBoundary(sourceLength, mappingLength);

            Assert.False(expected.IsCompiled);
            Assert.NotEmpty(expected.Issues);
            IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(binding).Error;
            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual).Refusal;
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, error.CompilationIssues, "Binding.Issues"));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, refusal.CompilationIssues, "Source.Issues"));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.GetIssues(), "Public.Issues"));
        }

        /// <summary>The nearest legal source length and exact source endpoint retain the complete V2 plan.</summary>
        [Theory]
        [InlineData(2147483647L, 3, false)]
        [InlineData(3L, 3, false)]
        [InlineData(2147483647L, 3, true)]
        [InlineData(3L, 3, true)]
        public void RuntimeReferenceRangeBoundaryMatchesV2Plan(long sourceLength, int mappingLength, bool cascade)
        {
            (V2CompositionPlanCompileResult expected, BuiltInFirmwareSourceResult<CompiledComposition> actual,
                IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> binding) =
                Comparison.CompileReferenceRangeBoundary(sourceLength, mappingLength, cascade: cascade);

            Assert.Empty(expected.Issues);
            CompiledComposition v2 = Assert.IsType<CompiledComposition>(expected.CompiledComposition);
            (IcCompiledRulePlan plan, IcPublishedPlanBinding admitted) =
                Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success>(binding).Value;
            Assert.Equal(IcPublishedPlanBindingKind.Runtime, admitted.Kind);
            Assert.Empty(NeutralPlanComparison.Compare(v2.Plan, plan.Plan));
            Assert.Empty(NeutralPlanComparison.Compare(v2.Plan, actual.Require().Plan));
            Assert.Equal(CompiledComposition.FingerprintRulePlan(v2.Plan), admitted.PlanFingerprint);
        }
    }

    private (V2CompositionPlanCompileResult V2, BuiltInFirmwareSourceResult<CompiledComposition> Ic,
        IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> Binding) CompileReferenceRangeBoundary(
        long sourceLength, int mappingLength, Func<IcRuleCompileRequest, IcRuleCompileRequest>? mutate = null, bool cascade = false)
    {
        return CompileReferenceAdmissionBoundary(seed =>
        {
            IcRuleCompileRequest request = seed with
            {
                Inputs = [.. seed.Inputs.Select(input => input.BindingId == "ctrlram-source-1" ? input with { Length = sourceLength } : input)],
                Mappings = [new ExplicitMapping(seed.Mappings[0].MappingId, seed.Mappings[0].Sequence,
                    seed.Mappings[0].OperationKind, seed.Mappings[0].SourceBindingId, new ByteRange(0, mappingLength),
                    seed.Mappings[0].TargetSpaceId, new ByteRange(seed.Mappings[0].TargetRange.Start, mappingLength),
                    seed.Mappings[0].OverlapPolicy, seed.Mappings[0].Alignment, seed.Mappings[0].Reason)],
            };
            return mutate is null ? request : mutate(request);
        }, cascade);
    }

    private (V2CompositionPlanCompileResult V2, BuiltInFirmwareSourceResult<CompiledComposition> Ic,
        IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> Binding) CompileReferenceAdmissionBoundary(
        Func<IcRuleCompileRequest, IcRuleCompileRequest> change, bool cascade = false, CapabilityRouteIdentity? route = null)
    {
        CapabilityRouteIdentity single = PinnedReferenceIdentity();
        CapabilityRouteIdentity identity = route ?? (cascade ? products.Policy.Routes.First(row => row.Identity.IcId == single.IcId &&
            row.Identity.WorkflowId == single.WorkflowId && row.Identity.MapVariant == single.MapVariant &&
            row.Identity.IcCountVariant == "2-plus-ic").Identity : single);
        IcBuiltInFirmwareSource source = RuntimePinnedSource(identity,
            products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
        (IcPublishedRoute row, IcRuleSelection selection, IcRuleCompileRequest seed) = PinnedReferenceRequest(source, identity);
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        IcRuleCompileRequest request = change(seed);
        CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(products.FindCtrlRamDefinition(identity));
        BuiltInV2Bundle bundle = BuiltInV2BundleRegistry.All[definition.Route.BundleId];
        Assert.True(TryBuildReference(bundle.GetFirmwareFamily(definition.Route.ProfileId, definition.Route.ProfileVersion),
            definition.Map, checked((int)seed.Inputs[0].Length), selection.Facts, out byte[] bytes, out string blocker), blocker);
        FirmwareArtifactPayload reference = new("reference-base", bytes);
        TopologySelection topology = new(checked((int)IcRuleSelector.ParseInteger(selection.Facts["ic-count"])),
            cascade ? "cascade_2to8" : "single", TopologySelectionSource.Requested, "ic-count");
        IcResolvedProcessor processor = Assert.Single(request.Processors.Values);
        V2RuntimeReferenceReplaceCompileRequest replace = new(
            request.Inputs.Select(static input => input is null ? null! : new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)),
            request.Mappings, request.FirmwareVersionEdit, postbuildPolicy: processor.Placement,
            postbuildWriteRangeSections: processor.WriteSections, processorProtocolPlan: processor.Protocol);
        V2CompositionPlanCompileResult v2 = bundle.CompileRuntimeReferenceReplace(definition.Route.ProfileId, definition.Route.ProfileVersion,
            identity.IcId, identity.WorkflowId, topology, [reference], replace);
        BuiltInFirmwareSourceResult<CompiledComposition> ic = source.Compilation.CompileRuntimeReferenceReplace(identity, declaration, [reference], replace, topology);
        V2CompositionPlanCompileResult baseline = bundle.CompileRuntimeReferenceReplace(definition.Route.ProfileId, definition.Route.ProfileVersion,
            identity.IcId, identity.WorkflowId, topology, [reference], new V2RuntimeReferenceReplaceCompileRequest(
                seed.Inputs.Select(static input => new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)),
                seed.Mappings, processorProtocolPlan: processor.Protocol));
        request = request with { FirmwareVersionMap = Assert.IsType<CompiledComposition>(baseline.CompiledComposition).V2Details.Provenance.ResolvedMap };
        IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> binding = IcPublishedPlanBinding.Admit(
            row, declaration, source.Catalog.Require(), source.Capture.Capture!.Identity, source.ReadRuntimeAuthority(identity).Require(), request);
        return (v2, ic, binding);
    }
}
