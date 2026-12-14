using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Bounded report-detail window that materializes more UI rows only when requested.</summary>
internal sealed partial class ReportPagedListViewModel : ObservableObject
{
    private readonly IReadOnlyList<object> _allItems;
    private readonly ResettableObservableCollection<object> _items = [];
    private readonly bool _replacesPage;
    private readonly int _pageSize;
    private readonly ShellTextResources _text;

    private ReportPagedListViewModel(
        IReadOnlyList<object> allItems,
        int pageSize,
        ShellLanguage language,
        bool loadInitialPage,
        bool replacesPage)
    {
        ArgumentNullException.ThrowIfNull(allItems);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
        _allItems = allItems;
        _pageSize = pageSize;
        _text = ShellTextResources.For(language);
        _replacesPage = replacesPage;
        Items = new ReadOnlyObservableCollection<object>(_items);
        if (loadInitialPage)
        {
            EnsureInitialPage();
        }
    }

    public ReadOnlyObservableCollection<object> Items { get; }

    public int TotalCount => _allItems.Count;

    public int VisibleCount => Items.Count;

    public int PageIndex { get; private set; }
    public int PageCount => TotalCount == 0 ? 0 : ((TotalCount - 1) / _pageSize) + 1;
    public bool HasMultiplePages => PageCount > 1;
    private bool HasPreviousPage => PageIndex > 0;
    private int FirstIndex => checked(PageIndex * _pageSize);
    public int RemainingCount => TotalCount - FirstIndex - VisibleCount;
    public string PreviousPageLabel => _text.SelectLanguage("Previous page", "上一頁");
    public string NextPageLabel => _text.SelectLanguage("Next page", "下一頁");

    /// <summary>True when another bounded row page is available.</summary>
    public bool HasMoreItems => RemainingCount > 0;

    /// <summary>Localized bounded-page status for sighted and assistive review.</summary>
    public string PageStatus
    {
        get
        {
            if (!_replacesPage)
            {
                return _text.SelectLanguage($"Showing {VisibleCount}/{TotalCount}", $"已顯示 {VisibleCount}/{TotalCount} 筆");
            }

            int last = FirstIndex + VisibleCount;
            return VisibleCount == 0
                ? _text.SelectLanguage("No items", "沒有項目")
                : _text.SelectLanguage($"Showing {FirstIndex + 1}-{last} of {TotalCount}",
                    $"顯示第 {FirstIndex + 1}-{last} 筆，共 {TotalCount} 筆");
        }
    }

    /// <summary>Localized label for the next bounded page.</summary>
    public string LoadMoreLabel
    {
        get
        {
            if (!HasMoreItems)
            {
                return _text.SelectLanguage("All items loaded", "已載入全部項目");
            }

            int nextCount = Math.Min(_pageSize, RemainingCount);
            return _text.SelectLanguage($"Load {nextCount} more ({RemainingCount} remaining)", $"再載入 {nextCount} 筆（尚餘 {RemainingCount} 筆）");
        }
    }

    /// <summary>Appends each requested page below the rows already shown.</summary>
    internal static ReportPagedListViewModel Create<T>(
        IReadOnlyList<T> items,
        int pageSize,
        ShellLanguage language,
        bool loadInitialPage = true)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new ReportPagedListViewModel(new ObjectReadOnlyList<T>(items), pageSize, language, loadInitialPage, replacesPage: false);
    }

    /// <summary>Shows one fixed-size page at a time and replaces it in a single collection reset.</summary>
    internal static ReportPagedListViewModel CreateWindow<T>(
        IReadOnlyList<T> items,
        int pageSize,
        ShellLanguage language,
        bool loadInitialPage = true)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new ReportPagedListViewModel(new ObjectReadOnlyList<T>(items), pageSize, language, loadInitialPage, replacesPage: true);
    }

    internal void EnsureInitialPage()
    {
        if (VisibleCount == 0 && TotalCount > 0)
        {
            LoadMore();
        }
    }

    [RelayCommand(CanExecute = nameof(HasPreviousPage))]
    private void PreviousPage()
    {
        if (HasPreviousPage)
        {
            ShowItemAt(FirstIndex - 1);
        }
    }

    public IRelayCommand NextPageCommand => LoadMoreCommand;

    /// <summary>Shows the page that holds <paramref name="index"/>; only fixed-size windows support it.</summary>
    internal void ShowItemAt(int index)
    {
        if (!_replacesPage)
        {
            throw new InvalidOperationException("Only a fixed-size window can jump to an item.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, TotalCount);
        int page = index / _pageSize;
        if (VisibleCount == 0 || page != PageIndex)
        {
            ShowPage(page * _pageSize);
        }
    }

    [RelayCommand(CanExecute = nameof(HasMoreItems))]
    private void LoadMore()
    {
        if (HasMoreItems)
        {
            ShowPage(FirstIndex + VisibleCount);
        }
    }

    private void ShowPage(int start)
    {
        int count = Math.Min(_pageSize, TotalCount - start);
        if (_replacesPage)
        {
            PageIndex = start / _pageSize;
            _items.ReplaceAll(Enumerable.Range(start, count).Select(index => _allItems[index]));
            OnPropertyChanged(nameof(PageIndex));
            PreviousPageCommand.NotifyCanExecuteChanged();
        }
        else
        {
            for (int index = start; index < start + count; index++)
            {
                _items.Add(_allItems[index]);
            }
        }

        OnPropertyChanged(nameof(VisibleCount));
        OnPropertyChanged(nameof(RemainingCount));
        OnPropertyChanged(nameof(HasMoreItems));
        OnPropertyChanged(nameof(PageStatus));
        OnPropertyChanged(nameof(LoadMoreLabel));
        LoadMoreCommand.NotifyCanExecuteChanged();
    }
}
