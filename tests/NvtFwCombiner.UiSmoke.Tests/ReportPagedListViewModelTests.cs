using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nvt.Core.Avalonia.ReportList;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using CoreReportPagedListViewModel = Nvt.Core.Avalonia.ReportList.ReportPagedListViewModel;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Core append paging retains NFC text, row identity and publication order.</summary>
public sealed class ReportPagedListViewModelTests
{
    /// <summary>The host's seven resource mappings retain both languages through every load state.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HostLabelsKeepBilingualPagingText(bool chinese)
    {
        var text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        ReportListLabels labels = text.CreateReportListLabels();
        int[] source = [0, 1, 2];
        var page = CoreReportPagedListViewModel.Create(source, 2, labels, false);
        Assert.Equal(chinese ? "上一頁" : "Previous page", labels.PreviousPage);
        Assert.Equal(chinese ? "下一頁" : "Next page", labels.NextPage);
        Assert.Equal(chinese ? "沒有項目" : "No items", labels.NoItems);
        Assert.Equal(chinese ? "顯示第 1-2 筆，共 3 筆" : "Showing 1-2 of 3", labels.WindowStatus(1, 2, 3));
        Assert.Equal(chinese ? "已顯示 0/3 筆" : "Showing 0/3", page.PageStatus);
        Assert.Equal(chinese ? "再載入 2 筆（尚餘 3 筆）" : "Load 2 more (3 remaining)", page.LoadMoreLabel);
        Assert.True(page.LoadMoreCommand.CanExecute(null));

        page.EnsureInitialPage();
        Assert.Equal(chinese ? "已顯示 2/3 筆" : "Showing 2/3", page.PageStatus);
        Assert.Equal(chinese ? "再載入 1 筆（尚餘 1 筆）" : "Load 1 more (1 remaining)", page.LoadMoreLabel);
        page.EnsureInitialPage();
        Assert.Equal([0, 1], page.Items);
        page.LoadMoreCommand.Execute(null);
        Assert.Equal([0, 1, 2], page.Items);
        Assert.Equal(chinese ? "已顯示 3/3 筆" : "Showing 3/3", page.PageStatus);
        Assert.Equal(chinese ? "已載入全部項目" : "All items loaded", page.LoadMoreLabel);
        Assert.False(page.LoadMoreCommand.CanExecute(null));

        var empty = CoreReportPagedListViewModel.Create(Array.Empty<int>(), 2, labels);
        Assert.Equal(chinese ? "已顯示 0/0 筆" : "Showing 0/0", empty.PageStatus);
        Assert.Equal(labels.AllItemsLoaded, empty.LoadMoreLabel);
        Assert.False(empty.LoadMoreCommand.CanExecute(null));
    }

    /// <summary>Appending publishes each source row before model state and command availability.</summary>
    [Fact]
    public void LoadsKeepRowIdentityAndExactNotificationOrder()
    {
        object[] rows = [new(), new(), new()];
        var page = CoreReportPagedListViewModel.Create(rows, 2, ShellTextResources.Neutral.CreateReportListLabels(), false);
        ReadOnlyObservableCollection<object> items = page.Items;
        IRelayCommand command = page.LoadMoreCommand;
        var events = new List<string>();
        ((INotifyPropertyChanged)items).PropertyChanged += (_, args) => events.Add("Items." + args.PropertyName);
        ((INotifyCollectionChanged)items).CollectionChanged += (_, args) => events.Add(args.Action.ToString());
        page.PropertyChanged += (_, args) => events.Add(args.PropertyName!);
        command.CanExecuteChanged += (_, _) => events.Add("CanExecute");
        string[] rowEvents = ["Items.Count", "Items.Item[]", "Add"];
        string[] modelEvents = ["VisibleCount", "RemainingCount", "HasMoreItems", "PageStatus", "LoadMoreLabel", "CanExecute"];

        page.EnsureInitialPage();
        Assert.Equal(rowEvents.Concat(rowEvents).Concat(modelEvents), events);
        Assert.Equal(3, page.TotalCount);
        Assert.Equal(2, page.VisibleCount);
        Assert.Equal(1, page.RemainingCount);
        Assert.True(page.HasMoreItems);
        events.Clear();
        page.EnsureInitialPage();
        Assert.Empty(events);

        command.Execute(null);
        Assert.Equal(rowEvents.Concat(modelEvents), events);
        Assert.Same(items, page.Items);
        Assert.Same(command, page.LoadMoreCommand);
        Assert.Equal(3, page.VisibleCount);
        Assert.Equal(0, page.RemainingCount);
        Assert.False(page.HasMoreItems);
        for (int index = 0; index < rows.Length; index++)
        {
            Assert.Same(rows[index], items[index]);
        }
    }
}
