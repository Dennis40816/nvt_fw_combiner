using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Verifies General preparation cannot overwrite a newer accepted session.</summary>
public sealed partial class GeneralPreparationFreshnessTests
{
    /// <summary>Preparation guards expose stable session codes without changing their existing text.</summary>
    [Theory]
    [InlineData("route", AuthoringSessionIssueCodes.RouteUnavailable,
        "The selected General Merge route is unavailable.")]
    [InlineData("mapping", AuthoringSessionIssueCodes.StaleInspection,
        "The selected General Merge mapping compilation became stale.")]
    [InlineData("input", AuthoringSessionIssueCodes.StaleInspection,
        "The selected General Merge input became stale.")]
    [InlineData("readiness", AuthoringSessionIssueCodes.InvalidPublication,
        "General Merge readiness could not be published.")]
    public async Task PreparationFailureKeepsStableCodeAndText(string failure, string expectedCode,
        string expectedMessage)
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringExperience original = Experience(new Planner(), new Inspector());
        GeneralAuthoringSessionPreparation accepted = await original.PrepareMergeSessionAsync(
            session, IcId, Draft(4), TestContext.Current.CancellationToken);
        AssertAccepted(accepted, session, 4);
        Planner planner = new(mismatchMapping: failure == "mapping", mismatchLength: failure == "input",
            authoringAvailable: failure != "readiness", disregardRetainedCapability: failure == "route");
        GeneralAuthoringExperience experience = Experience(planner, new Inspector());
        long target = failure == "route" ? 4 : 5;

        GeneralAuthoringSessionPreparation result = await experience.PrepareMergeSessionAsync(
            session, IcId, Draft(target), TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Null(result.AcceptedSession);
        Assert.Null(result.Readiness);
        CompositionIssue issue = Assert.Single(result.Issues);
        Assert.Equal(expectedCode, issue.Code);
        Assert.Equal(expectedMessage, issue.Message);
        Assert.Same(accepted.AcceptedSession, session.CurrentSnapshot);
    }
}
