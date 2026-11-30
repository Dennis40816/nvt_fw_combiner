using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Application.Ports;

/// <summary>The single saved rule v1 file lifecycle; independent of run/compile services.</summary>
public partial interface ISavedRuleFileService
{
    /// <summary>Creates an unsaved document from admitted text.</summary>
    SavedRuleFileResult Create(string text);

    /// <summary>Reads one bounded snapshot and returns its raw content hash and located diagnostics.</summary>
    ValueTask<SavedRuleFileResult> OpenAsync(string documentReference, CancellationToken cancellationToken);

    /// <summary>Validates and canonicalizes text through the format owner.</summary>
    SavedRuleFileValidation Validate(string text);

    /// <summary>Adopts an edit while retaining the opened disk and canonical baselines.</summary>
    SavedRuleFileResult Edit(SavedRuleFileSession session, string text);

    /// <summary>Saves in place; a supplied revision is the caller's explicit replacement choice.</summary>
    ValueTask<SavedRuleFileResult> SaveAsync(
        SavedRuleFileSession session, CancellationToken cancellationToken, SavedRuleFileRevision? overwriteChoice = null);

    /// <summary>Saves elsewhere, retaining the declared id and refusing unconfirmed existing targets.</summary>
    ValueTask<SavedRuleFileResult> SaveAsAsync(
        SavedRuleFileSession session, string targetReference, CancellationToken cancellationToken,
        SavedRuleFileRevision? overwriteChoice = null);

    /// <summary>Reloads the opened file; discardChanges must explicitly authorize losing edits.</summary>
    ValueTask<SavedRuleFileResult> ReloadAsync(
        SavedRuleFileSession session, CancellationToken cancellationToken, bool discardChanges = false);

    /// <summary>Closes without IO; discardChanges must explicitly authorize losing edits.</summary>
    SavedRuleFileResult Close(SavedRuleFileSession session, bool discardChanges = false);
}

/// <summary>Format admission seam; implementations reuse the canonical reader and writer.</summary>
public interface ISavedRuleFileCodec
{
    /// <summary>Returns canonical text, identity, compatibility notice and located diagnostics.</summary>
    SavedRuleFileValidation Read(string text);
}

/// <summary>One bounded raw file observation.</summary>
public sealed record SavedRuleFileReadResult(
    SavedRuleFileStatus Status, string? DocumentReference = null,
    string? Text = null, SavedRuleFileRevision? Revision = null);

/// <summary>Extends the existing storage authority with bounded reads and conditional publication.</summary>
public interface ISavedRuleFileStorage : ISavedRuleDocumentStorage
{
    /// <summary>Reads a regular file using the same configured authoring/catalog authority.</summary>
    ValueTask<SavedRuleFileReadResult> ReadFileAsync(string documentReference, CancellationToken cancellationToken);

    /// <summary>Atomically publishes canonical UTF-8 only if the expected disk revision still matches.</summary>
    ValueTask<SavedRuleFileReadResult> CompareExchangeAsync(
        string documentReference, string canonicalText, SavedRuleFileRevision expectedRevision,
        CancellationToken cancellationToken);
}
