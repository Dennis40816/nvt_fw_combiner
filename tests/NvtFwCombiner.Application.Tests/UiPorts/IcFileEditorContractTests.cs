// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Reusable C2 contract; adapters arrange equivalent canonical fields and storage failures.</summary>
public abstract class IcFileEditorContractTests
{
    private static readonly IcFileEdit SizeEdit = new("size-0", new RuleValue.Number(8192), "First.");

    /// <summary>Creates a fixture with optional storage/admission refusal.</summary>
    protected abstract IIcFileEditor Create(UiPortSample sample, IcFileEditResult? refusal = null);

    /// <summary>The typed tree preserves empty and long-list data, label keys and editability.</summary>
    [Theory]
    [InlineData(UiPortSample.Normal, 2)]
    [InlineData(UiPortSample.Empty, 0)]
    [InlineData(UiPortSample.LongList, 500)]
    public async Task OpenReturnsCompleteTypedTree(UiPortSample sample, int count)
    {
        IIcFileEditor editor = Create(sample);

        IcFileEditDocument document = Assert.IsType<IcFileEditResult.Opened>(
            await editor.OpenAsync("demo", CancellationToken.None)).Document;

        Assert.Equal(count, document.Fields.Length);
        Assert.Equal(UiPortSamples.BaseHash, document.BaseHash);
        Assert.All(document.Fields, field => Assert.Equal("ic.field.size", field.LabelKey));
    }

    /// <summary>Read-only fields provide a reason instead of letting the UI infer a policy.</summary>
    [Fact]
    public async Task ReadOnlyFieldCarriesReasonAndTypedAllowedValues()
    {
        IcFileEditDocument document = await OpenAsync(Create(UiPortSample.Normal));

        Assert.True(document.Fields[0].IsEditable);
        Assert.False(document.Fields[1].IsEditable);
        Assert.Equal("ic.field.read-only", document.Fields[1].ReadOnlyReason?.Code);
        Assert.Equal<RuleValue>([new RuleValue.Number(4096), new RuleValue.Number(8192)], document.Fields[0].AllowedValues);
    }

    /// <summary>Validation does not change the persisted tree or the caller's snapshot.</summary>
    [Fact]
    public async Task ValidateDoesNotSaveAndSaveReturnsNewSnapshot()
    {
        IIcFileEditor editor = Create(UiPortSample.Normal);
        IcFileEditDocument before = await OpenAsync(editor);
        IcFileEdit edit = new("size-0", new RuleValue.Number(8192), "Synthetic edit.");

        _ = Assert.IsType<IcFileEditResult.Valid>(await editor.ValidateAsync(before, [edit], CancellationToken.None));
        IcFileEditDocument afterValidation = await OpenAsync(editor);
        IcFileEditDocument saved = Assert.IsType<IcFileEditResult.Saved>(
            await editor.SaveAsync(before, [edit], CancellationToken.None)).Document;

        AssertDocumentEqual(before, afterValidation);
        Assert.Equal(new RuleValue.Number(4096), before.Fields[0].Value);
        Assert.Equal(new RuleValue.Number(8192), saved.Fields[0].Value);
        AssertDocumentEqual(saved, await OpenAsync(editor));
    }

    /// <summary>Every invalid edit refuses the entire set and retains its field id and stable issue code.</summary>
    [Theory]
    [InlineData("missing", "UnknownId")]
    [InlineData("size-1", "ForbiddenTarget")]
    public async Task InvalidSetWritesNothing(string fieldId, string code)
    {
        IIcFileEditor editor = Create(UiPortSample.Normal);
        IcFileEditDocument before = await OpenAsync(editor);

        IcFileEditResult.Invalid result = Assert.IsType<IcFileEditResult.Invalid>(await editor.SaveAsync(before,
            [new IcFileEdit("size-0", new RuleValue.Number(8192), "Valid member."),
                new IcFileEdit(fieldId, new RuleValue.Number(8192), "Invalid member.")], CancellationToken.None));

        Assert.Equal(new UiPortFieldIssue(fieldId, UiPortSamples.Message("ic.change." + code)), Assert.Single(result.Issues));
        AssertDocumentEqual(before, await OpenAsync(editor));
    }

    /// <summary>Type, required reason, duplicate and allowed-value failures share the canonical admission channel.</summary>
    [Theory]
    [InlineData("WrongType")]
    [InlineData("MissingReason")]
    [InlineData("DuplicateTarget")]
    [InlineData("SourceValidation")]
    public async Task ScalarAdmissionFailuresDoNotWrite(string code)
    {
        IIcFileEditor editor = Create(UiPortSample.Normal);
        IcFileEditDocument before = await OpenAsync(editor);
        ImmutableArray<IcFileEdit> edits = InvalidEdits(code);

        IcFileEditResult.Invalid validation = Assert.IsType<IcFileEditResult.Invalid>(
            await editor.ValidateAsync(before, edits, CancellationToken.None));
        IcFileEditResult.Invalid save = Assert.IsType<IcFileEditResult.Invalid>(
            await editor.SaveAsync(before, edits, CancellationToken.None));

        Assert.Equal("ic.change." + code, Assert.Single(validation.Issues).Message.Code);
        Assert.Equal<UiPortFieldIssue>(validation.Issues, save.Issues);
        AssertDocumentEqual(before, await OpenAsync(editor));
    }

    /// <summary>A stale built-in stamp cannot silently confirm or publish an override.</summary>
    [Fact]
    public async Task ChangedBaseRefusesSaveAndBothRestores()
    {
        IIcFileEditor editor = Create(UiPortSample.Normal);
        IcFileEditDocument before = await OpenAsync(editor);
        IcFileEditDocument stale = before with { BaseHash = UiPortSamples.OtherHash };
        IcFileEditResult expected = new IcFileEditResult.BaseChanged(UiPortSamples.OtherHash, UiPortSamples.BaseHash);

        Assert.Equal(expected, await editor.SaveAsync(stale, [SizeEdit], CancellationToken.None));
        AssertDocumentEqual(before, await OpenAsync(editor));
        Assert.Equal(expected, await editor.RestoreFieldAsync(stale, "size-0", CancellationToken.None));
        Assert.Equal(expected, await editor.RestoreFileAsync(stale, CancellationToken.None));
        AssertDocumentEqual(before, await OpenAsync(editor));
    }

    /// <summary>Storage refusals remain typed and never return a successful replacement document.</summary>
    [Theory]
    [InlineData("ic.write.access-denied")]
    [InlineData("ic.write.disk-full")]
    [InlineData("ic.write.unavailable")]
    public async Task CannotWriteIsNotSaved(string code)
    {
        IcFileEditResult refusal = new IcFileEditResult.CannotWrite(UiPortSamples.Message(code));
        IIcFileEditor editor = Create(UiPortSample.Normal, refusal);
        IcFileEditDocument before = await OpenAsync(editor);

        Assert.Equal(refusal, await editor.SaveAsync(before, [SizeEdit], CancellationToken.None));
        AssertDocumentEqual(before, await OpenAsync(editor));
        Assert.Equal(refusal, await editor.RestoreFileAsync(before, CancellationToken.None));
        AssertDocumentEqual(before, await OpenAsync(editor));
    }

    /// <summary>Expected cancellation is a typed refusal and writes nothing.</summary>
    [Fact]
    public async Task CancelledWritesAreRefusedWithoutChange()
    {
        IIcFileEditor editor = Create(UiPortSample.Normal);
        IcFileEditDocument before = await OpenAsync(editor);
        CancellationToken cancelled = new(canceled: true);

        _ = Assert.IsType<IcFileEditResult.Unavailable>(await editor.SaveAsync(before, [SizeEdit], cancelled));
        _ = Assert.IsType<IcFileEditResult.Unavailable>(await editor.RestoreFieldAsync(before, "size-0", cancelled));
        _ = Assert.IsType<IcFileEditResult.Unavailable>(await editor.RestoreFileAsync(before, cancelled));
        AssertDocumentEqual(before, await OpenAsync(editor));
    }

    /// <summary>Absent or unreadable files are distinct expected failures.</summary>
    [Fact]
    public async Task OpenFailuresRemainTyped()
    {
        IcFileEditResult absent = new IcFileEditResult.NotFound(UiPortSamples.Message("ic.file.not-found"));
        IcFileEditResult unavailable = new IcFileEditResult.Unavailable(UiPortSamples.Message("ic.file.unavailable"));

        Assert.Equal(absent, await Create(UiPortSample.Empty, absent).OpenAsync("demo", CancellationToken.None));
        Assert.Equal(unavailable, await Create(UiPortSample.Empty, unavailable).OpenAsync("demo", CancellationToken.None));
    }

    /// <summary>Field restore keeps other customizations; file restore restores all packed values.</summary>
    [Fact]
    public async Task RestoreFieldPreservesOtherEditsAndRestoreFileRestoresAll()
    {
        IIcFileEditor editor = Create(UiPortSample.LongList);
        IcFileEditDocument before = await OpenAsync(editor);
        IcFileEditDocument edited = Assert.IsType<IcFileEditResult.Saved>(await editor.SaveAsync(before,
            [new IcFileEdit("size-0", new RuleValue.Number(8192), "First."),
                new IcFileEdit("size-1", new RuleValue.Number(8192), "Second.")], CancellationToken.None)).Document;

        IcFileEditDocument restored = Assert.IsType<IcFileEditResult.Saved>(
            await editor.RestoreFieldAsync(edited, "size-0", CancellationToken.None)).Document;
        IcFileEditDocument all = Assert.IsType<IcFileEditResult.Saved>(
            await editor.RestoreFileAsync(restored, CancellationToken.None)).Document;

        Assert.Equal(new RuleValue.Number(4096), restored.Fields[0].Value);
        Assert.Equal(new RuleValue.Number(8192), restored.Fields[1].Value);
        AssertDocumentEqual(before, all);
    }

    private static async Task<IcFileEditDocument> OpenAsync(IIcFileEditor editor)
    {
        return Assert.IsType<IcFileEditResult.Opened>(await editor.OpenAsync("demo", CancellationToken.None)).Document;
    }

    private static void AssertDocumentEqual(IcFileEditDocument expected, IcFileEditDocument actual)
    {
        Assert.Equal(expected with { Fields = actual.Fields }, actual);
        AssertFieldsEqual(expected.Fields, actual.Fields);
    }

    private static void AssertFieldsEqual(ImmutableArray<IcFileField> expected, ImmutableArray<IcFileField> actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        foreach ((IcFileField left, IcFileField right) in expected.Zip(actual))
        {
            Assert.Equal(left with { AllowedValues = right.AllowedValues, Children = right.Children }, right);
            Assert.Equal<RuleValue>(left.AllowedValues, right.AllowedValues);
            AssertFieldsEqual(left.Children, right.Children);
        }
    }

    private static ImmutableArray<IcFileEdit> InvalidEdits(string code)
    {
        return code switch
        {
            "WrongType" => [new IcFileEdit("size-0", new RuleValue.Text("8192"), "Wrong scalar kind.")],
            "MissingReason" => [new IcFileEdit("size-0", new RuleValue.Number(8192), string.Empty)],
            "DuplicateTarget" => [new IcFileEdit("size-0", new RuleValue.Number(8192), "First."),
                new IcFileEdit("size-0", new RuleValue.Number(4096), "Duplicate.")],
            "SourceValidation" => [new IcFileEdit("size-0", new RuleValue.Number(3), "Outside allowed values.")],
            _ => throw new ArgumentOutOfRangeException(nameof(code)),
        };
    }
}

/// <summary>Executes the reusable C2 contract against the synthetic fake.</summary>
public sealed class FakeIcFileEditorContractTests : IcFileEditorContractTests
{
    /// <inheritdoc />
    protected override IIcFileEditor Create(UiPortSample sample, IcFileEditResult? refusal = null)
    {
        return new FakeIcFileEditor(sample, refusal);
    }
}
