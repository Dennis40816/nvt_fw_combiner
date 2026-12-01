using System.Diagnostics.CodeAnalysis;

namespace NvtFwCombiner.Cli;

internal static partial class MergeCliCommandHandler
{
    private static bool TryParseOptions(
        string[] args,
        bool build,
        TextWriter error,
        out ParsedCliOptions options)
    {
        string[] valueOptions = build
            ? ["--profile", "--size", "--fill", "--mapping", "--rule", "--slot", "--output", "--report", CliBundleOptions.ParentOption, CliBundleOptions.NameOption]
            : ["--profile", "--size", "--fill", "--mapping", "--rule", "--slot", "--report", CliBundleOptions.ParentOption, CliBundleOptions.NameOption];
        string[] repeatableOptions = ["--mapping", "--slot"];
        return CliOptionParser.TryParse(
            args, valueOptions, repeatableOptions, [], error, out options);
    }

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
