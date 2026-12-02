namespace NvtFwCombiner.Domain.Composition;

/// <summary>Bounds profile-declared expected immutable input-length sets.</summary>
public static class InputLengthPolicyLimits
{
    /// <summary>Owner-approved maximum TP firmware source length.</summary>
    public const long MaximumTpFirmwareBytes = 262144;

    /// <summary>Maximum number of non-blocking expected input lengths carried by one contract.</summary>
    public const int MaximumExpectedInputLengths = 8;

    internal static void ValidateExpectedOuterLengthCoverage(long[] expectedOuterLengths, long? requiredEndExclusive)
    {
        DomainInvariant.Reject(
            requiredEndExclusive is { } requiredEnd &&
            (expectedOuterLengths.Length == 0 ||
             expectedOuterLengths.Any(length => length < requiredEnd || length > int.MaxValue)),
            "Expected outer lengths must cover the explicit required end and fit the in-memory limit.",
            nameof(expectedOuterLengths));
    }

    internal static long[] SnapshotExpectedOuterLengths(
        IReadOnlyList<long> expectedOuterLengths,
        string parameterName)
    {
        ArgumentNullException.ThrowIfNull(expectedOuterLengths, parameterName);
        DomainInvariant.Reject(
            expectedOuterLengths.Count is 0 or > MaximumExpectedInputLengths,
            $"Expected outer lengths must contain between 1 and {MaximumExpectedInputLengths} values.",
            parameterName);

        long[] snapshot = [.. expectedOuterLengths];
        return snapshot.Where((value, index) => value <= 0 ||
                (index > 0 && value <= snapshot[index - 1])).Any()
            ? throw new ArgumentException(
                "Expected outer lengths must be positive and strictly ascending.",
                parameterName)
            : snapshot;
    }
}
