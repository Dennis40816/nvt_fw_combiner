using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Cli;

internal static partial class SavedRuleCliCommandHandler
{
    internal static async Task<int> BuildAsync(
        CliCompositionServices services, IUserScriptRunPreparation scriptPreparation, string[] args,
        TextWriter output, TextWriter error,
        CancellationToken cancellationToken)
    {
        if (args.Length == 0 || string.IsNullOrWhiteSpace(args[0]) || args[0].StartsWith("--", StringComparison.Ordinal))
        {
            await error.WriteLineAsync("error: run requires a Saved Rule JSON file path").ConfigureAwait(false);
            return UsageError;
        }

        if (!CliOptionParser.TryParse(args[1..],
                ["--slot", "--output", CliBundleOptions.ParentOption, CliBundleOptions.NameOption, "--report", "--inx-footer",
                    MergeCliCommandHandler.SkipGlobalScriptOption],
                ["--slot", MergeCliCommandHandler.SkipGlobalScriptOption],
                [MergeCliCommandHandler.AllowGlobalScriptsOption, MergeCliCommandHandler.AllowScriptLengthChangeOption],
                error, out ParsedCliOptions options) ||
            !CliBundleOptions.TryValidateCombination("build", options.Values, error))
        {
            return UsageError;
        }

        SavedRuleInspection inspection = services.SavedRuleAuthoring.InspectSavedRule(args[0]);
        if (inspection.V2 is not null)
        {
            await error.WriteLineAsync($"error: {V2ConversionNotice}").ConfigureAwait(false);
            return CompositionFailed;
        }

        if (inspection.V3 is not { } rule)
        {
            await PrintIssuesAsync(inspection.Issues, error).ConfigureAwait(false);
            return CompositionFailed;
        }

        if (!rule.Scripts.IsEmpty)
        {
            string names = string.Join(", ", rule.Scripts.Select(script => script.Name));
            await error.WriteLineAsync($"error: The rule lists scripts: {names}. This version cannot run Saved Rule scripts.")
                .ConfigureAwait(false);
            return CompositionFailed;
        }

        Dictionary<string, string> bindings = new(StringComparer.Ordinal);
        foreach (string value in options.GetValues("--slot"))
        {
            if (!CliOptionParser.TrySplitAssignment(value, out string name, out string path) ||
                name.Length == 0 || path.Length == 0)
            {
                await error.WriteLineAsync("error: --slot expects name=path").ConfigureAwait(false);
                return UsageError;
            }

            if (!bindings.TryAdd(name, ProtectedPathGuard.CombineFullPath(".", path)))
            {
                await error.WriteLineAsync($"error: duplicate slot '{name}'").ConfigureAwait(false);
                return UsageError;
            }
        }

        if (rule.ToDraft(bindings, out GeneralMergeDraftState? draft) is { } issue)
        {
            string message = issue.Code == "saved-rule.slot.missing"
                ? $"Missing slots: {string.Join(", ", rule.Slots.Except(bindings.Keys, StringComparer.Ordinal))}"
                : $"{issue.Message} Rule slots: {string.Join(", ", rule.Slots)}";
            await error.WriteLineAsync($"error: {issue.Code}: {message}").ConfigureAwait(false);
            return UsageError;
        }

        return await MergeCliCommandHandler.ExecuteDraftAsync(services, scriptPreparation, rule.Ic, draft!, options, build: true,
            args[0], rule.SkippedGlobalScripts, output, error, cancellationToken).ConfigureAwait(false);
    }
}
