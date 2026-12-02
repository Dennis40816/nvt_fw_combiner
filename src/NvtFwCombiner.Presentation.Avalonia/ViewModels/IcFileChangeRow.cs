using System.Globalization;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Published scalar values and source marks, without inspecting the source file.</summary>
internal sealed record IcFileChangeRow(string FieldId, string OldValue, string NewValue, string File, string Line)
{
    internal static IcFileChangeRow From(IcFileValueChange change)
    {
        return new(change.FieldId, Display(change.OldValue), Display(change.NewValue), change.Location.File,
            change.Location.Line?.ToString(CultureInfo.InvariantCulture) ?? "—");
    }

    private static string Display(RuleValue? value)
    {
        return value switch
        {
            RuleValue.Text text => text.Value,
            RuleValue.Number number => number.Value.ToString(CultureInfo.InvariantCulture),
            RuleValue.Flag flag => flag.Value ? "true" : "false",
            null => "—",
            _ => throw new ArgumentOutOfRangeException(nameof(value)),
        };
    }
}
