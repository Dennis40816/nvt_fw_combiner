using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>
/// One immutable Application result shared by General authoring consumers.
/// <see cref="FileStamp"/> identifies the retained immutable bytes used by execution.
/// </summary>
public sealed class GeneralSelectedFileInspection(
    string selectedPathHint,
    FileStamp fileStamp,
    string? displayNameHint = null,
    DateTimeOffset? lastWriteTimeUtcHint = null,
    ReadOnlyMemory<byte>? acceptedBytes = null)
{
    internal GeneralSelectedFileInspection(string selectedPathHint, SelectedFileContentInspection content)
        : this(selectedPathHint, content.FileStamp, content.DisplayNameHint, content.LastWriteTimeUtcHint)
    {
        Content = content;
    }

    /// <summary>Non-authoritative selected-path hint used for stale-result rejection.</summary>
    public string SelectedPathHint { get; } = !string.IsNullOrWhiteSpace(selectedPathHint)
        ? selectedPathHint
        : throw new ArgumentException("Selected path hint is required.", nameof(selectedPathHint));

    /// <summary>Accepted length and SHA-256 content identity.</summary>
    public FileStamp FileStamp { get; } = fileStamp;

    internal SelectedFileContentInspection? Content { get; } = acceptedBytes is { } bytes
        ? new SelectedFileContentInspection(bytes.ToArray()) : null;

    internal byte[]? AcceptedByteArray => Content?.AcceptedByteArray;

    /// <summary>Immutable complete bytes captured by this exact inspection.</summary>
    public ReadOnlyMemory<byte>? AcceptedBytes => Content?.AcceptedBytes;

    /// <summary>Non-authoritative display-name hint.</summary>
    public string? DisplayNameHint { get; } = displayNameHint is null ||
        !string.IsNullOrWhiteSpace(displayNameHint)
            ? displayNameHint
            : throw new ArgumentException("Display-name hint cannot be blank.", nameof(displayNameHint));

    /// <summary>Non-authoritative filesystem timestamp hint.</summary>
    public DateTimeOffset? LastWriteTimeUtcHint { get; } = lastWriteTimeUtcHint is null ||
        lastWriteTimeUtcHint.Value.Offset == TimeSpan.Zero
            ? lastWriteTimeUtcHint
            : throw new ArgumentException(
                "Last-write time hints must be normalized to UTC.",
                nameof(lastWriteTimeUtcHint));
}

/// <summary>Stable General selected-file inspection problem.</summary>
public sealed record GeneralSelectedFileInspectionIssue(
    string Code,
    string Message,
    string DefinitionId);

/// <summary>Closed result for one selected Customized Merge file.</summary>
public sealed record GeneralSelectedFileInspectionResult(
    GeneralSelectedFileInspection? Inspection,
    GeneralSelectedFileInspectionIssue? Issue)
{
    /// <summary>True only when one content-authoritative inspection was captured.</summary>
    public bool Succeeded => Inspection is not null && Issue is null;
}

/// <summary>Stable issue codes shared by desktop and CLI adapters.</summary>
public static class GeneralSelectedFileInspectionIssueCodes
{
    /// <summary>The selected file could not be read and content-identified.</summary>
    public const string InspectionFailed =
        "authoring.general.selected-file-inspection-failed";

    /// <summary>Validation or compilation received an uninspected selected file.</summary>
    public const string SnapshotRequired =
        "authoring.general.selected-file-snapshot-required";

}

/// <summary>
/// Application-owned inspection policy for selected Customized Merge mapping files.
/// </summary>
public sealed class GeneralSelectedFileInspectionService
{
    private readonly ISelectedFileContentInspector _inspector;
    private readonly long _maximumFileBytes;

    /// <summary>Creates the shared Application use case over one host adapter.</summary>
    public GeneralSelectedFileInspectionService(
        ISelectedFileContentInspector inspector,
        long maximumFileBytes = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(inspector);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumFileBytes);
        _inspector = inspector;
        _maximumFileBytes = maximumFileBytes;
    }

    /// <summary>Inspects one selected mapping file through the shared content-authoritative port.</summary>
    public async ValueTask<GeneralSelectedFileInspectionResult> InspectAsync(
        string definitionId,
        string selectedPath,
        CancellationToken cancellationToken)
    {
        List<GeneralSelectedFileInspectionIssue> issues = [];
        GeneralSelectedFileInspection? inspection = await TryInspectAsync(
            definitionId,
            selectedPath,
            issues,
            cancellationToken).ConfigureAwait(false);
        return new GeneralSelectedFileInspectionResult(
            inspection,
            issues.SingleOrDefault());
    }

    private async ValueTask<GeneralSelectedFileInspection?> TryInspectAsync(
        string definitionId,
        string selectedPath,
        List<GeneralSelectedFileInspectionIssue> issues,
        CancellationToken cancellationToken)
    {
        try
        {
            SelectedFileContentInspection inspected =
                await _inspector.InspectAsync(
                        selectedPath,
                        _maximumFileBytes,
                        cancellationToken)
                    .ConfigureAwait(false);
            return new GeneralSelectedFileInspection(selectedPath, inspected);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (SelectedFileSizeLimitExceededException exception)
        {
            issues.Add(new GeneralSelectedFileInspectionIssue(
                GeneralAuthoringIssueCodes.FileSizeExceeded,
                $"Selected Customized Merge file is {exception.ObservedBytes} bytes, exceeding the {(exception.IsCaptureStorageLimit ? "capture storage limit" : "resolved whole-file maximum")} {exception.MaximumBytes}.",
                definitionId));
            return null;
        }
        catch (Exception exception)
        {
            issues.Add(new GeneralSelectedFileInspectionIssue(
                GeneralSelectedFileInspectionIssueCodes.InspectionFailed,
                $"Selected Customized Merge file inspection failed ({exception.GetType().Name}).",
                definitionId));
            return null;
        }
    }
}
