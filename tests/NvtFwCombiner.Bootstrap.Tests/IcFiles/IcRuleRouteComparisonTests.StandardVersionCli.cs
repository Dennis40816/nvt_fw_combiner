// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the real IC CLI version build with the independent V2 public host.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {

        /// <summary>The IC CLI preserves illegal, incomplete and preview-only option refusals before writing output.</summary>
        [Theory]
        [InlineData("build", "--firmware-version", "GG", "--firmware-sub-version", "00")]
        [InlineData("build", "--firmware-version", "100", "--firmware-sub-version", "00")]
        [InlineData("build", "--firmware-sub-version", "04", "--firmware-version", "-1")]
        [InlineData("build", "--firmware-sub-version", "04", null, null)]
        [InlineData("build", "--firmware-version", "27", null, null)]
        [InlineData("preview", "--firmware-version", "27", "--firmware-sub-version", "04")]
        public async Task StandardVersionCliRetainsOptionRefusals(string action, string option, string value, string? secondOption, string? secondValue)
        {
            ArgumentNullException.ThrowIfNull(action);
            ArgumentNullException.ThrowIfNull(option);
            ArgumentNullException.ThrowIfNull(value);
            using TempWorkspace workspace = TempWorkspace.Create("standard-version-cli-refusal");
            string destination = workspace.PathFor("refused.bin");
            string[] pair = secondOption is null ? [] : [secondOption, secondValue!];

            CliRunResult actual = await CliTestHarness.RunAsync([ExperienceIds.CtrlRamReplace, action,
                "--profile", "NT51929", "--ic-num", "single", "--base", workspace.PathFor("absent.bin"),
                "--output", destination, option, value, .. pair], TestContext.Current.CancellationToken);

            Assert.Equal(64, actual.ExitCode);
            Assert.Contains(action == "preview" ? "available only for ctrlram-replace build" :
                secondOption is null ? "must be supplied together" : "require two hexadecimal digits", actual.Error, StringComparison.Ordinal);
            Assert.False(File.Exists(destination));
        }
    }

}
