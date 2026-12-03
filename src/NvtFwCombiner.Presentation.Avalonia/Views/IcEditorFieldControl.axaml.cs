using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

internal sealed partial class IcEditorFieldControl : UserControl
{
    public IcEditorFieldControl()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => BuildEditor();
    }

    internal Control? Editor => EditorHost.Content as Control;

    private void BuildEditor()
    {
        if (DataContext is not IcEditorField field)
        {
            EditorHost.Content = null;
            return;
        }
        Control editor;
        if (field.IsEditable && field.Choices.Count > 0)
        {
            var choice = new ComboBox
            {
                ItemsSource = field.Choices,
                ItemTemplate = new FuncDataTemplate<IcEditorChoice>((item, _) => new TextBlock { Text = item?.Label }),
                HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Stretch,
            };
            _ = choice.Bind(ComboBox.SelectedItemProperty, new Binding(nameof(IcEditorField.Choice)) { Mode = BindingMode.TwoWay });
            if (field.Source.Kind == IcFileFieldKind.Numeric)
            {
                choice.Classes.Add("technicalSelect");
            }
            editor = choice;
        }
        else if (field.IsEditable && field.Source.Kind == IcFileFieldKind.Flag)
        {
            var flag = new CheckBox();
            flag.Classes.Add("buildSettingChoice");
            _ = flag.Bind(CheckBox.IsCheckedProperty, new Binding(nameof(IcEditorField.Flag)) { Mode = BindingMode.TwoWay });
            editor = flag;
        }
        else
        {
            var input = new TextBox { IsReadOnly = !field.IsEditable };
            input.Classes.Add("buildSettingInput");
            if (field.IsEditable)
            {
                input.Classes.Add("editable");
            }
            if (field.Source.Kind == IcFileFieldKind.Numeric)
            {
                input.Classes.Add("icEditorNumber");
                var prefix = new TextBlock();
                prefix.Classes.Add("icEditorHexPrefix");
                _ = prefix.Bind(TextBlock.TextProperty, new Binding(nameof(IcEditorField.FixedPrefix)));
                input.InnerLeftContent = prefix;
                // Rewriting the box while the user types would clear its undo history.
                input.LostFocus += (_, _) => field.AbsorbTypedPrefix();
            }
            _ = input.Bind(TextBox.TextProperty, new Binding(nameof(IcEditorField.Draft)) { Mode = BindingMode.TwoWay });
            editor = input;
        }
        editor.MinHeight = 34;
        _ = editor.Bind(AutomationProperties.NameProperty, new Binding(nameof(IcEditorField.AccessibleName)));
        _ = editor.Bind(ToolTip.TipProperty, new Binding(nameof(IcEditorField.AccessibleName)));
        var restore = new MenuItem
        {
            Header = field.RestoreLabel,
            IsEnabled = field.IsEditable,
            Command = new AsyncRelayCommand(async () =>
            {
                if (Owner() is { } owner)
                {
                    await owner.RestoreFieldAsync(field.Id);
                }
            }),
        };
        editor.ContextMenu = new ContextMenu { ItemsSource = new[] { restore } };
        EditorHost.Content = editor;
    }

    private IcFileEditorViewModel? Owner()
    {
        return this.GetVisualAncestors().OfType<IcFileEditorModal>().FirstOrDefault()?.DataContext as IcFileEditorViewModel;
    }

    internal bool FocusEditor()
    {
        return Editor?.Focus(NavigationMethod.Tab) == true;
    }
}
