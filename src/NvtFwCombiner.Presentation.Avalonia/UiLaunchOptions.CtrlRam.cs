using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

internal sealed record CtrlRamLaunchInput(string SlotId, string Path);

internal sealed record CtrlRamLaunchRequest(
    string IcId, string Number, string BasePath, IReadOnlyList<CtrlRamLaunchInput> Inputs);

internal sealed partial class UiLaunchOptions
{
    private static void AddCtrlRamInput(LaunchParseState parsed, string? value)
    {
        string[] parts = value?.Split('=', 2) ?? [];
        if (parts.Length != 2 || parts.Any(string.IsNullOrWhiteSpace))
        {
            parsed.Issues.Add("--ctrlram requires <slot-id>=<path>.");
            return;
        }
        string slotId = parts[0];
        if (parsed.CtrlRamInputs.Any(input => StringComparer.Ordinal.Equals(input.SlotId, slotId)))
        {
            parsed.Issues.Add($"Duplicate CtrlRAM slot '{slotId}'.");
        }
        parsed.CtrlRamInputs.Add(new(slotId, parts[1]));
    }

    private static CtrlRamLaunchRequest? ParseCtrlRamRequest(LaunchParseState parsed)
    {
        Dictionary<string, string> options = parsed.InputOptions;
        List<CtrlRamLaunchInput> inputs = parsed.CtrlRamInputs;
        List<string> issues = parsed.Issues;
        if (options.Count == 0) { return null; }
        if (parsed.HasConflictingInputs(CtrlRamKeys))
        {
            issues.Add("Merge input options require the corresponding Merge workflow and cannot be combined with CtrlRAM inputs.");
        }
        RequireInputOptions(parsed, "DP/CtrlRAM Replace", CtrlRamKeys);
        if (options.GetValueOrDefault("--workflow") != ExperienceIds.CtrlRamReplace)
        {
            issues.Add("Input startup supports only --workflow ctrlram-replace.");
        }
        if (inputs.Count == 0) { issues.Add("DP/CtrlRAM Replace startup requires at least one --ctrlram <slot-id>=<path>."); }
        return CreateInputRequest(parsed, "DP/CtrlRAM Replace", ShellPage.Replace,
            () => new CtrlRamLaunchRequest(options["--ic"], options["--ic-num"],
                Path.GetFullPath(options["--base"]),
                [.. inputs.Select(input => input with { Path = Path.GetFullPath(input.Path) })]));
    }
}
