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
    string OutputLayoutText = "",
    string DiagnosticDetail = "")
{
    // The output panel keeps its compact label; the card retains the next step.
    public IssueCardViewModel CompactWhenUnreadable(AuthoringInputSlotStatus status, ShellLanguage language)
    {
        bool unreadable = IsError && status.FileStamp is null &&
            status.InspectionIssueCode == InputArtifactInspectionIssueCodes.SourceUnreadable;
        return !unreadable ? this : this with
        {
            OutputLayoutText = ShellTextResources.For(language).Format("UnreadableInput", Subject),
        };
    }

    public static IssueCardViewModel FromBuildAvailability(
        CapabilityActionAvailability availability, IEnumerable<FirmwareSlotViewModel> slots,
        ShellTextResources text, bool globalBlocked, string globalBlockerText,
        IssueMessage? issue = null, bool paused = false, string? workflow = null)
    {
        if (!globalBlocked && issue is not null)
        {
            return new IssueCardViewModel(text.BuildIssueCaption, text.BuildBlockedTitle,
                issue.Headline, string.Empty, ShellTextResources.FactsAndAction(issue.ValueSentence, issue.Action),
                IsError: true, DiagnosticCode: issue.Code, IsBuildStatus: true, DiagnosticDetail: issue.Detail);
        }

        CapabilityActionBlocker? blocker = availability.PrimaryBlocker;
        // Application owns the order and count; Presentation enriches only the exact inspected slot.
        IssueCardViewModel? input = globalBlocked ? null : FindInputCard(blocker, slots);
        int additional = globalBlocked ? 0 : Math.Max(0, availability.Blockers.Count - 1);
        string summary = input?.Summary ?? (globalBlocked ? globalBlockerText
            : blocker is null ? string.Empty : text.FormatCapabilityActionBlocker(blocker, slots, workflow));
        string next = additional == 0 ? string.Empty : AdditionalBlocker(availability.Blockers[1], slots, text, summary, workflow);
        string action = paused ? text.Get("BuildPausedAction") : input?.Action ?? string.Empty;

        return new IssueCardViewModel(text.BuildIssueCaption, paused ? text.Get("BuildPausedTitle") : text.BuildBlockedTitle,
            summary, string.Empty, action,
            IsError: true, DiagnosticCode: input?.DiagnosticCode ?? (globalBlocked ? string.Empty : blocker?.Code ?? string.Empty),
            DiagnosticDetail: globalBlocked ? string.Empty : string.Join(Environment.NewLine,
                availability.Blockers.Skip(input is null ? 0 : 1).Select(static item => item.Message)),
            IsBuildStatus: true, AdditionalBlockerCount: additional,
            AdditionalBlockerText: additional > 0 ? text.FormatAdditionalBuildBlockers(additional, next) : string.Empty);
    }

    private static string AdditionalBlocker(CapabilityActionBlocker blocker, IEnumerable<FirmwareSlotViewModel> slots,
        ShellTextResources text, string primarySummary, string? workflow)
    {
        IssueCardViewModel? input = FindInputCard(blocker, slots);
        return input is null ? text.FormatCapabilityActionBlocker(blocker, slots, workflow)
            : input.Summary == primarySummary ? input.Action : input.VisibleText;
    }

    private static IssueCardViewModel? FindInputCard(CapabilityActionBlocker? blocker, IEnumerable<FirmwareSlotViewModel> slots)
    {
        return blocker?.Code == CapabilityActionReadinessIssueCodes.InputBlocked
            ? slots.FirstOrDefault(slot => slot.InspectedSlotId == blocker.SubjectId && slot.BlocksBuild)?.IssueCard
            : null;
    }

    public bool HasImpact => !string.IsNullOrWhiteSpace(Impact);
    public bool HasAction => !string.IsNullOrWhiteSpace(Action);
    public string DiagnosticTooltip => DiagnosticDetail.Length == 0 ? DiagnosticCode : DiagnosticCode + Environment.NewLine + DiagnosticDetail;
    public bool HasDiagnosticCode => !string.IsNullOrWhiteSpace(DiagnosticCode);
    public bool HasAdditionalBlockers => AdditionalBlockerCount > 0;
    public string AdditionalBlockerBadge => $"+{AdditionalBlockerCount}";

    /// <summary>On-screen sentence; the diagnostic code stays in the details card.</summary>
    public string VisibleText => string.Join(Environment.NewLine,
        new[] { Summary, Action, AdditionalBlockerText }.Where(static value => !string.IsNullOrWhiteSpace(value)));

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
