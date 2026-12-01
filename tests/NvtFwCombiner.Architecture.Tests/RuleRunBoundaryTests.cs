// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Keeps the staged rule use case inward-facing and unreachable from production roots.</summary>
public sealed partial class RuleRunBoundaryTests
{
    /// <summary>Application and CLI source cannot depend on profile or infrastructure adapters.</summary>
    [Theory]
    [InlineData("src/NvtFwCombiner.Application/RuleRun", "*.cs")]
    [InlineData("src/NvtFwCombiner.Cli", "RunCli*.cs")]
    public void RuleCallersHaveNoAdapterDependencies(string directory, string pattern)
    {
        string[] sources = Sources(directory, pattern);

        Assert.NotEmpty(sources);
        Assert.DoesNotContain(sources, path => AdapterNamespaceRegex().IsMatch(ReadText(Path.GetRelativePath(Root.FullName, path))));
    }

    /// <summary>No CLI, Bootstrap or Desktop composition root selects the staged service.</summary>
    [Fact]
    public void CompositionRootsDoNotRegisterRuleRun()
    {
        string[] sources = [.. Sources("src/NvtFwCombiner.Bootstrap", "CompositionHostServices*.cs"),
            .. Sources("src/NvtFwCombiner.Cli", "CliApplication*.cs"), .. Sources("src/NvtFwCombiner.Desktop", "*.cs")];

        Assert.NotEmpty(sources);
        Assert.DoesNotContain(sources, path => RegistrationSymbolRegex().IsMatch(ReadText(Path.GetRelativePath(Root.FullName, path))));
    }

    /// <summary>The forbidden-symbol guard rejects direct and qualified dependency/registration violations.</summary>
    [Theory]
    [InlineData("using NvtFwCombiner.Profiles.IcFiles;", true)]
    [InlineData("using NvtFwCombiner.Infrastructure.RuleRun;", true)]
    [InlineData("using NvtFwCombiner.Application.RuleRun;", false)]
    public void DependencyGuardHasPositiveAndNegativeControls(string text, bool forbidden)
    {
        Assert.Equal(forbidden, AdapterNamespaceRegex().IsMatch(text));
    }

    /// <summary>A production registration is detected while an unrelated owner remains allowed.</summary>
    [Theory]
    [InlineData("new RuleRunService(stages, clock)", true)]
    [InlineData("IRuleRunService Service { get; }", true)]
    [InlineData("new CompositionRunService(reader, clock)", false)]
    public void RegistrationGuardHasPositiveAndNegativeControls(string text, bool forbidden)
    {
        Assert.Equal(forbidden, RegistrationSymbolRegex().IsMatch(text));
    }

    /// <summary>The compiler migration guard allows its owner and adapter while rejecting a second caller.</summary>
    [Theory]
    [InlineData("src/NvtFwCombiner.Profiles/IcFiles/IcRuleCompiler.cs", true)]
    [InlineData("src/NvtFwCombiner.Infrastructure/RuleRun/IcRuleRunAdapter.Execution.cs", true)]
    [InlineData("src/NvtFwCombiner.Infrastructure/Other/IcRuleRunAdapter.Execution.cs", false)]
    [InlineData("src/NvtFwCombiner.Infrastructure/RuleRun/IcRuleRunAdapter.Execution.cs.extra", false)]
    [InlineData("src/NvtFwCombiner.Cli/OtherHandler.cs", false)]
    [InlineData("src/NvtFwCombiner.Bootstrap/CompositionHostServices.cs", false)]
    public void CompilerCallerGuardHasPositiveAndNegativeControls(string path, bool allowed)
    {
        ArgumentNullException.ThrowIfNull(path);

        Assert.Equal(allowed, IsAllowedRuleCompilerCaller(path));
    }

    /// <summary>The Saved Rule exclusion admits only listed full relative paths.</summary>
    [Theory]
    [InlineData("src/NvtFwCombiner.Infrastructure/RuleRun/IcRuleRunAdapter.cs", true)]
    [InlineData("src/NvtFwCombiner.Infrastructure/Files/SavedRuleFileCodec.cs", true)]
    [InlineData("src/NvtFwCombiner.Infrastructure/Files/SavedRuleStepCodec.Edit.cs", true)]
    [InlineData("src/NvtFwCombiner.Infrastructure/Files/SavedRuleStepCodec.Other.cs", false)]
    [InlineData("src/NvtFwCombiner.Infrastructure/Other/SavedRuleFileCodec.cs", false)]
    [InlineData("src/NvtFwCombiner.Infrastructure/Other/IcRuleRunAdapter.cs", false)]
    [InlineData("src/NvtFwCombiner.Infrastructure/RuleRun/IcRuleRunAdapter.cs.extra", false)]
    [InlineData("src/NvtFwCombiner.Bootstrap/IcRuleRunAdapter.cs", false)]
    public void SavedAdapterGuardHasPositiveAndNegativeControls(string path, bool allowed)
    {
        ArgumentNullException.ThrowIfNull(path);

        Assert.Equal(allowed, IsSavedRuleAdapter(path));
    }

    // Delete the no-registration guard only in the switch PR which removes the
    // four mode front ends/old handlers and supplies admission plus route parity.
    private static string[] Sources(string directory, string pattern)
    {
        return [.. Directory.EnumerateFiles(Path.Combine(Root.FullName, directory), pattern, SearchOption.AllDirectories)
            .Where(static path => !HasPathSegment(path, "obj") && !HasPathSegment(path, "bin"))];
    }

    [GeneratedRegex(@"\bNvtFwCombiner\.(?:Profiles|Infrastructure)\b", RegexOptions.CultureInvariant)]
    private static partial Regex AdapterNamespaceRegex();

    [GeneratedRegex(@"\b(?:IRuleRunService|RuleRunService|IcRuleRunAdapter|RunCliCommandHandler)\b", RegexOptions.CultureInvariant)]
    private static partial Regex RegistrationSymbolRegex();
}
