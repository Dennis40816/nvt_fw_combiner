// Copyright (c) 2026. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Enforces the single approved user-script environment override path.</summary>
public sealed partial class HostInfrastructureBoundaryTests
{
    private const string UserScriptEnvironmentOwner =
        "src/NvtFwCombiner.Infrastructure/UserScripts/UserScriptEnvironment.cs";

    /// <summary>A second file is refused even with the same name, a nearby directory, or similar path spelling.</summary>
    [Theory]
    [InlineData("src/NvtFwCombiner.Infrastructure/ExternalTools/SecondEnvironment.cs")]
    [InlineData("src/NvtFwCombiner.Infrastructure/ExternalTools/UserScriptEnvironment.cs")]
    [InlineData("src/NvtFwCombiner.Infrastructure/UserScripts/SecondEnvironment.cs")]
    [InlineData("src/NvtFwCombiner.Infrastructure/UserScripts/Nested/UserScriptEnvironment.cs")]
    [InlineData("src/NvtFwCombiner.Infrastructure/UserScripts/UserScriptEnvironment.cs.extra.cs")]
    [InlineData("src/NvtFwCombiner.Infrastructure/UserScripts/userscriptenvironment.cs")]
    public void EnvironmentOverrideExceptionRejectsEverySecondFile(string secondPath)
    {
        (string Path, string Source)[] sources =
        [
            (UserScriptEnvironmentOwner, "read = Environment.GetEnvironmentVariable;"),
            (secondPath, "start.Environment.Clear();"),
        ];

        Assert.Equal([secondPath], FindUnexpectedEnvironmentOverridePaths(sources));
    }

    /// <summary>The guard recognizes indexed, cleared, added and legacy collection environment access.</summary>
    [Theory]
    [InlineData("start.Environment.Clear();")]
    [InlineData("start.Environment[\"TOKEN\"] = value;")]
    [InlineData("start.Environment.Add(\"TOKEN\", value);")]
    [InlineData("start . EnvironmentVariables.Clear();")]
    public void EnvironmentOverrideGuardDetectsForbiddenAccess(string source)
    {
        const string path = "src/NvtFwCombiner.Infrastructure/ExternalTools/SecondOwner.cs";

        Assert.Equal([path], FindUnexpectedEnvironmentOverridePaths([(path, source)]));
    }

    private static void AssertUserScriptEnvironmentOverrideBoundary()
    {
        (string Path, string Source)[] sources =
        [
            .. Directory.EnumerateFiles(Path.Combine(Root.FullName, "src", "NvtFwCombiner.Infrastructure"),
                    "*.cs", SearchOption.AllDirectories)
                .Where(path => !HasPathSegment(path, "bin") && !HasPathSegment(path, "obj"))
                .Select(path => (Path.GetRelativePath(Root.FullName, path).Replace('\\', '/'), File.ReadAllText(path))),
        ];

        Assert.Equal([UserScriptEnvironmentOwner], sources
            .Where(source => source.Source.Contains("class UserScriptEnvironment", StringComparison.Ordinal))
            .Select(source => source.Path));
        Assert.Empty(FindUnexpectedEnvironmentOverridePaths(sources));
        string[] callers = ["UserScriptRunner", "StagedExternalProcessorHost.ScriptCatalog"];
        foreach (string caller in callers)
        {
            AssertContainsAll(ReadText($"src/NvtFwCombiner.Infrastructure/ExternalTools/{caller}.cs"),
                "using Nvt.Core.Processes;", "ExternalProcessStartInfo command = new(",
                "UserScriptEnvironment.Create(");
        }
    }

    private static string[] FindUnexpectedEnvironmentOverridePaths(IEnumerable<(string Path, string Source)> sources)
    {
        return [.. sources
            .Where(source => ProcessEnvironmentAccess().IsMatch(source.Source))
            .Select(source => source.Path).Order(StringComparer.Ordinal)];
    }

    [GeneratedRegex(@"\.\s*Environment(?:Variables)?\b")]
    private static partial Regex ProcessEnvironmentAccess();
}
