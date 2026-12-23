using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.Composition;

/// <summary>Normalizes the input contract embedded in an IC declaration.</summary>
internal static partial class CompositionProfileNormalizer
{
    private static T Wrap<T>(string path, Func<T> factory)
    {
        try
        {
            return factory();
        }
        catch (CompositionProfileNormalizationException)
        {
            throw;
        }
        catch (ArgumentException exception)
        {
            throw Error(path, exception.Message, exception);
        }
        catch (OverflowException exception)
        {
            throw Error(path, exception.Message, exception);
        }
    }

    private static CompositionProfileNormalizationException Error(
        string path,
        string message,
        Exception? innerException = null)
    {
        return innerException is null
            ? new CompositionProfileNormalizationException(path, message)
            : new CompositionProfileNormalizationException(path, message, innerException);
    }

    private static long RequireRange(long value, long minimum, long maximum, string path)
    {
        return value < minimum || value > maximum
            ? throw Error(path, $"Integer must be between {minimum} and {maximum}.")
            : value;
    }

    internal static CompiledInputLengthRequirement ResolveInputLengthRequirement(
        InputLengthRequirementDefinition lengthRequirement,
        long resolvedMapCapacity)
    {
        return lengthRequirement switch
        {
            ResolvedMapCapacityInputLengthDefinition => new CompiledExactResolvedMapCapacityInputLengthRequirement(
                resolvedMapCapacity),
            SourceViewCoverageInputLengthDefinition sourceView =>
                new CompiledSourceViewCoverageInputLengthRequirement(
                    ResolveSourceViewExpectedOuterLengths(sourceView, resolvedMapCapacity),
                    sourceView.UnexpectedOuterLengthIssueCode,
                    sourceView.RequiredEndExclusive,
                    sourceView.ShortInputIssueCode,
                    sourceView.MaximumBytes),
            CompiledInputLengthRequirement compiled => compiled,
            _ => throw new ArgumentOutOfRangeException(
                nameof(lengthRequirement),
                "Unknown canonical input length definition."),
        };
    }

    private static IReadOnlyList<long>? ResolveSourceViewExpectedOuterLengths(
        SourceViewCoverageInputLengthDefinition rule,
        long resolvedMapCapacity)
    {
        return rule.ExpectedOuterLengths.Count == 0
            ? rule.UnexpectedOuterLengthIssueCode is null ? null : [resolvedMapCapacity]
            : rule.ExpectedOuterLengths;
    }
}
