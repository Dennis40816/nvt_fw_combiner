using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergePresentationViewModel
{
    internal async Task RequestBuildOutputDeliveryAsync()
    {
        _ = await OpenBuildOutputDeliveryAsync();
    }

    private async Task<bool> OpenBuildOutputDeliveryAsync(
        ActiveSessionSnapshot? exactSession = null,
        long? preparationGeneration = null,
        UserScriptRunPreparationResult.ConfirmationRequired? carriedScripts = null,
        OutputFillByteOptionsViewModel? carriedFill = null)
    {
        CompositionRunContext context = CaptureRunContext(SelectedMergeMode, build: true);
        if (exactSession is not null && !ReferenceEquals(exactSession, context.AcceptedSession))
        {
            return false;
        }
        ActiveSessionSnapshot session = exactSession ?? context.AcceptedSession ?? throw new InvalidOperationException(
            "Build output confirmation requires one accepted Merge session.");
        long preparation = preparationGeneration ?? _stateBindings.OutputDelivery.BeginPreparation();
        CompositionOutputBundleProposal proposal;
        UserScriptRunPreparationResult.ConfirmationRequired? scripts = carriedScripts;
        try
        {
            proposal = await Issues.PrepareConfirmationAsync(_compositionServices.OutputNaming, session);
            if (context.Mode == GeneralMergeMode && _scriptPreparation is not null && carriedScripts is null)
            {
                UserScriptRunPreparationResult result = await _scriptPreparation.PrepareRunAsync(new(), CancellationToken.None);
                if (result is UserScriptRunPreparationResult.Refused refused)
                {
                    throw new CompositionPreRunRefusalException([new CompositionIssue("composition.script.preparation-required",
                        new ScriptTextResources(Text.Language).Failure(refused.Failure))]);
                }
                scripts = result as UserScriptRunPreparationResult.ConfirmationRequired;
            }
        }
        catch (CompositionPreRunRefusalException exception)
        {
            if (IsAcceptedMergeSessionCurrent(context) && _stateBindings.OutputDelivery.IsPreparationCurrent(preparation))
            {
                _stateBindings.PublishRunResult(context.Owner, new UiRunResultViewModel("Build blocked", exception.Message, "No output", succeeded: false));
                await RefreshAbMergeActionReadinessAsync(CancellationToken.None);
            }
            return false;
        }
        if (!IsAcceptedMergeSessionCurrent(context) || !_stateBindings.OutputDelivery.IsPreparationCurrent(preparation))
        {
            return false;
        }
        OutputFillByteOptionsViewModel? fill = context.Mode != GeneralMergeMode ? null : carriedFill ??
            new OutputFillByteOptionsViewModel(() => Text, GeneralMergeOutputFillByte,
                _compositionServices.GeneralAuthoring.GetDefaultOutputFillByte(context.Ic), _stateBindings.OutputDelivery.RefreshFillByte);
        _stateBindings.OutputDelivery.Open(new OutputDeliveryRequest(
            proposal,
            IsReplaceOutput: false,
            AdditionalDelivery: proposal.AbAFlashCode?.Delivery,
            () => IsAcceptedMergeSessionCurrent(context),
            CtrlRamOptions: null,
            PrepareModeSpecificAsync: fill is null ? null : () => ApplyFillByteAsync(fill, scripts, context),
            Cancel: null,
            decision => RunMergeAsync(
                build: true,
                decision.OutputPath,
                decision.AdditionalOutputPath,
                decision.OutputPathUsesAutomaticName,
                decision.AdditionalOutputPathUsesAutomaticName,
                decision.BundleIntent,
                scripts is null ? null : new UserScriptRunPreparationRequest(scripts.Preparation.Revision,
                    allowedScriptHashes: _stateBindings.OutputDelivery.AllowedScriptHashes,
                    skippedScripts: _stateBindings.OutputDelivery.SkippedScripts)),
            scripts?.Confirmation,
            fill), preserveDeliveryState: exactSession is not null, preparedSuccessor: exactSession is not null);
        return true;
    }

    /// <summary>
    /// Applies the Fill byte chosen in Build settings. A changed value starts a new Customized Merge session,
    /// so the confirmation continues on that session, as CtrlRAM does for its version edit.
    /// </summary>
    private async Task<bool> ApplyFillByteAsync(
        OutputFillByteOptionsViewModel fill, UserScriptRunPreparationResult.ConfirmationRequired? scripts,
        CompositionRunContext requestContext)
    {
        if (fill.Value is not { } value)
        {
            return false;
        }
        if (!IsAcceptedMergeSessionCurrent(requestContext))
        {
            // A change made behind the dialog: leave it to the stale-session check instead of folding it into a new session.
            return true;
        }
        // Compare with the value this session was prepared with, so an unrelated change made behind the
        // dialog still leaves the stale-session rejection to the normal check.
        string previous = fill.AppliedValue;
        if (StringComparer.OrdinalIgnoreCase.Equals(value, previous))
        {
            return true;
        }
        long preparation = _stateBindings.OutputDelivery.BeginPreparation();
        GeneralMergeOutputFillByte = value;
        fill.AppliedValue = value;
        await InspectionLifecycles[GeneralMergeMode].ActiveTask;
        CompositionRunContext context = CaptureRunContext(GeneralMergeMode, build: true);
        // A refused preparation keeps the previous value's session, which must not be confirmed.
        CompositionIssue? refusal = Issues.GeneralRefusal(_generalMergeDraft);
        if (refusal is null && context.AcceptedSession is { } accepted &&
            _stateBindings.OutputDelivery.IsPreparationCurrent(preparation) &&
            await OpenBuildOutputDeliveryAsync(accepted, preparation, scripts, fill))
        {
            return true;
        }
        // Undo this transition, also after Cancel, unless a newer edit already replaced the value.
        if (StringComparer.OrdinalIgnoreCase.Equals(GeneralMergeOutputFillByte, value))
        {
            GeneralMergeOutputFillByte = previous;
            fill.AppliedValue = previous;
        }
        if (refusal is not null)
        {
            _stateBindings.OutputDelivery.CancelCommand.Execute(null);
            _stateBindings.PublishRunResult(context.Owner, new UiRunResultViewModel("Build blocked",
                AuthoringIssueText.FindPublished(Text.Language, refusal) ?? refusal.Message, "No output", succeeded: false));
        }
        return false;
    }

    private bool IsAcceptedMergeSessionCurrent(CompositionRunContext context)
    {
        return StringComparer.Ordinal.Equals(SelectedMergeMode, context.Mode) && context.IsPublicationCurrent &&
            ReferenceEquals(context.AuthoringSession?.CurrentSnapshot, context.AcceptedSession);
    }

    private Task RunMergeAsync(
        bool build,
        string? outputPath,
        string? aFlashCodeOutputPath = null,
        bool outputPathUsesAutomaticName = false,
        bool aFlashCodeOutputPathUsesAutomaticName = false,
        CompositionOutputBundleIntent? outputBundle = null,
        UserScriptRunPreparationRequest? scripts = null)
    {
        return SelectedMergeMode switch
        {
            NormalMergeMode => RunStandardMergeAsync(
                build,
                outputPath,
                outputPathUsesAutomaticName,
                outputBundle),
            AbCodeMergeMode => RunAbMergeAsync(
                build,
                outputPath,
                aFlashCodeOutputPath,
                outputPathUsesAutomaticName,
                aFlashCodeOutputPathUsesAutomaticName,
                outputBundle),
            GeneralMergeMode => RunGeneralMergeAsync(
                build,
                outputPath,
                outputPathUsesAutomaticName,
                outputBundle, scripts),
            _ => Task.CompletedTask,
        };
    }

    private Task RunStandardMergeAsync(
        bool build,
        string? outputPath,
        bool outputPathUsesAutomaticName,
        CompositionOutputBundleIntent? outputBundle = null)
    {
        CompositionRunContext context = CaptureRunContext(NormalMergeMode, build);
        string icId = context.Ic;
        string number = context.Number;
        ActiveSessionSnapshot? acceptedSession = context.AcceptedSession;
        IReadOnlyDictionary<string, string> slotPaths = CreateStandardMergeSlotPaths();
        string profileId = _compositionServices.StandardMergeAuthoring.GetProfileId(icId) ?? ExperienceIds.StandardMerge;
        return RunCompositionAsync(
            context,
            build,
            (progress, cancellationToken) => _compositionServices.Execution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(
                    acceptedSession ?? throw new InvalidOperationException(
                        "Standard Merge requires one accepted authoring session."),
                    build,
                    outputPath: outputPath, outputPathUsesAutomaticName: outputPathUsesAutomaticName,
                    outputBundle: outputBundle)
                {
                    FooterIntent = build ? _stateBindings.OutputDelivery.VendorOptions.EffectiveFooter : null,
                },
                progress,
                cancellationToken),
            (action, errorMessage) => Reports.LoadRunErrorReport(
                action,
                profileId,
                icId,
                number,
                errorMessage,
                slotPaths));
    }

    private Task RunGeneralMergeAsync(
        bool build,
        string? outputPath,
        bool outputPathUsesAutomaticName,
        CompositionOutputBundleIntent? outputBundle = null,
        UserScriptRunPreparationRequest? scripts = null)
    {
        CompositionRunContext context = CaptureRunContext(GeneralMergeMode, build);
        string icId = context.Ic;
        string number = context.Number;
        ActiveSessionSnapshot acceptedSession =
            context.AcceptedSession ??
            throw new InvalidOperationException("Customized Merge requires one active authoring session.");
        GeneralMergeDraftState draft = acceptedSession.DraftState as GeneralMergeDraftState ??
            throw new InvalidOperationException("Customized Merge requires one admitted typed draft.");
        IReadOnlyDictionary<string, string> slotPaths = CreateGeneralMergeSlotPaths();
        string outputFileName = GeneralMergeAuthoringUseCase.GetDefaultOutputFileName(icId);
        return RunCompositionAsync(
            context,
            build,
            async (progress, cancellationToken) =>
            {
                CompositionRunResult result = await _compositionServices.Execution.ExecuteAsync(
                        new AcceptedCompositionExecutionRequest(
                            acceptedSession,
                            build,
                            outputPath: outputPath,
                            outputPathUsesAutomaticName: outputPathUsesAutomaticName,
                            outputBundle: outputBundle,
                            allowedScriptHashes: scripts?.AllowedScriptHashes,
                            userScriptSettingsRevision: scripts?.ExpectedRevision,
                            skippedScripts: scripts?.SkippedScripts)
                        {
                            FooterIntent = build ? _stateBindings.OutputDelivery.VendorOptions.FooterIntent : null,
                            ConfirmScriptOutputLengthAsync = _stateBindings.OutputDelivery.ConfirmScriptOutputLengthAsync,
                        },
                        progress,
                        cancellationToken)
                    .ConfigureAwait(false);

                if (result.AcceptedGeneralMappingDraft is { } accepted &&
                    ReferenceEquals(draft, _generalMergeDraft) &&
                    context.IsPublicationCurrent)
                {
                    _generalMergeDraft = new GeneralMergeDraftState(
                        draft.OutputInitializer,
                        accepted);
                }
                return result;
            },
            (action, errorMessage) => Reports.LoadRunErrorReport(
                action,
                outputFileName,
                icId,
                number,
                errorMessage,
                slotPaths,
                compositionKind: "Merge",
                modeId: ExperienceIds.GeneralMerge,
                experienceId: ExperienceIds.GeneralMerge));
    }

    private async Task RunAbMergeAsync(
        bool build,
        string? outputPath,
        string? aFlashCodeOutputPath,
        bool outputPathUsesAutomaticName,
        bool aFlashCodeOutputPathUsesAutomaticName,
        CompositionOutputBundleIntent? outputBundle = null)
    {
        CompositionRunContext context = CaptureRunContext(AbCodeMergeMode, build);
        ActiveSessionSnapshot session = context.AcceptedSession ??
            throw new InvalidOperationException("AB Merge requires one accepted authoring session.");
        string icId = context.Ic;
        string number = context.Number;
        IReadOnlyDictionary<string, string> slotPaths = CreateAbMergeSlotPaths();
        string profileId = session.ExactCapability?.CompiledComposition.V2Details.ProfileId ??
            throw new InvalidOperationException("AB Merge requires one accepted exact profile.");
        CapabilityActionReadinessSnapshot? readiness = await _compositionServices.AbMergeAuthoring
            .GetActionReadinessAsync(session, CancellationToken.None);
        if (!IsAcceptedMergeSessionCurrent(context))
        {
            return;
        }
        _abMergeActionReadiness = readiness;
        _abMergeReadinessSession = session;
        RefreshCommandState();
        CapabilityActionAvailability? action = build ? readiness?.Build : readiness?.Preview;
        if (action?.IsAvailable != true)
        {
            CapabilityActionBlocker? blocker = action?.PrimaryBlocker;
            _stateBindings.PublishRunResult(context.Owner, new UiRunResultViewModel(
                build ? "Build blocked" : "Preview blocked",
                blocker?.Message ?? "The accepted AB Merge action is unavailable.", "No output", succeeded: false));
            return;
        }
        var request = new AcceptedCompositionExecutionRequest(
            session,
            build,
            outputPath: outputPath,
            additionalDeliveryOutputPath: aFlashCodeOutputPath,
            outputPathUsesAutomaticName: outputPathUsesAutomaticName,
            additionalDeliveryOutputPathUsesAutomaticName: aFlashCodeOutputPathUsesAutomaticName,
            actionReadiness: readiness,
            outputBundle: outputBundle)
        {
            FooterIntent = build ? _stateBindings.OutputDelivery.VendorOptions.EffectiveFooter : null,
        };
        await RunCompositionAsync(
            context,
            build,
            (progress, cancellationToken) => _compositionServices.Execution.ExecuteAsync(
                request,
                progress,
                cancellationToken),
            (action, errorMessage) => Reports.LoadRunErrorReport(
                action,
                profileId,
                icId,
                number,
                errorMessage,
                slotPaths,
                compositionKind: "Merge",
                modeId: ExperienceIds.AbMerge,
                experienceId: ExperienceIds.AbMerge));
    }

    private Dictionary<string, string> CreateStandardMergeSlotPaths()
    {
        Dictionary<string, string> paths = new(StringComparer.Ordinal);
        FirmwareSlotPathProjection.Add(paths, CompositionAddressSpaceIds.DpInput, MergeDpSlot);
        FirmwareSlotPathProjection.Add(paths, CompositionAddressSpaceIds.TpInput, MergeTpSlot);
        FirmwareSlotPathProjection.Add(paths, CompositionAddressSpaceIds.LdcInput, MergeLdcSlot);
        return paths;
    }

    private Dictionary<string, string> CreateAbMergeSlotPaths()
    {
        return MergeSlots
            .Where(static slot => slot.HasFile)
            .ToDictionary(
                slot => AbMergeAddressSpaceBySlotId[slot.SlotId],
                slot => slot.FilePath!,
                StringComparer.Ordinal);
    }

    private Dictionary<string, string> CreateGeneralMergeSlotPaths()
    {
        Dictionary<string, string> paths = new(StringComparer.Ordinal);
        foreach (GeneralMergeMappingViewModel mapping in GeneralMergeMappings)
        {
            if (!string.IsNullOrWhiteSpace(mapping.FilePath))
            {
                paths[mapping.MappingId] = mapping.FilePath;
            }
        }

        return paths;
    }

}
