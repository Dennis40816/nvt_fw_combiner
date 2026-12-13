using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

/// <summary>
/// Adapts fixed-workflow CLI paths to the shared bounded stable local-file reader.
/// Compiler-owned input contracts remain the sole per-slot resource-policy owner.
/// </summary>
internal static class CliFixedWorkflowInputReader
{
    internal static async ValueTask<IReadOnlyList<CompiledAuthoringSelectedInput>> ReadAsync(
        ILocalFileStore localFiles,
        CompiledAuthoringSelectionSnapshot selection,
        IReadOnlyDictionary<string, string> paths,
        (string SlotId, byte[] Bytes)? prerequisite,
        CancellationToken cancellationToken)
    {
        CompiledComposition? composition = selection.Catalog.Routes.Single().ExactCapability?.CompiledComposition;
        if (composition is null &&
            paths.Keys.Any(space => selection.InputBindings.Count(binding => binding.AddressSpaceId == space) != 1))
        {
            throw new ArgumentException("Each selected path requires one trusted input declaration.", nameof(paths));
        }

        IReadOnlyDictionary<string, byte[]> inputs = await ReadSlotsAsync(
            localFiles, paths, composition, prerequisite, cancellationToken).ConfigureAwait(false);
        return [.. inputs.Select(pair => new CompiledAuthoringSelectedInput(pair.Key, paths[pair.Key], pair.Value))];
    }

    internal static async ValueTask<IReadOnlyDictionary<string, byte[]>> ReadSlotsAsync(
        ILocalFileStore localFiles,
        IReadOnlyDictionary<string, string> paths,
        CompiledComposition? composition,
        (string SlotId, byte[] Bytes)? prerequisite,
        CancellationToken cancellationToken)
    {
        // Keep logical order (discovery input first) while applying the tightest limit to each physical read.
        Dictionary<string, string> sources = new(StringComparer.Ordinal);
        Dictionary<string, (string SlotId, long Maximum)> limits = new(StringComparer.Ordinal);
        foreach ((string slotId, string path) in paths.OrderByDescending(pair => pair.Key == prerequisite?.SlotId))
        {
            string source = slotId;
            try
            {
                foreach (string candidate in limits.Keys)
                {
                    if (paths[candidate] == path ||
                        await localFiles.RefersToSameFileAsync(paths[candidate], path, cancellationToken).ConfigureAwait(false))
                    {
                        source = candidate;
                        break;
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                throw new CliFixedWorkflowInputReadException(slotId, path, new LocalFileReadException(exception.Message, exception));
            }

            sources.Add(slotId, source);
            long maximum = composition is null
                ? CompiledInputArtifactInspectionService.MaximumContentReadBytes
                : CompiledInputArtifactInspectionService.ResolveMaximumContentReadBytes(composition, slotId);
            if (!limits.TryGetValue(source, out (string SlotId, long Maximum) limit) || maximum < limit.Maximum)
            {
                limits[source] = (slotId, maximum);
            }
        }

        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal);
        foreach ((string slotId, string source) in sources)
        {
            if (slotId != source)
            {
                inputs.Add(slotId, inputs[source]);
                continue;
            }

            (string limitingSlot, long maximum) = limits[source];
            try
            {
                if (prerequisite is { } captured && slotId == captured.SlotId)
                {
                    if (captured.Bytes.LongLength > maximum)
                    {
                        throw new LocalFileTooLargeException(
                            $"File length {captured.Bytes.LongLength} exceeds the {maximum}-byte limit.");
                    }
                    inputs.Add(slotId, captured.Bytes);
                }
                else
                {
                    inputs.Add(slotId, await ReadBytesAsync(localFiles, paths[source], maximum, cancellationToken)
                        .ConfigureAwait(false));
                }
            }
            catch (LocalFileReadException exception)
            {
                string failedSlot = exception is LocalFileTooLargeException ? limitingSlot : source;
                throw new CliFixedWorkflowInputReadException(failedSlot, paths[failedSlot], exception);
            }
        }

        return inputs;
    }

    internal static ValueTask<byte[]> ReadBytesAsync(
        ILocalFileStore localFiles,
        string path,
        long maximumBytes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(localFiles);
        return localFiles.ReadAsync(
            path,
            maximumBytes,
            ILocalFileStore.ReadSnapshotBytesAsync,
            cancellationToken);
    }
}

internal sealed class CliFixedWorkflowInputReadException(
    string addressSpaceId,
    string path,
    LocalFileReadException innerException)
    : IOException(innerException.Message, innerException)
{
    internal string AddressSpaceId { get; } = addressSpaceId;

    internal string Path { get; } = path;

    internal bool IsMissing { get; } = innerException is LocalFileNotFoundException;
}
