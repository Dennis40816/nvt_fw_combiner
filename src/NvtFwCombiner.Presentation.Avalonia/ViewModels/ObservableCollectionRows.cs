using System.Collections.ObjectModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal static class ObservableCollectionRows
{
    /// <summary>Replaces every row while keeping the bound collection instance.</summary>
    internal static void ReplaceRows<T>(this ObservableCollection<T> target, IEnumerable<T> rows)
    {
        target.Clear();
        foreach (T row in rows)
        {
            target.Add(row);
        }
    }
}
