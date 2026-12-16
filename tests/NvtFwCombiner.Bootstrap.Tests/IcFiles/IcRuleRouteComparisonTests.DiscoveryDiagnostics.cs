// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures discovery and diagnostic outputs without rebuilding their renderers.</summary>
public sealed partial class IcRuleRouteComparisonTests
{

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {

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

}
