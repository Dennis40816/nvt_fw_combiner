// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Tests.Composition;

/// <summary>Captured input identities participate in the existing IC fingerprint.</summary>
public sealed partial class IcRuntimeReferenceContextTests
{
    /// <summary>Each captured identity component changes compilation and capability-bound identity.</summary>
    [Theory]
    [InlineData("id")]
    [InlineData("hash")]
    [InlineData("length")]
    public void CapturedArtifactChangesCompilationFingerprint(string field)
    {
        FirmwareArtifactIdentity baseline = new("captured-metadata", new string('a', 64), 16);
        FirmwareArtifactIdentity changed = new(field == "id" ? "other-metadata" : baseline.ArtifactId,
            field == "hash" ? new string('b', 64) : baseline.Sha256, field == "length" ? 17 : baseline.LengthBytes);
        CompiledComposition original = Composition(capturedArtifacts: [baseline]);
        CompiledComposition candidate = Composition(capturedArtifacts: [changed]);
        string capability = new('c', 64);

        Assert.NotEqual(original.CompilationFingerprint, candidate.CompilationFingerprint);
        Assert.NotEqual(original.BindCapabilityFingerprint(capability).CompilationFingerprint,
            candidate.BindCapabilityFingerprint(capability).CompilationFingerprint);
    }

    /// <summary>Provider ordering and later mutation cannot change the captured immutable identities.</summary>
    [Fact]
    public void CapturedArtifactsUseAnOwnedCanonicalSnapshot()
    {
        FirmwareArtifactIdentity first = new("a", new string('a', 64), 16);
        FirmwareArtifactIdentity second = new("b", new string('b', 64), 16);
        List<FirmwareArtifactIdentity> supplied = [second, first];
        CompiledComposition original = Composition(capturedArtifacts: supplied);
        CompiledComposition reordered = Composition(capturedArtifacts: [first, second]);

        supplied.Clear();

        IcPhysicalMapCompilationContext context = Assert.IsType<IcPhysicalMapCompilationContext>(original.V2Details.Provenance.Context);
        Assert.Equal(original.CompilationFingerprint, reordered.CompilationFingerprint);
        Assert.Equal([first, second], context.CapturedArtifacts);
    }

    /// <summary>Two captured facts cannot claim the same artifact binding.</summary>
    [Fact]
    public void DuplicateCapturedArtifactBindingsAreRefused()
    {
        FirmwareArtifactIdentity first = new("same", new string('a', 64), 16);
        FirmwareArtifactIdentity second = new("same", new string('b', 64), 16);

        _ = Assert.Throws<ArgumentException>(() => Composition(capturedArtifacts: [first, second]));
    }
}
