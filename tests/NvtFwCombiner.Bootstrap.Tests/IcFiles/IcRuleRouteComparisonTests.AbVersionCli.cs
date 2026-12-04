// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares AB version edits through the real CLI with independent V2 and IC public hosts.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Every bank/count/edit retains complete V2 CLI delivery or its exact known postbuild refusal.</summary>
        [Theory]
        [MemberData(nameof(BankFirmwareVersionCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task AbVersionCliBuildMatchesV2Async(string routeId, int count, string banks, string edits)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            ArgumentNullException.ThrowIfNull(banks);
            ArgumentNullException.ThrowIfNull(edits);
            using TempWorkspace workspace = TempWorkspace.Create("ab-version-cli-build");
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(routeId);
            Dictionary<string, byte[]> inputs = await Comparison.SyntheticAbCtrlRamHostInputsAsync(identity.IcId, count, workspace);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            string[] arguments = ["build", .. CtrlRamVersionCliInputs(identity.IcId, SyntheticAbIcNumber(identity.IcId, count), paths),
                .. AbVersionCliEdits(banks, edits)];
            if (count > 1)
            {
                await Comparison.AssertAbVersionCliRefusalAsync(workspace, arguments, 1,
                    "The compiled processor write ranges and sections do not match the exact planner-owned postbuild authority.");
                Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
                return;
            }

            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            (CliRunResult expected, JsonObject expectedReport, ResolvedCapability expectedPublication) = await BuildAbVersionCliDeliveryAsync(v2, workspace, "v2", arguments);
            (CliRunResult actual, JsonObject actualReport, ResolvedCapability actualPublication) = await BuildAbVersionCliDeliveryAsync(current, workspace, "ic", arguments);

            string expectedDirectory = expectedReport["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>();
            string actualDirectory = actualReport["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>();
            // ResolvedDirectory is already excluded by NormalizeDeliveredReport; every other stdout character remains exact.
            Assert.Equal(expected with { Output = expected.Output.Replace(expectedDirectory, "<delivery>", StringComparison.Ordinal) },
                actual with { Output = actual.Output.Replace(actualDirectory, "<delivery>", StringComparison.Ordinal) });
            Comparison.AssertReportProjectionEqual(expectedReport, actualReport, expectedPublication, actualPublication);
            AssertDeliveredBundlesEqual(expectedReport, actualReport);
            string[] editedBanks = edits == "both" ? ["a-bank", "b-bank"] : [edits];
            Assert.All(editedBanks, bank =>
            {
                _ = Assert.Single(expectedReport["Operations"]!.AsArray(), operation =>
                    operation!["OperationId"]!.GetValue<string>() == $"{bank}/patch-fw-version-and-bar");
                _ = Assert.Single(expectedReport["Operations"]!.AsArray(), operation =>
                    operation!["OperationId"]!.GetValue<string>() == $"{bank}/patch-fw-sub-version");
            });
            Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
        }

        /// <summary>Preview rejects every otherwise legal bank edit before missing input reads on both hosts.</summary>
        [Theory]
        [MemberData(nameof(BankFirmwareVersionCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task AbVersionCliPreviewRefusalMatchesV2Async(string routeId, int count, string banks, string edits)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            ArgumentNullException.ThrowIfNull(banks);
            ArgumentNullException.ThrowIfNull(edits);
            using TempWorkspace workspace = TempWorkspace.Create("ab-version-cli-preview");
            string ic = Comparison.RouteIdentity(routeId).IcId;

            await Comparison.AssertAbVersionCliRefusalAsync(workspace,
                ["preview", "--profile", ic, "--ic-num", SyntheticAbIcNumber(ic, count),
                    "--base", workspace.PathFor("missing.bin"), .. AbVersionCliEdits(banks, edits)],
                64, "firmware-version options are available only for ctrlram-replace build");
        }
    }

    /// <summary>Enumerates malformed version and sub-version text independently for both banks.</summary>
    public static TheoryData<string, string, string> AbVersionCliInvalidTextCases()
    {
        TheoryData<string, string, string> cases = [];
        string[] banks = ["a", "b"];
        (string Version, string SubVersion)[] values =
        [
            ("GG", "04"), ("100", "04"), ("-1", "04"), ("0", "04"),
            ("27", "ZZ"), ("27", "100"), ("27", "-1"), ("27", "0"),
        ];
        foreach (string bank in banks)
        {
            foreach ((string version, string subVersion) in values)
            {
                cases.Add(bank, version, subVersion);
            }
        }
        return cases;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Invalid text wins over a missing Base and keeps the complete V2 usage refusal.</summary>
        [Theory]
        [MemberData(nameof(AbVersionCliInvalidTextCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task AbVersionCliInvalidTextMatchesV2Async(string bank, string version, string subVersion)
        {
            ArgumentNullException.ThrowIfNull(bank);
            ArgumentNullException.ThrowIfNull(version);
            ArgumentNullException.ThrowIfNull(subVersion);
            using TempWorkspace workspace = TempWorkspace.Create("ab-version-cli-text");

            await Comparison.AssertAbVersionCliRefusalAsync(workspace,
                ["build", "--profile", "NT51929", "--ic-num", "single", "--base", workspace.PathFor("missing.bin"),
                    $"--{bank}-firmware-version", version, $"--{bank}-firmware-sub-version", subVersion],
                64, $"--{bank}-firmware-version and --{bank}-firmware-sub-version require two hexadecimal digits");
        }

        /// <summary>Invalid bank selection, incomplete A pairs and invalid A text keep their precedence over B errors.</summary>
        [Theory]
        [InlineData("--bank must be a, b or both", "--bank", "invalid",
            "--a-firmware-version", "GG", "--a-firmware-sub-version", "04")]
        [InlineData("--a-firmware-version and --a-firmware-sub-version must be supplied together",
            "--a-firmware-version", "27", "--b-firmware-version", "GG", "--b-firmware-sub-version", "04")]
        [InlineData("--a-firmware-version and --a-firmware-sub-version require two hexadecimal digits",
            "--b-firmware-version", "GG", "--b-firmware-sub-version", "04",
            "--a-firmware-version", "ZZ", "--a-firmware-sub-version", "04")]
        [InlineData("--a-firmware-version and --a-firmware-sub-version must be supplied together",
            "--a-firmware-sub-version", "04", "--b-firmware-sub-version", "04")]
        public async Task AbVersionCliDoubleErrorPrecedenceMatchesV2Async(string message, params string[] options)
        {
            ArgumentNullException.ThrowIfNull(message);
            ArgumentNullException.ThrowIfNull(options);
            using TempWorkspace workspace = TempWorkspace.Create("ab-version-cli-precedence");

            await Comparison.AssertAbVersionCliRefusalAsync(workspace,
                ["build", "--profile", "NT51929", "--ic-num", "single", "--base", workspace.PathFor("missing.bin"), .. options],
                64, message);
        }

        /// <summary>Unsupported Base/edit combinations and unselected banks retain V2 refusals without delivering files.</summary>
        [Theory]
        [InlineData(false, "cli.ctrlram.standard-base-bank-options",
            "--a-firmware-version", "27", "--a-firmware-sub-version", "04")]
        [InlineData(false, "cli.ctrlram.standard-base-bank-options",
            "--b-firmware-version", "38", "--b-firmware-sub-version", "05")]
        [InlineData(true, "cli.ctrlram.ab-base-version-options",
            "--firmware-version", "27", "--firmware-sub-version", "04")]
        [InlineData(true, "authoring.ctrlram.unselected-bank-version", "--bank", "a",
            "--b-firmware-version", "38", "--b-firmware-sub-version", "05")]
        [InlineData(true, "authoring.ctrlram.unselected-bank-version", "--bank", "b",
            "--a-firmware-version", "27", "--a-firmware-sub-version", "04")]
        [InlineData(true, "authoring.ctrlram.unselected-bank-version", "--bank", "a",
            "--a-firmware-version", "27", "--a-firmware-sub-version", "04",
            "--b-firmware-version", "38", "--b-firmware-sub-version", "05")]
        public async Task AbVersionCliUnsupportedEditMatchesV2Async(bool ab, string issueCode, params string[] options)
        {
            ArgumentNullException.ThrowIfNull(issueCode);
            ArgumentNullException.ThrowIfNull(options);
            using TempWorkspace workspace = TempWorkspace.Create("ab-version-cli-unsupported");
            Dictionary<string, byte[]> inputs = ab
                ? await Comparison.SyntheticAbCtrlRamHostInputsAsync("NT51929", 1, workspace)
                : CtrlRamHostInputs("nt51929-fw200-single-auto-prj-594-20260717", 0x40000);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);

            await Comparison.AssertAbVersionCliRefusalAsync(workspace,
                ["build", .. CtrlRamVersionCliInputs("NT51929", "single", paths), .. options], 1, issueCode);

            Assert.All(paths, pair => Assert.Equal(inputs[pair.Key], IcRuleGoldenExecutionTests.ReadPath(pair.Value)));
        }
    }

    private static string[] CtrlRamVersionCliInputs(string ic, string number, Dictionary<string, string> paths)
    {
        string[] sources = [.. paths.Where(static pair => pair.Key != CompositionSlotIds.ReplaceBase)
            .SelectMany<KeyValuePair<string, string>, string>(static pair => ["--ctrlram", $"{pair.Key}={pair.Value}"])];
        return ["--profile", ic, "--ic-num", number, "--base", paths[CompositionSlotIds.ReplaceBase], .. sources];
    }

    private static string[] AbVersionCliEdits(string banks, string edits)
    {
        string[] a = edits is "a-bank" or "both" ? ["--a-firmware-version", "27", "--a-firmware-sub-version", "04"] : [];
        string[] b = edits is "b-bank" or "both" ? ["--b-firmware-version", "38", "--b-firmware-sub-version", "05"] : [];
        return ["--bank", banks, .. a, .. b];
    }

    private static async Task<(CliRunResult Run, JsonObject Report, ResolvedCapability Publication)> BuildAbVersionCliDeliveryAsync(
        CompositionHostServices host, TempWorkspace workspace, string side, string[] arguments)
    {
        string parent = workspace.PathFor(side);
        _ = Directory.CreateDirectory(parent);
        // The common report path keeps its printed destination identical without another normalization rule.
        string reportPath = workspace.PathFor("report.json");
        CliChoiceRecordingExecution execution = new(host.CompositionExecution);
        CliRunResult result = await CliTestHarness.RunReplaceAsync(host,
            [.. arguments, "--bundle-parent", parent, "--bundle-name", "delivery", "--report", reportPath],
            TestContext.Current.CancellationToken, execution);
        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        using FileStream stream = File.OpenRead(reportPath);
        return (result, JsonNode.Parse(stream)!.AsObject(),
            Assert.IsType<ResolvedCapability>(Assert.Single(execution.Requests).AcceptedSession.ExactCapability));
    }

    private async Task AssertAbVersionCliRefusalAsync(TempWorkspace workspace, string[] arguments, int exitCode, string message)
    {
        string outputPath = workspace.PathFor("refused.bin");
        string reportPath = workspace.PathFor("refused.json");
        string[] options = [.. arguments, "--output", outputPath, "--report", reportPath];
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);

        CliRunResult expected = await CliTestHarness.RunReplaceAsync(v2, options, TestContext.Current.CancellationToken);
        Assert.False(File.Exists(outputPath));
        Assert.False(File.Exists(reportPath));
        CliRunResult actual = await CliTestHarness.RunReplaceAsync(current, options, TestContext.Current.CancellationToken);

        Assert.Equal(exitCode, expected.ExitCode);
        Assert.Empty(expected.Output);
        Assert.Contains(message, expected.Error, StringComparison.Ordinal);
        Assert.Equal(expected, actual);
        Assert.False(File.Exists(outputPath));
        Assert.False(File.Exists(reportPath));
    }
}
