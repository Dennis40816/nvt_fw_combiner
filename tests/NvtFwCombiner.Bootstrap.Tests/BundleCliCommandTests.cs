using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>CLI parity for the shared atomic output-bundle options.</summary>
public sealed partial class BundleCliCommandTests
{
    /// <summary>Every CLI route that can commit one composition output.</summary>
    public static TheoryData<string> BuildCommands =>
    [
        "standard-merge",
        "ab-merge",
        "customized-merge",
        "ctrlram-replace",
    ];

    /// <summary>Bundle delivery is a Build-only commit and cannot be requested by Preview.</summary>
    [Theory]
    [MemberData(nameof(BuildCommands))]
    public async Task PreviewRejectsBundleBeforeReadingInputs(string command)
    {
        using var workspace = TempWorkspace.Create("nfc-cli-bundle-preview");

        CliRunResult result = await CliTestHarness.RunAsync(
            [command, "preview", "--bundle-parent", workspace.Root],
            TestContext.Current.CancellationToken);

        Assert.Equal(64, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains("--bundle-parent is available only for build", result.Error, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    /// <summary>An edited folder name has no meaning without opting into a parent directory.</summary>
    [Theory]
    [MemberData(nameof(BuildCommands))]
    public async Task BundleNameAloneIsRejectedBeforeReadingInputs(string command)
    {
        CliRunResult result = await CliTestHarness.RunAsync(
            [command, "build", "--bundle-name", "edited_bundle"],
            TestContext.Current.CancellationToken);

        Assert.Equal(64, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains("--bundle-name requires --bundle-parent", result.Error, StringComparison.Ordinal);
    }

    /// <summary>Atomic bundle delivery and loose output delivery are mutually exclusive.</summary>
    [Theory]
    [MemberData(nameof(BuildCommands))]
    public async Task BundleParentAndOutputAreRejectedBeforeReadingInputs(string command)
    {
        using var workspace = TempWorkspace.Create("nfc-cli-bundle-output");

        CliRunResult result = await CliTestHarness.RunAsync(
            [
                command,
                "build",
                "--bundle-parent",
                workspace.Root,
                "--output",
                workspace.PathFor("must-not-exist.bin"),
            ],
            TestContext.Current.CancellationToken);

        Assert.Equal(64, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains("--bundle-parent cannot be combined with --output", result.Error, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    /// <summary>The CLI consumes the exact Application proposal, preserves its canonical BIN name, and reports the actual collision-resolved folder.</summary>
    [Fact]
    public async Task StandardMergeBundleUsesProposalSupportsEditAndReportsCollisionReceipt()
    {
        using var workspace = TempWorkspace.Create("nfc-cli-bundle-standard");
        byte[] dp = new byte[0x40000];
        byte[] tp = new byte[0x3C000];
        const int dpcmiStart = 0x3E000 + 20;
        dp[dpcmiStart + 1] = 0xB6;
        dp[dpcmiStart + 2] = 0xD4;
        tp[0] = 0xA7;
        tp[1] = 0x58;
        tp[17] = 0xC9;
        tp[0x17] = 1;
        tp[4092] = 0x00;
        tp[4093] = 0x4E;
        tp[4094] = 0x56;
        tp[4095] = 0x54;
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", tp);
        string reportOne = workspace.PathFor("bundle-one.json");
        string reportTwo = workspace.PathFor("bundle-two.json");
        string reportEdited = workspace.PathFor("bundle-edited.json");

        string[] commonArgs =
        [
            "standard-merge",
            "build",
            "--profile",
            "NT51923",
            "--dp",
            dpPath,
            "--tp",
            tpPath,
            "--bundle-parent",
            workspace.Root,
        ];
        CliRunResult first = await CliTestHarness.RunAsync(
            [.. commonArgs, "--report", reportOne],
            TestContext.Current.CancellationToken);
        CliRunResult second = await CliTestHarness.RunAsync(
            [.. commonArgs, "--report", reportTwo],
            TestContext.Current.CancellationToken);
        CliRunResult edited = await CliTestHarness.RunAsync(
            [.. commonArgs, "--bundle-name", "edited_bundle", "--report", reportEdited],
            TestContext.Current.CancellationToken);

        Assert.True(first.ExitCode == 0, first.Error + Environment.NewLine + first.Output);
        Assert.True(second.ExitCode == 0, second.Error + Environment.NewLine + second.Output);
        Assert.True(edited.ExitCode == 0, edited.Error + Environment.NewLine + edited.Output);
        using var firstReport = JsonDocument.Parse(
            await File.ReadAllTextAsync(reportOne, TestContext.Current.CancellationToken));
        using var secondReport = JsonDocument.Parse(
            await File.ReadAllTextAsync(reportTwo, TestContext.Current.CancellationToken));
        using var editedReport = JsonDocument.Parse(
            await File.ReadAllTextAsync(reportEdited, TestContext.Current.CancellationToken));
        JsonElement firstBundle = firstReport.RootElement.GetProperty("BundleDelivery");
        JsonElement secondBundle = secondReport.RootElement.GetProperty("BundleDelivery");
        JsonElement editedBundle = editedReport.RootElement.GetProperty("BundleDelivery");
        string firstDirectory = firstBundle.GetProperty("ResolvedDirectory").GetString()!;
        string secondDirectory = secondBundle.GetProperty("ResolvedDirectory").GetString()!;
        string editedDirectory = Path.Combine(workspace.Root, "edited_bundle");
        Assert.Matches(
            "^NT51923_DB60DTA7C9_[0-9]{8}$",
            Path.GetFileName(firstDirectory));
        Assert.Equal(firstDirectory + " (2)", secondDirectory);
        Assert.Equal(editedDirectory, editedBundle.GetProperty("ResolvedDirectory").GetString());
        Assert.Contains($"Bundle: {firstDirectory}", first.Output, StringComparison.Ordinal);
        Assert.Contains($"Bundle: {secondDirectory}", second.Output, StringComparison.Ordinal);
        Assert.Contains($"Bundle: {editedDirectory}", edited.Output, StringComparison.Ordinal);
        Assert.True(Directory.Exists(firstDirectory));
        Assert.True(Directory.Exists(secondDirectory));
        Assert.True(Directory.Exists(editedDirectory));
        JsonElement[] artifacts = [.. firstBundle.GetProperty("Artifacts").EnumerateArray()];
        Assert.Equal(3, artifacts.Length);
        Assert.Equal("output", artifacts[0].GetProperty("Role").GetString());
        string canonicalBin = artifacts[0].GetProperty("DeliveredFileName").GetString()!;
        Assert.Matches("^NT51923_FlashCode_DB60DTA7C9_[0-9]{8}\\.bin$", canonicalBin);
        Assert.True(File.Exists(Path.Combine(firstDirectory, canonicalBin)));
        Assert.Equal(dp, await File.ReadAllBytesAsync(
            Path.Combine(firstDirectory, "dp.bin"), TestContext.Current.CancellationToken));
        Assert.Equal(tp, await File.ReadAllBytesAsync(
            Path.Combine(firstDirectory, "tp.bin"), TestContext.Current.CancellationToken));
        Assert.Equal(
            canonicalBin,
            firstReport.RootElement.GetProperty("OutputNaming").GetProperty("ActualFileName").GetString());
    }

    /// <summary>Malformed edited names surface the shared stable validation code and commit nothing.</summary>
    [Fact]
    public async Task InvalidEditedBundleNameReturnsStableIssueWithoutCommit()
    {
        using var workspace = TempWorkspace.Create("nfc-cli-bundle-invalid");
        string dpPath = workspace.Write("dp.bin", new byte[0x40000]);
        string tpPath = workspace.Write("tp.bin", CreateTpWithSingleBackup(0x3C000, 0));

        CliRunResult result = await CliTestHarness.RunAsync(
            [
                "standard-merge",
                "build",
                "--profile",
                "NT51923",
                "--dp",
                dpPath,
                "--tp",
                tpPath,
                "--bundle-parent",
                workspace.Root,
                "--bundle-name",
                "../invalid",
            ],
            TestContext.Current.CancellationToken);

        Assert.Equal(64, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains("bundle-destination.name.invalid", result.Error, StringComparison.Ordinal);
        Assert.Equal(2, Directory.EnumerateFiles(workspace.Root).Count());
        Assert.Empty(Directory.EnumerateDirectories(workspace.Root));
    }

    /// <summary>AB Merge delivers identical primary, A FlashCode and TPFW bytes in a bundle or as loose files.</summary>
    [Fact]
    public async Task AbMergeBuildCommitsBundleAndMatchingLooseArtifacts()
    {
        using var workspace = TempWorkspace.Create("nfc-cli-bundle-ab");
        string dpPath = workspace.Write("dp-ab.bin", new byte[0x80000]);
        string tpAPath = workspace.Write("tp-a.bin", CreateTpWithSingleBackup(0x40000, 0));
        string tpBPath = workspace.Write("tp-b.bin", CreateTpWithSingleBackup(0x40000, 0));
        string reportPath = workspace.PathFor("ab-bundle-report.json");

        string[] commonArgs =
        [
            "ab-merge", "build", "--profile", "NT51929", "--dp-ab", dpPath,
            "--tp-a", tpAPath, "--tp-b", tpBPath, "--include-a-flashcode",
        ];
        CliRunResult result = await CliTestHarness.RunAsync(
            [.. commonArgs, "--bundle-parent", workspace.Root, "--bundle-name", "ab_bundle", "--report", reportPath],
            TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        string bundleDirectory = Path.Combine(workspace.Root, "ab_bundle");
        Assert.Contains($"Bundle: {bundleDirectory}", result.Output, StringComparison.Ordinal);
        using var report = JsonDocument.Parse(
            await File.ReadAllTextAsync(reportPath, TestContext.Current.CancellationToken));
        JsonElement bundle = report.RootElement.GetProperty("BundleDelivery");
        Assert.Equal(bundleDirectory, bundle.GetProperty("ResolvedDirectory").GetString());
        JsonElement[] artifacts = [.. bundle.GetProperty("Artifacts").EnumerateArray()];
        Assert.Equal(6, artifacts.Length);
        Assert.Equal(
            ["output", "additional-delivery", "intermediate", "source", "source", "source"],
            [.. artifacts.Select(artifact => artifact.GetProperty("Role").GetString()!)]);
        JsonElement additional = Assert.Single(
            artifacts,
            artifact => artifact.GetProperty("Role").GetString() == "additional-delivery");
        Assert.Equal(
            CompiledAdditionalDelivery.AbAFlashCodeKind,
            additional.GetProperty("BindingId").GetString());
        Assert.True(File.Exists(Path.Combine(
            bundleDirectory,
            additional.GetProperty("DeliveredFileName").GetString()!)));
        JsonElement primary = Assert.Single(
            artifacts,
            artifact => artifact.GetProperty("Role").GetString() == "output");
        JsonElement intermediate = Assert.Single(artifacts,
            static artifact => artifact.GetProperty("Role").GetString() == "intermediate");
        JsonElement date = Assert.Single(report.RootElement.GetProperty("OutputNaming").GetProperty("Tokens").EnumerateArray(),
            static token => token.GetProperty("TokenId").GetString() == "date");
        Assert.Equal($"NT51929_TPFW_A_TA700_B_TA700_{date.GetProperty("Value").GetString()}.bin",
            intermediate.GetProperty("DeliveredFileName").GetString());
        Assert.True(File.Exists(Path.Combine(bundleDirectory, intermediate.GetProperty("DeliveredFileName").GetString()!)));
        byte[] primaryBytes = await File.ReadAllBytesAsync(
            Path.Combine(bundleDirectory, primary.GetProperty("DeliveredFileName").GetString()!),
            TestContext.Current.CancellationToken);
        byte[] additionalBytes = await File.ReadAllBytesAsync(
            Path.Combine(bundleDirectory, additional.GetProperty("DeliveredFileName").GetString()!),
            TestContext.Current.CancellationToken);
        JsonElement delivery = Assert.Single(
            report.RootElement.GetProperty("DeliveryArtifacts").EnumerateArray());
        Assert.Equal(CompiledAdditionalDelivery.AbAFlashCodeKind, delivery.GetProperty("DeliveryKind").GetString());
        Assert.Equal(0, delivery.GetProperty("SourceRange").GetProperty("Start").GetInt64());
        Assert.Equal(additionalBytes.LongLength, delivery.GetProperty("SourceRange").GetProperty("Length").GetInt64());
        Assert.True(primaryBytes.AsSpan(0, additionalBytes.Length).SequenceEqual(additionalBytes));
        Assert.Equal(
            Convert.ToHexStringLower(SHA256.HashData(additionalBytes)),
            delivery.GetProperty("Sha256").GetString());
        string[] remainingInputs =
        [
            .. Directory.EnumerateFiles(workspace.Root, "*.bin")
                .Order(StringComparer.Ordinal),
        ];
        Assert.Equal([dpPath, tpAPath, tpBPath], remainingInputs);

        string primaryPath = workspace.PathFor("loose/custom.bin");
        string looseReport = workspace.PathFor("loose.json");
        CliRunResult loose = await CliTestHarness.RunAsync(
            [.. commonArgs, "--loose-files", "--output", primaryPath, "--report", looseReport],
            TestContext.Current.CancellationToken);

        Assert.True(loose.ExitCode == 0, loose.Error);
        Assert.Empty(loose.Error);
        string directory = Path.GetDirectoryName(primaryPath)!;
        string additionalName = additional.GetProperty("DeliveredFileName").GetString()!;
        string intermediateName = intermediate.GetProperty("DeliveredFileName").GetString()!;
        Assert.Equal(3, Directory.EnumerateFiles(directory).Count());
        Assert.Equal(primaryBytes, await File.ReadAllBytesAsync(primaryPath, TestContext.Current.CancellationToken));
        Assert.Equal(additionalBytes, await File.ReadAllBytesAsync(
            Path.Combine(directory, additionalName), TestContext.Current.CancellationToken));
        Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(bundleDirectory, intermediateName), TestContext.Current.CancellationToken),
            await File.ReadAllBytesAsync(Path.Combine(directory, intermediateName), TestContext.Current.CancellationToken));
        using var looseJson = JsonDocument.Parse(await File.ReadAllTextAsync(looseReport, TestContext.Current.CancellationToken));
        Assert.Equal(delivery.GetRawText(), Assert.Single(looseJson.RootElement.GetProperty("DeliveryArtifacts").EnumerateArray()).GetRawText());
        string primaryHash = primary.GetProperty("Sha256").GetString()!;
        string expected = string.Join(Environment.NewLine,
            "Status: Succeeded", "Profile: nt51929-ab-merge (NT51929)", "Experience: ab-merge",
            "Output: custom.bin", $"Size: {primaryBytes.Length} bytes", $"SHA256: {primaryHash}",
            $"Committed: {primaryPath}",
            $"  intermediate: {Path.Combine(directory, intermediateName)} ({intermediate.GetProperty("Sha256").GetString()})",
            $"  additional-delivery: {Path.Combine(directory, additionalName)} ({additional.GetProperty("Sha256").GetString()})",
            $"Report: {looseReport}", string.Empty);
        Assert.Equal(expected, loose.Output);
    }

    /// <summary>One physical TP can fill both AB roles without collapsing logical inputs or duplicate delivery.</summary>
    [Fact]
    public async Task AbMergeSameTpBuildKeepsLogicalRolesAndDeduplicatesBundleSource()
    {
        using var sharedWorkspace = TempWorkspace.Create("nfc-cli-bundle-ab-shared-tp");
        using var distinctWorkspace = TempWorkspace.Create("nfc-cli-bundle-ab-distinct-equal-tp");
        byte[] dp = [.. Enumerable.Repeat((byte)0xA5, 0x80000)];
        byte[] tp = CreateTpWithSingleBackup(0x40000, 0x5A);
        (string sharedJson, string sharedBundle) = await BuildBundleAsync(
            sharedWorkspace,
            sameTpPath: true,
            dp,
            tp,
            "shared_bundle");
        (string distinctJson, string distinctBundle) = await BuildBundleAsync(
            distinctWorkspace,
            sameTpPath: false,
            dp,
            tp,
            "distinct_bundle");

        using var sharedReport = JsonDocument.Parse(sharedJson);
        using var distinctReport = JsonDocument.Parse(distinctJson);
        JsonElement[] inputs = [.. sharedReport.RootElement.GetProperty("Inputs").EnumerateArray()];
        Assert.Equal(
            [
                CompositionAddressSpaceIds.DpAbInput,
                CompositionAddressSpaceIds.TpAInput,
                CompositionAddressSpaceIds.TpBInput,
            ],
            [.. inputs.Select(input => input.GetProperty("AddressSpaceId").GetString()!)]);
        Assert.Equal(inputs[1].GetProperty("Sha256").GetString(), inputs[2].GetProperty("Sha256").GetString());
        Assert.Equal(
            distinctReport.RootElement.GetProperty("Inputs").EnumerateArray()
                .Select(input => input.GetProperty("Sha256").GetString()),
            inputs.Select(input => input.GetProperty("Sha256").GetString()));

        JsonElement[] artifacts =
        [
            .. sharedReport.RootElement.GetProperty("BundleDelivery")
                .GetProperty("Artifacts")
                .EnumerateArray(),
        ];
        Assert.Equal(
            ["output", "additional-delivery", "intermediate", "source", "source"],
            [.. artifacts.Select(artifact => artifact.GetProperty("Role").GetString()!)]);
        Assert.Equal(5, Directory.EnumerateFiles(sharedBundle).Count());
        JsonElement[] distinctArtifacts =
        [
            .. distinctReport.RootElement.GetProperty("BundleDelivery")
                .GetProperty("Artifacts")
                .EnumerateArray(),
        ];
        Assert.Equal(
            ["output", "additional-delivery", "intermediate", "source", "source", "source"],
            [.. distinctArtifacts.Select(artifact => artifact.GetProperty("Role").GetString()!)]);
        Assert.Equal(6, Directory.EnumerateFiles(distinctBundle).Count());
        Assert.Equal(
            [
                CompositionAddressSpaceIds.DpAbInput,
                CompositionAddressSpaceIds.TpAInput,
                CompositionAddressSpaceIds.TpBInput,
            ],
            [
                .. distinctArtifacts
                    .Where(artifact => artifact.GetProperty("Role").GetString() == "source")
                    .Select(source => source.GetProperty("BindingId").GetString()!),
            ]);
        JsonElement[] sources =
        [
            .. artifacts.Where(artifact => artifact.GetProperty("Role").GetString() == "source"),
        ];
        Assert.Equal(
            [CompositionAddressSpaceIds.DpAbInput, CompositionAddressSpaceIds.TpAInput],
            [.. sources.Select(source => source.GetProperty("BindingId").GetString()!)]);
        Assert.Equal(
            [inputs[0].GetProperty("Sha256").GetString(), inputs[1].GetProperty("Sha256").GetString()],
            sources.Select(source => source.GetProperty("Sha256").GetString()));
        foreach (JsonElement artifact in artifacts)
        {
            byte[] delivered = await ReadDeliveredAsync(sharedBundle, artifact);
            Assert.Equal(delivered.LongLength, artifact.GetProperty("Size").GetInt64());
            Assert.Equal(
                Convert.ToHexStringLower(SHA256.HashData(delivered)),
                artifact.GetProperty("Sha256").GetString());
        }
        Assert.Equal(dp, await ReadDeliveredAsync(sharedBundle, sources[0]));
        Assert.Equal(tp, await ReadDeliveredAsync(sharedBundle, sources[1]));

        JsonElement additional = Assert.Single(
            artifacts,
            artifact => artifact.GetProperty("Role").GetString() == "additional-delivery");
        Assert.Equal(
            CompiledAdditionalDelivery.AbAFlashCodeKind,
            additional.GetProperty("BindingId").GetString());
        JsonElement delivery = Assert.Single(
            sharedReport.RootElement.GetProperty("DeliveryArtifacts").EnumerateArray());
        Assert.Equal(
            CompiledAdditionalDelivery.AbAFlashCodeKind,
            delivery.GetProperty("DeliveryKind").GetString());
        Assert.Equal(0, delivery.GetProperty("SourceRange").GetProperty("Start").GetInt64());
        Assert.Equal(additional.GetProperty("Size").GetInt64(),
            delivery.GetProperty("SourceRange").GetProperty("Length").GetInt64());
        byte[] sharedOutput = await ReadDeliveredAsync(
            sharedBundle,
            Assert.Single(artifacts, artifact => artifact.GetProperty("Role").GetString() == "output"));
        byte[] sharedAdditional = await ReadDeliveredAsync(sharedBundle, additional);
        string additionalSha256 = Convert.ToHexStringLower(SHA256.HashData(sharedAdditional));
        Assert.Equal(sharedAdditional.LongLength, additional.GetProperty("Size").GetInt64());
        Assert.Equal(additionalSha256, additional.GetProperty("Sha256").GetString());
        Assert.Equal(additionalSha256, delivery.GetProperty("Sha256").GetString());
        Assert.True(sharedOutput.AsSpan(0, sharedAdditional.Length).SequenceEqual(sharedAdditional));
        byte[] distinctOutput = await ReadDeliveredAsync(
            distinctBundle,
            Assert.Single(distinctArtifacts, artifact => artifact.GetProperty("Role").GetString() == "output"));
        Assert.Equal(distinctOutput, sharedOutput);

        static async Task<(string ReportJson, string BundleDirectory)> BuildBundleAsync(
            TempWorkspace workspace,
            bool sameTpPath,
            byte[] dp,
            byte[] tp,
            string bundleName)
        {
            string dpPath = workspace.Write("dp-ab.bin", dp);
            string tpAPath = workspace.Write("tp-a.bin", tp);
            string tpBPath = sameTpPath
                ? tpAPath
                : workspace.Write("tp-b.bin", tp);
            string reportPath = workspace.PathFor("report.json");
            CliRunResult result = await CliTestHarness.RunAsync(
                [
                    "ab-merge",
                    "build",
                    "--profile",
                    "NT51929",
                    "--dp-ab",
                    dpPath,
                    "--tp-a",
                    tpAPath,
                    "--tp-b",
                    tpBPath,
                    "--bundle-parent",
                    workspace.Root,
                    "--bundle-name",
                    bundleName,
                    "--include-a-flashcode",
                    "--report",
                    reportPath,
                ],
                TestContext.Current.CancellationToken);
            Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
            string reportJson = await File.ReadAllTextAsync(
                reportPath,
                TestContext.Current.CancellationToken);
            return (reportJson, Path.Combine(workspace.Root, bundleName));
        }

        static Task<byte[]> ReadDeliveredAsync(string bundleDirectory, JsonElement artifact)
        {
            return File.ReadAllBytesAsync(
                Path.Combine(bundleDirectory, artifact.GetProperty("DeliveredFileName").GetString()!),
                TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Real AB29 inputs preserve the Golden primary and one copy per source identity, with or without A.</summary>
    [Theory]
    [InlineData(true, false, 4)]
    [InlineData(true, true, 5)]
    [InlineData(false, false, 5)]
    [InlineData(false, true, 6)]
    public async Task Ab29BundleReceiptsMatchDeliveredFilesAsync(bool sharedTp, bool includeA, int count)
    {
        using var workspace = TempWorkspace.Create("ab29-bundle");
        JsonElement golden = CanonicalGoldenTestData.LoadDirectCase("ab-merge", "nt51929-ab-t05-d06");
        string dp = CliGoldenByteEvidence.ArtifactPath(golden, "dp-ab-input");
        string tp = CliGoldenByteEvidence.ArtifactPath(golden, "tp-a-input");
        string tpB = sharedTp ? tp : workspace.Write("tp-b.bin", File.ReadAllBytes(tp));
        string[] selection = includeA ? ["--include-a-flashcode"] : [];
        CliGoldenByteEvidence.BuildEvidence build = await CliGoldenByteEvidence.BuildAsync(workspace, "bundle",
            ["ab-merge", "build", "--profile", "NT51929", "--dp-ab", dp, "--tp-a", tp, "--tp-b", tpB, .. selection],
            automaticName: true);

        CliGoldenByteEvidence.EqualGolden(golden, build.Bytes);
        string directory = Assert.Single(Directory.EnumerateDirectories(workspace.Root));
        JsonElement manifest = build.Report.GetProperty("BundleDelivery");
        Assert.Equal(workspace.PathFor("bundle"), directory);
        Assert.Equal(directory, manifest.GetProperty("ResolvedDirectory").GetString());
        Assert.Equal(count, Directory.EnumerateFiles(directory).Count());
        JsonElement[] artifacts = [.. manifest.GetProperty("Artifacts").EnumerateArray()];
        Assert.Equal(count, artifacts.Length);
        Assert.Equal(includeA, build.Report.TryGetProperty("DeliveryArtifacts", out JsonElement deliveries));
        Assert.Equal("output", artifacts[0].GetProperty("Role").GetString());
        JsonElement intermediate = artifacts[includeA ? 2 : 1];
        Assert.Equal("intermediate", intermediate.GetProperty("Role").GetString());
        JsonElement date = Assert.Single(build.Report.GetProperty("OutputNaming").GetProperty("Tokens").EnumerateArray(),
            static token => token.GetProperty("TokenId").GetString() == "date");
        string intermediateName = intermediate.GetProperty("DeliveredFileName").GetString()!;
        Assert.EndsWith($"_{date.GetProperty("Value").GetString()}.bin", intermediateName, StringComparison.Ordinal);
        CliGoldenByteEvidence.BuildEvidence dummy = await CliGoldenByteEvidence.BuildAsync(workspace, "dummy",
            ["ab-merge", "build", "--profile", "NT51929", "--dp-mode", "dummy", "--acknowledge-non-tp-ff",
                "--tp-a", tp, "--tp-b", tpB]);
        Assert.Equal(dummy.Bytes, File.ReadAllBytes(Path.Combine(directory, intermediateName)));
        string[] sources = sharedTp ? [dp, tp] : [dp, tp, tpB];
        int sourceIndex = 0;
        foreach (JsonElement artifact in artifacts)
        {
            string name = artifact.GetProperty("DeliveredFileName").GetString()!;
            byte[] bytes = await File.ReadAllBytesAsync(Path.Combine(directory, name), TestContext.Current.CancellationToken);
            Assert.Equal(bytes.LongLength, artifact.GetProperty("Size").GetInt64());
            Assert.Equal(CliGoldenByteEvidence.Hash(bytes), artifact.GetProperty("Sha256").GetString());
            if (artifact.GetProperty("Role").GetString() == "source")
            {
                string source = sources[sourceIndex++];
                Assert.Equal(Path.GetFileName(source), name);
                Assert.Equal(File.ReadAllBytes(source), bytes);
            }
        }
        Assert.Equal(sources.Length, sourceIndex);
        if (includeA)
        {
            JsonElement delivery = Assert.Single(deliveries.EnumerateArray());
            Assert.Equal("additional-delivery", artifacts[1].GetProperty("Role").GetString());
            string name = artifacts[1].GetProperty("DeliveredFileName").GetString()!;
            Assert.Equal(name, delivery.GetProperty("FileName").GetString());
            Assert.Equal(artifacts[1].GetProperty("Sha256").GetString(), delivery.GetProperty("Sha256").GetString());
            AssertAFlashCode(delivery, directory, build.Bytes, 0x40000);
        }
    }

    /// <summary>The AB-only bundle selection is never accepted by Preview.</summary>
    [Fact]
    public async Task AbAdditionalDeliveryIsRejectedForPreview()
    {
        CliRunResult result = await CliTestHarness.RunAsync(
            ["ab-merge", "preview", "--include-a-flashcode"],
            TestContext.Current.CancellationToken);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains(
            "--include-a-flashcode is available only for build",
            result.Error,
            StringComparison.Ordinal);
    }

    /// <summary>Opting in adds only the finished A bank and preserves both mandatory Normal outputs.</summary>
    [Theory]
    [InlineData("NT51950", "single", 1, 0x40000, false)]
    [InlineData("NT51950", "single", 1, 0x40000, true)]
    [InlineData("NT51950", "cascade", 2, 0x80000, false)]
    [InlineData("NT51950", "cascade", 2, 0x80000, true)]
    [InlineData("NT51951", null, 1, 0x80000, false)]
    [InlineData("NT51951", null, 1, 0x80000, true)]
    public async Task AbAdditionalDeliveryMatchesFinishedBankAsync(
        string icId, string? topology, byte count, int length, bool bundle)
    {
        ArgumentNullException.ThrowIfNull(icId);
        using var baseline = TempWorkspace.Create("ab-pair");
        using var selected = TempWorkspace.Create("ab-with-a");
        byte[] dp = new byte[2 * length];
        dp[0] = 0x31;
        dp[length] = 0x72;
        byte[] tp = AbMergeFormatRuntimeTests.CreateTp(0x84, count);
        string tpA = baseline.Write("inputs/tp-a.bin", tp);
        tp[0xB000] = 0x5A;
        string tpB = baseline.Write("inputs/tp-b.bin", tp);
        string[] selection = topology is null ? [] : ["--ab-topology", topology];
        string[] arguments = ["ab-merge", "build", "--profile", icId, .. selection,
            "--dp-ab", baseline.Write("inputs/dp-ab.bin", dp), "--tp-a", tpA, "--tp-b", tpB];

        CliGoldenByteEvidence.BuildEvidence withoutA = await CliGoldenByteEvidence.BuildAsync(
            baseline, "ab", arguments, automaticName: bundle);
        CliGoldenByteEvidence.BuildEvidence withA = await CliGoldenByteEvidence.BuildAsync(
            selected, "ab", [.. arguments, "--include-a-flashcode"], automaticName: bundle);

        string pairDirectory = bundle ? baseline.PathFor("ab") : baseline.Root;
        string selectedDirectory = bundle ? selected.PathFor("ab") : selected.Root;
        Assert.Equal(withoutA.Bytes, withA.Bytes);
        Assert.Equal(ReadTpFirmware(pairDirectory, withoutA.Report), ReadTpFirmware(selectedDirectory, withA.Report));
        Assert.False(withoutA.Report.TryGetProperty("DeliveryArtifacts", out _));
        Assert.Equal(bundle ? 5 : 2, Directory.EnumerateFiles(pairDirectory, "*.bin").Count());
        Assert.Equal(bundle ? 6 : 3, Directory.EnumerateFiles(selectedDirectory, "*.bin").Count());
        JsonElement delivery = Assert.Single(withA.Report.GetProperty("DeliveryArtifacts").EnumerateArray());
        Assert.False(File.Exists(Path.Combine(pairDirectory, delivery.GetProperty("FileName").GetString()!)));
        AssertAFlashCode(delivery, selectedDirectory, withA.Bytes, length);

        static byte[] ReadTpFirmware(string directory, JsonElement report)
        {
            JsonElement intermediate = Assert.Single(report.GetProperty("BundleDelivery").GetProperty("Artifacts").EnumerateArray(),
                static artifact => artifact.GetProperty("Role").GetString() == "intermediate");
            return File.ReadAllBytes(Path.Combine(directory, intermediate.GetProperty("DeliveredFileName").GetString()!));
        }
    }

    private static void AssertAFlashCode(JsonElement delivery, string directory, byte[] primary, int length)
    {
        Assert.Equal(CompiledAdditionalDelivery.AbAFlashCodeKind, delivery.GetProperty("DeliveryKind").GetString());
        Assert.Equal(length, delivery.GetProperty("Size").GetInt64());
        Assert.True(delivery.GetProperty("Committed").GetBoolean());
        string name = delivery.GetProperty("FileName").GetString()!;
        Assert.Equal(primary[..length], File.ReadAllBytes(Path.Combine(directory, name)));
    }

    /// <summary>Customized Merge bundle mode keeps the canonical static BIN without producing a loose duplicate.</summary>
    [Fact]
    public async Task GeneralMergeBuildCommitsBundleWithoutLooseOutput()
    {
        using var workspace = TempWorkspace.Create("nfc-cli-bundle-customized-merge");
        string sourcePath = workspace.Write("source.bin", [0x10, 0x11]);
        string reportPath = workspace.PathFor("general-bundle-report.json");

        CliRunResult result = await CliTestHarness.RunAsync(
            [
                "customized-merge",
                "build",
                "--profile",
                "NT51950",
                "--size",
                "0x4",
                "--mapping",
                $"0x0+0x1+0x2={sourcePath}",
                "--bundle-parent",
                workspace.Root,
                "--bundle-name",
                "general_bundle",
                "--report",
                reportPath,
            ],
            TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        string bundleDirectory = Path.Combine(workspace.Root, "general_bundle");
        using var report = JsonDocument.Parse(
            await File.ReadAllTextAsync(reportPath, TestContext.Current.CancellationToken));
        JsonElement[] artifacts =
        [
            .. report.RootElement.GetProperty("BundleDelivery")
                .GetProperty("Artifacts")
                .EnumerateArray(),
        ];
        string outputName = artifacts[0].GetProperty("DeliveredFileName").GetString()!;
        Assert.Equal(
            [0, 0x10, 0x11, 0],
            await File.ReadAllBytesAsync(
                Path.Combine(bundleDirectory, outputName),
                TestContext.Current.CancellationToken));
        Assert.False(File.Exists(Path.Combine(workspace.Root, outputName)));
    }

    /// <summary>CtrlRAM bundle delivery commits from the same readiness-bound accepted snapshot and retains base plus replacement inputs.</summary>
    [Fact]
    public async Task CtrlRamReplaceBuildCommitsReadinessBoundBundle()
    {
        using var workspace = TempWorkspace.Create("nfc-cli-bundle-ctrlram");
        ReplaceCliCommandTests.Nt51926SelectiveVnRegression fixture =
            ReplaceCliCommandTests.LoadNt51926SelectiveVnRegression();
        string basePath = CanonicalGoldenTestData.ArtifactPath(fixture.BaseArtifact);
        string vnPath = CanonicalGoldenTestData.ArtifactPath(fixture.VnArtifact);
        string expectedPath = CanonicalGoldenTestData.ArtifactPath(fixture.ExpectedArtifact);
        string reportPath = workspace.PathFor("ctrlram-bundle-report.json");

        CliRunResult result = await CliTestHarness.RunAsync(
            [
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
                "--bundle-parent",
                workspace.Root,
                "--bundle-name",
                "ctrlram_bundle",
                "--report",
                reportPath,
            ],
            TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        using var report = JsonDocument.Parse(
            await File.ReadAllTextAsync(reportPath, TestContext.Current.CancellationToken));
        JsonElement[] artifacts =
        [
            .. report.RootElement.GetProperty("BundleDelivery")
                .GetProperty("Artifacts")
                .EnumerateArray(),
        ];
        Assert.Equal(3, artifacts.Length);
        string outputName = artifacts[0].GetProperty("DeliveredFileName").GetString()!;
        Assert.Equal(
            await File.ReadAllBytesAsync(expectedPath, TestContext.Current.CancellationToken),
            await File.ReadAllBytesAsync(
                Path.Combine(workspace.Root, "ctrlram_bundle", outputName),
                TestContext.Current.CancellationToken));
    }

    private static byte[] CreateTpWithSingleBackup(int length, byte fill)
    {
        byte[] tp = new byte[length];
        tp.AsSpan().Fill(fill);
        tp[0] = 0xA7;
        tp[1] = 0x58;
        tp[0x17] = 1;
        "\0NVT"u8.CopyTo(tp.AsSpan(0xFFC));
        return tp;
    }
}
