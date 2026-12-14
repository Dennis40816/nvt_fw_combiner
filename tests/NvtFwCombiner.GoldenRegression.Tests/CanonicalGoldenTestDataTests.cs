using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.GoldenRegression.Tests;

/// <summary>Contract tests for canonical direct-input evidence and fact-scoped aliases.</summary>
public sealed class CanonicalGoldenTestDataTests
{
    /// <summary>Selection rejects missing case ids even when multiple cases share the requested IC.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void StandardMergeSelectionRequiresCaseIdForTwoCasesOfOneIc(string? caseId)
    {
        using JsonDocument manifest = JsonDocument.Parse(
            """[{"ic":"51929","caseId":"nt51929-gen-flash"},{"ic":"51929","caseId":"nt51929-standard-merge-footer-20261001"}]""");

        InvalidDataException error = Assert.Throws<InvalidDataException>(() =>
            CanonicalGoldenTestData.SelectCase(manifest.RootElement, "NT51929", caseId));

        Assert.Equal("Canonical IC 'NT51929' requires a case id.", error.Message);
    }

    /// <summary>A case id does not allow a mismatched IC or an ambiguous duplicate pair.</summary>
    [Theory]
    [InlineData("51923", 0)]
    [InlineData("51929", 2)]
    public void StandardMergeSelectionRequiresExactlyOneMatchingPair(string ic, int matches)
    {
        ArgumentNullException.ThrowIfNull(ic);
        using JsonDocument manifest = JsonDocument.Parse(
            """[{"ic":"51929","caseId":"same-case"},{"ic":"51929","caseId":"same-case"}]""");

        InvalidDataException error = Assert.Throws<InvalidDataException>(() =>
            CanonicalGoldenTestData.SelectCase(manifest.RootElement, ic, "same-case"));

        Assert.Equal($"Canonical IC '{ic}' case 'same-case' requires exactly one match, found {matches}.", error.Message);
    }

    private static readonly string[] LegacyPaths = ["testdata/golden/ctrlram-replace/fixtures/base.bin"];
    private static readonly string[] AliasFactScope = ["exact catalog and process facts"];
    private static readonly string[] AliasEvidenceRefs = ["focused test"];

    /// <summary>Direct input evidence resolves aliases but never enters executable golden projections.</summary>
    [Fact]
    public void DirectInputEvidenceResolvesAliasWithoutBecomingExecutableGolden()
    {
        using var workspace = TempWorkspace.Create("canonical-direct-evidence");
        string root = workspace.PathFor("canonical");
        const string sourceCaseId = "nt51927-ctrlram-fw132-twochip-evidence";
        const string aliasCaseId = "nt51917-ctrlram-fw132-twochip-alias";
        string sourceManifestPath = CaseManifestPath("NT51927", sourceCaseId);
        string aliasManifestPath = CaseManifestPath("NT51917", aliasCaseId);
        string inputRelativePath = string.Join(
            '/',
            "NT51927",
            "ctrlram-replace",
            "1.3.2",
            "cascade-2",
            sourceCaseId,
            "inputs",
            "base.bin");
        byte[] inputBytes = Encoding.UTF8.GetBytes("owner-approved input evidence");
        string inputPath = Path.Combine(root, RepositoryPaths.NormalizeRelativePath(inputRelativePath));
        _ = Directory.CreateDirectory(Path.GetDirectoryName(inputPath)!);
        File.WriteAllBytes(inputPath, inputBytes);
        WriteJson(
            Path.Combine(root, sourceManifestPath),
            new
            {
                schemaVersion = "1.0",
                caseId = sourceCaseId,
                ic = "NT51927",
                workflow = "ctrlram-replace",
                variantOrVersion = "1.3.2",
                topology = "cascade-2",
                directGolden = false,
                directEvidence = true,
                testDisposition = new
                {
                    kind = "input-only-evidence",
                    evidenceRefs = AliasEvidenceRefs,
                },
                sourceClassification = "owner-approved-input-evidence",
                ownerApproval = "focused test",
                artifacts = new[]
                {
                    new
                    {
                        artifactId = "base-input",
                        role = "input",
                        path = inputRelativePath,
                        size = inputBytes.Length,
                        sha256 = Convert.ToHexStringLower(SHA256.HashData(inputBytes)),
                        legacyPaths = LegacyPaths,
                    },
                },
            });
        WriteJson(
            Path.Combine(root, aliasManifestPath),
            new
            {
                schemaVersion = "1.0",
                caseId = aliasCaseId,
                ic = "NT51917",
                workflow = "ctrlram-replace",
                variantOrVersion = "1.3.2",
                topology = "cascade-2",
                directGolden = false,
                testDisposition = new
                {
                    kind = "fact-scoped-alias",
                    evidenceRefs = AliasEvidenceRefs,
                },
                sourceClassification = "owner-approved-fact-alias",
                ownerApproval = "focused test",
                alias = new
                {
                    sourceCaseId,
                    factScope = AliasFactScope,
                    evidenceRefs = AliasEvidenceRefs,
                },
            });
        WriteJson(
            Path.Combine(root, "manifest.json"),
            new
            {
                schemaVersion = "1.0",
                payloadClass = "owner-approved-golden",
                binaryPayloadsIncluded = true,
                diagnosticsRoot = "testdata/diagnostics/golden-evidence",
                cases = new[]
                {
                    new { caseId = sourceCaseId, manifestPath = sourceManifestPath },
                    new { caseId = aliasCaseId, manifestPath = aliasManifestPath },
                },
            });

        CanonicalGoldenAlias alias = Assert.Single(
            CanonicalGoldenTestData.LoadWorkflowAliases("ctrlram-replace", root));

        Assert.Equal(aliasCaseId, alias.CaseId);
        Assert.Equal("NT51917", alias.Ic);
        Assert.Equal(sourceCaseId, alias.SourceCaseId);
        Assert.Equal("NT51927", alias.SourceIc);
        using JsonDocument directGoldens = CanonicalGoldenTestData.LoadDirectWorkflowManifest(
            "ctrlram-replace",
            root);
        Assert.Empty(directGoldens.RootElement.GetProperty("cases").EnumerateArray());
        JsonElement directEvidence = CanonicalGoldenTestData.LoadDirectEvidenceCase(
            "ctrlram-replace",
            sourceCaseId,
            root);
        Assert.Equal(sourceCaseId, directEvidence.GetProperty("caseId").GetString());
        Assert.Equal(
            CanonicalGoldenTestDispositionKind.InputOnlyEvidence,
            CanonicalGoldenTestData.TestDisposition(directEvidence).Kind);
        _ = Assert.Throws<InvalidDataException>(
            () => CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", sourceCaseId, root));
    }

    /// <summary>Explicit roots validate and project their own direct-golden payloads.</summary>
    [Fact]
    public void ExplicitRootProjectsAndValidatesDirectGoldenArtifacts()
    {
        using var workspace = TempWorkspace.Create("canonical-explicit-root-golden");
        string root = workspace.PathFor("canonical");
        const string caseId = "nt51923-explicit-root-direct-golden";
        string caseDirectory = string.Join(
            '/',
            "NT51923",
            "standard-merge",
            "test",
            "topology-unscoped",
            caseId);
        string manifestPath = $"{caseDirectory}/provenance/case.json";
        string inputRelativePath = $"{caseDirectory}/inputs/dp.bin";
        string expectedRelativePath = $"{caseDirectory}/expected/flash.bin";
        byte[] inputBytes = Encoding.UTF8.GetBytes("temporary direct input");
        byte[] expectedBytes = Encoding.UTF8.GetBytes("temporary expected output");
        WriteBytes(root, inputRelativePath, inputBytes);
        WriteBytes(root, expectedRelativePath, expectedBytes);
        WriteJson(
            Path.Combine(root, RepositoryPaths.NormalizeRelativePath(manifestPath)),
            new
            {
                schemaVersion = "1.0",
                caseId,
                ic = "NT51923",
                workflow = "standard-merge",
                variantOrVersion = "test",
                topology = "topology-unscoped",
                profileId = "nt51923-explicit-root-test",
                directGolden = true,
                testDisposition = new
                {
                    kind = "direct-full-output",
                    evidenceRefs = AliasEvidenceRefs,
                },
                sourceClassification = "owner-approved",
                ownerApproval = "focused test",
                artifacts = new[]
                {
                    Artifact("dp-input", "input", inputRelativePath, inputBytes),
                    Artifact("expected-output", "expected", expectedRelativePath, expectedBytes),
                },
            });
        WriteJson(
            Path.Combine(root, "manifest.json"),
            new
            {
                cases = new[]
                {
                    new { caseId, manifestPath },
                    new { caseId = "unselected-case", manifestPath = "unselected-case.json" },
                },
            });

        using JsonDocument projection = CanonicalGoldenTestData.LoadDirectWorkflowManifest(
            "standard-merge",
            root,
            caseIds: [caseId]);
        JsonElement goldenCase = Assert.Single(
            projection.RootElement.GetProperty("cases").EnumerateArray());
        JsonElement rawCase = CanonicalGoldenTestData.LoadDirectCase(
            "standard-merge",
            caseId,
            root);

        Assert.Equal("51923", goldenCase.GetProperty("ic").GetString());
        Assert.Equal(inputBytes.Length, goldenCase.GetProperty("inputs").GetProperty("dp-input").GetProperty("size").GetInt64());
        Assert.Equal(expectedBytes.Length, goldenCase.GetProperty("expectedOutput").GetProperty("size").GetInt64());
        Assert.Equal(caseId, rawCase.GetProperty("caseId").GetString());
        Assert.Equal(
            CanonicalGoldenTestDispositionKind.DirectFullOutput,
            CanonicalGoldenTestData.TestDisposition(rawCase).Kind);
        _ = Assert.Throws<FileNotFoundException>(() =>
            CanonicalGoldenTestData.LoadDirectWorkflowManifest("standard-merge", root));
    }

    /// <summary>Allowed-difference runners consume the case-local ranges and reject every outside byte.</summary>
    [Fact]
    public void AllowedDifferenceComparisonUsesOnlyManifestDeclaredOutputRanges()
    {
        using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            caseId = "typed-allowed-difference",
            testDisposition = new
            {
                kind = "allowed-byte-difference",
                evidenceRefs = AliasEvidenceRefs,
                differenceContractProperty = "allowedByteDifferenceContract",
            },
            artifacts = new[]
            {
                Artifact("expected-output", "expected", "expected/output.bin", [0x00, 0x01, 0x02, 0x03]),
            },
            allowedByteDifferenceContract = new
            {
                addressSpaceId = "output-image",
                allowedDifferenceRanges = new[]
                {
                    new { start = "0x1", endExclusive = "0x3", classification = "reviewed-word" },
                },
            },
        }));
        JsonElement goldenCase = document.RootElement;
        byte[] expected = [0x00, 0x01, 0x02, 0x03];
        byte[] accepted = [0x00, 0x11, 0x12, 0x03];

        CanonicalGoldenDifferenceResult result =
            CanonicalGoldenTestData.AssertAllowedByteDifferences(
                goldenCase,
                expected,
                accepted);

        Assert.Equal(2, result.DifferenceCount);
        Assert.Equal([2], result.DifferenceCountByAllowedRange);
        byte[] rejected = [0x10, 0x01, 0x02, 0x03];
        InvalidDataException error = Assert.Throws<InvalidDataException>(
            () => CanonicalGoldenTestData.AssertAllowedByteDifferences(
                goldenCase,
                expected,
                rejected));
        Assert.Contains("0x0", error.Message, StringComparison.Ordinal);
    }

    private static string CaseManifestPath(string ic, string caseId)
    {
        return string.Join(
            '/',
            ic,
            "ctrlram-replace",
            "1.3.2",
            "cascade-2",
            caseId,
            "provenance",
            "case.json");
    }

    private static void WriteJson(string path, object value)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(value));
    }

    private static void WriteBytes(string root, string relativePath, byte[] bytes)
    {
        string path = Path.Combine(root, RepositoryPaths.NormalizeRelativePath(relativePath));
        _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    private static object Artifact(string artifactId, string role, string path, byte[] bytes)
    {
        return new
        {
            artifactId,
            role,
            path,
            size = bytes.Length,
            sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)),
            legacyPaths = LegacyPaths,
        };
    }
}
