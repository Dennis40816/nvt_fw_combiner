using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;
using static NvtFwCombiner.ProfileContract.Tests.SavedRules.SavedRuleReaderTests;

namespace NvtFwCombiner.ProfileContract.Tests.SavedRules;

/// <summary>Checks adjacent migration coverage and refuses missing or malformed registry steps.</summary>
public sealed class SavedRuleMigrationTests
{
    /// <summary>A version bump without the adjacent migration must fail, even for a latest-version document.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void MissingMigrationCannotBeSkipped(int sourceVersion)
    {
        SavedRuleMigrationRegistry registry = new(2, []);
        YamlMapping document = WithVersion(ReadOriginal(), sourceVersion);

        SavedRuleDiagnostic error = Failure(registry.Upgrade(document, SavedRuleScope.UserRule), SavedRuleDiagnosticCode.MissingMigration);

        Assert.Equal("1->2", error.Subject);
    }

    /// <summary>Registered steps run in version order, independent of registration order.</summary>
    [Fact]
    public void EveryAdjacentMigrationRunsInOrder()
    {
        SavedRuleMigrationRegistry registry = new(3,
            [new SavedRuleMigration(2, ToThree), new SavedRuleMigration(1, ToTwo)]);

        YamlMapping document = Success(registry.Upgrade(ReadOriginal(), SavedRuleScope.UserRule));

        Assert.Equal(3, IcDocument.Integer(IcDocument.Required(document, "schema-version")));
        Assert.Equal("user-demo", IcDocument.Text(document, "rule"));
    }

    /// <summary>A migration cannot jump over a version.</summary>
    [Fact]
    public void MigrationVersionJumpIsRefused()
    {
        SavedRuleMigrationRegistry registry = new(2, [new SavedRuleMigration(1, ToThree)]);

        _ = Failure(registry.Upgrade(ReadOriginal(), SavedRuleScope.UserRule), SavedRuleDiagnosticCode.InvalidMigration);
    }

    /// <summary>Duplicate migration ownership fails rather than picking a step.</summary>
    [Fact]
    public void DuplicateMigrationIsRefused()
    {
        SavedRuleMigrationRegistry registry = new(2, [new SavedRuleMigration(1, ToTwo), new SavedRuleMigration(1, ToTwo)]);

        _ = Failure(registry.Upgrade(ReadOriginal(), SavedRuleScope.UserRule), SavedRuleDiagnosticCode.InvalidMigration);
    }

    private static YamlMapping ReadOriginal()
    {
        return Assert.IsType<YamlMapping>(Assert.IsType<IcFileResult<YamlNode>.Success>(RestrictedYamlReader.Read(SavedRuleV1Fixture.Text)).Value);
    }

    private static SavedRuleResult<YamlMapping> ToTwo(YamlMapping document)
    {
        return new SavedRuleResult<YamlMapping>(WithVersion(document, 2), []);
    }

    private static SavedRuleResult<YamlMapping> ToThree(YamlMapping document)
    {
        return new SavedRuleResult<YamlMapping>(WithVersion(document, 3), []);
    }

    private static YamlMapping WithVersion(YamlMapping document, int version)
    {
        return document with
        {
            Entries = [.. document.Entries.Select(entry => entry.Key.Text == "schema-version"
                ? entry with { Value = new YamlScalar(YamlScalarKind.Integer, version.ToString(System.Globalization.CultureInfo.InvariantCulture), entry.Value.Mark) }
                : entry)],
        };
    }
}
