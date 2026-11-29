using System.Text;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;

namespace NvtFwCombiner.ProfileContract.Tests.SavedRules;

/// <summary>Protects strict admission and the permanent new-format v1 compatibility witness.</summary>
public sealed class SavedRuleReaderTests
{
    /// <summary>The original v1 document must remain readable through every future migration chain.</summary>
    [Fact]
    public void OriginalNewFormatV1SampleAlwaysLoads()
    {
        SavedRuleDocument document = Success(SavedRuleReader.Read(SavedRuleV1Fixture.Text, SavedRuleScope.UserRule));

        Assert.Equal(SavedRuleMigrationRegistry.CurrentVersion, document.SchemaVersion);
        Assert.Equal("user-demo", document.RuleId);
        Assert.Equal("DEMO-IC", document.IcId);
        Assert.Equal("merge-demo", document.BaseRuleId);
        Assert.Equal(new SavedRuleValue("enable-patch", IcFactValue.Boolean(true)), Assert.Single(document.Settings));
        Assert.Equal(new SavedRuleInput("source", "input.bin"), Assert.Single(document.Inputs));
        Assert.Empty(document.Pre);
        Assert.Empty(document.Post);
        Type[] expectedKinds = [typeof(SavedRuleStep.BuiltIn), typeof(SavedRuleStep.Script)];
        Assert.Equal(expectedKinds, document.Steps.Select(static step => step.GetType()));
        SavedRuleStep.Script script = Assert.IsType<SavedRuleStep.Script>(document.Steps[^1]);
        SavedRuleValue[] expectedParameters = [new SavedRuleValue("count", IcFactValue.Integer(7)), new SavedRuleValue("label", IcFactValue.String("demo"))];
        Assert.Equal("adjust-header", script.Name);
        Assert.Equal(expectedParameters, script.Parameters);
    }

    /// <summary>Canonical text round-trips byte for byte with LF and a final newline.</summary>
    [Fact]
    public void CanonicalRoundTripIsByteStable()
    {
        SavedRuleDocument document = Success(SavedRuleReader.Read(SavedRuleV1Fixture.Text, SavedRuleScope.UserRule));
        string first = Success(SavedRuleWriter.Write(document, SavedRuleScope.UserRule));
        string second = Success(SavedRuleWriter.Write(Success(SavedRuleReader.Read(first, SavedRuleScope.UserRule)), SavedRuleScope.UserRule));

        Assert.Equal(Encoding.UTF8.GetBytes(first), Encoding.UTF8.GetBytes(second));
        Assert.DoesNotContain('\r', first);
        Assert.EndsWith("\n", first, StringComparison.Ordinal);
    }

    /// <summary>Field and keyed collection order cannot change canonical output.</summary>
    [Fact]
    public void CanonicalWriterOrdersKeyedCollectionsAndPreservesSteps()
    {
        SavedRuleDocument document = Success(SavedRuleReader.Read(SavedRuleV1Fixture.Text, SavedRuleScope.UserRule));
        SavedRuleDocument reordered = document with
        {
            Inputs = [new SavedRuleInput("z", "z.bin"), new SavedRuleInput("a", "a.bin")],
            Settings = [new SavedRuleValue("z", IcFactValue.String("z")), new SavedRuleValue("a", IcFactValue.Integer(1))],
        };
        SavedRuleDocument reversed = reordered with { Inputs = [.. reordered.Inputs.Reverse()], Settings = [.. reordered.Settings.Reverse()] };

        Assert.Equal(Success(SavedRuleWriter.Write(reordered, SavedRuleScope.UserRule)), Success(SavedRuleWriter.Write(reversed, SavedRuleScope.UserRule)));
        Assert.Equal(document.Steps, reversed.Steps);
    }

    /// <summary>Unknown fields are rejected at the root and inside step declarations.</summary>
    [Theory]
    [InlineData("pre: []", "unexpected: true\npre: []")]
    [InlineData("fill: \"0xff\"", "fill: \"0xff\"\n    unexpected: true")]
    public void UnknownFieldsAreRefused(string before, string after)
    {
        SavedRuleDiagnostic error = Failure(SavedRuleReader.Read(SavedRuleV1Fixture.Text.Replace(before, after, StringComparison.Ordinal), SavedRuleScope.UserRule), SavedRuleDiagnosticCode.UnknownField);

        Assert.Contains("unexpected", error.Subject, StringComparison.Ordinal);
    }

    /// <summary>A missing version is never guessed.</summary>
    [Fact]
    public void MissingVersionIsRefused()
    {
        _ = Failure(SavedRuleReader.Read(SavedRuleV1Fixture.Text.Replace("schema-version: 1\n", string.Empty, StringComparison.Ordinal), SavedRuleScope.UserRule), SavedRuleDiagnosticCode.MissingSchemaVersion);
    }

    /// <summary>A newer schema has its own typed failure.</summary>
    [Fact]
    public void NewerVersionIsRefused()
    {
        string text = SavedRuleV1Fixture.Text.Replace("schema-version: 1", FormattableString.Invariant($"schema-version: {SavedRuleMigrationRegistry.CurrentVersion + 1}"), StringComparison.Ordinal);

        _ = Failure(SavedRuleReader.Read(text, SavedRuleScope.UserRule), SavedRuleDiagnosticCode.NewerSchemaVersion);
    }

    /// <summary>Duplicate declarations and keys fail rather than overwriting an earlier value.</summary>
    [Theory]
    [InlineData("rule: \"user-demo\"", "rule: \"user-demo\"\nrule: \"duplicate\"", (int)SavedRuleDiagnosticCode.InvalidYaml)]
    [InlineData("id: \"label\"", "id: \"count\"", (int)SavedRuleDiagnosticCode.DuplicateId)]
    [InlineData("value: true", "value: null", (int)SavedRuleDiagnosticCode.InvalidField)]
    [InlineData("schema-version: 1", "schema-version: \"1\"", (int)SavedRuleDiagnosticCode.InvalidSchemaVersion)]
    [InlineData("schema-version: 1", "schemaVersion: \"2.0\"", (int)SavedRuleDiagnosticCode.LegacyFormatUnsupported)]
    public void InvalidDeclarationsAreRefused(string before, string after, int expectedCode)
    {
        _ = Failure(SavedRuleReader.Read(SavedRuleV1Fixture.Text.Replace(before, after, StringComparison.Ordinal), SavedRuleScope.UserRule), (SavedRuleDiagnosticCode)expectedCode);
    }

    /// <summary>External code cannot grant script authority through a document claim.</summary>
    [Theory]
    [InlineData("pre")]
    [InlineData("steps")]
    [InlineData("post")]
    public void ScriptOutsideUserScopeIsRefused(string phase)
    {
        SavedRuleDocument document = Success(SavedRuleReader.Read(SavedRuleV1Fixture.Text, SavedRuleScope.UserRule));
        SavedRuleStep.Script script = Assert.IsType<SavedRuleStep.Script>(document.Steps[^1]);
        SavedRuleDocument phased = document with
        {
            Pre = phase == "pre" ? [script] : [],
            Steps = phase == "steps" ? [script] : [],
            Post = phase == "post" ? [script] : [],
        };
        string text = Success(SavedRuleWriter.Write(phased, SavedRuleScope.UserRule));

        SavedRuleDiagnostic error = Failure(SavedRuleReader.Read(text, SavedRuleScope.BuiltInRule), SavedRuleDiagnosticCode.ScriptOutsideUserRule);

        Assert.Equal("adjust-header", error.Subject);
        Assert.Equal(SavedRuleDiagnosticClass.NoOutput, error.Classification);
        Assert.Equal(SavedRuleDiagnosticSeverity.Error, error.Severity);
    }

    /// <summary>Required identity and phase fields cannot disappear silently.</summary>
    [Theory]
    [InlineData("rule: \"user-demo\"\n")]
    [InlineData("ic: \"DEMO-IC\"\n")]
    [InlineData("layout: \"flash\"\n")]
    [InlineData("pre: []\n")]
    [InlineData("post: []\n")]
    public void MissingRequiredFieldsAreRefused(string field)
    {
        _ = Failure(SavedRuleReader.Read(SavedRuleV1Fixture.Text.Replace(field, string.Empty, StringComparison.Ordinal), SavedRuleScope.UserRule), SavedRuleDiagnosticCode.MissingField);
    }

    /// <summary>A script name is a reference, never an executable path.</summary>
    [Theory]
    [InlineData("../script.py")]
    [InlineData("folder/script.py")]
    [InlineData("script --run")]
    public void ScriptPathAndCommandNamesAreRefused(string name)
    {
        _ = Failure(SavedRuleReader.Read(SavedRuleV1Fixture.Text.Replace("adjust-header", name, StringComparison.Ordinal), SavedRuleScope.UserRule), SavedRuleDiagnosticCode.InvalidField);
    }

    /// <summary>Regex end anchors must not admit a decoded trailing LF in any restricted scalar.</summary>
    [Theory]
    [InlineData("name")]
    [InlineData("hash")]
    [InlineData("offset")]
    [InlineData("length")]
    [InlineData("fill")]
    public void RestrictedScalarsRefuseEscapedTrailingLf(string field)
    {
        string value = field switch
        {
            "name" => "adjust-header",
            "hash" => new string('a', 64),
            "offset" => "0x0",
            "length" => "0x10",
            "fill" => "0xff",
            _ => throw new InvalidOperationException("Unknown test field."),
        };
        string text = SavedRuleV1Fixture.Text.Replace($"\"{value}\"", $"\"{value}\\n\"", StringComparison.Ordinal);

        SavedRuleDiagnostic error = Failure(SavedRuleReader.Read(text, SavedRuleScope.UserRule), SavedRuleDiagnosticCode.InvalidField);

        Assert.Equal(SavedRuleDiagnosticClass.NoOutput, error.Classification);
        Assert.Equal(SavedRuleDiagnosticSeverity.Error, error.Severity);
    }

    /// <summary>A hexadecimal patch scalar cannot hide a trailing newline either.</summary>
    [Fact]
    public void PatchScalarRefusesEscapedTrailingLf()
    {
        string text = SavedRuleV1Fixture.Text.Replace("kind: \"fill\"", "kind: \"patch\"", StringComparison.Ordinal)
            .Replace("fill: \"0xff\"", "scalar: \"0x7\\n\"\n    encoding: \"u32le\"", StringComparison.Ordinal);

        _ = Failure(SavedRuleReader.Read(text, SavedRuleScope.UserRule), SavedRuleDiagnosticCode.InvalidField);
    }

    /// <summary>All admitted built-in kinds survive canonical writing without executing.</summary>
    [Theory]
    [InlineData("patch", "scalar: 3\n    encoding: \"u32le\"\n    overlap: \"reject\"")]
    [InlineData("transform", "from:\n      space: \"output-image\"\n      region: \"flash\"\n    addend: -1\n    encoding: \"u32le\"\n    overlap: \"reject\"")]
    public void BuiltInDeclarationsRoundTrip(string kind, string fields)
    {
        string text = SavedRuleV1Fixture.Text.Replace("kind: \"fill\"", $"kind: \"{kind}\"", StringComparison.Ordinal)
            .Replace("fill: \"0xff\"\n    overlap: \"reject\"", fields, StringComparison.Ordinal);
        string first = Success(SavedRuleWriter.Write(Success(SavedRuleReader.Read(text, SavedRuleScope.UserRule)), SavedRuleScope.UserRule));

        Assert.Equal(first, Success(SavedRuleWriter.Write(Success(SavedRuleReader.Read(first, SavedRuleScope.UserRule)), SavedRuleScope.UserRule)));
    }

    internal static T Success<T>(SavedRuleResult<T> result) where T : class
    {
        Assert.True(result.Succeeded, string.Join(", ", result.Diagnostics.Select(static diagnostic => diagnostic.Code)));
        return Assert.IsType<T>(result.Value);
    }

    internal static SavedRuleDiagnostic Failure<T>(SavedRuleResult<T> result, SavedRuleDiagnosticCode code) where T : class
    {
        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        SavedRuleDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(code, diagnostic.Code);
        return diagnostic;
    }
}
