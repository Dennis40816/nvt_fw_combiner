// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Application.RuleRun;

internal sealed partial class RuleRunApplicationStages
{
    private static async ValueTask<RuleRunStageResult<T>> BoundaryAsync<T>(RuleRunContext context, string stage,
        Func<ValueTask<RuleRunStageResult<T>>> operation) where T : class
    {
        try
        {
            return await operation().ConfigureAwait(false);
        }
        catch (SelectedFileSizeLimitExceededException)
        {
            return Block<T>(context, "rule.input.too-large", stage);
        }
        catch (SelectedFileChangedDuringInspectionException)
        {
            return Block<T>(context, CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch, stage);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or OverflowException)
        {
            // Normalize public port failures before publication; cancellation propagates to the run owner.
            return RuleRunStageResult<T>.Stop(context, new RuleRunResult.Failed("rule." + stage + ".failed", stage));
        }
    }
}
