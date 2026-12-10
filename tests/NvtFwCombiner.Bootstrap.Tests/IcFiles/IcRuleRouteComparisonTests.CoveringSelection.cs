// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>A covering selection must preserve the meaning of each shared input.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Matching ids cannot hide conflicting roles, artifact classes or bindings; disjoint ids also refuse.</summary>
        [Theory]
        [InlineData("role", false)]
        [InlineData("role", true)]
        [InlineData("artifact-class", false)]
        [InlineData("artifact-class", true)]
        [InlineData("binding-source", false)]
        [InlineData("binding-source", true)]
        [InlineData("binding-space", false)]
        [InlineData("binding-space", true)]
        [InlineData("binding-slot", false)]
        [InlineData("binding-slot", true)]
        [InlineData("binding-instance", false)]
        [InlineData("binding-instance", true)]
        [InlineData("input-id", false)]
        [InlineData("input-id", true)]
        public void MapBoundPublicationRejectsConflictingCoveredInputs(string mutation, bool sameIds)
        {
            (CapabilityRouteIdentity identity, IcPublishedRoute row, IcRuleSelection[] selections, FirmwareFamilyResolutionDefinition family) =
                Comparison.MapBoundPublicationCase("NT51951", ExperienceIds.AbMerge);
            IcRuleSelection narrowSelection = Comparison.WithoutOptionalLdc(selections[0]);
            IcViewContract narrow = Assert.IsType<IcViewContract>((sameIds ? selections[0] : narrowSelection).Contract);
            CompositionInputSlotDefinition input = narrow.Inputs[0];
            IcInputBinding binding = narrow.Bindings[0];
            IcViewContract changed = narrow with
            {
                Inputs = [new CompositionInputSlotDefinition(mutation == "input-id" ? "other-input" : input.SlotId,
                    mutation == "role" ? "other-role" : input.Role,
                    mutation == "artifact-class" ? CompiledInputArtifactClass.Auxiliary : input.ArtifactClass,
                    input.Required, input.Cardinality, input.AcceptedExtensions, input.LengthRequirement, input.Normalization), .. narrow.Inputs.Skip(1)],
                Bindings = [new IcInputBinding(mutation == "binding-source" ? "other-input" : binding.SourceInput,
                    new CompiledInputSpaceBinding(mutation == "binding-space" ? "other-space" : binding.Definition.AddressSpaceId,
                        mutation == "binding-slot" ? "other-input" : binding.Definition.SlotId,
                        mutation == "binding-instance" ? CompiledInputInstancePolicy.PerBinding : binding.Definition.InstancePolicy)), .. narrow.Bindings.Skip(1)],
            };

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused>(
                Comparison.Products.DynamicSource.ProjectMapBoundPublication(identity, row.Profiles[0],
                    [selections[0], narrowSelection with { Contract = changed }], family, Comparison.Products.LoadIcUnitHash(identity.IcId))).Refusal;

            Assert.Equal("Dynamic.MapBound.SelectionBindings", refusal.Fact);
        }
    }
}
