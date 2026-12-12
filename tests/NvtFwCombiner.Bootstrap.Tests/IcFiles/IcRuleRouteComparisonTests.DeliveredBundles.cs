// Copyright (c) 2026. All rights reserved.

using System.Security.Cryptography;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures complete deliveries across the V2 and IC public host paths.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Invalid bundle options distinguish a missing compiled delivery from a non-plain folder name.</summary>
        [Theory]
        [InlineData(true, "delivery",
            "error: bundle.additional-delivery-unavailable: Bundle additional delivery 'ab-a-flashcode' is not declared by the exact prepared output. (Parameter 'additionalDeliveryKind')")]
        [InlineData(false, "release/output",
            "error: bundle-destination.name.invalid: Bundle folder name must be one plain name without path or control syntax. (Parameter 'folderName')")]
        public async Task BundleOptionsReportTheExactRejectedIntent(bool includeA, string folder, string expected)
        {
            using TempWorkspace workspace = TempWorkspace.Create("bundle-intent");
            string tp = workspace.Write("tp.bin", DeliveryTp("NT51950", 3));
            string[] options = DeliveryArguments("NT51950", "cascade", tp, tp, includeA);
            CompositionHostServices host = await Comparison.CtrlRamHostAsync(true);

            CliRunResult result = await CliTestHarness.RunAbAsync(host,
                ["build", .. options, "--bundle-parent", workspace.Root, "--bundle-name", folder],
                TestContext.Current.CancellationToken);

            Assert.Equal(64, result.ExitCode);
            Assert.Equal(expected + Environment.NewLine, result.Error);
        }

        /// <summary>Compares every delivered file and receipt, including collision resolution and shared TP copies.</summary>
        [Theory]
        [InlineData("NT51929", null, 1, true, true)]
        [InlineData("NT51929", null, 1, false, true)]
        [InlineData("NT51950", "cascade", 3, true, false)]
        [InlineData("NT51951", null, 2, true, false)]
        public async Task DeliveredBundlesMatchV2Async(string ic, string? topology, byte count, bool sameTp, bool includeA)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("bundle-source-parity");
            byte[] tp = DeliveryTp(ic, count);
            string a = workspace.Write("a/tp.bin", tp);
            string b = sameTp ? a : workspace.Write("b/tp.bin", tp);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            (JsonObject expected, ResolvedCapability _) = await BuildDeliveryAsync(v2, workspace, "v2", ic, topology, a, b, includeA);
            (JsonObject actual, ResolvedCapability _) = await BuildDeliveryAsync(current, workspace, "ic", ic, topology, a, b, includeA);

            AssertDeliveredBundlesEqual(expected, actual);
            Assert.Equal(tp, File.ReadAllBytes(a));
            Assert.Equal(tp, File.ReadAllBytes(b));
            Assert.Equal(sameTp ? 1 : 2, expected["BundleDelivery"]!["Artifacts"]!.AsArray()
                .Count(static artifact => artifact!["Role"]!.GetValue<string>() == "source"));
            Assert.Equal(includeA ? 1 : 0, expected["BundleDelivery"]!["Artifacts"]!.AsArray()
                .Count(static artifact => artifact!["Role"]!.GetValue<string>() == "additional-delivery"));
            Assert.All(expected["BundleDelivery"]!["Artifacts"]!.AsArray()
                .Where(static artifact => artifact!["Role"]!.GetValue<string>() == "source"), artifact =>
                Assert.Equal(tp, File.ReadAllBytes(Path.Combine(
                    expected["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>(),
                    artifact!["DeliveredFileName"]!.GetValue<string>()))));
        }

        /// <summary>Unsupported A FlashCode retains the full V2 refusal and creates no delivery on either host.</summary>
        [Theory]
        [InlineData("NT51950", "cascade", 3)]
        [InlineData("NT51951", null, 2)]
        public async Task UnavailableAFlashCodeRefusalMatchesV2Async(string ic, string? topology, byte count)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("bundle-refusal-parity");
            string tp = workspace.Write("tp.bin", DeliveryTp(ic, count));
            string[] options = DeliveryArguments(ic, topology, tp, tp, true);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            CliRunResult expected = await CliTestHarness.RunAbAsync(v2,
                ["build", .. options, "--bundle-parent", workspace.Root], TestContext.Current.CancellationToken);
            CliRunResult actual = await CliTestHarness.RunAbAsync(current,
                ["build", .. options, "--bundle-parent", workspace.Root], TestContext.Current.CancellationToken);

            Assert.Equal(64, expected.ExitCode);
            Assert.Contains("bundle.additional-delivery-unavailable", expected.Error, StringComparison.Ordinal);
            Assert.Equal(expected, actual);
            Assert.Empty(Directory.EnumerateDirectories(workspace.Root));
        }

        /// <summary>Automatic folder names and a second delivery's collision suffix retain all V2 artifacts.</summary>
        [Theory]
        [InlineData("NT51929", null, 1, true)]
        [InlineData("NT51950", "cascade", 3, false)]
        [InlineData("NT51951", null, 2, false)]
        public async Task AutomaticDeliveredBundleNamesMatchV2Async(string ic, string? topology, byte count, bool includeA)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using TempWorkspace workspace = TempWorkspace.Create("automatic-bundle-source-parity");
            string tp = workspace.Write("tp.bin", DeliveryTp(ic, count));
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            (JsonObject expected, ResolvedCapability _) = await BuildAutomaticDeliveryAsync(v2, workspace, "v2", ic, topology, tp, includeA);
            (JsonObject actual, ResolvedCapability _) = await BuildAutomaticDeliveryAsync(current, workspace, "ic", ic, topology, tp, includeA);

            Assert.Equal(Path.GetFileName(expected["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>()),
                Path.GetFileName(actual["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>()));
            AssertDeliveredBundlesEqual(expected, actual);
        }
    }

    private static byte[] DeliveryTp(string ic, byte count)
    {
        byte[] original = AbMergeFormatRuntimeTests.CreateTp(0x84, count);
        byte[] tp = new byte[ic == "NT51929" ? 0x40000 : original.Length];
        original.CopyTo(tp, 0);
        return tp;
    }

    private static string[] DeliveryArguments(string ic, string? topology, string a, string b, bool includeA)
    {
        string[] selection = topology is null ? [] : ["--ab-topology", topology];
        string[] additional = includeA ? ["--include-a-flashcode"] : [];
        return ["--profile", ic, "--dp-mode", "dummy", "--acknowledge-non-tp-ff",
            "--tp-a", a, "--tp-b", b, .. selection, .. additional];
    }

    private static async Task<(JsonObject Report, ResolvedCapability Publication)> BuildWorkflowDeliveryAsync(CompositionHostServices host, TempWorkspace workspace,
        string side, string workflow, string[] options)
    {
        string parent = workspace.PathFor(side);
        string occupied = Path.Combine(parent, "delivery");
        _ = Directory.CreateDirectory(occupied);
        string sentinel = workspace.Write(side + "/delivery/occupied.txt", [0x2A]);
        string reportPath = workspace.PathFor(side + "/report.json");
        (JsonObject report, ResolvedCapability publication) = await CommitDeliveryAsync(host,
            ["build", .. options, "--bundle-parent", parent,
                "--bundle-name", "delivery"], reportPath, workflow);
        Assert.Equal(occupied + " (2)", report["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>());
        Assert.Equal<byte>([0x2A], File.ReadAllBytes(sentinel));
        Assert.Equal(2, Directory.EnumerateDirectories(parent).Count());
        return (report, publication);
    }

    private static async Task<(JsonObject Report, ResolvedCapability Publication)> BuildAutomaticWorkflowDeliveryAsync(CompositionHostServices host, TempWorkspace workspace,
        string side, string workflow, string[] options)
    {
        string parent = workspace.PathFor(side);
        _ = Directory.CreateDirectory(parent);
        string[] arguments = ["build", .. options, "--bundle-parent", parent];
        (JsonObject first, ResolvedCapability _) = await CommitDeliveryAsync(host, arguments, workspace.PathFor(side + "/first.json"), workflow);
        (JsonObject second, ResolvedCapability publication) = await CommitDeliveryAsync(host, arguments, workspace.PathFor(side + "/second.json"), workflow);
        string firstDirectory = first["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>();
        Assert.Equal(firstDirectory + " (2)", second["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>());
        Assert.Equal(2, Directory.EnumerateDirectories(parent).Count());
        AssertDeliveredBundlesEqual(first, second);
        return (second, publication);
    }

    private static async Task<(JsonObject Report, ResolvedCapability Publication)> CommitDeliveryAsync(CompositionHostServices host, string[] arguments, string reportPath,
        string workflow = ExperienceIds.AbMerge)
    {
        CliChoiceRecordingExecution execution = new(host.CompositionExecution);
        CliRunResult result = await CliTestHarness.RunAsync(host, workflow,
            [.. arguments, "--report", reportPath], TestContext.Current.CancellationToken, execution);
        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        JsonObject report = JsonNode.Parse(File.ReadAllText(reportPath))!.AsObject();
        await AssertDeliveryDiagnosticsAsync(report, result.Error);
        ResolvedCapability publication = Assert.IsType<ResolvedCapability>(Assert.Single(execution.Requests).AcceptedSession.ExactCapability);
        return (report, publication);
    }

    private static void AssertDeliveredBundlesEqual(JsonObject expectedReport, JsonObject actualReport)
    {
        DeliveredReportComparison.AssertEqual(expectedReport["Issues"], actualReport["Issues"], "Report.Issues");
        JsonObject expected = expectedReport["BundleDelivery"]!.DeepClone().AsObject();
        JsonObject actual = actualReport["BundleDelivery"]!.DeepClone().AsObject();
        string left = expected["ResolvedDirectory"]!.GetValue<string>();
        string right = actual["ResolvedDirectory"]!.GetValue<string>();
        // Different host destinations are the only receipt exclusion; file names and hashes stay exact.
        expected["ResolvedDirectory"] = "<delivery>";
        actual["ResolvedDirectory"] = "<delivery>";
        Assert.True(JsonNode.DeepEquals(expected, actual), $"V2 receipt: {expected}\nIC receipt: {actual}");
        string[] files = [.. new DirectoryInfo(left).EnumerateFiles().Select(static file => file.Name).Order(StringComparer.Ordinal)];
        Assert.Equal(files, new DirectoryInfo(right).EnumerateFiles().Select(static file => file.Name).Order(StringComparer.Ordinal));
        Assert.Empty(Directory.EnumerateDirectories(left));
        Assert.Empty(Directory.EnumerateDirectories(right));
        Assert.Equal(files, expected["Artifacts"]!.AsArray()
            .Select(static artifact => artifact!["DeliveredFileName"]!.GetValue<string>()).Order(StringComparer.Ordinal));
        Assert.All(files, name => Assert.Equal(File.ReadAllBytes(Path.Combine(left, name)),
            File.ReadAllBytes(Path.Combine(right, name))));
        Assert.All(expected["Artifacts"]!.AsArray(), artifact =>
        {
            JsonObject delivered = artifact!.AsObject();
            byte[] bytes = File.ReadAllBytes(Path.Combine(left, delivered["DeliveredFileName"]!.GetValue<string>()));
            Assert.Equal(bytes.LongLength, delivered["Size"]!.GetValue<long>());
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), delivered["Sha256"]!.GetValue<string>());
        });
    }
}
