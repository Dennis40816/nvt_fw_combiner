// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Characterizes the staged rule run boundary using existing route fixtures.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>A handle created outside the adapter is refused with a typed source reason.</summary>
        [Fact]
        public async Task RuleRunRejectsForeignLoweringHandle()
        {
            using TempWorkspace workspace = TempWorkspace.Create();
            RunParityFixture fixture = CreateCtrlRamRunFixture(workspace);

            RuleRunSourceResult<RuleRunLoweredPlan> result = await CreateRunAdapter(fixture, workspace)
                .CompileAsync(new ForeignRunHandle(), CancellationToken.None);

            Assert.Null(result.Value);
            Assert.Equal("rule.source.invalid-handle", result.Code);
            Assert.False(result.IsFailure);
        }

        /// <summary>Built-in checks use the existing evaluators without entering the injected saved policy.</summary>
        [Fact]
        public async Task RuleRunBuiltInChecksNeverInvokeSavedPolicy()
        {
            using TempWorkspace workspace = TempWorkspace.Create();
            RunParityFixture fixture = CreateCtrlRamRunFixture(workspace);
            RejectSavedChecks savedChecks = new();
            RuleRunApplicationStages stages = CreateRunStages(fixture, workspace, savedChecks);
            RuleRunContext context = new(fixture.Request, new AuthoringRevision(1), fixture.Clock.GetUtcNow());
            ResolvedRunRule rule = (await stages.ResolveAsync(context, CancellationToken.None)).Value!;
            BoundRunRule bound = (await stages.BindAsync(context, rule, CancellationToken.None)).Value!;
            AdmittedRunRule admitted = (await stages.AdmitAsync(context, bound, CancellationToken.None)).Value!;
            CompositionRunService current = new(new FakeArtifactReader(fixture.Artifacts),
                new FakeClock([fixture.Clock.GetUtcNow(), fixture.Clock.GetUtcNow()]), null, fixture.Runtime.Processor);
            CompositionRunResult expected = await current.PreviewAsync(fixture.Runtime.Request, CancellationToken.None);
            Assert.True(expected.Succeeded);
            // Exercise only the check boundary with the accepted current plan.
            CompiledRunRule compiled = new(admitted, fixture.Runtime.Request.CompiledComposition.Plan, "check-isolation");
            ExecutedRunRule executed = new(compiled, CompositionExecutionResult.Succeeded([.. expected.OutputBytes.Span], []));

            RuleRunStageResult<CheckedRunRule> result = await stages.CheckAsync(context, executed, CancellationToken.None);

            Assert.Null(result.Outcome);
            CheckedRunRule checks = Assert.IsType<CheckedRunRule>(result.Value);
            Assert.Null(checks.Blocker);
            Assert.Empty(checks.CheckEvidence);
            Assert.Equal(0, savedChecks.Calls);
        }
    }

    private sealed class RejectSavedChecks : IRuleRunSavedCheckPolicy
    {
        internal int Calls { get; private set; }

        public CheckedRunRule Check(ExecutedRunRule executed, RuleRunSavedFacts facts, ImmutableArray<CompositionIssue> notices)
        {
            Calls++;
            throw new InvalidOperationException("A built-in run entered the saved check policy.");
        }
    }

    private sealed record ForeignRunHandle : RuleRunHandle;
}
