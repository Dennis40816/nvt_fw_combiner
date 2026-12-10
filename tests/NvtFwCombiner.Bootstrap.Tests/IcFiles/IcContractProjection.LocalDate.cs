using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Infrastructure.RuleRun;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises the General naming stage with explicit captured calendar authority.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>Both source spellings render the same captured local date rather than reading the stage clock.</summary>
        [Theory]
        [InlineData(8, "run-date-local", "20260729")]
        [InlineData(8, "run-date-utc", "20260729")]
        [InlineData(-5, "run-date-local", "20260728")]
        [InlineData(-5, "run-date-utc", "20260728")]
        [InlineData(0, "run-date-local", "20260729")]
        [InlineData(0, "run-date-utc", "20260729")]
        public async Task GeneralTemplateUsesCapturedLocalDate(int offsetHours, string source, string expectedDate)
        {
            using TempWorkspace workspace = TempWorkspace.Create();
            IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
            IcRuleSelection selection = Comparison.NamingCase("standard").Selection;
            IcRunHandle handle = new(selection, null, null, []);
            RuleRunDeclaration declaration = new("general-date", handle, false, null, []);
            RuleRunNaming naming = new(
                "general-date", "{ic}_{date}.bin", false,
                [
                    new RuleRunNamingToken("ic", "compiled-ic", "lowercase", false, null),
                    new RuleRunNamingToken("date", source, "yyyyMMdd", false, null),
                ]);
            RuleRunPreparation preparation = new(handle, "NT51950", ExperienceIds.GeneralMerge,
                "binding", "layout", null, naming, [], null, false, null);
            BoundRunRule bound = new(new SourceRunRule(declaration), []);
            AdmittedRunRule admitted = new(bound, new RuleRunAdmissionState(preparation, null, null), []);
            CompositionPlan plan = new(ImageInitialization.Blank("output", 1, 0xFF),
                [new AddressSpace("output", 1, AddressSpaceMutability.Mutable)], []);
            CheckedRunRule checks = new(new ExecutedRunRule(new CompiledRunRule(admitted, plan, "naming-only"),
                CompositionExecutionResult.Succeeded([0xFF], [])), []);
            DateTimeOffset started = new(2026, 7, 29, 1, 30, 0, TimeSpan.Zero);
            RuleRunContext context = new(new RuleRunRequest(new RuleReference.BuiltIn("general-date", "NT51950", []), [], []),
                new AuthoringRevision(1), started.ToOffset(TimeSpan.FromHours(offsetHours)));
            ManualTimeProvider clock = new();
            clock.Advance(started.AddDays(2) - DateTimeOffset.UnixEpoch);
            IcRuleRunAdapter adapter = new(catalog, SavedRuleIdHistory.Create([], [], SavedRuleScope.UserRule).Value!,
                [], new LocalFileStore(), new FileContentSnapshotInspector([workspace.Root]));
            RuleRunApplicationStages stages = new(adapter, new FileContentSnapshotInspector([workspace.Root]),
                new ProtectedCompositionDestinationProvider(), clock, new SavedRunCheckPolicy());

            RuleRunStageResult<NamedRunRule> result = await stages.NameAsync(context, checks, TestContext.Current.CancellationToken);

            Assert.Null(result.Outcome);
            NamedRunRule named = Assert.IsType<NamedRunRule>(result.Value);
            Assert.Equal("nt51950_" + expectedDate + ".bin", named.FileName);
            Assert.Equal(started, named.Resolution?.Summary?.ResolvedAtUtc);
            Assert.Equal("run-date-local", named.Resolution?.Summary?.DateSource);
        }
    }
}
