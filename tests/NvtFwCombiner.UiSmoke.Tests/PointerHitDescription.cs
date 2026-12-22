using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Text about a pointer hit, for the message of a pointer test that failed.</summary>
internal static class PointerHitDescription
{
    internal static string Ancestors(Visual? hit)
    {
        return string.Join(" / ", (hit?.GetVisualAncestors() ?? []).OfType<Control>()
            .Select(control => $"{control.GetType().Name}#{control.Name}[{string.Join(',', control.Classes)}]"));
    }
}
