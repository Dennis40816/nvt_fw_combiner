// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Security.Cryptography;
using System.Text.Json;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Describes the exact Bootstrap payload used by the distribution host.</summary>
public sealed partial class ManagedDistributionLauncherHostServicesTests
{
    internal static byte[] PayloadDescriptor(byte[] bootstrap, string launcherVersion = "1.0.3")
    {
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = "1.0",
            product = "NVT FW Combiner",
            payloadKind = "distribution-launcher-bootstrap",
            launcherSetupProtocolVersion = 1,
            launcherVersion,
            runtimeIdentifier = "win-x64",
            sourceCommit = new string('c', 40),
            bootstrap = new
            {
                resourceName = ManagedDistributionLauncherHostServices.BootstrapResourceName,
                installedFileName = "NvtFwCombiner.Bootstrap.exe",
                size = bootstrap.LongLength,
                sha256 = Convert.ToHexStringLower(SHA256.HashData(bootstrap)),
                versionManagementProtocolVersion = 1,
                sourceCommit = new string('c', 40),
            },
        });
    }
}
