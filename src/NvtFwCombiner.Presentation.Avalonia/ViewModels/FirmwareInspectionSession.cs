using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal static class FirmwareInspectionProjection
{
    internal static bool IsInputInspectionOnly(ActiveSessionSnapshot? session)
    {
        return session?.ExactCapability?.CompiledComposition.Eligibility == CompiledCompositionEligibility.InputInspectionOnly;
    }

    internal static WorkflowInspectionOperationResult ResolveAdoptedBatchResult(
        FirmwareInspectionBatchRequest request,
        FirmwareInspectionBatchResult result,
        Func<string, FirmwareSlotViewModel?> findSlot)
    {
        bool sourceFailed = result.FileStamps.Values.Any(static stamp => stamp is null);
        AuthoringInputSlotStatus? blocked = request.Context.IsCtrlRamReplace
            ? result.InspectionsById.Values
                .Select(static inspection => inspection.InputSlotStatus)
                .FirstOrDefault(static status => status?.BlocksBuild == true)
            : null;
        if (!sourceFailed && blocked is null)
        {
            return new(true);
        }

        bool shownOnInputs = request.Items
            .Where(item => sourceFailed
                ? result.FileStamps.GetValueOrDefault(item.Path) is null
                : result.InspectionsById[item.SlotId].InputSlotStatus?.BlocksBuild == true)
            .All(item => findSlot(item.SlotId)?.IsSemanticStateError == true);
        return new(false, sourceFailed ? "input.artifact.read-failed" : blocked!.InspectionIssueCode,
            ShownOnInputs: shownOnInputs);
    }

    internal static bool RequiresLayoutWithdrawal(FirmwareSlotViewModel? slot)
    {
        return slot is { IsInputUnread: true } || slot?.CurrentInspectionProjection?.InputSlotStatus?.InspectionIssueCode ==
            InputArtifactInspectionIssueCodes.SourceUnreadable;
    }

    internal static Func<bool> CreateWithdrawalCheck(
        FirmwareInspectionItemRequest[] rejected,
        Func<string, FirmwareSlotViewModel?> findSlot,
        Func<AuthoringRevision> inputRevision)
    {
        // Rebuilt slots lose the typed status, so an unreadable path stays withdrawn until the inputs change.
        HashSet<string> typed = [.. rejected.Where(item => findSlot(item.SlotId) is { IsInputUnread: false }).Select(static item => item.SlotId)];
        AuthoringRevision withdrawnAt = inputRevision();
        return () => rejected.Any(item => findSlot(item.SlotId) is { } slot && slot.FilePath == item.Path &&
            (slot.IsInputUnread || (typed.Contains(item.SlotId) && inputRevision() == withdrawnAt)));
    }

    internal static bool SupportsFacts(FirmwareSlotViewModel slot, FirmwareInspectionSnapshot? inspection = null)
    {
        return (slot.SlotKind is FirmwareSlotKind.Base or FirmwareSlotKind.Dp or FirmwareSlotKind.Tp) && inspection?.InputSlotStatus is not { BlocksBuild: true, FileStamp: null };
    }

    internal static bool IsCurrent(
        FirmwareInspectionBatchRequest request,
        FirmwareInspectionBatchResult result,
        string selectedIc,
        string selectedNumber,
        WorkflowInspectionContext currentContext,
        Func<string, FirmwareSlotViewModel?> findSlot,
        string? currentTpPath)
    {
        return result.IsContentStable &&
            string.Equals(request.IcId, selectedIc, StringComparison.Ordinal) &&
            string.Equals(request.Number, selectedNumber, StringComparison.Ordinal) &&
            request.Context == currentContext &&
            request.Items.All(item =>
                findSlot(item.SlotId) is { } slot &&
                string.Equals(slot.FilePath, item.Path, StringComparison.Ordinal) &&
                (item.TpPath is null || string.Equals(currentTpPath, item.TpPath, StringComparison.Ordinal)));
    }

    internal static CtrlRamInspectionDisplay ResolveCtrlRamDisplay(
        IFirmwareInspection firmwareInspection,
        FirmwareInspectionSnapshot inspection,
        string icId,
        string number)
    {
        ArgumentNullException.ThrowIfNull(firmwareInspection);
        return inspection.CtrlRamDisplay is { } inspectedDisplay &&
            string.Equals(inspectedDisplay.NumberToken, number, StringComparison.Ordinal)
                ? inspectedDisplay
                : firmwareInspection.ProjectCtrlRamInspectionDisplay(
                    icId,
                    number,
                    inspection.FirmwareConfig);
    }

    internal static void ApplyFirmwareFacts(
        FirmwareSlotViewModel slot,
        FirmwareInspectionSnapshot inspection,
        ShellTextResources text,
        bool expandAdditionalByDefault = false)
    {
        slot.SetFirmwareFacts(GetFirmwareFacts(slot, inspection, text), expandAdditionalByDefault);
    }

    internal static IReadOnlyList<FirmwareSlotFactViewModel> GetFirmwareFacts(
        FirmwareSlotViewModel slot,
        FirmwareInspectionSnapshot inspection,
        ShellTextResources text)
    {
        return !SupportsFacts(slot, inspection) ? []
            : slot.SlotKind == FirmwareSlotKind.Base
                ? UiCompositionRunner.GetFirmwareSlotFacts(inspection, includeBaseFacts: true, text: text)
            : inspection.AbMergeFacts is not null
                ? GetAbInputFacts(slot.SlotKind, inspection, text)
            : slot.SlotKind == FirmwareSlotKind.Dp
                ? UiCompositionRunner.GetDpFirmwareSlotFacts(inspection, text)
            : UiCompositionRunner.GetFirmwareSlotFacts(inspection, text: text);
    }

    private static List<FirmwareSlotFactViewModel> GetAbInputFacts(
        FirmwareSlotKind slotKind,
        FirmwareInspectionSnapshot inspection,
        ShellTextResources text)
    {
        AbMergeInputFacts abInput = inspection.AbMergeFacts ??
            throw new ArgumentException("AB firmware facts require AB input facts.", nameof(inspection));
        List<FirmwareSlotFactViewModel> facts = [];
        foreach (CompiledInputVersionObservation version in abInput.Versions)
        {
            bool isDp = version.Kind is CompiledInputVersionKind.DpA or CompiledInputVersionKind.DpB;
            string bankLabel = ShellTextResources.GetAbVersionLabel(version.Kind);
            string value = !version.IsKnown
                ? text.FirmwareSlotUnknownValueLabel
                : isDp
                    ? DpVersionMetadata.FormatDisplayValue(
                        FormattableString.Invariant($"{version.Major:X2}{version.Minor:X2}"))
                    : FormattableString.Invariant($"T{version.Major:X2}-{version.Minor:X2}");
            facts.Add(new FirmwareSlotFactViewModel(
                isDp ? $"{bankLabel} Version" : bankLabel,
                value,
                !version.IsKnown ? FirmwareSlotFactState.Unknown : FirmwareSlotFactState.Ordinary,
                !version.IsKnown ? text.FirmwareSlotUnknownValueLabel : null,
                !version.IsKnown ? text.FirmwareSlotUnknownFactDetail : null,
                FirmwareSlotFactPriority.Primary));
            if (isDp && version.IsKnown)
            {
                facts.Add(new FirmwareSlotFactViewModel(
                    $"{bankLabel} Jira Index",
                    JiraIndexDisplay.Format(version.TrackerId),
                    priority: FirmwareSlotFactPriority.Primary));
            }
        }

        // AB owns the bank-specific version label. The remaining facts come from
        // existing typed projections, never from reading bytes or matching Config here.
        if (slotKind == FirmwareSlotKind.Tp)
        {
            facts.AddRange(UiCompositionRunner.GetFirmwareSlotFacts(inspection, text: text, includeTpVersion: false));
            if (abInput.EventBufferFormat is { } format)
            {
                facts.Add(UiCompositionRunner.CreateEventBufferFact(format.RawByte, text,
                    fallbackDisplayName: format.DisplayName));
            }
            else if (inspection.AbCommonEventBufferFormatVersion is { } commonRaw)
            {
                facts.Add(UiCompositionRunner.CreateEventBufferFact(commonRaw, text));
            }
            if (abInput.TpSvn is { } tpSvn)
            {
                // Decision 40: each AB TP input labels its own stamp with the input bank.
                facts.Add(UiCompositionRunner.CreateTpSvnFact(tpSvn, text,
                    $"TP SVN ({(abInput.AddressSpaceId == CompositionAddressSpaceIds.TpAInput ? "A" : "B")})"));
            }
        }
        return facts;
    }

    /// <summary>Applies a status the authoring session now shows and keeps it as the slot's projection for later relocalization.
    /// Issues the slot owns already block it with their own text, so the status only covers slots without them.</summary>
    internal static void ApplyShownInputSlotStatus(FirmwareSlotViewModel slot, AuthoringInputSlotStatus status, ShellTextResources text)
    {
        if (slot.InputAuthoringIssues.Count > 0) { return; }
        if (slot.CurrentInspectionProjection is { } shown) { slot.SetCurrentInspectionProjection(shown with { InputSlotStatus = status }); }
        ApplyInputSlotInspection(slot, status, text);
    }

    /// <summary>Rewrites the readiness text of a status whose inspection text pair issues own, without changing its state.</summary>
    internal static void RelocalizeSelectionReadiness(FirmwareSlotViewModel slot, AuthoringInputSlotStatus? status, ShellTextResources text)
    {
        if (status is { ConfigurationBlocker: null } && slot.SelectionReadinessState == status.Readiness) { _ = ApplySelectionReadiness(slot, status, text); }
    }

    private static string ApplySelectionReadiness(FirmwareSlotViewModel slot, AuthoringInputSlotStatus status, ShellTextResources text)
    {
        string label = text.GetDpInputSelectionReadinessLabel(status.SelectionReadiness);
        string detail = text.GetDpInputSelectionReadinessDetail(status.SelectionReadiness);
        slot.SetSelectionReadiness(status.Readiness, label, detail,
            text.GetInputSelectionReadinessAutomationText(label, detail), status.CanSelect);
        return detail;
    }

    internal static void ApplyInputSlotInspection(
        FirmwareSlotViewModel slot,
        AuthoringInputSlotStatus status,
        ShellTextResources text)
    {
        if (status.ConfigurationBlocker is not null)
        {
            ApplyConfigurationPrerequisite(slot, status, text);
            return;
        }
        string readinessDetail = ApplySelectionReadiness(slot, status, text);
        if (!status.IsTerminal)
        {
            if (status.Readiness == ResolvedChildReadiness.Blocked)
            {
                slot.SetInputInspection(
                    FirmwareInputInspectionSeverity.Blocking,
                    readinessDetail, status);
            }
            else
            {
                slot.ClearInputInspection();
            }

            return;
        }

        FirmwareInputInspectionSeverity severity = status.InspectionLifecycle == AuthoringSlotLifecycle.Verified
            ? FirmwareInputInspectionSeverity.Valid
            : status.InspectionLifecycle == AuthoringSlotLifecycle.Warning
                ? FirmwareInputInspectionSeverity.Warning
                : FirmwareInputInspectionSeverity.Blocking;
        slot.SetInputInspection(severity, text.GetInputSlotInspectionStatus(status), status);
    }

    internal static void ApplyAuthoringIssues(
        FirmwareSlotViewModel slot,
        IReadOnlyList<CompositionIssue> issues,
        ShellTextResources text)
    {
        if (slot.CurrentInspectionProjection?.InputSlotStatus is { ConfigurationBlocker: not null } status)
        {
            ApplyConfigurationPrerequisite(slot, status, text);
            return;
        }
        if (slot.SlotId is not (CompositionAddressSpaceIds.DpAbInput or
            CompositionAddressSpaceIds.TpAInput or CompositionAddressSpaceIds.TpBInput) ||
            !issues.Any(static issue => issue.Severity == CompositionIssueSeverity.Error))
        {
            slot.SetInputInspection(FirmwareInputInspectionSeverity.Blocking,
                string.Join(Environment.NewLine, issues.Select(issue => IssueLine(issue, text.Language))),
                authoringIssues: issues);
            return;
        }
        // The producer's per-input findings already assign pair diagnostics to their TP sources.
        CompositionIssue[] applicable = [.. issues.Where(issue => issue.OperationId == slot.SlotId ||
            slot.CurrentInspectionProjection?.InputSlotStatus?.InspectionFindings.Any(finding =>
                finding.Issue is { } source && source.Code == issue.Code && source.OperationId == issue.OperationId) == true)];
        if (applicable.Length == 0)
        {
            slot.ClearInputInspection();
            return;
        }
        slot.SetInputInspection(
            FirmwareInputInspectionSeverity.Blocking,
            string.Join(Environment.NewLine, applicable.Select(issue => AbMergeIssueText.Sentence(issue.Code, text.Language))),
            authoringIssues: applicable);
    }

    private static string IssueLine(CompositionIssue issue, ShellLanguage language)
    {
        return AuthoringIssueText.Find(language, issue.Code) is { } localized ? localized
            : issue.OperationId is { } operationId
                ? $"{issue.Code} [{operationId}]: {issue.Message}"
                : $"{issue.Code}: {issue.Message}";
    }

    private static void ApplyConfigurationPrerequisite(FirmwareSlotViewModel slot, AuthoringInputSlotStatus status, ShellTextResources text)
    {
        // The shared Build prerequisite owns the actionable message; a config failure is not a BIN verdict.
        slot.SetSelectionReadiness(status.Readiness, text.EventBufferFormatTitle, text.EventBufferFormatInvalidLabel,
            text.GetInputSelectionReadinessAutomationText(text.EventBufferFormatTitle, text.EventBufferFormatInvalidLabel), status.CanSelect);
        slot.ClearInputInspection();
    }

    internal static bool ApplyStaleInputInspection(
        IEnumerable<FirmwareSlotViewModel> slots,
        FirmwareInspectionBatchRequest request,
        FirmwareInspectionBatchResult result,
        ShellTextResources text)
    {
        bool applied = false;
        foreach (FirmwareInspectionItemRequest item in request.Items.Where(static item =>
                     item.AbMergeAddressSpaceId is not null ||
                     item.CtrlRamReplaceAddressSpaceId is not null ||
                     item.StandardMergeAddressSpaceId is not null))
        {
            FirmwareSlotViewModel? slot = slots.FirstOrDefault(candidate =>
                string.Equals(candidate.SlotId, item.SlotId, StringComparison.Ordinal));
            if (!result.UnstableFilePaths.Contains(item.Path) ||
                slot is null ||
                !string.Equals(slot.FilePath, item.Path, StringComparison.Ordinal) ||
                !slot.IsInputInspectionPending)
            {
                continue;
            }

            slot.SetInputInspection(
                FirmwareInputInspectionSeverity.Blocking,
                text.FirmwareInspectionStaleFileStatus, availabilityIssue: MemoryInputAvailabilityIssue.ContentChanged);
            applied = true;
        }

        return applied;
    }

}

internal enum WorkflowInspectionOwner
{
    Merge,
    Replace,
}

internal readonly record struct WorkflowInspectionContext(
    WorkflowInspectionOwner Owner,
    string Mode)
{
    internal bool IsMerge => Owner == WorkflowInspectionOwner.Merge;
    internal bool IsReplace => Owner == WorkflowInspectionOwner.Replace;
    internal bool IsStandardMerge => IsMerge && Mode == ExperienceIds.StandardMerge;
    internal bool IsAbMerge => IsMerge && Mode == ExperienceIds.AbMerge;
    internal bool IsGeneralMerge => IsMerge && Mode == ExperienceIds.GeneralMerge;
    internal bool IsCtrlRamReplace => IsReplace && Mode == ExperienceIds.CtrlRamReplace;
    internal bool IsGeneralReplace => IsReplace && Mode == ExperienceIds.GeneralReplace;
}

internal readonly record struct FirmwareInspectionBatchRequest(
    AuthoringRevision AuthoringRevision,
    string IcId,
    string Number,
    WorkflowInspectionContext Context,
    IReadOnlyList<FirmwareInspectionItemRequest> Items);

internal readonly record struct FirmwareInspectionItemRequest(
    string SlotId,
    FirmwareSlotKind SlotKind,
    string Path,
    string? TpPath,
    CtrlRamInspectionRequest? CtrlRamRequest,
    bool PublishFacts,
    bool PromptForMismatch,
    bool ApplyVerifiedContext,
    string? AbMergeAddressSpaceId,
    string? AbMergeTopologyToken,
    string? StandardMergeAddressSpaceId,
    string? CtrlRamReplaceAddressSpaceId = null,
    AuthoringSlotInspectionLease? InspectionLease = null);
