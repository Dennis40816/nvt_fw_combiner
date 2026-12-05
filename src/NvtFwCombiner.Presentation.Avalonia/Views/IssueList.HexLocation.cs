using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Markup.Xaml.MarkupExtensions;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using ShapePath = Avalonia.Controls.Shapes.Path;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class IssueList
{
    private static Grid BuildHexLocation(IssueListHexLocation location)
    {
        var glyph = new ShapePath { Width = 18, Height = 18, Stretch = Stretch.Uniform };
        _ = glyph.Bind(ShapePath.DataProperty, new DynamicResourceExtension("NfcEyeIconGeometry"));
        glyph.Classes.Add("issueHexEye");
        AutomationProperties.SetAccessibilityView(glyph, AccessibilityView.Raw);
        var eye = new Button
        {
            Content = glyph,
            Width = 32,
            Height = 32,
            MinWidth = 32,
            MinHeight = 32,
            Padding = new Thickness(0),
            Margin = new Thickness(-7, 0, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        eye.Classes.Add("issueHexButton");
        AutomationProperties.SetName(eye, $"{location.Tooltip} · {location.Label}");
        AutomationProperties.SetAutomationId(eye, "IssueList.ViewInHex");
        ToolTip.SetTip(eye, location.Tooltip);
        eye.Click += (_, e) => { e.Handled = true; location.Open(); };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("32,*") };
        row.Children.Add(eye);
        TextBlock label = Label(location.Label, "issueListTechnical");
        label.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(label, 1);
        row.Children.Add(label);
        return row;
    }
}
