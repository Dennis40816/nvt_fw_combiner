using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

public static partial class CliApplication
{
    internal static async Task<int> RunWorkflowsAsync(
        ICompositionCapabilityExperience capabilities,
        ICtrlRamAuthoring ctrlRamAuthoring,
        string[] args,
        TextWriter output,
        TextWriter error)
    {
        if (args.Length == 0 || args[0] != "list")
        {
            await error.WriteLineAsync("error: expected workflows list").ConfigureAwait(false);
            return UsageError;
        }

        if (!CliOptionParser.TryParse(args[1..], CliCommands.WorkflowsList.ValueOptions,
                CliCommands.WorkflowsList.RepeatableOptions, CliCommands.WorkflowsList.FlagOptions, error,
                out ParsedCliOptions options))
        {
            return UsageError;
        }

        CapabilitySelectorPublication selector = capabilities.GetSelectorPublication();
        string[] workflows =
        [
            .. selector.IcIds.SelectMany(selector.GetAuthorableWorkflowIds)
                .Where(static workflow => workflow is ExperienceIds.StandardMerge or
                    ExperienceIds.AbMerge or ExperienceIds.CtrlRamReplace or ExperienceIds.GeneralMerge)
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal),
        ];
        string? topology = options.Values.GetValueOrDefault("--ab-topology");
        string? workflowFilter = options.Values.GetValueOrDefault("--workflow");
        string? workflowId = workflows.FirstOrDefault(workflow =>
            StringComparer.OrdinalIgnoreCase.Equals(workflow, workflowFilter?.Trim()));
        if (topology is not null && (workflowId != ExperienceIds.AbMerge || options.Values.ContainsKey("--ic-num")))
        {
            await error.WriteLineAsync(
                $"error: The topology filter cannot be applied.{error.NewLine}" +
                $"--ab-topology {topology}{error.NewLine}" +
                "Use --workflow ab-merge and omit --ic-num.").ConfigureAwait(false);
            return UsageError;
        }
        if (workflowFilter is null)
        {
            if (options.Values.Count != 0)
            {
                await error.WriteLineAsync("error: --profile and --ic-num require --workflow").ConfigureAwait(false);
                return UsageError;
            }

            foreach (string workflow in workflows)
            {
                await output.WriteLineAsync(workflow).ConfigureAwait(false);
            }

            return Success;
        }

        if (workflowId is null)
        {
            await error.WriteLineAsync($"error: unknown workflow '{workflowFilter}'").ConfigureAwait(false);
            return UsageError;
        }

        string[] icIds = [.. selector.IcIds.Where(ic => selector.IsWorkflowAuthorable(ic, workflowId))];
        if (options.Values.TryGetValue("--profile", out string? profileFilter))
        {
            string? selectedIc = ResolveIc(selector.IcIds, profileFilter);
            if (selectedIc is null)
            {
                await error.WriteLineAsync($"error: unknown IC '{profileFilter}'").ConfigureAwait(false);
                return UsageError;
            }

            if (!icIds.Contains(selectedIc, StringComparer.Ordinal))
            {
                await error.WriteLineAsync($"error: IC '{selectedIc}' has no route for workflow '{workflowId}'").ConfigureAwait(false);
                return CompositionFailed;
            }

            icIds = [selectedIc];
        }

        string? numberFilter = topology ?? options.Values.GetValueOrDefault("--ic-num");
        bool ab = workflowId == ExperienceIds.AbMerge;
        string numberOption = ab ? "ab-topology" : "ic-num";
        var lines = new List<string>();
        foreach (string icId in icIds)
        {
            IEnumerable<string> numbers = ab
                ? selector.GetAbMergeTopologyChoices(icId).Select(static choice => choice.Token)
                : selector.GetNumberSelectionChoices(icId, workflowId).Select(static choice => choice.Token);
            foreach (string? number in numbers.Order(StringComparer.Ordinal).DefaultIfEmpty())
            {
                if (numberFilter is not null && !StringComparer.OrdinalIgnoreCase.Equals(number, numberFilter.Trim()))
                {
                    continue;
                }

                string context = number is null ? $"profile={icId}" : $"profile={icId} {numberOption}={number}";
                lines.Add(context);
                if (number is not null && workflowId == ExperienceIds.CtrlRamReplace)
                {
                    foreach (string slotId in ctrlRamAuthoring.GetDiscoveryDisplay(icId, number).InputSlots
                                 .Select(static slot => slot.SlotId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
                    {
                        lines.Add($"{context} slot={slotId}");
                    }
                }
            }
        }

        if (numberFilter is not null && lines.Count == 0)
        {
            await error.WriteLineAsync(topology is not null
                ? $"error: No AB Merge route matches this topology.{error.NewLine}" +
                    $"--ab-topology {topology}{error.NewLine}" +
                    "Run workflows list --workflow ab-merge to see available choices."
                : $"error: unknown {workflowId} IC count '{numberFilter}'").ConfigureAwait(false);
            return CompositionFailed;
        }

        foreach (string line in lines)
        {
            await output.WriteLineAsync(line).ConfigureAwait(false);
        }
        return Success;
    }
}
