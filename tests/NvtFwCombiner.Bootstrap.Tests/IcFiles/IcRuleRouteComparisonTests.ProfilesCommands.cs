// Copyright (c) 2026. All rights reserved.

using System.Reflection;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures the complete profiles renderer with both firmware sources.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Both public profiles spellings retain stdout, stderr and exit status across sources.</summary>
        [Theory]
        [InlineData(null)]
        [InlineData("list")]
        public async Task CliProfilesCommandsMatchV2Async(string? command)
        {
            string[] arguments = command is null ? [] : [command];
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CompositionHostServices current = await Comparison.CtrlRamHostAsync(true);
            using StringWriter expectedOutput = new();
            using StringWriter expectedError = new();
            using StringWriter actualOutput = new();
            using StringWriter actualError = new();

            int expectedExit = await RenderProfilesAsync(v2, arguments, expectedOutput, expectedError);
            int actualExit = await RenderProfilesAsync(current, arguments, actualOutput, actualError);

            Assert.Equal(0, expectedExit);
            Assert.NotEmpty(expectedOutput.ToString());
            Assert.Empty(expectedError.ToString());
            Assert.Equal(new CliRunResult(expectedExit, expectedOutput.ToString(), expectedError.ToString()),
                new CliRunResult(actualExit, actualOutput.ToString(), actualError.ToString()));
        }
    }

    // The public CLI entry builds its own host, so the private renderer is the only seam that can take either source.
    private static Task<int> RenderProfilesAsync(CompositionHostServices host, string[] arguments,
        TextWriter output, TextWriter error)
    {
        MethodInfo renderer = typeof(CliApplication).GetMethod("RunProfilesAsync", BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingMethodException(nameof(CliApplication), "RunProfilesAsync");
        return Assert.IsType<Task<int>>(renderer.Invoke(null, [host.CompositionCapabilityExperience, arguments, output, error]),
            exactMatch: false);
    }
}
