// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Locks the UI manifest to the public inventory and explicit case selection.</summary>
public sealed class StandardMergeGoldenManifestTests
{
    /// <summary>The UI reader enumerates every public direct case; only the V2 Golden path executes the private footer case.</summary>
    [Fact]
    public void UiCasesEnumeratePublicInventoryWithoutPrivateOnlyCases()
    {
        using StandardMergeGoldenManifest manifest = StandardMergeGoldenManifest.Load();

        Assert.Equal(PublicDirectCaseIdsFromInventory(), manifest.CaseIds());
        Assert.Equal(8, manifest.CaseIds().Length);
        InvalidDataException error = Assert.Throws<InvalidDataException>(() =>
            manifest.CaseByIc("51929", CanonicalGoldenTestData.Nt51929FooterCaseId));
        Assert.Contains("found 0", error.Message, StringComparison.Ordinal);
        Assert.Equal("nt51929-gen-flash",
            manifest.CaseByIc("51929", "nt51929-gen-flash").GetProperty("caseId").GetString());
    }

    /// <summary>UI callers cannot fall back to the first NT51929 case when they omit its id.</summary>
    [Fact]
    public void UiReaderRequiresExplicitCaseIdForNt51929()
    {
        using StandardMergeGoldenManifest manifest = StandardMergeGoldenManifest.Load();

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => manifest.CaseByIc("51929"));

        Assert.Equal("Canonical IC '51929' requires a case id.", error.Message);
    }

    // Reads the inventory files directly, without the shared loader, so the oracle is independent of it.
    private static string[] PublicDirectCaseIdsFromInventory()
    {
        string root = CanonicalGoldenTestData.Root;
        using JsonDocument inventory = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "manifest.json")));
        List<string> caseIds = [];
        foreach (JsonElement entry in inventory.RootElement.GetProperty("cases").EnumerateArray())
        {
            using JsonDocument goldenCase = JsonDocument.Parse(
                File.ReadAllText(RepositoryPaths.PathFromRelative(root, entry.GetProperty("manifestPath").GetString()!)));
            string caseId = entry.GetProperty("caseId").GetString()!;
            if (goldenCase.RootElement.GetProperty("directGolden").GetBoolean() &&
                goldenCase.RootElement.GetProperty("workflow").GetString() == "standard-merge" &&
                !CanonicalGoldenTestData.PrivateOnlyCaseIds.Contains(caseId, StringComparer.Ordinal))
            {
                caseIds.Add(caseId);
            }
        }

        return [.. caseIds];
    }
}
