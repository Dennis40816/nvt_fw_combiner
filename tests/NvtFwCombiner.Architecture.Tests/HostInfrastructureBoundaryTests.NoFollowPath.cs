// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Guards the shared native path acquisition owner.</summary>
public sealed partial class HostInfrastructureBoundaryTests
{
    /// <summary>No-follow open and identity primitives cannot regrow in either consumer.</summary>
    [Theory]
    [InlineData("int NtCreateFile(")]
    [InlineData("int OpenRelative(")]
    [InlineData("bool RevalidateIdentities(")]
    [InlineData("bool TryGetIdentity(")]
    public void NoFollowPrimitivesKeepOnePlatformOwner(string declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        string owner = ReadText("src/NvtFwCombiner.Platform/Files/WindowsNoFollowPath.Native.cs");
        string production = ReadProductionSources();

        Assert.Equal(1, CountOccurrences(owner, declaration));
        Assert.Equal(1, CountOccurrences(production, declaration));
        Assert.Equal(2, CountOccurrences(production + declaration, declaration));
    }
}
