using System.Collections.Immutable;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Vendor arguments retain the literal scalar display.</summary>
public sealed class RuleValueDisplayTests
{
    /// <summary>Text, invariant integers, lowercase flags and absent values share one display owner.</summary>
    [Fact]
    public void VendorArgumentsUseLiteralScalarText()
    {
        RuleValue?[] values = [null, new RuleValue.Text("literal"), new RuleValue.Number(-1234),
            new RuleValue.Flag(true), new RuleValue.Flag(false)];
        string[] expected = ["—", "literal", "-1234", "true", "false"];
        var words = new VendorOptionsText(ShellLanguage.English);
        for (int index = 0; index < values.Length; index++)
        {
            RuleValue? value = values[index];
            Assert.Equal(expected[index], RuleValueDisplay.Format(value));
            if (value is not null)
            {
                var message = new UiPortMessage("literal", new Dictionary<string, RuleValue>
                {
                    ["value"] = value,
                }.ToImmutableDictionary());
                Assert.Equal("literal · value: " + expected[index], words.Message(message));
            }
        }
    }
}
