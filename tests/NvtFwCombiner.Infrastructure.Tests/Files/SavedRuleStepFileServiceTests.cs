// Copyright (c) 2026. All rights reserved.

using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.ProfileContract.Tests.SavedRules;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Real canonical editing with existing guarded storage and no firmware execution.</summary>
public sealed partial class SavedRuleStepFileServiceTests(SavedRuleStepFixture fixture) : IClassFixture<SavedRuleStepFixture>
{
    /// <summary>Both General bases preserve canonical bytes in draft and saved sessions.</summary>
    [Theory]
    [InlineData("merge-demo", false)]
    [InlineData("merge-demo", true)]
    [InlineData("replace-demo", false)]
    [InlineData("replace-demo", true)]
    public async Task UnchangedRowsPreserveCanonicalBytes(string baseRule, bool saved)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = await SessionAsync(service, workspace, SavedRuleStepFixture.Document(2, baseRule), saved);
        SavedRuleStepProjection.Ready rows = Rows(service, session);

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(session, rows).FileResult);

        Assert.Equal(Encoding.UTF8.GetBytes(session.Document.CanonicalText), Encoding.UTF8.GetBytes(edited.Document.CanonicalText));
        Assert.Equal(session.IsDirty, edited.IsDirty);
    }

    /// <summary>The permanent shipped v1 witness retains anonymous built-ins and incomplete script references.</summary>
    [Fact]
    public void OriginalV1ExampleRoundTripsWithoutInventingScriptIdentity()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(SavedRuleV1Fixture.Text));
        SavedRuleStepProjection.Ready rows = Rows(service, session);

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(session, rows).FileResult);

        Assert.Equal(session.Document.CanonicalText, edited.Document.CanonicalText);
        Assert.Equal(RuleRunStepKind.Script, rows.Steps[^1].Kind);
        Assert.Null(rows.Steps[^1].Script);
    }

    /// <summary>Complete phase replacement supports reordering across every collection.</summary>
    [Fact]
    public void ReorderAcrossPhasesUsesTheCompleteLists()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession original = SavedRuleStepFixture.Success(service.Create(SavedRuleStepFixture.Document(3)));
        SavedRuleStepProjection.Ready rows = Rows(service, original);

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(original,
            new SavedRuleStepProjection.Ready([rows.Steps[2]], [rows.Steps[1]], [rows.Steps[0]])).FileResult);
        SavedRuleStepProjection.Ready actual = Rows(service, edited);

        Assert.Equal("step-2", Assert.Single(actual.Pre).Id);
        Assert.Equal("step-1", Assert.Single(actual.Steps).Id);
        Assert.Equal("step-0", Assert.Single(actual.Post).Id);
    }

    /// <summary>Removing the final row produces a valid empty document rather than retaining a hidden step.</summary>
    [Fact]
    public void RemoveLastRowProducesEmptyPhases()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession original = SavedRuleStepFixture.Success(service.Create(SavedRuleStepFixture.Document(1)));

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(original,
            new SavedRuleStepProjection.Ready([], [], [])).FileResult);
        SavedRuleStepProjection.Ready actual = Rows(service, edited);

        Assert.Empty(actual.Pre);
        Assert.Empty(actual.Steps);
        Assert.Empty(actual.Post);
    }

    /// <summary>A retained declaration can be used as an explicit new-row template.</summary>
    [Fact]
    public void AddRowRetainsTheCanonicalKindSpecificFields()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession original = SavedRuleStepFixture.Success(service.Create(SavedRuleStepFixture.Document(1)));
        SavedRuleStepProjection.Ready rows = Rows(service, original);
        RuleRunStep added = rows.Steps[0] with { Id = "added", OutputRange = new FirmwareAddressedRange("output-image", new ByteRange(64, 8)) };

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(original,
            rows with { Steps = [.. rows.Steps, added] }).FileResult);

        string[] expected = ["step-0", "added"];
        Assert.Equal(expected, Rows(service, edited).Steps.Select(static row => row.Id));
        Assert.Contains("fill: \"0xff\"", edited.Document.CanonicalText, StringComparison.Ordinal);
    }

    /// <summary>Five hundred rows survive complete reverse editing with no timing threshold.</summary>
    [Fact]
    public void FiveHundredRowsRoundTripInReverseDeclarationOrder()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(SavedRuleStepFixture.Document(500)));
        SavedRuleStepProjection.Ready rows = Rows(service, session);

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(session,
            rows with { Steps = [.. rows.Steps.Reverse()] }).FileResult);

        Assert.Equal(rows.Steps.Reverse().Select(static row => row.Id), Rows(service, edited).Steps.Select(static row => row.Id));
    }

    /// <summary>Canonical binder range and space failures keep exact row and endpoint paths.</summary>
    [Theory]
    [InlineData("output-image", 16380, "$.steps[0].to", "saved-rule.step.InvalidRange")]
    [InlineData("other-space", 32, "$.steps[0].to.space", "saved-rule.step.InvalidAddressSpace")]
    public void InvalidEndpointHasExactFieldIssue(string space, long start, string path, string code)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession original = SavedRuleStepFixture.Success(service.Create(SavedRuleStepFixture.Document(1)));
        SavedRuleStepProjection.Ready rows = Rows(service, original);

        SavedRuleStepEditResult result = service.EditSteps(original, rows with
        {
            Steps = [rows.Steps[0] with { OutputRange = new FirmwareAddressedRange(space, new ByteRange(start, 8)) }],
        });

        Assert.Null(result.FileResult.Session);
        Assert.Equal(path, Assert.Single(result.Issues).FieldId);
        Assert.Equal(code, Assert.Single(result.Issues).Message.Code);
    }

    /// <summary>Duplicate ids use the canonical index and identify the second row's id.</summary>
    [Fact]
    public void DuplicateIdRefusesAllRows()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession original = SavedRuleStepFixture.Success(service.Create(SavedRuleStepFixture.Document(1)));
        SavedRuleStepProjection.Ready rows = Rows(service, original);

        SavedRuleStepEditResult result = service.EditSteps(original, rows with { Steps = [rows.Steps[0], rows.Steps[0]] });

        Assert.Null(result.FileResult.Session);
        Assert.Equal("$.steps[1].id", Assert.Single(result.Issues).FieldId);
    }

    /// <summary>Unknown properties on otherwise complete documents remain canonical reader refusals.</summary>
    [Fact]
    public void UnknownPropertyCannotEnterAnEditableSession()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);

        SavedRuleFileResult result = service.Create(SavedRuleStepFixture.Document() + "unexpected: true\n");

        Assert.Equal(SavedRuleFileStatus.InvalidDocument, result.Status);
        Assert.Null(result.Session);
        Assert.Equal("$.unexpected", Assert.Single(result.Diagnostics!).Subject);
    }

    /// <summary>Comments remain a whole-edit refusal in both unsaved and opened sessions.</summary>
    [Theory]
    [InlineData(false, "\r", "")]
    [InlineData(true, "\r", "")]
    [InlineData(false, "\r\n", "")]
    [InlineData(true, "\r\n", "")]
    [InlineData(false, "\n", "    ")]
    [InlineData(true, "\n", "    ")]
    public async Task CommentsRefuseWithoutSilentLoss(bool opened, string newline, string indent)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        string text = SavedRuleStepFixture.Document().Replace("pre: []\n",
            indent + "# retained by refusing step editing\npre: []\n", StringComparison.Ordinal)
            .Replace("\n", newline, StringComparison.Ordinal);
        string path = workspace.Write("commented.yaml", Encoding.UTF8.GetBytes(text));
        SavedRuleFileSession session = opened
            ? SavedRuleStepFixture.Success(await service.OpenAsync(path, TestContext.Current.CancellationToken))
            : SavedRuleStepFixture.Success(service.Create(text));

        SavedRuleStepEditResult edit = service.EditSteps(session, new SavedRuleStepProjection.Ready([], [], []));

        _ = Assert.IsType<SavedRuleStepProjection.Refused>(service.ReadSteps(session));
        Assert.Null(edit.FileResult.Session);
        Assert.Equal("$.comments", Assert.Single(edit.Issues).FieldId);
        Assert.Equal(Encoding.UTF8.GetBytes(text), await BytesAsync(path));
    }

    /// <summary>Typed editing still relies on the existing read-only destination refusal.</summary>
    [Fact]
    public async Task ReadOnlySavePreservesTheOriginalBytes()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        string path = workspace.Write("readonly.yaml", Encoding.UTF8.GetBytes(SavedRuleStepFixture.Document(1)));
        SavedRuleFileSession original = SavedRuleStepFixture.Success(await service.OpenAsync(path, TestContext.Current.CancellationToken));
        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(original,
            new SavedRuleStepProjection.Ready([], [], [])).FileResult);
        byte[] expected = await BytesAsync(path);
        FileAttributes attributes = File.GetAttributes(path);
        File.SetAttributes(path, attributes | FileAttributes.ReadOnly);
        try
        {
            SavedRuleFileResult result = await service.SaveAsync(edited, TestContext.Current.CancellationToken);

            Assert.Equal(SavedRuleFileStatus.AccessDenied, result.Status);
            Assert.Equal(expected, await BytesAsync(path));
        }
        finally
        {
            File.SetAttributes(path, attributes);
        }
    }

    /// <summary>Full script identities and scalar parameters project and round-trip unchanged.</summary>
    [Theory]
    [InlineData("adjust.py", "python")]
    [InlineData("adjust.ps1", "powershell")]
    public void ScriptRowsPreserveIdentityAndParameters(string name, string language)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(ScriptDocument(name, language)));
        SavedRuleStepProjection.Ready rows = Rows(service, session);

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(session, rows).FileResult);

        Assert.Equal(session.Document.CanonicalText, edited.Document.CanonicalText);
        UserScriptSequenceStep script = Assert.IsType<UserScriptSequenceStep>(Assert.Single(rows.Post).Script);
        Assert.Equal(name, script.Script.Name);
        Assert.Equal(7, script.Parameters.GetProperty("count").GetInt32());
    }

    /// <summary>Non-scalar and fractional count values identify the rejected parameter in the editor.</summary>
    [Theory]
    [InlineData("{\"count\":[]}", "$.post[0].parameters.count", "saved-rule.step.unsupported-edit")]
    [InlineData("{\"count\":1.5}", "$.post[0].parameters[0].value", "saved-rule.step.InvalidField")]
    public void UnsupportedScriptParameterHasExactFieldIssue(string json, string path, string code)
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

        AssertIssue(result, path, code);
        Assert.Equal(new RuleValue.Text(path), result.Issues[0].Message.Arguments["field"]);
        Assert.Equal(new RuleValue.Text(path), result.Issues[0].Message.Arguments["detail"]);
    }

    /// <summary>Anonymous display ids cannot collide with an admitted explicit id during an unchanged edit.</summary>
    [Fact]
    public void AnonymousIdsDoNotBreakUnchangedEditing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        string text = ScriptDocument("adjust.py", "python", 1)
            .Replace("id: \"step-0\"", "id: \"@$.post[0]\"", StringComparison.Ordinal);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(text));
        SavedRuleStepProjection.Ready rows = Rows(service, session);

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(session, rows).FileResult);

        Assert.NotEqual(rows.Steps[0].Id, rows.Post[0].Id);
        Assert.Equal(session.Document.CanonicalText, edited.Document.CanonicalText);
    }

    /// <summary>Script parameter edits retain scalar kinds and the remaining declaration.</summary>
    [Fact]
    public void ScriptParameterEditUsesCanonicalScalarBinding()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(ScriptDocument("adjust.py", "python")));
        SavedRuleStepProjection.Ready rows = Rows(service, session);
        UserScriptSequenceStep script = Assert.IsType<UserScriptSequenceStep>(rows.Post[0].Script);
        using JsonDocument parameters = JsonDocument.Parse("{\"count\":9,\"label\":\"9\",\"flag\":true}");
        RuleRunStep changed = rows.Post[0] with
        {
            Script = new UserScriptSequenceStep(script.Script, script.Language, parameters.RootElement,
                script.TimeoutSeconds, script.InputSlot),
        };

        SavedRuleFileSession edited = SavedRuleStepFixture.Success(service.EditSteps(session, rows with { Post = [changed] }).FileResult);
        UserScriptSequenceStep actual = Assert.IsType<UserScriptSequenceStep>(Rows(service, edited).Post[0].Script);

        Assert.Equal(9, actual.Parameters.GetProperty("count").GetInt32());
        Assert.Equal("9", actual.Parameters.GetProperty("label").GetString());
        Assert.True(actual.Parameters.GetProperty("flag").GetBoolean());
        Assert.Equal(script.TimeoutSeconds, actual.TimeoutSeconds);
    }

    /// <summary>Duplicate JSON properties reuse the canonical id index and report the duplicate parameter.</summary>
    [Fact]
    public void DuplicateScriptParameterHasExactFieldIssue()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        ISavedRuleFileService service = fixture.Create(workspace);
        SavedRuleFileSession session = SavedRuleStepFixture.Success(service.Create(ScriptDocument("adjust.py", "python")));
        SavedRuleStepProjection.Ready rows = Rows(service, session);
        UserScriptSequenceStep script = Assert.IsType<UserScriptSequenceStep>(rows.Post[0].Script);
        using JsonDocument parameters = JsonDocument.Parse("{\"count\":7,\"count\":9}");
        RuleRunStep changed = rows.Post[0] with
        {
            Script = new UserScriptSequenceStep(script.Script, script.Language, parameters.RootElement),
        };

        SavedRuleStepEditResult result = service.EditSteps(session, rows with { Post = [changed] });

        Assert.Null(result.FileResult.Session);
        Assert.Equal("$.post[0].parameters[1].id", Assert.Single(result.Issues).FieldId);
    }

    private static string ScriptDocument(string name, string language, int count = 0)
    {
        return SavedRuleStepFixture.Document(count).Replace("post: []\n", "post:\n  -\n    kind: \"script\"\n" +
            "    name: \"" + name + "\"\n    sha256: \"" + new string('a', 64) + "\"\n    language: \"" +
            language + "\"\n    phase: \"post\"\n    timeout: 30\n    parameters:\n      -\n" +
            "        id: \"count\"\n        value: 7\n", StringComparison.Ordinal);
    }

    private static SavedRuleStepProjection.Ready Rows(ISavedRuleFileService service, SavedRuleFileSession session)
    {
        return Assert.IsType<SavedRuleStepProjection.Ready>(service.ReadSteps(session));
    }

    private static async Task<SavedRuleFileSession> SessionAsync(ISavedRuleFileService service,
        TempWorkspace workspace, string text, bool saved)
    {
        SavedRuleFileSession created = SavedRuleStepFixture.Success(service.Create(text));
        return saved ? SavedRuleStepFixture.Success(await service.SaveAsAsync(created, workspace.PathFor("rule.yaml"),
            TestContext.Current.CancellationToken)) : created;
    }

    private static async Task<byte[]> BytesAsync(string path)
    {
        await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using MemoryStream bytes = new();
        await stream.CopyToAsync(bytes, TestContext.Current.CancellationToken);
        return bytes.ToArray();
    }
}
