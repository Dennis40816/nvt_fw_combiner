using System.Globalization;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.VersionManagement;

namespace NvtFwCombiner.Application.Tests.RuleRun;

/// <summary>Verifies a rule run retains one injected local calendar throughout every stage.</summary>
public sealed partial class RuleRunServiceTests
{
    /// <summary>Crossing local midnight during stages cannot replace the captured UTC or local instant.</summary>
    [Theory]
    [InlineData(8, "2026-07-28T15:59:59Z", "20260728")]
    [InlineData(-5, "2026-07-29T04:59:59Z", "20260728")]
    [InlineData(0, "2026-07-28T23:59:59Z", "20260728")]
    public async Task EveryRuleStageUsesOneCapturedLocalInstant(int offsetHours, string timestamp, string expectedDate)
    {
        ArgumentNullException.ThrowIfNull(timestamp);
        DateTimeOffset started = DateTimeOffset.Parse(timestamp, CultureInfo.InvariantCulture);
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("rule-calendar", TimeSpan.FromHours(offsetHours), "Rule", "Rule");
        ManualTimeProvider clock = new(zone);
        clock.Advance(started - DateTimeOffset.UnixEpoch);
        List<RuleRunContext> contexts = [];
        RuleRunFakeStages stages = new()
        {
            BeforeStepAsync = (context, _, _) =>
            {
                contexts.Add(context);
                clock.Advance(TimeSpan.FromSeconds(1));
                return ValueTask.CompletedTask;
            },
        };
        using RuleRunService service = new(stages, clock);

        RuleRunResult result = await service.RunAsync(Request(), TestContext.Current.CancellationToken);

        _ = Assert.IsType<RuleRunResult.Completed>(result);
        Assert.Equal(1, clock.UtcNowReads);
        Assert.Equal(RuleRunFakeStages.StageNames.Length, contexts.Count);
        Assert.All(contexts, context =>
        {
            Assert.Equal(started, context.StartedAtUtc);
            Assert.Equal(started, context.StartedAtLocal.ToUniversalTime());
            Assert.Equal(TimeSpan.FromHours(offsetHours), context.StartedAtLocal.Offset);
            Assert.Equal(expectedDate, context.StartedAtLocal.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
        });
    }
}
