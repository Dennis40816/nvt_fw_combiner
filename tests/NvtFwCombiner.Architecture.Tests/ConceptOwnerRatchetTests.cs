using System.Text.Json;
using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>
/// Stops new copies of a shared concept. Each concept in docs/architecture/concept-owner-baselines.json has a
/// pattern and a per-file count of today's inline uses. A file may keep its count or lower it. A file that is not
/// listed may not use the pattern. See docs/architecture/concept-owners.md.
/// </summary>
public sealed class ConceptOwnerRatchetTests
{
    private const string BaselinePath = "docs/architecture/concept-owner-baselines.json";

    /// <summary>The catalog cannot restore the input-selection policy moved to the shared Profiles owner.</summary>
    [Fact]
    public void CatalogCannotRestoreItsPrivateInputSelectionPolicy()
    {
        Assert.DoesNotContain("bool IsNotAnInput(", ReadText("src/NvtFwCombiner.Profiles/IcFiles/IcCatalogProjector.cs"),
            StringComparison.Ordinal);
    }

    /// <summary>AB declarations cannot restore a second classifier or a first-selection contract policy.</summary>
    [Fact]
    public void AbDeclarationsReuseMapBoundSelectionAndAuxiliaryOwners()
    {
        string source = ReadText("src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.AbAuthoring.cs");
        Assert.DoesNotContain("CompiledInputArtifactClass.Auxiliary", source, StringComparison.Ordinal);
        Assert.DoesNotContain("row.Publication.Selections[0]", source, StringComparison.Ordinal);
    }

    /// <summary>The ratchet covers the measured concepts, so nobody can drop one without editing this test.</summary>
    [Fact]
    public void BaselineNamesTheMeasuredConcepts()
    {
        Assert.Equal(["hex", "path-guard", "region-kind", "sha256"], ReadBaseline().Keys.Order(StringComparer.Ordinal));
    }

    /// <summary>No source file adds a use of a measured concept beyond its recorded count.</summary>
    [Theory]
    [InlineData("sha256")]
    [InlineData("hex")]
    [InlineData("path-guard")]
    [InlineData("region-kind")]
    public void ConceptUseDoesNotGrow(string concept)
    {
        Concept baseline = ReadBaseline()[concept];
        Regex pattern = new(baseline.Pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));
        string source = Path.Combine(Root.FullName, "src");
        List<string> grown = [];
        foreach (string path in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(Root.FullName, path).Replace('\\', '/');
            if (relative.Contains("/obj/", StringComparison.Ordinal) || relative.Contains("/bin/", StringComparison.Ordinal))
            {
                continue;
            }

            int count = pattern.Count(File.ReadAllText(path));
            int allowed = baseline.Files.GetValueOrDefault(relative);
            if (count > allowed)
            {
                grown.Add($"{relative}: {count} uses, baseline {allowed}");
            }
        }

        Assert.True(
            grown.Count == 0,
            $"Concept '{concept}' ({baseline.Description}). Owner: {baseline.Owner} " +
            "Reuse or extend that owner instead of adding another inline use. " +
            "Lower a count in " + BaselinePath + " when you remove a use; never raise it.\n" +
            string.Join('\n', grown.Order(StringComparer.Ordinal)));
    }

    private static Dictionary<string, Concept> ReadBaseline()
    {
        using JsonDocument document = JsonDocument.Parse(ReadText(BaselinePath));
        Dictionary<string, Concept> concepts = new(StringComparer.Ordinal);
        foreach (JsonProperty property in document.RootElement.GetProperty("concepts").EnumerateObject())
        {
            JsonElement value = property.Value;
            Dictionary<string, int> files = value.GetProperty("files").EnumerateObject()
                .ToDictionary(file => file.Name, file => file.Value.GetInt32(), StringComparer.Ordinal);
            concepts.Add(
                property.Name,
                new Concept(
                    value.GetProperty("description").GetString()!,
                    value.GetProperty("pattern").GetString()!,
                    value.GetProperty("owner").GetString()!,
                    files));
        }

        return concepts;
    }

    private sealed record Concept(string Description, string Pattern, string Owner, Dictionary<string, int> Files);
}
