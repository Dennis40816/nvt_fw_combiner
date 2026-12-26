// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>CLI footer intent uses the declared route and shared execution.</summary>
public sealed class CliFooterOptionTests
{
    /// <summary>Only an unverified published method produces the English CLI advisory.</summary>
    [Theory]
    [InlineData("en", "checksum32", false)]
    [InlineData("en", "crc32", true)]
    [InlineData("zh-TW", "crc32", true)]
    public async Task StandardFooterWarnsForUnverifiedChoice(string language, string method, bool warn)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(language);
        CliRunResult run = await CliTestHarness.RunAsync(BootstrapTestHost.Services, ExperienceIds.StandardMerge,
            ["preview", "--profile", "NT51929", .. Inputs(workspace, ExperienceIds.StandardMerge), "--inx-footer", method],
            TestContext.Current.CancellationToken);

        AssertFooterWarning(run, warn ? method : null);
    }

    /// <summary>CtrlRAM Build warns for the inherited or overridden method and stays silent when disabled.</summary>
    [Theory]
    [InlineData(null, "sha256")]
    [InlineData("crc32", "crc32")]
    [InlineData("off", null)]
    public async Task CtrlRamBuildWarnsForEffectiveFooter(string? option, string? expectedMethod)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] payload = Nt51925MapClassificationTests.CreateReference(2, 0x40000, fullFlash: true);
        byte[] reference = [.. payload, .. VendorFooterBuilder.Build(payload, 4, "sha256", new DateTime(2026, 12, 5)).Bytes];
        string basePath = workspace.Write("base.bin", reference);
        string vn = workspace.Write("vn.bin", [0x5A, .. new byte[0x11F]]);
        string[] footer = option is null ? [] : ["--inx-footer", option];
        CompositionHostServices host = await CompositionTestHost.CreateLoadedHostAsync();
        // The real combiner cannot process this synthetic image; the warning under test does not depend on it.
        CliChoiceRecordingExecution recording = new(CreateExecution(host, new WorkbenchCtrlRamPhysicalInputTests.InspectingProcessor(
            static request => ExternalProcessorResult.Success(request.InputBytes, [], []))));

        CliRunResult run = await CliTestHarness.RunReplaceAsync(host,
            ["build", "--profile", "NT51925", "--ic-num", "single", "--base", basePath,
                "--ctrlram", $"replace-ctrlram-vn={vn}", .. footer, "--bundle-parent", workspace.Root],
            TestContext.Current.CancellationToken, recording);

        AssertFooterWarning(run, expectedMethod);
        AcceptedCompositionExecutionRequest request = Assert.Single(recording.Requests);
        Assert.Equal("sha256", request.AcceptedSession.ReferenceFooter?.Algorithm);
        Assert.Equal(option == "off", request.DisableFooter);
        Assert.Equal(option is null or "off" ? null : option, request.FooterIntent?.Algorithm);
        Assert.Equal(expectedMethod, request.EffectiveFooter?.Algorithm);
    }

    /// <summary>Explicit CLI off reaches the shared request without creating a vendor footer intent.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.GeneralMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task ExplicitOffReachesExecution(string workflow)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionHostServices host = await CompositionTestHost.CreateLoadedHostAsync();
        CliChoiceRecordingExecution recording = new(CreateExecution(host));

        CliRunResult run = await CliTestHarness.RunAsync(host, workflow,
            ["build", "--profile", "NT51929", .. Inputs(workspace, workflow), "--inx-footer", "off",
                "--output", workspace.PathFor("out.bin")], TestContext.Current.CancellationToken, recording);

        Assert.True(run.ExitCode == 0, run.Error);
        AcceptedCompositionExecutionRequest request = Assert.Single(recording.Requests);
        Assert.True(request.DisableFooter);
        Assert.Null(request.FooterIntent);
        Assert.True(File.Exists(workspace.PathFor("out.bin")));
    }

    /// <summary>Each command preserves footer-off bytes and matches shared execution with the option.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge, false)]
    [InlineData(ExperienceIds.StandardMerge, true)]
    [InlineData(ExperienceIds.GeneralMerge, false)]
    [InlineData(ExperienceIds.GeneralMerge, true)]
    [InlineData(ExperienceIds.CtrlRamReplace, false)]
    [InlineData(ExperienceIds.CtrlRamReplace, true)]
    public async Task BuildMatchesSharedExecution(string workflow, bool enabled)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionHostServices host = await CompositionTestHost.CreateLoadedHostAsync();
        ICompositionExecution execution = CreateExecution(host);
        CliChoiceRecordingExecution recording = new(execution);
        string[] footer = enabled ? ["--inx-footer", "checksum32"] : [];
        CliRunResult run = await CliTestHarness.RunAsync(host, workflow,
            ["build", "--profile", "NT51929", .. Inputs(workspace, workflow), .. footer,
                "--output", workspace.PathFor("out.bin")], TestContext.Current.CancellationToken, recording);

        Assert.True(run.ExitCode == 0, run.Error);
        AcceptedCompositionExecutionRequest request = Assert.Single(recording.Requests);
        Assert.Equal(enabled ? new VendorFooterIntent("inx", "inx-footer", "checksum32") : null, request.FooterIntent);
        CompositionRunResult expected = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(request.AcceptedSession, new RunDestination.Preview(), actionReadiness: request.ActionReadiness)
            {
                FooterIntent = request.FooterIntent,
            }, new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        Assert.True(expected.Succeeded, CompositionExecutionTestSupport.FormatIssues(expected.Report.Issues));
        Assert.Equal(expected.OutputBytes.ToArray(), File.ReadAllBytes(workspace.PathFor(enabled ? "out_INX.bin" : "out.bin")));
        Assert.Equal(enabled, expected.Report.Mutations.Any(static mutation => mutation.Kind == CompositionOperationKind.AppendVendorFooter));
    }

    /// <summary>An unknown method fails before output or report publication.</summary>
    [Fact]
    public async Task UnknownMethodRefusesWithoutWritingFiles()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CliRunResult run = await CliTestHarness.RunAsync(BootstrapTestHost.Services, ExperienceIds.GeneralMerge,
            ["build", "--profile", "NT51929", .. Inputs(workspace, ExperienceIds.GeneralMerge),
                "--inx-footer", "unknown", "--output", workspace.PathFor("out.bin"),
                "--report", workspace.PathFor("report.json")], TestContext.Current.CancellationToken);

        Assert.Equal(1, run.ExitCode);
        Assert.Contains("profile.ic.vendor-footer.method-not-declared", run.Error, StringComparison.Ordinal);
        Assert.Equal(["source.bin"], Directory.GetFiles(workspace.Root).Select(Path.GetFileName));
    }

    /// <summary>A TP-only Replace route has no footer declaration and publishes nothing.</summary>
    [Fact]
    public async Task UndeclaredRouteRefusesWithoutWritingFiles()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ReplaceCliCommandTests.Nt51926SelectiveVnRegression fixture = ReplaceCliCommandTests.LoadNt51926SelectiveVnRegression();
        CompositionHostServices host = await CompositionTestHost.CreateLoadedHostAsync();
        CliRunResult run = await CliTestHarness.RunReplaceAsync(host,
            ["build", "--profile", "NT51926", "--ic-num", "cascade",
                "--base", CanonicalGoldenTestData.ArtifactPath(fixture.BaseArtifact),
                "--ctrlram", $"replace-ctrlram-vn={CanonicalGoldenTestData.ArtifactPath(fixture.VnArtifact)}",
                "--inx-footer", "checksum32", "--output", workspace.PathFor("out.bin"),
                "--report", workspace.PathFor("report.json")], TestContext.Current.CancellationToken);

        Assert.Equal(1, run.ExitCode);
        Assert.Contains("profile.ic.vendor-footer.route-not-declared", run.Error, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFileSystemEntries(workspace.Root));
    }

    private static void AssertFooterWarning(CliRunResult run, string? method)
    {
        Assert.True(run.ExitCode == 0, run.Error);
        const string warning = "The footer method has not been matched to a real sample.";
        if (method is null)
        {
            Assert.DoesNotContain(warning, run.Error, StringComparison.Ordinal);
            return;
        }

        Assert.Contains(
            warning + Environment.NewLine +
            $"Method: {method}." + Environment.NewLine +
            "Review the selected footer method before continuing.", run.Error, StringComparison.Ordinal);
        _ = Assert.Single(run.Error.Split(Environment.NewLine), static line => line == warning);
    }

    internal static ICompositionExecution CreateExecution(CompositionHostServices host, IExternalProcessor? processor = null)
    {
        DateTimeOffset instant = new(2026, 12, 6, 15, 59, 59, TimeSpan.Zero);
        return new CompositionExecutionExperience(host.Catalog, new ProtectedCompositionDestinationProvider(), () =>
        {
            NvtFwCombiner.Infrastructure.ExternalTools.ExternalProcessorEnvironmentLease lease = host.ExternalEnvironment.AcquireCurrent();
            return new CompositionExternalProcessorLease(lease.Generation, processor ?? lease.Processor);
        }, host.ExternalEnvironment.IsCurrent, new FakeClock(Enumerable.Repeat(instant, 32), TimeZoneInfo.Utc),
            (AbMergeAuthoringExperience)host.AbMergeAuthoring, new FileContentSnapshotInspector(), host.Compiler.DynamicCompiler);
    }

    private static string[] Inputs(TempWorkspace workspace, string workflow)
    {
        switch (workflow)
        {
            case ExperienceIds.StandardMerge:
                byte[] tp = new byte[0x40000];
                StandardMergeTestSupport.StampValidSingleIcFirmwareConfig(tp);
                return ["--dp", workspace.Write("dp.bin", new byte[0x40000]), "--tp", workspace.Write("tp.bin", tp)];
            case ExperienceIds.CtrlRamReplace:
                (_, Dictionary<string, byte[]> bytes) = AbCtrlRamAuthoringTests.Inputs();
                return ["--ic-num", "single", "--base", workspace.Write("base.bin", bytes["replace-base"][..0x40000]),
                    "--ctrlram", $"replace-ctrlram-nf={workspace.Write("nf.bin", bytes["replace-ctrlram-nf"])}"];
            default:
                return ["--size", "4", "--mapping", $"0+1+2={workspace.Write("source.bin", [0x10, 0x11])}"];
        }
    }
}
