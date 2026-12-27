namespace NvtFwCombiner.Domain.Composition;

/// <summary>Structured result from executing a composition plan.</summary>
public sealed class CompositionExecutionResult
{
    private readonly byte[] _outputBytes;

    private CompositionExecutionResult(
        CompositionExecutionStatus status,
        byte[] ownedOutputBytes,
        IReadOnlyList<MutationRecord> mutations,
        IReadOnlyList<CompositionIssue> issues,
        IEnumerable<string> completedOperationIds)
    {
        Status = status;
        _outputBytes = ownedOutputBytes;
        Mutations = mutations;
        Issues = issues;
        CompletedOperationIds = Array.AsReadOnly(completedOperationIds.ToArray());
    }

    /// <summary>Overall execution status.</summary>
    public CompositionExecutionStatus Status { get; }

    /// <summary>Final bytes for the initialized output address space, or empty when execution failed before output exists.</summary>
    public ReadOnlyMemory<byte> OutputBytes => _outputBytes;

    /// <summary>Mutation records in operation execution order.</summary>
    public IReadOnlyList<MutationRecord> Mutations { get; }

    /// <summary>Structured issues collected during execution.</summary>
    public IReadOnlyList<CompositionIssue> Issues { get; }

    /// <summary>Operation ids completed before execution ended, including when no output was committed.</summary>
    public IReadOnlyList<string> CompletedOperationIds { get; }

    /// <summary>Creates a successful result.</summary>
    public static CompositionExecutionResult Succeeded(
        byte[] outputBytes,
        IReadOnlyList<MutationRecord> mutations,
        IReadOnlyList<CompositionIssue>? issues = null)
    {
        ArgumentNullException.ThrowIfNull(outputBytes);
        ArgumentNullException.ThrowIfNull(mutations);
        return FromEngineOutput([.. outputBytes], mutations, issues ?? []);
    }

    internal static CompositionExecutionResult FromEngineOutput(
        byte[] ownedOutputBytes, IReadOnlyList<MutationRecord> mutations, IReadOnlyList<CompositionIssue> issues)
    {
        return new CompositionExecutionResult(CompositionExecutionStatus.Succeeded, ownedOutputBytes, mutations, issues,
            mutations.Select(static mutation => mutation.OperationId));
    }

    /// <summary>Creates a failed result with no committed output bytes.</summary>
    public static CompositionExecutionResult Failed(
        IReadOnlyList<CompositionIssue> issues,
        IEnumerable<string>? completedOperationIds = null)
    {
        ArgumentNullException.ThrowIfNull(issues);
        return new CompositionExecutionResult(CompositionExecutionStatus.Failed, [], [], issues, completedOperationIds ?? []);
    }
}
