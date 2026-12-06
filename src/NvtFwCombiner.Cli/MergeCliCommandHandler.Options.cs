using System.Diagnostics.CodeAnalysis;

namespace NvtFwCombiner.Cli;

internal static partial class MergeCliCommandHandler
{
    private static bool RequireOption(
        ParsedCliOptions options,
        string option,
        TextWriter error,
        [NotNullWhen(true)] out string? value)
    {
        if (options.Values.TryGetValue(option, out value) && !string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        error.WriteLine($"error: {option} is required");
        value = null;
        return false;
    }
}
