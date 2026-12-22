using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

public sealed partial class MainWindow
{
    internal static async Task ApplyAbMergeLaunchAsync(
        MainWindowViewModel shell, AbMergeLaunchRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ApplyStartupContext(shell, shell.BeginAbMergeFromHomeCommand, request.IcId, request.Number);
        await ApplyMergeInputsAsync(shell, [
            (CompositionAddressSpaceIds.DpAbInput, request.DpPath),
            (CompositionAddressSpaceIds.TpAInput, request.TpAPath),
            (CompositionAddressSpaceIds.TpBInput, request.TpBPath),
        ], ab: true, cancellationToken);
    }

    private static async Task ApplyMergeInputsAsync(MainWindowViewModel shell,
        (string Id, string Path)[] inputs, bool ab, CancellationToken cancellationToken)
    {
        WorkflowSessionPresentationViewModel workflow = shell.WorkflowSession;
        foreach ((string id, string path) in inputs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            FirmwareSlotViewModel? slot = ab
                ? shell.Merge.AbMergeSlotsByAddressSpace.GetValueOrDefault(id)
                : shell.Merge.StandardMergeSlots.Single(input => input.SlotId == id);
            if (slot is not { CanSelectFile: true })
            {
                throw new InvalidOperationException($"{(ab ? "AB" : "Standard Merge")} input '{id}' is unavailable.");
            }
            await workflow.SetSlotFileAsync(slot.SlotId, path, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            // An incomplete AB pair may still accept its remaining inputs.
            bool blocked = ab ? shell.Merge.AbMergeSlots.Any(BlocksAbStartup) : slot.IsInputInspectionBlocking;
            if (blocked || HasStartupMismatch(workflow)) { return; }
        }

        static bool BlocksAbStartup(FirmwareSlotViewModel input)
        {
            return input.CurrentInspectionProjection is { } inspection
                ? inspection.InputSlotStatus is { ConfigurationBlocker: not null } or { IsTerminal: true, BlocksBuild: true }
                : input.IsInputInspectionBlocking;
        }
    }
}
