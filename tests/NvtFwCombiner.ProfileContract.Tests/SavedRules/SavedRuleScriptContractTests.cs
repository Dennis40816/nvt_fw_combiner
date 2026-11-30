// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Profiles.SavedRules;

namespace NvtFwCombiner.ProfileContract.Tests.SavedRules;

/// <summary>Protects the unreleased v1 script vocabulary and canonical round trips.</summary>
public sealed class SavedRuleScriptContractTests
{
    /// <summary>Every script property and exact global skip identity survives read/write/read.</summary>
    [Fact]
    public void ScriptDeclarationsRoundTripWithoutMigration()
    {
        string text = ScriptText("phase: \"post\"\n    sha256: \"" + new string('a', 64) +
            "\"\n    language: \"python\"\n    timeout: 123");
        text = text.Replace("pre: []", "skip-global-scripts:\n  -\n    name: \"global.py\"\n    sha256: \"" +
            new string('b', 64) + "\"\npre: []", StringComparison.Ordinal);
        SavedRuleDocument first = Assert.IsType<SavedRuleDocument>(SavedRuleReader.Read(text, SavedRuleScope.UserRule).Value);

        string canonical = Assert.IsType<string>(SavedRuleWriter.Write(first, SavedRuleScope.UserRule).Value);
        SavedRuleDocument second = Assert.IsType<SavedRuleDocument>(SavedRuleReader.Read(canonical, SavedRuleScope.UserRule).Value);
        SavedRuleStep.Script script = Assert.IsType<SavedRuleStep.Script>(second.Steps[^1]);

        Assert.Equal("post", script.Phase);
        Assert.Equal(new string('a', 64), script.Sha256);
        Assert.Equal("python", script.Language);
        Assert.Equal(123, script.TimeoutSeconds);
        Assert.Equal(new SavedRuleSkippedScript("global.py", new string('b', 64)), Assert.Single(second.SkippedGlobalScripts));
        Assert.Equal(canonical, SavedRuleWriter.Write(second, SavedRuleScope.UserRule).Value);
        Assert.Equal(1, second.SchemaVersion);
    }

    /// <summary>A pre script retains its explicit input slot rather than selecting the first input.</summary>
    [Fact]
    public void PreScriptRetainsSelectedInputSlot()
    {
        SavedRuleDocument document = Assert.IsType<SavedRuleDocument>(SavedRuleReader.Read(
            ScriptText("phase: \"pre\"\n    input: \"source\""), SavedRuleScope.UserRule).Value);

        string canonical = Assert.IsType<string>(SavedRuleWriter.Write(document, SavedRuleScope.UserRule).Value);
        SavedRuleDocument reloaded = Assert.IsType<SavedRuleDocument>(SavedRuleReader.Read(canonical, SavedRuleScope.UserRule).Value);

        Assert.Equal("source", Assert.IsType<SavedRuleStep.Script>(reloaded.Steps[^1]).InputSlot);
    }

    /// <summary>Unsupported phase, identity, language, timeouts and unknown fields never load.</summary>
    [Theory]
    [InlineData("phase: \"global\"")]
    [InlineData("sha256: \"short\"")]
    [InlineData("sha256: \"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA\"")]
    [InlineData("language: \"shell\"")]
    [InlineData("timeout: 0")]
    [InlineData("timeout: 601")]
    [InlineData("timeout: \"60\"")]
    [InlineData("input: null")]
    [InlineData("arbitrary: true")]
    public void MalformedScriptPropertiesAreRefused(string property)
    {
        SavedRuleResult<SavedRuleDocument> result = SavedRuleReader.Read(ScriptText(property), SavedRuleScope.UserRule);

        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.Contains(result.Diagnostics, static issue => issue.Severity == SavedRuleDiagnosticSeverity.Error);
    }

    private static string ScriptText(string property)
    {
        return SavedRuleV1Fixture.Text.Replace("name: \"adjust-header\"", "name: \"adjust.py\"\n    " + property, StringComparison.Ordinal);
    }
}
