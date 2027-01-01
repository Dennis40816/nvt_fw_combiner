using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class ReplaceCliCommandTests
{
    private const string Nt51926CtrlRamCaseId =
        "nt51926-fw141-cascade2-auto-prj-597-20260717";

    /// <summary>Verifies malformed CtrlRAM arguments demonstrate a currently accepted physical slot id.</summary>
    [Fact]
    public async Task CtrlRamReplaceMalformedSlotUsesPhysicalVnExample()
    {
        using var workspace = TempWorkspace.Create();
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            Nt51926CtrlRamCaseId);
        string basePath = CanonicalGoldenTestData.ArtifactPath(
            CanonicalGoldenTestData.Artifact(fixtureCase, "expected-output"));

        CliRunResult result = await RunCliAsync([
            "ctrlram-replace",
            "preview",
            "--profile",
            "NT51926",
            "--ic-num",
            "cascade",
            "--base",
            basePath,
            "--ctrlram",
            "malformed",
        ]);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("--ctrlram replace-ctrlram-vn=C:\\path\\vn.bin", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("vn-master", result.Error, StringComparison.Ordinal);

        foreach (string whitespaceArgument in new[] { " =value.bin", "vn= " })
        {
            CliRunResult whitespace = await RunCliAsync([
                "ctrlram-replace",
                "preview",
                "--profile",
                "NT51926",
                "--ic-num",
                "cascade",
                "--base",
                workspace.PathFor("missing-base.bin"),
                "--ctrlram",
                whitespaceArgument,
            ]);

            Assert.Equal(64, whitespace.ExitCode);
            Assert.Contains(
                "real IC DP/CtrlRAM Replace expects --ctrlram <slot-id=path>",
                whitespace.Error,
                StringComparison.Ordinal);
            Assert.DoesNotContain("input.artifact.read-failed", whitespace.Error, StringComparison.Ordinal);
        }
    }

    /// <summary>When slot discovery fails, the CLI reports the preparation reason instead of exit 64 or 70.</summary>
    [Theory]
    [InlineData("NT51925", "single")]
    [InlineData("NT51927", "cascade")]
    public async Task CtrlRamDiscoveryFailureReportsItsReason(string profile, string icNumber)
    {
        using var workspace = TempWorkspace.Create();
        CliRunResult result = await RunCliAsync([
            "ctrlram-replace", "preview", "--profile", profile, "--ic-num", icNumber,
            "--base", workspace.Write("base.bin", new byte[0x40000]),
            "--ctrlram", "vn=" + workspace.Write("vn.bin", new byte[16]),
        ]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("input.reference.unrecognized", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("no CtrlRAM replacement slots", result.Error, StringComparison.Ordinal);
    }

    /// <summary>A wrong IC number on a valid base does not also ask for the file that was selected.</summary>
    [Fact]
    public async Task CtrlRamDiscoveryFailureDoesNotAskForTheSelectedFileAgain()
    {
        using var workspace = TempWorkspace.Create();
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectEvidenceCase("ctrlram-replace", "nt51927-3chip-self-20260705");
        CliRunResult result = await RunCliAsync([
            "ctrlram-replace", "preview", "--profile", "NT51927", "--ic-num", "cascade",
            "--base", CanonicalGoldenTestData.ArtifactPath(
                fixtureCase.GetProperty("artifacts").EnumerateArray().Single(static artifact =>
                    artifact.GetProperty("artifactId").GetString() is CompositionAddressSpaceIds.ReferenceBase or "tp-firmware-input")),
            "--ctrlram", "vn=" + workspace.Write("vn.bin", new byte[16]),
        ]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("replace.ctrlram.", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("replace.ctrlram.no-region-input", result.Error, StringComparison.Ordinal);
    }

    /// <summary>Locks NT51926 CtrlRAM Replace admission and postbuild when TP FW is the base image.</summary>
    [Fact]
    public async Task Nt51926CtrlRamReplaceAcceptsTpFirmwareBase()
    {
        using var workspace = TempWorkspace.Create();
        Nt51926SelectiveVnRegression fixture = LoadNt51926SelectiveVnRegression();
        string basePath = CanonicalGoldenTestData.ArtifactPath(fixture.BaseArtifact);
        string vnPath = CanonicalGoldenTestData.ArtifactPath(fixture.VnArtifact);
        string expectedPath = CanonicalGoldenTestData.ArtifactPath(fixture.ExpectedArtifact);
        string previewReport = workspace.PathFor("preview-report.json");
        byte[] baseBytes = File.ReadAllBytes(basePath);
        byte[] vnBytes = File.ReadAllBytes(vnPath);

        CliRunResult preview = await RunCliAsync([
            "ctrlram-replace",
            "preview",
            "--profile",
            "NT51926",
            "--ic-num",
            "cascade",
            "--base",
            basePath,
            "--ctrlram",
            $"replace-ctrlram-vn={vnPath}",
            "--report",
            previewReport,
        ]);

        Assert.True(
            preview.ExitCode == 0,
            $"stdout:{Environment.NewLine}{preview.Output}{Environment.NewLine}stderr:{Environment.NewLine}{preview.Error}");
        Assert.Contains("Status: Succeeded", preview.Output, StringComparison.Ordinal);
        Assert.Contains("Size: 245760 bytes", preview.Output, StringComparison.Ordinal);
        Assert.Contains("postbuild-cascade", preview.Output, StringComparison.Ordinal);
        Assert.Contains("changed=16", preview.Output, StringComparison.Ordinal);
        AssertProcessorTrace(
            previewReport,
            fixture.Regression,
            fixture.BaseArtifact,
            fixture.ExpectedArtifact);
        GoldenAssert.AssertEqualsGolden(baseBytes, File.ReadAllBytes(basePath));
        GoldenAssert.AssertEqualsGolden(vnBytes, File.ReadAllBytes(vnPath));

        string outputPath = workspace.PathFor("nt51926-tp-base.bin");
        string buildReport = workspace.PathFor("build-report.json");
        CliRunResult build = await RunCliAsync([
            "ctrlram-replace",
            "build",
            "--profile",
            "NT51926",
            "--ic-num",
            "cascade",
            "--base",
            basePath,
            "--ctrlram",
            $"replace-ctrlram-vn={vnPath}",
            "--output",
            outputPath,
            "--report",
            buildReport,
        ]);

        Assert.Equal(0, build.ExitCode);
        Assert.Contains("Status: Succeeded", build.Output, StringComparison.Ordinal);
        Assert.Contains("Size: 245760 bytes", build.Output, StringComparison.Ordinal);
        Assert.Contains("changed=16", build.Output, StringComparison.Ordinal);
        byte[] outputBytes = File.ReadAllBytes(outputPath);
        byte[] expectedBytes = File.ReadAllBytes(expectedPath);
        Assert.Equal(0x3C000, outputBytes.Length);
        GoldenAssert.AssertEqualsGolden(expectedBytes, outputBytes);
        Assert.Equal(
            fixture.ExpectedArtifact.GetProperty("sha256").GetString(),
            Convert.ToHexString(SHA256.HashData(outputBytes)).ToLowerInvariant());
        AssertExactChangedRanges(baseBytes, outputBytes, ReadManifestRanges(fixture.Regression));
        using (var report = JsonDocument.Parse(File.ReadAllText(buildReport)))
        {
            Assert.Equal(
                "nt51926-ctrlram-replace-fw141-runtime-cascade",
                report.RootElement.GetProperty("ProfileId").GetString());
            Assert.Contains(
                report.RootElement.GetProperty("Operations").EnumerateArray(),
                operation => operation.GetProperty("OperationId").GetString() == "replace-vn-00");
        }

        AssertProcessorTrace(
            buildReport,
            fixture.Regression,
            fixture.BaseArtifact,
            fixture.ExpectedArtifact);
        GoldenAssert.AssertEqualsGolden(baseBytes, File.ReadAllBytes(basePath));
        GoldenAssert.AssertEqualsGolden(vnBytes, File.ReadAllBytes(vnPath));
    }

    /// <summary>Locks one CtrlRAM Replace result across TP-only and full-Flash base containers.</summary>
    [Fact]
    public async Task Nt51926CtrlRamReplaceAcceptsTpAndFullFlashBasesWithTheSameTpResult()
    {
        using var workspace = TempWorkspace.Create();
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            Nt51926CtrlRamCaseId);
        string fullFlashPath = CanonicalGoldenTestData.ArtifactPath(
            CanonicalGoldenTestData.Artifact(fixtureCase, "expected-output"));
        string vnPath = CanonicalGoldenTestData.ArtifactPath(
            CanonicalGoldenTestData.Artifact(fixtureCase, "postbuild-vn-ctrlram"));
        byte[] fullFlashBase = File.ReadAllBytes(fullFlashPath);
        Assert.Equal(0x40000, fullFlashBase.Length);
        string tpBasePath = workspace.Write("base-tp.bin", fullFlashBase[..0x3C000]);
        string tpOutputPath = workspace.PathFor("output-tp.bin");
        string fullFlashOutputPath = workspace.PathFor("output-flash.bin");

        CompositionRunResult tpRun = await CtrlRamReplaceTestSupport.RunAsync(BootstrapTestHost.Canonical,
            "NT51926",
            "cascade",
            ExperienceIds.CtrlRamReplace,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [CompositionSlotIds.ReplaceBase] = tpBasePath,
                ["replace-ctrlram-vn"] = vnPath,
            },
            build: true,
            TestContext.Current.CancellationToken,
            tpOutputPath);
        CompositionRunResult fullFlashRun = await CtrlRamReplaceTestSupport.RunAsync(BootstrapTestHost.Canonical,
            "NT51926",
            "cascade",
            ExperienceIds.CtrlRamReplace,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [CompositionSlotIds.ReplaceBase] = fullFlashPath,
                ["replace-ctrlram-vn"] = vnPath,
            },
            build: true,
            TestContext.Current.CancellationToken,
            fullFlashOutputPath);

        Assert.True(tpRun.Succeeded, CompositionExecutionTestSupport.FormatIssues(tpRun.Report.Issues));
        Assert.True(fullFlashRun.Succeeded, CompositionExecutionTestSupport.FormatIssues(fullFlashRun.Report.Issues));
        byte[] tpOutput = File.ReadAllBytes(tpOutputPath);
        byte[] fullFlashOutput = File.ReadAllBytes(fullFlashOutputPath);
        Assert.Equal(0x3C000, tpOutput.Length);
        Assert.Equal(0x40000, fullFlashOutput.Length);
        GoldenAssert.AssertEqualsGolden(tpOutput, fullFlashOutput[..0x3C000]);
        GoldenAssert.AssertEqualsGolden(fullFlashBase[0x3C000..], fullFlashOutput[0x3C000..]);
        GoldenAssert.AssertEqualsGolden(fullFlashBase, File.ReadAllBytes(fullFlashPath));
    }

    /// <summary>Verifies CtrlRAM base validation does not describe the input as Flash Code only.</summary>
    [Fact]
    public async Task CtrlRamReplaceUsesGenericBaseFirmwareDiagnostic()
    {
        using var workspace = TempWorkspace.Create();
        string reportPath = workspace.PathFor("missing-base-report.json");
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            Nt51926CtrlRamCaseId);
        string vnPath = CanonicalGoldenTestData.ArtifactPath(
            CanonicalGoldenTestData.Artifact(fixtureCase, "postbuild-vn-ctrlram"));
        string validBasePath = CanonicalGoldenTestData.ArtifactPath(
            CanonicalGoldenTestData.Artifact(fixtureCase, "expected-output"));

        CliRunResult result = await RunCliAsync([
            "ctrlram-replace",
            "preview",
            "--profile",
            "NT51926",
            "--ic-num",
            "cascade",
            "--base",
            workspace.PathFor("missing-base.bin"),
            "--ctrlram",
            $"replace-ctrlram-vn={vnPath}",
            "--report",
            reportPath,
        ]);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("Base firmware BIN path does not exist.", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Base flash", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(reportPath));

        CliRunResult unreadableBase = await RunCliAsync([
            "ctrlram-replace",
            "preview",
            "--profile",
            "NT51926",
            "--ic-num",
            "cascade",
            "--base",
            workspace.Root,
            "--ctrlram",
            $"replace-ctrlram-vn={vnPath}",
        ]);

        Assert.Equal(1, unreadableBase.ExitCode);
        Assert.Contains("input.artifact.read-failed [replace-base]", unreadableBase.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Base firmware BIN path does not exist.", unreadableBase.Error, StringComparison.Ordinal);

        string missingReplacement = workspace.PathFor("missing-vn.bin");
        CliRunResult missingRegion = await RunCliAsync([
            "ctrlram-replace",
            "preview",
            "--profile",
            "NT51926",
            "--ic-num",
            "cascade",
            "--base",
            validBasePath,
            "--ctrlram",
            $"replace-ctrlram-vn={missingReplacement}",
        ]);

        Assert.Equal(1, missingRegion.ExitCode);
        Assert.Contains("input.artifact.read-failed [replace-ctrlram-vn]", missingRegion.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Base firmware BIN path does not exist.", missingRegion.Error, StringComparison.Ordinal);

        string oversizedBase = workspace.PathFor("oversized-base.bin");
        await CreateSparseCtrlRamFileAsync(oversizedBase, 100_000_001);
        CliRunResult oversizedBaseResult = await RunCliAsync([
            "ctrlram-replace",
            "preview",
            "--profile",
            "NT51926",
            "--ic-num",
            "cascade",
            "--base",
            oversizedBase,
            "--ctrlram",
            $"replace-ctrlram-vn={vnPath}",
        ]);

        Assert.Equal(1, oversizedBaseResult.ExitCode);
        Assert.Contains("input.artifact.read-failed [replace-base]", oversizedBaseResult.Error, StringComparison.Ordinal);
        Assert.Contains("100000001", oversizedBaseResult.Error, StringComparison.Ordinal);
        Assert.Contains("100000000-byte limit", oversizedBaseResult.Error, StringComparison.Ordinal);

        string oversizedReplacement = workspace.PathFor("oversized-vn.bin");
        await CreateSparseCtrlRamFileAsync(oversizedReplacement, 100_000_001);
        CliRunResult oversizedRegion = await RunCliAsync([
            "ctrlram-replace",
            "preview",
            "--profile",
            "NT51926",
            "--ic-num",
            "cascade",
            "--base",
            validBasePath,
            "--ctrlram",
            $"replace-ctrlram-vn={oversizedReplacement}",
        ]);

        Assert.Equal(1, oversizedRegion.ExitCode);
        Assert.Contains("input.artifact.read-failed [replace-ctrlram-vn]", oversizedRegion.Error, StringComparison.Ordinal);
        Assert.Contains("100000001", oversizedRegion.Error, StringComparison.Ordinal);
        Assert.Contains("byte limit", oversizedRegion.Error, StringComparison.Ordinal);

        string replacementDirectory = workspace.PathFor("replacement-directory");
        _ = Directory.CreateDirectory(replacementDirectory);
        string replacementDirectoryReport = workspace.PathFor("replacement-directory-report.json");
        CliRunResult unreadableReplacement = await RunCliAsync([
            "ctrlram-replace",
            "preview",
            "--profile",
            "NT51926",
            "--ic-num",
            "cascade",
            "--base",
            validBasePath,
            "--ctrlram",
            $"replace-ctrlram-vn={replacementDirectory}",
            "--report",
            replacementDirectoryReport,
        ]);

        Assert.Equal(1, unreadableReplacement.ExitCode);
        Assert.Contains(
            "input.artifact.read-failed [replace-ctrlram-vn]",
            unreadableReplacement.Error,
            StringComparison.Ordinal);
        Assert.Empty(unreadableReplacement.Output);
        Assert.False(File.Exists(replacementDirectoryReport));
    }

    private static async Task CreateSparseCtrlRamFileAsync(string path, long length)
    {
        await using var sparse = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 1,
            FileOptions.Asynchronous);
        sparse.SetLength(length);
        await sparse.FlushAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Verifies real IC CtrlRAM Replace accepts multiple slot-specific replacement inputs in one CLI run.</summary>
    [Fact]
    public async Task CtrlRamReplacePreviewAcceptsRepeatedWorkbenchSlotInputs()
    {
        using var workspace = TempWorkspace.Create();
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectEvidenceCase(
            "ctrlram-replace",
            "nt51927-2chip-self-20260705");
        JsonElement baseArtifact = fixtureCase.GetProperty("artifacts")
            .EnumerateArray()
            .Single(item => item.GetProperty("slotId").GetString() == CompositionSlotIds.ReplaceBase);
        string basePath = CanonicalGoldenTestData.ArtifactPath(baseArtifact);
        JsonElement normalMaster = fixtureCase.GetProperty("artifacts")
            .EnumerateArray()
            .Single(input => input.GetProperty("slotId").GetString() == "replace-ctrlram-normal-master");
        JsonElement vn = fixtureCase.GetProperty("artifacts")
            .EnumerateArray()
            .Single(input => input.GetProperty("slotId").GetString() == "replace-ctrlram-vn");
        string normalMasterPath = CanonicalGoldenTestData.ArtifactPath(normalMaster);
        string vnPath = CanonicalGoldenTestData.ArtifactPath(vn);
        string report = workspace.PathFor("ctrlram-report.json");

        CliRunResult result = await RunCliAsync([
            "ctrlram-replace",
            "preview",
            "--profile",
            "NT51927",
            "--ic-num",
            "2",
            "--base",
            basePath,
            "--ctrlram",
            $"replace-ctrlram-normal-master={normalMasterPath}",
            "--ctrlram",
            $"vn={vnPath}",
            "--report",
            report,
        ]);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Status: Succeeded", result.Output, StringComparison.Ordinal);
        Assert.Contains("Profile: nt51927-ctrlram-replace-fw132-twochip (NT51927)", result.Output, StringComparison.Ordinal);
        Assert.Contains("postbuild-twochip", result.Output, StringComparison.Ordinal);
        Assert.True(File.Exists(report), report);
        using var reportDocument = JsonDocument.Parse(await File.ReadAllTextAsync(
            report,
            TestContext.Current.CancellationToken));
        JsonElement root = reportDocument.RootElement;
        Assert.Equal("nt51927-ctrlram-replace-fw132-twochip", root.GetProperty("ProfileId").GetString());
        Assert.Equal(3, root.GetProperty("Inputs").GetArrayLength());
        Assert.Contains(root.GetProperty("Inputs").EnumerateArray(), input =>
            input.GetProperty("AddressSpaceId").GetString() == "replace-ctrlram-normal-master");
        Assert.Contains(root.GetProperty("Inputs").EnumerateArray(), input =>
            input.GetProperty("AddressSpaceId").GetString() == "replace-ctrlram-vn");
        JsonElement[] operations = [.. root.GetProperty("Operations").EnumerateArray()];
        Assert.Equal(3, operations.Count(operation => operation.GetProperty("Kind").GetString() == "ReplaceRange"));
        JsonElement operation = Assert.Single(
            operations,
            operation => operation.GetProperty("Kind").GetString() == "RunExternalProcessor");
        Assert.Equal("RunExternalProcessor", operation.GetProperty("Kind").GetString());

        var fw200Cases = new[]
        {
            new
            {
                CaseId = "nt51926-fw200-single-auto-prj-597-20260718",
                IcNumber = "single",
                ExpectedProfileId = "nt51926-ctrlram-replace-fw200-runtime-single",
                ReplacementArtifacts = new[]
                {
                    (ArtifactId: "normal-ctrlram-input", SlotId: "replace-ctrlram-normal"),
                    (ArtifactId: "mp-ctrlram-input", SlotId: "replace-ctrlram-mp"),
                    (ArtifactId: "vn-ctrlram-input", SlotId: "replace-ctrlram-vn"),
                    (ArtifactId: "nf-ctrlram-input", SlotId: "replace-ctrlram-nf"),
                },
            },
            new
            {
                CaseId = "nt51926-fw200-cascade3-auto-prj-597-20260718",
                IcNumber = "cascade",
                ExpectedProfileId = "nt51926-ctrlram-replace-fw200-runtime-cascade",
                ReplacementArtifacts = new[]
                {
                    (ArtifactId: "normal-ctrlram-input", SlotId: "replace-ctrlram-normal"),
                    (ArtifactId: "diffdlm-input", SlotId: "replace-ctrlram-diff"),
                    (ArtifactId: "mp-ctrlram-input", SlotId: "replace-ctrlram-mp"),
                    (ArtifactId: "vn-ctrlram-input", SlotId: "replace-ctrlram-vn"),
                    (ArtifactId: "nf-ctrlram-input", SlotId: "replace-ctrlram-nf"),
                },
            },
        };

        foreach (var fw200Case in fw200Cases)
        {
            JsonElement canonicalCase = CanonicalGoldenTestData.LoadDirectCase(
                "ctrlram-replace",
                fw200Case.CaseId);
            Assert.Equal(
                fw200Case.ExpectedProfileId,
                canonicalCase.GetProperty("profileId").GetString());
            string canonicalBasePath = CanonicalGoldenTestData.ArtifactPath(
                CanonicalGoldenTestData.Artifact(canonicalCase, "expected-output"));
            var canonicalSlotPaths = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [CompositionSlotIds.ReplaceBase] = canonicalBasePath,
            };
            var arguments = new List<string>
            {
                "ctrlram-replace",
                "preview",
                "--profile",
                "NT51926",
                "--ic-num",
                fw200Case.IcNumber,
                "--base",
                canonicalBasePath,
            };
            foreach ((string artifactId, string slotId) in fw200Case.ReplacementArtifacts)
            {
                string replacementPath = CanonicalGoldenTestData.ArtifactPath(
                    CanonicalGoldenTestData.Artifact(canonicalCase, artifactId));
                canonicalSlotPaths[slotId] = replacementPath;
                arguments.Add("--ctrlram");
                arguments.Add($"{slotId}={replacementPath}");
            }

            string canonicalReport = workspace.PathFor($"nt51926-fw200-{fw200Case.IcNumber}-preview.json");
            arguments.Add("--report");
            arguments.Add(canonicalReport);
            CliRunResult canonicalPreview = await RunCliAsync([.. arguments]);

            Assert.True(
                canonicalPreview.ExitCode == 0,
                $"stdout:{Environment.NewLine}{canonicalPreview.Output}{Environment.NewLine}" +
                $"stderr:{Environment.NewLine}{canonicalPreview.Error}");
            Assert.Contains(
                $"Profile: {fw200Case.ExpectedProfileId} (NT51926)",
                canonicalPreview.Output,
                StringComparison.Ordinal);
            Assert.True(File.Exists(canonicalReport), canonicalReport);

            using var canonicalReportDocument = JsonDocument.Parse(await File.ReadAllTextAsync(
                canonicalReport,
                TestContext.Current.CancellationToken));
            JsonElement canonicalReportRoot = canonicalReportDocument.RootElement;
            Assert.Equal(
                fw200Case.ExpectedProfileId,
                canonicalReportRoot.GetProperty("ProfileId").GetString());
            Assert.Contains(
                canonicalReportRoot.GetProperty("Inputs").EnumerateArray(),
                input => input.GetProperty("AddressSpaceId").GetString() == "replace-ctrlram-normal");
            JsonElement[] canonicalOperations =
                [.. canonicalReportRoot.GetProperty("Operations").EnumerateArray()];
            Assert.Contains(canonicalOperations, candidate =>
                candidate.GetProperty("Kind").GetString() == "ReplaceRange" &&
                candidate.GetProperty("SourceSpaceId").GetString() == "replace-ctrlram-normal");
            Assert.Contains(canonicalOperations, candidate =>
                candidate.GetProperty("Kind").GetString() == "RunExternalProcessor");

            (ActiveSessionSnapshot? acceptedSession, IReadOnlyList<CompositionIssue> preparationIssues) =
                CtrlRamReplaceTestSupport.Prepare(
                    BootstrapTestHost.Canonical,
                    "NT51926",
                    fw200Case.IcNumber,
                    canonicalSlotPaths,
                    firmwareVersionEdit: null);
            Assert.Empty(preparationIssues);
            Assert.NotNull(acceptedSession);
            Assert.Equal(
                fw200Case.ExpectedProfileId,
                acceptedSession.ExactCapability!.CompiledComposition.V2Details.ProfileId);
            Assert.Equal(
                acceptedSession.CompilationFingerprint,
                canonicalReportRoot.GetProperty("CompilationFingerprint").GetString());
            Assert.Equal(
                acceptedSession.ExactCapability.CompiledComposition.Plan.OrderedOperations
                    .Select(static acceptedOperation => acceptedOperation.OperationId),
                canonicalOperations.Select(static reportedOperation =>
                    reportedOperation.GetProperty("OperationId").GetString()));
        }
    }

    private static void AssertProcessorTrace(
        string reportPath,
        JsonElement regression,
        JsonElement baseArtifact,
        JsonElement expectedArtifact)
    {
        using var reportDocument = JsonDocument.Parse(File.ReadAllText(reportPath));
        JsonElement trace = regression.GetProperty("processorTrace");
        JsonElement operation = reportDocument.RootElement.GetProperty("Operations").EnumerateArray()
            .Single(candidate => candidate.TryGetProperty("ProcessorId", out JsonElement processorId) &&
                processorId.GetString() == trace.GetProperty("processorId").GetString());
        Assert.Equal("postbuild-cascade", operation.GetProperty("OperationId").GetString());
        Assert.Equal("Succeeded", operation.GetProperty("Status").GetString());
        Assert.Equal(trace.GetProperty("processorId").GetString(), operation.GetProperty("ProcessorId").GetString());
        Assert.Equal("legacy-combiner-1.14.0", operation.GetProperty("ToolBindingId").GetString());
        JsonElement[] actualCommands = [.. operation.GetProperty("ExecutedCommands").EnumerateArray()];
        JsonElement[] expectedCommands = [.. trace.GetProperty("commands").EnumerateArray()];
        Assert.Equal(expectedCommands.Length, actualCommands.Length);

        string? deployedToolsRoot = null;
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            string candidate = Path.Combine(directory.FullName, "external-tools");
            if (Directory.Exists(candidate))
            {
                deployedToolsRoot = candidate;
                break;
            }
        }
        Assert.NotNull(deployedToolsRoot);
        string executablePath = Path.Combine(
            deployedToolsRoot,
            "legacy-combiner",
            "1.14.0",
            trace.GetProperty("executableName").GetString()!);
        string stagingRoot = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "nvt-fw-combiner", "external-tools"));
        for (int index = 0; index < actualCommands.Length; index++)
        {
            string workingDirectory = Path.GetFullPath(actualCommands[index].GetProperty("WorkingDirectory").GetString()!);
            Assert.Equal(executablePath, actualCommands[index].GetProperty("ExecutablePath").GetString(), ignoreCase: true);
            Assert.Equal(stagingRoot, Path.GetDirectoryName(workingDirectory), ignoreCase: true);
            Assert.EndsWith(".postbuild-cascade", Path.GetFileName(workingDirectory), StringComparison.Ordinal);
            string[] arguments = [
                .. actualCommands[index].GetProperty("Arguments").EnumerateArray()
                    .Select(argument => argument.GetString()!)
                    .Select(argument => Path.IsPathRooted(argument)
                        ? Path.GetRelativePath(workingDirectory, argument).Replace('\\', '/')
                        : argument),
            ];
            Assert.DoesNotContain(arguments, argument => argument.StartsWith("../", StringComparison.Ordinal));
            Assert.Equal(
                expectedCommands[index].GetProperty("arguments").EnumerateArray().Select(argument => argument.GetString()),
                arguments);
        }
        Assert.Equal(
            "b4934e59aa009d217679dc3c8f2a2c515cbb67f5da02b118410551d45d225445",
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(executablePath))).ToLowerInvariant());

        JsonElement mutation = reportDocument.RootElement.GetProperty("Mutations").EnumerateArray()
            .Single(candidate => candidate.GetProperty("OperationId").GetString() == "postbuild-cascade");
        Assert.Equal(16, mutation.GetProperty("ChangedByteCount").GetInt64());
        Assert.Equal(0x3C000, mutation.GetProperty("TargetRange").GetProperty("Length").GetInt64());
        Assert.Equal(baseArtifact.GetProperty("sha256").GetString(), mutation.GetProperty("BeforeSha256").GetString());
        Assert.Equal(expectedArtifact.GetProperty("sha256").GetString(), mutation.GetProperty("AfterSha256").GetString());
    }

    private static (int Start, int EndExclusive)[] ReadManifestRanges(JsonElement fixtureCase)
    {
        return [
            .. fixtureCase.GetProperty("changedRanges").EnumerateArray().Select(range => (
                Convert.ToInt32(range.GetProperty("start").GetString()![2..], 16),
                Convert.ToInt32(range.GetProperty("endExclusive").GetString()![2..], 16))),
        ];
    }

    private static void AssertExactChangedRanges(
        byte[] before,
        byte[] after,
        (int Start, int EndExclusive)[] expectedRanges)
    {
        Assert.Equal(before.Length, after.Length);
        List<(int Start, int EndExclusive)> actualRanges = [];
        int offset = 0;
        while (offset < before.Length)
        {
            if (before[offset] == after[offset])
            {
                offset++;
                continue;
            }

            int start = offset;
            do
            {
                offset++;
            }
            while (offset < before.Length && before[offset] != after[offset]);

            actualRanges.Add((start, offset));
        }

        Assert.Equal(expectedRanges.Length, actualRanges.Count);
        for (int index = 0; index < expectedRanges.Length; index++)
        {
            Assert.Equal(expectedRanges[index], actualRanges[index]);
            Assert.Equal(4, actualRanges[index].EndExclusive - actualRanges[index].Start);
        }
    }

    internal static Nt51926SelectiveVnRegression LoadNt51926SelectiveVnRegression()
    {
        JsonElement standardMergeCase = CanonicalGoldenTestData.LoadDirectCase(
            "standard-merge",
            "nt51926-gen-flash");
        JsonElement ctrlRamCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            Nt51926CtrlRamCaseId);
        return new Nt51926SelectiveVnRegression(
            ctrlRamCase.GetProperty("selectiveVnRegression"),
            CanonicalGoldenTestData.Artifact(standardMergeCase, "tp-input"),
            CanonicalGoldenTestData.Artifact(ctrlRamCase, "postbuild-vn-ctrlram"),
            CanonicalGoldenTestData.Artifact(ctrlRamCase, "selective-vn-regression-output"));
    }

    internal sealed record Nt51926SelectiveVnRegression(
        JsonElement Regression,
        JsonElement BaseArtifact,
        JsonElement VnArtifact,
        JsonElement ExpectedArtifact);
}
