using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergePresentationViewModel
{
    public bool UseSameTpForAbMerge { get; private set; }

    public bool IsAbSameTpConflictPromptOpen { get; private set; }

    /// <summary>Switches between independent TPA/TPB authoring and the explicit linked convenience.</summary>
    public IAsyncRelayCommand ToggleAbSameTpCommand { get; }

    /// <summary>Resolves a linked-mode conflict by keeping the current TPA selection.</summary>
    public IAsyncRelayCommand KeepTpAForAbSameTpCommand { get; }

    /// <summary>Resolves a linked-mode conflict by keeping the current TPB selection.</summary>
    public IAsyncRelayCommand KeepTpBForAbSameTpCommand { get; }

    /// <summary>Cancels linked mode without changing either current TP selection.</summary>
    public IRelayCommand CancelAbSameTpConflictCommand { get; }

    internal (FirmwareSlotViewModel? A, FirmwareSlotViewModel? B) AbTpSlots =>
        (_abMergeSlotsByAddressSpace.GetValueOrDefault(CompositionAddressSpaceIds.TpAInput),
            _abMergeSlotsByAddressSpace.GetValueOrDefault(CompositionAddressSpaceIds.TpBInput));

    internal bool MirrorsAbTpSelection(string slotId)
    {
        return UseSameTpForAbMerge && _abMergeAddressSpaceBySlotId.GetValueOrDefault(slotId) == CompositionAddressSpaceIds.TpAInput;
    }

    internal bool BlocksIndependentAbTpSelection(string slotId)
    {
        return UseSameTpForAbMerge && _abMergeAddressSpaceBySlotId.GetValueOrDefault(slotId) == CompositionAddressSpaceIds.TpBInput;
    }

    private async Task ToggleAbSameTpAsync()
    {
        if (UseSameTpForAbMerge)
        {
            SetAbSameTpMode(enabled: false);
            return;
        }

        if (AbTpSlots is not ({ } tpA, { } tpB)) { return; }
        if (tpA.HasFile && tpB.HasFile &&
            !FirmwarePathDisplay.AreSame(tpA.FilePath!, tpB.FilePath!))
        {
            IsAbSameTpConflictPromptOpen = true;
            OnPropertyChanged(nameof(IsAbSameTpConflictPromptOpen));
            OnPropertyChanged(nameof(UseSameTpForAbMerge));
            return;
        }

        await EnableAbSameTpAsync(tpA.FilePath ?? tpB.FilePath);
    }

    private AsyncRelayCommand CreateKeepTpCommand(string addressSpaceId)
    {
        return new(async () =>
        {
            if (IsAbSameTpConflictPromptOpen &&
                _abMergeSlotsByAddressSpace.GetValueOrDefault(addressSpaceId)?.FilePath is { } path)
            {
                CloseAbSameTpConflict();
                await EnableAbSameTpAsync(path);
            }
        });
    }

    private Task EnableAbSameTpAsync(string? selectedPath)
    {
        SetAbSameTpMode(enabled: true);
        return selectedPath is null ? Task.CompletedTask
            : _stateBindings.SetAbSameTpFileAsync(selectedPath, CancellationToken.None);
    }

    private void CloseAbSameTpConflict()
    {
        if (!IsAbSameTpConflictPromptOpen)
        {
            return;
        }

        IsAbSameTpConflictPromptOpen = false;
        OnPropertyChanged(nameof(IsAbSameTpConflictPromptOpen));
    }

    private void SetAbSameTpMode(bool enabled)
    {
        if (UseSameTpForAbMerge == enabled)
        {
            return;
        }

        UseSameTpForAbMerge = enabled;
        ApplyAbSameTpPresentation();
        OnPropertyChanged(nameof(UseSameTpForAbMerge));
    }

    private void ApplyAbSameTpPresentation()
    {
        _abMergeSlotsByAddressSpace.GetValueOrDefault(CompositionAddressSpaceIds.TpBInput)?
            .SetLinkedSelection(UseSameTpForAbMerge, Text.AbSameTpLinkedLabel);
    }
}
