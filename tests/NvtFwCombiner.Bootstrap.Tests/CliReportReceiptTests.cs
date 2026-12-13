using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>CLI regressions proving that a requested report never hides a committed Build receipt.</summary>
public sealed class CliReportReceiptTests
{
    /// <summary>Every live CLI route that can commit one composition output.</summary>
    public static TheoryData<string> BuildCommands =>
    [
        "standard-merge",
        "ab-merge",
        "general-merge",
        "ctrlram-replace",
    ];

    /// <summary>A successful committed Build writes the same report after its complete receipt.</summary>
    [Theory]
    [MemberData(nameof(BuildCommands))]
    public async Task CommittedBuildWritesReportAfterReceipt(string command)
    {
        ArgumentNullException.ThrowIfNull(command);
        using var workspace = TempWorkspace.Create("nfc-cli-report-receipt");
        string outputPath = workspace.PathFor("committed.bin");
        string reportPath = workspace.PathFor("committed-report.json");

        CliRunResult result = await CliTestHarness.RunAsync(
            [.. CreateArguments(command, "build", workspace), .. CreateExplicitOutput(command, outputPath), "--report", reportPath],
            TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        string sha256 = await AssertCommittedReceiptAsync(result.Output, outputPath);
        using JsonDocument report = JsonDocument.Parse(
            await File.ReadAllTextAsync(reportPath, TestContext.Current.CancellationToken));
        Assert.Equal(sha256, report.RootElement.GetProperty("Output").GetProperty("Sha256").GetString());
        if (command == "ab-merge")
        {
            JsonElement intermediate = Assert.Single(report.RootElement.GetProperty("BundleDelivery")
                .GetProperty("Artifacts").EnumerateArray(), static artifact => artifact.GetProperty("Role").GetString() == "intermediate");
            string path = workspace.PathFor(intermediate.GetProperty("DeliveredFileName").GetString()!);
            Assert.Equal(path, ReadReceiptArtifactFileName(result.Output, "intermediate"));
            Assert.DoesNotContain("Bundle:", result.Output, StringComparison.Ordinal);
            byte[] bytes = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
            Assert.Equal(CliGoldenByteEvidence.Hash(bytes), intermediate.GetProperty("Sha256").GetString());
        }
        int committedLine = result.Output.IndexOf($"Committed: {outputPath}", StringComparison.Ordinal);
        int reportLine = result.Output.IndexOf($"Report: {reportPath}", StringComparison.Ordinal);
        Assert.True(committedLine >= 0 && reportLine > committedLine, result.Output);
        Assert.DoesNotContain(
            CliCompositionRunSupport.CommittedReportFailedIssueCode,
            result.Error,
            StringComparison.Ordinal);
    }

    /// <summary>A report that cannot be written after commit leaves the committed receipt and reports a partial success.</summary>
    [Theory]
    [MemberData(nameof(BuildCommands))]
    public async Task CommittedBuildReceiptSurvivesReportWriteFailure(string command)
    {
        ArgumentNullException.ThrowIfNull(command);
        using var workspace = TempWorkspace.Create("nfc-cli-report-receipt-io");
        string outputPath = workspace.PathFor("committed.bin");
        string blockingFile = workspace.Write("not-a-directory", [0x42]);
        string reportPath = Path.Combine(blockingFile, "report.json");

        CliRunResult result = await CliTestHarness.RunAsync(
            [.. CreateArguments(command, "build", workspace), .. CreateExplicitOutput(command, outputPath), "--report", reportPath],
            TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        _ = await AssertCommittedReceiptAsync(result.Output, outputPath);
        AssertReportFailedAfterCommit(result.Output, result.Error, reportPath);
        Assert.False(File.Exists(reportPath));
        Assert.Equal(
            [0x42],
            await File.ReadAllBytesAsync(blockingFile, TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation after commit stops only the report; the committed receipt is still printed.</summary>
    [Theory]
    [MemberData(nameof(BuildCommands))]
    public async Task CommittedBuildReceiptSurvivesCancellationBeforeReport(string command)
    {
        ArgumentNullException.ThrowIfNull(command);
        using var workspace = TempWorkspace.Create("nfc-cli-report-receipt-cancel");
        string outputPath = workspace.PathFor("committed.bin");
        string reportPath = workspace.PathFor("canceled-report.json");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        using var output = new CancelAfterCommittedLineWriter(cancellation);
        using var error = new StringWriter();

        int exitCode = await CliApplication.RunAsync(
            [.. CreateArguments(command, "build", workspace), .. CreateExplicitOutput(command, outputPath), "--report", reportPath],
            output,
            error,
            () => workspace.PathFor("local-state"),
            cancellation.Token);

        Assert.True(cancellation.IsCancellationRequested);
        Assert.True(exitCode == 0, error + Environment.NewLine + output);
        _ = await AssertCommittedReceiptAsync(output.ToString(), outputPath);
        AssertReportFailedAfterCommit(output.ToString(), error.ToString(), reportPath);
        Assert.False(File.Exists(reportPath));
    }

    /// <summary>An atomic bundle Build prints its bundle receipt before a failing report.</summary>
    [Fact]
    public async Task CommittedBundleReceiptSurvivesReportWriteFailure()
    {
        using var workspace = TempWorkspace.Create("nfc-cli-report-receipt-bundle");
        string bundleParent = workspace.PathFor("bundles");
        _ = Directory.CreateDirectory(bundleParent);
        string blockingFile = workspace.Write("not-a-directory", [0x42]);
        string reportPath = Path.Combine(blockingFile, "report.json");

        CliRunResult result = await CliTestHarness.RunAsync(
            [
                .. CreateArguments("standard-merge", "build", workspace),
                "--bundle-parent",
                bundleParent,
                "--bundle-name",
                "receipt_bundle",
                "--report",
                reportPath,
            ],
            TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        string bundleDirectory = Path.Combine(bundleParent, "receipt_bundle");
        Assert.True(Directory.Exists(bundleDirectory));
        Assert.Contains("Committed: ", result.Output, StringComparison.Ordinal);
        Assert.Contains($"Bundle: {bundleDirectory}", result.Output, StringComparison.Ordinal);
        Assert.Contains("Bundle artifacts:", result.Output, StringComparison.Ordinal);
        AssertReportFailedAfterCommit(result.Output, result.Error, reportPath);
    }

    /// <summary>
    /// A report path naming the automatically named committed BIN, which only exists once the commit has
    /// created its bundle folder, is refused; the BIN keeps the printed bytes and SHA-256.
    /// </summary>
    [Theory]
    [InlineData("general-merge", "nt51950-general-merge.bin")]
    [InlineData("ctrlram-replace", "nt51926-ctrlram-replace.bin")]
    public async Task ReportNamingAutomaticCommittedOutputDoesNotOverwriteIt(
        string command,
        string automaticFileName)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(automaticFileName);
        using var workspace = TempWorkspace.Create("nfc-cli-report-receipt-alias");
        string bundleParent = workspace.PathFor("bundles");
        _ = Directory.CreateDirectory(bundleParent);
        string committedPath = Path.Combine(bundleParent, "auto_bundle", automaticFileName);

        CliRunResult result = await CliTestHarness.RunAsync(
            [
                .. CreateArguments(command, "build", workspace),
                "--bundle-parent",
                bundleParent,
                "--bundle-name",
                "auto_bundle",
                "--report",
                committedPath,
            ],
            TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        _ = await AssertCommittedReceiptAsync(result.Output, committedPath);
        AssertReportFailedAfterCommit(result.Output, result.Error, committedPath);
        Assert.Contains(
            "Report path must not overwrite committed firmware output.",
            result.Error,
            StringComparison.Ordinal);
    }

    /// <summary>A report naming the DP source copy inside the committed bundle is refused; the copy keeps its receipt SHA-256.</summary>
    [Fact]
    public async Task ReportNamingBundleSourceCopyDoesNotOverwriteIt()
    {
        using var workspace = TempWorkspace.Create("nfc-cli-report-receipt-bundle-source");
        string bundleParent = workspace.PathFor("bundles");
        _ = Directory.CreateDirectory(bundleParent);
        string sourceCopyPath = Path.Combine(bundleParent, "source_bundle", "dp.bin");

        CliRunResult result = await CliTestHarness.RunAsync(
            [
                .. CreateArguments("standard-merge", "build", workspace),
                "--bundle-parent",
                bundleParent,
                "--bundle-name",
                "source_bundle",
                "--report",
                sourceCopyPath,
            ],
            TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        await AssertBundleArtifactMatchesReceiptAsync(result.Output, "source", sourceCopyPath);
        Assert.Equal(
            CreateStandardMergeDp(),
            await File.ReadAllBytesAsync(sourceCopyPath, TestContext.Current.CancellationToken));
        AssertReportFailedAfterCommit(result.Output, result.Error, sourceCopyPath);
        Assert.Contains(
            "Report path must not overwrite committed bundle source artifact 'dp.bin'.",
            result.Error,
            StringComparison.Ordinal);
    }

    /// <summary>A report naming the bundled A-bank FlashCode additional delivery is refused; the file keeps its receipt SHA-256.</summary>
    [Fact]
    public async Task ReportNamingBundledAdditionalDeliveryDoesNotOverwriteIt()
    {
        using var workspace = TempWorkspace.Create("nfc-cli-report-receipt-bundle-delivery");
        string bundleParent = workspace.PathFor("bundles");
        _ = Directory.CreateDirectory(bundleParent);
        string[] arguments =
        [
            .. CreateArguments("ab-merge", "build", workspace),
            "--bundle-parent",
            bundleParent,
            "--include-a-flashcode",
        ];
        CliRunResult probe = await CliTestHarness.RunAsync(
            [.. arguments, "--bundle-name", "probe_bundle"],
            TestContext.Current.CancellationToken);
        Assert.True(probe.ExitCode == 0, probe.Error + Environment.NewLine + probe.Output);
        string deliveryFileName = ReadReceiptArtifactFileName(probe.Output, "additional-delivery");
        string deliveryPath = Path.Combine(bundleParent, "guarded_bundle", deliveryFileName);

        CliRunResult result = await CliTestHarness.RunAsync(
            [.. arguments, "--bundle-name", "guarded_bundle", "--report", deliveryPath],
            TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        await AssertBundleArtifactMatchesReceiptAsync(result.Output, "additional-delivery", deliveryPath);
        AssertReportFailedAfterCommit(result.Output, result.Error, deliveryPath);
        Assert.Contains(
            $"Report path must not overwrite committed bundle additional-delivery artifact '{deliveryFileName}'.",
            result.Error,
            StringComparison.Ordinal);
    }

    /// <summary>Real Standard and Replace inputs and the primary are protected before the CLI starts delivery.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ReportAliasesAreRejectedBeforeCommitAsync(bool replace, bool aliasOutput)
    {
        using TempWorkspace workspace = TempWorkspace.Create("cli-report-preflight");
        JsonElement fixture = replace
            ? CanonicalGoldenTestData.LoadDirectEvidenceCase("ctrlram-replace", "nt51927-2chip-self-20260705")
            : CanonicalGoldenTestData.LoadDirectCase("standard-merge", "nt51923-gen-flash");
        string source = CliGoldenByteEvidence.ArtifactPath(fixture, replace ? "replace-ctrlram-vn" : "dp-input");
        byte[] original = await File.ReadAllBytesAsync(source, TestContext.Current.CancellationToken);
        string input = workspace.Write(Path.GetFileName(source), original);
        string primary = workspace.PathFor("primary.bin");
        string[] arguments = replace
            ? ["ctrlram-replace", "build", "--profile", "NT51927", "--ic-num", "2",
                "--base", CliGoldenByteEvidence.ArtifactPath(fixture, "reference-base"), "--ctrlram", $"replace-ctrlram-vn={input}"]
            : ["standard-merge", "build", "--profile", "NT51923",
                "--dp", input, "--tp", CliGoldenByteEvidence.ArtifactPath(fixture, "tp-input")];

        CliRunResult result = await CliTestHarness.RunAsync(
            [.. arguments, "--output", primary, "--report", aliasOutput ? primary : input], TestContext.Current.CancellationToken);

        Assert.Equal(70, result.ExitCode);
        Assert.Contains(aliasOutput ? "Report path must not overwrite built firmware output" : "Report path must not overwrite input artifact",
            result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Committed:", result.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(primary));
        Assert.Equal(original, await File.ReadAllBytesAsync(input, TestContext.Current.CancellationToken));
    }

    /// <summary>The CLI protects a loose A before commit and when the primary pair also has a manifest.</summary>
    [Fact]
    public async Task CliOutputAndReportProtectionParity()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-loose-report");
        JsonElement golden = CanonicalGoldenTestData.LoadDirectCase("ab-merge", "nt51929-ab-t05-d06");
        string tp = CliGoldenByteEvidence.ArtifactPath(golden, CompositionAddressSpaceIds.TpAInput);
        Dictionary<string, string> inputs = new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpAbInput] = CliGoldenByteEvidence.ArtifactPath(golden, CompositionAddressSpaceIds.DpAbInput),
            [CompositionAddressSpaceIds.TpAInput] = tp,
            [CompositionAddressSpaceIds.TpBInput] = tp,
        };
        string primary = workspace.PathFor("normal.bin");
        string additional = workspace.PathFor("a.bin");
        CancellationToken token = TestContext.Current.CancellationToken;
        ArgumentException refusal = await Assert.ThrowsAsync<ArgumentException>(() =>
            AbMergeTestSupport.RunAsync(BootstrapTestHost.Services, "NT51929", inputs, true, token,
                outputPath: primary, aFlashCodeOutputPath: additional, reportPath: additional).AsTask());
        Assert.Contains("A FlashCode output path must not overwrite CLI report.", refusal.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));

        CompositionRunResult run = await AbMergeTestSupport.RunAsync(BootstrapTestHost.Services, "NT51929", inputs,
            true, token, outputPath: primary, aFlashCodeOutputPath: additional);
        Assert.True(run.Succeeded && run.IsDeliveryComplete, CompositionRunReportJson.Serialize(run));
        CompositionDeliveryArtifact delivered = Assert.Single(run.DeliveryArtifacts);
        Assert.Equal(CompiledAdditionalDelivery.AbAFlashCodeKind, delivered.DeliveryKind);
        Assert.Equal(additional, delivered.OutputPath);
        using StringWriter output = new(CultureInfo.InvariantCulture);
        using StringWriter error = new(CultureInfo.InvariantCulture);

        await CliCompositionRunSupport.WriteReportJsonAsync(run, additional, null,
            () => CliCompositionRunSupport.PrintCommittedOutputAsync(run, output), output, error, token);

        AssertReportFailedAfterCommit(output.ToString(), error.ToString(), additional);
        Assert.Contains($"Report path must not overwrite committed {delivered.DeliveryKind} delivery '{delivered.OutputFileName}'.",
            error.ToString(), StringComparison.Ordinal);
        Assert.Contains($"Committed: {primary}", output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Bundle:", output.ToString(), StringComparison.Ordinal);
        Assert.Contains($"  additional-delivery: {additional} ({delivered.Sha256})", output.ToString(), StringComparison.Ordinal);
        byte[] expected = await File.ReadAllBytesAsync(primary, token);
        CliGoldenByteEvidence.EqualGolden(golden, expected);
        byte[] actual = await File.ReadAllBytesAsync(additional, token);
        Assert.Equal(expected[..0x40000], actual);
        Assert.Equal(actual.LongLength, delivered.OutputSize);
        Assert.Equal(CliGoldenByteEvidence.Hash(actual), delivered.Sha256);
        Assert.Equal(3, Directory.EnumerateFiles(workspace.Root).Count());
    }

    /// <summary>Without a committed output the report still precedes the result and its failure keeps the existing software-error exit.</summary>
    [Fact]
    public async Task PreviewReportWriteFailureKeepsPreCommitBehavior()
    {
        using var workspace = TempWorkspace.Create("nfc-cli-report-receipt-preview");
        string blockingFile = workspace.Write("not-a-directory", [0x42]);
        string reportPath = Path.Combine(blockingFile, "report.json");

        CliRunResult result = await CliTestHarness.RunAsync(
            [.. CreateArguments("standard-merge", "preview", workspace), "--report", reportPath],
            TestContext.Current.CancellationToken);

        Assert.Equal(70, result.ExitCode);
        Assert.StartsWith("error: ", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Status:", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain(
            CliCompositionRunSupport.CommittedReportFailedIssueCode,
            result.Error,
            StringComparison.Ordinal);
    }

    /// <summary>Normal AB Merge delivers a bundle by default; an explicit output path requires loose files (ADR 0050).</summary>
    private static string[] CreateExplicitOutput(string command, string outputPath)
    {
        return command == "ab-merge"
            ? ["--loose-files", "--output", outputPath]
            : ["--output", outputPath];
    }

    private static string[] CreateArguments(string command, string action, TempWorkspace workspace)
    {
        return command switch
        {
            "standard-merge" =>
            [
                command, action, "--profile", "NT51923",
                "--dp", workspace.Write("dp.bin", CreateStandardMergeDp()),
                "--tp", workspace.Write("tp.bin", CreateStandardMergeTp()),
            ],
            "ab-merge" =>
            [
                command, action, "--profile", "NT51929",
                "--dp-ab", workspace.Write("dp-ab.bin", new byte[0x80000]),
                "--tp-a", workspace.Write("tp-a.bin", CreateAbTp()),
                "--tp-b", workspace.Write("tp-b.bin", CreateAbTp()),
            ],
            "general-merge" =>
            [
                command, action, "--profile", "NT51950", "--size", "0x4",
                "--mapping", $"0x0+0x1+0x2={workspace.Write("source.bin", [0x10, 0x11])}",
            ],
            "ctrlram-replace" => CreateCtrlRamArguments(action),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, "Unknown build command."),
        };
    }

    private static string[] CreateCtrlRamArguments(string action)
    {
        ReplaceCliCommandTests.Nt51926SelectiveVnRegression fixture =
            ReplaceCliCommandTests.LoadNt51926SelectiveVnRegression();
        return
        [
            "ctrlram-replace", action, "--profile", "NT51926", "--ic-num", "cascade",
            "--base", CanonicalGoldenTestData.ArtifactPath(fixture.BaseArtifact),
            "--ctrlram", $"replace-ctrlram-vn={CanonicalGoldenTestData.ArtifactPath(fixture.VnArtifact)}",
        ];
    }

    private static async Task<string> AssertCommittedReceiptAsync(string output, string outputPath)
    {
        byte[] committed = await File.ReadAllBytesAsync(outputPath, TestContext.Current.CancellationToken);
        string sha256 = Convert.ToHexStringLower(SHA256.HashData(committed));
        Assert.NotEmpty(committed);
        Assert.Contains($"Output: {Path.GetFileName(outputPath)}", output, StringComparison.Ordinal);
        Assert.Contains(
            $"Size: {committed.LongLength.ToString(CultureInfo.InvariantCulture)} bytes",
            output,
            StringComparison.Ordinal);
        Assert.Contains($"SHA256: {sha256}", output, StringComparison.Ordinal);
        Assert.Contains($"Committed: {outputPath}", output, StringComparison.Ordinal);
        return sha256;
    }

    private static async Task AssertBundleArtifactMatchesReceiptAsync(string output, string role, string artifactPath)
    {
        byte[] delivered = await File.ReadAllBytesAsync(artifactPath, TestContext.Current.CancellationToken);
        Assert.Contains(
            $"  {role}: {Path.GetFileName(artifactPath)} ({Convert.ToHexStringLower(SHA256.HashData(delivered))})",
            output,
            StringComparison.Ordinal);
    }

    private static string ReadReceiptArtifactFileName(string output, string role)
    {
        string prefix = $"  {role}: ";
        string line = Assert.Single(
            output.ReplaceLineEndings("\n").Split('\n'),
            candidate => candidate.StartsWith(prefix, StringComparison.Ordinal));
        return line[prefix.Length..line.LastIndexOf(" (", StringComparison.Ordinal)];
    }

    private static void AssertReportFailedAfterCommit(string output, string error, string reportPath)
    {
        Assert.Contains(
            $"  {CliCompositionRunSupport.CommittedReportFailedIssueCode}: Partial success: ",
            error,
            StringComparison.Ordinal);
        Assert.Contains($"'{reportPath}'", error, StringComparison.Ordinal);
        Assert.DoesNotContain("error:", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Report:", output, StringComparison.Ordinal);
    }

    private static byte[] CreateStandardMergeDp()
    {
        byte[] dp = new byte[0x40000];
        const int dpcmiStart = 0x3E000 + 20;
        dp[dpcmiStart + 1] = 0xB6;
        dp[dpcmiStart + 2] = 0xD4;
        return dp;
    }

    private static byte[] CreateStandardMergeTp()
    {
        byte[] tp = CreateAbTp(0x3C000);
        tp[17] = 0xC9;
        return tp;
    }

    private static byte[] CreateAbTp(int length = 0x40000)
    {
        byte[] tp = new byte[length];
        tp[0] = 0xA7;
        tp[1] = 0x58;
        tp[0x17] = 1;
        "\0NVT"u8.CopyTo(tp.AsSpan(0xFFC));
        return tp;
    }

    /// <summary>Requests cancellation once the committed receipt line has been printed.</summary>
    private sealed class CancelAfterCommittedLineWriter(CancellationTokenSource cancellation) : StringWriter(CultureInfo.InvariantCulture)
    {
        public override async Task WriteLineAsync(string? value)
        {
            await base.WriteLineAsync(value).ConfigureAwait(false);
            if (value?.StartsWith("Committed: ", StringComparison.Ordinal) == true)
            {
                await cancellation.CancelAsync().ConfigureAwait(false);
            }
        }
    }
}
