// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>One map-bound declaration must cover every selected contract without weakening group comparisons.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Disjoint optional groups or input ids cannot be published by selecting only the largest contract.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MapBoundPublicationRejectsSelectionsWithoutOneCoveringContract(bool grouped)
    {
        (CapabilityRouteIdentity identity, IcPublishedRoute row, IcRuleSelection[] selections, FirmwareFamilyResolutionDefinition family) =
            MapBoundPublicationCase("NT51951", ExperienceIds.AbMerge);
        IcViewContract common = Assert.IsType<IcViewContract>(selections[0].Contract);
        IcViewContract narrow = Assert.IsType<IcViewContract>(selections[1].Contract);
        IcRuleBinding binding = selections[0].Binding with
        {
            Variants = [.. selections[0].Binding.Variants.Select(variant => variant with
            {
                Cases = [.. variant.Cases.Select(item => item with
                {
                    When = new IcWhen([.. item.When.Conditions, new WhenCondition<IcFactValue>.Absent("tp-a-input", new SourceMark(1, 1))]),
                })],
            })],
        };
        IcRuleSelection[] changed =
        [
            selections[0] with
            {
                Binding = binding,
                Facts = selections[0].Facts.Remove("tp-a-input"),
                Contract = common with
                {
                    Inputs = [.. common.Inputs.Where(static input => input.SlotId != "tp-a-input")],
                    Groups = grouped ? common.Groups : narrow.Groups,
                },
            },
            selections[1] with
            {
                Contract = narrow with
                {
                    Groups = grouped
                        ? [.. narrow.Groups, new IcInputGroup(new InputSelectionGroupDefinition("tp-selection", ["tp-a-input"], 0, 1), ["tp-a-input"])]
                        : narrow.Groups,
                },
            },
        ];

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused>(
            products.DynamicSource.ProjectMapBoundPublication(identity, row.Profiles[0], changed, family, products.LoadIcUnitHash(identity.IcId))).Refusal;

        Assert.Equal("Dynamic.MapBound.SelectionBindings", refusal.Fact);
    }
}
