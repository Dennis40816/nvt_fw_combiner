using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.Capabilities;

// Bindable matrix projection members are intentionally concise; per-member XML adds noise.
#pragma warning disable CS1591

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Conservative visual summary of all exact routes in one IC/workflow cell.</summary>
internal enum SupportMatrixCellStatus
{
    ReviewedEvidence,
    ContractOnly,
    ReviewRequired,
    Blocked,
    NotDeclared,
}

internal sealed record SupportMatrixWorkflowColumnViewModel(
    string WorkflowId,
    string Label);

internal sealed class SupportMatrixIcRowViewModel(
    string icId,
    IEnumerable<SupportMatrixCellViewModel> cells,
    IcFileChoiceViewModel? fileMark = null)
{
    public string IcId { get; } = icId;

    public IcFileChoiceViewModel? FileMark { get; } = fileMark;

    public IReadOnlyList<SupportMatrixCellViewModel> Cells { get; } =
        new ReadOnlyCollection<SupportMatrixCellViewModel>([.. cells]);
}

/// <summary>Hover/focus disclosure for all exact routes at one matrix intersection.</summary>
internal sealed class SupportMatrixCellViewModel : ObservableObject
{
    private readonly string _developerStatusLabel;
    private readonly string _developerAccessibleLabel;
    private readonly string _userStatusLabel;
    private readonly bool _hasSupportedCell;
    private string? _modifiedStatusLabel;

    internal SupportMatrixCellViewModel(
        string icId,
        SupportMatrixWorkflowColumnViewModel workflow,
        IEnumerable<SupportMatrixRowViewModel> routes,
        ShellTextResources text,
        bool isUserModified = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        ArgumentNullException.ThrowIfNull(workflow);
        ArgumentNullException.ThrowIfNull(routes);
        ArgumentNullException.ThrowIfNull(text);

        IcId = icId;
        WorkflowLabel = workflow.Label;
        Routes = new ReadOnlyCollection<SupportMatrixRowViewModel>([.. routes]);
        Status = Classify(Routes);
        _developerStatusLabel = text.SupportMatrixCellStatusValue(Status);
        var userText = new SupportMatrixTextResources(text.Language);
        SupportMatrixRowViewModel[] authorableRoutes = [.. Routes.Where(static route => route.IsAuthoringAvailable)];
        _userStatusLabel = authorableRoutes.Length == 0
            ? "—"
            : authorableRoutes.Any(static route =>
                CapabilityWorkflowReadinessProjector.IsUnverified(route.EvidenceStatus))
            ? userText.Experimental
            : userText.Available;
        _hasSupportedCell = authorableRoutes.Length != 0;
        RefreshIcFileState(isUserModified, text);
        DeveloperVariantCountDisplay =
            $"×{Routes.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
        RouteCountLabel = text.FormatSupportMatrixRouteCount(Routes.Count);
        DecisionHeading =
            $"{text.SupportMatrixAuthoringLabel} · {text.SupportMatrixExecutionLabel} · " +
            $"{text.SupportMatrixPublicationLabel} · " +
            $"{text.SupportMatrixEvidenceLabel} · {text.SupportMatrixBlockerLabel}";
        _developerAccessibleLabel = Routes.Count == 0
            ? $"{IcId}, {WorkflowLabel}: {_developerStatusLabel}."
            : $"{IcId}, {WorkflowLabel}: {_developerStatusLabel}; " +
              RouteCountLabel + ".";
        DeveloperAccessibleDetail = Routes.Count == 0
            ? _developerAccessibleLabel
            : _developerAccessibleLabel + " " + string.Join(
                " ",
                Routes.Select(static route =>
                    route.AccessibleLabel + " " + route.ProvenanceDetail));
    }

    internal void RefreshIcFileState(bool isUserModified, ShellTextResources text)
    {
        _modifiedStatusLabel = IcFileSupportLabel.Substitute(isUserModified, _hasSupportedCell, text);
        OnPropertyChanged(nameof(StatusLabel));
        OnPropertyChanged(nameof(AccessibleLabel));
        OnPropertyChanged(nameof(AccessibleDetail));
        OnPropertyChanged(nameof(IsReviewedEvidence));
        OnPropertyChanged(nameof(IsContractOnly));
        OnPropertyChanged(nameof(IsReviewRequired));
        OnPropertyChanged(nameof(IsBlocked));
    }

    public string IcId { get; }

    private string DeveloperAccessibleDetail { get; }

    private string DeveloperVariantCountDisplay { get; }

    public string WorkflowLabel { get; }

    public IReadOnlyList<SupportMatrixRowViewModel> Routes { get; }

    public SupportMatrixCellStatus Status { get; }

    public string StatusLabel => _modifiedStatusLabel ?? (ShowDeveloperDetails ? _developerStatusLabel : _userStatusLabel);

    public SupportMatrixCellViewModel? DeveloperDetails => ShowDeveloperDetails ? this : null;

    public bool ShowDeveloperDetails
    {
        get;
        set
        {
            if (!SetProperty(ref field, value))
            {
                return;
            }

            OnPropertyChanged(nameof(StatusLabel));
            OnPropertyChanged(nameof(DeveloperDetails));
            OnPropertyChanged(nameof(AccessibleLabel));
            OnPropertyChanged(nameof(AccessibleDetail));
            OnPropertyChanged(nameof(HasMultipleRoutes));
            OnPropertyChanged(nameof(VariantCountDisplay));
            OnPropertyChanged(nameof(IsReviewedEvidence));
            OnPropertyChanged(nameof(IsContractOnly));
            OnPropertyChanged(nameof(IsReviewRequired));
            OnPropertyChanged(nameof(IsBlocked));
            OnPropertyChanged(nameof(IsNotDeclared));
        }
    }

    public string VariantCountDisplay => ShowDeveloperDetails ? DeveloperVariantCountDisplay : string.Empty;

    public string RouteCountLabel { get; }

    public string DecisionHeading { get; }

    public string AccessibleLabel => ShowDeveloperDetails && _modifiedStatusLabel is null
        ? _developerAccessibleLabel
        : $"{IcId}, {WorkflowLabel}: {StatusLabel}.";

    public string AccessibleDetail => ShowDeveloperDetails && _modifiedStatusLabel is null ? DeveloperAccessibleDetail : AccessibleLabel;

    public bool HasMultipleRoutes => ShowDeveloperDetails && Routes.Count > 1;

    public bool IsReviewedEvidence => ShowDeveloperDetails && _modifiedStatusLabel is null && Status == SupportMatrixCellStatus.ReviewedEvidence;

    public bool IsContractOnly => ShowDeveloperDetails && (_modifiedStatusLabel is not null || Status == SupportMatrixCellStatus.ContractOnly);

    public bool IsReviewRequired => ShowDeveloperDetails && _modifiedStatusLabel is null && Status == SupportMatrixCellStatus.ReviewRequired;

    public bool IsBlocked => ShowDeveloperDetails && _modifiedStatusLabel is null && Status == SupportMatrixCellStatus.Blocked;

    public bool IsNotDeclared => ShowDeveloperDetails
        ? Status == SupportMatrixCellStatus.NotDeclared
        : _userStatusLabel == "—";

    private static SupportMatrixCellStatus Classify(
        IReadOnlyList<SupportMatrixRowViewModel> routes)
    {
        return routes.Count == 0
            ? SupportMatrixCellStatus.NotDeclared
            : routes.Any(static route => route.HasBlocker)
            ? SupportMatrixCellStatus.Blocked
            : routes.All(static route => route.EvidenceStatus is
                CapabilityEvidenceStatus.DirectGolden or
                CapabilityEvidenceStatus.ApprovedAlias or
                CapabilityEvidenceStatus.SyntheticOracle)
            ? SupportMatrixCellStatus.ReviewedEvidence
            : routes.All(static route =>
                CapabilityWorkflowReadinessProjector.IsUnverified(route.EvidenceStatus))
            ? SupportMatrixCellStatus.ContractOnly
            : SupportMatrixCellStatus.ReviewRequired;
    }
}

#pragma warning restore CS1591
