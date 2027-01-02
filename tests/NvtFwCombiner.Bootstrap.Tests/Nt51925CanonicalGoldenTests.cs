// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Required NT51925 owner cases stored only in the nvt-testdata mirror.</summary>
public sealed class Nt51925CanonicalGoldenTests
{
    private const string StandardMergeCaseId = "nt51925-fw200-cascade-standard-merge-20261014";
    private const string CtrlRamCaseId = "nt51925-fw200-cascade-normal-ctrlram-20261014";
    private const string RejectionCaseId = "nt51925-fw1x-cascade-chip-zero-standard-merge-20261014";

    // This scoped inventory keeps the private-only subtree out of the shared mirror inventory.
    internal static string CaseRoot => Path.Combine(CanonicalGoldenTestData.Root, "NT51925");

    /// <summary>FW2 Standard Merge matches the complete independent output after the item 45 blank-fill mapping.</summary>
    [Fact]
    public async Task Fw200StandardMergeMatchesTheCompleteOwnerOutput()
    {
        RequireTestDataMirror();

        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(
            ExperienceIds.StandardMerge, StandardMergeCaseId, CaseRoot);
        _ = CanonicalGoldenTestData.RequireDisposition(
            goldenCase, CanonicalGoldenTestDispositionKind.DirectFullOutput);
        using TempWorkspace workspace = TempWorkspace.Create("nt51925-sm-golden");
        Dictionary<string, string> slots = CopyInputs(workspace, goldenCase);

        // The route is an unverified candidate, so the run keeps its own output name
        // and writes it beside the copied inputs.
        CompositionRunResult result = await StandardMergeTestSupport.RunAsync(
            BootstrapTestHost.Services,
            "NT51925",
            slots,
            build: true,
            TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        Assert.Equal(goldenCase.GetProperty("profileId").GetString(), result.ProfileId);
        byte[] actual = ReadBytes(workspace.PathFor(result.OutputFileName));
        AssertOwnerOutput(goldenCase, actual);
        Assert.Equal(CanonicalSha256.Compute(actual), result.OutputSha256);
        AssertArtifactsUnchanged(goldenCase);
    }

    /// <summary>FW2 TP-work Replace permits differences only in the four owner-declared CRC words.</summary>
    [Fact]
    public async Task Fw200CtrlRamReplaceMatchesOutsideTheFourDeclaredCrcWords()
    {
        RequireTestDataMirror();

        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(
            ExperienceIds.CtrlRamReplace, CtrlRamCaseId, CaseRoot);
        CanonicalGoldenTestDisposition disposition = CanonicalGoldenTestData.RequireDisposition(
            goldenCase, CanonicalGoldenTestDispositionKind.AllowedByteDifference);
        Assert.Equal(
            [0x1CL, 0xFCL, 0x2E99CL, 0x2EA7CL],
            disposition.AllowedDifferenceRanges.Select(static range => range.Start));
        Assert.All(disposition.AllowedDifferenceRanges, static range => Assert.Equal(4L, range.Length));
        using TempWorkspace workspace = TempWorkspace.Create("nt51925-cr-golden");
        Dictionary<string, string> slots = CopyInputs(workspace, goldenCase);

        CompositionRunResult result = await CtrlRamReplaceTestSupport.RunAsync(
            BootstrapTestHost.Canonical,
            "NT51925",
            goldenCase.GetProperty("numberToken").GetString()!,
            ExperienceIds.CtrlRamReplace,
            slots,
            build: true,
            TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        Assert.Equal(goldenCase.GetProperty("profileId").GetString(), result.ProfileId);
        byte[] actual = ReadBytes(workspace.PathFor(result.OutputFileName));
        AssertOwnerOutput(goldenCase, actual);
        Assert.Equal(CanonicalSha256.Compute(actual), result.OutputSha256);
        TestContext.Current.TestOutputHelper?.WriteLine($"CtrlRAM output SHA-256: {result.OutputSha256}");
        AssertArtifactsUnchanged(goldenCase);
    }

    /// <summary>The V1 owner TP with Chip_Num zero remains a typed Standard Merge rejection.</summary>
    [Fact]
    public void Fw1xStandardMergeRejectsTheOwnerTpWithZeroChipCount()
    {
        RequireTestDataMirror();

        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectEvidenceCase(
            ExperienceIds.StandardMerge, RejectionCaseId, CaseRoot);
        JsonElement rejection = goldenCase.GetProperty("expectedRejection");
        Assert.Equal("expected-rejection", goldenCase.GetProperty("evidenceStatus").GetString());
        Assert.Equal(InputArtifactInspectionIssueCodes.TpChipCountRequired,
            rejection.GetProperty("issueCode").GetString());
        Dictionary<string, string> slots = StandardMergeSlots(goldenCase);
        byte[] tp = ReadBytes(slots[CompositionAddressSpaceIds.TpInput]);
        Assert.True(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            CompositionHostServices.CreateBuiltInFirmwareSource(),
            BootstrapTestHost.Canonical.Projection, "NT51925", tp, out FirmwareConfigMetadata metadata));
        Assert.Equal((byte)0, metadata.ChipNumber);
        CompiledAuthoringSelectedInput[] inputs =
        [
            .. slots.Select(static pair => new CompiledAuthoringSelectedInput(
                pair.Key, pair.Value, ReadBytes(pair.Value))),
        ];
        AuthoringSessionState session = new(ExperienceIds.StandardMerge);

        CompiledAuthoringSessionPreparation prepared =
            BootstrapTestHost.Services.StandardMergeAuthoring.PrepareSession(session, "NT51925", inputs);

        Assert.False(prepared.Succeeded);
        Assert.Contains(prepared.Issues, issue =>
            StringComparer.Ordinal.Equals(issue.Code, rejection.GetProperty("issueCode").GetString()) &&
            StringComparer.Ordinal.Equals(issue.Severity, CompositionIssueSeverity.Error));
        AssertArtifactsUnchanged(goldenCase);
    }

    private static void RequireTestDataMirror()
    {
        if (!RepositoryPaths.IsTestDataRootConfigured)
        {
            Assert.Skip("nvt-testdata mirror is not configured, the mirror job runs this case");
        }
    }

    private static Dictionary<string, string> StandardMergeSlots(JsonElement goldenCase)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpInput] = ArtifactPath(goldenCase, "dp-input"),
            [CompositionAddressSpaceIds.TpInput] = ArtifactPath(goldenCase, "tp-input"),
        };
    }

    internal static Dictionary<string, string> CopyInputs(TempWorkspace workspace, JsonElement goldenCase)
    {
        Dictionary<string, string> slots = goldenCase.GetProperty("workflow").GetString() == ExperienceIds.StandardMerge
            ? StandardMergeSlots(goldenCase)
            : new(StringComparer.Ordinal)
            {
                [CompositionSlotIds.ReplaceBase] = ArtifactPath(goldenCase, "reference-base"),
                [DynamicCtrlRamReplacementIds.Create("normal")] = ArtifactPath(goldenCase, "normal-ctrlram"),
            };
        Dictionary<string, string> copies = new(StringComparer.Ordinal);
        foreach ((string slotId, string source) in slots)
        {
            string copy = workspace.PathFor(Path.GetFileName(source));
            File.Copy(source, copy);
            copies.Add(slotId, copy);
        }

        return copies;
    }

    internal static void AssertOwnerOutput(JsonElement goldenCase, byte[] actual)
    {
        byte[] expected = ReadBytes(ArtifactPath(goldenCase, "expected-output"));
        if (goldenCase.GetProperty("workflow").GetString() == ExperienceIds.CtrlRamReplace)
        {
            _ = CanonicalGoldenTestData.AssertAllowedByteDifferences(goldenCase, expected, actual);
            return;
        }

        actual = StandardMergeTestSupport.PreviousBlankFill("NT51925", actual);
        GoldenAssert.AssertEqualsGolden(expected, actual);
        Assert.Equal(CanonicalSha256.Compute(expected), CanonicalSha256.Compute(actual));
    }

    private static string ArtifactPath(JsonElement goldenCase, string artifactId)
    {
        return RepositoryPaths.ManifestPath(CaseRoot, CanonicalGoldenTestData.Artifact(goldenCase, artifactId));
    }

    private static byte[] ReadBytes(string path)
    {
        using FileStream source = File.OpenRead(path);
        using MemoryStream bytes = new();
        source.CopyTo(bytes);
        return bytes.ToArray();
    }

    private static void AssertArtifactsUnchanged(JsonElement goldenCase)
    {
        Assert.All(goldenCase.GetProperty("artifacts").EnumerateArray(), static artifact =>
        {
            using FileStream source = File.OpenRead(RepositoryPaths.ManifestPath(CaseRoot, artifact));
            Assert.Equal(artifact.GetProperty("size").GetInt64(), source.Length);
            Assert.Equal(artifact.GetProperty("sha256").GetString(),
                CanonicalSha256.Compute(ReadBytes(source.Name)));
        });
    }
}
