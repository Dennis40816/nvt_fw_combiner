// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures discovery and diagnostic outputs without rebuilding their renderers.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Enumerates unfiltered discovery, each filter, IC aliases and invalid filter combinations.</summary>
    public static TheoryData<string[]> DiscoveryFilterCases()
    {
        TheoryData<string[]> cases = [];
        cases.Add(["list"]);
        cases.Add([]);
        cases.Add(["unknown"]);
        cases.Add(["list", "--profile", "NT51929"]);
        cases.Add(["list", "--ic-num", "single"]);
        cases.Add(["list", "--unknown", "value"]);
        cases.Add(["list", "--workflow", "unknown"]);
        cases.Add(["list", "--workflow", "general-merge"]);
        cases.Add(["list", "--workflow", "general-replace"]);
        string[] workflows = ["standard-merge", "ab-merge", "ctrlram-replace"];
        string[] ics = ["NT51917", "NT51919", "NT51923", "NT51925", "NT51926", "NT51927",
            "NT51928", "NT51929", "NT51932", "NT51950", "NT51951"];
        string[] counts = ["single", "cascade", "cascade_2to8", "2", "3", "8", "invalid"];
        foreach (string workflow in workflows)
        {
            cases.Add(["list", "--workflow", workflow]);
            cases.Add(["list", "--workflow", workflow, "--ic-num", "single"]);
            cases.Add(["list", "--workflow", workflow, "--profile", "unknown"]);
            foreach (string ic in ics)
            {
                cases.Add(["list", "--workflow", workflow, "--profile", ic]);
                cases.Add(["list", "--workflow", workflow, "--profile", ic.Replace("NT", "", StringComparison.Ordinal)]);
                foreach (string count in counts)
                {
                    cases.Add(["list", "--workflow", workflow, "--profile", ic, "--ic-num", count]);
                }
            }
        }
        return cases;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Compares complete discovery stdout, stderr and exit status through the actual CLI renderer.</summary>
        [Theory]
        [MemberData(nameof(DiscoveryFilterCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task CliWorkflowDiscoveryMatchesV2Async(string[] arguments)
        {
            ArgumentNullException.ThrowIfNull(arguments);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            CliRunResult expected = await RunWorkflowDiscoveryAsync(v2, arguments);
            CliRunResult actual = await RunWorkflowDiscoveryAsync(current, arguments);

            Assert.Equal(expected, actual);
        }

        /// <summary>Compares complete profile-list data consumed by both profiles spellings; renderer injection remains unavailable.</summary>
        [Fact]
        public async Task CliProfileListingProductsMatchV2Async()
        {
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);

            IReadOnlyList<CapabilityProfileSummary> expectedStandard = v2.CompositionCapabilityExperience.GetStandardMergeProfileSummaries();
            IReadOnlyList<CapabilityProfileSummary> expectedAb = v2.CompositionCapabilityExperience.GetAbMergeProfileSummaries();

            Assert.NotEmpty(expectedStandard);
            Assert.NotEmpty(expectedAb);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedStandard,
                current.CompositionCapabilityExperience.GetStandardMergeProfileSummaries(), "profiles.standard"));
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedAb,
                current.CompositionCapabilityExperience.GetAbMergeProfileSummaries(), "profiles.ab"));
        }

        /// <summary>Doctor compares complete live diagnostics, catalog availability and its actual CLI refusal/exit policy.</summary>
        [Fact]
        public async Task CliDoctorMatchesV2Async()
        {
            CompositionHostServices v2 = await Comparison.CreateCtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CreateCtrlRamHostAsync(true);
            using StringWriter expected = new();
            using StringWriter actual = new();

            int expectedExit = await CliApplication.RunDoctorAsync(v2.CreateSystemInformationService("measurement"),
                expected, TestContext.Current.CancellationToken);
            int actualExit = await CliApplication.RunDoctorAsync(current.CreateSystemInformationService("measurement"),
                actual, TestContext.Current.CancellationToken);

            Assert.Equal(expectedExit, actualExit);
            Assert.Equal(expected.ToString(), actual.ToString());
        }

        /// <summary>Exact profile IDs and IC aliases preserve the full V2 selection success or refusal output.</summary>
        [Theory]
        [InlineData("NT51929")]
        [InlineData("51929")]
        [InlineData(" nt51929 ")]
        [InlineData("nt51929-ab-merge")]
        [InlineData("unknown")]
        public async Task CliAbProfileSelectorsMatchV2Async(string selector)
        {
            ArgumentNullException.ThrowIfNull(selector);
            using TempWorkspace workspace = TempWorkspace.Create("cli-selector-parity");
            string tp = workspace.Write("tp.bin", DeliveryTp("NT51929", 1));
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            string[] arguments = ["preview", .. DeliveryArguments(selector, null, tp, tp, false)];

            CliRunResult expected = await CliTestHarness.RunAbAsync(v2, arguments, TestContext.Current.CancellationToken);
            CliRunResult actual = await CliTestHarness.RunAbAsync(current, arguments, TestContext.Current.CancellationToken);

            Assert.Equal(expected, actual);
        }

        /// <summary>Both public profiles spellings use the same complete production listing.</summary>
        [Fact]
        public async Task CliProfilesSpellingsKeepTheCompleteListingAsync()
        {
            CliRunResult implicitList = await CliTestHarness.RunAsync(["profiles"], TestContext.Current.CancellationToken);
            CliRunResult explicitList = await CliTestHarness.RunAsync(["profiles", "list"], TestContext.Current.CancellationToken);

            Assert.Equal(0, implicitList.ExitCode);
            Assert.NotEmpty(implicitList.Output);
            Assert.Empty(implicitList.Error);
            Assert.Equal(implicitList, explicitList);
        }

        /// <summary>The source-independent self-test retains its entire unsafe-registry diagnostic and failure status.</summary>
        [Fact]
        public async Task CliVersionSelfTestKeepsCompleteRegistryRefusalAsync()
        {
            CliRunResult result = await CliTestHarness.RunAsync(
                ["version-self-test", "--registry", "http://unsafe.example/registry.json"], TestContext.Current.CancellationToken);

            Assert.Equal(1, result.ExitCode);
            Assert.Empty(result.Error);
            Assert.Equal("Registry: UnsafeLocator" + Environment.NewLine +
                "Registry replica 1: Role=Primary; Issue=UnsafeLocator; Revision=; Selected=False" + Environment.NewLine,
                result.Output);
        }

        /// <summary>Malformed self-test arguments retain the entire usage refusal before host construction.</summary>
        [Fact]
        public async Task CliVersionSelfTestKeepsCompleteUsageRefusalAsync()
        {
            CliRunResult result = await CliTestHarness.RunAsync(
                ["version-self-test", "--unknown"], TestContext.Current.CancellationToken);

            Assert.Equal(64, result.ExitCode);
            Assert.Empty(result.Output);
            Assert.Equal("usage: nvt_fw_combiner version-self-test [--registry <https-uri-or-absolute-path>]" +
                Environment.NewLine, result.Error);
        }
    }

    private static async Task<CliRunResult> RunWorkflowDiscoveryAsync(CompositionHostServices host, string[] arguments)
    {
        using StringWriter output = new();
        using StringWriter error = new();
        int exit = await CliApplication.RunWorkflowsAsync(host.CompositionCapabilityExperience, host.CtrlRamAuthoring,
            arguments, output, error);
        return new CliRunResult(exit, output.ToString(), error.ToString());
    }
}
