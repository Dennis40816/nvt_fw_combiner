// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Rejects growth of the exact empty unused-alias inventory.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>A new unused alias makes the same inventory assertion fail.</summary>
        [Fact]
        public void NewUnusedAliasFailsContractInventory()
        {
            string[] unused = ["previous-view -> unused-view"];

            _ = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertNoUnusedAliases(unused));
        }
    }

    private static void AssertNoUnusedAliases(string[] unused)
    {
        Assert.Empty(unused);
    }
}
