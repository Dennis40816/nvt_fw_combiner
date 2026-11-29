using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Behaviors;

/// <summary>Commits General field edits on keyboard focus loss or Enter without delaying text binding.</summary>
public sealed class GeneralFieldCommitBehavior : AvaloniaObject
{
    /// <summary>Enables commit notifications on a General text field.</summary>
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<GeneralFieldCommitBehavior, TextBox, bool>("IsEnabled");

    static GeneralFieldCommitBehavior()
    {
        _ = IsEnabledProperty.Changed.AddClassHandler<TextBox>((box, args) =>
        {
            box.LostFocus -= OnLostFocus;
            box.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
            if (args.NewValue is true)
            {
                box.LostFocus += OnLostFocus;
                box.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Bubble, handledEventsToo: true);
            }
        });
    }

    /// <summary>Gets whether the field sends commit notifications.</summary>
    public static bool GetIsEnabled(TextBox box)
    {
        ArgumentNullException.ThrowIfNull(box);
        return box.GetValue(IsEnabledProperty);
    }

    /// <summary>Sets whether the field sends commit notifications.</summary>
    public static void SetIsEnabled(TextBox box, bool value)
    {
        ArgumentNullException.ThrowIfNull(box);
        _ = box.SetValue(IsEnabledProperty, value);
    }

    private static void OnLostFocus(object? sender, RoutedEventArgs args)
    {
        Commit((TextBox)sender!);
    }

    private static void OnKeyDown(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Enter) { Commit((TextBox)sender!); }
    }

    private static void Commit(TextBox box)
    {
        object? owner = box.GetSelfAndVisualAncestors().OfType<Control>()
            .Select(static control => control.DataContext)
            .FirstOrDefault(static context => context is MergePresentationViewModel or ReplacePresentationViewModel);
        if (owner is MergePresentationViewModel merge) { merge.CommitGeneralField(); }
        if (owner is ReplacePresentationViewModel replace) { replace.CommitGeneralField(); }
    }
}
