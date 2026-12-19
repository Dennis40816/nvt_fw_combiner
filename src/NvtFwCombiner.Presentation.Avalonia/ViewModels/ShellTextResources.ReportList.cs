using Nvt.Core.Avalonia.ReportList;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    internal ReportListLabels CreateReportListLabels()
    {
        return new ReportListLabels(
            NoItems: Get("ReportNoItems"),
            PreviousPage: Get("ReportPreviousPage"),
            NextPage: Get("ReportNextPage"),
            AllItemsLoaded: Get("ReportAllLoaded"),
            WindowStatus: (first, last, total) => Format("ReportShowingRange", first, last, total),
            PagedStatus: (visible, total) => Format("ReportShowingCount", visible, total),
            LoadMore: (next, remaining) => Format("ReportLoadMore", next, remaining));
    }
}
