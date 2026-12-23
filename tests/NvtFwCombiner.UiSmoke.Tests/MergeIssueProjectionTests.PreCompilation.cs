using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class MergeIssueProjectionTests
{
    /// <summary>Source coordinates are copied from findings, including missing bytes and AB bank starts.</summary>
    [Theory]
    [InlineData("non-zero-offset", 0xFD0, 0xFC0, 8)]
    [InlineData("short-active-record", 0, 0x1400, 1)]
    [InlineData("missing-active-block", 0xA00, 0x910, 0xA00)]
    [InlineData("base-capacity", 0, 0x40000, 0x2000)]
    [InlineData("ab-base-bank-start", 0x40000, 0x40000, 0x42000)]
    public void PreCompilationRangesRetainExactOwnerCoordinates(string name, long start, long length, int sourceLength)
    {
        ByteRange range = new(start, length);
        FirmwareInspectionSnapshot inspection = FindingInspection(name, range, sourceLength);
        MergeIssueProjection projection = new();
        projection.Present(PreCompilationDiagnostics.FromInputs([Input(name, inspection)]), ShellTextResources.For(ShellLanguage.English), static id => id);
        IssueListItem item = Assert.Single(projection.Model!.Issues);
        Assert.Contains(MergeIssueText.SourceRange(range, ShellTextResources.For(ShellLanguage.English)), item.LocationChips[0], StringComparison.Ordinal);
        Assert.Single(item.HexLocations).Open();
        Assert.Equal(range, projection.HexDialog!.Range);
        Assert.Same(inspection.Capture, projection.HexDialog.Capture);
        Assert.True(projection.HexDialog.HasMissingBytes);
        Assert.Null(projection.Snapshot);
        projection.SelectedKey = item.Key;
        Assert.Equal(item.Key, projection.SelectedKey);
        Assert.False(projection.IsHexDialogOpen);
        projection.Present(PreCompilationDiagnostics.FromInputs([]), ShellTextResources.For(ShellLanguage.English), static id => id);
        Assert.Null(projection.Model);
        Assert.Null(projection.SelectedKey);
    }

    /// <summary>View in Hex opens the short AB bank at the last available byte in source coordinates.</summary>
    [Fact]
    public void IssueHexShowsShortAbBankAtEndOfFile()
    {
        const string slot = "ab-base-bank-start";
        FirmwareInspectionSnapshot inspection = FindingInspection(slot, new ByteRange(0x40000, 0x40000), 0x42000);
        MergeIssueProjection projection = new();
        projection.Present(PreCompilationDiagnostics.FromInputs([Input(slot, inspection)]), ShellTextResources.For(ShellLanguage.English), static id => id);
        Assert.Single(Assert.Single(projection.Model!.Issues).HexLocations).Open();

        IssueHexRangeViewModel dialog = Assert.IsType<IssueHexRangeViewModel>(projection.HexDialog);
        Assert.Equal(0x41FFF, dialog.ViewportSnapshot.SelectedAddress);
        Assert.True(dialog.ViewportSnapshot.TryGetVisibleCell(0x41FFF, out _));
        Assert.Equal(0x42000, Assert.Single(dialog.ViewportSnapshot.Rows, row => row.IsEndOfFile).Address);
        Assert.Contains("[0x42000, 0x80000)", dialog.MissingBytesMessage, StringComparison.Ordinal);
    }

    /// <summary>An empty source has a refusal without a range; a legal short source has neither.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyAndLegalShortSourcesDoNotAcquireRanges(bool legal)
    {
        FirmwareInspectionSnapshot inspection = FindingInspection("source", null, legal ? 1 : 0);
        if (legal) { inspection = inspection with { AuthoringCompilationIssues = [], AuthoringCompilationFindings = [] }; }
        MergeIssueProjection projection = new();
        projection.Present(PreCompilationDiagnostics.FromInputs([Input("source.bin", inspection)]), ShellTextResources.For(ShellLanguage.English), static id => id);
        Assert.Null(projection.Snapshot);
        Assert.False(projection.IsHexDialogOpen);
        if (legal) { Assert.Null(projection.Model); }
        else { Assert.Empty(Assert.Single(projection.Model!.Issues).HexLocations); }
    }

    /// <summary>A missing or mismatched same-inspection capture cannot offer a Hex action.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreCompilationCaptureMustMatchTheSnapshot(bool missing)
    {
        FirmwareInspectionSnapshot inspection = FindingInspection("source", new ByteRange(2, 3), 4);
        inspection = inspection with { Capture = missing ? null : new(FileStamp.FromBytes([1]), new byte[] { 1 }) };
        MergeIssueProjection projection = new();
        projection.Present(PreCompilationDiagnostics.FromInputs([Input("source.bin", inspection)]), ShellTextResources.For(ShellLanguage.English), static id => id);
        Assert.Empty(Assert.Single(projection.Model!.Issues).HexLocations);
    }

    private static DiagnosticInput Input(string fileName, FirmwareInspectionSnapshot inspection)
    {
        string slotId = inspection.AuthoringCompilationFindings.Count == 0 ? fileName : inspection.AuthoringCompilationFindings[0].Identity.SlotId;
        return new(slotId, fileName, inspection, inspection.AuthoringCompilationIssues);
    }

    private static FirmwareInspectionSnapshot FindingInspection(string slot, ByteRange? range, int length)
    {
        byte[] bytes = CreateHexPattern(length);
        var stamp = FileStamp.FromBytes(bytes);
        CompositionIssue issue = new(CompositionIssueCodes.InputAddressSpaceLengthMismatch, "Original refusal.", slot);
        var finding = CompiledInputArtifactInspectionFinding.FromIssue(issue, slot, slot,
            new InputDiagnosticEvidence(slot, length, range?.EndExclusive, range, null));
        return new(null, null, null, null, null, null)
        {
            FileStamp = stamp,
            Capture = new(stamp, bytes),
            AuthoringCompilationIssues = [issue],
            AuthoringCompilationFindings = [finding],
        };
    }
}
