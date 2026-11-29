// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Cli;

internal sealed record RunCliArguments(RuleRunRequest Request);
internal abstract record RunCliParseResult
{
    private RunCliParseResult() { }
    internal sealed record Parsed(RunCliArguments Arguments) : RunCliParseResult;
    internal sealed record Invalid(string Code, string Subject) : RunCliParseResult;
}

// Parses already separated argv. It neither opens files nor strips quotes from
// paths: the shell owns quoting; only the first '=' separates slot from path.
internal static class RunCliArgumentParser
{
    internal static RunCliParseResult Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Length == 0 || string.IsNullOrWhiteSpace(args[0]) || args[0].StartsWith("--", StringComparison.Ordinal))
        {
            return new RunCliParseResult.Invalid("cli.run.rule-required", "rule");
        }
        if (!CliOptionParser.TryParse(args[1..],
            ["--input", "--option", "--ic", "--out", "--name", "--report", "--allow-script"],
            ["--input", "--option", "--allow-script"], ["--yes"], TextWriter.Null, out ParsedCliOptions parsed))
        {
            return new RunCliParseResult.Invalid("cli.run.arguments.invalid", "arguments");
        }
        Dictionary<string, string> inputs = new(StringComparer.Ordinal);
        Dictionary<string, string> options = new(StringComparer.Ordinal);
        if (ParseAssignments(parsed.GetValues("--input"), inputs, "input") is { } inputError) { return inputError; }
        if (ParseAssignments(parsed.GetValues("--option"), options, "option") is { } optionError) { return optionError; }
        foreach ((string option, string value) in parsed.Values)
        {
            if (string.IsNullOrWhiteSpace(value)) { return new RunCliParseResult.Invalid("cli.run.value-empty", option); }
        }
        List<string> hashes = parsed.GetValues("--allow-script");
        if (hashes.Any(static hash => !UserScriptIdentity.IsValidSha256(hash)))
        {
            return new RunCliParseResult.Invalid("cli.run.script-hash-invalid", "--allow-script");
        }
        RuleReference reference = parsed.Values.TryGetValue("--ic", out string? ic)
            ? new RuleReference.BuiltIn(args[0], ic, ImmutableDictionary<string, RuleValue>.Empty)
            : new RuleReference.SavedFile(args[0]);
        string? target = parsed.Values.GetValueOrDefault("--out");
        RuleOutputTarget? output = target is null ? null
            : target.EndsWith('/') || target.EndsWith('\\')
                ? new RuleOutputTarget.Directory(target) : new RuleOutputTarget.File(target);
        RuleRunRequest request = new(reference, inputs.ToImmutableDictionary(StringComparer.Ordinal),
            options.ToImmutableDictionary(static pair => pair.Key, static pair => Scalar(pair.Value), StringComparer.Ordinal),
            output, parsed.Values.GetValueOrDefault("--name"), parsed.Values.GetValueOrDefault("--report"),
            ConfirmAll: parsed.Flags.Contains("--yes"))
        {
            AllowedScriptHashes = hashes.Select(static hash => hash.ToLowerInvariant()).ToImmutableHashSet(StringComparer.Ordinal),
        };
        return new RunCliParseResult.Parsed(new RunCliArguments(request));
    }

    private static RunCliParseResult.Invalid? ParseAssignments(List<string> values, Dictionary<string, string> target, string kind)
    {
        foreach (string value in values)
        {
            int separator = value.IndexOf('=');
            if (separator <= 0 || string.IsNullOrWhiteSpace(value[(separator + 1)..]))
            {
                return new RunCliParseResult.Invalid("cli.run." + kind + ".assignment-invalid", kind);
            }
            string id = value[..separator];
            if (id.Any(char.IsWhiteSpace) || !target.TryAdd(id, value[(separator + 1)..]))
            {
                return new RunCliParseResult.Invalid("cli.run." + kind + ".duplicate-or-invalid-id", id);
            }
        }
        return null;
    }

    private static RuleValue Scalar(string value)
    {
        return bool.TryParse(value, out bool boolean) ? new RuleValue.Flag(boolean)
            : long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long integer)
                ? new RuleValue.Number(integer) : new RuleValue.Text(value);
    }
}
