using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CoreReportPagedListViewModel = Nvt.Core.Avalonia.ReportList.ReportPagedListViewModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportDifferenceGroupViewModel : ObservableObject
{
    /// <summary>True when the UI has opened this section and requested its first bounded row page.</summary>
    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    public ReportDifferenceGroupViewModel(
        string title,
        string detail,
        string status,
        IReadOnlyList<ReportLineViewModel> rows,
        bool isAccepted,
        ShellLanguage language = ShellLanguage.English)
    {
        ArgumentNullException.ThrowIfNull(rows);
        Title = title ?? string.Empty;
        Detail = detail ?? string.Empty;
        Status = status ?? string.Empty;
        IsAccepted = isAccepted;
        Rows = rows;
        RowsPage = CoreReportPagedListViewModel.Create(
            Rows, pageSize: 24, ShellTextResources.For(language).CreateReportListLabels(), loadInitialPage: false);
    }

    public string Title { get; }

    /// <summary>One-line physical-section summary shown before the field rows are expanded.</summary>
    public string Detail { get; }

    public string Status { get; }

    public string Count => RowsPage.TotalCount.ToString(CultureInfo.InvariantCulture);

    public bool IsAccepted { get; }

    public bool IsReviewRequired => !IsAccepted;

    public IReadOnlyList<ReportLineViewModel> Rows { get; }

    /// <summary>Bounded difference rows materialized for this expanded section.</summary>
    public CoreReportPagedListViewModel RowsPage { get; }

    partial void OnIsExpandedChanged(bool value)
    {
        if (value)
        {
            RowsPage.EnsureInitialPage();
        }
    }
}
