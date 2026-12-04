using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

public sealed partial class AuthoringSessionState
{
    /// <summary>Reads diagnostic bytes only from the current inspection; never admits input or runs Preview.</summary>
    public AuthoringIssueBytes GetIssueBytes(CompositionIssueSnapshotIdentity identity, CompositionIssueLocation location)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(location);
        lock (_transitionLock)
        {
            ActiveSessionSnapshot? snapshot = _current;
            if (snapshot is null || identity.WorkflowId != snapshot.WorkflowId ||
                identity.RouteId != snapshot.SelectedRouteId || identity.Revision != snapshot.AuthoringRevision ||
                identity.Publication != snapshot.ResolutionToken || identity.Stage != CompositionIssueStage.Authoring || identity.RunId is not null)
            {
                return new(identity, location, AuthoringIssueBytesStatus.StaleSession);
            }
            if (location.OutputRange is not null || location.OutputWriteKey is not null)
            {
                return new(identity, location, AuthoringIssueBytesStatus.NoOutputBytes);
            }
            AuthoringSlotState? slot = snapshot.Slots.SingleOrDefault(item => item.DefinitionId == location.SlotId);
            if (slot?.SelectedPath is null)
            {
                return new(identity, location, AuthoringIssueBytesStatus.SlotMismatch);
            }
            AuthoringInputSlotStatus? status = snapshot.InputSlotStatuses.SingleOrDefault(item => item.SlotId == location.SlotId);
            if (status is null)
            {
                return new(identity, location, AuthoringIssueBytesStatus.BytesUnavailable);
            }
            if (status.AuthoringRevision != snapshot.AuthoringRevision || status.SelectedPathHint != slot.SelectedPath ||
                status.FileStamp != slot.FileStamp || (status.InspectionLifecycle ?? AuthoringSlotLifecycle.Error) != slot.Lifecycle)
            {
                return new(identity, location, AuthoringIssueBytesStatus.SelectionChanged);
            }
            ReadOnlyMemory<byte>? capture = status.DiagnosticSource?.AcceptedBytes ?? status.AcceptedBytes ?? status.CapturedSource?.AcceptedBytes;
            FileStamp? stamp = status.DiagnosticSource?.FileStamp ?? status.FileStamp;
            ByteRange? capturedRange = capture is { Length: > 0 } bytes ? new ByteRange(0, bytes.Length) : null;
            // Bank-local and Standard-reference observations already own their exact coordinates and raw bytes.
            AuthoringTpSvnObservation? observed = status.TpSvnObservations.SingleOrDefault(item =>
                item.RegionId == location.RegionId && item.Observation.Range.AddressSpaceId == location.AddressSpaceId &&
                item.Observation.Range.Range == location.SourceRange);
            if (observed is not null)
            {
                capture = observed.Observation.RawBytes;
                capturedRange = observed.Observation.Range.Range;
            }
            else if (location.AddressSpaceId != status.AddressSpaceId || location.RegionId is not null)
            {
                return new(identity, location, AuthoringIssueBytesStatus.AddressSpaceMismatch);
            }
            if (capture is null)
            {
                return new(identity, location, status.InspectionIssueCode == InputArtifactInspectionIssueCodes.SourceUnreadable
                    ? AuthoringIssueBytesStatus.SourceUnreadable : AuthoringIssueBytesStatus.BytesUnavailable, stamp);
            }
            ByteRange? available = location.SourceRange is { } requested ? capturedRange?.Intersect(requested) : capturedRange;
            return available is { } range
                ? new(identity, location, location.SourceRange is { } original && original != range
                    ? AuthoringIssueBytesStatus.Partial : AuthoringIssueBytesStatus.Available, stamp, range,
                    capture.Value.Slice(checked((int)(range.Start - capturedRange!.Value.Start)), checked((int)range.Length)))
                : new(identity, location, AuthoringIssueBytesStatus.RangeUnavailable, stamp);
        }
    }
}
