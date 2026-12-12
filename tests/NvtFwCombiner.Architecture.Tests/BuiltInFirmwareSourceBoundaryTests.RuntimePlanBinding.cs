// Copyright (c) 2026. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Forbids caller-built plans at the runtime binding entry.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    /// <summary>Both typed runtime entries forbid prebuilt executable or compiled plans.</summary>
    [Fact]
    public void RuntimeBindingEntriesCannotAcceptCallerBuiltPlans()
    {
        Assert.True(RuntimeEntriesRejectPlans(BindingTypeSource()));
        Assert.True(UsesSharedPublishedSelection(ReadText(
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwarePublication.cs")));
    }

    /// <summary>The removed adapter identity check cannot return beside the shared selector.</summary>
    [Fact]
    public void InlinePublishedSelectionIdentityIsRejected()
    {
        Assert.False(UsesSharedPublishedSelection("IcRuleSelector.SelectPublished(); success.Value.Ic.SourcePath"));
    }

    private static bool UsesSharedPublishedSelection(string source)
    {
        return source.Contains("IcRuleSelector.SelectPublished(", StringComparison.Ordinal) &&
            !source.Contains(".Value.Ic.SourcePath", StringComparison.Ordinal);
    }

    /// <summary>A prebuilt plan parameter violates the same architecture predicate.</summary>
    [Theory]
    [InlineData("internal static Result Admit(IcRuntimePlanAuthority authority, CompositionPlan plan) { }")]
    [InlineData("internal static Result Admit(IcRuntimePlanAuthority authority, IcCompiledRulePlan plan) { }")]
    [InlineData("private static IcPublishedPlanBinding Create(CompositionPlan plan) { }")]
    [InlineData("public static IcPublishedPlanAdmission Accept(CompositionPlan plan) { }")]
    [InlineData("private IcPublishedPlanBinding(CompositionPlan plan) { }")]
    [InlineData("static IcPublishedPlanBinding Create(IcRuleCompileRequest request) { }")]
    [InlineData("private IcPublishedPlanAdmission Receipt => Admit(route, declaration, plan);")]
    [InlineData("private IcPublishedPlanBinding Binding => new(route, declaration, fingerprint, facts, catalog, kind);")]
    public void RuntimeBindingRejectsPrebuiltPlanEntryMutations(string source)
    {
        Assert.False(RuntimeEntriesRejectPlans(BindingTypeSource() + "\n" + source));
    }

    private static string BindingTypeSource()
    {
        return ReadTypeBody(ReadProductionSources(), "IcPublishedPlanBinding");
    }

    private static bool RuntimeEntriesRejectPlans(string source)
    {
        MatchCollection entries = BindingMemberSignature().Matches(source);
        string[] parameters = [.. entries
            .Select(static match => match.Groups["parameters"].Value)
            .Where(static value => value.Contains("IcRuntimePlanAuthority", StringComparison.Ordinal) &&
                (value.Contains("IcRuleCompileRequest", StringComparison.Ordinal) ||
                 value.Contains("IcBankReplaceCompileRequest", StringComparison.Ordinal)))];
        return entries.Count == 9 && parameters.Length == 2 && parameters.All(static value =>
            !PrebuiltPlanParameter().IsMatch(value)) && BindingConstructionOrAdmission().Count(source) == 12;
    }

    [GeneratedRegex(@"(?m)^[ \t]*(?!(?:if|for|foreach|while|switch|catch|using|lock)\b)(?:[A-Za-z_][\w<>,.?()\[\]\s]*\s+)?\w+\s*\((?<parameters>[^)]*)\)\s*(?:\{|=>)")]
    private static partial Regex BindingMemberSignature();

    [GeneratedRegex(@"\b(?:Admit|BindRuntime|CompileMapBound|IcPublishedPlanBinding)\s*\(|\bnew\s*\(")]
    private static partial Regex BindingConstructionOrAdmission();

    [GeneratedRegex(@"\b(?:CompositionPlan|IcCompiledRulePlan)\b")]
    private static partial Regex PrebuiltPlanParameter();
}
