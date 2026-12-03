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
        string source = string.Join("\n", Directory.EnumerateFiles(Path.Combine(Root.FullName,
            "src", "NvtFwCombiner.Profiles", "IcFiles"), "IcPublishedPlanBinding*.cs")
            .Select(path => ReadText(Path.GetRelativePath(Root.FullName, path))));
        Assert.True(RuntimeEntriesRejectPlans(source));
    }

    /// <summary>A prebuilt plan parameter violates the same architecture predicate.</summary>
    [Theory]
    [InlineData("internal static Result Admit(IcRuntimePlanAuthority authority, CompositionPlan plan) { }")]
    [InlineData("internal static Result Admit(IcRuntimePlanAuthority authority, IcCompiledRulePlan plan) { }")]
    public void RuntimeBindingRejectsPrebuiltPlanEntryMutations(string source)
    {
        Assert.False(RuntimeEntriesRejectPlans(
            "internal static Result Admit(IcRuntimePlanAuthority authority, IcRuleCompileRequest request) { }" + source));
    }

    private static bool RuntimeEntriesRejectPlans(string source)
    {
        string[] parameters = [.. RuntimeEntrySignature().Matches(source)
            .Select(static match => match.Groups["parameters"].Value)
            .Where(static value => value.Contains("IcRuntimePlanAuthority", StringComparison.Ordinal))];
        return parameters.Length == 2 && parameters.All(static value =>
            !PrebuiltPlanParameter().IsMatch(value));
    }

    [GeneratedRegex(@"internal\s+static\s+[^{};]+?\bAdmit\s*\((?<parameters>[^)]*)\)")]
    private static partial Regex RuntimeEntrySignature();

    [GeneratedRegex(@"\b(?:CompositionPlan|IcCompiledRulePlan)\b")]
    private static partial Regex PrebuiltPlanParameter();
}
