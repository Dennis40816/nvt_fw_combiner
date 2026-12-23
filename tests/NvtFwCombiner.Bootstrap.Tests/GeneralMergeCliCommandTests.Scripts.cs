using System.Text;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class GeneralMergeCliCommandTests
{
    /// <summary>Missing invocation consent lists every global and starts no script or publication.</summary>
    [Fact]
    public async Task GlobalScriptsWithoutConsentStopBeforeExecution()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, UserScriptIdentity script) = await ConfigureScriptAsync(workspace, resize: false);
        CompositionHostServices host = CompositionHostServices.Create(state);
        UserScriptLibraryResult second = await host.UserScriptCatalog.ImportAsync(
            "second.ps1", workspace.PathFor("example.ps1"), TestContext.Current.CancellationToken);
        Assert.Null(second.Failure);
        UserScriptCatalogSnapshot snapshot = Assert.IsType<UserScriptCatalogResult.Ready>(
            await host.UserScriptCatalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;
        _ = Assert.IsType<UserScriptCatalogResult.Ready>(await host.UserScriptCatalog.SaveGlobalsAsync(
            new([new(script), new(second.Identity!)], snapshot.Revision), TestContext.Current.CancellationToken));

        CliRunResult result = await RunScriptBuildAsync(workspace, state, []);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(script.Name, result.Error, StringComparison.Ordinal);
        Assert.Contains(script.Sha256, result.Error, StringComparison.Ordinal);
        Assert.Contains(second.Identity!.Name, result.Error, StringComparison.Ordinal);
        Assert.Contains(second.Identity.Sha256, result.Error, StringComparison.Ordinal);
        Assert.Contains("--allow-global-scripts", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        Assert.False(File.Exists(workspace.PathFor("output.bin")));
    }

    /// <summary>Flags admit the shared script run, including confirmed resizing; consent is never saved.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConsentedGlobalScriptsPublishCompleteOutput(bool resize)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, _) = await ConfigureScriptAsync(workspace, resize);
        string[] flags = resize ? ["--allow-global-scripts", "--allow-script-length-change"]
            : ["--allow-global-scripts"];
        string[] settings = Directory.GetFiles(Path.Combine(state, "user-scripts"), "*.json");
        byte[][] before = [.. settings.Select(File.ReadAllBytes)];

        CliRunResult result = await RunScriptBuildAsync(workspace, state, flags);

        Assert.Equal(0, result.ExitCode);
        Assert.True(File.Exists(workspace.PathFor("ran")));
        GoldenAssert.AssertEqualsGolden(resize ? [0xFF, 0xFF, 0xFF, 0xFF, 0x55, 2, 3, 4, 0] : [0xFF, 0xFF, 0xFF, 0xFF, 0x55, 2, 3, 4],
            File.ReadAllBytes(workspace.PathFor("output.bin")));
        GoldenAssert.AssertEqualsGolden((byte[])[1, 2, 3, 4], File.ReadAllBytes(workspace.PathFor("source.bin")));
        CliRunResult retry = await RunScriptBuildAsync(workspace, state, []);
        Assert.Equal(1, retry.ExitCode);
        Assert.Contains("--allow-global-scripts", retry.Error, StringComparison.Ordinal);
        for (int i = 0; i < settings.Length; i++) { GoldenAssert.AssertEqualsGolden(before[i], File.ReadAllBytes(settings[i])); }
    }

    /// <summary>A completed resized script cannot publish without length consent, even with a JSON report.</summary>
    [Fact]
    public async Task GlobalScriptLengthChangeWithoutFlagPublishesNothing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, _) = await ConfigureScriptAsync(workspace, resize: true);

        CliRunResult result = await RunScriptBuildAsync(workspace, state,
            ["--allow-global-scripts", "--report", workspace.PathFor("report.json")]);

        Assert.Equal(1, result.ExitCode);
        Assert.True(File.Exists(workspace.PathFor("ran")));
        Assert.False(File.Exists(workspace.PathFor("output.bin")));
        Assert.Contains("from 8 to 9 bytes", result.Error, StringComparison.Ordinal);
        Assert.Contains("--allow-script-length-change", result.Error, StringComparison.Ordinal);
    }

    /// <summary>A skipped global is not run and needs no consent; the run is still reported and nothing is saved.</summary>
    [Fact]
    public async Task SkippedGlobalScriptNeedsNoConsentAndRunsNothing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, UserScriptIdentity script) = await ConfigureScriptAsync(workspace, resize: false);
        string[] settings = Directory.GetFiles(Path.Combine(state, "user-scripts"), "*.json");
        byte[][] before = [.. settings.Select(File.ReadAllBytes)];

        CliRunResult result = await RunScriptBuildAsync(workspace, state, ["--skip-global-script", $"{script.Name}={script.Sha256}"]);

        Assert.True(result.ExitCode == 0, result.Error);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        GoldenAssert.AssertEqualsGolden((byte[])[0xFF, 0xFF, 0xFF, 0xFF, 1, 2, 3, 4], File.ReadAllBytes(workspace.PathFor("output.bin")));
        for (int i = 0; i < settings.Length; i++) { GoldenAssert.AssertEqualsGolden(before[i], File.ReadAllBytes(settings[i])); }
    }

    /// <summary>Skipping one global does not consent to the other: only the unskipped one is listed.</summary>
    [Fact]
    public async Task SkippingOneGlobalStillRequiresConsentForTheOther()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, UserScriptIdentity script) = await ConfigureScriptAsync(workspace, resize: false);
        CompositionHostServices host = CompositionHostServices.Create(state);
        UserScriptLibraryResult second = await host.UserScriptCatalog.ImportAsync(
            "second.ps1", workspace.PathFor("example.ps1"), TestContext.Current.CancellationToken);
        Assert.Null(second.Failure);
        UserScriptCatalogSnapshot snapshot = Assert.IsType<UserScriptCatalogResult.Ready>(
            await host.UserScriptCatalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;
        _ = Assert.IsType<UserScriptCatalogResult.Ready>(await host.UserScriptCatalog.SaveGlobalsAsync(
            new([new(script), new(second.Identity!)], snapshot.Revision), TestContext.Current.CancellationToken));

        CliRunResult result = await RunScriptBuildAsync(workspace, state, ["--skip-global-script", $"{script.Name}={script.Sha256}"]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(second.Identity!.Name, result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain($"Global script '{script.Name}'", result.Error, StringComparison.Ordinal);
        Assert.Contains("--allow-global-scripts", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        Assert.False(File.Exists(workspace.PathFor("output.bin")));
    }

    /// <summary>With consent, a skip of one global leaves the other global to run alone.</summary>
    [Fact]
    public async Task SkippingOneGlobalWithConsentRunsOnlyTheOther()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, UserScriptIdentity script) = await ConfigureScriptAsync(workspace, resize: false);
        CompositionHostServices host = CompositionHostServices.Create(state);
        UserScriptLibraryResult second = await host.UserScriptCatalog.ImportAsync(
            "second.ps1", workspace.PathFor("example.ps1"), TestContext.Current.CancellationToken);
        Assert.Null(second.Failure);
        UserScriptCatalogSnapshot snapshot = Assert.IsType<UserScriptCatalogResult.Ready>(
            await host.UserScriptCatalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;
        _ = Assert.IsType<UserScriptCatalogResult.Ready>(await host.UserScriptCatalog.SaveGlobalsAsync(
            new([new(script), new(second.Identity!)], snapshot.Revision), TestContext.Current.CancellationToken));

        CliRunResult result = await RunScriptBuildAsync(workspace, state,
            ["--allow-global-scripts", "--skip-global-script", $"{script.Name}={script.Sha256}"]);

        Assert.True(result.ExitCode == 0, result.Error);
        Assert.Equal("ran", File.ReadAllText(workspace.PathFor("ran")));
        GoldenAssert.AssertEqualsGolden((byte[])[0xFF, 0xFF, 0xFF, 0xFF, 0x55, 2, 3, 4], File.ReadAllBytes(workspace.PathFor("output.bin")));
    }

    /// <summary>A stale skip must not let the consent flag run the script it was meant to hold back.</summary>
    [Theory]
    [InlineData("example.ps1", "0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("other.ps1", null)]
    public async Task SkipThatMatchesNoGlobalIsAUsageErrorEvenWithConsent(string name, string? sha256)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, UserScriptIdentity script) = await ConfigureScriptAsync(workspace, resize: false);

        CliRunResult result = await RunScriptBuildAsync(workspace, state,
            ["--allow-global-scripts", "--skip-global-script", $"{name}={sha256 ?? script.Sha256}"]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains("matches no configured global script", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        Assert.False(File.Exists(workspace.PathFor("output.bin")));
    }

    /// <summary>A skip needs the exact name and a full digest, so a malformed value is a usage error before any run.</summary>
    [Theory]
    [InlineData("example.ps1")]
    [InlineData("example.ps1=abc")]
    [InlineData("=0000000000000000000000000000000000000000000000000000000000000000")]
    public async Task MalformedSkipIsAUsageError(string value)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, _) = await ConfigureScriptAsync(workspace, resize: false);

        CliRunResult result = await RunScriptBuildAsync(workspace, state, ["--skip-global-script", value]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains("--skip-global-script expects name=sha256", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        Assert.False(File.Exists(workspace.PathFor("output.bin")));
    }

    internal static async Task<(string State, UserScriptIdentity Script)> ConfigureScriptAsync(
        TempWorkspace workspace, bool resize)
    {
        string state = workspace.PathFor("state");
        CompositionHostServices host = CompositionHostServices.Create(state);
        string marker = workspace.PathFor("ran").Replace("'", "''", StringComparison.Ordinal);
        string source = $$"""
            param([string]$requestPath)
            $ErrorActionPreference = 'Stop'
            $request = Get-Content -LiteralPath $requestPath -Raw | ConvertFrom-Json
            $inputArtifact = @($request.inputs | Where-Object { $_.slot -ceq 'customized-merge-map-1' })[0]
            [byte[]]$original = [IO.File]::ReadAllBytes($inputArtifact.path)
            [byte[]]$work = [IO.File]::ReadAllBytes('work.bin')
            $work[4] = $original[0] -bxor 0x54
            {{(resize ? "$work = [byte[]]($work + 0)" : "")}}
            [IO.File]::WriteAllBytes('work.bin', $work)
            [IO.File]::AppendAllText('{{marker}}', 'ran')
            """;
        string path = workspace.Write("example.ps1", Encoding.UTF8.GetBytes(source));
        UserScriptLibraryResult imported = await host.UserScriptCatalog.ImportAsync(
            "example.ps1", path, TestContext.Current.CancellationToken);
        Assert.Null(imported.Failure);
        UserScriptCatalogSnapshot snapshot = Assert.IsType<UserScriptCatalogResult.Ready>(
            await host.UserScriptCatalog.ReadCatalogAsync([], TestContext.Current.CancellationToken)).Snapshot;
        _ = Assert.IsType<UserScriptCatalogResult.Ready>(await host.UserScriptCatalog.SaveGlobalsAsync(
            new([new(imported.Identity!)], snapshot.Revision), TestContext.Current.CancellationToken));
        return (state, imported.Identity!);
    }

    private static async Task<CliRunResult> RunScriptBuildAsync(TempWorkspace workspace, string state, string[] flags)
    {
        string source = workspace.Write("source.bin", [1, 2, 3, 4]);
        using StringWriter output = new();
        using StringWriter error = new();
        int exit = await CliApplication.RunAsync(
            ["customized-merge", "build", "--profile", "NT51926", "--size", "8",
                "--mapping", $"0+4+4={source}", "--output", workspace.PathFor("output.bin"), .. flags],
            output, error, () => state, TestContext.Current.CancellationToken);
        return new(exit, output.ToString(), error.ToString());
    }
}
