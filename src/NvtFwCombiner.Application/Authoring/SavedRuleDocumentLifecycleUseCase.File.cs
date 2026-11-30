using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Application.Authoring;

// Remove the legacy constructor/identity reader only when the final v2 caller
// migrates to this port and GUI/CLI route tests replace the staging guards.
public sealed partial class SavedRuleDocumentLifecycleUseCase : ISavedRuleFileService
{
    private readonly ISavedRuleFileCodec? _fileCodec;

    /// <summary>Creates the v1 lifecycle using the existing storage owner and canonical format seam.</summary>
    public SavedRuleDocumentLifecycleUseCase(ISavedRuleFileStorage storage, ISavedRuleFileCodec codec)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(codec);
        _storage = storage;
        _fileCodec = codec;
    }

    /// <inheritdoc />
    public SavedRuleFileValidation Validate(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return _fileCodec?.Read(text) ?? new SavedRuleFileValidation(
            SavedRuleFileStatus.Unavailable, null, SavedRuleFileMigrationNotice.None, []);
    }

    /// <inheritdoc />
    public SavedRuleFileResult Create(string text)
    {
        SavedRuleFileValidation validation = Validate(text);
        return FromValidation(validation, validation.Document is { } document
            ? new SavedRuleFileSession(document, null, new SavedRuleFileRevision(null), null, document.RuleId) : null);
    }

    /// <inheritdoc />
    public SavedRuleFileResult Edit(SavedRuleFileSession session, string text)
    {
        ArgumentNullException.ThrowIfNull(session);
        SavedRuleFileValidation validation = Validate(text);
        return FromValidation(validation, validation.Document is { } document ? session with { Document = document } : null);
    }

    /// <inheritdoc />
    public async ValueTask<SavedRuleFileResult> OpenAsync(string documentReference, CancellationToken cancellationToken)
    {
        if (_storage is not ISavedRuleFileStorage storage)
        {
            return new SavedRuleFileResult(SavedRuleFileStatus.Unavailable);
        }

        SavedRuleFileReadResult read = await storage.ReadFileAsync(documentReference, cancellationToken).ConfigureAwait(false);
        if (read.Status != SavedRuleFileStatus.Success || read.Text is null || read.Revision is null)
        {
            return new SavedRuleFileResult(read.Status, ObservedRevision: read.Revision);
        }

        SavedRuleFileValidation validation = Validate(read.Text);
        return FromValidation(validation, validation.Document is { } document
            ? new SavedRuleFileSession(document, read.DocumentReference, read.Revision, document.CanonicalText, document.RuleId) : null,
            read.Revision);
    }

    /// <inheritdoc />
    public ValueTask<SavedRuleFileResult> SaveAsync(
        SavedRuleFileSession session, CancellationToken cancellationToken, SavedRuleFileRevision? overwriteChoice = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.DocumentReference is { } reference
            ? SaveFileCoreAsync(session, reference, overwriteChoice ?? session.Revision, cancellationToken)
            : ValueTask.FromResult(new SavedRuleFileResult(SavedRuleFileStatus.RequiresSaveAs));
    }

    /// <inheritdoc />
    public ValueTask<SavedRuleFileResult> SaveAsAsync(
        SavedRuleFileSession session, string targetReference, CancellationToken cancellationToken,
        SavedRuleFileRevision? overwriteChoice = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        return SaveFileCoreAsync(session, targetReference, overwriteChoice ?? new SavedRuleFileRevision(null), cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<SavedRuleFileResult> ReloadAsync(
        SavedRuleFileSession session, CancellationToken cancellationToken, bool discardChanges = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.IsDirty && !discardChanges
            ? ValueTask.FromResult(new SavedRuleFileResult(SavedRuleFileStatus.DirtyCloseRefused))
            : session.DocumentReference is { } reference
                ? OpenAsync(reference, cancellationToken)
                : ValueTask.FromResult(new SavedRuleFileResult(SavedRuleFileStatus.RequiresSaveAs));
    }

    /// <inheritdoc />
    public SavedRuleFileResult Close(SavedRuleFileSession session, bool discardChanges = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new SavedRuleFileResult(session.IsDirty && !discardChanges
            ? SavedRuleFileStatus.DirtyCloseRefused : SavedRuleFileStatus.Success);
    }

    private async ValueTask<SavedRuleFileResult> SaveFileCoreAsync(
        SavedRuleFileSession session, string targetReference, SavedRuleFileRevision expected, CancellationToken cancellationToken)
    {
        if (_storage is not ISavedRuleFileStorage storage)
        {
            return new SavedRuleFileResult(SavedRuleFileStatus.Unavailable);
        }

        SavedRuleFileValidation validation = Validate(session.Document.CanonicalText);
        if (validation.Status != SavedRuleFileStatus.Success || validation.Document is not { } document)
        {
            return FromValidation(validation, null);
        }

        // Save As changes location, never identity. Renames need explicit host-supplied
        // canonical id-history records; filenames and hashes cannot create aliases.
        if (!StringComparer.Ordinal.Equals(session.OriginalRuleId, document.RuleId))
        {
            return new SavedRuleFileResult(SavedRuleFileStatus.RuleIdChanged);
        }

        SavedRuleFileReadResult written = await storage.CompareExchangeAsync(
            targetReference, document.CanonicalText, expected, cancellationToken).ConfigureAwait(false);
        SavedRuleFileSession? saved = written.Status == SavedRuleFileStatus.Success && written.Revision is { } revision
            ? new SavedRuleFileSession(document, written.DocumentReference, revision, document.CanonicalText, document.RuleId) : null;
        return new SavedRuleFileResult(written.Status, saved, written.Revision,
            validation.MigrationNotice, validation.Diagnostics);
    }

    private static SavedRuleFileResult FromValidation(
        SavedRuleFileValidation validation, SavedRuleFileSession? session, SavedRuleFileRevision? revision = null)
    {
        return new SavedRuleFileResult(validation.Status, session, revision, validation.MigrationNotice, validation.Diagnostics);
    }
}
