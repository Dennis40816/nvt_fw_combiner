using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.GoldenRegression.Tests;

internal static class GoldenTestHost
{
    internal static CompositionHostServices Services { get; } =
        CompositionHostServices.Create(
            NvtFwCombiner.Infrastructure.Capabilities.BuiltInCanonicalCapabilityPolicy.Load,
            IsolatedLocalState.CreateDirectory("golden-host"));

    internal static async ValueTask<CompositionRunResult> RunStandardMergeAsync(
        string icId,
        IReadOnlyDictionary<string, string> slotPaths,
        bool build,
        CancellationToken cancellationToken,
        string? outputPath = null)
    {
        CompiledAuthoringSelectedInput[] inputs =
        [
            .. slotPaths.Select(static pair => new CompiledAuthoringSelectedInput(
                pair.Key,
                pair.Value,
                File.ReadAllBytes(pair.Value))),
        ];
        var session = new AuthoringSessionState(ExperienceIds.StandardMerge);
        CompiledAuthoringSessionPreparation prepared =
            Services.StandardMergeAuthoring.PrepareSession(
                session,
                icId,
                inputs);
        Assert.True(
            prepared.Succeeded,
            string.Join(" | ", prepared.Issues.Select(static issue => issue.Message)));
        return Assert.IsType<CompositionRunResult>(await Services.CompositionExecution
            .ExecuteAsync(
                new AcceptedCompositionExecutionRequest(
                    prepared.Snapshot!,
                    !build ? new RunDestination.Preview()
                        : new RunDestination.Loose(outputPath is null
                            ? new OutputTarget.Automatic(Path.GetDirectoryName(slotPaths.Values.First())!)
                            : OutputTarget.FromPath(outputPath))),
                new CompositionRunProgressFeed(),
                cancellationToken)
            .ConfigureAwait(false));
    }

}
