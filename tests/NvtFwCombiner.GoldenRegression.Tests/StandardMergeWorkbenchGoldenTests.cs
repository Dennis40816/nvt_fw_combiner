using System.Text.Json;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.GoldenRegression.Tests;

/// <summary>Golden tests that exercise the workbench command path for Standard Merge.</summary>
public sealed class StandardMergeWorkbenchGoldenTests
{
    /// <summary>Only the V2 IcRuleGoldenExecutionTests footer binding executes the private footer case, outside Workbench and UI.</summary>
    [Fact]
    public void WorkbenchCasesEnumeratePublicInventoryWithoutPrivateOnlyCases()
    {
        string[] caseIds = PublicCaseIds();

        Assert.Equal(8, caseIds.Length);
        Assert.Equal(caseIds.Length, StandardMergeCases().Count);
        Assert.Equal(2, StandardMergeAliases().Count);
        Assert.Empty(caseIds.Intersect(CanonicalGoldenTestData.PrivateOnlyCaseIds, StringComparer.Ordinal));
    }

    /// <summary>Verifies each Standard Merge golden case through its own byte-for-byte execution.</summary>
    [Theory]
    [MemberData(nameof(StandardMergeCases))]
    public async Task WorkbenchBuildStandardMergeMatchesGoldenBytes(string caseId, string ic)
    {
        string goldenRoot = CanonicalGoldenTestData.Root;
        using JsonDocument manifestDocument = CanonicalGoldenTestData.LoadDirectWorkflowManifest("standard-merge");
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-golden");

        JsonElement goldenCase = CanonicalGoldenTestData.SelectCase(
            manifestDocument.RootElement.GetProperty("cases"), ic, caseId);
        var admittedIcIds = GoldenTestHost.Services.CompositionCapabilityExperience.GetIcIds()
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains($"NT{goldenCase.GetProperty("ic").GetString()}", admittedIcIds);

        await VerifyGoldenCaseAsync(goldenRoot, workspace.Root, goldenCase);
    }

    /// <summary>Exposes each canonical case identity to discovery and execution evidence.</summary>
    public static TheoryData<string, string> StandardMergeCases()
    {
        using JsonDocument manifest = CanonicalGoldenTestData.LoadDirectWorkflowManifest("standard-merge");
        TheoryData<string, string> cases = [];
        foreach (JsonElement goldenCase in manifest.RootElement.GetProperty("cases").EnumerateArray())
        {
            cases.Add(goldenCase.GetProperty("caseId").GetString()!, goldenCase.GetProperty("ic").GetString()!);
        }

        return cases;
    }

    /// <summary>Verifies the workbench command path can build owner-confirmed Standard Merge aliases.</summary>
    [Theory]
    [MemberData(nameof(StandardMergeAliases))]
    public async Task WorkbenchBuildStandardMergeAliasMatchesReferenceGoldenBytes(
        string aliasIc, string referenceIc, string sourceCaseId)
    {
        ArgumentNullException.ThrowIfNull(aliasIc);
        string goldenRoot = CanonicalGoldenTestData.Root;
        using JsonDocument manifestDocument = CanonicalGoldenTestData.LoadDirectWorkflowManifest("standard-merge");
        JsonElement goldenCase = CanonicalGoldenTestData.SelectCase(
            manifestDocument.RootElement.GetProperty("cases"), referenceIc, sourceCaseId);
        using var workspace = TempWorkspace.Create($"nvt-fw-combiner-ui-alias-{aliasIc}");

        Dictionary<string, string> slotPaths = [];
        foreach (JsonProperty input in goldenCase.GetProperty("inputs").EnumerateObject())
        {
            string originalPath = RepositoryPaths.ManifestPath(goldenRoot, input.Value);
            string copiedPath = workspace.PathFor($"{input.Name}.bin");
            File.Copy(originalPath, copiedPath);
            slotPaths[input.Name] = copiedPath;
        }

        CompositionRunResult result = await GoldenTestHost.RunStandardMergeAsync(
                $"NT{aliasIc}",
                slotPaths,
                build: true,
                CancellationToken.None);

        string outputPath = result.CommittedOutputId ?? result.OutputFileName;
        Assert.True(result.Succeeded, result.OutcomeStatus);
        Assert.True(File.Exists(outputPath), outputPath);
        Assert.Equal(
            File.ReadAllBytes(RepositoryPaths.ManifestPath(goldenRoot, goldenCase.GetProperty("expectedOutput"))),
            File.ReadAllBytes(outputPath));
    }

    /// <inheritdoc/>
    public static TheoryData<string, string, string> StandardMergeAliases()
    {
        string[] publicCaseIds = PublicCaseIds();
        TheoryData<string, string, string> cases = [];
        foreach (CanonicalGoldenAlias alias in CanonicalGoldenTestData.LoadWorkflowAliases("standard-merge"))
        {
            Assert.Contains(alias.SourceCaseId, publicCaseIds);
            cases.Add(alias.Ic[2..], alias.SourceIc[2..], alias.SourceCaseId);
        }

        return cases;
    }

    private static string[] PublicCaseIds()
    {
        using JsonDocument manifest = CanonicalGoldenTestData.LoadDirectWorkflowManifest("standard-merge");
        return [.. manifest.RootElement.GetProperty("cases").EnumerateArray()
            .Select(static goldenCase => goldenCase.GetProperty("caseId").GetString()!)];
    }

    private static async ValueTask VerifyGoldenCaseAsync(
        string goldenRoot,
        string tempRoot,
        JsonElement goldenCase)
    {
        string ic = goldenCase.GetProperty("ic").GetString()!;
        string caseRoot = Path.Combine(tempRoot, ic);
        _ = Directory.CreateDirectory(caseRoot);

        Dictionary<string, string> slotPaths = new(StringComparer.Ordinal);
        foreach (JsonProperty input in goldenCase.GetProperty("inputs").EnumerateObject())
        {
            string originalPath = RepositoryPaths.ManifestPath(goldenRoot, input.Value);
            string copiedPath = Path.Combine(caseRoot, $"{input.Name}.bin");
            File.Copy(originalPath, copiedPath);
            slotPaths[input.Name] = copiedPath;
        }

        CompositionRunResult result = await GoldenTestHost.RunStandardMergeAsync(
                $"NT{ic}",
                slotPaths,
                build: true,
                CancellationToken.None)
            .ConfigureAwait(false);

        string outputPath = result.CommittedOutputId ?? result.OutputFileName;
        Assert.True(result.Succeeded, result.OutcomeStatus);
        Assert.True(File.Exists(outputPath), outputPath);
        Assert.Equal(
            File.ReadAllBytes(RepositoryPaths.ManifestPath(goldenRoot, goldenCase.GetProperty("expectedOutput"))),
            File.ReadAllBytes(outputPath));
        if (StringComparer.Ordinal.Equals(ic, "51929"))
        {
            VerifyNt51929CanonicalTrace(result);
        }
    }

    private static void VerifyNt51929CanonicalTrace(CompositionRunResult result)
    {
        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        JsonElement root = report.RootElement;
        JsonElement[] inputs = [.. root.GetProperty("Inputs").EnumerateArray()];
        JsonElement[] operations = [.. root.GetProperty("Operations").EnumerateArray()];

        DateTimeOffset resolvedAtUtc = root
            .GetProperty("OutputNaming")
            .GetProperty("ResolvedAtUtc")
            .GetDateTimeOffset();
        Assert.Equal(
            $"NT51929_FlashCode_D2004T0100_{resolvedAtUtc.ToLocalTime():yyyyMMdd}.bin",
            result.OutputFileName);
        // Overlay rule-closure identity and end-flag tree/receipt custody both contribute.
        // 2026-12-10: the TPFW naming declarations of the three AB IC rules (ADR 0050).
        // 2026-12-11: the INX footer fingerprint binding and the locked vendor-options source.
        // 2026-12-11: optional AB LDC and LDC version metadata change embedded tree/receipt custody (ADR 0090).
        // 2026-12-12: retiring the Desay AB bindings changes the profile tree fingerprints in that custody.
        // 2026-12-12: the Customization Features table adds one embedded file (v3 item 54A, ADR 0096).
        // 2026-12-13: retiring General Replace removes its IC files from that custody (1.3.0 item 44).
        // 2026-12-15: item 46 renames General Merge to Customized Merge; the renamed IC files change that custody.
        // 2026-12-22: NT51951 AB/Standard LDC declarations rebind the merged IC tree/receipt custody.
        // 2026-12-24: the NT51929 family is built from the target files; only the tree identity changes.
        // 2026-12-26: the switch to the NT target files changes the IC tree identity; output bytes are unchanged.
        Assert.Equal(
            "033fa8f1cb7d74356e450e03eecbf48f94b5878f03e5259213834a4919d7eca4",
            root.GetProperty("CompilationFingerprint").GetString());
        Assert.Equal(
            ["dp-input", "tp-input"],
            inputs.Select(input => input.GetProperty("AddressSpaceId").GetString()));
        Assert.Equal(
            [
                "e9626d1230bb117a91e7cd365b060991b48bf555bda065a84f8a62edd8c95095",
                "a5631c8c05dd1e29b216b3cc00a84ef416db41e04c9d1e7c3d211a44bf7bc458",
            ],
            inputs.Select(input => input.GetProperty("Sha256").GetString()));
        Assert.Equal(
            ["copy-tp", "copy-dp"],
            operations.Select(operation => operation.GetProperty("OperationId").GetString()));
        AssertOperation(operations[0], start: 0x7000, length: 0x39000);
        AssertOperation(operations[1], start: 0, length: 0x6000);
        Assert.Equal(
            "333e658f98b9370e9d6c28d2dd46c1bc89a1f49f8a108f322e5778a31415b1f3",
            root.GetProperty("Output").GetProperty("Sha256").GetString());
    }

    private static void AssertOperation(
        JsonElement operation,
        long start,
        long length)
    {
        JsonElement range = operation.GetProperty("TargetRange");
        Assert.Equal(start, range.GetProperty("Start").GetInt64());
        Assert.Equal(length, range.GetProperty("Length").GetInt64());
        Assert.Equal(JsonValueKind.Null, operation.GetProperty("ProcessorId").ValueKind);
        Assert.Empty(operation.GetProperty("ExecutedCommands").EnumerateArray());
    }
}
