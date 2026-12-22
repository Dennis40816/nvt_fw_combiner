// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares request-owned fill bytes through the existing General Merge pipeline.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Exercises all declared routes with the default and two nonzero fill bytes.</summary>
    public static TheoryData<string, byte> GeneralMergeFillCases()
    {
        TheoryData<string, byte> cases = [];
        foreach (IcRuleInventoryRoute route in IcRuleRouteComparisonFixture.LoadRoutes()
            .Where(static route => route.Workflow == ExperienceIds.GeneralMerge))
        {
            cases.Add(route.RouteId, 0x00);
            cases.Add(route.RouteId, 0xA5);
            cases.Add(route.RouteId, 0xFF);
        }
        Assert.Equal(30, cases.Count);
        return cases;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {

    }
}
