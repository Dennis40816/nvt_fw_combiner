// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures the complete profiles renderer with both firmware sources.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Both public profiles spellings retain stdout, stderr and exit status across sources.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("list")]
    public async Task CliProfilesCommandsMatchV2Async(string? command)
    {
        string[] arguments = command is null ? [] : [command];
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);
        using StringWriter expectedOutput = new();
        using StringWriter expectedError = new();
        using StringWriter actualOutput = new();
        using StringWriter actualError = new();

        int expectedExit = await CliApplication.RunProfilesAsync(v2.CompositionCapabilityExperience,
            arguments, expectedOutput, expectedError);
        int actualExit = await CliApplication.RunProfilesAsync(current.CompositionCapabilityExperience,
            arguments, actualOutput, actualError);

        Assert.Equal(0, expectedExit);
        Assert.NotEmpty(expectedOutput.ToString());
        Assert.Empty(expectedError.ToString());
        Assert.Equal(new CliRunResult(expectedExit, expectedOutput.ToString(), expectedError.ToString()),
            new CliRunResult(actualExit, actualOutput.ToString(), actualError.ToString()));
    }
}
