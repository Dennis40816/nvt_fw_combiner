// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Keeps Composition as the only production executor.</summary>
public sealed partial class RuleRunBoundaryTests
{
    /// <summary>The Saved Rule step editor cannot depend on profile or infrastructure adapters.</summary>
    [Fact]
    public void RuleCallersHaveNoAdapterDependencies()
    {
        string[] sources = Sources("src/NvtFwCombiner.Application/RuleRun", "*.cs");

        Assert.NotEmpty(sources);
        Assert.DoesNotContain(sources, path => AdapterNamespaceRegex().IsMatch(ReadText(Path.GetRelativePath(Root.FullName, path))));
    }

    /// <summary>No CLI, Bootstrap or Desktop composition root may restore the retired executor.</summary>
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
    [InlineData("service.ForRuleRun()", true)]
    [InlineData("new CompositionRunService(reader, clock)", false)]
    public void RegistrationGuardHasPositiveAndNegativeControls(string text, bool forbidden)
    {
        Assert.Equal(forbidden, RegistrationSymbolRegex().IsMatch(text));
    }

    /// <summary>The compiler migration guard allows its owner while rejecting a second caller.</summary>
    [Theory]
    [InlineData("src/NvtFwCombiner.Profiles/IcFiles/IcRuleCompiler.cs", true)]
    [InlineData("src/NvtFwCombiner.Infrastructure/RuleRun/IcRuleRunAdapter.Execution.cs", false)]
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
    [InlineData("src/NvtFwCombiner.Infrastructure/RuleRun/IcRuleRunAdapter.cs", false)]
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

    private static string[] Sources(string directory, string pattern)
    {
        return [.. Directory.EnumerateFiles(Path.Combine(Root.FullName, directory), pattern, SearchOption.AllDirectories)
            .Where(static path => !HasPathSegment(path, "obj") && !HasPathSegment(path, "bin"))];
    }

    [GeneratedRegex(@"\bNvtFwCombiner\.(?:Profiles|Infrastructure)\b", RegexOptions.CultureInvariant)]
    private static partial Regex AdapterNamespaceRegex();

    [GeneratedRegex(@"\b(?:I?RuleRunService|IRuleRunSource|RuleRunApplicationStages|IcRuleRunAdapter|CompositionRuleRunBridge|ForRuleRun|RunCliCommandHandler)\b", RegexOptions.CultureInvariant)]
    private static partial Regex RegistrationSymbolRegex();
}
