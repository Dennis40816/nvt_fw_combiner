// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Executes IC-rule plans against every independently certified canonical output contract.</summary>
public sealed partial class IcRuleGoldenExecutionTests(ITestOutputHelper output, IcRuleComparisonProducts products)
{
    /// <summary>Gets the established platform gate for the packaged legacy Combiner.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>Discovers one stable theory row per portable certified case.</summary>
    public static TheoryData<string> PortableCases()
    {
        return CaseRows(packaged: false);
    }

    /// <summary>Discovers one stable theory row per certified case requiring the Windows tool package.</summary>
    public static TheoryData<string> PackagedCases()
    {
        return CaseRows(packaged: true);
    }

    /// <summary>Compares complete portable outputs and measures the exact pinned blocker set.</summary>
    [Theory]
    [MemberData(nameof(PortableCases))]
    public async Task PortableCertifiedCaseMatchesGoldenOrExactPinnedBlockerAsync(string caseId)
    {
        await VerifyCaseAsync(caseId);
    }

    /// <summary>Executes the required private footer case against all 262160 owner output bytes.</summary>
    [Theory]
    [InlineData(VendorFooterSharedHostTests.CanonicalFooterCaseId)]
    public async Task PrivateFooterCaseMatchesCompleteGoldenAsync(string caseId)
    {
        await VendorFooterSharedHostTests.VerifyCanonicalFooterCaseAsync(caseId);
    }

    /// <summary>Uses the real staged host and package, with the existing Windows-only execution gate.</summary>
    [Theory(Skip = "Requires the packaged Windows legacy Combiner processor.", SkipUnless = nameof(IsWindows))]
    [MemberData(nameof(PackagedCases))]
    public async Task PackagedCertifiedCaseMatchesGoldenOrExactPinnedBlockerAsync(string caseId)
    {
        await VerifyCaseAsync(caseId);
    }

    /// <summary>Requires the pass and blocker tables to cover exactly the certified output cases.</summary>
    [Fact]
    public void EveryCertifiedOutputIsPinnedAndInputOnlyEvidenceIsCountedSeparately()
    {
        JsonElement[] cases = CaseInventory();
        string[] certified = [.. cases.Where(IsCertified).Select(CaseId).Order(StringComparer.Ordinal)];
        string[] accounted = [.. PassCases.Concat(PinnedBlockers.Select(static row => row.CaseId))];

        Assert.Equal(certified, accounted.Order(StringComparer.Ordinal));
        Assert.Equal(accounted.Length, accounted.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(26, certified.Length);
        Assert.Equal(InputOnlyCases.Order(StringComparer.Ordinal), cases
            .Where(static row => CanonicalGoldenTestData.TestDisposition(row).Kind ==
                CanonicalGoldenTestDispositionKind.InputOnlyEvidence)
            .Select(CaseId).Order(StringComparer.Ordinal));
        Assert.Equal(12, cases.Count(static row => CanonicalGoldenTestData.TestDisposition(row).Kind ==
            CanonicalGoldenTestDispositionKind.FactScopedAlias));
        Assert.Equal(certified.Length, PortableCases().Count + PackagedCases().Count);
    }

    private async Task VerifyCaseAsync(string caseId)
    {
        JsonElement metadata = Assert.Single(CaseInventory(), row => CaseId(row) == caseId);
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(
            metadata.GetProperty("workflow").GetString()!, caseId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        List<PinnedBlocker> measured = await MeasureCaseAsync(goldenCase, catalog);

        Assert.Equal(PinnedBlockers.Where(row => row.CaseId == caseId)
            .OrderBy(static row => row.RouteId, StringComparer.Ordinal),
            measured.OrderBy(static row => row.RouteId, StringComparer.Ordinal));
    }

    private static TheoryData<string> CaseRows(bool packaged)
    {
        TheoryData<string> rows = [];
        foreach (JsonElement goldenCase in CaseInventory().Where(IsCertified).OrderBy(CaseId, StringComparer.Ordinal))
        {
            bool needsPackage = goldenCase.GetProperty("workflow").GetString() == "ctrlram-replace" ||
                (goldenCase.GetProperty("workflow").GetString() == "ab-merge" &&
                 goldenCase.GetProperty("ic").GetString() == "NT51950");
            if (needsPackage == packaged)
            {
                rows.Add(CaseId(goldenCase));
            }
        }

        return rows;
    }

    private static JsonElement[] CaseInventory()
    {
        using FileStream stream = File.OpenRead(Path.Combine(CanonicalGoldenTestData.Root, "manifest.json"));
        using JsonDocument manifest = JsonDocument.Parse(stream);
        return [.. manifest.RootElement.GetProperty("cases").EnumerateArray().Select(static entry =>
        {
            // Metadata inventory only. CanonicalGoldenTestData remains the sole artifact loader and validator.
            string path = RepositoryPaths.PathFromRelative(CanonicalGoldenTestData.Root,
                entry.GetProperty("manifestPath").GetString()!);
            using FileStream caseStream = File.OpenRead(path);
            using JsonDocument document = JsonDocument.Parse(caseStream);
            Assert.Equal(entry.GetProperty("caseId").GetString(), CaseId(document.RootElement));
            return document.RootElement.Clone();
        })];
    }

    private static bool IsCertified(JsonElement goldenCase)
    {
        CanonicalGoldenTestDispositionKind kind = CanonicalGoldenTestData.TestDisposition(goldenCase).Kind;
        return goldenCase.GetProperty("directGolden").GetBoolean() &&
            kind is CanonicalGoldenTestDispositionKind.DirectFullOutput or CanonicalGoldenTestDispositionKind.AllowedByteDifference;
    }

    private static string CaseId(JsonElement goldenCase)
    {
        return goldenCase.GetProperty("caseId").GetString()!;
    }

    // An unexpected failure is never converted into a pass-table entry. These are expectations,
    // not execution evidence: host execution must confirm them before parity can be claimed.
    private static string[] PassCases =>
    [
        "nt51923-gen-flash", "nt51926-gen-flash", "nt51927-gen-flash", "nt51928-gen-flash",
        "nt51929-gen-flash", "nt51932-gen-flash", "51950-dp-256k", "51951-dp-512k",
        "nt51929-ab-t05-d06",
        .. DirectAbManifestCases(),
        "nt51926-fw200-single-auto-prj-597-20260718",
        "nt51926-fw200-cascade3-auto-prj-597-20260718",
        "nt51932-fw200-cascade3-auto-prj-525-20260718",
        "nt51932-diffdlm-nf-mask-cascade4-20260727",
        "nt51951-fw200-cascade2-auto-prj-599-20260731",
        "nt51951-fw200-single-auto-prj-695-20260718",
        "nt51923-fw141-single-auto-prj-662-20260717",
        "nt51923-fw141-cascade3-auto-prj-734-20260717",
        "nt51926-fw141-single-auto-prj-747-20260717",
        "nt51926-fw141-cascade2-auto-prj-597-20260717",
        "nt51927-fw141-single-auto-prj-529-20260717",
        "nt51929-fw200-single-auto-prj-594-20260717",
        "nt51929-andes-normal-cross-110us-to-115us-20260724",
        "nt51950-fw200-single-auto-prj-676-20260717",
    ];

    private static PinnedBlocker[] PinnedBlockers => [];

    // Only these three common-map cases have certified direct AB output. The
    // other common/cascade/format and Replace rows have no direct AB Golden;
    // aliases and synthetic plan equality do not supply that missing evidence.
    private static string[] DirectAbManifestCases()
    {
        string[] cases = [.. CaseInventory().Where(static row => IsCertified(row) &&
            row.GetProperty("workflow").GetString() == "ab-merge" &&
            row.GetProperty("ic").GetString() == "NT51950").Select(CaseId)];
        Assert.Equal(3, cases.Length);
        return cases;
    }

    private static string[] InputOnlyCases =>
    [
        "nt51927-2chip-self-20260705",
        "nt51927-3chip-self-20260705",
        "nt51929-certified-metadata-inputs-20260904",
    ];

    private sealed record PinnedBlocker(string CaseId, string RouteId, IcFileErrorCode Code, string? Subject);
}
