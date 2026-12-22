using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReplacePresentationViewModel
{
    private readonly IFirmwareInspection _firmwareInspection;
    private CtrlRamFirmwareVersionModalLease? _ctrlRamFirmwareVersionAcceptedSessionLease;
    private long _ctrlRamFirmwareVersionContextGeneration;
    private IReadOnlyList<CtrlRamFirmwareVersionEditorViewModel> _ctrlRamFirmwareVersionObservationEditors = [];

    private CtrlRamFirmwareVersionEditorViewModel? StandardVersionEditor =>
        _ctrlRamFirmwareVersionObservationEditors is [{ BankId: null } editor] ? editor : null;

    public IReadOnlyList<CtrlRamFirmwareVersionEditorViewModel> AbCtrlRamVersionEditors =>
        StandardVersionEditor is null ? _ctrlRamFirmwareVersionObservationEditors : [];

    public bool IsCtrlRamFirmwareVersionModalOpen => _ctrlRamFirmwareVersionAcceptedSessionLease.HasValue;
    public bool IsCtrlRamFirmwareVersionEditSelected => StandardVersionEditor?.IsEditSelected == true;
    public bool IsCtrlRamFirmwareVersionPreserveSelected => !IsCtrlRamFirmwareVersionEditSelected;
    public bool CanEditCtrlRamFirmwareVersion => IsCtrlRamFirmwareVersionModalOpen && StandardVersionEditor?.CanEdit == true;

    public string CtrlRamFirmwareVersionText
    {
        get => StandardVersionEditor?.VersionText ?? string.Empty;
        set
        {
            if (StandardVersionEditor is not { } editor || editor.VersionText == value) { return; }
            editor.VersionText = value;
            NotifyVersionValidation();
            OnPropertyChanged();
        }
    }

    public string CtrlRamFirmwareSubVersionText
    {
        get => StandardVersionEditor?.SubVersionText ?? string.Empty;
        set
        {
            if (StandardVersionEditor is not { } editor || editor.SubVersionText == value) { return; }
            editor.SubVersionText = value;
            NotifyVersionValidation();
            OnPropertyChanged();
        }
    }

    public string CtrlRamFirmwareVersionCurrentValue =>
        IsCtrlRamFirmwareVersionModalOpen && StandardVersionEditor is { } editor ? editor.CurrentValue : "-- / --";

    public string CtrlRamFirmwareVersionMetadataDetail => CanEditCtrlRamFirmwareVersion
        ? Text.CtrlRamFirmwareVersionSourceDetail : Text.CtrlRamFirmwareVersionEditUnavailableDetail;

    public string CtrlRamFirmwareVersionValidationDetail => StandardVersionEditor?.Validation ?? string.Empty;
    public bool HasCtrlRamFirmwareVersionValidation => StandardVersionEditor?.HasValidation == true;
    public bool CanConfirmCtrlRamFirmwareVersion => IsCtrlRamFirmwareVersionModalLeaseContextCurrent() &&
        (!IsCtrlRamFirmwareVersionEditSelected || CanEditCtrlRamFirmwareVersion);

    /// <summary>Opens CtrlRAM Build confirmation from the exact accepted immutable session.</summary>
    public Task<bool> TryOpenCtrlRamFirmwareVersionModalAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled<bool>(cancellationToken);
        }

        InvalidatePendingCtrlRamBuildPreparation();
        ActiveSessionSnapshot? acceptedSession = _ctrlRamReplaceSession.CurrentSnapshot;
        if (!IsCtrlRamReplaceModeSelected || !CanRunReplace() || acceptedSession is null)
        {
            return Task.FromResult(false);
        }

        CompiledInputVersionObservation? observation = _compositionServices.CtrlRamAuthoring
            .ProjectFirmwareVersionConfirmationLease(acceptedSession);
        var ab = acceptedSession.DraftState as AbCtrlRamDraftState;
        if ((observation is null && ab is null) ||
            !ReferenceEquals(acceptedSession, _ctrlRamReplaceSession.CurrentSnapshot) ||
            !IsCtrlRamReplaceModeSelected ||
            !CanRunReplace())
        {
            return Task.FromResult(false);
        }

        _ctrlRamFirmwareVersionObservationEditors = ab is null
            ? [new(null, Text.CtrlRamFirmwareVersionTitle, observation, null, Text)]
            : [.. acceptedSession.InputSlotStatuses.Single(static status =>
                    status.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase).Observation.ReferenceBanks
                .Select(bank => new CtrlRamFirmwareVersionEditorViewModel(bank.BankId,
                    Text.Get(bank.BankId == "a-bank" ? "AbVersionTpA" : "AbVersionTpB"), bank.Version,
                    bank.BankId == "a-bank" ? ab.AVersion : ab.BVersion, Text))];
        _ctrlRamFirmwareVersionAcceptedSessionLease = new(
            Volatile.Read(ref _ctrlRamFirmwareVersionContextGeneration), acceptedSession);
        OnPropertyChanged(nameof(CtrlRamFirmwareVersionText));
        OnPropertyChanged(nameof(CtrlRamFirmwareSubVersionText));
        NotifyCtrlRamFirmwareVersionState();
        return Task.FromResult(true);
    }

    /// <summary>Validates the accepted session before staging any version changes.</summary>
    public Task<(bool Succeeded, CtrlRamAuthoringDraftState? Edit)>
        TryCreateCtrlRamFirmwareVersionEditAsync(CancellationToken cancellationToken = default)
    {
        return cancellationToken.IsCancellationRequested
            ? Task.FromCanceled<(bool, CtrlRamAuthoringDraftState?)>(cancellationToken)
            : Task.FromResult(CreateVersionEdit());
    }

    private (bool Succeeded, CtrlRamAuthoringDraftState? Edit) CreateVersionEdit()
    {
        if (!IsCtrlRamReplaceModeSelected || _ctrlRamFirmwareVersionAcceptedSessionLease is not { } lease)
        {
            return (false, null);
        }
        if (!IsCtrlRamFirmwareVersionModalLeaseContextCurrent())
        {
            CloseCtrlRamFirmwareVersionModal();
            return (false, null);
        }

        var ab = lease.AcceptedSession.DraftState as AbCtrlRamDraftState;
        CtrlRamFirmwareVersionDraftState? aVersion = ab?.AVersion;
        CtrlRamFirmwareVersionDraftState? bVersion = ab?.BVersion;
        CtrlRamFirmwareVersionDraftState? version = null;
        foreach (CtrlRamFirmwareVersionEditorViewModel editor in _ctrlRamFirmwareVersionObservationEditors)
        {
            if (!editor.TryCreateDraft(out version))
            {
                if (ab is null) { NotifyVersionValidation(); }
                return (false, null);
            }
            if (editor.BankId == "a-bank") { aVersion = version; }
            else if (editor.BankId == "b-bank") { bVersion = version; }
        }
        return (true, ab is null ? version : new AbCtrlRamDraftState(ab.Banks, aVersion, bVersion));
    }

    public Task<bool> IsCtrlRamFirmwareVersionBuildConfirmationCurrentAsync(CancellationToken cancellationToken = default)
    {
        return cancellationToken.IsCancellationRequested
            ? Task.FromCanceled<bool>(cancellationToken)
            : Task.FromResult(IsCtrlRamFirmwareVersionModalLeaseContextCurrent());
    }

    public void CloseCtrlRamFirmwareVersionModal()
    {
        CloseVersionEditor(invalidateContext: false);
    }

    private void InvalidateCtrlRamFirmwareVersionContext()
    {
        CloseVersionEditor(invalidateContext: true);
    }

    private void CloseVersionEditor(bool invalidateContext)
    {
        InvalidatePendingCtrlRamBuildPreparation();
        if (invalidateContext) { _ = Interlocked.Increment(ref _ctrlRamFirmwareVersionContextGeneration); }
        if (!IsCtrlRamFirmwareVersionModalOpen)
        {
            if (invalidateContext) { OnPropertyChanged(nameof(CanConfirmCtrlRamFirmwareVersion)); }
            return;
        }

        _ctrlRamFirmwareVersionAcceptedSessionLease = null;
        StandardVersionEditor?.ClearValidation();
        if (invalidateContext) { NotifyCtrlRamFirmwareVersionState(); }
        else
        {
            NotifyVersionValidation();
            OnPropertyChanged(nameof(IsCtrlRamFirmwareVersionModalOpen));
            OnPropertyChanged(nameof(CanConfirmCtrlRamFirmwareVersion));
        }
    }

    private bool IsCtrlRamFirmwareVersionModalLeaseContextCurrent()
    {
        return _ctrlRamFirmwareVersionAcceptedSessionLease is { } lease && IsCtrlRamReplaceModeSelected &&
            CanRunReplace() && _ctrlRamReplaceSession.CurrentSnapshot is { } current &&
            lease.ContextGeneration == Volatile.Read(ref _ctrlRamFirmwareVersionContextGeneration) &&
            _compositionServices.CtrlRamAuthoring.IsFirmwareVersionConfirmationLeaseCurrent(current, lease.AcceptedSession);
    }

    private void SelectCtrlRamFirmwareVersion(bool edit)
    {
        if (edit && !CanEditCtrlRamFirmwareVersion) { return; }
        StandardVersionEditor?.SelectEdit(edit);
        NotifyCtrlRamFirmwareVersionSelection();
    }

    private void NotifyCtrlRamFirmwareVersionState()
    {
        OnPropertyChanged(nameof(AbCtrlRamVersionEditors));
        OnPropertyChanged(nameof(IsCtrlRamFirmwareVersionModalOpen));
        OnPropertyChanged(nameof(CanEditCtrlRamFirmwareVersion));
        OnPropertyChanged(nameof(CtrlRamFirmwareVersionCurrentValue));
        OnPropertyChanged(nameof(CtrlRamFirmwareVersionMetadataDetail));
        NotifyCtrlRamFirmwareVersionSelection();
    }

    private void NotifyCtrlRamFirmwareVersionSelection()
    {
        NotifyVersionValidation();
        OnPropertyChanged(nameof(IsCtrlRamFirmwareVersionEditSelected));
        OnPropertyChanged(nameof(IsCtrlRamFirmwareVersionPreserveSelected));
        OnPropertyChanged(nameof(CanConfirmCtrlRamFirmwareVersion));
    }

    private void NotifyVersionValidation()
    {
        OnPropertyChanged(nameof(CtrlRamFirmwareVersionValidationDetail));
        OnPropertyChanged(nameof(HasCtrlRamFirmwareVersionValidation));
    }

    private readonly record struct CtrlRamFirmwareVersionModalLease(
        long ContextGeneration, ActiveSessionSnapshot AcceptedSession);
}
