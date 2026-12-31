using static NvtFwCombiner.Bootstrap.Tests.StandardMergeTestSupport;
using System.Text.Json;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>CLI tests for Standard Merge command groups.</summary>
public sealed class StandardMergeCliCommandTests
{
    /// <summary>The CLI passes one captured DP and the complete selected set before reading other inputs.</summary>
    [Fact]
    public async Task DeclarationReadyCliUsesCapturedDpSelectionBeforeRemainingReads()
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = [1, 2, 3, 4];
        string dpPath = workspace.Write("captured-dp.bin", dp);
        string missingTpPath = workspace.PathFor("not-read-yet-tp.bin");
        CompositionHostServices host = BootstrapTestHost.Services;
        ICompositionCapabilityExperience capabilities =
            DispatchProxy.Create<ICompositionCapabilityExperience, CapturedCliProxy>();
        ((CapturedCliProxy)capabilities).Target = host.CompositionCapabilityExperience;
        ((CapturedCliProxy)capabilities).Intercept = (method, result, _) =>
        {
            return method.Name == nameof(ICompositionCapabilityExperience.GetStandardMergeProfileSummaries)
                ? ((IReadOnlyList<CapabilityProfileSummary>)result!).Select(summary =>
                    summary.IcId == "NT51950"
                        ? summary with { CompileSucceeded = false, DeclarationReady = true }
                        : summary).ToArray()
                : result;
        };
        IStandardMergeAuthoring authoring =
            DispatchProxy.Create<IStandardMergeAuthoring, CapturedCliProxy>();
        CapturedCliProxy authoringProxy = (CapturedCliProxy)authoring;
        authoringProxy.Target = host.StandardMergeAuthoring;
        int capturedCalls = 0;
        authoringProxy.Intercept = (method, result, args) =>
        {
            if (method.Name != nameof(IStandardMergeAuthoring.ResolveCapturedDpSelection))
            {
                return result;
            }
            capturedCalls++;
            GoldenAssert.AssertEqualsGolden(dp, ((ReadOnlyMemory<byte>)args![1]!).ToArray());
            Assert.Equal([CompositionAddressSpaceIds.DpInput, CompositionAddressSpaceIds.TpInput],
                ((IReadOnlyCollection<string>)args[2]!).Order(StringComparer.Ordinal));
            CompiledAuthoringSelectionSnapshot pending = host.StandardMergeAuthoring
                .GetAuthoringSnapshot("NT51950",
                    [CompositionAddressSpaceIds.DpInput, CompositionAddressSpaceIds.TpInput],
                    new Dictionary<string, FileStamp>(StringComparer.Ordinal),
                    new AuthoringRevision(1));
            return pending with
            {
                Issues = [new CompositionIssue(
                    "test.captured-dp-dispatched",
                    "Captured DP selection reached the authoring port.")],
            };
        };
        var services = new CliCompositionServices(
            capabilities, host.SavedRuleAuthoring, authoring,
            host.AbMergeAuthoring, host.CtrlRamAuthoring, host.GeneralAuthoring,
            host.CompositionOutputNaming, host.CompositionExecution, host.ReadVendorOptions);
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await CliApplication.RunStandardMergeAsync(
            services, host.LocalFiles,
            ["preview", "--profile", "NT51950", "--dp", dpPath,
                "--tp", missingTpPath],
            output, error, TestContext.Current.CancellationToken);

        Assert.Equal(70, exitCode);
        Assert.Equal(1, capturedCalls);
        Assert.Contains("test.captured-dp-dispatched", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("not-read-yet-tp.bin", error.ToString(), StringComparison.Ordinal);
    }

    /// <summary>Test-only interface decorator that intercepts one declared host method.</summary>
    public class CapturedCliProxy : DispatchProxy
    {
        /// <summary>Original production port.</summary>
        public object Target { get; set; } = null!;

        /// <summary>Optional projection after the original method is called.</summary>
        public Func<MethodInfo, object?, object?[]?, object?>? Intercept { get; set; }

        /// <inheritdoc />
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            MethodInfo method = targetMethod ?? throw new ArgumentNullException(nameof(targetMethod));
            if (method.Name == nameof(IStandardMergeAuthoring.ResolveCapturedDpSelection))
            {
                return Intercept?.Invoke(method, null, args) ??
                    throw new InvalidOperationException("Captured test interception is required.");
            }
            object? result;
            try
            {
                result = method.Invoke(Target, args);
            }
            catch (TargetInvocationException exception) when (exception.InnerException is not null)
            {
                ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
                throw;
            }
            return Intercept?.Invoke(method, result, args) ?? result;
        }
    }
    /// <summary>Verifies Standard Merge preview can export a structured JSON report.</summary>
    [Theory]
    [InlineData("NT51923")]
    [InlineData("51923")]
    [InlineData("nt51923-standard-merge-gen-flash")]
    public async Task StandardMergePreviewWritesReportJson(string profileSelector)
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x40000];
        byte[] tp = new byte[0x3C000];
        dp[0x3E000] = 0x11;
        tp[0] = 0x22;
        StampValidSingleIcFirmwareConfig(tp);
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", tp);
        string report = workspace.PathFor("standard-report.json");

        CliRunResult result = await RunCliAsync([
            "standard-merge",
            "preview",
            "--profile",
            profileSelector,
            "--dp",
            dpPath,
            "--tp",
            tpPath,
            "--report",
            report,
        ]);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Status: Succeeded", result.Output, StringComparison.Ordinal);
        Assert.Contains("Report:", result.Output, StringComparison.Ordinal);
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(
            report,
            TestContext.Current.CancellationToken));
        JsonElement root = document.RootElement;
        Assert.Equal("nt51923-standard-merge-gen-flash", root.GetProperty("ProfileId").GetString());
        Assert.Equal("NT51923", root.GetProperty("IcId").GetString());
        Assert.Equal("standard-merge", root.GetProperty("ExperienceId").GetString());
        Assert.Equal(2, root.GetProperty("Operations").GetArrayLength());
        Assert.Equal("copy-tp", root.GetProperty("Operations")[0].GetProperty("OperationId").GetString());
    }

    /// <summary>NT51925 selects its Standard map from the TP Common FW version through the CLI.</summary>
    [Theory]
    [InlineData(1, "nt51925-standard-merge-256k")]
    [InlineData(2, "nt51925-standard-merge-fw2-256k")]
    public async Task StandardMergePreviewSelectsNt51925MapFromTpCommonFwVersion(byte major, string expectedMap)
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x40000];
        dp[0x3E001] = 0x71;
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", Nt51925MapClassificationTests.CreateReference(major, 0x30000));
        string report = workspace.PathFor("nt51925-report.json");

        CliRunResult result = await RunCliAsync(
        [
            "standard-merge",
            "preview",
            "--profile",
            "NT51925",
            "--dp",
            dpPath,
            "--tp",
            tpPath,
            "--report",
            report,
        ]);

        Assert.True(result.ExitCode == 0, result.Output + result.Error);
        Assert.Contains("Status: Succeeded", result.Output, StringComparison.Ordinal);
        string json = await File.ReadAllTextAsync(report, TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);
        Assert.Equal("NT51925", document.RootElement.GetProperty("IcId").GetString());
        Assert.Contains(expectedMap, json, StringComparison.Ordinal);
    }

    /// <summary>Verifies the packaged NT51923 V2 profile accepts a caller-selected plain output path through the Standard Merge CLI.</summary>
    [Fact]
    public async Task StandardMergeBuildWritesCallerOutputThroughNt51923V2Profile()
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x40000];
        byte[] tp = new byte[0x3C000];
        dp[0x3E000] = 0x11;
        tp[0] = 0x22;
        StampValidSingleIcFirmwareConfig(tp);
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", tp);
        string outputPath = workspace.PathFor("caller-output.bin");
        string reportPath = workspace.PathFor("caller-output-report.json");

        CliRunResult result = await RunCliAsync(
        [
            "standard-merge",
            "build",
            "--profile",
            "NT51923",
            "--dp",
            dpPath,
            "--tp",
            tpPath,
            "--output",
            outputPath,
            "--report",
            reportPath,
        ]);

        Assert.Equal(0, result.ExitCode);
        Assert.True(File.Exists(outputPath));
        byte[] output = await File.ReadAllBytesAsync(outputPath, TestContext.Current.CancellationToken);
        Assert.Equal(0x40000, output.Length);
        GoldenAssert.AssertValueEqualsGolden(0x22, output[0]);
        GoldenAssert.AssertValueEqualsGolden(0x11, output[0x3E000]);
        using JsonDocument report = JsonDocument.Parse(
            await File.ReadAllTextAsync(
                reportPath,
                TestContext.Current.CancellationToken));
        JsonElement naming = report.RootElement.GetProperty("OutputNaming");
        Assert.Equal("caller-output.bin", naming.GetProperty("ActualFileName").GetString());
        Assert.True(naming.GetProperty("IsExplicitOverride").GetBoolean());
    }

    /// <summary>
    /// Omitting --output commits the profile-rendered v0.9.15-compatible name
    /// and records the same non-override name in the typed report.
    /// </summary>
    [Fact]
    public async Task StandardMergeBuildWithoutOutputUsesCanonicalAutomaticNameAndReport()
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x40000];
        byte[] tp = new byte[0x3C000];
        const int dpcmiStart = 0x3E000 + 20;
        dp[dpcmiStart + 1] = 0xB6;
        dp[dpcmiStart + 2] = 0xD4;
        tp[0] = 0xA7;
        tp[1] = 0x58;
        tp[17] = 0xC9;
        tp[FirmwareConfigLayout.ChipNumberOffset] = 1;
        tp[4092] = 0x00;
        tp[4093] = 0x4E;
        tp[4094] = 0x56;
        tp[4095] = 0x54;
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", tp);
        string reportPath = workspace.PathFor("automatic-name-report.json");
        string expectedFileName =
            $"NT51923_FlashCode_DB60DTA7C9_{TimeProvider.System.GetLocalNow():yyyyMMdd}.bin";
        string expectedPath = Path.GetFullPath(expectedFileName);
        Assert.False(File.Exists(expectedPath));

        try
        {
            CliRunResult result = await RunCliAsync(
            [
                "standard-merge",
                "build",
                "--profile",
                "NT51923",
                "--dp",
                dpPath,
                "--tp",
                tpPath,
                "--report",
                reportPath,
            ]);

            Assert.Equal(0, result.ExitCode);
            Assert.Contains($"Output: {expectedFileName}", result.Output, StringComparison.Ordinal);
            Assert.True(File.Exists(expectedPath));
            using JsonDocument report = JsonDocument.Parse(
                await File.ReadAllTextAsync(
                    reportPath,
                    TestContext.Current.CancellationToken));
            JsonElement root = report.RootElement;
            JsonElement naming = root.GetProperty("OutputNaming");
            Assert.Equal(expectedFileName, naming.GetProperty("AutomaticFileName").GetString());
            Assert.Equal(expectedFileName, naming.GetProperty("ActualFileName").GetString());
            Assert.False(naming.GetProperty("IsExplicitOverride").GetBoolean());
        }
        finally
        {
            if (File.Exists(expectedPath))
            {
                File.Delete(expectedPath);
            }
        }
    }

    /// <summary>Verifies the packaged NT51929 V2 profile accepts a caller-selected plain output path through the Standard Merge CLI.</summary>
    [Fact]
    public async Task StandardMergeBuildWritesCallerOutputThroughNt51929V2Profile()
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x40000];
        byte[] tp = new byte[0x40000];
        dp[0] = 0x11;
        tp[0x7000] = 0x22;
        StampValidSingleIcFirmwareConfig(tp);
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", tp);
        string outputPath = workspace.PathFor("caller-output.bin");

        CliRunResult result = await RunCliAsync(
        [
            "standard-merge",
            "build",
            "--profile",
            "NT51929",
            "--dp",
            dpPath,
            "--tp",
            tpPath,
            "--output",
            outputPath,
        ]);

        Assert.True(BootstrapTestHost.Services.StandardMergeAuthoring.IsSupported("NT51929"));
        Assert.Equal(0, result.ExitCode);
        Assert.True(File.Exists(outputPath));
        byte[] output = await File.ReadAllBytesAsync(outputPath, TestContext.Current.CancellationToken);
        Assert.Equal(0x40000, output.Length);
        GoldenAssert.AssertValueEqualsGolden(0x11, output[0]);
        GoldenAssert.AssertValueEqualsGolden(0x22, output[0x7000]);
    }

    /// <summary>Verifies the NT51917 alias and NT51927 direct V2 routes accept their approved two-mebibyte DP container without an extraction warning.</summary>
    [Theory]
    [InlineData("NT51917")]
    [InlineData("NT51927")]
    public async Task StandardMergeBuildWritesCallerOutputThroughNt51927FamilyV2Profile(string icId)
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x200000];
        byte[] tp = new byte[0x35000];
        dp[0x3C000] = 0x11;
        tp[0] = 0x22;
        StampValidSingleIcFirmwareConfig(tp);
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", tp);
        string outputPath = workspace.PathFor("caller-output.bin");

        CliRunResult result = await RunCliAsync(
        [
            "standard-merge",
            "build",
            "--profile",
            icId,
            "--dp",
            dpPath,
            "--tp",
            tpPath,
            "--output",
            outputPath,
        ]);

        Assert.Equal(0, result.ExitCode);
        Assert.DoesNotContain("Issues:", result.Output, StringComparison.Ordinal);
        Assert.True(File.Exists(outputPath));
        byte[] output = await File.ReadAllBytesAsync(outputPath, TestContext.Current.CancellationToken);
        Assert.Equal(0x40000, output.Length);
        GoldenAssert.AssertValueEqualsGolden(0x22, output[0]);
        GoldenAssert.AssertValueEqualsGolden(0x11, output[0x3C000]);
    }

    /// <summary>Verifies the NT51928 V2 profile binds the required LDC BIN through the generic Standard Merge CLI.</summary>
    [Fact]
    public async Task StandardMergeBuildWritesCallerOutputThroughNt51928V2ProfileWithLdc()
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x80000];
        byte[] tp = new byte[0x35000];
        byte[] ld = new byte[0x80000];
        dp[0x3C000] = 0x11;
        tp[0] = 0x22;
        StampValidSingleIcFirmwareConfig(tp);
        ld[0x40000] = 0x33;
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", tp);
        string ldPath = workspace.Write("ld.bin", ld);
        string outputPath = workspace.PathFor("caller-output.bin");

        CliRunResult result = await RunCliAsync(
        [
            "standard-merge",
            "build",
            "--profile",
            "NT51928",
            "--dp",
            dpPath,
            "--tp",
            tpPath,
            "--ldc",
            ldPath,
            "--output",
            outputPath,
        ]);

        Assert.Equal(0, result.ExitCode);
        Assert.True(File.Exists(outputPath));
        byte[] output = await File.ReadAllBytesAsync(outputPath, TestContext.Current.CancellationToken);
        Assert.Equal(0x80000, output.Length);
        GoldenAssert.AssertValueEqualsGolden(0x22, output[0]);
        GoldenAssert.AssertValueEqualsGolden(0x11, output[0x3C000]);
        GoldenAssert.AssertValueEqualsGolden(0x33, output[0x40000]);
    }

    /// <summary>Verifies omitted NT51928 LDC selects the 256-KiB Initial-Code/TP variant.</summary>
    [Fact]
    public async Task StandardMergePreviewAcceptsOmittedLdcForNt51928V2Profile()
    {
        using var workspace = TempWorkspace.Create();
        string dpPath = workspace.Write("dp.bin", new byte[0x40000]);
        byte[] tp = new byte[0x35000];
        StampValidSingleIcFirmwareConfig(tp);
        string tpPath = workspace.Write("tp.bin", tp);

        CliRunResult result = await RunCliAsync(
        [
            "standard-merge",
            "preview",
            "--profile",
            "NT51928",
            "--dp",
            dpPath,
            "--tp",
            tpPath,
        ]);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("DP_UNIFORM_CONTENT_WARNING", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("TP_UNIFORM_CONTENT_WARNING", result.Error, StringComparison.Ordinal);
        Assert.Contains("Size: 262144 bytes", result.Output, StringComparison.Ordinal);
    }

    /// <summary>Unknown Standard Merge selectors remain a usage error.</summary>
    [Fact]
    public async Task StandardMergePreviewRejectsUnknownProfile()
    {
        CliRunResult result = await RunCliAsync([
            "standard-merge",
            "preview",
            "--profile",
            "NT00000",
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains("unknown standard merge profile 'NT00000'", result.Error, StringComparison.Ordinal);
    }

    /// <summary>Required input validation still runs before DP-length specialization.</summary>
    [Fact]
    public async Task StandardMergePreviewRejectsMissingRequiredInput()
    {
        using var workspace = TempWorkspace.Create();
        string dpPath = workspace.Write("dp.bin", new byte[0x40000]);

        CliRunResult result = await RunCliAsync([
            "standard-merge",
            "preview",
            "--profile",
            "51950",
            "--dp",
            dpPath,
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains("--tp is required for address space 'tp-input'", result.Error, StringComparison.Ordinal);
    }

    /// <summary>DP Perspective read failures retain the adapter's missing-versus-unreadable classification.</summary>
    [Theory]
    [InlineData("51950")]
    [InlineData("51951")]
    public async Task StandardMergePreviewClassifiesDpPerspectiveReadFailure(string profileSelector)
    {
        using var workspace = TempWorkspace.Create();
        string missingDpPath = workspace.PathFor("missing-dp.bin");
        string tpPath = workspace.Write("tp.bin", new byte[0x3C000]);

        CliRunResult result = await RunCliAsync([
            "standard-merge",
            "preview",
            "--profile",
            profileSelector,
            "--dp",
            missingDpPath,
            "--tp",
            tpPath,
        ]);

        Assert.Equal(70, result.ExitCode);
        Assert.Contains("input.artifact.read-failed [dp-input]", result.Error, StringComparison.Ordinal);
        Assert.Contains("Selected DP BIN path does not exist", result.Error, StringComparison.Ordinal);

        CliRunResult unreadable = await RunCliAsync([
            "standard-merge",
            "preview",
            "--profile",
            profileSelector,
            "--dp",
            workspace.Root,
            "--tp",
            tpPath,
        ]);

        Assert.Equal(70, unreadable.ExitCode);
        Assert.Contains("input.artifact.read-failed [dp-input]", unreadable.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Selected DP BIN path does not exist", unreadable.Error, StringComparison.Ordinal);
    }

    /// <summary>Workbench DP Perspective runs surface the same stable missing-input issue as the CLI.</summary>
    [Theory]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public async Task WorkbenchStandardMergeReportsMissingDpPerspectiveFile(string icId)
    {
        using var workspace = TempWorkspace.Create();
        string missingDpPath = workspace.PathFor("missing-dp.bin");
        string tpPath = workspace.Write("tp.bin", new byte[0x30000]);

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            StandardMergeTestSupport.RunAsync(BootstrapTestHost.Services,
                icId,
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["dp-input"] = missingDpPath,
                    ["tp-input"] = tpPath,
                },
                build: false,
                TestContext.Current.CancellationToken).AsTask());

        Assert.Contains("input.artifact.read-failed", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Selected DP BIN path does not exist", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>Inputs outside the compiled profile summary remain rejected.</summary>
    [Fact]
    public async Task StandardMergePreviewRejectsUnusedInput()
    {
        using var workspace = TempWorkspace.Create();
        string dpPath = workspace.Write("dp.bin", new byte[0x40000]);
        string tpPath = workspace.Write("tp.bin", new byte[0x3C000]);
        string ldPath = workspace.Write("ld.bin", [0x11]);

        CliRunResult result = await RunCliAsync([
            "standard-merge",
            "preview",
            "--profile",
            "51923",
            "--dp",
            dpPath,
            "--tp",
            tpPath,
            "--ldc",
            ldPath,
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains("--ldc is not used by this profile", result.Error, StringComparison.Ordinal);
    }

    /// <summary>Rejects report paths that would overwrite an input BIN.</summary>
    [Fact]
    public async Task StandardMergePreviewRejectsReportPathThatAliasesInput()
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x40000];
        byte[] tp = new byte[0x3C000];
        StampValidSingleIcFirmwareConfig(tp);
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", tp);

        CliRunResult result = await RunCliAsync([
            "standard-merge",
            "preview",
            "--profile",
            "51923",
            "--dp",
            dpPath,
            "--tp",
            tpPath,
            "--report",
            dpPath,
        ]);

        Assert.Equal(70, result.ExitCode);
        Assert.Contains("Report path must not overwrite input artifact", result.Error, StringComparison.Ordinal);
        GoldenAssert.AssertEqualsGolden(dp, await File.ReadAllBytesAsync(dpPath, TestContext.Current.CancellationToken));
    }

    /// <summary>Rejects Standard Merge build outputs that would overwrite an input BIN.</summary>
    [Fact]
    public async Task StandardMergeBuildRejectsOutputPathThatAliasesInput()
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x40000];
        byte[] tp = new byte[0x3C000];
        StampValidSingleIcFirmwareConfig(tp);
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", tp);

        CliRunResult result = await RunCliAsync([
            "standard-merge",
            "build",
            "--profile",
            "51923",
            "--dp",
            dpPath,
            "--tp",
            tpPath,
            "--output",
            dpPath,
        ]);

        Assert.Equal(70, result.ExitCode);
        Assert.Contains("Output path must not overwrite input artifact", result.Error, StringComparison.Ordinal);
        GoldenAssert.AssertEqualsGolden(dp, await File.ReadAllBytesAsync(dpPath, TestContext.Current.CancellationToken));
    }

    /// <summary>Rejects report paths that would overwrite a successfully built firmware image.</summary>
    [Fact]
    public async Task StandardMergeBuildRejectsReportPathThatAliasesOutput()
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x40000];
        byte[] tp = new byte[0x3C000];
        StampValidSingleIcFirmwareConfig(tp);
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", tp);
        string outputPath = workspace.PathFor("out.bin");

        CliRunResult result = await RunCliAsync([
            "standard-merge",
            "build",
            "--profile",
            "51923",
            "--dp",
            dpPath,
            "--tp",
            tpPath,
            "--output",
            outputPath,
            "--report",
            outputPath,
        ]);

        Assert.Equal(70, result.ExitCode);
        Assert.Contains("Report path must not overwrite built firmware output", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(outputPath));
    }

    /// <summary>Rejects Workbench build outputs that would overwrite selected input BINs.</summary>
    [Fact]
    public async Task WorkbenchStandardMergeBuildRejectsOutputPathThatAliasesInput()
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x40000];
        byte[] tp = new byte[0x3C000];
        StampValidSingleIcFirmwareConfig(tp);
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", tp);

        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            StandardMergeTestSupport.RunAsync(BootstrapTestHost.Services,
                    "NT51923",
                    new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["dp-input"] = dpPath,
                        ["tp-input"] = tpPath,
                    },
                    build: true,
                    TestContext.Current.CancellationToken,
                    outputPath: dpPath)
                .AsTask());

        Assert.Contains("Output path must not overwrite input artifact", exception.Message, StringComparison.Ordinal);
        GoldenAssert.AssertEqualsGolden(dp, await File.ReadAllBytesAsync(dpPath, TestContext.Current.CancellationToken));
    }

    /// <summary>Verifies DP Perspective Standard Merge build uses the selected DP BIN length.</summary>
    [Fact]
    public async Task StandardMergeBuildUsesDpLengthForDpPerspectiveGolden()
    {
        GoldenCasePaths golden = LoadGoldenCase("51950", "51950-dp-256k");
        using var workspace = TempWorkspace.Create();
        string outputPath = workspace.PathFor("out.bin");

        CliRunResult result = await RunCliAsync([
            "standard-merge",
            "build",
            "--profile",
            "51950",
            "--dp",
            golden.DpPath,
            "--tp",
            golden.TpPath,
            "--output",
            outputPath,
        ]);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Status: Succeeded", result.Output, StringComparison.Ordinal);
        Assert.Contains("Profile: nt51950-standard-merge-dp-perspective (NT51950)", result.Output, StringComparison.Ordinal);
        Assert.Contains("Size: 262144 bytes", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Issues:", result.Error, StringComparison.Ordinal);
        byte[] actual = await File.ReadAllBytesAsync(outputPath, TestContext.Current.CancellationToken);
        byte[] expected = await File.ReadAllBytesAsync(golden.ExpectedPath, TestContext.Current.CancellationToken);
        Assert.Equal(0x40000, actual.Length);
        GoldenAssert.AssertEqualsGolden(expected, actual);
    }

    /// <summary>Nonstandard DP containers retain every byte outside the declared TP overlay.</summary>
    [Theory]
    [InlineData("51950", 0x40001)]
    [InlineData("51951", 0x80001)]
    public async Task StandardMergeBuildPreservesNonstandardDpOuterLength(string profileSelector, int dpLength)
    {
        using var workspace = TempWorkspace.Create();
        byte[] dp = new byte[dpLength];
        Array.Fill(dp, (byte)0x42);
        dp[0] = 0x11;
        dp[^1] = 0xE2;
        dp.AsSpan(0xA000, 0x2D000).Fill(0xFF);
        byte[] tp = new byte[0x37000];
        Array.Fill(tp, (byte)0xA5);
        StampValidDpPerspectiveTp(tp);
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", tp);
        string outputPath = workspace.PathFor("out.bin");
        string reportPath = workspace.PathFor("out-report.json");

        CliRunResult result = await RunCliAsync([
            "standard-merge", "build", "--profile", profileSelector,
            "--dp", dpPath, "--tp", tpPath, "--output", outputPath,
            "--report", reportPath,
        ]);

        Assert.True(result.ExitCode == 0, result.Error);
        Assert.Contains("DP_NONSTANDARD_SIZE_WARNING", result.Error, StringComparison.Ordinal);
        byte[] actual = await File.ReadAllBytesAsync(outputPath, TestContext.Current.CancellationToken);
        byte[] expected = (byte[])dp.Clone();
        tp.AsSpan(0xA000, 0x2D000).CopyTo(expected.AsSpan(0xA000));
        GoldenAssert.AssertEqualsGolden(expected, actual);
        using JsonDocument report = JsonDocument.Parse(await File.ReadAllTextAsync(
            reportPath, TestContext.Current.CancellationToken));
        JsonElement envelope = report.RootElement.GetProperty("SourceEnvelope");
        Assert.Equal(dpLength, envelope.GetProperty("ActualOutputLength").GetInt64());
        int templateCapacity = profileSelector == "51951" ? 0x80000 : 0x40000;
        Assert.Equal(templateCapacity, envelope.GetProperty("LayoutTemplateCapacity").GetInt64());
        Assert.Equal($"nt{profileSelector}-standard-merge-{templateCapacity / 1024}k",
            envelope.GetProperty("LayoutTemplateMapId").GetString());
        Assert.Equal("DP_NONSTANDARD_SIZE_WARNING",
            envelope.GetProperty("UnexpectedLengthIssueCode").GetString());
    }

    /// <summary>A DP shorter than the TP overlay remains a range error, not an OSD warning.</summary>
    [Fact]
    public async Task StandardMergePreviewRejectsDpShorterThanRequiredOverlay()
    {
        using var workspace = TempWorkspace.Create();
        string dpPath = workspace.Write("dp.bin", new byte[0x36FFF]);
        byte[] tp = new byte[0x37000];
        StampValidDpPerspectiveTp(tp);
        string tpPath = workspace.Write("tp.bin", tp);

        CliRunResult result = await RunCliAsync([
            "standard-merge",
            "preview",
            "--profile",
            "51950",
            "--dp",
            dpPath,
            "--tp",
            tpPath,
        ]);

        Assert.True(result.ExitCode == 70, result.Error);
        Assert.Contains("profile.v2.plan.invalid-view", result.Error, StringComparison.Ordinal);
        Assert.Contains("tp-overlay", result.Error, StringComparison.Ordinal);
    }

    /// <summary>An empty DP or TP BIN ends the CLI build with a failure that names the input, and writes nothing.</summary>
    [Theory]
    [InlineData("dp")]
    [InlineData("tp")]
    public async Task StandardMergeBuildRejectsAnEmptyInput(string emptySlot)
    {
        using var workspace = TempWorkspace.Create();
        byte[] tp = new byte[0x37000];
        StampValidDpPerspectiveTp(tp);
        string dpPath = workspace.Write("dp.bin", emptySlot == "dp" ? [] : new byte[0x40000]);
        string tpPath = workspace.Write("tp.bin", emptySlot == "tp" ? [] : tp);
        string outputPath = workspace.PathFor("result.bin");

        CliRunResult result = await RunCliAsync([
            "standard-merge",
            "build",
            "--profile",
            "51950",
            "--dp",
            dpPath,
            "--tp",
            tpPath,
            "--output",
            outputPath,
        ]);

        Assert.True(result.ExitCode != 0, result.Output);
        Assert.Contains(emptySlot, result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Exception", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(outputPath));
    }

    /// <summary>A DP that ends before the selected NT51951 LDC data is refused in one sentence and no BIN is written.</summary>
    [Theory]
    [InlineData(0x40000, 1)]
    [InlineData(0x40001, 2)]
    [InlineData(0x5DFFF, 1)]
    public async Task StandardMergeBuildRejectsDpShorterThanSelectedLdcData(int dpLength, byte icCount)
    {
        using var workspace = TempWorkspace.Create();
        Dictionary<string, byte[]> inputs = IcFiles.Nt51951StandardLdcPasteTests.Inputs(dpLength, icCount);
        string dpPath = workspace.Write("dp.bin", inputs["dp-input"]);
        string tpPath = workspace.Write("tp.bin", inputs["tp-input"]);
        string ldcPath = workspace.Write("ldc.bin", inputs["ldc-input"]);

        CliRunResult result = await RunCliAsync([
            "standard-merge", "build", "--profile", "NT51951", "--dp", dpPath, "--tp", tpPath, "--ldc", ldcPath,
            "--output", workspace.PathFor("must-not-exist.bin"),
        ]);

        Assert.True(result.ExitCode == 70, result.Error);
        Assert.Contains(
            "STANDARD_LDC_DP_TOO_SHORT [dp-input]: The DP file is too short to hold the LDC data for NT51951, which ends at 0x5E000.",
            result.Error, StringComparison.Ordinal);
        Assert.Equal([dpPath, ldcPath, tpPath],
            Directory.GetFiles(workspace.Root, "*.bin", SearchOption.AllDirectories).Order(StringComparer.Ordinal));
    }

    /// <summary>An oversized sparse source is rejected from file metadata before the CLI can allocate its payload or create outputs.</summary>
    [Fact]
    public async Task StandardMergeRejectsOversizedSparseInputBeforeMaterialization()
    {
        using var workspace = TempWorkspace.Create();
        string dpPath = workspace.PathFor("oversized-dp.bin");
        await CreateSparseFileAsync(dpPath, 100_000_001);
        string tpPath = workspace.Write("tp.bin", new byte[0x3C000]);
        string outputPath = workspace.PathFor("must-not-exist.bin");
        string reportPath = workspace.PathFor("must-not-exist.json");

        CliRunResult result = await RunCliAsync([
            "standard-merge",
            "build",
            "--profile",
            "NT51923",
            "--dp",
            dpPath,
            "--tp",
            tpPath,
            "--output",
            outputPath,
            "--report",
            reportPath,
        ]);

        Assert.Equal(70, result.ExitCode);
        Assert.Contains("input.artifact.read-failed [dp-input]", result.Error, StringComparison.Ordinal);
        Assert.Contains("100000001", result.Error, StringComparison.Ordinal);
        Assert.Contains("100000000-byte limit", result.Error, StringComparison.Ordinal);
        Assert.Empty(result.Output);
        Assert.False(File.Exists(outputPath));
        Assert.False(File.Exists(reportPath));
    }

    /// <summary>Aliases retain each logical path, the stricter DP limit and any prior discovery capture.</summary>
    [Fact]
    public async Task FixedWorkflowReaderSharesOneBoundedCaptureWithinEachSelection()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x40000];
        dp[0] = 0x13;
        string path = workspace.Write("shared.bin", dp);
        string alias = Path.Combine(workspace.Root, ".", "shared.bin");
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.TpInput] = path,
            [CompositionAddressSpaceIds.DpInput] = alias,
        };
        CompositionHostServices host = BootstrapTestHost.Services;
        CompiledAuthoringSelectionSnapshot selection = host.StandardMergeAuthoring.ResolveCapturedDpSelection(
            "NT51950", dp, [.. paths.Keys], new AuthoringRevision(1));
        ILocalFileStore files = DispatchProxy.Create<ILocalFileStore, CapturedCliProxy>();
        CapturedCliProxy probe = (CapturedCliProxy)files;
        probe.Target = host.LocalFiles;
        List<long> limits = [];
        probe.Intercept = (method, result, args) =>
        {
            if (method.Name == nameof(ILocalFileStore.ReadAsync))
            {
                limits.Add((long)args![1]!);
            }
            return result;
        };

        CancellationToken token = TestContext.Current.CancellationToken;
        IReadOnlyList<CompiledAuthoringSelectedInput> inputs = await CliFixedWorkflowInputReader.ReadAsync(
            files, selection, paths, null, token);
        Assert.Equal([path, alias], inputs.Select(static input => input.SelectedPathHint));
        Assert.Equal(0x40000L + 16, Assert.Single(limits));

        _ = workspace.Write("shared.bin", new byte[dp.Length + 17]);
        inputs = await CliFixedWorkflowInputReader.ReadAsync(
            files, selection, paths, (CompositionAddressSpaceIds.DpInput, dp), token);
        Assert.Equal([CompositionAddressSpaceIds.DpInput, CompositionAddressSpaceIds.TpInput],
            inputs.Select(static input => input.SlotId));
        Assert.All(inputs, input => GoldenAssert.AssertEqualsGolden(dp, input.Bytes!.Value.ToArray()));
        _ = Assert.Single(limits);

        try
        {
            _ = await CliFixedWorkflowInputReader.ReadAsync(files, selection, paths, null, token);
            Assert.Fail("The shared file exceeds the DP limit.");
        }
        catch (CliFixedWorkflowInputReadException failure)
        {
            CompositionIssue issue = failure.ToIssue();
            Assert.Equal(CompositionPlanningIssueCodes.InputArtifactReadFailed, issue.Code);
            Assert.Equal(CompositionAddressSpaceIds.DpInput, issue.OperationId);
            Assert.Equal("File length 262161 exceeds the 262160-byte limit.", issue.Message);
        }
    }

    /// <summary>The shared stable reader treats the decimal 100 MB resource ceiling as inclusive.</summary>
    [Fact]
    public async Task FixedWorkflowReaderAcceptsInclusiveDecimalHundredMegabyteBoundary()
    {
        using var workspace = TempWorkspace.Create();
        string path = workspace.PathFor("inclusive-boundary.bin");
        await CreateSparseFileAsync(path, 100_000_000);

        byte[] bytes = await CompositionHostServices.CreateLocalFileStore().ReadAsync(
            path,
            CompiledInputArtifactInspectionService.MaximumContentReadBytes,
            ILocalFileStore.ReadSnapshotBytesAsync,
            TestContext.Current.CancellationToken);

        Assert.Equal(100_000_000, bytes.LongLength);
        GoldenAssert.AssertValueEqualsGolden(0, bytes[0]);
        GoldenAssert.AssertValueEqualsGolden(0, bytes[^1]);
    }

    private static void StampValidDpPerspectiveTp(byte[] tp)
    {
        const int backupStart = 0x36000;
        const byte version = 0x81;
        tp[backupStart + FirmwareConfigLayout.FirmwareVersionOffset] = version;
        tp[backupStart + FirmwareConfigLayout.FirmwareVersionBarOffset] = unchecked((byte)~version);
        tp[backupStart + FirmwareConfigLayout.ChipNumberOffset] = 1;
        tp[0x36FFC] = 0x00;
        tp[0x36FFD] = (byte)'N';
        tp[0x36FFE] = (byte)'V';
        tp[0x36FFF] = (byte)'T';
    }

    private static async Task CreateSparseFileAsync(string path, long length)
    {
        await using var stream = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 1,
            FileOptions.Asynchronous);
        stream.SetLength(length);
        await stream.FlushAsync(TestContext.Current.CancellationToken);
    }

    private static GoldenCasePaths LoadGoldenCase(string ic, string caseId)
    {
        string goldenRoot = CanonicalGoldenTestData.Root;
        using JsonDocument manifestDocument = CanonicalGoldenTestData.LoadDirectWorkflowManifest("standard-merge", caseIds: [caseId]);
        JsonElement goldenCase = CanonicalGoldenTestData.SelectCase(
            manifestDocument.RootElement.GetProperty("cases"), ic, caseId);

        JsonElement inputs = goldenCase.GetProperty("inputs");
        return new GoldenCasePaths(
            Path.Combine(goldenRoot, inputs.GetProperty("dp-input").GetProperty("path").GetString()!),
            Path.Combine(goldenRoot, inputs.GetProperty("tp-input").GetProperty("path").GetString()!),
            Path.Combine(goldenRoot, goldenCase.GetProperty("expectedOutput").GetProperty("path").GetString()!));
    }

    private static Task<CliRunResult> RunCliAsync(string[] args)
    {
        return CliTestHarness.RunAsync(args, TestContext.Current.CancellationToken);
    }

    private sealed record GoldenCasePaths(string DpPath, string TpPath, string ExpectedPath);

}
