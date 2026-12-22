using System.Numerics;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Normalization;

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

    private static TValue[] NormalizeList<TDocument, TValue>(
        IReadOnlyList<TDocument> documents,
        string path,
        Func<TDocument, string, TValue> normalize)
    {
        TValue[] values = new TValue[documents.Count];
        for (int index = 0; index < documents.Count; index++)
        {
            values[index] = normalize(documents[index], $"{path}[{index}]");
        }

        return values;
    }

    private static BigInteger ReadInteger(JsonElement value, string path)
    {
        try
        {
            return ContractJsonValueReader.ReadInteger(value);
        }
        catch (ArgumentException exception)
        {
            throw Error(path, exception.Message, exception);
        }
    }

    private static long ReadInt64(JsonElement value, long minimum, long maximum, string path)
    {
        BigInteger integer = ReadInteger(value, path);
        return integer < minimum || integer > maximum
            ? throw Error(path, $"Integer must be between {minimum} and {maximum}.")
            : (long)integer;
    }

    private static byte ReadByte(JsonElement value, string path)
    {
        return (byte)ReadInt64(value, byte.MinValue, byte.MaxValue, path);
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
