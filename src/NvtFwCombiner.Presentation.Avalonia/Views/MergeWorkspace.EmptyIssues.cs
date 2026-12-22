using System.Globalization;
using Avalonia.Data.Converters;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class MergeWorkspace
{
    /// <summary>Renders an empty-state message only with the host's explicit Build availability.</summary>
    public static IMultiValueConverter ReadyIssueMessage { get; } = new ReadyIssueMessageConverter();

    private sealed class ReadyIssueMessageConverter : IMultiValueConverter
    {
        public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            ArgumentNullException.ThrowIfNull(values);
            if (values.Count != 4 || values[0] is not true ||
                values[1] is not (null or IssueListModel { Issues.Count: 0 }) ||
                values[2] is not bool customized || values[3] is not ShellTextResources labels)
            {
                return string.Empty;
            }
            SourceCardTextResources text = new(labels.Language);
            return customized ? text.NoSourceIssues : text.NoIssues;
        }
    }
}
