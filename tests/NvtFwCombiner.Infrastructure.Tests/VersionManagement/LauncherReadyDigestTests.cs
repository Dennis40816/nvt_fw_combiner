// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Preserves digest admission at the Launcher READY protocol boundary.</summary>
public sealed class LauncherReadyDigestTests
{
    private static readonly ManagedLauncherIdentity Launcher = ManagedLauncherIdentity.Create(
        ManagedAppVersion.Parse("1.0.0"), "admission", new string('a', 64),
        ManagedAppVersion.Parse("1.0.0"), ManagedLauncherIdentity.SupportedProtocolVersion,
        ManagedLauncherIdentity.ExecutablePath, 1024, new string('b', 64));

    /// <summary>A READY prefix retains lowercase, exact-width admission for all three digests.</summary>
    [Theory]
    [InlineData('a', 64, true)]
    [InlineData('A', 64, false)]
    [InlineData('g', 64, false)]
    [InlineData('a', 40, false)]
    [InlineData('a', 63, false)]
    [InlineData('a', 65, false)]
    public void PrefixRetainsDigestAdmission(char character, int length, bool expected)
    {
        string digest = new(character, length);
        string prefix = $"READY-LAUNCHER:1:1.0.0:{digest}:{digest}:{digest}";

        Assert.Equal(expected, LauncherReadyProtocol.IsExpectedPrefix(prefix));
    }

    /// <summary>A READY receipt preserves the admitted identity or returns no admission on refusal.</summary>
    [Theory]
    [InlineData('a', 64, true)]
    [InlineData('A', 64, false)]
    [InlineData('g', 64, false)]
    [InlineData('a', 40, false)]
    [InlineData('a', 63, false)]
    [InlineData('a', 65, false)]
    public void ReceiptRetainsDigestAdmission(char character, int length, bool expected)
    {
        string digest = new(character, length);
        string prefix = LauncherReadyProtocol.CreateExpectedPrefix(Launcher);

        bool accepted = LauncherReadyProtocol.TryParse(
            $"{prefix}:1.0.0:YWRtaXNzaW9u:{digest}", prefix, out ManagedVersionAdmission? admission);

        Assert.Equal(expected, accepted);
        Assert.Equal(expected ? new ManagedVersionAdmission(ManagedAppVersion.Parse("1.0.0"), "admission", digest) : null,
            admission);
    }
}
