using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Read-only localized explanation; it never decides severity or Build availability.</summary>
internal sealed record IssueCardViewModel(
    string Caption,
    string Subject,
    string Summary,
    string Impact,
    string Action,
    bool IsError,
    string DiagnosticCode = "",
    bool IsBuildStatus = false,
    int AdditionalBlockerCount = 0,
    string AdditionalBlockerText = "",
    string OutputLayoutText = "")
{
    // The unreadable sentence already says what to do, so no second sentence follows it.
    public IssueCardViewModel CompactWhenUnreadable(AuthoringInputSlotStatus status, ShellLanguage language)
    {
        bool unreadable = IsError && status.FileStamp is null &&
            status.InspectionIssueCode == InputArtifactInspectionIssueCodes.SourceUnreadable;
        return !unreadable ? this : this with
        {
            Action = string.Empty,
            OutputLayoutText = language == ShellLanguage.ChineseTraditional
                ? $"無法讀取 {Subject}。" : $"{Subject} can't be read.",
        };
    }

    public static IssueCardViewModel FromBuildAvailability(
        CapabilityActionAvailability availability, IEnumerable<FirmwareSlotViewModel> slots,
        ShellTextResources text, bool globalBlocked, string globalBlockerText,
        GeneralAuthoringAdmissionResult? admission = null)
    {
        if (!globalBlocked && admission is { IsAdmitted: false, Issues.Count: > 0 })
        {
            return new IssueCardViewModel(text.BuildIssueCaption, text.BuildBlockedTitle,
                string.Join(Environment.NewLine, admission.Issues.Select(static issue => issue.Message)),
                string.Empty, string.Empty, IsError: true, DiagnosticCode: admission.Issues[0].Code,
                IsBuildStatus: true);
        }

        CapabilityActionBlocker? blocker = availability.PrimaryBlocker;
        // Application owns the order and count; Presentation enriches only the exact inspected slot.
        IssueCardViewModel? input = globalBlocked ? null : FindInputCard(blocker, slots);
        int additional = globalBlocked ? 0 : Math.Max(0, availability.Blockers.Count - 1);
        IssueCardViewModel? nextInput = additional > 0 ? FindInputCard(availability.Blockers[1], slots) : null;
        string summary = input?.Summary ?? (globalBlocked ? globalBlockerText
            : blocker is null ? string.Empty : text.FormatCapabilityActionBlocker(blocker));
        string next = additional == 0 ? string.Empty : AdditionalBlocker(availability.Blockers[1], nextInput, text, summary);
        // A repeated sentence is shown once, so each of the two rows has to name its own input.
        bool repeated = nextInput?.Summary == summary;
        string action = input is null
            ? (globalBlocked || blocker is null ? string.Empty : BlockerDetail(blocker, text))
            : input.IsShortInput || repeated ? NamedMinimum(input) : input.Action;
        return new IssueCardViewModel(text.BuildIssueCaption, text.BuildBlockedTitle,
            summary, string.Empty, action,
            IsError: true, DiagnosticCode: input?.DiagnosticCode ?? (globalBlocked ? string.Empty : blocker?.Code ?? string.Empty),
            IsBuildStatus: true, AdditionalBlockerCount: additional,
            AdditionalBlockerText: additional > 0 ? text.FormatAdditionalBuildBlockers(additional, next) : string.Empty);
    }

    private static string AdditionalBlocker(CapabilityActionBlocker blocker, IssueCardViewModel? input,
        ShellTextResources text, string primarySummary)
    {
        string sentence = input?.Summary ?? text.FormatCapabilityActionBlocker(blocker);
        string detail = input is null ? BlockerDetail(blocker, text)
            : input.IsShortInput ? NamedMinimum(input) : input.Subject;
        // An input detail names its BIN, so a repeated sentence adds nothing there.
        return input is not null && sentence == primarySummary ? detail
            : detail.Length == 0 ? sentence : $"{sentence} ({detail})";
    }

    private bool IsShortInput => DiagnosticCode == "input.source-view.incomplete" && IsError;

    private static string NamedMinimum(IssueCardViewModel input)
    {
        return input.HasAction ? $"{input.Subject} · {input.Action}" : input.Subject;
    }

    // The approved sentence replaces the message, so keep the facts only these blockers carry.
    private static string BlockerDetail(CapabilityActionBlocker blocker, ShellTextResources text)
    {
        bool specific = blocker.Code is CapabilityActionReadinessIssueCodes.InputBlocked or
            CapabilityActionReadinessIssueCodes.PostbuildStageAuthorityMissing or
            CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked;
        return specific && text.Language != ShellLanguage.ChineseTraditional ? blocker.Message : string.Empty;
    }

    private static IssueCardViewModel? FindInputCard(CapabilityActionBlocker? blocker, IEnumerable<FirmwareSlotViewModel> slots)
    {
        return blocker?.Code == CapabilityActionReadinessIssueCodes.InputBlocked
            ? slots.FirstOrDefault(slot => slot.InspectedSlotId == blocker.SubjectId && slot.BlocksBuild)?.IssueCard
            : null;
    }

    public bool HasImpact => !string.IsNullOrWhiteSpace(Impact);
    public bool HasAction => !string.IsNullOrWhiteSpace(Action);
    public bool HasDiagnosticCode => !string.IsNullOrWhiteSpace(DiagnosticCode);
    public bool HasAdditionalBlockers => AdditionalBlockerCount > 0;
    public string AdditionalBlockerBadge => $"+{AdditionalBlockerCount}";

    /// <summary>On-screen sentence; the diagnostic code stays in the details card.</summary>
    /// <remarks>A card with its own output layout line already names its input, so it shows the reason alone.</remarks>
    public string VisibleText => OutputLayoutText.Length > 0 ? Join(Summary, AdditionalBlockerText) : FullText;

    public string AutomationText => Join(FullText, DiagnosticCode);

    private string FullText => Join(Caption, Subject, Impact, Summary, Action, AdditionalBlockerText);

    private static string Join(params string[] values)
    {
        return string.Join(" ", values.Where(static value => !string.IsNullOrWhiteSpace(value)));
    }

    public string IconPath => SeverityIconPath(IsError);

    internal static string SeverityIconPath(bool isError)
    {
        return isError
            ? "M12 3A9 9 0 1 0 12 21A9 9 0 1 0 12 3 M12 7V13 M12 17H12.01"
            : "M12 3L22 20H2L12 3 M12 9V14 M12 17H12.01";
    }

    public string ImpactIconPath => IsError
        ? "M12 3A9 9 0 1 0 12 21A9 9 0 1 0 12 3 M7 12H17"
        : "M12 3A9 9 0 1 0 12 21A9 9 0 1 0 12 3 M12 11V17 M12 7H12.01";
}
