using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class CtrlRamAuthoringExperience
{
    /// <summary>
    /// Compiles an owner-confirmed CtrlRAM firmware-version edit as a new
    /// authoring revision and re-inspects the unchanged accepted inputs.
    /// </summary>
    public CtrlRamAuthoringTransitionResult
        TransitionFirmwareVersionCompilation(
            AuthoringSessionState session,
            string icId,
            string number,
            IReadOnlyDictionary<string, string> slotPaths,
            CtrlRamAuthoringDraftState? firmwareVersionEdit)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        ArgumentNullException.ThrowIfNull(slotPaths);

        ActiveSessionSnapshot? current = session.CurrentSnapshot;
        if (current is null || CurrentCompilation(current, icId) is not { } accepted)
        {
            return new(null, [new(AuthoringSessionIssueCodes.StaleInspection,
                "CtrlRAM requires one exact current accepted authoring compilation.")]);
        }
        if (HasSameCtrlRamVersionDraft(current.DraftState, firmwareVersionEdit) &&
            MatchesAcceptedSelection(current, accepted, number, slotPaths))
        {
            return new(current, []);
        }
        if (current.DraftState is AbCtrlRamDraftState previousAb && firmwareVersionEdit is AbCtrlRamDraftState nextAb &&
            previousAb.Banks == nextAb.Banks &&
            ((nextAb.Banks == AbCtrlRamBankSelection.A && Equals(previousAb.AVersion, nextAb.AVersion)) ||
             (nextAb.Banks == AbCtrlRamBankSelection.B && Equals(previousAb.BVersion, nextAb.BVersion))))
        {
            return new(null, [new("authoring.ctrlram.unselected-bank-version",
                "Version editing is available only for selected banks. Select the bank before changing its version.")]);
        }

        Dictionary<string, byte[]> images = current.InputSlotStatuses.ToDictionary(
            static status => InputId(status.AddressSpaceId), static status => status.AcceptedByteArray!, StringComparer.Ordinal);
        CtrlRamAuthoringSessionPreparation prepared = PrepareAndAdopt(
            session, icId, number, slotPaths, images, firmwareVersionEdit, current);
        return new(prepared.AcceptedSession, prepared.Issues);
    }

    private ResolvedCapability? CurrentCompilation(ActiveSessionSnapshot current, string icId)
    {
        return current.CurrentInputCapability is { ExecutionAdmitted: true, CtrlRamExecutionPlan: { } plan } capability &&
            capability.Identity.IcId == IcIdentifier.Normalize(icId) &&
            HasSameCtrlRamVersionDraft(current.DraftState, plan.Draft) &&
            _artifactClassification.IsCurrent(capability.ResolutionToken)
                ? capability
                : null;
    }

    private static bool MatchesAcceptedSelection(ActiveSessionSnapshot current, ResolvedCapability capability,
        string number, IReadOnlyDictionary<string, string> slotPaths)
    {
        return capability.CtrlRamExecutionPlan!.RequestedNumber == number &&
            current.Slots.Count == slotPaths.Count && current.InputSlotStatuses.All(status =>
                status.BelongsTo(current) && slotPaths.TryGetValue(InputId(status.AddressSpaceId), out string? path) &&
                status.SelectedPathHint == path && current.Slots.Any(slot =>
                    slot.DefinitionId == status.SlotId && slot.FileStamp == status.FileStamp && slot.SelectedPath == path));
    }

    internal static bool HasSameCtrlRamVersionDraft(
        AuthoringDraftState? current,
        CtrlRamAuthoringDraftState? desired)
    {
        return current is null
            ? desired is null
            : current is CtrlRamAuthoringDraftState accepted &&
                desired is not null && accepted.HasSameValue(desired);
    }
}
