// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Negative editor cases require exact typed row and field refusals.</summary>
public sealed partial class SavedRuleStepFileServiceTests
{
    /// <summary>Each unsupported built-in edit fails before creating a replacement session.</summary>
    [Theory]
    [InlineData("conditions")]
    [InlineData("kind")]
    [InlineData("script")]
    [InlineData("sourceInput")]
    public void UnsupportedBuiltInFieldsHaveExactIssues(string field)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(ScriptDocument("adjust.py", "python", 1)));
        SavedRuleStepProjection.Ready rows = Rows(service, session);
        RuleRunStep row = rows.Steps[0];
        RuleRunStep changed = field switch
        {
            "conditions" => row with { Conditions = [new RuleRunStepCondition("setting.flag", RuleRunStepComparison.Present, null)] },
            "kind" => row with { Kind = RuleRunStepKind.Patch },
            "script" => row with { Script = rows.Post[0].Script },
            "sourceInput" => row with { SourceInput = "source" },
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };

        SavedRuleStepEditResult result = service.EditSteps(session, rows with { Steps = [changed] });

        AssertIssue(result, "$.steps[0]." + field, "saved-rule.step.unsupported-edit");
    }

    /// <summary>A script with an explicit phase cannot move to a list where its run phase would not follow.</summary>
    [Theory]
    [InlineData("pre")]
    [InlineData("steps")]
    public void ScriptMoveAgainstItsExplicitPhaseIsRefused(string target)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(ScriptDocument("adjust.py", "python")));
        SavedRuleStepProjection.Ready rows = Rows(service, session);
        SavedRuleStepProjection.Ready moved = target == "pre"
            ? rows with { Pre = [rows.Post[0]], Post = [] }
            : rows with { Steps = [rows.Post[0]], Post = [] };

        SavedRuleStepEditResult result = service.EditSteps(session, moved);

        AssertIssue(result, "$." + target + "[0].phase", "saved-rule.step.unsupported-edit");
    }

    /// <summary>A script with the explicit post phase may leave the steps list for the post list.</summary>
    [Fact]
    public void ScriptMoveThatAgreesWithItsExplicitPhaseIsAllowed()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(ScriptInStepsDocument()));
        SavedRuleStepProjection.Ready rows = Rows(service, session);

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(session,
            rows with { Steps = [], Post = [rows.Steps[0]] }).FileResult);

        Assert.Empty(Rows(service, edited).Steps);
        _ = Assert.Single(Rows(service, edited).Post);
    }

    /// <summary>A script in the steps list with the explicit post phase stays editable where it is.</summary>
    [Fact]
    public void ScriptThatKeepsItsListStaysEditable()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(ScriptInStepsDocument()));
        SavedRuleStepProjection.Ready rows = Rows(service, session);

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(session, rows).FileResult);

        _ = Assert.Single(Rows(service, edited).Steps);
        Assert.Empty(Rows(service, edited).Post);
    }

    private static string ScriptInStepsDocument()
    {
        string text = ScriptDocument("adjust.py", "python");
        int start = text.IndexOf("post:\n", StringComparison.Ordinal) + "post:\n".Length;
        int end = text.IndexOf("\n        value: 7\n", start, StringComparison.Ordinal) + "\n        value: 7\n".Length;
        string row = text[start..end];
        string moved = text.Remove(start, end - start).Replace("post:\n", "post: []\n", StringComparison.Ordinal);
        Assert.Contains("steps: []\n", moved, StringComparison.Ordinal);
        return moved.Replace("steps: []\n", "steps:\n" + row, StringComparison.Ordinal);
    }

    /// <summary>A script without an explicit phase follows the list it is moved to.</summary>
    [Fact]
    public void ScriptWithoutAnExplicitPhaseMayMove()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        string text = ScriptDocument("adjust.py", "python").Replace("    phase: \"post\"\n", string.Empty, StringComparison.Ordinal);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(text));
        SavedRuleStepProjection.Ready rows = Rows(service, session);

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(session,
            rows with { Pre = [rows.Post[0]], Post = [] }).FileResult);

        _ = Assert.Single(Rows(service, edited).Pre);
        Assert.Empty(Rows(service, edited).Post);
    }

    /// <summary>Script shape and identity edits cannot silently disappear during serialization.</summary>
    [Theory]
    [InlineData("id")]
    [InlineData("from")]
    [InlineData("to")]
    [InlineData("kind")]
    [InlineData("script")]
    [InlineData("sourceInput")]
    public void UnsupportedScriptFieldsHaveExactIssues(string field)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(ScriptDocument("adjust.py", "python")));
        SavedRuleStepProjection.Ready rows = Rows(service, session);
        RuleRunStep row = rows.Post[0];
        FirmwareAddressedRange range = new("output-image", new ByteRange(0, 4));
        RuleRunStep changed = field switch
        {
            "id" => row with { Id = "changed" },
            "from" => row with { InputRange = range },
            "to" => row with { OutputRange = range },
            "kind" => row with { Kind = RuleRunStepKind.Fill },
            "script" => row with { Script = null },
            "sourceInput" => row with { SourceInput = "source" },
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };

        SavedRuleStepEditResult result = service.EditSteps(session, rows with { Post = [changed] });

        AssertIssue(result, "$.post[0]." + field, "saved-rule.step.unsupported-edit");
    }

    /// <summary>An added endpoint requires an original canonical region reference.</summary>
    [Fact]
    public void AddingAnEndpointWithoutARegionReferenceIsRefused()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(SavedRuleStepFixture.Document(1)));
        SavedRuleStepProjection.Ready rows = Rows(service, session);

        SavedRuleStepEditResult result = service.EditSteps(session, rows with
        {
            Steps = [rows.Steps[0] with { InputRange = new FirmwareAddressedRange("output-image", new ByteRange(0, 4)) }],
        });

        AssertIssue(result, "$.steps[0].from.region", "saved-rule.step.region-reference-required");
    }

    /// <summary>Default phase arrays are refused instead of interpreted as empty replacements.</summary>
    [Theory]
    [InlineData("pre")]
    [InlineData("steps")]
    [InlineData("post")]
    public void DefaultPhaseHasAnExactIssue(string phase)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(SavedRuleStepFixture.Document(1)));
        SavedRuleStepProjection.Ready rows = Rows(service, session);
        SavedRuleStepProjection.Ready changed = phase switch
        {
            "pre" => rows with { Pre = default },
            "steps" => rows with { Steps = default },
            "post" => rows with { Post = default },
            _ => throw new ArgumentOutOfRangeException(nameof(phase)),
        };

        SavedRuleStepEditResult result = service.EditSteps(session, changed);

        AssertIssue(result, "$." + phase, "saved-rule.step.invalid-list");
    }

    /// <summary>A null row or null id is user data, not an exception.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidRowHasAnExactIssue(bool nullId)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(SavedRuleStepFixture.Document(1)));
        SavedRuleStepProjection.Ready rows = Rows(service, session);
        RuleRunStep changed = nullId ? rows.Steps[0] with { Id = null! } : null!;

        SavedRuleStepEditResult result = service.EditSteps(session, rows with { Steps = [changed] });

        AssertIssue(result, "$.steps[0].id", "saved-rule.step.invalid-row");
    }

    /// <summary>Equal document content cannot forge the codec's immutable document admission.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ForeignOrCopiedDocumentIsNotAnAdmittedSession(bool copied)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        ISavedRuleFileService other = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(SavedRuleStepFixture.Document(1)));
        SavedRuleStepProjection.Ready rows = Rows(service, session);
        SavedRuleFileSession candidate = copied ? session with { Document = session.Document with { } } : session;
        ISavedRuleFileService target = copied ? service : other;

        SavedRuleStepEditResult result = target.EditSteps(candidate, rows);

        AssertIssue(result, "$", "saved-rule.steps.invalid-session");
        _ = Assert.IsType<SavedRuleStepProjection.Refused>(target.ReadSteps(candidate));
    }

    /// <summary>Malformed JSON surrogate escapes are reported at the parameter name or value.</summary>
    [Theory]
    [InlineData("{\"count\":\"\\uD800\"}", "value")]
    [InlineData("{\"\\uD800\":7}", "id")]
    public void InvalidParameterUnicodeHasAnExactIssue(string json, string field)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(ScriptDocument("adjust.py", "python")));
        SavedRuleStepProjection.Ready rows = Rows(service, session);
        UserScriptSequenceStep script = Assert.IsType<UserScriptSequenceStep>(rows.Post[0].Script);
        using JsonDocument parameters = JsonDocument.Parse(json);
        RuleRunStep changed = rows.Post[0] with
        {
            Script = new UserScriptSequenceStep(script.Script, script.Language, parameters.RootElement),
        };

        SavedRuleStepEditResult result = service.EditSteps(session, rows with { Post = [changed] });

        AssertIssue(result, "$.post[0].parameters[0]." + field, "saved-rule.step.InvalidScalar");
    }

    /// <summary>Malformed row strings fail at the row boundary before canonical JSON encoding.</summary>
    [Theory]
    [InlineData("id", "$.steps[0].id")]
    [InlineData("sourceInput", "$.steps[0].sourceInput")]
    [InlineData("from.space", "$.steps[0].from.space")]
    [InlineData("to.space", "$.steps[0].to.space")]
    [InlineData("inputSlot", "$.post[0].input")]
    public void InvalidRowUnicodeHasAnExactIssue(string field, string path)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(ScriptDocument("adjust.py", "python", 1)));
        SavedRuleStepProjection.Ready rows = Rows(service, session);
        UserScriptSequenceStep script = Assert.IsType<UserScriptSequenceStep>(rows.Post[0].Script);
        RuleRunStep row = rows.Steps[0];
        RuleRunStep changed = field switch
        {
            "id" => row with { Id = "\ud800" },
            "sourceInput" => row with { SourceInput = "\ud800" },
            "from.space" => row with { InputRange = new FirmwareAddressedRange("\ud800", new ByteRange(0, 4)) },
            "to.space" => row with { OutputRange = new FirmwareAddressedRange("\ud800", new ByteRange(0, 4)) },
            "inputSlot" => rows.Post[0] with
            {
                Script = new UserScriptSequenceStep(script.Script, script.Language, script.Parameters, script.TimeoutSeconds, "\ud800"),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };
        SavedRuleStepProjection.Ready candidate = field == "inputSlot"
            ? rows with { Post = [changed] } : rows with { Steps = [changed] };

        SavedRuleStepEditResult result = service.EditSteps(session, candidate);

        AssertIssue(result, path, "saved-rule.step.InvalidScalar");
    }

    private static void AssertIssue(SavedRuleStepEditResult result, string path, string code)
    {
        Assert.Equal(SavedRuleFileStatus.InvalidDocument, result.FileResult.Status);
        Assert.Null(result.FileResult.Session);
        Assert.Equal(path, Assert.Single(result.Issues).FieldId);
        Assert.Equal(code, Assert.Single(result.Issues).Message.Code);
    }
}
