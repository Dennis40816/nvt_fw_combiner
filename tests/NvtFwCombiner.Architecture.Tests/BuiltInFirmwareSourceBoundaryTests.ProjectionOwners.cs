// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Retired adapter copies cannot replace the shared profile projection owners.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    /// <summary>Alias projection and canonical region rebinding stay outside their retired copy locations.</summary>
    [Fact]
    public void RetiredProjectionOwnersAreAbsent()
    {
        Assert.False(ContainsRetiredProjectionOwner(ReadBootstrapTestSources(), ReadInfrastructureCompositionSources()));
    }

    /// <summary>The guard detects either retired implementation and accepts unrelated source text.</summary>
    [Theory]
    [InlineData("class IcProjectionIdentityMap(", "", true)]
    [InlineData("", "RetainStaticRegions(", true)]
    [InlineData("class UnrelatedTest", "UnrelatedMethod(", false)]
    public void RetiredProjectionOwnerGuardDetectsEitherCopy(string tests, string infrastructure, bool expected)
    {
        ArgumentNullException.ThrowIfNull(tests);
        ArgumentNullException.ThrowIfNull(infrastructure);
        Assert.Equal(expected, ContainsRetiredProjectionOwner(tests, infrastructure));
    }

    private static bool ContainsRetiredProjectionOwner(string tests, string infrastructure)
    {
        return tests.Contains("class IcProjectionIdentityMap(", StringComparison.Ordinal) ||
            infrastructure.Contains("RetainStaticRegions(", StringComparison.Ordinal);
    }
}
