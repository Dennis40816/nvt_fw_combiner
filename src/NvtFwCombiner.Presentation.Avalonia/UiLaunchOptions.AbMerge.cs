using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

internal sealed record AbMergeLaunchRequest(string IcId, string Number, string DpPath, string TpAPath, string TpBPath);

internal sealed partial class UiLaunchOptions
{
    private static AbMergeLaunchRequest? ParseAbMergeRequest(LaunchParseState parsed)
    {
        Dictionary<string, string> options = parsed.InputOptions;
        RequireMergeInputs(parsed, "AB", ["--tp-a", "--tp-b"], "CtrlRAM or Standard Merge");
        return CreateInputRequest(parsed, "AB", ShellPage.Merge, () => new AbMergeLaunchRequest(
            options["--ic"], options["--ic-num"], Path.GetFullPath(options["--dp"]),
            Path.GetFullPath(options["--tp-a"]), Path.GetFullPath(options["--tp-b"])));
    }

    private static void RequireMergeInputs(LaunchParseState parsed, string workflow, string[] tpOptions, string conflicts)
    {
        string[] required = ["--ic", "--ic-num", "--dp", .. tpOptions];
        RequireInputOptions(parsed, workflow, required);
        if (parsed.InputOptions.Keys.Any(name => name != "--workflow" && !required.Contains(name, StringComparer.Ordinal)))
        {
            parsed.Issues.Add($"{workflow} startup cannot be combined with {conflicts} inputs.");
        }
    }
}
