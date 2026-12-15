// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Characterizes complete projected contracts independently of the existing plan comparison verdict.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {

    }

    private sealed record ContractRouteObservation(
        IcRuleInventoryRoute Route, IcRuleInventorySelection Selection, string Detail, IcContractProjectionComparisonResult? Projection)
    {
        internal string RouteId => Route.RouteId;
        internal string Key => IcRuleRouteComparisonFixture.SelectionKey(Route, Selection);
    }
}
