// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Reusable C3 contract; real adapters provide the same documents through their IO fixture.</summary>
public abstract class SavedRuleContractTests
{
    /// <summary>Creates an editor over a normal, empty or 500-row saved document.</summary>
    protected abstract ISavedRuleFileService Create(UiPortSample sample, SavedRuleFileStatus? refusal = null);
    /// <summary>Changes the original file independently of the opened session.</summary>
    protected abstract void ChangeOnDisk(ISavedRuleFileService service, string text);

    /// <summary>Both General modes share the same row type and complete ordered phase collections.</summary>
    [Theory]
    [InlineData(UiPortSample.Normal, 2)]
    [InlineData(UiPortSample.Empty, 0)]
    [InlineData(UiPortSample.LongList, 500)]
    public async Task ReadProjectsEveryStepInOrder(UiPortSample sample, int count)
    {
        ISavedRuleFileService service = Create(sample);
        SavedRuleFileSession session = await OpenAsync(service);

        SavedRuleStepProjection.Ready projection = Assert.IsType<SavedRuleStepProjection.Ready>(service.ReadSteps(session));

        Assert.Empty(projection.Pre);
        Assert.Equal(count, projection.Steps.Length);
        Assert.Empty(projection.Post);
        Assert.Equal(Enumerable.Range(0, count).Select(index => "step-" + UiPortSamples.Id(index)),
            projection.Steps.Select(static step => step.Id));
    }

    /// <summary>Saving a typed range edit preserves identity, half-open named ranges and a clean baseline.</summary>
    [Fact]
    public async Task TypedEditRoundTripsThroughExistingFileLifecycle()
    {
        ISavedRuleFileService service = Create(UiPortSample.Normal);
        SavedRuleFileSession original = await OpenAsync(service);
        SavedRuleStepProjection.Ready rows = Assert.IsType<SavedRuleStepProjection.Ready>(service.ReadSteps(original));
        RuleRunStep replacement = rows.Steps[0] with
        {
            OutputRange = new FirmwareAddressedRange("output-image", new ByteRange(32, 8)),
        };

        SavedRuleStepEditResult edited = service.EditSteps(original, rows with { Steps = rows.Steps.SetItem(0, replacement) });
        SavedRuleFileSession draft = Assert.IsType<SavedRuleFileSession>(edited.FileResult.Session);
        SavedRuleFileResult saved = await service.SaveAsync(draft, CancellationToken.None);
        SavedRuleFileSession reopened = await OpenAsync(service);

        Assert.Equal(SavedRuleFileStatus.Success, saved.Status);
        Assert.True(draft.IsDirty);
        Assert.False(reopened.IsDirty);
        Assert.Equal(original.Document.RuleId, reopened.Document.RuleId);
        RuleRunStep actual = Assert.IsType<SavedRuleStepProjection.Ready>(service.ReadSteps(reopened)).Steps[0];
        Assert.Equal(replacement, actual with { Handle = replacement.Handle });
        Assert.Equal<long?>(32, replacement.OutputAddress);
        Assert.Equal<long?>(8, replacement.Length);
        Assert.Equal(40L, Assert.IsType<FirmwareAddressedRange>(replacement.OutputRange).Range.EndExclusive);
        Assert.Empty(edited.Issues);
    }

    /// <summary>A handle from the previous immutable session cannot edit its successor.</summary>
    [Fact]
    public async Task StaleHandleRefusesTheWholeEdit()
    {
        ISavedRuleFileService service = Create(UiPortSample.Normal);
        SavedRuleFileSession original = await OpenAsync(service);
        SavedRuleStepProjection.Ready rows = Assert.IsType<SavedRuleStepProjection.Ready>(service.ReadSteps(original));
        SavedRuleFileSession successor = Assert.IsType<SavedRuleFileSession>(service.EditSteps(original, rows).FileResult.Session);

        SavedRuleStepEditResult result = service.EditSteps(successor, rows);

        Assert.Equal(SavedRuleFileStatus.InvalidDocument, result.FileResult.Status);
        Assert.Null(result.FileResult.Session);
        Assert.Equal("$.steps[0].handle", result.Issues[0].FieldId);
        Assert.All(result.Issues, static issue => Assert.Equal("saved-rule.step.stale-handle", issue.Message.Code));
    }

    /// <summary>Legacy files require rebuilding and unknown fields remain located typed diagnostics.</summary>
    [Theory]
    [InlineData("{\"schemaVersion\":2}", SavedRuleFileStatus.RebuildRequired, "LegacyFormatUnsupported")]
    [InlineData(null, SavedRuleFileStatus.InvalidDocument, "UnknownField")]
    public async Task RefusedFormatHasNoEditableSession(string? text, SavedRuleFileStatus expected, string code)
    {
        ISavedRuleFileService service = Create(UiPortSample.Normal);
        // Only a complete document reaches the unknown field: the validator reports missing fields first.
        string changed = text ?? ((await OpenAsync(service)).Document.CanonicalText + "unexpected: true\n");
        ChangeOnDisk(service, changed);
        SavedRuleFileResult result = await service.OpenAsync("rule.yaml", CancellationToken.None);

        Assert.Equal(expected, result.Status);
        Assert.Null(result.Session);
        Assert.Equal(code, Assert.Single(Assert.IsType<IReadOnlyList<SavedRuleFileDiagnostic>>(result.Diagnostics, exactMatch: false)).Code);
    }

    /// <summary>An independent raw byte edit refuses Save and returns its observed revision.</summary>
    [Fact]
    public async Task ChangedOnDiskRefusesWithoutOverwriting()
    {
        ISavedRuleFileService service = Create(UiPortSample.Normal);
        SavedRuleFileSession session = await OpenAsync(service);
        ChangeOnDisk(service, session.Document.CanonicalText + "# external edit\n");

        SavedRuleFileResult conflict = await service.SaveAsync(session, CancellationToken.None);

        Assert.Equal(SavedRuleFileStatus.ChangedOnDisk, conflict.Status);
        Assert.Null(conflict.Session);
        Assert.NotNull(conflict.ObservedRevision);
        Assert.NotEqual(session.Revision, conflict.ObservedRevision);
    }

    /// <summary>Unsupported v1 metadata edits are refused, rather than silently dropped on save.</summary>
    [Theory]
    [InlineData(false, null)]
    [InlineData(true, "Remember this step.")]
    public async Task UnsupportedEnabledOrNotesEditsRefuseAtomically(bool enabled, string? notes)
    {
        ISavedRuleFileService service = Create(UiPortSample.Normal);
        SavedRuleFileSession session = await OpenAsync(service);
        SavedRuleStepProjection.Ready rows = Assert.IsType<SavedRuleStepProjection.Ready>(service.ReadSteps(session));

        SavedRuleStepEditResult result = service.EditSteps(session, rows with
        {
            Steps = rows.Steps.SetItem(0, rows.Steps[0] with { Enabled = enabled, Notes = notes }),
        });

        Assert.Equal(SavedRuleFileStatus.InvalidDocument, result.FileResult.Status);
        Assert.Null(result.FileResult.Session);
        Assert.Equal("saved-rule.step.unsupported-edit", Assert.Single(result.Issues).Message.Code);
        Assert.Equal(enabled ? "$.steps[0].notes" : "$.steps[0].enabled", Assert.Single(result.Issues).FieldId);
        Assert.Equal(session.Document, (await OpenAsync(service)).Document);
    }

    /// <summary>Each storage refusal retains the existing lifecycle category without an editable session.</summary>
    [Theory]
    [InlineData(SavedRuleFileStatus.AccessDenied)]
    [InlineData(SavedRuleFileStatus.DiskFull)]
    [InlineData(SavedRuleFileStatus.PathTooLong)]
    [InlineData(SavedRuleFileStatus.InvalidPath)]
    [InlineData(SavedRuleFileStatus.UnsafePath)]
    [InlineData(SavedRuleFileStatus.TooLarge)]
    [InlineData(SavedRuleFileStatus.InvalidEncoding)]
    [InlineData(SavedRuleFileStatus.NotFound)]
    [InlineData(SavedRuleFileStatus.DirectoryMissing)]
    [InlineData(SavedRuleFileStatus.Canceled)]
    [InlineData(SavedRuleFileStatus.Unavailable)]
    [InlineData(SavedRuleFileStatus.IoFailure)]
    [InlineData(SavedRuleFileStatus.NewerSchemaVersion)]
    [InlineData(SavedRuleFileStatus.DeletedOnDisk)]
    [InlineData(SavedRuleFileStatus.AlreadyExists)]
    [InlineData(SavedRuleFileStatus.RequiresSaveAs)]
    [InlineData(SavedRuleFileStatus.DirtyCloseRefused)]
    [InlineData(SavedRuleFileStatus.RuleIdChanged)]
    public async Task FileRefusalsRetainTypedStatus(SavedRuleFileStatus status)
    {
        SavedRuleFileResult result = await Create(UiPortSample.Normal, status).OpenAsync("rule.yaml", CancellationToken.None);

        Assert.Equal(status, result.Status);
        Assert.Null(result.Session);
    }

    private static async Task<SavedRuleFileSession> OpenAsync(ISavedRuleFileService service)
    {
        SavedRuleFileResult opened = await service.OpenAsync("rule.yaml", CancellationToken.None);
        Assert.Equal(SavedRuleFileStatus.Success, opened.Status);
        return Assert.IsType<SavedRuleFileSession>(opened.Session);
    }
}

/// <summary>Executes the reusable C3 contract with the real lifecycle and in-memory adapter seams.</summary>
public sealed class FakeSavedRuleContractTests : SavedRuleContractTests
{
    /// <inheritdoc />
    protected override ISavedRuleFileService Create(UiPortSample sample, SavedRuleFileStatus? refusal = null)
    {
        return new FakeSavedRuleFileService(sample, refusal);
    }

    /// <inheritdoc />
    protected override void ChangeOnDisk(ISavedRuleFileService service, string text)
    {
        Assert.IsType<FakeSavedRuleFileService>(service).ChangeOnDisk(text);
    }
}
