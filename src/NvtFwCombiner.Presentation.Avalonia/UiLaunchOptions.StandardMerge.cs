using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

internal sealed record StandardMergeLaunchRequest(string IcId, string Number, string DpPath, string TpPath);

internal sealed partial class UiLaunchOptions
{
    private static StandardMergeLaunchRequest? ParseStandardMergeRequest(LaunchParseState parsed)
    {
        Dictionary<string, string> options = parsed.InputOptions;
        RequireMergeInputs(parsed, "Standard Merge", StandardMergeKeys, "AB or CtrlRAM");
        return CreateInputRequest(parsed, "Standard Merge", ShellPage.Merge,
            () => new StandardMergeLaunchRequest(options["--ic"], options["--ic-num"],
                Path.GetFullPath(options["--dp"]), Path.GetFullPath(options["--tp"])));
    }
}
