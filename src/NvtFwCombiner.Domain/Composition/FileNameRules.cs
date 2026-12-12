namespace NvtFwCombiner.Domain.Composition;

/// <summary>Filename syntax checks for callers that own blank-name and platform restrictions.</summary>
public static class FileNameRules
{
    /// <summary>Delivery templates and rendered suggestions exclude separators and drive prefixes.</summary>
    public static bool ContainsPathCharacter(string value)
    {
        return value.AsSpan().IndexOfAny('/', '\\', ':') >= 0;
    }

    /// <summary>Plain file names also exclude the current and parent directory names.</summary>
    public static bool HasPathSyntax(string value)
    {
        return value is "." or ".." || ContainsPathCharacter(value);
    }

    /// <summary>Original names, runtime literals and bundle folders also exclude control characters.</summary>
    public static bool HasPathOrControlSyntax(string value)
    {
        return HasPathSyntax(value) || value.Any(char.IsControl);
    }
}
