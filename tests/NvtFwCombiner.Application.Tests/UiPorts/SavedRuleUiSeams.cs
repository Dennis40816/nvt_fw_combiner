// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.UiPorts;

internal sealed class SavedRuleUiCodec : ISavedRuleFileCodec
{
    // UI-thread-only fixture index of admitted examples, not a second YAML parser.
    private readonly Dictionary<string, SavedRuleStepProjection.Ready> _examples = new(StringComparer.Ordinal);
    private readonly object _identity = new();

    internal SavedRuleUiCodec(UiPortSample sample)
    {
        InitialText = Admit(new SavedRuleStepProjection.Ready([], [.. Enumerable.Range(0, UiPortSamples.Count(sample))
            .Select(index => new RuleRunStep("step-" + UiPortSamples.Id(index), new StepHandle(_identity, index),
                RuleRunStepKind.Fill, null, null, new FirmwareAddressedRange("output-image", new ByteRange(index * 16L, 16)),
                [], true, null))], []));
    }

    internal string InitialText { get; }

    public SavedRuleFileValidation Read(string text)
    {
        if (_examples.ContainsKey(text))
        {
            return new SavedRuleFileValidation(SavedRuleFileStatus.Success, new SavedRuleFileDocument("user-demo", text),
                SavedRuleFileMigrationNotice.None, []);
        }

        bool legacy = text == "{\"schemaVersion\":2}";
        return new SavedRuleFileValidation(legacy ? SavedRuleFileStatus.RebuildRequired : SavedRuleFileStatus.InvalidDocument,
            null, legacy ? SavedRuleFileMigrationNotice.RebuildRequired : SavedRuleFileMigrationNotice.None,
            [new SavedRuleFileDiagnostic(legacy ? "LegacyFormatUnsupported" : "UnknownField", "unexpected", 2, 1, null)]);
    }

    internal SavedRuleStepProjection Project(SavedRuleFileSession session)
    {
        return _examples.TryGetValue(session.Document.CanonicalText, out SavedRuleStepProjection.Ready? projection)
            ? new SavedRuleStepProjection.Ready(BindHandles(projection.Pre, session),
                BindHandles(projection.Steps, session), BindHandles(projection.Post, session))
            : new SavedRuleStepProjection.Refused(SavedRuleFileStatus.InvalidDocument,
                UiPortSamples.Message("saved-rule.steps.unknown-document"));
    }

    internal bool CanEdit(string text, RuleRunStep step)
    {
        return _examples.TryGetValue(text, out SavedRuleStepProjection.Ready? original) &&
            original.Pre.Concat(original.Steps).Concat(original.Post).Any(row => row.Id == step.Id && row.Handle is StepHandle originalHandle &&
                step.Handle is StepHandle requestedHandle && originalHandle.Index == requestedHandle.Index) &&
            step.Enabled && step.Notes is null && step.Kind == RuleRunStepKind.Fill &&
            step.SourceInput is null && step.InputRange is null && step.Script is null && step.Conditions.IsEmpty &&
            step.OutputRange is { AddressSpaceId: "output-image" };
    }

    internal string Admit(SavedRuleStepProjection.Ready projection)
    {
        string text = "schema-version: 1\nrule: \"user-demo\"\nic: \"DEMO-IC\"\nlayout: \"flash\"\ninputs: []\n" +
            Phase("pre", projection.Pre) + Phase("steps", projection.Steps) + Phase("post", projection.Post);
        _examples[text] = projection;
        return text;
    }

    private static string Phase(string name, ImmutableArray<RuleRunStep> steps)
    {
        return steps.IsEmpty ? name + ": []\n" : name + ":\n" + string.Concat(steps.Select(static step =>
            "  -\n    kind: \"fill\"\n    id: \"" + step.Id + "\"\n    to:\n      space: \"output-image\"\n" +
            "      region: \"flash\"\n      offset: \"0x" + step.OutputAddress.GetValueOrDefault().ToString("x", System.Globalization.CultureInfo.InvariantCulture) +
            "\"\n      length: \"0x" + step.Length.GetValueOrDefault().ToString("x", System.Globalization.CultureInfo.InvariantCulture) +
            "\"\n    fill: \"0xff\"\n    overlap: \"reject\"\n"));
    }

    private static ImmutableArray<RuleRunStep> BindHandles(ImmutableArray<RuleRunStep> rows, SavedRuleFileSession session)
    {
        return [.. rows.Select(row => row with { Handle = ((StepHandle)row.Handle) with { Session = session } })];
    }

    internal bool IsCurrentHandle(SavedRuleFileSession session, RuleRunStep row)
    {
        return row.Handle is StepHandle handle && ReferenceEquals(handle.Owner, _identity) &&
            ReferenceEquals(handle.Session, session);
    }

    private sealed record StepHandle(object Owner, int Index, SavedRuleFileSession? Session = null) : RuleRunHandle;
}

internal sealed class SavedRuleUiStorage(string initialText, SavedRuleFileStatus? refusal) : ISavedRuleFileStorage
{
    // UI-thread-only in-memory disk; the real lifecycle performs all conflict decisions.
    private readonly Dictionary<string, string> _files = new(StringComparer.Ordinal) { ["rule.yaml"] = initialText };

    internal void ChangeOnDisk(string text)
    {
        _files["rule.yaml"] = text;
    }

    public ValueTask<SavedRuleFileReadResult> ReadFileAsync(string documentReference, CancellationToken cancellationToken)
    {
        return ValueTask.FromResult(cancellationToken.IsCancellationRequested ? new SavedRuleFileReadResult(SavedRuleFileStatus.Canceled)
            : refusal is { } failure ? new SavedRuleFileReadResult(failure)
            : _files.TryGetValue(documentReference, out string? text)
                ? new SavedRuleFileReadResult(SavedRuleFileStatus.Success, documentReference, text, Revision(text))
                : new SavedRuleFileReadResult(SavedRuleFileStatus.NotFound));
    }

    public ValueTask<SavedRuleFileReadResult> CompareExchangeAsync(string documentReference, string canonicalText,
        SavedRuleFileRevision expectedRevision, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromResult(new SavedRuleFileReadResult(SavedRuleFileStatus.Canceled));
        }

        if (refusal is { } failure)
        {
            return ValueTask.FromResult(new SavedRuleFileReadResult(failure));
        }

        bool exists = _files.TryGetValue(documentReference, out string? current);
        SavedRuleFileRevision actual = current is null ? new SavedRuleFileRevision(null) : Revision(current);
        if (expectedRevision != actual)
        {
            SavedRuleFileStatus status = !exists ? SavedRuleFileStatus.DeletedOnDisk
                : expectedRevision.ContentHash is null ? SavedRuleFileStatus.AlreadyExists : SavedRuleFileStatus.ChangedOnDisk;
            return ValueTask.FromResult(new SavedRuleFileReadResult(status, documentReference, Revision: actual));
        }

        _files[documentReference] = canonicalText;
        return ValueTask.FromResult(new SavedRuleFileReadResult(SavedRuleFileStatus.Success,
            documentReference, canonicalText, Revision(canonicalText)));
    }

    public SavedRuleDocumentStorageLocation ResolveSource(string documentReference)
    {
        return new SavedRuleDocumentStorageLocation(documentReference, false);
    }

    public SavedRuleDocumentStorageLocation ResolveTarget(string documentReference)
    {
        return new SavedRuleDocumentStorageLocation(documentReference, false);
    }

    public bool RepresentsSameDocument(SavedRuleDocumentStorageLocation left, SavedRuleDocumentStorageLocation right)
    {
        return left == right;
    }

    public ValueTask WriteAsync(SavedRuleDocumentStorageLocation target, ReadOnlyMemory<byte> documentBytes,
        CancellationToken cancellationToken)
    {
        return ValueTask.FromException(new InvalidOperationException("The v1 lifecycle must use compare-exchange."));
    }

    private static SavedRuleFileRevision Revision(string text)
    {
        return new SavedRuleFileRevision(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text))));
    }
}
