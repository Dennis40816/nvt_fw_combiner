// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Guards the shared native path acquisition owner.</summary>
public sealed partial class HostInfrastructureBoundaryTests
{
    /// <summary>No-follow open and identity primitives cannot regrow in either consumer.</summary>
    [Theory]
    [InlineData("int NtCreateFile(", "WindowsFileHandles.CreateRelative(parent, name,")]
    [InlineData("int OpenRelative(")]
    [InlineData("bool RevalidateIdentities(")]
    [InlineData("bool TryGetIdentity(", "WindowsFileHandles.TryGetIdentity(")]
    public void NoFollowPrimitivesKeepOnePlatformOwner(string declaration, string? coreCall = null)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        string owner = ReadText("src/NvtFwCombiner.Platform/Files/WindowsNoFollowPath.Native.cs");
        string production = ReadProductionSources();

        if (coreCall is not null)
        {
            AssertContainsAll(owner, "using Nvt.Core.Files.Windows;", coreCall,
                "NativeMethods.OpenReparsePoint", "WindowsFileHandles.TryGetAttributes(",
                "(attributes & FileAttributes.ReparsePoint) == 0", "leftIdentity == rightIdentity");
            Assert.DoesNotContain("class WindowsFileHandles", production, StringComparison.Ordinal);
        }
        int expected = coreCall is null ? 1 : 0;
        Assert.Equal(expected, CountOccurrences(owner, declaration));
        Assert.Equal(expected, CountOccurrences(production, declaration));
        Assert.Equal(expected + 1, CountOccurrences(production + declaration, declaration));
    }
}
