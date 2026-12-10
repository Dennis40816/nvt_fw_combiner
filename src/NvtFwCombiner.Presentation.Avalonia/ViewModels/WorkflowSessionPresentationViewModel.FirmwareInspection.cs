using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class WorkflowSessionPresentationViewModel
{
    internal WindowPublicationLease? WindowPublication { get; set; }

    /// <summary>Selects a slot file, then projects all affected firmware facts outside the UI dispatcher.</summary>
    public Task SetSlotFileAsync(
        string slotId,
        string path,
        CancellationToken cancellationToken = default)
    {
        return SetSlotFileCoreAsync(slotId, path, pickerSelection: null, cancellationToken);
    }

    private async Task SetSlotFileCoreAsync(
        string slotId,
        string path,
        WorkflowPickerSelectionLease? pickerSelection,
        CancellationToken cancellationToken)
    {
        if (!IsWorkflowLoaded)
        {
            EnsureWorkflowLoaded();
            RefreshContextState();
        }
        if (ActiveInspectionContext is not { } context)
        {
            return;
        }

        object? target = FindPickerSelectionTarget(context, slotId);
        var mapping = target as GeneralMappingRowViewModel;
        if (pickerSelection is not null &&
            (target is null || !TryAcceptPickerSelection(pickerSelection, context, target)))
        {
            return;
        }
        if (pickerSelection is null && target is not null)
        {
            _ = TryAcceptPickerSelection(null, context, target);
        }

        string contextIc = GetWorkflowPageIc(context.Owner);
        if (!IsPublishedWorkflowAuthorable(contextIc, context.Mode))
        {
            InvalidateFirmwareInspection(
                context.Owner,
                clearBaseProjection: context.IsReplace,
                clearSlotProjections: true);
            return;
        }
        if (mapping is not null)
        {
            if (!mapping.CanSelectFile)
            {
                return;
            }

            bool rebindCurrentPath = StringComparer.Ordinal.Equals(mapping.FilePath, path);
            mapping.FilePath = path;
            if (rebindCurrentPath)
            {
                mapping.InvalidateFileInspection();
                switch (mapping)
                {
                    case GeneralMergeMappingViewModel:
                        _merge.RefreshMergeMemoryMapState();
                        break;
                    case GeneralReplaceMappingViewModel:
                        _replace.RefreshReplaceMemoryMapState();
                        break;
                    default:
                        throw new InvalidOperationException("Unknown General mapping row.");
                }
            }
            Task preparation = mapping switch
            {
                GeneralMergeMappingViewModel => _merge.InspectionLifecycles[ExperienceIds.GeneralMerge].ActiveTask,
                GeneralReplaceMappingViewModel => _replace.InspectionLifecycles[ExperienceIds.GeneralReplace].ActiveTask,
                _ => throw new InvalidOperationException("Unknown General mapping row."),
            };
            await preparation.WaitAsync(cancellationToken);
            RecordInputSelected(context, mapping.MappingId);
            return;
        }

        if (context.IsAbMerge && _merge.MirrorsAbTpSelection(slotId))
        {
            await SetAbSameTpFileAsync(path, cancellationToken);
            return;
        }

        if (context.IsAbMerge && _merge.BlocksIndependentAbTpSelection(slotId))
        {
            return;
        }

        FirmwareSlotViewModel? slot = SelectSlotFile(context, slotId, path);
        if (slot is null)
        {
            return;
        }

        if (context.IsReplace)
        {
            await RefreshSelectedReplaceFirmwareInspectionsAsync(slot.SlotId, cancellationToken);
            RecordInputSelected(context, slot.SlotId);
            return;
        }

        if ((context.IsStandardMerge && _merge.IsStandardMergeSlot(slot)) ||
            (context.IsAbMerge && AbMergeAddressSpaceBySlotId.ContainsKey(slot.SlotId)))
        {
            await RefreshSelectedMergeFirmwareInspectionsAsync(slot.SlotId, cancellationToken);
            RecordInputSelected(context, slot.SlotId);
            return;
        }

        List<FirmwareInspectionItemRequest> items =
        [
            CreateFirmwareInspectionItem(
                context,
                slot,
                FirmwareInspectionProjection.SupportsFacts(slot),
                promptForMismatch: true,
                applyVerifiedContext: slot.SlotKind is FirmwareSlotKind.Tp or FirmwareSlotKind.Base),
        ];
        if (slot.SlotId == CompositionSlotIds.MergeTp && MergeDpSlot.HasFile)
        {
            items.Add(CreateFirmwareInspectionItem(
                context,
                MergeDpSlot,
                publishFacts: true,
                promptForMismatch: false,
                applyVerifiedContext: false,
                slot.FilePath));
        }
        await RunFirmwareInspectionAsync(context, items, cancellationToken);
        RecordInputSelected(context, slot.SlotId);
    }

    internal Task SetSlotFileFromPickerAsync(
        WorkflowPickerSelectionLease lease,
        string path,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lease);
        return SetSlotFileCoreAsync(lease.SlotId, path, lease, cancellationToken);
    }

    private void RecordInputSelected(WorkflowInspectionContext context, string slotId)
    {
        _recordActivity(new SystemActivityDraft(
            SystemActivityCodes.InputSelected,
            SystemActivityImportance.Debug,
            SystemActivityCategory.Input,
            SystemActivitySeverity.Information,
            slotId,
            context.Mode));
    }

    private IEnumerable<FirmwareSlotViewModel> InspectionSlots(WorkflowInspectionContext context)
    {
        return context switch
        {
            { IsStandardMerge: true } or { IsAbMerge: true } => MergeSlots,
            { IsCtrlRamReplace: true } =>
                ReplaceSlots.Append(ReplaceBaseSlot).Distinct(),
            { IsGeneralMerge: true } => [],
            { IsGeneralReplace: true } => [ReplaceBaseSlot],
            _ => [],
        };
    }

    private IEnumerable<FirmwareSlotViewModel> AllInspectionSlots(WorkflowInspectionOwner owner)
    {
        return owner == WorkflowInspectionOwner.Merge
            ? _merge.StandardMergeSlots.Concat(AbMergeSlots).Distinct()
            : ReplaceSlots.Append(ReplaceBaseSlot).Distinct();
    }

    private FirmwareSlotViewModel? FindInspectionSlot(
        WorkflowInspectionContext context,
        string slotId)
    {
        return InspectionSlots(context).FirstOrDefault(slot => StringComparer.Ordinal.Equals(slot.SlotId, slotId));
    }

    private FirmwareInspectionItemRequest CreateFirmwareInspectionItem(
        WorkflowInspectionContext context,
        FirmwareSlotViewModel slot,
        bool publishFacts,
        bool promptForMismatch,
        bool applyVerifiedContext,
        string? tpPath = null)
    {
        return new FirmwareInspectionItemRequest(
            slot.SlotId, slot.SlotKind, slot.FilePath!,
            slot.SlotId == CompositionSlotIds.MergeDp ? tpPath ?? MergeTpSlot.FilePath : null,
            slot.SlotId == CompositionSlotIds.ReplaceBase && context.IsCtrlRamReplace
                ? new CtrlRamInspectionRequest(SelectedNumber)
                : null,
            publishFacts,
            promptForMismatch,
            applyVerifiedContext && IsNumberSelectorVisible,
            context.IsAbMerge ? AbMergeAddressSpaceBySlotId.GetValueOrDefault(slot.SlotId) : null,
            context.IsAbMerge ? _merge.GetSelectedAbMergeTopologyToken() : null,
            context.IsStandardMerge && _merge.IsStandardMergeSlot(slot) ? slot.AddressSpaceId : null,
            // A CtrlRAM input is checked against the Base; without one only the file is read.
            context.IsCtrlRamReplace && ReplaceBaseSlot.HasFile &&
                (ReferenceEquals(slot, ReplaceBaseSlot) ||
                    slot.ReplaceInputRole == ReplaceInputRole.CtrlRam)
                ? ReferenceEquals(slot, ReplaceBaseSlot)
                    ? CompositionAddressSpaceIds.ReferenceBase
                    : slot.AddressSpaceId
                : null);
    }

    private Task RunFirmwareInspectionAsync(
        WorkflowInspectionContext context,
        IReadOnlyList<FirmwareInspectionItemRequest> items,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return Task.CompletedTask;
        }

        WorkflowInspectionLifecycle lifecycle = context.IsMerge
            ? _merge.InspectionLifecycles[context.Mode]
            : _replace.InspectionLifecycles[context.Mode];
        AuthoringRevision authoringRevision = items.Any(static item => item.StandardMergeAddressSpaceId is not null)
            ? _merge.StandardMergeAuthoringRevision
            : items.Any(static item => item.AbMergeAddressSpaceId is not null)
                ? _merge.AbMergeAuthoringRevision
                : items.Any(static item => item.CtrlRamReplaceAddressSpaceId is not null)
                    ? _replace.ReplaceInputAuthoringRevision
                    : new AuthoringRevision(1);
        bool batchAdopted = false;
        string icId = SelectedIc;
        string number = SelectedNumber;
        AbMergeDpMode abDpMode = _merge.UseDummyDpForAbMerge ? AbMergeDpMode.Dummy : AbMergeDpMode.Normal;
        CtrlRamAuthoringDraftState? ctrlRamDraft = _replace.CurrentCtrlRamDraft;
        items = [.. items.Select(item => item.CtrlRamRequest is null ? item : item with
        {
            CtrlRamRequest = new CtrlRamInspectionRequest(number, ctrlRamDraft),
        })];
        return lifecycle.StartAsync(
            Text,
            async (progress, isCurrent, cancellationToken) =>
            {
                if (batchAdopted)
                {
                    items = AttachMergeInspectionLeases(context, items);
                    authoringRevision = context.IsStandardMerge ? _merge.StandardMergeAuthoringRevision
                        : context.IsAbMerge ? _merge.AbMergeAuthoringRevision
                        : authoringRevision;
                }
                if (context.IsCtrlRamReplace)
                {
                    authoringRevision = _replace.ReplaceInputAuthoringRevision;
                }
                var request = new FirmwareInspectionBatchRequest(authoringRevision, icId, number, context, items);
                foreach (FirmwareInspectionItemRequest item in items.Where(static item =>
                             item.AbMergeAddressSpaceId is not null ||
                             item.CtrlRamReplaceAddressSpaceId is not null ||
                             item.StandardMergeAddressSpaceId is not null))
                {
                    FindInspectionSlot(context, item.SlotId)?
                        .SetInputInspectionPending(Text.FirmwareInspectionLoadingStatus);
                }
                try
                {
                    await Task.Yield();
                    cancellationToken.ThrowIfCancellationRequested();
                    FirmwareInspectionSnapshotInput[] inputs =
                    [
                        .. request.Items.Select(item => new FirmwareInspectionSnapshotInput(
                            item.SlotId,
                            item.Path,
                            item.TpPath,
                            item.CtrlRamRequest,
                            item.AbMergeAddressSpaceId,
                            item.AbMergeTopologyToken,
                            request.AuthoringRevision.Value,
                            item.StandardMergeAddressSpaceId,
                            item.CtrlRamReplaceAddressSpaceId,
                            item.InspectionLease?.ExactCapability, abDpMode)),
                    ];
                    FirmwareInspectionBatchResult result = await _compositionServices.FirmwareInspection
                        .InspectFirmwareBatchAsync(
                            request.IcId, inputs, cancellationToken, progress);
                    cancellationToken.ThrowIfCancellationRequested();
                    if (WindowPublication is not null &&
                        !await WindowPublication.WaitToPublishAsync(isCurrent, cancellationToken))
                    {
                        throw new OperationCanceledException(cancellationToken);
                    }
                    if (result.InspectionsById.Count != request.Items.Count ||
                        request.Items.Any(item => !result.InspectionsById.ContainsKey(item.SlotId)))
                    {
                        throw new InvalidDataException("Firmware inspection returned an incomplete or unexpected result set.");
                    }
                    bool sourceFailed = result.FileStamps.Values.Any(static stamp => stamp is null);
                    if (isCurrent() && FirmwareInspectionProjection.IsCurrent(
                            request, result,
                            SelectedIc, SelectedNumber, InspectionContext(request.Context.Owner),
                            slotId => FindInspectionSlot(request.Context, slotId),
                            MergeTpSlot.FilePath))
                    {
                        // Adopt a partly unreadable batch only when every unreadable file carries its own typed error.
                        if (sourceFailed && request.Items.Any(item =>
                                result.FileStamps.GetValueOrDefault(item.Path) is null &&
                                result.InspectionsById[item.SlotId].InputSlotStatus is not { IsTerminal: true, BlocksBuild: true }))
                        {
                            return new(false, "input.artifact.read-failed");
                        }
                        batchAdopted = ApplyFirmwareInspectionBatch(request, result);
                        if (!batchAdopted)
                        {
                            return new(false, sourceFailed ? "input.artifact.read-failed" : "input.inspection.result-unavailable");
                        }
                        if (request.Items.Any(static item =>
                                item.CtrlRamReplaceAddressSpaceId is not null))
                        {
                            await _replace.RefreshCtrlRamActionReadinessAsync(
                                cancellationToken);
                        }
                        if (request.Items.Any(static item =>
                                item.AbMergeAddressSpaceId is not null))
                        {
                            await _merge.RefreshAbMergeActionReadinessAsync(
                                cancellationToken);
                        }
                        return FirmwareInspectionProjection.ResolveAdoptedBatchResult(
                            request, result, slotId => FindInspectionSlot(request.Context, slotId));
                    }
                    else if (isCurrent() && !result.IsContentStable &&
                        FirmwareInspectionProjection.ApplyStaleInputInspection(
                            InspectionSlots(request.Context),
                            request,
                            result,
                            Text))
                    {
                        _stateBindings.RefreshCommandState();
                        return new(false, "input.artifact.changed-during-inspection");
                    }
                    throw new OperationCanceledException(cancellationToken);
                }
                finally
                {
                    if (isCurrent() && (WindowPublication?.CanPublish ?? true))
                    {
                        foreach (FirmwareInspectionItemRequest item in items)
                        {
                            if (FindInspectionSlot(context, item.SlotId) is
                                { IsInputInspectionPending: true } pending)
                            {
                                pending.SetInputInspection(
                                    FirmwareInputInspectionSeverity.Blocking,
                                    Text.FirmwareInspectionFailedTitle, availabilityIssue: Application.MemoryLayout.MemoryInputAvailabilityIssue.InspectionFailed);
                            }
                        }
                        // Rejected content keeps its Blocked notice; only a pending, failed or outdated inspection withdraws.
                        FirmwareInspectionItemRequest[] rejected = [.. items.Where(item => FirmwareInspectionProjection.RequiresLayoutWithdrawal(FindInspectionSlot(context, item.SlotId)))];
                        if (context.IsCtrlRamReplace && rejected.Length > 0)
                        {
                            Func<bool> stillRejected = FirmwareInspectionProjection.CreateWithdrawalCheck(rejected, slotId => FindInspectionSlot(context, slotId), () => _replace.ReplaceInputAuthoringRevision);
                            _replace.OutputLayout.WithdrawWhile("ctrlram", () => InspectionContext(context.Owner) != context ? null : stillRejected(), Text);
                        }
                        NotifySlotFileOutputNames();
                        _stateBindings.RefreshCommandState();
                    }
                }
            },
            cancellationToken);
    }

    private bool ApplyFirmwareInspectionBatch(
        FirmwareInspectionBatchRequest request,
        FirmwareInspectionBatchResult result)
    {
        if (result.InspectionsById.Values.Any(inspection => inspection.CtrlRamBaseInspection is { } baseInspection &&
                !_compositionServices.CtrlRamAuthoring.IsCurrentBaseInspection(baseInspection)))
        {
            return false;
        }
        bool standardMergeAccepted =
            !request.Items.Any(static item => item.StandardMergeAddressSpaceId is not null) ||
            _merge.TryCompleteStandardMergeInputBatch(
                request.Items,
                result.InspectionsById);
        bool abMergeAccepted =
            !request.Items.Any(static item => item.AbMergeAddressSpaceId is not null) ||
            _merge.TryCompleteAbMergeInputBatch(
                request.Items,
                result.InspectionsById);
        bool replaceAccepted = _replace.TryCompleteReplaceInputBatch(
            request.Items,
            result.InspectionsById);
        FirmwareInspectionItemRequest ctrlRamBase = request.Items.FirstOrDefault(static item =>
            item.SlotId == CompositionSlotIds.ReplaceBase &&
            item.CtrlRamReplaceAddressSpaceId == CompositionAddressSpaceIds.ReferenceBase);
        if (ctrlRamBase.SlotId == CompositionSlotIds.ReplaceBase)
        {
            ApplyCtrlRamDisplayFromInspection(result.InspectionsById[ctrlRamBase.SlotId], prepareOnly: true);
        }
        foreach (FirmwareInspectionItemRequest item in request.Items)
        {
            FirmwareInspectionSnapshot inspection = result.InspectionsById[item.SlotId];
            if (FindInspectionSlot(request.Context, item.SlotId) is not { } slot)
            {
                continue;
            }

            slot.SetCurrentInspectionProjection(inspection);

            if ((inspection.AbMergeFacts is not null || item.PublishFacts) && FirmwareInspectionProjection.SupportsFacts(slot, inspection))
            {
                FirmwareInspectionProjection.ApplyFirmwareFacts(
                    slot,
                    inspection,
                    Text,
                    _expandInputDetailsByDefault());
            }
            else if (inspection.InputSlotStatus is { BlocksBuild: true, FileStamp: null })
            {
                slot.SetFirmwareFacts([]); // An unreadable file keeps no facts from its earlier read.
            }

            if (inspection.AuthoringCompilationIssues.Count > 0)
            {
                FirmwareInspectionProjection.ApplyAuthoringIssues(
                    slot,
                    inspection.AuthoringCompilationIssues, Text);
            }
            else if (inspection.InputSlotStatus is { } inputSlotStatus)
            {
                if ((item.StandardMergeAddressSpaceId is not null &&
                        !standardMergeAccepted) ||
                    (item.AbMergeAddressSpaceId is not null &&
                        !abMergeAccepted) ||
                    (item.CtrlRamReplaceAddressSpaceId is not null &&
                        !replaceAccepted && !inputSlotStatus.BlocksBuild))
                {
                    slot.SetInputInspection(
                        FirmwareInputInspectionSeverity.Blocking,
                        Text.FirmwareInspectionStaleFileStatus, availabilityIssue: Application.MemoryLayout.MemoryInputAvailabilityIssue.ContentChanged);
                }
                else
                {
                    FirmwareInspectionProjection.ApplyInputSlotInspection(slot, inputSlotStatus, Text);
                }
            }
            else if (inspection.CtrlRamBaseDiscoveryReadiness ==
                CtrlRamBaseDiscoveryReadiness.Inspected)
            {
                slot.SetBaseDiscoveryInspected(Text.CtrlRamBaseInspectedDetail);
            }

            if (item.PromptForMismatch)
            {
                if (ReconcileFirmwareIcMismatch(request.Context, slot, inspection))
                {
                    return standardMergeAccepted && abMergeAccepted && replaceAccepted;
                }
            }

            if (item.ApplyVerifiedContext && !IsFirmwareIcMismatchModalOpen)
            {
                PromptForFirmwareNumberMismatch(slot, inspection.ContextSuggestion);
            }

        }

        if (request.Context.IsMerge)
        {
            _merge.RefreshMergeMemoryMapState();
        }

        if (request.Items.Any(static item => item.StandardMergeAddressSpaceId is not null))
        {
            _merge.RefreshStandardMergeAuthoringState();
        }

        if (request.Items.Any(static item => item.AbMergeAddressSpaceId is not null))
        {
            _merge.RefreshAbMergeAuthoringState();
        }

        if (request.Context.IsReplace)
        {
            if (request.Context.IsCtrlRamReplace && replaceAccepted) { _replace.OutputLayout.AcceptInputs("ctrlram"); }
            _replace.CompleteReplaceInputInspectionDisplay();
        }

        _stateBindings.RefreshCommandState();
        return standardMergeAccepted && abMergeAccepted && replaceAccepted;
    }

    internal void ApplyCtrlRamDisplayFromInspection(FirmwareInspectionSnapshot inspection, bool prepareOnly = false)
    {
        _replace.PrepareCtrlRamInspectionDisplay(FirmwareInspectionProjection.ResolveCtrlRamDisplay(
            _compositionServices.FirmwareInspection,
            inspection,
            SelectedIc,
            SelectedNumber), prepareMemory: !prepareOnly);
        if (!prepareOnly) { _replace.PublishAcceptedModeContext(); }
    }

    private Task RefreshSelectedFirmwareInspectionsAsync(
        WorkflowInspectionContext context,
        IEnumerable<FirmwareSlotViewModel> candidateSlots,
        string? applyVerifiedContextSlotId,
        CancellationToken cancellationToken)
    {
        var slots = candidateSlots
            .Where(static slot => slot.HasFile)
            .DistinctBy(static slot => slot.SlotId, StringComparer.Ordinal)
            .ToDictionary(static slot => slot.SlotId, StringComparer.Ordinal);
        IReadOnlyList<FirmwareInspectionItemRequest> items =
        [
            .. slots.Values.Select(slot =>
            {
                bool applyVerified = string.Equals(
                    slot.SlotId,
                    applyVerifiedContextSlotId,
                    StringComparison.Ordinal);
                return CreateFirmwareInspectionItem(
                    context,
                    slot,
                    FirmwareInspectionProjection.SupportsFacts(slot),
                    applyVerified,
                    applyVerified && slot.SlotKind is FirmwareSlotKind.Tp or FirmwareSlotKind.Base);
            }),
        ];
        items = AttachMergeInspectionLeases(context, items);
        if (context.IsReplace)
        {
            _replace.BeginReplaceInputInspection(items);
        }
        foreach (FirmwareInspectionItemRequest item in items)
        {
            FindInspectionSlot(context, item.SlotId)?.ClearCurrentInspectionProjection();
        }

        NotifySlotFileOutputNames();
        if (context.IsMerge && items.Any(item => item.SlotId == CompositionSlotIds.MergeDp ||
                (context.IsAbMerge && item.AbMergeAddressSpaceId is not null)))
        {
            _merge.RefreshMergeMemoryMapState();
        }

        return RunFirmwareInspectionAsync(context, items, cancellationToken);
    }

    private IReadOnlyList<FirmwareInspectionItemRequest> AttachMergeInspectionLeases(
        WorkflowInspectionContext context,
        IReadOnlyList<FirmwareInspectionItemRequest> items)
    {
        if (!context.IsAbMerge && !context.IsStandardMerge)
        {
            return items;
        }

        FirmwareSlotViewModel[] slots =
        [
            .. items
                .Where(static item => item.AbMergeAddressSpaceId is not null || item.StandardMergeAddressSpaceId is not null)
                .Select(item => FindInspectionSlot(context, item.SlotId))
                .OfType<FirmwareSlotViewModel>(),
        ];
        if (slots.Length == 0)
        {
            return items;
        }

        IReadOnlyDictionary<string, AuthoringSlotInspectionLease> leases =
            context.IsStandardMerge
                ? _merge.BeginStandardMergeSlotInspections(slots)
                : _merge.BeginAbMergeSlotInspections(slots);
        return
        [
            .. items.Where(item => item.StandardMergeAddressSpaceId is null || leases.ContainsKey(item.StandardMergeAddressSpaceId))
                .Select(item => leases.TryGetValue(item.StandardMergeAddressSpaceId ?? item.SlotId, out AuthoringSlotInspectionLease? lease)
                    ? item with { InspectionLease = lease }
                    : item),
        ];
    }

    internal void RefreshCtrlRamDisplayFromInspection()
    {
        if (ActiveInspectionContext is not { IsCtrlRamReplace: true } context ||
            !ReplaceBaseSlot.HasFile)
        {
            return;
        }

        if (ReplaceBaseSlot.CurrentInspectionProjection is { } inspection)
        {
            ApplyCtrlRamDisplayFromInspection(inspection);
            _stateBindings.RefreshCommandState();
            return;
        }

        IReadOnlyList<FirmwareInspectionItemRequest> items =
        [
            CreateFirmwareInspectionItem(
                context,
                ReplaceBaseSlot,
                publishFacts: false,
                promptForMismatch: false,
                applyVerifiedContext: false),
        ];
        _ = RunFirmwareInspectionAsync(context, items, CancellationToken.None);
    }

    internal void InvalidateFirmwareInspection(
        WorkflowInspectionOwner? owner = null,
        bool clearBaseProjection = false,
        bool clearSlotProjections = false)
    {
        if (owner is null or WorkflowInspectionOwner.Merge)
        {
            _merge.InvalidateAuthoringSessions(inspectionOnly: true);
        }
        if (owner is null or WorkflowInspectionOwner.Replace)
        {
            _replace.InspectionLifecycles.ForEach(static lifecycle => lifecycle.Invalidate());
        }

        if (owner != WorkflowInspectionOwner.Merge && clearBaseProjection)
        {
            ReplaceBaseSlot.ClearCurrentInspectionProjection();
        }

        if (clearSlotProjections)
        {
            IEnumerable<FirmwareSlotViewModel> slots = owner is { } pageOwner
                ? AllInspectionSlots(pageOwner)
                : AllInspectionSlots(WorkflowInspectionOwner.Merge)
                    .Concat(AllInspectionSlots(WorkflowInspectionOwner.Replace));
            foreach (FirmwareSlotViewModel slot in slots)
            {
                slot.ClearCurrentInspectionProjection();
                slot.ClearInputInspection();
            }
        }
    }

}
