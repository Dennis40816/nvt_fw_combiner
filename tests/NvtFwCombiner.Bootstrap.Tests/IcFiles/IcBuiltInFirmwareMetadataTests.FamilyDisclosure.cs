// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Route withdrawal removes only route-owned disclosure, retaining explicit provider authority.</summary>
public sealed partial class IcBuiltInFirmwareMetadataTests
{
    /// <summary>All eleven members match V2 when Standard routes are withdrawn from disclosure inputs.</summary>
    [Fact]
    public void WithdrawnStandardFamilyDisclosureMatchesV2()
    {
        (_, _, _, _, CanonicalCapabilityDefinition[] definitions, CanonicalDynamicCapabilityDefinition[] dynamicDefinitions) =
            LoadProductionDisclosures();
        definitions = [.. definitions.Where(static definition => definition.Identity.WorkflowId != ExperienceIds.StandardMerge)];
        dynamicDefinitions = [.. dynamicDefinitions.Where(static definition => definition.Identity.WorkflowId != ExperienceIds.StandardMerge)];
        CanonicalCapabilityDisclosure expected = fixture.V2.CreateCapabilityDisclosure(definitions, dynamicDefinitions).Require();
        IReadOnlyDictionary<string, CapabilityFamilySummary> actual = fixture.Ic.ReadDisclosureFamilies(definitions, dynamicDefinitions).Require();
        string[] icIds = [.. actual.Keys.Order(StringComparer.Ordinal)];

        Assert.Equal(11, icIds.Length);
        Assert.All(icIds, icId => Assert.Equal(expected.GetFamilySummary(icId), actual[icId]));
        Assert.Equal(CapabilityFamilyRelationship.Standalone, actual["NT51917"].Relationship);
        Assert.Equal(CapabilityFamilyRelationship.Standalone, actual["NT51950"].Relationship);
        Assert.Equal(CapabilityFamilyRelationship.PerfectAlias, actual["NT51929"].Relationship);
    }

    /// <summary>Current Standard declarations restore Perfect and Partial scope without promoting Partial aliases.</summary>
    [Fact]
    public void CurrentStandardFamilyScopeMatchesV2()
    {
        (CanonicalCapabilityDisclosure expected, CanonicalCapabilityDisclosure actual, _, _, _, _) =
            LoadProductionDisclosures();
        string[] icIds = [.. fixture.Ic.ReadDisclosureFamilies([], []).Require().Keys.Order(StringComparer.Ordinal)];

        Assert.Equal(11, icIds.Length);
        Assert.All(icIds, icId => Assert.Equal(expected.GetFamilySummary(icId), actual.GetFamilySummary(icId)));
        Assert.Equal(CapabilityFamilyRelationship.PerfectAlias, actual.GetFamilySummary("NT51917").Relationship);
        Assert.Equal(CapabilityFamilyRelationship.PartialAlias, actual.GetFamilySummary("NT51950").Relationship);
    }
}
