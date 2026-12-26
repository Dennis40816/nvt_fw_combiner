namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public string ToolchainTitle => Get(nameof(ToolchainTitle));
    public string ToolchainSubtitle => Get(nameof(ToolchainSubtitle));
    public string ToolchainBundledLabel => Get(nameof(ToolchainBundledLabel));
    public string ToolchainUserLabel => Get(nameof(ToolchainUserLabel));
    public string ToolchainDefaultLabel => Get(nameof(ToolchainDefaultLabel));
    public string ToolchainSelectHint => Get(nameof(ToolchainSelectHint));
    public string ToolchainDetectLabel => Get(nameof(ToolchainDetectLabel));
    public string ToolchainBrowseLabel => Get("BrowseLabel");
    public string ToolchainRuntimeLabel => Get(nameof(ToolchainRuntimeLabel));
    public string ToolchainVersionLabel => Get("VersionLabel");
    public string ToolchainArchitectureLabel => Get(nameof(ToolchainArchitectureLabel));
    public string ToolchainSourceLabel => Get("MemorySourceLabel");
    public string ToolchainVerificationLabel => Get(nameof(ToolchainVerificationLabel));
    public string ToolchainIncludedLabel => Get(nameof(ToolchainIncludedLabel));
    public string ToolchainVerifiedLabel => Get("VerifiedLabel");
    public string ToolchainFailedLabel => Get(nameof(ToolchainFailedLabel));
    public string ToolchainUnknownLabel => Get(nameof(ToolchainUnknownLabel));
    public string ToolchainHint => Get(nameof(ToolchainHint));
    public string ToolchainNoCandidatesLabel => Get(nameof(ToolchainNoCandidatesLabel));
    public string ToolchainOperationFailedLabel => Get(nameof(ToolchainOperationFailedLabel));
    public string ToolchainRefreshFailedLabel => Get(nameof(ToolchainRefreshFailedLabel));
    public string ToolchainDiscardDetail => Get(nameof(ToolchainDiscardDetail));

    internal string FormatToolchainFailure(string key, string? path)
    {
        string? file = Path.GetFileName(path?.Replace('\\', '/'));
        return Format(key, string.IsNullOrEmpty(file) ? string.Empty : Format("MergeIssueFileFacts", FileLabel, file) + "\n");
    }
}
