using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

internal sealed record AbMergeLaunchRequest(string IcId, string Number, string DpPath, string TpAPath, string TpBPath);

internal sealed partial class UiLaunchOptions
{
    private static AbMergeLaunchRequest? ParseAbMergeRequest(LaunchParseState parsed)
    {
        Dictionary<string, string> options = parsed.InputOptions;
        RequireInputOptions(parsed, "AB", "--ic", "--ic-num", "--dp", "--tp-a", "--tp-b");
        if (options.ContainsKey("--base") || options.ContainsKey("--ctrlram") || options.ContainsKey("--tp"))
        {
            parsed.Issues.Add(
                "AB startup cannot be combined with CtrlRAM or Standard Merge inputs.");
        }
        return CreateInputRequest(parsed, "AB", ShellPage.Merge, () => new AbMergeLaunchRequest(
            options["--ic"], options["--ic-num"], Path.GetFullPath(options["--dp"]),
            Path.GetFullPath(options["--tp-a"]), Path.GetFullPath(options["--tp-b"])));
    }
}
