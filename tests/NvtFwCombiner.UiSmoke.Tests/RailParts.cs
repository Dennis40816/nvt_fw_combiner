using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Locates the parts of the shared rail controls through the page that hosts them.</summary>
internal static class RailParts
{
    /// <summary>Finds one named part of the Merge or Replace Build actions.</summary>
    internal static T BuildPart<T>(this Visual root, string page, string part)
        where T : Control
    {
        return Part<BuildActions, T>(root, page + "BuildActions", part);
    }

    /// <summary>Finds one named part of the Merge or Replace inspection status.</summary>
    internal static T InspectionPart<T>(this Visual root, string page, string part)
        where T : Control
    {
        return Part<InspectionStatusCard, T>(root, page + "InspectionStatus", part);
    }

    private static T Part<THost, T>(Visual root, string host, string part)
        where THost : Control
        where T : Control
    {
        return Assert.Single(
            root.GetVisualDescendants().OfType<THost>()
                .Where(control => control.Name == host)
                .SelectMany(static control => control.GetVisualDescendants().OfType<T>()),
            control => control.Name == part);
    }
}
