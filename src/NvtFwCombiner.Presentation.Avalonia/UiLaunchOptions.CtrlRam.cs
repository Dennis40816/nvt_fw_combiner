using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

internal sealed record CtrlRamLaunchInput(string SlotId, string Path);

internal sealed record CtrlRamLaunchRequest(
    string IcId, string Number, string BasePath, IReadOnlyList<CtrlRamLaunchInput> Inputs);

internal sealed partial class UiLaunchOptions
{
    private static bool TakeInputOption(
        IReadOnlyList<string> args,
        ref int index,
        Dictionary<string, string> options,
        List<CtrlRamLaunchInput> inputs,
        List<string> issues)
    {
        foreach (string name in new[] { "--workflow", "--ic", "--ic-num", "--base", "--ctrlram", "--dp", "--tp", "--tp-a", "--tp-b" })
        {
            if (!TrySplitValue(args[index], name, out string? inlineValue))
            {
                continue;
            }
            string? value = TakeOptionValue(args, ref index, name, inlineValue, issues);
            bool first = options.TryAdd(name, value ?? string.Empty);
            if (name != "--ctrlram")
            {
                if (!first) { issues.Add($"Duplicate option '{name}'."); }
                return true;
            }
            string[] parts = value?.Split('=', 2) ?? [];
            if (parts.Length != 2 || parts.Any(string.IsNullOrWhiteSpace))
            {
                issues.Add("--ctrlram requires <slot-id>=<path>.");
                return true;
            }
            string slotId = parts[0];
            if (inputs.Any(input => StringComparer.Ordinal.Equals(input.SlotId, slotId)))
            {
                issues.Add($"Duplicate CtrlRAM slot '{slotId}'.");
            }
            inputs.Add(new(slotId, parts[1]));
            return true;
        }
        return false;
    }

    private static CtrlRamLaunchRequest? ParseCtrlRamRequest(LaunchParseState parsed)
    {
        Dictionary<string, string> options = parsed.InputOptions;
        List<CtrlRamLaunchInput> inputs = parsed.CtrlRamInputs;
        List<string> issues = parsed.Issues;
        if (options.Count == 0) { return null; }
        if (options.Keys.Any(name => name is "--dp" or "--tp" or "--tp-a" or "--tp-b"))
        {
            issues.Add("Merge input options require the corresponding Merge workflow and cannot be combined with CtrlRAM inputs.");
        }
        RequireInputOptions(parsed, "DP/CtrlRAM Replace", "--workflow", "--ic", "--ic-num", "--base");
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
