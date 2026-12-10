using System.Collections.Immutable;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NvtFwCombiner.Architecture.Tests.Metadata;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Compiled inheritance closes the gap in Core's AXAML and code-behind discovery.</summary>
public sealed partial class CompiledViewCoverageTests
{
    [GeneratedRegex(@"\$+@?""|@\$\$*""", RegexOptions.CultureInvariant)]
    private static partial Regex InterpolatedStringRegex();

    [GeneratedRegex(@"(?s)/\*.*?\*/|//[^\r\n]*|(?<q>""{3,}).*?\k<q>|@""(?:[^""]|"""")*""|""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'", RegexOptions.CultureInvariant)]
    private static partial Regex CommentsAndLiteralsRegex();

    [GeneratedRegex(@"\bnamespace\s+([\w.]+)", RegexOptions.CultureInvariant)]
    private static partial Regex NamespaceRegex();

    [GeneratedRegex(@"\bclass\s+(\w+)\s*:\s*(?:Avalonia\.Controls\.)?(Window|UserControl)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ViewClassRegex();

    internal static IEnumerable<DeclaredType> Views(IEnumerable<DeclaredType> inventory)
    {
        Dictionary<string, DeclaredType> types = inventory.GroupBy(item => item.Name, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        foreach (DeclaredType type in inventory)
        {
            HashSet<string> seen = new(StringComparer.Ordinal);
            string current = type.BaseType;
            while (current.Length != 0 && seen.Add(current))
            {
                current = MetadataReferenceWalker.Generic(current);
                if (current is "Avalonia.Controls.Window" or "Avalonia.Controls.UserControl") { yield return type; break; }
                current = types.TryGetValue(current, out DeclaredType? parent) ? parent.BaseType : "";
            }
        }
    }
    internal static HashSet<string> CoreViewSet(IEnumerable<KeyValuePair<string, string>> sources)
    {
        HashSet<string> result = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> source in sources)
        {
            if (source.Key.EndsWith(".axaml", StringComparison.Ordinal))
            {
                string? type = XDocument.Parse(source.Value).Root?.Attribute(XName.Get("Class", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value;
                if (type is not null) { _ = result.Add(type); }
            }
            else if (source.Key.EndsWith(".axaml.cs", StringComparison.Ordinal))
            {
                // Uncertain interpolated syntax cannot claim discovery; the host must reconcile it with Core.
                if (InterpolatedStringRegex().IsMatch(source.Value)) { continue; }
                string code = CommentsAndLiteralsRegex().Replace(source.Value, " ");
                Match ns = NamespaceRegex().Match(code);
                foreach (Match type in ViewClassRegex().Matches(code))
                {
                    _ = result.Add((ns.Success ? ns.Groups[1].Value + "." : "") + type.Groups[1].Value);
                }
            }
        }
        return result;
    }
    internal static void RequireCovered(IEnumerable<DeclaredType> inventory, ISet<string> measured)
    {
        DeclaredType[] missing = [.. Views(inventory).Where(item => !measured.Contains(item.Name)).OrderBy(item => item.Name, StringComparer.Ordinal)];
        IEnumerable<ArchitectureFinding> findings = missing.Select(type => ArchitectureBaseline.Finding("A3.UncoveredCompiledView", type.Project, type.Name, 1, "Core repo-health does not measure this compiled Window/UserControl; no debt exemption."));
        Assert.True(missing.Length == 0, string.Join("\n", missing.Select(type => "A3.UncoveredCompiledView: " + type.Name)) +
            "\nReady-to-paste finding JSON (diagnostic only; coverage cannot be waived by baseline):\n" + ArchitectureBaseline.Render(findings, new string('0', 40)));
    }
    /// <summary>Every compiled view, including non-AXAML descendants, must be measured by Core.</summary>
    [Fact]
    public void CurrentCompiledViewsAreCoveredByRepoHealth()
    {
        string sourceRoot = RepositoryPaths.FromRepositoryRoot("src");
        IEnumerable<KeyValuePair<string, string>> sources = Directory.EnumerateFiles(sourceRoot, "*.axaml", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(sourceRoot, "*.axaml.cs", SearchOption.AllDirectories))
            .Where(path => !path.Replace('\\', '/').Contains("/obj/", StringComparison.Ordinal) && !path.Replace('\\', '/').Contains("/bin/", StringComparison.Ordinal))
            .Select(path => new KeyValuePair<string, string>(path, File.ReadAllText(path)));
        RequireCovered(CompiledTypeInventoryTests.Inventory(AssemblyInventory.Load()), CoreViewSet(sources));
    }
    /// <summary>A missing AXAML view and a view behind an intermediate base both fail with their identity.</summary>
    [Theory]
    [InlineData("Window")]
    [InlineData("IntermediateView")]
    [InlineData("GenericIntermediateView")]
    public void UncoveredViewNamesRuleAndOffendingCompiledType(string scenario)
    {
        ImmutableArray<DeclaredType> inventory = CompiledTypeInventoryTests.Inventory([new("Fixture", "", Guid.Empty, MetadataFixtureBuilder.Create(scenario, "Fixture.Views.Missing"))]);
        string message = Assert.ThrowsAny<Exception>(() => RequireCovered(inventory, new HashSet<string>(StringComparer.Ordinal))).Message;
        Assert.Contains("A3.UncoveredCompiledView", message, StringComparison.Ordinal);
        Assert.Contains("A3.UncoveredCompiledView: Fixture.Views.Missing\n", message, StringComparison.Ordinal);
    }
    /// <summary>AXAML discovery and code-behind fallback cover legitimate views without a second line metric.</summary>
    [Fact]
    public void AxamlAndCodeBehindFallbackCoverViews()
    {
        Dictionary<string, string> sources = new(StringComparer.Ordinal)
        {
            ["Window.axaml"] = "<Window xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" x:Class=\"Fixture.Views.Window\" />",
            ["Control.axaml.cs"] = "namespace Fixture.Views; public class Control : UserControl {}",
        };
        ImmutableArray<DeclaredType> window = CompiledTypeInventoryTests.Inventory([new("Fixture", "", Guid.Empty, MetadataFixtureBuilder.Create("Window", "Fixture.Views.Window"))]);
        ImmutableArray<DeclaredType> control = CompiledTypeInventoryTests.Inventory([new("Fixture", "", Guid.Empty, MetadataFixtureBuilder.Create("View", "Fixture.Views.Control"))]);
        RequireCovered(window.Concat(control), CoreViewSet(sources));
    }
    /// <summary>Quoted or commented class text cannot enroll an uncovered compiled view.</summary>
    [Theory]
    [InlineData("// class Missing : Window {}")]
    [InlineData("/* class Missing : Window {} */")]
    [InlineData("var text = \"class Missing : Window {}\";")]
    [InlineData("var text = \"\"\"class Missing : Window {}\"\"\";")]
    [InlineData("var text = $\"{F(\"class Missing : Window {}\")}\";")]
    public void CommentAndStringFallbackCannotHideMissingView(string text)
    {
        HashSet<string> measured = CoreViewSet([new("Missing.axaml.cs", "namespace Fixture.Views; " + text)]);
        string message = Assert.ThrowsAny<Exception>(() => RequireCovered([new("Fixture", "Fixture.Views.Missing", "Avalonia.Controls.Window", false)], measured)).Message;
        Assert.Contains("A3.UncoveredCompiledView: Fixture.Views.Missing", message, StringComparison.Ordinal);
    }
}
