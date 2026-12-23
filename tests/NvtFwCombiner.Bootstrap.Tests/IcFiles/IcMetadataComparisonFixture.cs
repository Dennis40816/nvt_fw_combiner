// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

// Reuse IcRuleRouteComparisonFixture's source loader; extend only the xUnit
// lifetime of its immutable snapshots, without a second loader or normalizer.
/// <summary>Shares one immutable source snapshot across the layout comparison cases.</summary>
public sealed partial class IcMetadataComparisonFixture
{

    internal IcRuleCatalog Catalog { get; } = IcRuleRouteComparisonFixture.LoadCatalog();

    internal IcMetadataProjection Project(string file, string layoutId)
    {
        return IcMetadataProjector.Project(Catalog.Ics[file].Layouts[layoutId]);
    }

    internal static byte[] ReadArtifact(JsonElement artifact, string caseId)
    {
        using FileStream stream = File.OpenRead(CanonicalGoldenTestData.ArtifactPath(artifact, caseId));
        using MemoryStream memory = new();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
}
