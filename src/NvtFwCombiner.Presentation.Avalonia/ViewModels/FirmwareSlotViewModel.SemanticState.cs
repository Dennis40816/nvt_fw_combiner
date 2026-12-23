using NvtFwCombiner.Domain.Composition;
using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.MemoryLayout;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class FirmwareSlotViewModel
{
    private ShellTextResources _issueText = ShellTextResources.For(ShellLanguage.English);
    internal AuthoringInputSlotStatus? InputIssueStatus => CompletedInspection?.Status;
    internal MemoryInputAvailabilityIssue InputAvailabilityIssue =>
        CompletedInspection?.AvailabilityIssue ?? MemoryInputAvailabilityIssue.None;
    internal IReadOnlyList<CompositionIssue> InputAuthoringIssues => CompletedInspection?.Issues ?? [];
    internal string? InspectedSlotId => InputIssueStatus?.SlotId;

    public bool HasIssueCard => IsSemanticStateError || IsSemanticStateWarning;

    public IssueCardViewModel? IssueCard => !HasIssueCard ? null
        : !SelectionReadinessOwnsSemanticText && InputIssueStatus is { IsTerminal: true } status
            ? _issueText.CreateInputIssueCard(status, Title, HasFile ? DisplayName : null).CompactWhenUnreadable(status, _issueText.Language)
            : _issueText.CreateIssueCard(Title, SemanticStateDetail, IsSemanticStateError);

    public FirmwareSlotSemanticState SemanticState =>
        IsInputInspectionBlocking
            ? FirmwareSlotSemanticState.Error
            : SelectionReadinessState switch
            {
                ResolvedChildReadiness.Blocked => FirmwareSlotSemanticState.Error,
                ResolvedChildReadiness.NotApplicable => FirmwareSlotSemanticState.NotApplicable,
                ResolvedChildReadiness.PendingInput => FirmwareSlotSemanticState.Checking,
                ResolvedChildReadiness.Ready or null => Inspection switch
                {
                    SlotInspection.Checking => FirmwareSlotSemanticState.Checking,
                    SlotInspection.BaseDiscovered => FirmwareSlotSemanticState.Inspected,
                    SlotInspection.Completed { Severity: FirmwareInputInspectionSeverity.Warning } => FirmwareSlotSemanticState.Warning,
                    SlotInspection.Completed { Severity: FirmwareInputInspectionSeverity.Valid } => FirmwareSlotSemanticState.Verified,
                    SlotInspection.Empty when HasFile && !IsOptional => FirmwareSlotSemanticState.Checking,
                    SlotInspection.Empty => FirmwareSlotSemanticState.Empty,
                    _ => FirmwareSlotSemanticState.Error,
                },
                _ => FirmwareSlotSemanticState.Error,
            };

    private bool SelectionReadinessOwnsSemanticText =>
        !IsInputInspectionBlocking &&
        SelectionReadinessState is ResolvedChildReadiness.Blocked or
            ResolvedChildReadiness.NotApplicable or
            ResolvedChildReadiness.PendingInput;

    public bool HasSemanticState => SemanticState != FirmwareSlotSemanticState.Empty;

    public bool IsRequirementLabelVisible => !HasSemanticState;

    public bool IsSemanticStateChecking => SemanticState == FirmwareSlotSemanticState.Checking;

    public bool IsSemanticStateInspected => SemanticState == FirmwareSlotSemanticState.Inspected;

    public bool IsSemanticStatePendingInput =>
        IsSemanticStateChecking &&
        SelectionReadinessState == ResolvedChildReadiness.PendingInput;

    public bool IsSemanticStateVerified => SemanticState == FirmwareSlotSemanticState.Verified;

    public bool IsSemanticStateWarning => SemanticState == FirmwareSlotSemanticState.Warning;

    public bool IsSemanticStateError => SemanticState == FirmwareSlotSemanticState.Error;

    public bool IsSemanticStateNotApplicable => SemanticState == FirmwareSlotSemanticState.NotApplicable;

    /// <summary>An error marker always reads the localized Error label.</summary>
    public string SemanticStateLabel => SelectionReadinessOwnsSemanticText && !IsSemanticStateError
        ? SelectionReadinessLabel
        : SemanticState switch
        {
            FirmwareSlotSemanticState.Empty => string.Empty,
            FirmwareSlotSemanticState.Checking => _issueText.FirmwareSlotCheckingLabel,
            FirmwareSlotSemanticState.Inspected => _issueText.CtrlRamBaseInspectedLabel,
            FirmwareSlotSemanticState.Verified => _issueText.FirmwareSlotVerifiedLabel,
            FirmwareSlotSemanticState.Warning => _issueText.FirmwareSlotWarningLabel,
            FirmwareSlotSemanticState.Error => _issueText.FirmwareSlotErrorLabel,
            FirmwareSlotSemanticState.NotApplicable => _issueText.FirmwareSlotNotApplicableLabel,
            _ => _issueText.FirmwareSlotErrorLabel,
        };

    public string SemanticStateDetail => SelectionReadinessOwnsSemanticText
        ? SelectionReadinessDetail
        : HasInputInspectionStatus
            ? InputInspectionStatus
            : Description;

    private string StateDescription => SelectionReadinessOwnsSemanticText
        ? SelectionReadinessAutomationText
        : string.Join(": ", new[] { SemanticStateLabel, SemanticStateDetail }.Where(static value => value.Length > 0));

    public string SemanticStateAutomationText => ListedMessage?.Tooltip ?? IssueCard?.AutomationText ?? StateDescription;

    public string SemanticStateText => IssueCard?.VisibleText ?? StateDescription;

    /// <summary>The output layout panel does not repeat a reason that it can name in a few words.</summary>
    public string OutputLayoutErrorText => IssueCard is { } card
        ? card.OutputLayoutText.Length > 0 ? card.OutputLayoutText : card.VisibleText
        : StateDescription;

    public string SemanticStateIconPathData => SemanticState switch
    {
        FirmwareSlotSemanticState.Checking => FirmwareSlotFactViewModel.CheckingIconPathData,
        FirmwareSlotSemanticState.Inspected => "M12 8A4 4 0 1 0 12 16A4 4 0 1 0 12 8",
        FirmwareSlotSemanticState.Verified => "M4 12L9 17L20 6",
        FirmwareSlotSemanticState.Warning => FirmwareSlotFactViewModel.WarningIconPathData,
        FirmwareSlotSemanticState.Error => FirmwareSlotFactViewModel.ErrorIconPathData,
        FirmwareSlotSemanticState.NotApplicable => "M5 12H19",
        FirmwareSlotSemanticState.Empty => string.Empty,
        _ => FirmwareSlotFactViewModel.ErrorIconPathData,
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSemanticStateDetailVisible))]
    public partial bool IsSemanticStateDetailExpanded { get; set; }

    /// <summary>True when producer-declared secondary facts are disclosed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AdditionalFirmwareFactsLabel))]
    public partial bool IsAdditionalFirmwareFactsExpanded { get; set; }

    public string AdditionalFirmwareFactsLabel => _issueText.FirmwareSlotDetailsLabel;

    public bool IsSemanticStateDetailVisible => !IsIssueListed && (IsSemanticStateError || IsSemanticStateDetailExpanded);

    public void ApplyExperienceText(ShellTextResources text)
    {
        ArgumentNullException.ThrowIfNull(text);

        _issueText = text;
        InputGuidanceFacts = LayoutRegion is { } region
            ? [new(text.Get("CtrlRamMaxSize"), FormattableString.Invariant($"{region.Range.Length:N0}\u00a0B")),
               new(text.Get("MemoryTargetAddressLabel"), FormattableString.Invariant($"0x{region.Range.Start:X}")),
               new(text.Get("RangeLabel"), FormattableString.Invariant($"0x{region.Range.Start:X}\u20130x{region.Range.EndExclusive - 1:X}"))]
            : text.GetCtrlRamGuidanceFacts(CtrlRamDescriptionFacts);
        InputGuidanceNote = text.GetCtrlRamGuidanceNote(CtrlRamDescriptionFacts);
        OnPropertyChanged(nameof(InputGuidanceFacts));
        OnPropertyChanged(nameof(HasInputGuidanceFacts));
        OnPropertyChanged(nameof(InputGuidanceNote));
        OnPropertyChanged(nameof(HasInputGuidanceNote));
        if (IsBaseDiscoveryInspected)
        {
            Inspection = new SlotInspection.BaseDiscovered(text.CtrlRamBaseInspectedDetail);
            OnPropertyChanged(nameof(InputInspectionStatus));
        }
        NotifySemanticStateChanged();
        OnPropertyChanged(nameof(AdditionalFirmwareFactsLabel));
    }

    partial void OnFilePathChanged(string? value)
    {
        // The session still owns the verdict; only facts read from the previous file are dropped here.
        if (CompletedInspection is { } completed)
        {
            Inspection = completed with { Status = null, AvailabilityIssue = MemoryInputAvailabilityIssue.None, Issues = [] };
        }
        ClearCurrentInspectionProjection();
        IsSemanticStateDetailExpanded = false;
        NotifySemanticStateChanged();
    }

    partial void OnIsOptionalChanged(bool value)
    {
        NotifySemanticStateChanged();
    }

    private void NotifySemanticStateChanged()
    {
        OnPropertyChanged(nameof(HasIssueCard));
        OnPropertyChanged(nameof(IsSemanticStateDetailVisible));
        OnPropertyChanged(nameof(IssueCard));
        OnPropertyChanged(nameof(SemanticState));
        OnPropertyChanged(nameof(HasSemanticState));
        OnPropertyChanged(nameof(IsRequirementLabelVisible));
        OnPropertyChanged(nameof(IsSemanticStateChecking));
        OnPropertyChanged(nameof(IsSemanticStateInspected));
        OnPropertyChanged(nameof(IsSemanticStatePendingInput));
        OnPropertyChanged(nameof(IsSemanticStateVerified));
        OnPropertyChanged(nameof(IsSemanticStateWarning));
        OnPropertyChanged(nameof(IsSemanticStateError));
        OnPropertyChanged(nameof(IsSemanticStateNotApplicable));
        OnPropertyChanged(nameof(SemanticStateLabel));
        OnPropertyChanged(nameof(SemanticStateDetail));
        OnPropertyChanged(nameof(SemanticStateAutomationText));
        OnPropertyChanged(nameof(SemanticStateText));
        OnPropertyChanged(nameof(SemanticStateIconPathData));
    }
}
