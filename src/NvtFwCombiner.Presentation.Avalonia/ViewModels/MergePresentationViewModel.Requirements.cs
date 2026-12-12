using System.Collections.ObjectModel;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergePresentationViewModel
{
    private (string Ic, IReadOnlyList<string> Required, IReadOnlyList<string> Available,
        CompiledAuthoringSelectionSnapshot Snapshot)? _preparedStandardMerge;
    private ReadOnlyCollection<string> _appliedStandardMergeRequired =
        Array.AsReadOnly(Array.Empty<string>());

    internal void ValidateContextRefresh(
        string icId,
        string number,
        string mode,
        CapabilitySelectorPublication publication)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        ArgumentException.ThrowIfNullOrWhiteSpace(mode);
        ArgumentNullException.ThrowIfNull(publication);
        _preparedGeneralMergeDefaults = null;
        switch (mode)
        {
            case NormalMergeMode:
                _preparedStandardMerge = null;
                (IReadOnlyList<string> required, IReadOnlyList<string> available) = GetStandardMergeRequirements(icId);
                _preparedStandardMerge = (icId, required, available, ResolveStandardMergeAuthoringSnapshotCore(icId));
                break;
            case AbCodeMergeMode:
                _preparedAbMerge = null;
                string? topology = publication.GetAbMergeTopologyChoices(icId).Any(choice => choice.Token == number)
                    ? number : null;
                _preparedAbMerge = (icId, topology, ResolveAbMergeAuthoringSnapshotCore(icId, topology));
                break;
            case GeneralMergeMode:
                ValidateGeneralMergeContextRefresh(icId);
                break;
            default:
                throw new InvalidOperationException("Unknown Merge workflow mode.");
        }
    }

    internal void RefreshMergeSlotRequirements()
    {
        if (!HasSelectedIc)
        {
            _appliedStandardMergeRequired = Array.AsReadOnly(Array.Empty<string>());
            MergeSlots.Clear();
            AbMergeTopologyChoices.Clear();
            _abMergeTopologyChoicesIcId = null;
            return;
        }

        if (IsAbCodeMergeModeSelected)
        {
            RefreshAbMergeTopologyChoices();
            RefreshAbMergeInputSlots();
            return;
        }

        if (IsGeneralMergeModeSelected)
        {
            MergeSlots.Clear();
            AbMergeTopologyChoices.Clear();
            _abMergeTopologyChoicesIcId = null;
            _abMergeAddressSpaceBySlotId.Clear();
            _abMergeBindingsByAddressSpace.Clear();
            RefreshGeneralMergeAuthoringState();
            return;
        }

        (IReadOnlyList<string> required, IReadOnlyList<string> available) =
            _preparedStandardMerge is { } prepared && prepared.Ic == SelectedIc
                ? (prepared.Required, prepared.Available)
                : GetStandardMergeRequirements(SelectedIc);
        _appliedStandardMergeRequired = Array.AsReadOnly([.. required]);
        foreach (FirmwareSlotViewModel slot in StandardMergeSlots)
        {
            slot.ApplyExperienceText(Text);
            slot.IsOptional = !required.Contains(slot.AddressSpaceId, StringComparer.Ordinal);
        }
        _mergeSlots.ReplaceAll(StandardMergeSlots.Where(slot =>
            available.Contains(slot.AddressSpaceId, StringComparer.Ordinal)));
        RefreshStandardMergeAuthoringState();
    }

    private (IReadOnlyList<string> Required, IReadOnlyList<string> Available) GetStandardMergeRequirements(string icId)
    {
        return (_compositionServices.StandardMergeAuthoring.GetRequiredAddressSpaces(icId),
            _compositionServices.StandardMergeAuthoring.GetInputAddressSpaces(icId));
    }

    private void RefreshAbMergeInputSlots()
    {
        List<FirmwareSlotViewModel> slots = [];
        _abMergeAddressSpaceBySlotId.Clear();
        _abMergeBindingsByAddressSpace.Clear();
        CompiledAuthoringSelectionSnapshot projection = ResolveAbMergeAuthoringSnapshot();
        foreach (CompiledAuthoringInputBinding input in projection.InputBindings)
        {
            _abMergeBindingsByAddressSpace.Add(input.AddressSpaceId, input);
            if (!_abMergeSlotsByAddressSpace.TryGetValue(input.AddressSpaceId, out FirmwareSlotViewModel? slot))
            {
                slot = new FirmwareSlotViewModel(input.SlotId,
                    ShellTextResources.GetAbSlotTitle(input.Role),
                    Text.GetAbSlotDescription(input),
                    input.Role is "dp-ab" or "ldc" ? FirmwareSlotKind.Dp : FirmwareSlotKind.Tp,
                    isOptional: !projection.Slots.First(member => member.SlotId == input.SlotId).IsRequired,
                    addressSpaceId: input.AddressSpaceId);
                _abMergeSlotsByAddressSpace.Add(input.AddressSpaceId, slot);
            }

            ApplyAbSlotText(slot, input);
            _abMergeAddressSpaceBySlotId[input.SlotId] = input.AddressSpaceId;
            slots.Add(slot);
        }

        _mergeSlots.ReplaceAll(slots);
        ApplyAbSameTpPresentation();
        _ = ActivateMergeInputs(_abMergeSession, projection);
    }

    private void RefreshAbMergeTopologyChoices()
    {
        IReadOnlyList<CapabilityTopologyChoice> choices =
            _stateBindings.GetAbMergeTopologyChoices(SelectedIc);
        _abMergeTopologyChoicesIcId = SelectedIc;
        AbMergeTopologyChoices.ReplaceAll(choices);
        OnPropertyChanged(nameof(HasAbMergeTopologyChoices));
    }

    internal string? GetSelectedAbMergeTopologyToken()
    {
        return StringComparer.Ordinal.Equals(_abMergeTopologyChoicesIcId, SelectedIc) &&
            AbMergeTopologyChoices.Any(choice =>
            StringComparer.Ordinal.Equals(choice.Token, SelectedNumber))
            ? SelectedNumber
            : null;
    }

    private string GetRequiredStandardMergeSlotLabels()
    {
        return !HasSelectedIc || _appliedStandardMergeRequired.Count == 0
            ? "none"
            : string.Join(", ", _appliedStandardMergeRequired.Select(AddressSpaceLabel));
    }

    private static string AddressSpaceLabel(string addressSpaceId)
    {
        return addressSpaceId switch
        {
            CompositionAddressSpaceIds.DpInput => "DP",
            CompositionAddressSpaceIds.TpInput => "TP",
            CompositionAddressSpaceIds.LdcInput => "LDC",
            _ => addressSpaceId,
        };
    }

    private bool CanRunStandardMerge()
    {
        ActiveSessionSnapshot? session = _standardMergeSession.CurrentSnapshot;
        return IsNormalMergeModeSelected &&
            session?.HasCurrentInputInspection == true &&
            StringComparer.Ordinal.Equals(session.SelectedIc, SelectedIc);
    }

    private bool CanRunGeneralMerge()
    {
        return IsGeneralMergeModeSelected &&
            _generalMergeDraft is not null &&
            _generalMergeAdmission?.IsAdmitted == true &&
            _generalMergeActionReadiness?.Preview.IsAvailable == true;
    }

    internal bool TryResolveGeneralMergeOutputInitializer(
        out GeneralMergeInitializer? initializer)
    {
        return GeneralMergeAuthoringUseCase.TryResolveOutputInitializer(
            GeneralMergeOutputLength,
            GeneralMergeOutputFillByte,
            out initializer);
    }

    private bool CanRunAbMerge()
    {
        ActiveSessionSnapshot? session = _abMergeSession.CurrentSnapshot;
        return IsAbCodeMergeModeSelected &&
            IsAbMergeSupported &&
            (!HasAbMergeTopologyChoices || GetSelectedAbMergeTopologyToken() is not null) &&
            session?.HasCurrentInputInspection == true &&
            StringComparer.Ordinal.Equals(session.SelectedIc, SelectedIc) &&
            HasCurrentAbMergeActionReadiness(build: false);
    }

    internal bool CanRunMerge()
    {
        return HasSelectedIc &&
            !_stateBindings.IsGlobalBuildBlocked() &&
            !_stateBindings.IsRunInProgress() &&
            !Inspection.IsRunning &&
            SelectedMergeMode switch
            {
                NormalMergeMode => CanRunStandardMerge(),
                AbCodeMergeMode => CanRunAbMerge(),
                GeneralMergeMode => CanRunGeneralMerge(),
                _ => false,
            };
    }

}
