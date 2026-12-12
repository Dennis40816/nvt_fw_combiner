using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

/// <summary>
/// Adapts fixed-workflow CLI paths to the shared bounded stable local-file reader.
/// Compiler-owned input contracts remain the sole per-slot resource-policy owner.
/// </summary>
internal static class CliFixedWorkflowInputReader
{
    internal static ValueTask<IReadOnlyList<CompiledAuthoringSelectedInput>> ReadAsync(
        ILocalFileStore localFiles,
        CompiledComposition composition,
        IReadOnlyDictionary<string, string> pathsByAddressSpace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(localFiles);
        ArgumentNullException.ThrowIfNull(composition);
        ArgumentNullException.ThrowIfNull(pathsByAddressSpace);
        return ReadCoreAsync(localFiles, pathsByAddressSpace,
            addressSpaceId => CompiledInputArtifactInspectionService.ResolveMaximumContentReadBytes(composition, addressSpaceId),
            cancellationToken);
    }

    internal static ValueTask<IReadOnlyList<CompiledAuthoringSelectedInput>> ReadAsync(
        ILocalFileStore localFiles, IReadOnlyList<CompiledAuthoringInputBinding> declarations,
        IReadOnlyDictionary<string, string> pathsByAddressSpace, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(localFiles);
        ArgumentNullException.ThrowIfNull(declarations);
        ArgumentNullException.ThrowIfNull(pathsByAddressSpace);
        return pathsByAddressSpace.Keys.Any(space => declarations.Count(binding => binding.AddressSpaceId == space) != 1)
            ? throw new ArgumentException("Each selected path requires one trusted input declaration.", nameof(pathsByAddressSpace))
            : ReadCoreAsync(localFiles, pathsByAddressSpace,
                static _ => CompiledInputArtifactInspectionService.MaximumContentReadBytes, cancellationToken);
    }

    private static async ValueTask<IReadOnlyList<CompiledAuthoringSelectedInput>> ReadCoreAsync(
        ILocalFileStore localFiles, IReadOnlyDictionary<string, string> pathsByAddressSpace,
        Func<string, long> maximumForSpace, CancellationToken cancellationToken)
    {
        List<CompiledAuthoringSelectedInput> inputs = [];
        foreach ((string addressSpaceId, string path) in pathsByAddressSpace)
        {
            byte[] bytes = await ReadSlotAsync(localFiles, addressSpaceId, path, cancellationToken,
                maximumForSpace(addressSpaceId)).ConfigureAwait(false);
            inputs.Add(new CompiledAuthoringSelectedInput(addressSpaceId, path, bytes));
        }

        return inputs;
    }

    internal static async ValueTask<byte[]> ReadSlotAsync(
        ILocalFileStore localFiles, string slotId, string path, CancellationToken cancellationToken,
        long maximumBytes = CompiledInputArtifactInspectionService.MaximumContentReadBytes)
    {
        try
        {
            return await ReadBytesAsync(localFiles, path, maximumBytes, cancellationToken).ConfigureAwait(false);
        }
        catch (LocalFileReadException exception)
        {
            throw new CliFixedWorkflowInputReadException(slotId, exception);
        }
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

internal sealed class CliFixedWorkflowInputReadException(string slotId, LocalFileReadException innerException)
    : IOException(innerException.Message, innerException)
{
    internal CompositionIssue ToIssue(string? standardMergeIc = null)
    {
        string message = InnerException is LocalFileNotFoundException ? slotId switch
        {
            CompositionSlotIds.ReplaceBase => "Base firmware BIN path does not exist.",
            CompositionAddressSpaceIds.DpInput when standardMergeIc is not null =>
                $"Selected DP BIN path does not exist for {standardMergeIc} Standard Merge.",
            _ => Message,
        } : Message;
        return new CompositionIssue(CompositionPlanningIssueCodes.InputArtifactReadFailed, message, slotId);
    }
}
