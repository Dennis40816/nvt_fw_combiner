// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Per-IC floors are admitted once with the IC source facts.</summary>
public sealed class IcMinimumCommonFwTests
{
    /// <summary>The declared-value table covers every IC identity, including aliases.</summary>
    [Fact]
    public void DeclaredFloorTableCoversEveryIc()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));

        Assert.Equal(["NT51917", "NT51919", "NT51923", "NT51925", "NT51926", "NT51927",
            "NT51928", "NT51929", "NT51932", "NT51950", "NT51951"],
            catalog.Ics.Values.SelectMany(static facts => facts.IcIds).Order(StringComparer.Ordinal));
    }

    /// <summary>Every declared IC retains either its explicit floor or the ADR 0031 default.</summary>
    [Theory]
    [InlineData("NT51917", "1.0.0")]
    [InlineData("NT51919", "2.0.0")]
    [InlineData("NT51923", "1.0.0")]
    [InlineData("NT51925", "1.0.0")]
    [InlineData("NT51926", "1.0.0")]
    [InlineData("NT51927", "1.0.0")]
    [InlineData("NT51928", "1.0.0")]
    [InlineData("NT51929", "2.0.0")]
    [InlineData("NT51932", "2.0.0")]
    [InlineData("NT51950", "2.0.0")]
    [InlineData("NT51951", "2.0.0")]
    public void DeclaredFloorOrGlobalDefaultIsLoaded(string icId, string expected)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(expected);

        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcFacts facts = Assert.Single(catalog.Ics.Values, item => item.IcIds.Contains(icId, StringComparer.Ordinal));

        Assert.Equal(expected, facts.GetMinimumCommonFwVersion(icId).ToString());
    }

    /// <summary>Unknown IC keys, malformed values and values below the global floor fail closed.</summary>
    [Theory]
    [InlineData("NT59999", "2.0.0")]
    [InlineData("NT51932", "2.0")]
    [InlineData("NT51932", "invalid")]
    [InlineData("NT51932", "0.255.255")]
    [InlineData("NT51932", "256.0.0")]
    [InlineData("NT51932", " 2.0.0")]
    [InlineData("NT51932", "2.0.0 ")]
    [InlineData("NT51932", "\n2.0.0")]
    [InlineData("NT51932", "2.0.0\n")]
    [InlineData("NT51932", "\r\n2.0.0")]
    [InlineData("NT51932", "2.0.0\r\n")]
    [InlineData("NT51932", "2.0.0.0")]
    [InlineData("NT51932", "+2.0.0")]
    [InlineData("NT51932", "FW2.0.0")]
    public void InvalidDeclarationFailsLoading(string icId, string version)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(version);

        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51929.yaml",
            "  NT51932: \"2.0.0\"", $"  {icId}: {JsonSerializer.Serialize(version)}");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("ic/nt51929.yaml", error.SourcePath);
    }

    /// <summary>An explicit floor cannot disagree with the first of distinct profile intervals.</summary>
    [Theory]
    [InlineData("NT51925")]
    [InlineData("NT51926")]
    public void DistinctIntervalFloorCannotBeRaised(string icId)
    {
        ArgumentNullException.ThrowIfNull(icId);
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce($"ic/{icId.ToLowerInvariant()}.yaml",
            $"ic: [\"{icId}\"]", $"ic: [\"{icId}\"]\nminimum-common-fw-version:\n  {icId}: \"2.0.0\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("minimum-common-fw-version.interval", error.Subject);
    }
}
