using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Locates the parts of the shared Build actions through the page that hosts them.</summary>
internal static class BuildActionsParts
{
    /// <summary>Finds one named part of the Merge or Replace host.</summary>
    internal static T BuildPart<T>(this Visual root, string page, string part)
        where T : Control
    {
        return Assert.Single(
            root.GetVisualDescendants().OfType<BuildActions>()
                .Where(actions => actions.Name == page + "BuildActions")
                .SelectMany(static actions => actions.GetVisualDescendants().OfType<T>()),
            control => control.Name == part);
    }
}
