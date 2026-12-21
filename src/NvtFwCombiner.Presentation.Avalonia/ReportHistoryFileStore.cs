using System.Text.Json;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using static Nvt.Core.Persistence.LocalJsonDocument;

namespace NvtFwCombiner.Presentation.Avalonia;

/// <summary>Schema-v1 projection over the bounded platform file adapter.</summary>
internal static class ReportHistoryFileStore
{
    private const int SchemaVersion = 1;
    private const string HistoryFileName = "report-history.v1.json";
    internal const long MaximumHistoryFileBytes = 64L * 1024 * 1024;

    /// <summary>Gets the report-history path inside the host-composed local-state directory.</summary>
    internal static string PathIn(string localStateDirectory)
    {
        return GetPath(localStateDirectory, HistoryFileName);
    }

    internal static async Task<(IReadOnlyList<ReportHistorySnapshot> Snapshots, string? ReadError)> LoadAsync(
        ILocalFileStore files,
        string path,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(files);
        try
        {
            ReportHistoryFile? file = await files.ReadAsync(
                    path,
                    MaximumHistoryFileBytes,
                    DeserializeAsync<ReportHistoryFile>,
                    cancellationToken)
                .ConfigureAwait(false);
            IReadOnlyList<ReportHistorySnapshot> snapshots = file?.SchemaVersion == SchemaVersion
                ? [.. (file.Entries ?? []).Select(ToSnapshot).OfType<ReportHistorySnapshot>()]
                : [];
            return (snapshots, null);
        }
        catch (LocalFileNotFoundException)
        {
            return ([], null);
        }
        catch (Exception exception) when (exception is LocalFileReadException or JsonException or NotSupportedException)
        {
            return ([], exception.Message);
        }
    }

    internal static async Task SaveAsync(
        ILocalFileStore files,
        string path,
        IEnumerable<ReportHistorySnapshot> snapshots,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(snapshots);
        List<ReportHistorySnapshot> retained = RetainPayloadBudget(snapshots);
        byte[] encoded = Serialize(retained);
        if (encoded.LongLength > MaximumHistoryFileBytes)
        {
            retained = [.. retained.Select(ReportPresentationViewModel.OmitDerivableReportHistoryMetadata)];
            encoded = Serialize(retained);
        }

        while (encoded.LongLength > MaximumHistoryFileBytes && retained.Count > 1)
        {
            retained.RemoveAt(retained.Count - 1);
            encoded = Serialize(retained);
        }

        if (encoded.LongLength > MaximumHistoryFileBytes)
        {
            throw new ReportHistoryPersistenceException(
                ReportHistoryPersistenceFailure.EntryTooLargeToPersist,
                "The newest report cannot fit the 64 MiB report-history envelope.");
        }

        await files.WriteAsync(path, encoded, cancellationToken).ConfigureAwait(false);
    }

    private static List<ReportHistorySnapshot> RetainPayloadBudget(IEnumerable<ReportHistorySnapshot> snapshots)
    {
        var retained = new List<ReportHistorySnapshot>(ReportPresentationViewModel.MaxReportHistoryEntries);
        long bytes = 0;
        foreach (ReportHistorySnapshot snapshot in snapshots
                     .Where(snapshot => !string.IsNullOrWhiteSpace(snapshot.ReportJson))
                     .Take(ReportPresentationViewModel.MaxReportHistoryEntries))
        {
            long candidate = ReportHistoryEntryViewModel.GetStoredByteCount(snapshot);
            if (ReportPresentationViewModel.TryRetainHistoryBytes(ref bytes, candidate))
            {
                retained.Add(snapshot);
            }
        }

        return retained;
    }

    private static byte[] Serialize(IReadOnlyList<ReportHistorySnapshot> snapshots)
    {
        return JsonSerializer.SerializeToUtf8Bytes(
            new ReportHistoryFile(
                SchemaVersion,
                [.. snapshots.Select(snapshot => new ReportHistoryFileEntry(
                    snapshot.SourceName,
                    snapshot.ReportJson,
                    snapshot.OutputArtifactPath,
                    snapshot.Metadata))]),
            CreateOptions());
    }

    private static ReportHistorySnapshot? ToSnapshot(ReportHistoryFileEntry entry)
    {
        return string.IsNullOrWhiteSpace(entry.ReportJson)
            ? null
            : new(
                entry.SourceName ?? string.Empty,
                entry.ReportJson,
                entry.OutputArtifactPath ?? string.Empty,
                entry.Metadata);
    }

    private sealed record ReportHistoryFile(
        int SchemaVersion,
        IReadOnlyList<ReportHistoryFileEntry>? Entries);

    private sealed record ReportHistoryFileEntry(
        string? SourceName,
        string? ReportJson,
        string? OutputArtifactPath,
        ReportHistoryMetadataSnapshot? Metadata = null);
}

internal enum ReportHistoryPersistenceFailure
{
    EntryTooLargeToPersist,
}

internal sealed class ReportHistoryPersistenceException(
    ReportHistoryPersistenceFailure failure,
    string message) : IOException(message)
{
    internal ReportHistoryPersistenceFailure Failure { get; } = failure;
}
