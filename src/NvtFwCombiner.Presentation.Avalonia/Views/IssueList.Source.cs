using Avalonia;
using Avalonia.Data;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class IssueList
{
    /// <summary>Defines the shared workflow issue presentation source.</summary>
    public static readonly StyledProperty<object?> SourceProperty =
        AvaloniaProperty.Register<IssueList, object?>(nameof(Source));

    /// <summary>Connects a workflow to the same list selection, labels and empty state.</summary>
    public object? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    private void BindSource()
    {
        _ = this.Bind(ModelProperty, new Binding("Source.Projection.Model") { Source = this });
        _ = this.Bind(SelectedKeyProperty, new Binding("Source.Projection.SelectedKey") { Source = this, Mode = BindingMode.TwoWay });
        _ = this.Bind(LabelsProperty, new Binding("Source.Text") { Source = this });
        _ = this.Bind(EmptyMessageProperty, new MultiBinding
        {
            Converter = MergeWorkspace.ReadyIssueMessage,
            Bindings =
            {
                new Binding("Source.IsBuildAvailable") { Source = this },
                new Binding("Source.Projection.Model") { Source = this },
                new Binding("Source.IsCustomized") { Source = this },
                new Binding("Source.Text") { Source = this },
            },
        });
    }
}
