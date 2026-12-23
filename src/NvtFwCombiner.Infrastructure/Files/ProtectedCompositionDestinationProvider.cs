using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Files;

/// <summary>Creates path-protected atomic filesystem destinations for composition output.</summary>
internal sealed partial class ProtectedCompositionDestinationProvider :
    ICompositionExecutionDestinationProvider
{
    public CompositionExecutionDestination Prepare(
        CompositionExecutionDestinationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.Build)
        {
            return new CompositionExecutionDestination(null, null);
        }

        List<ProtectedPathGuard.ProtectedPath> protectedPaths =
            ProtectedPathGuard.CreateProtectedPaths(request.Bindings, outputPath: null);
        protectedPaths.AddRange(request.AdditionalProtectedPaths.Select(static path =>
            new ProtectedPathGuard.ProtectedPath(path.Path, path.Description)));
        if (request.BundleDelivery is null && !request.OutputPathUsesAutomaticName &&
            EnsurePrimaryDoesNotAlias(
                ProtectedPathGuard.CombineFullPath(
                    request.OutputDirectory,
                    request.OutputFileName),
                protectedPaths,
                nameof(request.OutputFileName)) is { } primaryRefusal)
        {
            return new CompositionExecutionDestination(null, null) { Refusal = primaryRefusal };
        }

        (string? intermediatePath, CompositionRefusal? intermediateRefusal) = EnsureIntermediateDestination(request, protectedPaths);
        if (intermediateRefusal is not null)
        {
            return new CompositionExecutionDestination(null, null) { Refusal = intermediateRefusal };
        }

        ICompositionOutputWriter outputWriter = request.BundleDelivery is { } bundle
            ? new AtomicBundleCompositionOutputWriter(
                bundle.ParentDirectory,
                bundle.FolderName,
                bundle.Sources.Select(static source => new AtomicBundleArtifact(
                    source.Summary.BindingId,
                    source.Summary.OriginalFileName,
                    source.AcceptedIdentity,
                    source.Bytes.Span)),
                additionalArtifacts: CreatePlannedArtifacts(request),
                additionalProtectedPaths: protectedPaths)
            : new ProtectedCompositionOutputWriter(
                new AtomicFileCompositionOutputWriter(
                    request.OutputDirectory,
                    overwrite: true),
                request.OutputDirectory,
                protectedPaths);
        if (intermediatePath is not null && request.AdditionalDelivery is not null)
        {
            protectedPaths.Add(new(intermediatePath, "mandatory intermediate"));
        }
        ICompositionDeliveryWriter? deliveryWriter = request.AdditionalDelivery is null
            ? null
            : new ProtectedCompositionDeliveryWriter(
                request.OutputDirectory,
                request.AdditionalDelivery,
                protectedPaths);
        return new CompositionExecutionDestination(outputWriter, deliveryWriter);
    }

    private sealed partial class ProtectedCompositionOutputWriter :
        ICompositionOutputBundleWriter,
        ICompositionOutputCommitPreflight
    {
        private readonly ICompositionOutputBundleWriter _inner;
        private readonly string _outputDirectory;
        private readonly IReadOnlyList<ProtectedPathGuard.ProtectedPath> _protectedPaths;

        internal ProtectedCompositionOutputWriter(
            ICompositionOutputBundleWriter inner,
            string outputDirectory,
            IEnumerable<ProtectedPathGuard.ProtectedPath> protectedPaths)
        {
            ArgumentNullException.ThrowIfNull(inner);
            ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
            ArgumentNullException.ThrowIfNull(protectedPaths);
            _inner = inner;
            _outputDirectory = Path.GetFullPath(outputDirectory);
            _protectedPaths = [.. protectedPaths];
        }

        public CompositionRefusal? EnsureCanCommit(
            string fileName,
            OutputNamingSummary? outputNaming)
        {
            return EnsurePrimaryOutputPath(fileName).Refusal;
        }

        public async ValueTask<(CompositionOutputCommitReceipt? Receipt, CompositionRefusal? Refusal)> CommitAsync(
            string fileName,
            ReadOnlyMemory<byte> outputBytes,
            CancellationToken cancellationToken)
        {
            (_, CompositionRefusal? refusal) = EnsurePrimaryOutputPath(fileName);
            return refusal is null
                ? await _inner.CommitAsync(fileName, outputBytes, cancellationToken).ConfigureAwait(false)
                : (null, refusal);
        }

        private (string? Path, CompositionRefusal? Refusal) EnsurePrimaryOutputPath(string fileName)
        {
            AtomicBundlePathRules.EnsureWindowsName(fileName, "Output filename", nameof(fileName));
            string outputPath = ProtectedPathGuard.CombineFullPath(
                _outputDirectory,
                fileName);
            CompositionRefusal? refusal = EnsurePrimaryDoesNotAlias(
                outputPath,
                _protectedPaths,
                nameof(fileName));
            return refusal is null ? (outputPath, null) : (null, refusal);
        }
    }

    private sealed class ProtectedCompositionDeliveryWriter :
        ICompositionDeliveryWriter
    {
        private readonly string _primaryOutputDirectory;
        private readonly IReadOnlyList<ProtectedPathGuard.ProtectedPath> _protectedPaths;
        private readonly CompositionExecutionDeliveryTarget _selection;
        private string? _resolvedOutputPath;

        internal ProtectedCompositionDeliveryWriter(
            string primaryOutputDirectory,
            CompositionExecutionDeliveryTarget selection,
            IEnumerable<ProtectedPathGuard.ProtectedPath> protectedPaths)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(primaryOutputDirectory);
            ArgumentNullException.ThrowIfNull(selection);
            ArgumentNullException.ThrowIfNull(protectedPaths);
            ArgumentException.ThrowIfNullOrWhiteSpace(selection.DeliveryKind);
            ArgumentException.ThrowIfNullOrWhiteSpace(selection.Target.Directory);
            _primaryOutputDirectory = Path.GetFullPath(primaryOutputDirectory);
            _selection = selection;
            _protectedPaths =
            [
                .. selection.ProtectedPaths.Select(static path =>
                    new ProtectedPathGuard.ProtectedPath(
                        path.Path,
                        path.Description)),
                .. protectedPaths,
            ];
        }

        public string DeliveryKind => _selection.DeliveryKind;

        public string EnsureCanCommit(
            string primaryOutputFileName,
            string suggestedDeliveryFileName)
        {
            string primaryOutputPath = ProtectedPathGuard.CombineFullPath(
                _primaryOutputDirectory,
                primaryOutputFileName);
            string deliveryOutputPath = Path.Combine(
                Path.GetFullPath(_selection.Target.Directory),
                (_selection.Target as OutputTarget.Explicit)?.FileName ?? suggestedDeliveryFileName);
            string outputFileName = Path.GetFileName(deliveryOutputPath);
            AtomicBundlePathRules.EnsureWindowsName(
                outputFileName, "Additional delivery filename", nameof(suggestedDeliveryFileName));

            ProtectedPathGuard.EnsureDoesNotAlias(
                deliveryOutputPath,
                StringComparer.Ordinal.Equals(
                    _selection.DeliveryKind,
                    CompiledAdditionalDelivery.AbAFlashCodeKind)
                        ? "A FlashCode output path"
                        : "Additional delivery output path",
                [
                    .. _protectedPaths,
                    new ProtectedPathGuard.ProtectedPath(
                        primaryOutputPath,
                        "Primary composition output"),
                ],
                nameof(suggestedDeliveryFileName));
            _resolvedOutputPath = deliveryOutputPath;
            return outputFileName;
        }

        public async ValueTask<string> CommitAsync(
            string deliveryFileName,
            ReadOnlyMemory<byte> outputBytes,
            CancellationToken cancellationToken)
        {
            string outputPath = _resolvedOutputPath ?? throw new InvalidOperationException(
                "Additional delivery must pass output-target preflight before commit.");
            if (!StringComparer.Ordinal.Equals(
                    Path.GetFileName(outputPath),
                    deliveryFileName))
            {
                throw new InvalidOperationException(
                    "Additional delivery filename changed after output-target preflight.");
            }

            AtomicFileCompositionOutputWriter writer = new(Path.GetDirectoryName(outputPath)!, overwrite: true);
            (CompositionOutputCommitReceipt? receipt, _) = await writer.CommitAsync(
                    deliveryFileName,
                    outputBytes,
                    cancellationToken)
                .ConfigureAwait(false);
            return receipt!.OutputId;
        }
    }
}
