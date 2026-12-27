namespace NvtFwCombiner.Domain.Composition;

/// <summary>Executes validated composition plans against immutable input bytes.</summary>
public static partial class CompositionEngine
{
    /// <summary>Executes <paramref name="plan"/> and returns output bytes, mutation trace, or structured issues.</summary>
    public static CompositionExecutionResult Execute(CompositionPlan plan, CompositionExecutionInput input)
    {
        return ExecuteAsync(plan, input, externalProcessor: null, CancellationToken.None)
            .AsTask()
            .GetAwaiter()
            .GetResult();
    }

    /// <summary>Executes <paramref name="plan"/> and invokes an application-owned hook for external operations.</summary>
    public static async ValueTask<CompositionExecutionResult> ExecuteAsync(
        CompositionPlan plan,
        CompositionExecutionInput input,
        CompositionExternalProcessor? externalProcessor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(input);

        List<CompositionIssue> issues = [];
        Dictionary<string, byte[]> inputBytes = ValidateExecutionInputs(plan, input, issues);
        if (issues.Count > 0)
        {
            return CompositionExecutionResult.Failed(issues);
        }

        NormalizeExecutionInputs(plan, inputBytes, issues);
        Dictionary<string, byte[]> mutableBuffers = InitializeMutableBuffers(plan, inputBytes);
        List<MutationRecord> mutations = [];

        foreach (CompositionOperation operation in plan.OrderedOperations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            byte[] targetBuffer = mutableBuffers[operation.TargetSpaceId];
            byte[] before = ReadSlice(targetBuffer, operation.TargetRange);

            if (operation.Kind == CompositionOperationKind.RunExternalProcessor)
            {
                CompositionExecutionResult? externalFailure = await ApplyExternalProcessorAsync(
                        operation,
                        targetBuffer,
                        before,
                        inputBytes,
                        mutableBuffers,
                        externalProcessor,
                        cancellationToken)
                    .ConfigureAwait(false);
                if (externalFailure is not null)
                {
                    return CompositionExecutionResult.Failed([.. issues, .. externalFailure.Issues],
                        mutations.Select(static mutation => mutation.OperationId));
                }
            }
            else
            {
                CompositionIssue? hostIssue = operation.Kind == CompositionOperationKind.AppendVendorFooter
                    ? ApplyVendorFooter(operation, targetBuffer, input.StartedAtLocal, cancellationToken)
                    : operation.Kind == CompositionOperationKind.ExclusiveMerge
                        ? ApplyExclusiveMerge(operation, inputBytes, mutableBuffers, cancellationToken)
                        : ApplyHostOperation(operation, inputBytes, mutableBuffers);
                if (hostIssue is not null)
                {
                    issues.Add(hostIssue);
                    if (hostIssue.Severity == CompositionIssueSeverity.Error)
                    {
                        return CompositionExecutionResult.Failed(issues,
                            mutations.Select(static mutation => mutation.OperationId));
                    }
                }
            }

            mutations.Add(CreateMutationRecord(operation, before, Slice(targetBuffer, operation.TargetRange)));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return CompositionExecutionResult.FromEngineOutput(
            mutableBuffers[plan.OutputSpaceId],
            mutations,
            issues);
    }

}
