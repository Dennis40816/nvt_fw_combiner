// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class GeneralMappingRow
{
    /// <summary>Defines the General Merge table presentation without changing the row draft.</summary>
    public static readonly StyledProperty<bool> IsTableLayoutProperty =
        AvaloniaProperty.Register<GeneralMappingRow, bool>(nameof(IsTableLayout));

    /// <summary>Gets or sets whether the row uses the always-visible Merge table columns.</summary>
    public bool IsTableLayout
    {
        get => GetValue(IsTableLayoutProperty);
        set => SetValue(IsTableLayoutProperty, value);
    }

    /// <summary>Formats the table title in the selected shell language.</summary>
    public static IValueConverter MappingTitle { get; } = new FuncValueConverter<ShellLanguage, string>(
        static language => language == ShellLanguage.ChineseTraditional ? "映射" : "Mapping");

    /// <summary>Formats the output column caption while retaining the editor's existing automation name.</summary>
    public static IValueConverter OutputStartCaption { get; } = new FuncValueConverter<ShellLanguage, string>(
        static language => language == ShellLanguage.ChineseTraditional ? "輸出起始" : "Output start");

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == IsTableLayoutProperty)
        {
            // Grid columns are not bindable. The row grid exists already, so it takes them before its first measure.
            Grid columns = this.FindControl<Grid>("MappingColumns")!;
            ApplyTabOrder(columns);
            ApplyColumns(columns);
            foreach (Grid grid in this.GetVisualDescendants().OfType<Grid>())
            {
                ApplyColumns(grid);
            }
        }
    }

    // The templated field grid is created later; attaching is synchronous, while Loaded runs after layout.
    private void ColumnGrid_OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        ApplyColumns((Grid)sender!);
    }

    // Tab follows the child order, so the table places the fields after Browse, where it draws them.
    private void ApplyTabOrder(Grid columns)
    {
        int fields = columns.Children.IndexOf(this.FindControl<ContentControl>("MappingFields")!);
        int browse = columns.Children.IndexOf(this.FindControl<Button>("MappingBrowse")!);
        if (IsTableLayout == (fields < browse))
        {
            columns.Children.Move(fields, browse);
        }
    }

    private void ApplyColumns(Grid grid)
    {
        if (grid.Classes.Contains("mappingLayout"))
        {
            grid.ColumnDefinitions = new ColumnDefinitions(IsTableLayout ? "20,*,64,3*,32" : "34,Auto,*,82,40");
        }
        else if (grid.Classes.Contains("mergeMappingFields"))
        {
            grid.ColumnDefinitions = new ColumnDefinitions(IsTableLayout ? "*,*,*" : "118,118,108");
        }
    }
}
