using System.Globalization;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Shared literal display of published scalars, independent of UI language.</summary>
internal static class RuleValueDisplay
{
    internal static string Format(RuleValue? value)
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
