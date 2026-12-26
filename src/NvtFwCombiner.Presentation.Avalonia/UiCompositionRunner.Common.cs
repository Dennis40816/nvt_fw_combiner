using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

internal static partial class UiCompositionRunner
{
    internal static OutputLayoutDisplayContext GetMemoryDisplay(
        ActiveSessionSnapshot acceptedSession, ShellTextResources text, IReadOnlyList<CtrlRamRegion>? ctrlRamRegions = null)
    {
        ResolvedCapability capability = acceptedSession.ExactCapability ??
            throw new InvalidOperationException("Memory projection requires an exact compiled capability.");
        try
        {
            MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(
                capability, acceptedSession, capability.CompiledComposition, ctrlRamRegions);
            return new(Layout: layout, DeviceLabel: OutputLayoutPanelText.Device(acceptedSession.SelectedIc, layout));
        }
        catch (MemoryLayoutDisplayProjectionException)
        {
            // A display failure cannot change Build admission.
            return OutputLayoutDisplayContext.Unavailable(text);
        }
    }

    internal static OutputLayoutDisplayContext GetPendingMemoryDisplay(
        ShellTextResources text, IReadOnlyList<FirmwareSlotViewModel> slots,
        MemoryPendingPrerequisite fallbackPrerequisite, ActiveSessionSnapshot? authoring = null,
        IReadOnlyList<string>? requiredAddressSpaces = null)
    {
        MemoryLayoutPendingDisplay pending = MemoryLayoutProjector.ProjectPending(authoring,
            slots.Select(static slot => new MemoryLayoutPendingInput(slot.SlotId, slot.AddressSpaceId,
                !slot.DeclaredIsOptional, slot.FilePath, slot.InputIssueStatus, slot.CompiledSlotId,
                slot.InputAvailabilityIssue, slot.InputAuthoringIssues)), fallbackPrerequisite, requiredAddressSpaces);
        FirmwareSlotViewModel? input = slots.FirstOrDefault(slot => slot.SlotId == pending.SlotId);
        bool blocked = pending.Readiness == MemoryLayoutReadiness.Blocked;
        (string title, string detail) = blocked ? text.GetBlockingInputText(pending, input!.Title)
            : input is null ? text.GetPendingInputText(pending.FallbackPrerequisite)
            : text.GetPendingInputText(pending.ArtifactKind, input.Title);
        return new(Pending: pending, Notice: new(
            blocked ? OutputLayoutNoticeKind.Blocked : OutputLayoutNoticeKind.Waiting, title, detail));
    }

    internal static (string Label, string Address, string Length) FormatMemoryRange(ByteRange range)
    {
        string address = OutputLayoutPanelText.AddressRange(range.Start, range.EndExclusive);
        string length = OutputLayoutPanelText.Length(range.Length);
        return ($"{address} ({length})", address, length);
    }

    internal static MemoryCoverageFillRole ResolveFileFillRole(MemoryArtifactKind file)
    {
        return file switch
        {
            MemoryArtifactKind.Dp or MemoryArtifactKind.DpAb or MemoryArtifactKind.DpReplacement => MemoryCoverageFillRole.Dp,
            MemoryArtifactKind.Tp or MemoryArtifactKind.TpA => MemoryCoverageFillRole.Tp,
            MemoryArtifactKind.TpB or MemoryArtifactKind.TpBWork => MemoryCoverageFillRole.TpBackup,
            MemoryArtifactKind.Ldc or MemoryArtifactKind.LdcReplacement => MemoryCoverageFillRole.Ldc,
            MemoryArtifactKind.Reference => MemoryCoverageFillRole.Kept,
            MemoryArtifactKind.Other => MemoryCoverageFillRole.Source,
            _ => throw new ArgumentOutOfRangeException(nameof(file)),
        };
    }

    internal static MemoryCoverageFillRole ResolveCtrlRamCoverageFillRole(
        CtrlRamRegionRole role)
    {
        return role switch
        {
            CtrlRamRegionRole.Nf => MemoryCoverageFillRole.CtrlRamNf,
            CtrlRamRegionRole.Normal => MemoryCoverageFillRole.CtrlRamNormal,
            CtrlRamRegionRole.Mp => MemoryCoverageFillRole.CtrlRamMp,
            CtrlRamRegionRole.Vn => MemoryCoverageFillRole.CtrlRamVn,
            CtrlRamRegionRole.Vector => MemoryCoverageFillRole.CtrlRamVector,
            CtrlRamRegionRole.DiffDlm => MemoryCoverageFillRole.DiffDlm,
            CtrlRamRegionRole.Other => MemoryCoverageFillRole.CtrlRam,
            _ => throw new ArgumentOutOfRangeException(nameof(role), role, null),
        };
    }
}
