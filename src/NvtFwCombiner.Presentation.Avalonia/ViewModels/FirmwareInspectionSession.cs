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

        FirmwareInspectionItemRequest[] failed = [.. request.Items.Where(item => sourceFailed
            ? result.FileStamps.GetValueOrDefault(item.Path) is null
            : result.InspectionsById[item.SlotId].InputSlotStatus?.BlocksBuild == true)];
        return new(false, sourceFailed ? CompositionPlanningIssueCodes.InputArtifactReadFailed : blocked!.InspectionIssueCode,
            ShownOnInputs: failed.All(item => findSlot(item.SlotId)?.IsSemanticStateError == true),
            FileNames: string.Join(", ", failed.Select(static item => Path.GetFileName(item.Path))));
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
        string? fileName = slot.FileName;
        return !SupportsFacts(slot, inspection) ? []
            : slot.SlotKind == FirmwareSlotKind.Base
                ? UiCompositionRunner.GetFirmwareSlotFacts(inspection, includeBaseFacts: true, text: text, fileName: fileName)
            : UiCompositionRunner.WithInputFooterFacts(GetMergeInputFacts(slot, inspection, text, fileName), inspection, text, fileName);
    }

    private static IReadOnlyList<FirmwareSlotFactViewModel> GetMergeInputFacts(
        FirmwareSlotViewModel slot, FirmwareInspectionSnapshot inspection, ShellTextResources text, string? fileName)
    {
        return slot.AddressSpaceId == CompositionAddressSpaceIds.LdcInput
                ? inspection.LdcVersion is { } ldcVersion
                    ? [new FirmwareSlotFactViewModel(text.LdcVersionLabel,
                        FormattableString.Invariant($"{ldcVersion:X2}"), priority: FirmwareSlotFactPriority.Primary)]
                    : []
            : inspection.AbMergeFacts is not null
                ? GetAbInputFacts(slot.SlotKind, inspection, text, fileName)
            : slot.SlotKind == FirmwareSlotKind.Dp
                ? UiCompositionRunner.GetDpFirmwareSlotFacts(inspection, text, fileName: fileName)
            : UiCompositionRunner.GetFirmwareSlotFacts(inspection, text: text, fileName: fileName);
    }

    private static List<FirmwareSlotFactViewModel> GetAbInputFacts(
        FirmwareSlotKind slotKind,
        FirmwareInspectionSnapshot inspection,
        ShellTextResources text, string? fileName)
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
                !version.IsKnown ? text.FirmwareSlotFactDetail("FirmwareSlotUnknownFactDetail", fileName) : null,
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
            facts.AddRange(UiCompositionRunner.GetFirmwareSlotFacts(inspection, text: text, includeTpVersion: false, fileName: fileName));
            if (inspection.AbEventBufferDisplay is { } format)
            {
                facts.Add(UiCompositionRunner.CreateEventBufferFact(format.RawByte, format.DisplayName, text, showName: inspection.ShowEventBufferNames));
            }
            if (inspection.ShowTpSvn && abInput.TpSvn is { } tpSvn)
            {
                // Decision 40: each AB TP input labels its own stamp with the input bank.
                facts.Add(UiCompositionRunner.CreateTpSvnFact(tpSvn, text,
                    $"TP SVN ({(abInput.AddressSpaceId == CompositionAddressSpaceIds.TpAInput ? "A" : "B")})", fileName));
            }
        }
        return facts;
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
        string readinessLabel = text.GetDpInputSelectionReadinessLabel(status.SelectionReadiness);
        string readinessDetail = text.GetDpInputSelectionReadinessDetail(status.SelectionReadiness, slot.FileName);
        slot.SetSelectionReadiness(
            status.Readiness,
            readinessLabel,
            readinessDetail,
            text.GetInputSelectionReadinessAutomationText(readinessLabel, readinessDetail),
            status.CanSelect);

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
        slot.SetInputInspection(severity, text.GetInputSlotInspectionStatus(status, slot.Title), status);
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
                string.Join(" · ", issues.Select(issue => IssueLine(issue, text, slot.Title)).Distinct(StringComparer.Ordinal)),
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
            string.Join(" · ", applicable.Select(issue => AbMergeIssueText.Sentence(issue.Code, text.Language))),
            authoringIssues: applicable);
    }

    private static string IssueLine(CompositionIssue issue, ShellTextResources text, string title)
    {
        return AuthoringIssueText.FindPublished(text.Language, issue) ?? AuthoringIssueText.Find(text.Language, issue.Code)
            ?? text.Format("InputIncompatible", title);
    }

    private static void ApplyConfigurationPrerequisite(FirmwareSlotViewModel slot, AuthoringInputSlotStatus status, ShellTextResources text)
    {
        // The shared Build prerequisite owns the actionable message; a config failure is not a BIN verdict.
        string detail = text.Get("BuildBlockerInvalidEventBufferFormat");
        slot.SetSelectionReadiness(status.Readiness, text.EventBufferFormatTitle, detail,
            text.GetInputSelectionReadinessAutomationText(text.EventBufferFormatTitle, detail), status.CanSelect);
        slot.ClearInputInspection();
    }

    internal static void ApplyStaleInputInspection(FirmwareSlotViewModel slot, ShellTextResources text)
    {
        slot.SetInputInspection(FirmwareInputInspectionSeverity.Blocking,
            text.FirmwareInspectionStaleFileStatus, availabilityIssue: MemoryInputAvailabilityIssue.ContentChanged);
    }

    internal static bool ApplyStaleInputInspection(
        IEnumerable<FirmwareSlotViewModel> slots,
        FirmwareInspectionBatchRequest request,
        FirmwareInspectionBatchResult result,
        ShellTextResources text)
    {
        bool applied = false;
        foreach (FirmwareInspectionItemRequest item in request.Items.Where(static item => item.AddressSpaceId is not null))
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

            ApplyStaleInputInspection(slot, text);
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
    internal FirmwareInspectionWorkflow InspectionWorkflow => IsStandardMerge ? FirmwareInspectionWorkflow.StandardMerge
        : IsAbMerge ? FirmwareInspectionWorkflow.AbMerge
        : IsCtrlRamReplace ? FirmwareInspectionWorkflow.CtrlRamReplace
        : FirmwareInspectionWorkflow.MetadataOnly;
}

internal readonly record struct FirmwareInspectionBatchRequest(
    AuthoringRevision AuthoringRevision,
    string IcId,
    string Number,
    WorkflowInspectionContext Context,
    IReadOnlyList<FirmwareInspectionItemRequest> Items)
{
    internal bool BindsInputs => Items.Any(static item => item.AddressSpaceId is not null);
}

internal readonly record struct FirmwareInspectionItemRequest(
    string SlotId,
    FirmwareSlotKind SlotKind,
    string Path,
    string? TpPath,
    CtrlRamInspectionRequest? CtrlRamRequest,
    bool PublishFacts,
    bool PromptForMismatch,
    bool ApplyVerifiedContext,
    string? AddressSpaceId,
    string? AbMergeTopologyToken,
    AuthoringSlotInspectionLease? InspectionLease = null);
