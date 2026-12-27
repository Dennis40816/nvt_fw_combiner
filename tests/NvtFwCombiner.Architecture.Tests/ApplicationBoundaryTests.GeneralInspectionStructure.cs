namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class ApplicationBoundaryTests
{
    /// <summary>General slot health cannot regress to UI counters or nullable inspection failures.</summary>
    [Fact]
    public void GeneralPerSlotReadinessUsesApplicationSessionIdentity()
    {
        string presentation = ReadText(
                "src/NvtFwCombiner.Presentation.Avalonia/ViewModels/MergePresentationViewModel.General.cs") +
            ReadText(
                "src/NvtFwCombiner.Presentation.Avalonia/ViewModels/GeneralMergeMappingViewModel.cs");
        string authoring = ReadText(
            "src/NvtFwCombiner.Application/Authoring/GeneralAuthoringExperience.cs");
        string inspection = ReadText(
            "src/NvtFwCombiner.Application/Authoring/GeneralSelectedFileInspection.cs");

        Assert.DoesNotContain("_authoringRevision", presentation, StringComparison.Ordinal);
        Assert.Contains("AuthoringSessionState session", authoring, StringComparison.Ordinal);
        // The request carries the whole publication identity, compilation fingerprint included.
        Assert.Contains("RuntimeDependencyReadinessRequest.FromResolvedCapability(plan.Capability, revision)",
            authoring, StringComparison.Ordinal);
        Assert.Contains("GeneralSelectedFileInspectionResult(", inspection, StringComparison.Ordinal);
        Assert.Contains("GeneralSelectedFileInspectionIssue? Issue", inspection, StringComparison.Ordinal);
    }
}
