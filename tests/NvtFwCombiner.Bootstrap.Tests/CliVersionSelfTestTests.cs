using VersionEnvironmentSelfTestResult = Nvt.Core.Launcher.Integration.VersionEnvironmentSelfTestResult;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Protects the CLI wrapper over the exact Version-page self-test use case.</summary>
public sealed class CliVersionSelfTestTests
{
    /// <summary>The command reaches the production Registry adapter and preserves its typed issue.</summary>
    [Fact]
    public async Task VersionSelfTestUsesProductionRegistryAdapter()
    {
        CliRunResult result = await CliTestHarness.RunAsync(
            ["version-self-test", "--registry", "http://unsafe.example/registry.json"],
            TestContext.Current.CancellationToken);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Registry: UnsafeLocator", result.Output, StringComparison.Ordinal);
        Assert.Contains(
            "Registry replica 1: Role=Primary; Issue=UnsafeLocator; Revision=; Selected=False",
            result.Output,
            StringComparison.Ordinal);
        Assert.Equal(string.Empty, result.Error);
        Assert.DoesNotContain("unsafe.example", result.Output, StringComparison.Ordinal);
    }

    /// <summary>The adapter prints typed admission results without exposing private source roots.</summary>
    [Fact]
    public async Task VersionSelfTestPrintsTypedAdmissionWithoutPrivatePaths()
    {
        const string privateRoot = @"G:\private\packages";
        VersionEnvironmentSelfTestResult selfTest = await VersionSelfTestCases.VerifiedAsync(privateRoot, "1.0.1");
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await CliApplication.RunVersionEnvironmentSelfTestAsync(
            _ => ValueTask.FromResult(selfTest),
            output, error,
            TestContext.Current.CancellationToken);

        Assert.Equal(0, exitCode);
        Assert.Empty(error.ToString());
        Assert.Contains("Self-test passed: 1/1 automatic sources verified.", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("Registry: None", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("Accepted Registry revision: 8", output.ToString(), StringComparison.Ordinal);
        Assert.Contains(
            "Role=Primary; Issue=None; Revision=8; Selected=True",
            output.ToString(),
            StringComparison.Ordinal);
        Assert.Contains(
            "Role=Backup 1; Issue=None; Revision=7; Selected=False",
            output.ToString(),
            StringComparison.Ordinal);
        Assert.Contains(
            "Status=Latest; Catalog=None; Package=None; Newest=1.0.1; Verified=True",
            output.ToString(),
            StringComparison.Ordinal);
        Assert.DoesNotContain(privateRoot, output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>CLI prints the same Registry, authority and fallback facts exercised by Settings, in order.</summary>
    [Fact]
    public async Task VersionSelfTestUsesSharedRegistryAndCandidateOutcomes()
    {
        const string missing = "Registry replica 1: Role=Primary; Issue=RegistryMissing; Revision=; Selected=False";
        const string selected = "Registry replica 2: Role=Backup 1; Issue=None; Revision=8; Selected=True";
        const string accepted = "Accepted Registry revision: 8";
        const string unavailable = "Candidate 1: Status=Latest; Catalog=SourceUnavailable; Package=; Newest=; Verified=False";

        await AssertOutputAsync(await VersionSelfTestCases.MissingRegistry, 1, "Registry: RegistryMissing", missing,
            "Registry replica 2: Role=Backup 1; Issue=RegistryTimedOut; Revision=; Selected=False");
        await AssertOutputAsync(await VersionSelfTestCases.StateUnavailable, 1, "Registry: None",
            "Registry authority: StateUnavailable", missing, selected);
        await AssertOutputAsync(await VersionSelfTestCases.Rollback, 1, "Registry: None",
            "Registry authority: RevisionRollback", accepted, missing,
            "Registry replica 2: Role=Backup 1; Issue=None; Revision=7; Selected=True");
        await AssertOutputAsync(await VersionSelfTestCases.Unverified, 1, "Registry: None", accepted, missing, selected, unavailable);
        await AssertOutputAsync(await VersionSelfTestCases.Partial, 0, "Registry: None", accepted, missing, selected, unavailable,
            "Candidate 2: Status=Available; Catalog=None; Package=None; Newest=0.10.6; Verified=True");
    }

    /// <summary>One usable fallback keeps success and reports incomplete verification in English across UI cultures.</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("zh-TW")]
    public async Task FallbackWarnsWithVerifiedSourceCount(string language)
    {
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(language);
        VersionEnvironmentSelfTestResult result = await VersionSelfTestCases.Partial;
        using StringWriter output = new();
        using StringWriter error = new();
        int exit = await CliApplication.RunVersionEnvironmentSelfTestAsync(
            _ => ValueTask.FromResult(result), output, error, TestContext.Current.CancellationToken);

        Assert.Equal(0, exit);
        Assert.Equal(
            "Self-test needs attention." + Environment.NewLine +
            "Verified automatic sources: 1/2; Latest, Available." + Environment.NewLine +
            "Check the update source." + Environment.NewLine, error.ToString());
    }

    private static async Task AssertOutputAsync(VersionEnvironmentSelfTestResult result, int expectedExit, params string[] lines)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await CliApplication.RunVersionEnvironmentSelfTestAsync(
            _ => ValueTask.FromResult(result), output, error, TestContext.Current.CancellationToken);

        Assert.Equal(expectedExit, exit);
        Assert.Equal(string.Join(Environment.NewLine, lines) + Environment.NewLine, output.ToString());
    }

    /// <summary>Malformed command arguments fail before any network or filesystem access.</summary>
    [Fact]
    public async Task VersionSelfTestRejectsMalformedArguments()
    {
        CliRunResult result = await CliTestHarness.RunAsync(
            ["version-self-test", "--unknown"],
            TestContext.Current.CancellationToken);

        Assert.Equal(64, result.ExitCode);
        Assert.Equal(string.Empty, result.Output);
        Assert.Contains("usage: nvt_fw_combiner version-self-test", result.Error, StringComparison.Ordinal);
    }
}
