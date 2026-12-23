using System.Collections.Immutable;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Cli;

internal static partial class MergeCliCommandHandler
{
    /// <summary>Reads exact <c>name=sha256</c> skips for this invocation only; this option saves nothing.</summary>
    private static bool TryReadSkippedScripts(ParsedCliOptions options, TextWriter error, out List<UserScriptIdentity> skipped)
    {
        skipped = [];
        foreach (string value in options.GetValues(SkipGlobalScriptOption))
        {
            if (!CliOptionParser.TrySplitAssignment(value, out string name, out string sha256) ||
                !UserScriptIdentity.IsValidName(name) || !UserScriptIdentity.IsValidSha256(sha256))
            {
                error.WriteLine($"error: {SkipGlobalScriptOption} expects name=sha256 with the exact imported name and 64 hexadecimal digits");
                return false;
            }
            UserScriptIdentity identity = new(name, sha256);
            if (!skipped.Contains(identity))
            {
                skipped.Add(identity);
            }
        }
        return true;
    }

    /// <summary>
    /// A skip must name a configured global exactly. A stale name or hash would otherwise skip nothing,
    /// and <c>--allow-global-scripts</c> would then let that script run.
    /// </summary>
    private static async Task<bool> ReportUnmatchedSkipAsync(
        IReadOnlyList<UserScriptIdentity> skipped, ImmutableArray<UserScriptSequenceStep> globals, TextWriter error)
    {
        UserScriptIdentity? unmatched = skipped.FirstOrDefault(skip => globals.All(global => global.Script != skip));
        if (unmatched is null)
        {
            return false;
        }

        await error.WriteLineAsync(
            $"error: {SkipGlobalScriptOption} {unmatched.Name}={unmatched.Sha256} matches no configured global script").ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// A rule's skip names exact content. When only other content of that name is configured here,
    /// <c>--allow-global-scripts</c> would run what the rule meant to leave out. An absent name is ignored.
    /// </summary>
    private static async Task<bool> ReportChangedRuleSkipAsync(
        ImmutableArray<UserScriptIdentity> ruleSkips, ImmutableArray<UserScriptSequenceStep> globals, TextWriter error)
    {
        UserScriptIdentity? changed = ruleSkips
            .Where(skip => globals.All(global => global.Script != skip))
            .SelectMany(skip => globals.Where(global => global.Script.Name == skip.Name && !ruleSkips.Contains(global.Script)))
            .Select(global => global.Script)
            .FirstOrDefault();
        if (changed is null)
        {
            return false;
        }

        await error.WriteLineAsync(
            $"error: The rule skips global script '{changed.Name}', but its content here has changed (SHA-256 {changed.Sha256}). " +
            "Open the rule in the app, choose the script in Build settings and save the rule.").ConfigureAwait(false);
        return true;
    }
}
