// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Materialized map counterparts retain source identity before catalog admission.</summary>
public sealed partial class IcStaticSourceFingerprintTests
{
    /// <summary>The runtime map materializer cannot bind a wrong policy pin into an IC artifact.</summary>
    [Fact]
    public void MaterializedCounterpartUsesSourceFingerprintInsteadOfPolicyPin()
    {
        CapabilityRouteIdentity identity = new("NT51926", ExperienceIds.StandardMerge,
            "selector-free", "nt51926-standard-merge-256k");
        (IcBuiltInFirmwareSource source, string wrongPin) = SourceWithWrongPin(identity);
        CanonicalCompiledRoute expected = source.ReadCompiledRoute(identity).Require();

        CanonicalCompiledRoute actual = new IcBuiltInFirmwareRouteCompilation(source)
            .CompileMapBoundPublication(identity, null, [], null, null, null, declarationOnly: true).Require();

        Assert.Equal(expected.CapabilityFingerprint, actual.CapabilityFingerprint);
        Assert.Equal(expected.CapabilityFingerprint, actual.Composition.CapabilityFingerprint);
        Assert.NotEqual(wrongPin, actual.CapabilityFingerprint);
    }
}
