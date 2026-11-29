// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

// Reuse IcRuleRouteComparisonFixture's source loader; extend only the xUnit
// lifetime of its immutable snapshots, without a second loader or normalizer.
/// <summary>Shares one immutable source snapshot across the layout comparison cases.</summary>
public sealed class IcMetadataComparisonFixture
{
    /// <summary>Loads each catalog and product family once without executing firmware.</summary>
    public IcMetadataComparisonFixture()
    {
        Catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        Families = IcMetadataComparisonInventory.Rows().Select(static row => row.Family).Distinct(StringComparer.Ordinal)
            .ToImmutableDictionary(static path => path, IcMetadataProjectionComparisonTests.LoadFamily, StringComparer.Ordinal);
    }

    internal IcRuleCatalog Catalog { get; }

    internal ImmutableDictionary<string, FirmwareFamilyResolutionDefinition> Families { get; }
}
