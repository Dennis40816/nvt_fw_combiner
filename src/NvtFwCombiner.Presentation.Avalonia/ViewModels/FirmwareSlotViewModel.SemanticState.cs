using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.MemoryLayout;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class FirmwareSlotViewModel
{
    private ShellTextResources _issueText = ShellTextResources.For(ShellLanguage.English);
    internal AuthoringInputSlotStatus? InputIssueStatus { get; private set; }
    internal MemoryInputAvailabilityIssue InputAvailabilityIssue { get; private set; }
    internal IReadOnlyList<NvtFwCombiner.Domain.Composition.CompositionIssue> InputAuthoringIssues { get; private set; } = [];
    internal string? InspectedSlotId => InputIssueStatus?.SlotId;

    public bool HasIssueCard => IsSemanticStateError || IsSemanticStateWarning;

    public IssueCardViewModel? IssueCard => !HasIssueCard ? null
        : !SelectionReadinessOwnsSemanticText && InputIssueStatus is { IsTerminal: true } status
            ? _issueText.CreateInputIssueCard(status, Title).CompactWhenUnreadable(status, _issueText.Language)
            : _issueText.CreateIssueCard(Title, SemanticStateDetail, IsSemanticStateError);

    private string _checkingLabel = "Checking";
    private string _inspectedLabel = "Base inspected";
    private string _verifiedLabel = "Verified";
    private string _warningLabel = "Warning";
    private string _errorLabel = "Error";
    private string _notApplicableLabel = "Not applicable";

    public FirmwareSlotSemanticState SemanticState =>
        InputInspectionSeverity == FirmwareInputInspectionSeverity.Blocking
            ? FirmwareSlotSemanticState.Error
            : SelectionReadinessState switch
            {
                ResolvedChildReadiness.Blocked => FirmwareSlotSemanticState.Error,
                ResolvedChildReadiness.NotApplicable => FirmwareSlotSemanticState.NotApplicable,
                ResolvedChildReadiness.PendingInput => FirmwareSlotSemanticState.Checking,
                ResolvedChildReadiness.Ready or null when IsInputInspectionPending => FirmwareSlotSemanticState.Checking,
                ResolvedChildReadiness.Ready or null when IsBaseDiscoveryInspected => FirmwareSlotSemanticState.Inspected,
                ResolvedChildReadiness.Ready or null => InputInspectionSeverity switch
                {
                    FirmwareInputInspectionSeverity.Blocking => FirmwareSlotSemanticState.Error,
                    FirmwareInputInspectionSeverity.Warning => FirmwareSlotSemanticState.Warning,
                    FirmwareInputInspectionSeverity.Valid => FirmwareSlotSemanticState.Verified,
                    null when HasFile && !IsOptional => FirmwareSlotSemanticState.Checking,
                    null => FirmwareSlotSemanticState.Empty,
                    _ => FirmwareSlotSemanticState.Error,
                },
                _ => FirmwareSlotSemanticState.Error,
            };

    private bool SelectionReadinessOwnsSemanticText =>
        InputInspectionSeverity != FirmwareInputInspectionSeverity.Blocking &&
        SelectionReadinessState is ResolvedChildReadiness.Blocked or
            ResolvedChildReadiness.NotApplicable or
            ResolvedChildReadiness.PendingInput;

    public bool HasSemanticState => SemanticState != FirmwareSlotSemanticState.Empty;

    public bool IsRequirementLabelVisible =>
        !HasSemanticState;

    public bool IsSemanticStateChecking => SemanticState == FirmwareSlotSemanticState.Checking;

    public bool IsSemanticStateInspected => SemanticState == FirmwareSlotSemanticState.Inspected;

    public bool IsSemanticStatePendingInput =>
        SemanticState == FirmwareSlotSemanticState.Checking &&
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
            FirmwareSlotSemanticState.Checking => _checkingLabel,
            FirmwareSlotSemanticState.Inspected => _inspectedLabel,
            FirmwareSlotSemanticState.Verified => _verifiedLabel,
            FirmwareSlotSemanticState.Warning => _warningLabel,
            FirmwareSlotSemanticState.Error => _errorLabel,
            FirmwareSlotSemanticState.NotApplicable => _notApplicableLabel,
            _ => _errorLabel,
        };

    public string SemanticStateDetail => SelectionReadinessOwnsSemanticText
        ? SelectionReadinessDetail
        : HasInputInspectionStatus
            ? InputInspectionStatus
            : Description;

    public string SemanticStateAutomationText => IssueCard is { } card ? card.AutomationText : SelectionReadinessOwnsSemanticText
        ? SelectionReadinessAutomationText
        : string.Join(": ", new[] { SemanticStateLabel, SemanticStateDetail }.Where(static value => value.Length > 0));

    public string SemanticStateText => IssueCard is { } card ? card.VisibleText : SemanticStateAutomationText;

    /// <summary>The output layout panel does not repeat a reason that it can name in a few words.</summary>
    public string OutputLayoutErrorText => IssueCard is { OutputLayoutText.Length: > 0 } card
        ? card.OutputLayoutText : SemanticStateText;

    public string SemanticStateIconPathData => SemanticState switch
    {
        FirmwareSlotSemanticState.Checking => "M12 3A9 9 0 1 0 21 12 M12 7V12L15 14",
        FirmwareSlotSemanticState.Inspected => "M12 8A4 4 0 1 0 12 16A4 4 0 1 0 12 8",
        FirmwareSlotSemanticState.Verified => "M4 12L9 17L20 6",
        FirmwareSlotSemanticState.Warning => "M12 3L22 20H2L12 3 M12 9V14 M12 17H12.01",
        FirmwareSlotSemanticState.Error => "M12 3A9 9 0 1 0 12 21A9 9 0 1 0 12 3 M12 7V13 M12 17H12.01",
        FirmwareSlotSemanticState.NotApplicable => "M5 12H19",
        FirmwareSlotSemanticState.Empty => string.Empty,
        _ => "M12 3A9 9 0 1 0 12 21A9 9 0 1 0 12 3 M12 7V13 M12 17H12.01",
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSemanticStateDetailVisible))]
    public partial bool IsSemanticStateDetailExpanded { get; set; }

    /// <summary>True when producer-declared secondary facts are disclosed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AdditionalFirmwareFactsLabel))]
    public partial bool IsAdditionalFirmwareFactsExpanded { get; set; }

    public string AdditionalFirmwareFactsLabel { get; private set; } = "Details";

    public bool IsSemanticStateDetailVisible => !IsIssueListed && (IsSemanticStateError || IsSemanticStateDetailExpanded);

    public void ApplyExperienceText(ShellTextResources text)
    {
        ArgumentNullException.ThrowIfNull(text);

        _issueText = text;
        InputGuidanceFacts = text.GetCtrlRamGuidanceFacts(CtrlRamDescriptionFacts);
        InputGuidanceNote = text.GetCtrlRamGuidanceNote(CtrlRamDescriptionFacts);
        OnPropertyChanged(nameof(InputGuidanceFacts));
        OnPropertyChanged(nameof(HasInputGuidanceFacts));
        OnPropertyChanged(nameof(InputGuidanceNote));
        OnPropertyChanged(nameof(HasInputGuidanceNote));
        _checkingLabel = text.FirmwareSlotCheckingLabel;
        _inspectedLabel = text.CtrlRamBaseInspectedLabel;
        _verifiedLabel = text.FirmwareSlotVerifiedLabel;
        _warningLabel = text.FirmwareSlotWarningLabel;
        _errorLabel = text.FirmwareSlotErrorLabel;
        _notApplicableLabel = text.FirmwareSlotNotApplicableLabel;
        AdditionalFirmwareFactsLabel = text.FirmwareSlotDetailsLabel;
        if (IsBaseDiscoveryInspected)
        {
            InputInspectionStatus = text.CtrlRamBaseInspectedDetail;
            OnPropertyChanged(nameof(InputInspectionStatus));
        }
        NotifySemanticStateChanged();
        OnPropertyChanged(nameof(AdditionalFirmwareFactsLabel));
    }

    partial void OnFilePathChanged(string? value)
    {
        InputIssueStatus = null;
        InputAvailabilityIssue = MemoryInputAvailabilityIssue.None;
        InputAuthoringIssues = [];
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
