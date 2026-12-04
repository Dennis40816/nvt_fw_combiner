// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares independently declared source checks with the unchanged product catalog.</summary>
public sealed partial class IcRuleToolCommandComparisonTests
{
    /// <summary>Every family and active count declares the product's complete stride and writable records.</summary>
    [Theory]
    [MemberData(nameof(CascadeCounts))]
    public void DeclaredSourceChecksMatchCatalogPolicy(string ic, string binding, int count)
    {
        (IcRuleCatalog _, IcRuleSelection rule, IcExternalInvocation _,
            LegacyCombinerPostbuildCommandPlan command) = ResolveCascade(ic, binding, count);

        ImmutableArray<PlanDifference> differences = IcRuleRouteComparisonTests.CompareSourceCheckFacts(
            rule.Layout, command.Profile.DiffDlmPolicy, count);

        Assert.Empty(differences);
    }

    /// <summary>Each declared active record lowers to a real input-load refusal for uniform bytes.</summary>
    [Theory]
    [MemberData(nameof(CascadeCounts))]
    public void EveryActiveCountLowersUniformSourceRefusal(string ic, string binding, int count)
    {
        (IcRuleCatalog catalog, IcRuleSelection rule, IcExternalInvocation declaration,
            LegacyCombinerPostbuildCommandPlan command) = ResolveCascade(ic, binding, count);
        LegacyCombinerDiffDlmPolicy policy = Assert.IsType<LegacyCombinerDiffDlmPolicy>(command.Profile.DiffDlmPolicy);
        IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(IcRuleCompiler.Compile(
            catalog, rule, SourceCheckRequest(rule, declaration, command, count, policy.GetRequiredSourceLength(count)))).Value;
        CompiledUniformInputRangeValidation uniform = Assert.Single(compiled.Validations.OfType<CompiledUniformInputRangeValidation>());

        InputLoadValidationEvaluationResult result = CompiledInputLoadValidationEvaluator.Evaluate(
            new byte[checked((int)policy.GetRequiredSourceLength(count))], uniform);

        Assert.Equal<ByteRange>(Enumerable.Range(0, policy.GetActiveRecordCount(count)).Select(index =>
            new ByteRange(checked((index * policy.SourceRecordStride) + policy.WritableRange.Start), policy.WritableRange.Length)), uniform.Ranges);
        Assert.NotNull(result.Issue);
        Assert.Equal(CompositionPlanningIssueCodes.ReplaceCtrlRamDiffDlmPlaceholder, result.Issue.Code);
        Assert.Equal(CompositionIssueSeverity.Error, result.Issue.Severity);
        Assert.Equal(policy.GetActiveRecordCount(count), result.RangeFindings.Count);
    }

    /// <summary>Every count refuses the first missing full-stride byte, including protected tail bytes.</summary>
    [Theory]
    [MemberData(nameof(CascadeCounts))]
    public void EveryActiveCountRefusesIncompleteStride(string ic, string binding, int count)
    {
        (IcRuleCatalog catalog, IcRuleSelection rule, IcExternalInvocation declaration,
            LegacyCombinerPostbuildCommandPlan command) = ResolveCascade(ic, binding, count);
        long length = command.Profile.DiffDlmPolicy!.GetRequiredSourceLength(count) - 1;

        IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(IcRuleCompiler.Compile(
            catalog, rule, SourceCheckRequest(rule, declaration, command, count, length))).Error;

        Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthMismatch, error.Subject);
    }

    private static IcRuleCompileRequest SourceCheckRequest(IcRuleSelection rule, IcExternalInvocation declaration,
        LegacyCombinerPostbuildCommandPlan command, int count, long length)
    {
        IcSourceCheck check = Assert.Single(rule.Layout.SourceChecks);
        ByteRange target = rule.Layout.Regions[check.TargetRegion].Range;
        ImmutableArray<ExplicitMapping> mappings = [.. check.NonuniformRanges.Select((range, index) =>
            new ExplicitMapping($"diff-record-{index}", index, ExplicitMappingOperationKind.ReplaceRange,
                "diff-source", range, CompositionAddressSpaceIds.OutputImage,
                new ByteRange(checked(target.Start + range.Start), range.Length), OverlapPolicy.Reject, 1,
                "Synthetic active record mapping"))];
        V2RuntimeReferenceReplacePostbuildPolicy? placement =
            IcRuleRouteComparisonFixture.CreatePlacementPolicy(declaration, command.Profile, count);
        IcResolvedProcessor processor = new(command.Profile.ProcessorId, command.Profile.ToolBindingId,
            command.ProtocolPlan, OverlapPolicy.ReplaceExisting, placement);
        IcStep step = Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        return new IcRuleCompileRequest([new IcResolvedInput("reference-base", "reference-base", rule.Layout.Size.Length!.Value),
            new IcResolvedInput("diff-source", "ctrlram-source", length)], mappings,
            ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(step.Run!, processor));
    }

    /// <summary>A changed IC length fact produces DIFF while the host policy remains unchanged.</summary>
    [Fact]
    public void ChangedIcMinimumProducesDiffWithUnchangedHostPolicy()
    {
        (IcRuleCatalog _, IcRuleSelection rule, IcExternalInvocation _,
            LegacyCombinerPostbuildCommandPlan command) = ResolveCascade("NT51929",
                "nt51929-ctrlram-replace-fw1x-cascade@nt51929-ctrlram-fw1x-cascade-full-flash", 4);
        IcSourceCheck check = Assert.Single(rule.Layout.SourceChecks);
        IcLayout changed = rule.Layout with { SourceChecks = [check with { MinimumLength = check.MinimumLength + 1 }] };

        ImmutableArray<PlanDifference> differences = IcRuleRouteComparisonTests.CompareSourceCheckFacts(
            changed, command.Profile.DiffDlmPolicy, 4);

        Assert.Equal(new PlanDifference("source-checks.minimum-length", "15360", "15361"), Assert.Single(differences));
        Assert.Equal(15360, command.Profile.DiffDlmPolicy!.GetRequiredSourceLength(4));
    }

    /// <summary>A changed active range cannot borrow the expected catalog range.</summary>
    [Fact]
    public void ChangedIcUniformRangeProducesDiffWithUnchangedHostPolicy()
    {
        (IcRuleCatalog _, IcRuleSelection rule, IcExternalInvocation _,
            LegacyCombinerPostbuildCommandPlan command) = ResolveCascade("NT51950",
                "nt51950-ctrlram-replace-fw1x-cascade@nt51950-ctrlram-fw1x-cascade-full-flash", 2);
        IcSourceCheck check = Assert.Single(rule.Layout.SourceChecks);
        IcLayout changed = rule.Layout with { SourceChecks = [check with { NonuniformRanges = [new ByteRange(1, 0x910)] }] };

        ImmutableArray<PlanDifference> differences = IcRuleRouteComparisonTests.CompareSourceCheckFacts(
            changed, command.Profile.DiffDlmPolicy, 2);

        Assert.Contains(differences, static difference => difference.Path == "source-checks.ranges[0]");
        Assert.Equal(new ByteRange(0, 0x910), command.Profile.DiffDlmPolicy!.WritableRange);
    }
}

/// <summary>Compares source contracts independently of the expected host policy.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>The real route comparison reports DIFF for changed IC facts without changing catalog policy.</summary>
        [Fact]
        public void ChangedIcSourceCheckMakesRouteDiff()
        {
            const string layout = "nt51950-ctrlram-fw1x-cascade-full-flash-ctrlram-replace";
            (IcRuleCatalog catalog, IcRuleSelection rule) = Comparison.EnvelopeSelection("NT51950", layout);
            (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection("NT51950", layout);
            IcRuleRouteComparisonResult baseline = Comparison.CompareCtrlRam(catalog, Comparison.RouteIdentity(route.RouteId), route, rule);
            Assert.True(baseline.Compared && baseline.Status == "PASS", baseline.Detail);
            IcSourceCheck check = Assert.Single(rule.Layout.SourceChecks);
            rule = rule with { Layout = rule.Layout with { SourceChecks = [check with { MinimumLength = check.MinimumLength + 1 }] } };

            IcRuleRouteComparisonResult result = Comparison.CompareCtrlRam(catalog, Comparison.RouteIdentity(route.RouteId), route, rule);

            Assert.Equal("DIFF", result.Status);
            Assert.Contains("source-checks.minimum-length", result.Detail, StringComparison.Ordinal);
        }
    }

    internal static ImmutableArray<PlanDifference> CompareSourceCheckFacts(
        IcLayout layout, LegacyCombinerDiffDlmPolicy? policy, int count)
    {
        List<NeutralValue> expected = [];
        if (policy is not null)
        {
            expected.Add(new("source-checks.count", "1"));
            expected.Add(new("source-checks.minimum-length", policy.GetRequiredSourceLength(count).ToString(CultureInfo.InvariantCulture)));
            expected.Add(new("source-checks.input", "ctrlram-source"));
            expected.Add(new("source-checks.target-region", "diff-ctrlram"));
            expected.Add(new("source-checks.length-issue-code", CompositionIssueCodes.InputAddressSpaceLengthMismatch));
            expected.Add(new("source-checks.uniform-issue-code", CompositionPlanningIssueCodes.ReplaceCtrlRamDiffDlmPlaceholder));
            expected.Add(new("source-checks.range-count", policy.GetActiveRecordCount(count).ToString(CultureInfo.InvariantCulture)));
            for (int index = 0; index < policy.GetActiveRecordCount(count); index++)
            {
                ByteRange range = new(checked((index * policy.SourceRecordStride) + policy.WritableRange.Start), policy.WritableRange.Length);
                expected.Add(new($"source-checks.ranges[{index}]", range.ToString()));
            }
        }
        else
        {
            expected.Add(new("source-checks.count", "0"));
        }

        List<NeutralValue> actual = [new("source-checks.count", layout.SourceChecks.Length.ToString(CultureInfo.InvariantCulture))];
        foreach (IcSourceCheck check in layout.SourceChecks)
        {
            actual.Add(new("source-checks.minimum-length", check.MinimumLength.ToString(CultureInfo.InvariantCulture)));
            actual.Add(new("source-checks.input", check.Input));
            actual.Add(new("source-checks.target-region", check.TargetRegion));
            actual.Add(new("source-checks.length-issue-code", check.LengthIssueCode));
            actual.Add(new("source-checks.uniform-issue-code", check.UniformIssueCode));
            actual.Add(new("source-checks.range-count", check.NonuniformRanges.Length.ToString(CultureInfo.InvariantCulture)));
            for (int index = 0; index < check.NonuniformRanges.Length; index++)
            {
                actual.Add(new($"source-checks.ranges[{index}]", check.NonuniformRanges[index].ToString()));
            }
        }

        return NeutralPlanComparison.CompareContractValues(expected, actual);
    }
}
