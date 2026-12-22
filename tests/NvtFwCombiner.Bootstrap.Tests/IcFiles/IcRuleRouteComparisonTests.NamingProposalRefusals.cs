// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains the original formal naming inputs that V2 itself refuses during execution.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets every successful formal naming route, retaining the FW1x single witness as a refusal below.</summary>
    public static TheoryData<string> NamingProposalFormalSuccessRoutes =>
        [.. CanonicalFormalRouteRuntimeFixtureCatalog.Create()
            .Where(static fixture => !G5HasV2WriteRangeRefusal(fixture)).Select(static fixture => fixture.RouteId)];

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {

    }

}
