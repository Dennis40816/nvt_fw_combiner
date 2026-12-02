namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Temporary display substitution; canonical route decisions remain untouched.</summary>
internal static class IcFileSupportLabel
{
    internal static string? Substitute(bool isUserModified, bool hasSupportedCell, ShellTextResources text)
    {
        return isUserModified && hasSupportedCell ? text.SupportMatrixContractOnlyLabel : null;
    }
}
