// Copyright (c) 2026. All rights reserved.

using System.Diagnostics;
using Nvt.Core.Processes;
using NvtFwCombiner.Infrastructure.Tests.ExternalTools;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Tests.VersionManagement;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Checks complete child environments at the existing host and runner boundary.</summary>
[Collection(nameof(ReadyProbeProcessSerialGroup))]
public sealed partial class UserScriptHostTests
{
    /// <summary>Both probe and script receive only the whitelist in every user-script placement and language.</summary>
    [Theory]
    [InlineData(UserScriptLanguage.Python, UserScriptPhase.Pre)]
    [InlineData(UserScriptLanguage.Python, UserScriptPhase.Post)]
    [InlineData(UserScriptLanguage.Python, UserScriptPhase.Global)]
    [InlineData(UserScriptLanguage.PowerShell, UserScriptPhase.Pre)]
    [InlineData(UserScriptLanguage.PowerShell, UserScriptPhase.Post)]
    [InlineData(UserScriptLanguage.PowerShell, UserScriptPhase.Global)]
    public async Task ProbeAndScriptExcludeHostSecretsAndReceiveExactEnvironment(
        UserScriptLanguage language, UserScriptPhase phase)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-environment");
        using HostEnvironmentScope secret = new("NFC_TEST_SECRET_TOKEN", "synthetic-secret-do-not-inherit");
        ScriptRunner runner = new();
        UserScriptRunner host = CreateHost(workspace, runner);

        UserScriptOutcome outcome = await host.RunUserScriptAsync(
            CreateRequest(phase: phase, language: language), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptOutcomeKind.Usable, outcome.Kind);
        Assert.Equal(2, runner.Commands.Count);
        Assert.All(runner.Commands, command => AssertExactUserEnvironment(command, language));
    }

    /// <summary>The policy reads only the OS key and does not manufacture a missing host variable.</summary>
    [Theory]
    [InlineData(UserScriptLanguage.Python)]
    [InlineData(UserScriptLanguage.PowerShell)]
    public void MissingOperatingSystemVariableIsNotInherited(UserScriptLanguage language)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-environment");
        List<string> requested = [];

        Dictionary<string, string> actual = UserScriptEnvironment.Create(language, workspace.Root, name =>
        {
            requested.Add(name);
            return null;
        });

        Assert.Equal(["SystemRoot"], requested);
        Dictionary<string, string> expected = ExpectedRuntimeEnvironment(language, workspace.Root);
        Assert.Equal(expected.OrderBy(pair => pair.Key, StringComparer.Ordinal),
            actual.OrderBy(pair => pair.Key, StringComparer.Ordinal));
    }

    /// <summary>Windows lookup is case-insensitive and all emitted names are unique regardless of case.</summary>
    [Fact]
    public void WindowsWhitelistAcceptsMixedCaseHostNameWithoutCaseOnlyDuplicates()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-environment");
        Dictionary<string, string> host = new(StringComparer.OrdinalIgnoreCase)
        {
            ["sYsTeMrOoT"] = workspace.Root,
            ["tEmP"] = "must-not-inherit",
            ["pYtHoNpAtH"] = "must-not-inherit",
            ["NFC_TEST_SECRET_TOKEN"] = "must-not-inherit",
        };

        Dictionary<string, string> actual = UserScriptEnvironment.Create(
            UserScriptLanguage.Python, workspace.Root,
            name => host.TryGetValue(name, out string? value) ? value : null);

        Assert.Equal(["PYTHONDONTWRITEBYTECODE", "PYTHONUTF8", "SystemRoot", "TEMP", "TMP"],
            actual.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(workspace.Root, actual["SystemRoot"]);
        Assert.Equal(workspace.Root, actual["TEMP"]);
        Assert.Equal(actual.Count, actual.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    /// <summary>A typed command owns its snapshot instead of retaining the caller's mutable dictionary.</summary>
    [Fact]
    public void EnvironmentOverrideIsAnOwnedReadOnlySnapshot()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-environment");
        Dictionary<string, string> source = new() { ["TEMP"] = workspace.Root };
        ExternalProcessStartInfo command = new("interpreter", workspace.Root, [], TimeSpan.FromSeconds(1), source);

        source["TEMP"] = "changed-after-admission";
        IReadOnlyDictionary<string, string> snapshot = Assert.IsType<IReadOnlyDictionary<string, string>>(
            command.EnvironmentOverride, exactMatch: false);

        Assert.Equal(workspace.Root, snapshot["TEMP"]);
        Assert.Equal(OperatingSystem.IsWindows(), snapshot.ContainsKey("temp"));
        IDictionary<string, string> writableView = Assert.IsType<IDictionary<string, string>>(snapshot, exactMatch: false);
        _ = Assert.Throws<NotSupportedException>(() => writableView.Add("secret", "refused"));
    }

    /// <summary>A non-null empty override clears inheritance rather than behaving like the null legacy default.</summary>
    [Fact]
    public void EmptyOverrideDoesNotInheritHostEnvironment()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-environment");
        Dictionary<string, string> empty = [];
        ExternalProcessStartInfo command = new("interpreter", workspace.Root, [], TimeSpan.FromSeconds(1),
            empty);

        ProcessStartInfo actual = CoreProcessHooks.CreateProcessStartInfo(command);

        Assert.Empty(actual.Environment);
    }

    /// <summary>Windows refuses two override entries that differ only by case instead of choosing one silently.</summary>
    [Fact]
    public void WindowsOverrideRejectsCaseOnlyDuplicateNames()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows environment name semantics.");
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-environment");
        Dictionary<string, string> source = new(StringComparer.Ordinal)
        {
            ["TEMP"] = workspace.Root,
            ["temp"] = "duplicate-must-be-refused",
        };

        _ = Assert.Throws<ArgumentException>(() => new ExternalProcessStartInfo(
            "interpreter", workspace.Root, [], TimeSpan.FromSeconds(1), source));
    }

    private static void AssertExactUserEnvironment(ExternalProcessStartInfo command, UserScriptLanguage language)
    {
        Dictionary<string, string> expected = ExpectedRuntimeEnvironment(language, command.WorkingDirectory);
        string? systemRoot = Environment.GetEnvironmentVariable("SystemRoot");
        if (systemRoot is not null)
        {
            expected.Add("SystemRoot", systemRoot);
        }

        IReadOnlyDictionary<string, string> snapshot = Assert.IsType<IReadOnlyDictionary<string, string>>(
            command.EnvironmentOverride, exactMatch: false);
        ProcessStartInfo actual = CoreProcessHooks.CreateProcessStartInfo(command);
        Assert.Equal(expected.OrderBy(pair => pair.Key, StringComparer.Ordinal),
            snapshot.OrderBy(pair => pair.Key, StringComparer.Ordinal));
        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), actual.Environment.Keys.Order(StringComparer.Ordinal));
        Assert.All(expected, pair => Assert.Equal(pair.Value, actual.Environment[pair.Key]));
        Assert.Equal(actual.Environment.Count, actual.Environment.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    private static Dictionary<string, string> ExpectedRuntimeEnvironment(UserScriptLanguage language, string directory)
    {
        return language == UserScriptLanguage.Python
            ? new() { ["TEMP"] = directory, ["TMP"] = directory, ["PYTHONUTF8"] = "1", ["PYTHONDONTWRITEBYTECODE"] = "1" }
            : new() { ["TEMP"] = directory, ["TMP"] = directory };
    }

    private sealed class HostEnvironmentScope : IDisposable
    {
        // The non-parallel collection owns process-state mutation until this scope restores it.
        private readonly string _name;
        private readonly string? _previous;

        internal HostEnvironmentScope(string name, string value)
        {
            _name = name;
            _previous = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Environment.SetEnvironmentVariable(_name, _previous);
        }
    }
}
