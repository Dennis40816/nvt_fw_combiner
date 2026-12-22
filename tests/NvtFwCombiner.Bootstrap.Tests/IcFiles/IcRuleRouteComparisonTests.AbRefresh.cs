// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Refresh uses current declarations without retaining stale AB execution authority.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>An available route still refuses an undeclared topology token as an invalid argument.</summary>
        [Fact]
        public async Task AbRefreshRejectsUndeclaredTopologyTokenAsync()
        {
            CompositionHostServices host = await Comparison.CreateCtrlRamHostAsync();

            ArgumentException error = Assert.Throws<ArgumentException>(() => host.AbMergeAuthoring.GetAuthoringSnapshot(
                "NT51950", "undeclared", [], new Dictionary<string, FileStamp>(StringComparer.Ordinal),
                new AuthoringRevision(1), dpMode: AbMergeDpMode.Dummy));

            Assert.Equal("token", error.ParamName);
        }

    }
}
