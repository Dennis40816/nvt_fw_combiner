using System.Collections.Immutable;
using NvtFwCombiner.Architecture.Tests.Metadata;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Compiled metadata debt has individual, stable identities and only shrinks.</summary>
public sealed class ArchitectureBaselineTests
{
    private static ArchitectureFinding Example(string symbol = "Fixture.Owner::Old()", int count = 2)
    {
        return ArchitectureBaseline.Finding("A2.ControlViewModels", "Fixture", symbol, count, "Reviewed fixture debt.");
    }
    /// <summary>The enrollment branch uses exact census; an explicitly supplied base enables the ratchet.</summary>
    [Fact]
    public void BaselineUsesExplicitBaseAndCanonicalData()
    {
        string json = ArchitectureBaseline.ReadData("architecture-baseline.json");
        ImmutableArray<ArchitectureFinding> findings = ArchitectureBaseline.Read(json);
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(json);
        ArchitectureBaseline.EqualText(ArchitectureBaseline.Render(findings, document.RootElement.GetProperty("snapshotCommit").GetString()
            ?? throw new InvalidDataException("Baseline.Envelope: snapshotCommit")), json, "architecture-baseline.json");
        string? baseRef = Environment.GetEnvironmentVariable("NFC_ARCHITECTURE_BASELINE_BASE_REF");
        if (baseRef is not null) { ArchitectureBaseline.Ratchet(findings, baseRef, ArchitectureBaseline.GitBaseline); }
    }
    /// <summary>Improvement elsewhere cannot finance a new or increased allowance.</summary>
    [Theory]
    [InlineData("new", "Baseline.NewFinding")]
    [InlineData("increase", "Baseline.IncreasedFinding")]
    [InlineData("rename", "Baseline.NewFinding")]
    [InlineData("borrow", "Baseline.InvalidFinding")]
    [InlineData("ambiguous", "Baseline.AmbiguousIdentity")]
    public void RatchetRejectsGrowthAndIdentitySubstitution(string scenario, string rule)
    {
        ArchitectureFinding old = Example();
        ArchitectureFinding changed = scenario switch
        {
            "increase" => old with { Count = 3 },
            "borrow" => old with { Symbol = "Fixture.Owner::Unrelated()" },
            "rename" => Example("Fixture.Owner::Renamed()"),
            _ => Example("Fixture.Owner::New()"),
        };
        ArchitectureFinding[] current = scenario == "ambiguous" ? [changed, changed] : [changed];
        Dictionary<string, string> fixtures = new(StringComparer.Ordinal) { ["base"] = ArchitectureBaseline.Render([old], new string('1', 40)) };
        string message = Assert.Throws<InvalidDataException>(() => ArchitectureBaseline.Ratchet(current, "base", reference => fixtures.GetValueOrDefault(reference))).Message;
        Assert.Contains(rule, message, StringComparison.Ordinal);
        Assert.Contains(changed.Symbol, message, StringComparison.Ordinal);
    }
    /// <summary>A missing base file is never an implicit bootstrap allowance.</summary>
    [Theory]
    [InlineData("missing")]
    [InlineData("")]
    public void RatchetRejectsMissingBaseFile(string reference)
    {
        string message = Assert.Throws<InvalidDataException>(() => ArchitectureBaseline.Ratchet([Example()], reference, _ => null)).Message;
        Assert.Contains("Baseline.MissingBase", message, StringComparison.Ordinal);
        Assert.Contains(ArchitectureBaseline.RelativePath, message, StringComparison.Ordinal);
    }
    /// <summary>Resolved debt must be removed or reduced from the current file.</summary>
    [Theory]
    [InlineData(0, "Baseline.StaleFinding")]
    [InlineData(1, "Baseline.Census")]
    public void CensusRejectsStaleOrUnreducedEntries(int count, string rule)
    {
        ArchitectureFinding[] actual = count == 0 ? [] : [Example(count: count)];
        string message = string.Join("\n", ArchitectureBaseline.Differences(actual, [Example()]));
        Assert.Contains(rule, message, StringComparison.Ordinal);
        Assert.Contains("Fixture.Owner::Old()", message, StringComparison.Ordinal);
    }
    /// <summary>Removed identities and smaller per-finding counts pass the base ratchet.</summary>
    [Fact]
    public void RatchetAcceptsRemovalAndReducedCounts()
    {
        string previous = ArchitectureBaseline.Render([Example(), Example("Fixture.Other::Old()")], new string('1', 40));
        ArchitectureBaseline.Ratchet([Example(count: 1)], "base", _ => previous);
        ArchitectureBaseline.Ratchet([], "base", _ => previous);
    }
    /// <summary>Line-ending noise is ignored while the first real data difference is reported.</summary>
    [Fact]
    public void DataComparisonNamesFirstDifferentLine()
    {
        ArchitectureBaseline.EqualText("first\nsecond\n", "first\r\nsecond\r\n", "fixture.json");
        string message = Assert.ThrowsAny<Exception>(() => ArchitectureBaseline.EqualText("first\nsecond", "first\nchanged", "fixture.json")).Message;
        Assert.Contains("Baseline.DataOrder", message, StringComparison.Ordinal);
        Assert.Contains("fixture.json, first differing line 2", message, StringComparison.Ordinal);
    }
    /// <summary>Delegate-cache ordinals are internal evidence and never change logical fingerprints or counts.</summary>
    [Fact]
    public void DelegateCacheOrdinalsDoNotChangeFindingIdentity()
    {
        ArchitectureFinding[] first = [.. CompiledMetadataBoundaryTests.Census(MetadataReferenceWalker.Read(MetadataFixtureBuilder.Create("DelegateCache", cacheOrdinal: 1, cacheCount: 2)))];
        ArchitectureFinding[] changed = [.. CompiledMetadataBoundaryTests.Census(MetadataReferenceWalker.Read(MetadataFixtureBuilder.Create("DelegateCache", cacheOrdinal: 987, cacheCount: 2)))];
        Assert.NotEmpty(first);
        Assert.Contains(first, item => item.Symbol.Contains("Probe() [delegate-cache]", StringComparison.Ordinal));
        Assert.Equal(first, changed);
        Assert.Equal(2, Assert.Single(first, item => item.Symbol.Contains("[delegate-cache]", StringComparison.Ordinal)).Count);
        Assert.All(first, item => Assert.DoesNotContain("<>9__", item.Symbol, StringComparison.Ordinal));
    }
    /// <summary>Assembly relocation cannot borrow the old allowance for an otherwise identical member.</summary>
    [Fact]
    public void AssemblyRelocationChangesIdentityAndFailsRatchet()
    {
        string owner = MetadataFixtureBuilder.Presentation + ".Controls.ForbiddenControl";
        ArchitectureFinding[] old = [.. CompiledMetadataBoundaryTests.Census(MetadataReferenceWalker.Read(MetadataFixtureBuilder.Create("Control", owner, "Original")))];
        ArchitectureFinding[] moved = [.. CompiledMetadataBoundaryTests.Census(MetadataReferenceWalker.Read(MetadataFixtureBuilder.Create("Control", owner, "Moved")))];
        Assert.All(moved, item => Assert.Equal("Moved", item.Project));
        string message = Assert.Throws<InvalidDataException>(() => ArchitectureBaseline.Ratchet(moved, "base", _ => ArchitectureBaseline.Render(old, new string('1', 40)))).Message;
        Assert.Contains("Baseline.NewFinding", message, StringComparison.Ordinal);
        Assert.Contains(owner, message, StringComparison.Ordinal);
    }
    /// <summary>File-local compiler prefixes are not debt identity; collisions remain ambiguous.</summary>
    [Fact]
    public void FileLocalNamesDoNotChangeFingerprintOrHideAmbiguity()
    {
        ArchitectureFinding first = Example("Fixture.<First_cs>F123abc__Owner::Old()");
        ArchitectureFinding renamed = Example("Fixture.<Renamed_cs>F987def__Owner::Old()");
        Assert.Equal(first, renamed);
        Assert.Equal("Fixture.Owner::Old()", first.Symbol);
        string message = Assert.Throws<InvalidDataException>(() => ArchitectureBaseline.Ratchet([first, renamed], "base", _ => ArchitectureBaseline.Render([first], new string('1', 40)))).Message;
        Assert.Contains("Baseline.AmbiguousIdentity", message, StringComparison.Ordinal);
        Assert.Contains(first.Symbol, message, StringComparison.Ordinal);
    }
    /// <summary>Malformed or unsupported debt cannot enter the ratchet through hand-edited data.</summary>
    [Theory]
    [InlineData("count")]
    [InlineData("owner")]
    [InlineData("date")]
    [InlineData("reason")]
    [InlineData("fingerprint")]
    [InlineData("generated")]
    [InlineData("rule")]
    public void InvalidFindingNamesRuleAndSymbol(string scenario)
    {
        ArchitectureFinding finding = scenario switch
        {
            "count" => Example() with { Count = 0 },
            "owner" => Example() with { Owner = "" },
            "date" => Example() with { RemovalDate = "later" },
            "reason" => Example() with { Reason = "" },
            "fingerprint" => Example() with { Fingerprint = "token-123" },
            "generated" => Example("Fixture.Owner::<>9__123_0"),
            _ => Example() with { Rule = "unsupported" },
        };
        string message = Assert.Throws<InvalidDataException>(() => ArchitectureBaseline.Read(ArchitectureBaseline.Render([finding], new string('1', 40)))).Message;
        Assert.Contains("Baseline.InvalidFinding", message, StringComparison.Ordinal);
        Assert.Contains(finding.Symbol, message, StringComparison.Ordinal);
    }
    /// <summary>Only the six-field compiled-metadata envelope is accepted.</summary>
    [Theory]
    [InlineData("measurementVersion", "compiled-metadata-v1", "roslyn-physical-v1")]
    [InlineData("schemaVersion", "\"schemaVersion\": 1", "\"schemaVersion\": 2")]
    [InlineData("entities", "\"entities\": []", "\"entities\": [{}]")]
    [InlineData("limits", "\"limits\": {}", "\"limits\": {\"count\":100}")]
    [InlineData("extra", "\"limits\": {}", "\"extra\": {},\"limits\": {}")]
    public void InvalidEnvelopeNamesRuleAndDataFile(string scenario, string before, string after)
    {
        string json = ArchitectureBaseline.Render([Example()], new string('1', 40)).Replace(before, after, StringComparison.Ordinal);
        string message = Assert.Throws<InvalidDataException>(() => ArchitectureBaseline.Read(json)).Message;
        Assert.Contains("Baseline.Envelope", message, StringComparison.Ordinal);
        Assert.Contains("architecture-baseline", message, StringComparison.Ordinal);
        Assert.NotEmpty(scenario);
    }
}
