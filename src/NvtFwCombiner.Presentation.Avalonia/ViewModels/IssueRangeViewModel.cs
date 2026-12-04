using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>UI-thread-only projection of one current occurrence's immutable diagnostic range.</summary>
internal sealed class IssueRangeViewModel : ObservableObject
{
    /// <summary>Admits only bytes paired with a location in the caller's current issue publication.</summary>
    public IssueRangeViewModel(CompositionIssueSnapshot currentIssues,
        CompositionIssueOccurrenceId occurrenceId, AuthoringIssueBytes result)
    {
        ArgumentNullException.ThrowIfNull(currentIssues);
        ArgumentNullException.ThrowIfNull(occurrenceId);
        ArgumentNullException.ThrowIfNull(result);
        if (result.Identity != currentIssues.Identity || result.Identity != occurrenceId.SnapshotIdentity ||
            result.Status == AuthoringIssueBytesStatus.StaleSession ||
            !currentIssues.Occurrences.Any(occurrence => occurrence.OccurrenceId == occurrenceId && occurrence.Locations.Contains(result.Location)))
        {
            throw new ArgumentException("Issue bytes must belong to a current occurrence and its published location.", nameof(result));
        }
        OriginalRange = result.Location.SourceRange ?? result.Location.OutputRange ??
            throw new ArgumentException("Issue range inspection requires an explicit range.", nameof(result));
        OccurrenceId = occurrenceId;
        Result = result;
        MissingRanges = Array.AsReadOnly<ByteRange>([.. OriginalRange.Subtract(result.AvailableRange is { } available ? [available] : [])]);
        ViewportSnapshot = CreateViewport(0, OriginalRange.Start);
        ViewportInteractionCommand = new RelayCommand<HexViewportInteractionIntent>(HandleViewportIntent);
    }

    public CompositionIssueOccurrenceId OccurrenceId { get; }
    public AuthoringIssueBytes Result { get; }
    public CompositionIssueLocation Location => Result.Location;
    public FileStamp? Artifact => Result.FileStamp;
    public string AddressSpaceId => Location.AddressSpaceId!;
    public ByteRange OriginalRange { get; }
    public ByteRange? AvailableRange => Result.AvailableRange;
    public IReadOnlyList<ByteRange> MissingRanges { get; }
    public AuthoringIssueBytesStatus Status => Result.Status;
    public bool IsSelectedByteMissing => ViewportSnapshot.SelectedAddress is long address && !(AvailableRange?.Contains(address) ?? false);
    public long RangeScrollMaximum => Math.Max(0, ((OriginalRange.Length - 1) / HexViewportSnapshot.BytesPerRow) + 1 - HexViewportCapabilityProfile.IssueRange.InitialRows);
    public long RangeScrollRow => (ViewportSnapshot.StartAddress - OriginalRange.Start) / HexViewportSnapshot.BytesPerRow;
    public HexViewportSnapshot ViewportSnapshot { get; private set; }
    public IRelayCommand<HexViewportInteractionIntent> ViewportInteractionCommand { get; }

    private HexViewportSnapshot CreateViewport(long firstRow, long? selection)
    {
        return HexViewportSnapshot.CreateRange(HexViewportCapabilityProfile.IssueRange, AddressSpaceId,
            OriginalRange, AvailableRange, Result.Bytes, firstRow, selection);
    }

    private void HandleViewportIntent(HexViewportInteractionIntent intent)
    {
        switch (intent.Trigger)
        {
            case HexViewportInteractionTrigger.Scroll:
                long next = Math.Clamp(RangeScrollRow + intent.Delta, 0, RangeScrollMaximum);
                ViewportSnapshot = CreateViewport(next, ViewportSnapshot.SelectedAddress);
                break;
            case HexViewportInteractionTrigger.Select when intent.Address is long address && OriginalRange.Contains(address):
                ViewportSnapshot = ViewportSnapshot.WithSelectedAddress(address);
                break;
            case HexViewportInteractionTrigger.MoveSelection:
                long selected = ViewportSnapshot.SelectedAddress ?? OriginalRange.Start;
                long delta = Math.Clamp(intent.Delta, OriginalRange.Start - selected, OriginalRange.EndExclusive - 1 - selected);
                ViewportSnapshot = ViewportSnapshot.WithSelectedAddress(selected + delta);
                break;
            case HexViewportInteractionTrigger.Select:
            case HexViewportInteractionTrigger.Activate:
            case HexViewportInteractionTrigger.Context:
            case HexViewportInteractionTrigger.StructuralContext:
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(intent));
        }
        OnPropertyChanged(nameof(ViewportSnapshot));
        OnPropertyChanged(nameof(RangeScrollRow));
        OnPropertyChanged(nameof(IsSelectedByteMissing));
    }
}
