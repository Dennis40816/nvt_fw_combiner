using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

internal sealed record StandardMergeLaunchRequest(string IcId, string Number, string DpPath, string TpPath);

internal sealed partial class UiLaunchOptions
{
    private static StandardMergeLaunchRequest? ParseStandardMergeRequest(LaunchParseState parsed)
    {
        Dictionary<string, string> options = parsed.InputOptions;
        RequireInputOptions(parsed, "Standard Merge", "--ic", "--ic-num", "--dp", "--tp");
        if (options.Keys.Any(name => name is "--base" or "--ctrlram" or "--tp-a" or "--tp-b"))
        {
            parsed.Issues.Add(
                "Standard Merge startup cannot be combined with AB or CtrlRAM inputs.");
        }
        return CreateInputRequest(parsed, "Standard Merge", ShellPage.Merge,
            () => new StandardMergeLaunchRequest(options["--ic"], options["--ic-num"],
                Path.GetFullPath(options["--dp"]), Path.GetFullPath(options["--tp"])));
    }
}
