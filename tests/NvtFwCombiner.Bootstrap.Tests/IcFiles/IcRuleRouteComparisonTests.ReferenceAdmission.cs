// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Closes runtime Reference admission gaps against the independent V2 source.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Each illegal request refuses in both sources while its nearest legal request retains the plan.</summary>
        [Theory]
        [InlineData(0, "NT51926", "nt51926-ctrlram-fw200-full-flash-256k", "profile.v2.runtime-reference-replace.processor-order-invalid")]
        [InlineData(1, "NT51926", "nt51926-ctrlram-fw200-full-flash-256k", "profile.v2.runtime-reference-replace.mapping-invalid")]
        [InlineData(2, "NT51950", "nt51950-ctrlram-fw200-single-full-flash", "profile.v2.compile.map-selection-invalid")]
        [InlineData(3, "NT51950", "nt51950-ctrlram-fw200-single-full-flash", "profile.v2.compile.map-selection-invalid")]
        public void RuntimeReferenceAdmissionRefusalsMatchV2(int gap, string ic, string map, string code)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(map);
            ArgumentNullException.ThrowIfNull(code);
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(candidate => candidate.Identity.IcId == ic &&
                candidate.Identity.WorkflowId == ExperienceIds.CtrlRamReplace && candidate.Identity.IcCountVariant == "1-ic" && candidate.Identity.MapVariant == map).Identity;
            (IcPublishedRoute row, IcRuleSelection selection, IcRuleCompileRequest seed) = Comparison.PinnedReferenceRequest(Comparison.Products.DynamicSource, identity);
            IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
            CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(Comparison.Products.FindCtrlRamDefinition(identity));
            BuiltInV2Bundle bundle = BuiltInV2BundleRegistry.All[definition.Route.BundleId];
            Assert.True(TryBuildReference(bundle.GetFirmwareFamily(definition.Route.ProfileId, definition.Route.ProfileVersion),
                definition.Map, 0x40000, selection.Facts, out byte[] bytes, out string blocker), blocker);
            FirmwareArtifactPayload[] captures = [new FirmwareArtifactPayload("reference-base", bytes)];
            TopologySelection topology = new(1, "single", TopologySelectionSource.Requested, "ic-count");
            IcStep integrity = Assert.Single(selection.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
            IcExternalInvocation invocation = Assert.IsType<IcExternalInvocation>(Comparison.Products.Catalog.Invocations[Assert.Single(seed.Processors.Keys)]);
            LegacyCombinerPostbuildCommandPlan command = BuiltInPostbuildProfileCatalog.GetProfiles(ic)
                .First(profile => profile.ProcessorId == definition.Route.Key.PostbuildProcessorId).ResolvePlan(definition.Selector, 1);
            CtrlRamComparisonCase comparison = new(Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(),
                item => item.RouteId == identity.RouteId), selection, definition, invocation, integrity, command, captures[0]);
            V2RuntimeReferenceReplaceCompileRequest template = CreateCtrlRamComparisonRequest(comparison, false, 0);
            V2RuntimeReferenceReplaceCompileRequest valid = Request(gap == 0 ? int.MaxValue - 1 : 1, false, null);
            V2RuntimeReferenceReplaceCompileRequest invalid = Request(gap == 0 ? int.MaxValue : 1, gap is 1 or 3,
                gap >= 2 ? ProductReferenceEnvelope(ic, 0x40000) : null);

            V2CompositionPlanCompileResult rejected = CompileV2(invalid);
            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
                Comparison.Products.DynamicSource.Compilation.CompileRuntimeReferenceReplace(identity, declaration, captures, invalid, topology)).Refusal;
            Assert.False(rejected.IsCompiled);
            Assert.Equal(code, Assert.Single(rejected.Issues).Code);
            Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, refusal.Kind);
            Assert.Equal(code, refusal.Fact);
            Assert.Equal(code, Assert.IsType<IcFileError>(refusal.IcError).Subject);
            Assert.Equivalent(Assert.Single(rejected.Issues), Assert.Single(refusal.CompilationIssues), strict: true);
            CompiledComposition expected = Assert.IsType<CompiledComposition>(CompileV2(valid).CompiledComposition);
            CompiledComposition actual = Comparison.Products.DynamicSource.Compilation.CompileRuntimeReferenceReplace(identity, declaration, captures, valid, topology).Require();
            Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Plan));
            Assert.Equal(CompiledComposition.FingerprintRulePlan(expected.Plan), CompiledComposition.FingerprintRulePlan(actual.Plan));

            V2CompositionPlanCompileResult CompileV2(V2RuntimeReferenceReplaceCompileRequest request)
            {
                return bundle.CompileRuntimeReferenceReplace(definition.Route.ProfileId, definition.Route.ProfileVersion,
                    ic, ExperienceIds.CtrlRamReplace, topology, captures, request);
            }

            V2RuntimeReferenceReplaceCompileRequest Request(int sequence, bool unusedSource, V2RuntimeReferenceReplaceSourceEnvelope? envelope)
            {
                ExplicitMapping original = seed.Mappings[0];
                V2ExplicitMappingInputBinding[] bindings = [.. seed.Inputs.Select(static input =>
                    new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length))];
                return new V2RuntimeReferenceReplaceCompileRequest(
                    unusedSource ? [.. bindings, new V2ExplicitMappingInputBinding("ctrlram-source-2", "ctrlram-source", 3)] : bindings,
                    [new ExplicitMapping(original.MappingId, sequence, original.OperationKind, original.SourceBindingId,
                        original.SourceRange, original.TargetSpaceId, new ByteRange(gap >= 2 ? 0x25610 : 0x22800, 3),
                        original.OverlapPolicy, original.Alignment, original.Reason)],
                    postbuildPolicy: template.PostbuildPolicy, postbuildWriteRangeSections: template.PostbuildWriteRangeSections,
                    processorProtocolPlan: template.ProcessorProtocolPlan, sourceEnvelope: envelope);
            }
        }
    }
}
