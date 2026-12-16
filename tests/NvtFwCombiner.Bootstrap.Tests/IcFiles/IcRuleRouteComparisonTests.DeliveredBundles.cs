// Copyright (c) 2026. All rights reserved.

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
            CompositionHostServices host = await Comparison.CtrlRamHostAsync();

            CliRunResult result = await CliTestHarness.RunAbAsync(host,
                ["build", .. options, "--bundle-parent", workspace.Root, "--bundle-name", folder],
                TestContext.Current.CancellationToken);

            Assert.Equal(64, result.ExitCode);
            Assert.Equal(expected + Environment.NewLine, result.Error);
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
        DeliveredReportComparison.AssertDeliveredBundlesEqual(first, second);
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
}
