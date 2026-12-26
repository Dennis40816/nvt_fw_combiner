using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Checks both source translations and the strings loaded by the shell.</summary>
public sealed partial class ShellTextResourceTests
{
    /// <summary>Translations may reorder arguments within a line but must preserve each use and format.</summary>
    [Fact]
    public void BothLanguagesSupplyTheSameKeysAndFormatArgumentsOnEachLine()
    {
        // Compare the files directly so a missing translation cannot pass through resource fallback.
        Dictionary<string, string> english = ReadResources("ShellText.resx");
        Dictionary<string, string> chinese = ReadResources("ShellText.zh-Hant.resx");
        Assert.NotEmpty(english);
        Assert.Equal(english.Keys.Order(StringComparer.Ordinal), chinese.Keys.Order(StringComparer.Ordinal));

        Assert.All(english.Keys, key =>
        {
            string original = english[key];
            string translation = chinese[key];
            Assert.Equal(Signature(original), Signature(translation));
            Assert.Equal(original, ShellTextResources.For(ShellLanguage.English).Get(key));
            Assert.Equal(translation, ShellTextResources.For(ShellLanguage.ChineseTraditional).Get(key));
        });
    }

    /// <summary>The lines between the title and the next step of a Settings message are facts written as a label and a value.</summary>
    [Theory]
    [InlineData("ShellText.resx", ": ", '.')]
    [InlineData("ShellText.zh-Hant.resx", "：", '。')]
    public void SettingsFactLinesAreLabelledAndCarryNoFullStop(string fileName, string separator, char fullStop)
    {
        Dictionary<string, string> resources = ReadResources(fileName);
        string[] facts = [.. resources.Where(static entry => SettingsKey().IsMatch(entry.Key) && entry.Value.Contains('\n'))
            .SelectMany(static entry => entry.Value.ReplaceLineEndings("\n").Split('\n')[1..^1]),
            resources["ReportSourceFacts"]];

        Assert.All(facts.Where(static fact => fact.Length > 0), fact =>
        {
            Assert.Contains(separator, fact, StringComparison.Ordinal);
            Assert.NotEqual(fullStop, fact[^1]);
        });
    }

    [GeneratedRegex("^(EventBuffer|Toolchain|Version|Settings)")]
    private static partial Regex SettingsKey();

    private static Dictionary<string, string> ReadResources(string fileName)
    {
        string path = RepositoryPaths.FromRepositoryRoot(
            "src", "NvtFwCombiner.Presentation.Avalonia", "Resources", fileName);
        return XDocument.Load(path).Root!.Elements("data").ToDictionary(
            entry => entry.Attribute("name")!.Value, entry => entry.Element("value")!.Value, StringComparer.Ordinal);
    }

    private static IEnumerable<string> Signature(string value)
    {
        Assert.NotEmpty(value);
        CompositeFormat format = CompositeFormat.Parse(value);
        object[] arguments = [.. Enumerable.Range(0, format.MinimumArgumentCount).Cast<object>()];
        _ = string.Format(CultureInfo.InvariantCulture, format, arguments);
        return value.Split('\n').Select(line => string.Concat(
            Placeholder().Matches(line).Select(match => match.Value).Order(StringComparer.Ordinal)));
    }

    [GeneratedRegex(@"\{\d+(?::[^}]+)?\}")]
    private static partial Regex Placeholder();
}
