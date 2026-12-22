// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Reads certified inputs through the existing Application inspector for both metadata sources.</summary>
public sealed class IcMetadataCertifiedDecodeTests(ITestOutputHelper output)
{

    /// <summary>NT51925 has no certified direct output case; aliases and input-only evidence cannot supply this gate.</summary>
    [Fact]
    public void MissingCertifiedFamilyInputIsAnExplicitEvidenceGap()
    {
        using FileStream stream = File.OpenRead(Path.Combine(CanonicalGoldenTestData.Root, "manifest.json"));
        using JsonDocument manifest = JsonDocument.Parse(stream);
        JsonElement[] cases = [.. manifest.RootElement.GetProperty("cases").EnumerateArray().Select(entry =>
        {
            using FileStream caseStream = File.OpenRead(RepositoryPaths.PathFromRelative(CanonicalGoldenTestData.Root,
                entry.GetProperty("manifestPath").GetString()!));
            using JsonDocument document = JsonDocument.Parse(caseStream);
            return document.RootElement.Clone();
        })];

        Assert.DoesNotContain(cases, static row => row.GetProperty("ic").GetString() == "NT51925" &&
            row.GetProperty("directGolden").GetBoolean() && CanonicalGoldenTestData.TestDisposition(row).Kind is
                CanonicalGoldenTestDispositionKind.DirectFullOutput or CanonicalGoldenTestDispositionKind.AllowedByteDifference);
        output.WriteLine("BLOCKED: NT51925 has no certified direct family input. This assertion records the gap; it is not a decode parity pass.");
    }

}
