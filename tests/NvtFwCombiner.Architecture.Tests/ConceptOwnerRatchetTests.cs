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

    /// <summary>Merge diagnosis cannot add snapshot fields beyond the existing AB readiness consumer.</summary>
    [Fact]
    public void MergeSessionSnapshotHasNoPresentationFieldCopy()
    {
        Regex field = new(@"\bprivate\s+(?:readonly\s+)?ActiveSessionSnapshot\??\s+(\w+)\s*[;=]",
            RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));
        string source = string.Join('\n', Directory.EnumerateFiles(
            Path.Combine(Root.FullName, "src/NvtFwCombiner.Presentation.Avalonia/ViewModels"),
            "MergePresentationViewModel*.cs").Select(File.ReadAllText));

        Assert.Equal(["_abMergeReadinessSession"], field.Matches(source).Select(static match => match.Groups[1].Value));
        Assert.Equal(2, field.Count(source + "private ActiveSessionSnapshot? duplicate;"));
    }

    /// <summary>IC and V2 cannot restore separate unknown input selection diagnostics.</summary>
    [Fact]
    public void UnknownInputSelectionKeepsOneCompilerOwner()
    {
        string profiles = ReadProfileSources();
        const string diagnostic = "Input selection names unknown slot";
        Assert.Equal(1, CountOccurrences(profiles, diagnostic));
        Assert.Equal(2, CountOccurrences(profiles + diagnostic, diagnostic));
        Assert.DoesNotContain("requested.Any(id => !contract.Inputs.Any", ReadText(
            "src/NvtFwCombiner.Profiles/IcFiles/IcContractProjector.Dynamic.InputSelection.cs"), StringComparison.Ordinal);
    }

    /// <summary>Runtime mapping order retains one admission diagnostic and cannot restore the IC special case.</summary>
    [Fact]
    public void RuntimeProcessorOrderingKeepsOneAdmissionRule()
    {
        string profiles = ReadProfileSources();
        const string diagnostic = "profile.v2.runtime-reference-replace.processor-order-invalid";
        Assert.Equal(1, CountOccurrences(profiles, diagnostic));
        Assert.Equal(2, CountOccurrences(profiles + diagnostic, diagnostic));
        Assert.DoesNotContain("mapping.Sequence == int.MaxValue", profiles, StringComparison.Ordinal);
    }

    /// <summary>Bank attribution cannot restore a second constructor or physical-context state.</summary>
    [Fact]
    public void BankAttributionKeepsOneResolvedMapConstructionPath()
    {
        string source = ReadText("src/NvtFwCombiner.Application/MemoryLayout/MemoryLayoutModels.cs") +
            ReadText("src/NvtFwCombiner.Application/MemoryLayout/MemoryLayoutBankRegion.PhysicalContext.cs");
        const string constructor = "internal MemoryLayoutBankRegion(";
        Assert.Equal(1, CountOccurrences(source, constructor));
        Assert.Equal(2, CountOccurrences(source + constructor, constructor));
        Assert.DoesNotContain("LocalPhysicalContext", source, StringComparison.Ordinal);
        Assert.DoesNotContain("IPhysicalCompilationContext local", source, StringComparison.Ordinal);
    }

    /// <summary>Bank lowering cannot restore copies of the shared admission checks.</summary>
    [Theory]
    [InlineData("Selected banks must share the same source bindings.")]
    [InlineData("One or two selected banks are required.")]
    [InlineData("Selected banks must be unique canonical A/B instances.")]
    [InlineData("AB native IC count Read {(count is null ?")]
    public void BankLoweringReusesItsAdmissionOwner(string diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        string profiles = ReadProfileSources();
        Assert.DoesNotContain(diagnostic, ReadText(
            "src/NvtFwCombiner.Profiles/IcFiles/IcRuleCompiler.BankReplace.Reference.cs"),
            StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(profiles, diagnostic));
        Assert.Equal(2, CountOccurrences(profiles + diagnostic, diagnostic));
    }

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
        string source = ReadText("src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwarePublication.MapBound.cs");
        Assert.DoesNotContain("CompiledInputArtifactClass.Auxiliary", source, StringComparison.Ordinal);
        Assert.DoesNotContain("row.Publication.Selections[0]", source, StringComparison.Ordinal);
    }

    /// <summary>The ratchet covers the measured concepts, so nobody can drop one without editing this test.</summary>
    [Fact]
    public void BaselineNamesTheMeasuredConcepts()
    {
        Assert.Equal(["hex", "path-guard", "region-kind", "sha256", "sha256-digest"], ReadBaseline().Keys.Order(StringComparer.Ordinal));
    }

    /// <summary>No source file adds a use of a measured concept beyond its recorded count.</summary>
    [Theory]
    [InlineData("sha256")]
    [InlineData("sha256-digest")]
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

    /// <summary>Inline, inverted, composed and regex digest copies exceed an unlisted file's zero allowance.</summary>
    [Theory]
    [InlineData("value.Length == 64 && value.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f'))")]
    [InlineData("value.Length != 64 || value.Any(c => c is not (>= '0' and <= '9') and not (>= 'a' and <= 'f'))")]
    [InlineData("value is { Length: 64 } && value.All(char.IsAsciiHexDigit)")]
    [InlineData("value.Length == 64 && value.IndexOfAnyExcept(\"0123456789abcdef\") < 0")]
    [InlineData("value.Length != 64 || value.Any(c => !Uri.IsHexDigit(c) || char.IsUpper(c))")]
    [InlineData("hash.Length != SHA256.HashSizeInBytes * 2 || hash.Any(c => c is not (>= 'a' and <= 'f'))")]
    [InlineData("hash.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f')) && hash.Length == 64")]
    [InlineData("UserScriptIdentity.IsValidSha256(hash) && string.Equals(hash, hash.ToLowerInvariant(), StringComparison.Ordinal)")]
    [InlineData("Regex.IsMatch(hash, \"^[0-9a-f]{64}$\")")]
    [InlineData("value.Length is 64 && value.All(char.IsAsciiHexDigit)")]
    [InlineData("value.Length is not 64 || value.Any(c => !char.IsAsciiHexDigit(c))")]
    [InlineData("hash.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f')) && hash.Length is 64")]
    [InlineData("!UserScriptIdentity.IsValidSha256(entry.Sha256) || entry.Sha256.Any(char.IsAsciiLetterUpper)")]
    public void InlineDigestCopiesExceedUnlistedFileAllowance(string source)
    {
        Concept baseline = ReadBaseline()["sha256-digest"];
        Regex pattern = new(baseline.Pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));

        Assert.True(pattern.Count(source) > baseline.Files.GetValueOrDefault("src/InlineDigestCopy.cs"));
    }

    /// <summary>Hashing through either platform entry point exceeds an unlisted file's zero allowance.</summary>
    [Theory]
    [InlineData("SHA256.HashData(bytes)")]
    [InlineData("CryptographicOperations.HashData(algorithm, bytes)")]
    [InlineData("await CryptographicOperations.HashDataAsync(algorithm, stream, token)")]
    public void InlineHashingExceedsUnlistedFileAllowance(string source)
    {
        Concept baseline = ReadBaseline()["sha256"];
        Regex pattern = new(baseline.Pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));

        Assert.True(pattern.Count(source) > baseline.Files.GetValueOrDefault("src/InlineHash.cs"));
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
