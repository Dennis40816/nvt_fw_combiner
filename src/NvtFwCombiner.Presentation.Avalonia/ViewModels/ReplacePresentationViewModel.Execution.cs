using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReplacePresentationViewModel
{
    private long _ctrlRamBuildPreparation;

    public string ReplaceReadinessStatus => !HasSelectedIc ? Text.NotAvailableLabel
        : Inspection.IsRunning ? Text.FirmwareInspectionLoadingStatus
        : Issues.Projection.Model is { ErrorCount: > 0 } issues
            ? Text.FormatBlockedByInputIssues(issues.ErrorCount) + Environment.NewLine +
                ShellTextResources.FactsAndAction(Text.FileFact(ShellTextResources.IssueFileNames(
                    ReplaceSlots.Where(static slot => slot.IsSemanticStateError))), Text.Get("MemoryReviewIssues"))
        : !IsSelectedReplaceModeSupported ? Text.GetReplaceNotSupportedStatus(SelectedIc, SelectedReplaceMode)
        : CanRunReplace() ? Text.GetReplaceReadinessStatus(SelectedReplaceMode, true, SelectedIc)
        : BlockedReplaceStatus();

    private string BlockedReplaceStatus()
    {
        CapabilityActionBlocker? blocker = PrimaryBuildBlocker;
        return blocker?.Code == CapabilityActionReadinessIssueCodes.InputPending &&
            ReplaceSelectionMissingRows is [var missing, ..]
            ? string.Join("\n", missing.Title, missing.Detail, missing.Meta)
            : blocker is null || blocker.Code == CapabilityActionReadinessIssueCodes.InputPending
                ? Text.GetReplaceReadinessStatus(SelectedReplaceMode, false, SelectedIc)
                : Text.FormatCapabilityActionBlocker(blocker, ReplaceSlots,
                    $"{SelectedIc} · {WorkflowModeDisplayConverters.GetDisplayName(SelectedReplaceMode)}");
    }

    private async Task RequestBuildFromCommandAsync()
    {
        if (IsCtrlRamReplaceModeSelected)
        {
            _ = await RequestCtrlRamBuildSettingsAsync();
            return;
        }

        _ = await RequestBuildOutputDeliveryAsync();
    }

    internal async Task<bool> RequestBuildOutputDeliveryAsync()
    {
        CompositionRunContext context = CaptureRunContext(SelectedReplaceMode, build: true);
        ActiveSessionSnapshot session = context.AcceptedSession ?? throw new InvalidOperationException(
            "Build output confirmation requires one accepted Replace session.");
        long preparation = _stateBindings.OutputDelivery.BeginPreparation();
        CompositionOutputBundleProposal proposal = await PrepareReplaceProposalAsync(session);
        if (!IsAcceptedReplaceSessionCurrent(context) || !_stateBindings.OutputDelivery.IsPreparationCurrent(preparation))
        {
            return false;
        }
        OpenOutputDelivery(context, proposal, edit: null, preparedSession: null);
        return true;
    }

    // A prepared session is the successor of a confirmation that is already open.
    private void OpenOutputDelivery(
        CompositionRunContext context,
        CompositionOutputBundleProposal proposal,
        CtrlRamAuthoringDraftState? edit,
        ActiveSessionSnapshot? preparedSession)
    {
        CloseSelectionForRun();
        _stateBindings.OutputDelivery.Open(new OutputDeliveryRequest(
            proposal,
            IsReplaceOutput: true,
            AdditionalDelivery: null,
            () => IsAcceptedReplaceSessionCurrent(context),
            CtrlRamOptions: IsCtrlRamReplaceModeSelected ? this : null,
            PrepareModeSpecificAsync: !IsCtrlRamReplaceModeSelected ? null
                : preparedSession is null ? PrepareCtrlRamBuildSettingsAsync
                : () => PrepareCtrlRamBuildSettingsAgainAsync(preparedSession),
            Cancel: IsCtrlRamReplaceModeSelected ? CloseCtrlRamFirmwareVersionModal : null,
            destination => RunReplaceAsync(destination, edit, preparedSession)),
            preserveDeliveryState: preparedSession is not null, preparedSuccessor: preparedSession is not null);
    }

    // Only AB naming can refuse, so a Replace preparation always returns its proposal.
    private async Task<CompositionOutputBundleProposal> PrepareReplaceProposalAsync(ActiveSessionSnapshot session)
    {
        (CompositionOutputBundleProposal? proposal, _) =
            await _compositionServices.OutputNaming.PrepareBundleProposalAsync(session, CancellationToken.None);
        return proposal!;
    }

    internal async Task<bool> RequestCtrlRamBuildSettingsAsync()
    {
        if (!await TryOpenCtrlRamFirmwareVersionModalAsync())
        {
            return false;
        }

        _ = await RequestBuildOutputDeliveryAsync();
        return true;
    }

    private async Task<bool> PrepareCtrlRamBuildSettingsAsync()
    {
        (bool succeeded, CtrlRamAuthoringDraftState? edit) =
            await TryCreateCtrlRamFirmwareVersionEditAsync();
        return succeeded && await RequestCtrlRamBuildOutputDeliveryAsync(edit);
    }

    // A cancelled file picker leaves the dialog and its version fields open, so the next Continue reads them again.
    private Task<bool> PrepareCtrlRamBuildSettingsAgainAsync(ActiveSessionSnapshot preparedSession)
    {
        LeaseCtrlRamFirmwareVersion(preparedSession);
        return PrepareCtrlRamBuildSettingsAsync();
    }

    private bool IsAcceptedReplaceSessionCurrent(CompositionRunContext context)
    {
        return StringComparer.Ordinal.Equals(SelectedReplaceMode, context.Mode) && context.IsPublicationCurrent &&
            ReferenceEquals(context.AuthoringSession?.CurrentSnapshot, context.AcceptedSession);
    }

    internal async Task<bool> RequestCtrlRamBuildOutputDeliveryAsync(
        CtrlRamAuthoringDraftState? edit)
    {
        long preparation = _stateBindings.OutputDelivery.BeginPreparation();
        _ctrlRamBuildPreparation = preparation;
        if (!IsCtrlRamReplaceModeSelected ||
            !await IsCtrlRamFirmwareVersionBuildConfirmationCurrentAsync() ||
            !_stateBindings.OutputDelivery.IsPreparationCurrent(preparation))
        {
            return false;
        }

        // The edit compiles on a copy. The page session changes only when the successor is ready to open.
        AuthoringSessionState candidate = _ctrlRamReplaceSession.Fork();
        ActiveSessionSnapshot claimed = candidate.CurrentSnapshot!;
        string icId = SelectedIc;
        string number = SelectedNumber;
        IReadOnlyDictionary<string, string> slotPaths = CreateReplaceSlotPaths();
        CtrlRamAuthoringTransitionResult transition =
            _compositionServices.CtrlRamAuthoring.TransitionFirmwareVersionCompilation(
                candidate,
                icId,
                number,
                slotPaths,
                edit);
        if (!transition.Succeeded || transition.Session is not { } successor)
        {
            return false;
        }

        CapabilityActionReadinessSnapshot? readiness = await _compositionServices.CtrlRamAuthoring
            .GetActionReadinessAsync(icId, number, slotPaths, successor, CancellationToken.None);
        if (!_stateBindings.OutputDelivery.IsPreparationCurrent(preparation))
        {
            return false;
        }
        if (!IsReplaceScreenIdle() || !CapabilityActionReadinessResolver.ResolveActions(
                successor, CtrlRamReplaceMode, selectionIsCurrent: true, readiness).CanOpenBuildSettings)
        {
            await RefreshCtrlRamActionReadinessAsync(CancellationToken.None);
            return false;
        }
        CompositionOutputBundleProposal proposal = await PrepareReplaceProposalAsync(successor);
        if (WindowPublication is not null &&
            !await WindowPublication.WaitToPublishAsync(static () => true, CancellationToken.None))
        {
            return false;
        }
        if (!IsCtrlRamReplaceModeSelected || !_stateBindings.OutputDelivery.IsPreparationCurrent(preparation) ||
            !_ctrlRamReplaceSession.TryAdopt(claimed, candidate))
        {
            return false;
        }

        CurrentCtrlRamDraft = successor.DraftState as CtrlRamAuthoringDraftState;
        PublishCtrlRamActionReadiness(readiness, successor, icId, number);
        OpenOutputDelivery(CaptureRunContext(CtrlRamReplaceMode, build: true), proposal, edit, successor);
        CloseCtrlRamFirmwareVersionModal();
        return true;
    }

    private void InvalidatePendingCtrlRamBuildPreparation()
    {
        if (_stateBindings.OutputDelivery.IsPreparationCurrent(_ctrlRamBuildPreparation))
        {
            _ = _stateBindings.OutputDelivery.BeginPreparation();
        }
    }

    private Task PreviewReplaceAsync()
    {
        return RunReplaceAsync(new RunDestination.Preview(), ctrlRamFirmwareVersionEdit: null);
    }

    private bool CanRunReplace()
    {
        return IsReplaceScreenIdle() && Actions.CanPreview;
    }

    private bool IsReplaceScreenIdle()
    {
        return !_stateBindings.IsGlobalBuildBlocked() &&
            !_stateBindings.IsRunInProgress() && !Inspection.IsRunning;
    }

    private void ResetReplaceInputSelectionReadiness()
    {
        foreach (FirmwareSlotViewModel slot in ReplaceSlots.ToArray().Where(slot =>
                     !ReferenceEquals(slot, ReplaceBaseSlot)))
        {
            slot.IsOptional = slot.DeclaredIsOptional;
            slot.ClearSelectionReadiness();
        }
    }

    private async Task RunReplaceAsync(
        RunDestination destination,
        CtrlRamAuthoringDraftState? ctrlRamFirmwareVersionEdit,
        ActiveSessionSnapshot? exactPreparedSession = null)
    {
        bool build = destination.IsBuild;
        CloseSelectionForRun();
        string icId = SelectedIc;
        string number = SelectedNumber;
        string replaceMode = SelectedReplaceMode;
        IReadOnlyDictionary<string, string> slotPaths = CreateReplaceSlotPaths();
        CtrlRamAuthoringTransitionResult? ctrlRamTransition =
            replaceMode == CtrlRamReplaceMode && exactPreparedSession is null
                ? _compositionServices.CtrlRamAuthoring.TransitionFirmwareVersionCompilation(
                    _ctrlRamReplaceSession,
                    icId,
                    number,
                    slotPaths,
                    ctrlRamFirmwareVersionEdit ?? (IsAbCtrlRamReference ? CurrentCtrlRamDraft : null))
                : null;
        if (ctrlRamTransition?.Succeeded == true)
        {
            CurrentCtrlRamDraft = ctrlRamTransition.Session!.DraftState as CtrlRamAuthoringDraftState;
        }
        CompositionRunContext context = CaptureRunContext(replaceMode, build);
        ActiveSessionSnapshot? compiledSession = replaceMode switch
        {
            CtrlRamReplaceMode => exactPreparedSession ?? ctrlRamTransition?.Session,
            _ => null,
        };
        CapabilityActionReadinessSnapshot? actionReadiness = replaceMode switch
        {
            CtrlRamReplaceMode => _ctrlRamActionReadiness,
            _ => null,
        };
        IReadOnlyList<CompositionIssue> inputIssues = ctrlRamTransition?.Issues ?? [];
        if (ctrlRamTransition?.Succeeded == true && compiledSession is not null)
        {
            actionReadiness = await _compositionServices.CtrlRamAuthoring.GetActionReadinessAsync(
                icId, number, slotPaths, compiledSession, CancellationToken.None);
            if (context.IsPublicationCurrent && ReferenceEquals(compiledSession, _ctrlRamReplaceSession.CurrentSnapshot))
            {
                _ctrlRamActionReadiness = actionReadiness;
                _ctrlRamReadinessSession = compiledSession;
                _ctrlRamReadinessIc = icId;
                _ctrlRamReadinessNumber = number;
                NotifyCommandAvailabilityChanged();
            }
        }
        if (actionReadiness is { } readiness)
        {
            CapabilityActionAvailability action = build
                ? readiness.Build
                : readiness.Preview;
            if (!action.IsAvailable)
            {
                _stateBindings.ShowActionReadiness(context, readiness, build);
                return;
            }
        }
        await RunCompositionAsync(
            context,
            build,
            async (progress, cancellationToken) =>
            {
                if (compiledSession?.GetAcceptedCapability(
                        AuthoringDerivedResultKind.Inspection) is null)
                {
                    IReadOnlyList<CompositionIssue> issues = inputIssues;
                    throw new InvalidOperationException(issues.Count == 0
                        ? "Replace requires one accepted selected-input inspection."
                        : string.Join(
                            Environment.NewLine,
                            issues.Select(static issue => issue.Message)));
                }

                CompositionRunOutcome outcome = await _compositionServices.Execution.ExecuteAsync(
                        new AcceptedCompositionExecutionRequest(
                            compiledSession,
                            destination,
                            actionReadiness: actionReadiness)
                        {
                            FooterIntent = build ? _stateBindings.OutputDelivery.VendorOptions.FooterIntent : null,
                            DisableFooter = build && _stateBindings.OutputDelivery.VendorOptions.DisableFooter,
                        },
                        progress,
                        cancellationToken)
                    .ConfigureAwait(false);
                return outcome;
            },
            (action, errorMessage) => Reports.LoadRunErrorReport(
                action,
                compiledSession?.ExactCapability?.CompiledComposition.V2Details.ProfileId ?? replaceMode,
                icId,
                number,
                errorMessage,
                slotPaths,
             compositionKind: "Replace",
             modeId: replaceMode,
             experienceId: replaceMode));
    }

    private Dictionary<string, string> CreateReplaceSlotPaths()
    {
        Dictionary<string, string> paths = new(StringComparer.Ordinal);
        foreach (FirmwareSlotViewModel slot in ReplaceSlots)
        {
            FirmwareSlotPathProjection.Add(paths, slot.SlotId, slot);
        }

        if (!ReplaceSlots.Contains(ReplaceBaseSlot))
        {
            FirmwareSlotPathProjection.Add(paths, ReplaceBaseSlot.SlotId, ReplaceBaseSlot);
        }

        return paths;
    }
}
