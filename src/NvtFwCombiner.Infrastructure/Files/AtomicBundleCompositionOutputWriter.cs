using Nvt.Core.Files;
using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Infrastructure.Files;

/// <summary>One immutable accepted source artifact staged into an output bundle.</summary>
internal sealed class AtomicBundleArtifact
{
    internal AtomicBundleArtifact(
        string bindingId,
        string originalFileName,
        string acceptedIdentity,
        ReadOnlySpan<byte> bytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bindingId);
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(acceptedIdentity);
        BindingId = bindingId;
        OriginalFileName = originalFileName;
        AcceptedIdentity = acceptedIdentity;
        Bytes = bytes.ToArray();
    }

    internal AtomicBundleArtifact(string originalFileName, ReadOnlySpan<byte> bytes)
        : this(originalFileName, originalFileName, originalFileName, bytes)
    {
    }

    internal string BindingId { get; }

    internal string OriginalFileName { get; }

    internal string AcceptedIdentity { get; }

    internal ReadOnlyMemory<byte> Bytes { get; }
}

/// <summary>Path-free metadata for one dynamic artifact admitted before execution.</summary>
internal sealed record AtomicBundlePlannedArtifact(
    string Role,
    string BindingId,
    string SuggestedFileName);

/// <summary>Writes one file into a host-owned bundle staging directory.</summary>
internal interface IAtomicBundleFileWriter
{
    ValueTask WriteAsync(
        string path,
        ReadOnlyMemory<byte> bytes,
        CancellationToken cancellationToken);
}

/// <summary>Stages a complete output bundle beside its destination and promotes one directory atomically.</summary>
internal sealed partial class AtomicBundleCompositionOutputWriter :
    ICompositionOutputBundleWriter,
    ICompositionOutputCommitPreflight
{
    private readonly IReadOnlyList<AtomicBundleArtifact> _artifacts;
    private readonly IReadOnlyList<AtomicBundlePlannedArtifact> _additionalArtifacts;
    private readonly IReadOnlyList<ProtectedPathGuard.ProtectedPath> _additionalProtectedPaths;
    private readonly ProtectedPathGuard.ProtectedPath[] _sourcePaths;
    private readonly string _folderName;
    private readonly Func<string, ReadOnlyMemory<byte>, CancellationToken, ValueTask> _writeFile;
    private readonly string _parentDirectory;

    internal AtomicBundleCompositionOutputWriter(
        string parentDirectory,
        string folderName,
        IEnumerable<AtomicBundleArtifact> artifacts,
        IAtomicBundleFileWriter? fileWriter = null,
        IEnumerable<AtomicBundlePlannedArtifact>? additionalArtifacts = null,
        IEnumerable<ProtectedPathGuard.ProtectedPath>? additionalProtectedPaths = null)
    {
        ArgumentNullException.ThrowIfNull(artifacts);
        _parentDirectory = RootedPathGuard.ResolveExistingRoot(parentDirectory);
        AtomicBundlePathRules.EnsureWindowsName(
            folderName,
            "Bundle folder name",
            nameof(folderName));
        _folderName = folderName;
        _artifacts = [.. artifacts];
        _sourcePaths = [.. _artifacts.Select(static artifact => new ProtectedPathGuard.ProtectedPath(
            artifact.AcceptedIdentity, $"accepted source '{artifact.BindingId}'"))];
        _additionalArtifacts = [.. additionalArtifacts ?? []];
        _additionalProtectedPaths = [.. additionalProtectedPaths ?? []];
        _writeFile = fileWriter is null ? AtomicFileCompositionOutputWriter.WriteStagedFileAsync : fileWriter.WriteAsync;
    }

    public void EnsureCanCommit(string fileName, OutputNamingSummary? outputNaming)
    {
        _ = outputNaming;
        List<string> artifactNames = CreateArtifactNames(fileName);
        using IEnumerator<string> candidates = AtomicBundlePathRules.AvailableDirectories(_parentDirectory, _folderName).GetEnumerator();
        ValidateChildPaths(NextDestination(candidates), fileName, artifactNames);
    }

    public ValueTask<CompositionOutputCommitReceipt> CommitAsync(
        string fileName,
        ReadOnlyMemory<byte> outputBytes,
        CancellationToken cancellationToken)
    {
        return CommitBundleAsync(fileName, outputBytes, [], cancellationToken);
    }

    public async ValueTask<CompositionOutputCommitReceipt> CommitBundleAsync(
        string fileName,
        ReadOnlyMemory<byte> outputBytes,
        IReadOnlyList<CompositionOutputBundleCommitArtifact> additionalArtifacts,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(additionalArtifacts);
        ValidateAdditionalArtifacts(additionalArtifacts);
        List<string> artifactNames = CreateArtifactNames(fileName);
        using IEnumerator<string> candidates = AtomicBundlePathRules.AvailableDirectories(_parentDirectory, _folderName).GetEnumerator();
        string destination = NextDestination(candidates);
        ValidateChildPaths(destination, fileName, artifactNames);
        string stagingDirectory = Path.Combine(
            _parentDirectory,
            $".{Guid.NewGuid():N}.staging");
        AtomicBundlePathRules.EnsureSupportedPathLength(
            stagingDirectory,
            "Bundle staging directory");
        ValidateChildPaths(stagingDirectory, fileName, artifactNames);
        _ = Directory.CreateDirectory(stagingDirectory);
        try
        {
            List<CompositionOutputBundleArtifactReceipt> receipts = [];
            await StageAsync("output", null, fileName, outputBytes).ConfigureAwait(false);
            int nameIndex = 0;
            foreach (CompositionOutputBundleCommitArtifact artifact in additionalArtifacts)
            {
                await StageAsync(artifact.Role, artifact.BindingId, artifactNames[nameIndex++], artifact.Bytes).ConfigureAwait(false);
            }

            foreach (AtomicBundleArtifact source in _artifacts)
            {
                await StageAsync("source", source.BindingId, artifactNames[nameIndex++], source.Bytes).ConfigureAwait(false);
            }

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ValidateChildPaths(destination, fileName, artifactNames);
                CompositionOutputCommitReceipt receipt = AtomicFileCompositionOutputWriter.CreateBundleReceipt(destination, receipts);
                try
                {
                    Directory.Move(stagingDirectory, destination);
                    return receipt;
                }
                catch (IOException) when (AtomicBundlePathRules.DestinationExists(destination))
                {
                    destination = NextDestination(candidates);
                }
            }

            async ValueTask StageAsync(string role, string? bindingId, string name, ReadOnlyMemory<byte> bytes)
            {
                await WriteArtifactAsync(Path.Combine(stagingDirectory, name), role, bytes, cancellationToken).ConfigureAwait(false);
                receipts.Add(AtomicFileCompositionOutputWriter.CreateArtifactReceipt(role, bindingId, name, bytes.Span));
            }
        }
        catch (Exception exception)
        {
            try
            {
                if (Directory.Exists(stagingDirectory))
                {
                    Directory.Delete(stagingDirectory, recursive: true);
                }
            }
            catch (Exception cleanupException)
            {
                exception.Data["BundleStagingCleanupFailure"] = cleanupException;
            }

            throw;
        }
    }

    private void ValidateAdditionalArtifacts(
        IReadOnlyList<CompositionOutputBundleCommitArtifact> additionalArtifacts)
    {
        if (additionalArtifacts.Count != _additionalArtifacts.Count)
        {
            throw new InvalidOperationException(
                "Bundle commit artifacts do not match the admitted dynamic artifact count.");
        }

        for (int index = 0; index < additionalArtifacts.Count; index++)
        {
            CompositionOutputBundleCommitArtifact actual = additionalArtifacts[index];
            AtomicBundlePlannedArtifact expected = _additionalArtifacts[index];
            if (!StringComparer.Ordinal.Equals(actual.Role, expected.Role) ||
                !StringComparer.Ordinal.Equals(actual.BindingId, expected.BindingId) ||
                !StringComparer.Ordinal.Equals(
                    actual.SuggestedFileName,
                    expected.SuggestedFileName))
            {
                throw new InvalidOperationException(
                    "Bundle commit artifacts do not match the admitted dynamic artifact plan.");
            }
        }
    }

    private void ValidateChildPaths(
        string directory,
        string outputFileName,
        List<string> sourceNames)
    {
        string outputPath = Path.Combine(directory, outputFileName);
        AtomicBundlePathRules.EnsureSupportedPathLength(
            outputPath,
            "Bundle output path");
        ProtectedPathGuard.EnsureDoesNotAlias(
            outputPath,
            "Bundle output path",
            _sourcePaths,
            nameof(outputFileName));
        for (int index = 0; index < sourceNames.Count; index++)
        {
            ValidateArtifactPath(directory, sourceNames[index], _sourcePaths, nameof(sourceNames),
                index < _additionalArtifacts.Count &&
                StringComparer.Ordinal.Equals(_additionalArtifacts[index].Role, "intermediate"));
        }
    }

    private List<string> CreateArtifactNames(string outputFileName)
    {
        AtomicBundlePathRules.EnsureWindowsName(
            outputFileName,
            "Output filename",
            nameof(outputFileName));
        foreach (AtomicBundlePlannedArtifact artifact in _additionalArtifacts)
        {
            AtomicBundlePathRules.EnsureWindowsName(
                artifact.SuggestedFileName,
                "Bundle additional-delivery filename",
                nameof(artifact.SuggestedFileName));
        }

        foreach (AtomicBundleArtifact artifact in _artifacts)
        {
            AtomicBundlePathRules.EnsureWindowsName(
                artifact.OriginalFileName,
                "Bundle source filename",
                nameof(artifact.OriginalFileName));
        }

        List<string> names = AtomicBundlePathRules.AllocateArtifactNames(
            outputFileName,
            _additionalArtifacts.Select(static artifact => artifact.SuggestedFileName),
            _artifacts.Select(static artifact => artifact.OriginalFileName));
        foreach (string name in names)
        {
            AtomicBundlePathRules.EnsureWindowsName(name, "Bundle collision filename", nameof(outputFileName));
        }

        return names;
    }

    private static string NextDestination(IEnumerator<string> candidates)
    {
        if (!candidates.MoveNext())
        {
            throw new IOException($"Bundle destination remained occupied after {AtomicBundlePathRules.MaximumPromotionAttempts} attempts.");
        }

        // The skipped occupied candidates were never length-checked; the next one is longer, so its path
        // length is checked first to keep the earlier PathTooLongException for an overlong location.
        string path = candidates.Current;
        AtomicBundlePathRules.EnsureSupportedPathLength(path, "Bundle destination directory");
        AtomicBundlePathRules.EnsureWindowsName(Path.GetFileName(path), "Bundle destination folder", "suffix");
        return path;
    }
}
