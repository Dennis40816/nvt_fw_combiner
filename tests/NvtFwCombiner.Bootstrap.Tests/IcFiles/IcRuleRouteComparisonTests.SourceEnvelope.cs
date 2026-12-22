// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises complete source envelopes through both independent declaration paths.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {

    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {

    }

    private (IcRuleCatalog Catalog, IcRuleSelection Rule) EnvelopeSelection(string ic, string layout)
    {
        (IcRuleInventoryRoute _, IcRuleInventorySelection inventory) = InventorySelection(ic, layout);
        IcRuleCatalog catalog = products.Catalog;
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, ic, inventory.Binding, inventory.Facts)).Value;
        return (catalog, rule);
    }
}
