using System.Globalization;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Published scalar values and source marks, without inspecting the source file.</summary>
internal sealed record IcFileChangeRow(string FieldId, string OldValue, string NewValue, string File, string Line)
{
    internal static IcFileChangeRow From(IcFileValueChange change)
    {
        return new(change.FieldId, RuleValueDisplay.Format(change.OldValue), RuleValueDisplay.Format(change.NewValue),
            change.Location.File, change.Location.Line?.ToString(CultureInfo.InvariantCulture) ?? "—");
    }
}
