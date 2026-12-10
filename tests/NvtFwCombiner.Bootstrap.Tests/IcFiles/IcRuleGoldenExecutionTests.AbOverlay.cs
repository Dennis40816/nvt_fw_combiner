// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises native AB changes with unchanged direct Golden bytes and explicit workflow aliases.</summary>
public sealed partial class IcRuleGoldenExecutionTests
{
    /// <summary>Every NT51950 direct AB output is compared completely after real combiner execution.</summary>
    [Theory(Skip = "Requires the packaged Windows legacy Combiner processor.", SkipUnless = nameof(IsWindows))]
    [InlineData("nt51950-ab-boe-d82t80")]
    [InlineData("nt51950-ab-hiway-d82t80")]
    [InlineData("nt51950-ab-osd-d03t02-20260924")]
    public async Task NativeAbLengthCandidateMatchesUnchangedGoldenAsync(string caseId)
    {
        ArgumentNullException.ThrowIfNull(caseId);
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(ExperienceIds.AbMerge, caseId);
        Dictionary<string, byte[]> inputs = AbEvidenceInputs(goldenCase);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcCompiledRulePlan compiled = CompileAbEvidencePlan(catalog, "NT51950",
            "nt51950-ab-merge@nt51950-ab-merge-512k", "common", inputs);
        using TempWorkspace workspace = TempWorkspace.Create("ab-length-golden");

        CompositionExecutionResult actual = await ExecutePlanAsync(compiled.Plan, inputs, goldenCase, Path.GetFileName(workspace.Root));

        Assert.True(actual.Status == CompositionExecutionStatus.Succeeded, IssueCodes(actual.Issues));
        AssertGoldenContract(goldenCase, null, actual.OutputBytes.Span);
    }

    /// <summary>NT51951 aliases compare complete old and new native images without claiming direct Golden status.</summary>
    [Theory(Skip = "Requires the packaged Windows legacy Combiner processor.", SkipUnless = nameof(IsWindows))]
    [Trait("Evidence", "SyntheticOracle")]
    [InlineData("nt51951-ab-boe-d82t80-workflow-alias")]
    [InlineData("nt51951-ab-hiway-d82t80-workflow-alias")]
    public async Task SyntheticNt51951WorkflowAliasesRetainLegacyBytesAsync(string aliasId)
    {
        ArgumentNullException.ThrowIfNull(aliasId);
        // Synthetic origin: the alias certifies workflow facts only. Its NT51950
        // source DP is extended with FF to exercise the NT51951 native bank topology.
        const string syntheticOrigin = "synthetic-nt51951-native-topology-from-workflow-alias";
        CanonicalGoldenAlias alias = Assert.Single(CanonicalGoldenTestData.LoadWorkflowAliases(ExperienceIds.AbMerge),
            row => row.CaseId == aliasId);
        Assert.Equal("NT51951", alias.Ic);
        JsonElement source = CanonicalGoldenTestData.LoadDirectCase(ExperienceIds.AbMerge, alias.SourceCaseId);
        Dictionary<string, byte[]> inputs = AbEvidenceInputs(source);
        byte[] dp = new byte[0x100000];
        dp.AsSpan().Fill(0xFF);
        inputs["dp-ab-input"].CopyTo(dp, 0);
        inputs["dp-ab-input"] = dp;
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        const string binding = "nt51951-ab-merge@nt51951-ab-merge-1024k";
        IcCompiledRulePlan original = CompileAbEvidencePlan(catalog, "NT51951", binding + "@format=desay", "desay", inputs);
        IcCompiledRulePlan candidate = CompileAbEvidencePlan(catalog, "NT51951", binding, "common", inputs);
        using TempWorkspace workspace = TempWorkspace.Create(syntheticOrigin);

        CompositionExecutionResult before = await ExecutePlanAsync(original.Plan, new CompositionExecutionInput(inputs), 1, Path.GetFileName(workspace.Root));
        CompositionExecutionResult after = await ExecutePlanAsync(candidate.Plan, new CompositionExecutionInput(inputs), 1, Path.GetFileName(workspace.Root));

        Assert.True(before.Status == CompositionExecutionStatus.Succeeded, syntheticOrigin + ": " + IssueCodes(before.Issues));
        Assert.True(after.Status == CompositionExecutionStatus.Succeeded, syntheticOrigin + ": " + IssueCodes(after.Issues));
        AssertSameBytes(before.OutputBytes.Span, after.OutputBytes.Span);
    }

    private static Dictionary<string, byte[]> AbEvidenceInputs(JsonElement goldenCase)
    {
        return goldenCase.GetProperty("artifacts").EnumerateArray()
            .Where(static artifact => artifact.GetProperty("role").GetString() == "input")
            .ToDictionary(static artifact => artifact.GetProperty("artifactId").GetString()!,
                artifact => ReadArtifact(goldenCase, artifact.GetProperty("artifactId").GetString()!), StringComparer.Ordinal);
    }

    private static IcCompiledRulePlan CompileAbEvidencePlan(IcRuleCatalog catalog, string ic, string binding, string format,
        Dictionary<string, byte[]> inputs)
    {
        Dictionary<string, IcFactValue> facts = inputs.ToDictionary(static pair => pair.Key,
            static _ => IcFactValue.Boolean(true), StringComparer.Ordinal);
        facts.Add("ic-count", IcFactValue.Integer(1));
        facts.Add("fields.nt51950-partial-family-ab-event-buffer", IcFactValue.String(format));
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, ic, binding, facts)).Value;
        ImmutableDictionary<string, IcResolvedProcessor> processors = selection.Plan.Steps
            .Where(static step => step.Kind == IcStepKind.Integrity)
            .ToImmutableDictionary(static step => step.Run!, step => IcRuleRouteComparisonFixture.ResolveManifestProcessor(
                (IcExternalInvocation)catalog.Invocations[step.Run!]), StringComparer.Ordinal);
        IcRuleCompileRequest request = new([.. inputs.Select(static pair => new IcResolvedInput(pair.Key, pair.Key, pair.Value.LongLength))],
            [], processors);
        return Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(IcRuleCompiler.Compile(catalog, selection, request)).Value;
    }
}
