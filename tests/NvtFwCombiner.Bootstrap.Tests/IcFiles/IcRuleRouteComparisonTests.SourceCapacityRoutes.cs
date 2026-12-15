// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares complete runtime requests at the public capacity admission boundary.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>A short reference with a valid replacement and mapping retains the entire V2 route refusal.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-ctrlram-fw1x-cascade-full-flash", 0x3FFFF)]
        [InlineData("NT51950", "nt51950-ctrlram-fw200-single-full-flash", 0x3FFFF)]
        [InlineData("NT51951", "nt51951-ctrlram-fw1x-cascade-full-flash", 0x7FFFF)]
        [InlineData("NT51951", "nt51951-ctrlram-fw200-single-full-flash", 0x7FFFF)]
        [InlineData("NT51951", "nt51951-ctrlram-fw1x-cascade-full-flash", 0x40000)]
        public void CtrlRamShortReferenceCompletePublicRouteRetainsV2CapacityRefusal(string ic, string map, int length)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(map);
            CapabilityRouteIdentity identity = Assert.Single(Comparison.Products.Policy.Routes, item =>
                item.Identity.IcId == ic && item.Identity.WorkflowId == ExperienceIds.CtrlRamReplace &&
                item.Identity.MapVariant == map).Identity;
            (IcPublishedRoute row, IcRuleSelection selection, IcRuleCompileRequest seed) = Comparison.PinnedReferenceRequest(Comparison.Products.DynamicSource, identity);
            CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(Comparison.Products.FindCtrlRamDefinition(identity));
            TopologySelection topology = new(checked((int)IcRuleSelector.ParseInteger(selection.Facts["ic-count"])),
                identity.IcCountVariant, TopologySelectionSource.Requested, "ic-count");
            FirmwareArtifactPayload reference = new("reference-base", new byte[length]);
            IcResolvedProcessor processor = Assert.Single(seed.Processors.Values);
            V2RuntimeReferenceReplaceCompileRequest request = new(seed.Inputs.Select(input =>
                new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId,
                    input.SlotId == "reference-base" ? length : input.Length)), seed.Mappings,
                postbuildPolicy: processor.Placement, postbuildWriteRangeSections: processor.WriteSections,
                processorProtocolPlan: processor.Protocol);

            V2CompositionPlanCompileResult expected = BuiltInV2BundleRegistry.All[definition.Route.BundleId]
                .CompileRuntimeReferenceReplace(definition.Route.ProfileId, definition.Route.ProfileVersion,
                    ic, ExperienceIds.CtrlRamReplace, topology, [reference], request);
            BuiltInFirmwareSourceResult<CompiledComposition> actual = Comparison.Products.DynamicSource.Compilation.CompileRuntimeReferenceReplace(
                identity, row.Publication.Selections[0], [reference], request, topology);

            Assert.NotEmpty(request.Mappings);
            Assert.Contains(request.Bindings, static binding => binding.SlotId == "ctrlram-source");
            Assert.False(expected.IsCompiled);
            Assert.Null(expected.CompiledComposition);
            Assert.Equal("profile.v2.compile.map-selection-invalid", Assert.Single(expected.Issues).Code);
            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual).Refusal;
            Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, refusal.Kind);
            Assert.Equal(expected.Issues[0].Code, refusal.Fact);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, refusal.CompilationIssues, "Capacity.Issues"));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.GetIssues(), "Public.Issues"));
        }
    }
}
