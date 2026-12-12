// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves V2 mapping coverage when a runtime request edits firmware versions.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Unused sources and absent mappings retain the V2 refusal with or without a version edit.</summary>
        [Theory]
        [InlineData(true, true)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        public void StandardVersionMappingCoverageRefusalsMatchV2(bool editVersion, bool includeMapping)
        {
            CapabilityRouteIdentity identity = Comparison.PinnedReferenceIdentity();
            (IcPublishedRoute row, IcRuleSelection selection, IcRuleCompileRequest seed) =
                Comparison.PinnedReferenceRequest(Comparison.Products.DynamicSource, identity);
            CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(Comparison.Products.FindCtrlRamDefinition(identity));
            BuiltInV2Bundle bundle = BuiltInV2BundleRegistry.All[definition.Route.BundleId];
            Assert.True(TryBuildReference(bundle.GetFirmwareFamily(definition.Route.ProfileId, definition.Route.ProfileVersion),
                definition.Map, 0x40000, selection.Facts, out byte[] reference, out string blocker), blocker);
            V2ExplicitMappingInputBinding[] bindings = [.. seed.Inputs.Select(static input =>
                new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length))];
            ExplicitMapping original = seed.Mappings[0];
            ExplicitMapping mapping = new(original.MappingId, original.Sequence, original.OperationKind,
                original.SourceBindingId, original.SourceRange, original.TargetSpaceId, new ByteRange(0x22800, 3),
                original.OverlapPolicy, original.Alignment, original.Reason);
            IcResolvedProcessor processor = Assert.Single(seed.Processors.Values);
            V2RuntimeReferenceReplaceFirmwareVersionEdit? edit = editVersion ? VersionEdit(0x22000) : null;
            FirmwareArtifactPayload[] captures = [new FirmwareArtifactPayload("reference-base", reference)];
            TopologySelection topology = new(1, "single", TopologySelectionSource.Requested, "ic-count");
            V2RuntimeReferenceReplaceCompileRequest valid = new(bindings, [mapping], edit,
                processor.Placement, processor.WriteSections, processor.Protocol);
            V2CompositionPlanCompileResult admitted = bundle.CompileRuntimeReferenceReplace(
                definition.Route.ProfileId, definition.Route.ProfileVersion, identity.IcId, identity.WorkflowId, topology, captures, valid);
            Assert.True(admitted.IsCompiled, string.Join("; ", admitted.Issues.Select(static issue => issue.Message)));
            CompiledComposition expected = Assert.IsType<CompiledComposition>(admitted.CompiledComposition);
            CompiledComposition actual = Comparison.Products.DynamicSource.Compilation.CompileRuntimeReferenceReplace(
                identity, row.Publication.Selections[0], captures, valid, topology).Require();
            Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Plan));
            Assert.Equal(CompiledComposition.FingerprintRulePlan(expected.Plan), CompiledComposition.FingerprintRulePlan(actual.Plan));
            Assert.Empty(NeutralPlanComparison.CompareValidations(expected.V2Details.Provenance.ValidationRequirements,
                actual.V2Details.Provenance.ValidationRequirements));

            V2RuntimeReferenceReplaceCompileRequest request = new(
                includeMapping ? [.. bindings, new V2ExplicitMappingInputBinding("unused-source", "ctrlram-source", 3)] : bindings,
                includeMapping ? [mapping] : [], edit, processor.Placement, processor.WriteSections, processor.Protocol);

            Comparison.AssertCtrlRamRefusalMatchesV2(identity, row.Publication.Selections[0], request, captures,
                "profile.v2.runtime-reference-replace.mapping-invalid");
        }
    }
}
