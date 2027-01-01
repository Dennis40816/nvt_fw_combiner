using System.Diagnostics.CodeAnalysis;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Cli.CliApplication;

namespace NvtFwCombiner.Cli;

internal static class CliOptionParser
{
    internal static async Task<(ParsedCliOptions? Options, int ExitCode)> ParseCommandAsync(
        string command, string[] args, IReadOnlyCollection<string> values,
        IReadOnlyCollection<string> repeatable, IReadOnlyCollection<string> flags,
        TextWriter output, TextWriter error)
    {
        if (args.Length == 0 || args[0] == "--help")
        {
            await WriteUsageAsync(output, command).ConfigureAwait(false);
            return (null, args.Length == 0 ? UsageError : Success);
        }

        string action = args[0];
        if (action is not ("preview" or "build"))
        {
            await error.WriteLineAsync($"error: unknown {command} command '{action}'").ConfigureAwait(false);
            return (null, UsageError);
        }

        bool general = command == ExperienceIds.GeneralMerge;
        List<string> names = ["--profile", "--report", "--inx-footer", CliBundleOptions.ParentOption, CliBundleOptions.NameOption,
            .. values, .. repeatable];
        if (!general || action == "build")
        {
            names.Add("--output");
        }

        if (!TryParse(args[1..], names, repeatable, flags, error, out ParsedCliOptions options,
                allowUnrecognizedOptionValues: general))
        {
            return (null, UsageError);
        }

        // AB validates DP mode before bundle syntax.
        return command == ExperienceIds.AbMerge || CliBundleOptions.TryValidateCombination(action, options.Values, error)
            ? (options, Success)
            : (null, UsageError);
    }

    internal static bool TrySplitAssignment(string value, out string key, out string path)
    {
        int separator = value.IndexOf('=', StringComparison.Ordinal);
        key = separator > 0 ? value[..separator].Trim() : string.Empty;
        path = separator > 0 ? value[(separator + 1)..].Trim() : string.Empty;
        return separator > 0 && separator < value.Length - 1;
    }

    internal static bool TryParse(
        string[] args,
        IReadOnlyCollection<string> valueOptions,
        IReadOnlyCollection<string> repeatableValueOptions,
        IReadOnlyCollection<string> flagOptions,
        TextWriter error,
        out ParsedCliOptions parsed,
        bool allowUnrecognizedOptionValues = false)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        Dictionary<string, List<string>> multiValues = new(StringComparer.Ordinal);
        HashSet<string> flags = new(StringComparer.Ordinal);
        parsed = default!;
        for (int index = 0; index < args.Length; index++)
        {
            string name = args[index];
            if (flagOptions.Contains(name))
            {
                if (!flags.Add(name))
                {
                    return Fail(error, $"duplicate option '{name}'");
                }

                continue;
            }

            if (!valueOptions.Contains(name))
            {
                return Fail(error, $"unknown option '{name}'");
            }

            if (index + 1 >= args.Length ||
                (args[index + 1].StartsWith("--", StringComparison.Ordinal) &&
                 (!allowUnrecognizedOptionValues || valueOptions.Contains(args[index + 1]) ||
                  flagOptions.Contains(args[index + 1]))))
            {
                return Fail(error, $"option '{name}' requires a value");
            }

            string value = args[++index];
            // A blank destination would silently select the automatic name and can replace an earlier build.
            if (name == "--output" && string.IsNullOrWhiteSpace(value))
            {
                return Fail(error, $"option '{name}' requires a value");
            }

            if (repeatableValueOptions.Contains(name))
            {
                if (!multiValues.TryGetValue(name, out List<string>? items))
                {
                    items = [];
                    multiValues.Add(name, items);
                }

                items.Add(value);
                _ = values.TryAdd(name, value);
                continue;
            }

            if (!values.TryAdd(name, value))
            {
                return Fail(error, $"duplicate option '{name}'");
            }
        }

        parsed = new ParsedCliOptions(values, multiValues, flags);
        return true;
    }

    internal static bool Fail(TextWriter error, string reason)
    {
        error.WriteLine($"error: {reason}");
        return false;
    }
}

internal sealed record ParsedCliOptions(
    IReadOnlyDictionary<string, string> Values,
    IReadOnlyDictionary<string, List<string>> MultiValues,
    IReadOnlySet<string> Flags)
{
    internal bool TryResolveOutputFillByte(TextWriter error, out byte fillByte)
    {
        if (GeneralMergeInitializerInput.TryResolveFillByte(Values.GetValueOrDefault("--fill"),
                out fillByte, out CompositionIssue? issue))
        {
            return true;
        }

        error.WriteLine($"error: {issue!.Code}: {issue.Message}");
        return false;
    }

    internal bool RequireOption(string name, TextWriter error, [NotNullWhen(true)] out string? value,
        bool allowBlank = true)
    {
        if (Values.TryGetValue(name, out value) && (allowBlank || !string.IsNullOrWhiteSpace(value)))
        {
            return true;
        }

        error.WriteLine($"error: {name} is required");
        return false;
    }

    internal List<string> GetValues(string optionName)
    {
        return MultiValues.TryGetValue(optionName, out List<string>? values)
            ? values
            : [];
    }
}
