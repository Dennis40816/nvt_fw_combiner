using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Runs preview and build through the shared composition engine.</summary>
public sealed partial class CompositionRunService
{
    private readonly IArtifactReader _artifactReader;
    private readonly ISystemClock _clock;
    private readonly ICompositionOutputWriter? _outputWriter;
    private readonly IExternalProcessor? _externalProcessor;
    private readonly ICompositionDeliveryWriter? _deliveryWriter;
    private readonly IUserScriptRunPreparation? _userScriptPreparation;
    private readonly UserScriptSequence? _userScripts;

    /// <summary>Creates a run service with read-only preview support.</summary>
    public CompositionRunService(IArtifactReader artifactReader, ISystemClock clock)
        : this(artifactReader, clock, null)
    {
    }

    /// <summary>Creates a run service with preview and build support.</summary>
    public CompositionRunService(
        IArtifactReader artifactReader,
        ISystemClock clock,
        ICompositionOutputWriter? outputWriter)
        : this(artifactReader, clock, outputWriter, null)
    {
    }

    /// <summary>Creates a run service with preview, build, and external processor support.</summary>
    public CompositionRunService(
        IArtifactReader artifactReader,
        ISystemClock clock,
        ICompositionOutputWriter? outputWriter,
        IExternalProcessor? externalProcessor)
        : this(artifactReader, clock, outputWriter, externalProcessor, null)
    {
    }

    /// <summary>Creates a run service with one optional compiled additional-delivery writer.</summary>
    public CompositionRunService(
        IArtifactReader artifactReader,
        ISystemClock clock,
        ICompositionOutputWriter? outputWriter,
        IExternalProcessor? externalProcessor,
        ICompositionDeliveryWriter? deliveryWriter,
        IUserScriptRunPreparation? userScriptPreparation = null,
        UserScriptSequence? userScripts = null)
    {
        ArgumentNullException.ThrowIfNull(artifactReader);
        ArgumentNullException.ThrowIfNull(clock);

        _artifactReader = artifactReader;
        _clock = clock;
        _outputWriter = outputWriter;
        _externalProcessor = externalProcessor;
        _deliveryWriter = deliveryWriter;
        _userScriptPreparation = userScriptPreparation;
        _userScripts = userScripts;
    }

    /// <summary>Reuses the sequence owner with the accepted run's configured script host and library.</summary>
    internal CompositionRunService(IArtifactReader reader, ISystemClock clock,
        ICompositionOutputWriter? writer, IExternalProcessor? processor, ICompositionDeliveryWriter? delivery,
        IUserScriptRunPreparation? preparation, IUserScriptHost? host, IUserScriptLibrary? library)
        : this(reader, clock, writer, processor, delivery, preparation,
            host is null ? null : new UserScriptSequence(host, library!))
    {
    }

    /// <summary>
    /// Resolves an automatic output filename from the same immutable accepted input snapshots as execution,
    /// without executing composition, processors, staging, or output publication.
    /// </summary>
    public async ValueTask<CompositionOutputNamePreview> ResolveOutputNameAsync(
        CompositionRunRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        (DateTimeOffset startedAtUtc, DateTimeOffset runDateLocal) = CompositionRunTime.Capture(_clock, request.NamingInstant);
        BoundInputs boundInputs = await ReadInputsAsync(request, cancellationToken).ConfigureAwait(false);
        OutputNameResolution outputName = NameOutput(request, boundInputs, startedAtUtc, runDateLocal);
        return new CompositionOutputNamePreview(
            outputName,
            [.. boundInputs.Issues, .. boundInputs.AdvisoryIssues],
            boundInputs.IssueCauses);
    }

    private static OutputNameResolution NameOutput(
        CompositionRunRequest request,
        BoundInputs boundInputs,
        DateTimeOffset startedAtUtc,
        DateTimeOffset runDateLocal)
    {
        OutputNameResolution outputName = request.PreparedOutputName ??
            (boundInputs.Issues.Count == 0
            ? CompiledOutputNameResolver.Resolve(
                request,
                boundInputs.InputBytes,
                boundInputs.InputSummaries,
                startedAtUtc, runDateLocal: runDateLocal)
            : OutputNameResolution.Static(request.OutputFileName));
        return VendorFooterOutputNaming.Apply(outputName, request.VendorFooter);
    }

    /// <summary>Runs a Preview or commits the validated result for Build.</summary>
    public ValueTask<CompositionRunResult> PreviewOrBuildAsync(
        CompositionRunRequest request,
        bool build,
        CancellationToken cancellationToken)
    {
        return RunAsync(request, build, null, cancellationToken);
    }

    /// <summary>Runs the same operation with a bounded lifecycle feed.</summary>
    public ValueTask<CompositionRunResult> PreviewOrBuildAsync(
        CompositionRunRequest request,
        bool build,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return RunAsync(request, build, progress, cancellationToken);
    }

    private async ValueTask<CompositionRunResult> RunAsync(
        CompositionRunRequest request,
        bool commitOutput,
        CompositionRunProgressFeed? progress,
        CancellationToken cancellationToken)
    {
        if (commitOutput && _outputWriter is null)
        {
            throw new InvalidOperationException("Build requires an output writer.");
        }

        ArgumentNullException.ThrowIfNull(request);
        progress?.Start(request.RunId);
        try
        {
            var publisher = new CompositionRunProgressPublisher(request, commitOutput, progress);
            return await ExecuteAsync(request, commitOutput, publisher, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            progress?.Complete();
        }
    }

    private async ValueTask<CompositionRunResult> ExecuteAsync(
        CompositionRunRequest request,
        bool commitOutput,
        CompositionRunProgressPublisher progressPublisher,
        CancellationToken cancellationToken)
    {
        (DateTimeOffset startedAtUtc, DateTimeOffset runDateLocal) = CompositionRunTime.Capture(_clock, request.NamingInstant);
        progressPublisher.Report(CompositionRunPhase.Preparing);

        progressPublisher.Report(CompositionRunPhase.ReadingInputs);
        BoundInputs boundInputs = await ReadInputsAsync(request, cancellationToken).ConfigureAwait(false);
        OutputNameResolution outputName = NameOutput(request, boundInputs, startedAtUtc, runDateLocal);
        CompositionIssue[] outputNameBlockingIssues =
        [
            .. outputName.Issues.Where(static issue =>
                string.Equals(
                    issue.Severity,
                    CompositionIssueSeverity.Error,
                    StringComparison.Ordinal)),
        ];
        CompositionIssue[] preparationIssues =
        [
            .. boundInputs.Issues,
            .. outputNameBlockingIssues,
        ];
        if (commitOutput && preparationIssues.Length == 0 &&
            _outputWriter is ICompositionOutputCommitPreflight outputPreflight)
        {
            // The renderer has now bound the name to these exact accepted snapshots.  Perform
            // filesystem identity admission before plan execution or any staged processor work.
            outputPreflight.EnsureCanCommit(outputName.FileName, outputName.Summary);
        }
        CompositionIntermediatePublication.RefuseEqualNames(commitOutput ? request.PreparedIntermediate : null, outputName.FileName);
        CompositionAdditionalDeliveryPlan? deliveryPlan = null;
        string? deliveryFileName = null;
        if (commitOutput && preparationIssues.Length == 0 && _deliveryWriter is not null)
        {
            deliveryPlan = CompositionAdditionalDeliveryPlanner.TryCreate(
                    request.CompiledComposition,
                    outputName.Summary,
                    _deliveryWriter.DeliveryKind)
                ?? throw new InvalidOperationException(
                    $"The selected profile does not declare additional delivery '{_deliveryWriter.DeliveryKind}'.");
            if (request.VendorFooter is { } footer) { deliveryPlan = deliveryPlan.WithVendorFooter(footer); }
            deliveryFileName = _deliveryWriter.EnsureCanCommit(
                outputName.FileName,
                deliveryPlan.SuggestedFileName);
        }
        var executedCommandsByOperationId = new Dictionary<string, IReadOnlyList<ExternalProcessInvocation>>(StringComparer.Ordinal);
        CompositionExecutionResult execution;
        CompositionExecutionResult? mappingExecution = null;
        CompositionUserScriptRunSummary? userScripts = null;
        if (preparationIssues.Length == 0)
        {
            progressPublisher.Report(CompositionRunPhase.ExecutingComposition);
            if (request.UserScriptRequest is not null)
            {
                (execution, mappingExecution, userScripts) = await ExecuteWithUserScriptsAsync(
                    request, boundInputs, executedCommandsByOperationId, progressPublisher, cancellationToken)
                    .ConfigureAwait(false);
            }
            else
            {
                execution = await ExecutePlanAsync(
                        request,
                        boundInputs,
                        executedCommandsByOperationId,
                        progressPublisher,
                        cancellationToken, runDateLocal)
                    .ConfigureAwait(false);
            }
        }
        else
        {
            execution = CompositionExecutionResult.Failed(preparationIssues);
        }

        List<FinalOutputValidationEvaluation> finalOutputValidations;
        if (execution.Status == CompositionExecutionStatus.Succeeded)
        {
            progressPublisher.Report(CompositionRunPhase.ValidatingOutput);
            finalOutputValidations = EvaluateFinalOutput(
                request.CompiledComposition,
                boundInputs.InputBytes,
                execution.OutputBytes);
        }
        else
        {
            finalOutputValidations = CreateSkippedFinalOutputValidations(request.CompiledComposition);
        }
        (string? inspectionOutputSpaceId, string? inspectionReferenceSpaceId, byte[]? inspectionReferenceBytes) = GetInspectionReference(
            request,
            execution.Status,
            boundInputs.InputBytes,
            execution.OutputBytes.Length);
        OutputDifferenceSummary[] outputDifferences = [
            .. CreateOutputDifferences(request, boundInputs.InputBytes, inspectionReferenceBytes, execution.OutputBytes),
        ];
        List<CompositionIssue> runIssues = [
            .. request.AdvisoryIssues,
            .. boundInputs.AdvisoryIssues,
            .. outputName.Issues.Where(static issue =>
                !string.Equals(
                    issue.Severity,
                    CompositionIssueSeverity.Error,
                    StringComparison.Ordinal)),
            .. finalOutputValidations
                .Where(static evaluation => evaluation.Issue is not null)
                .Select(static evaluation => evaluation.Issue!),
            .. CreateOutputDifferenceIssues(outputDifferences),
        ];
        bool finalOutputAccepted = !finalOutputValidations.Any(static evaluation => evaluation.BlocksPublication);
        bool outputDifferencesAccepted = outputDifferences.All(static difference => difference.IsAccepted);
        CompositionExecutionStatus runStatus = execution.Status == CompositionExecutionStatus.Succeeded &&
            finalOutputAccepted && outputDifferencesAccepted
            ? CompositionExecutionStatus.Succeeded
            : CompositionExecutionStatus.Failed;

        if (commitOutput && runStatus == CompositionExecutionStatus.Succeeded && mappingExecution is not null &&
            mappingExecution.OutputBytes.Length != execution.OutputBytes.Length)
        {
            bool confirmed = request.ConfirmScriptOutputLengthAsync is { } confirm &&
                await confirm(mappingExecution.OutputBytes.Length, execution.OutputBytes.Length, cancellationToken)
                    .ConfigureAwait(false);
            if (!confirmed)
            {
                runStatus = CompositionExecutionStatus.Failed;
                runIssues.Add(new CompositionIssue("composition.script.output-length-changed",
                    $"Global scripts changed the output length from {mappingExecution.OutputBytes.Length} to {execution.OutputBytes.Length} bytes. Publication requires confirmation for this Build."));
            }
        }

        CompositionExecutionResult payload = execution;
        CompositionAdditionalDeliveryPlan? bundledDeliveryPlan = request.BundleDelivery?.AdditionalDelivery;
        ReadOnlyMemory<byte> deliveryBytes = CompleteOutput(request, ref execution, ref runStatus,
            bundledDeliveryPlan ?? deliveryPlan, runDateLocal, cancellationToken);
        CompositionOutputCommitReceipt? commitReceipt = null;
        if (commitOutput && runStatus == CompositionExecutionStatus.Succeeded)
        {
            progressPublisher.Report(CompositionRunPhase.CommittingOutput);
            if (request.UserScriptRequest is not null)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            commitReceipt = bundledDeliveryPlan is not null || request.PreparedIntermediate is not null
                ? await CompositionIntermediatePublication.CommitAsync(_outputWriter, outputName.FileName,
                    execution.OutputBytes, bundledDeliveryPlan, deliveryBytes, request.PreparedIntermediate, cancellationToken)
                    .ConfigureAwait(false)
                : await _outputWriter!.CommitAsync(outputName.FileName, execution.OutputBytes, cancellationToken)
                    .ConfigureAwait(false);
            ArgumentNullException.ThrowIfNull(commitReceipt);
        }

        OutputArtifactSummary output = new(outputName.FileName, execution.OutputBytes.Length,
            CanonicalSha256.Compute(execution.OutputBytes.Span), commitReceipt is not null);
        CompositionOutputBundleDeliverySummary? bundleDeliverySummary = commitReceipt is null
            ? null
            : ValidateCommitReceipt(request, commitReceipt, output, deliveryBytes);
        string? committedOutputId = commitReceipt?.OutputId;
        List<DeliveryArtifactSummary> deliverySummaries = [];
        List<CompositionDeliveryArtifact> deliveredArtifacts = [];
        (bool isDeliveryComplete, string? deliveryFailureMessage) = await CommitAdditionalDeliveryAsync(
            bundledDeliveryPlan, commitReceipt, deliveryPlan, deliveryFileName, committedOutputId, deliveryBytes,
            deliverySummaries, deliveredArtifacts, runIssues, cancellationToken).ConfigureAwait(false);
        return AssembleResult(request, execution, payload, runStatus, boundInputs, outputDifferences,
            finalOutputValidations, startedAtUtc, output, outputName, deliverySummaries, deliveredArtifacts,
            runIssues, executedCommandsByOperationId, bundleDeliverySummary, userScripts, mappingExecution,
            committedOutputId, inspectionOutputSpaceId, inspectionReferenceSpaceId, inspectionReferenceBytes,
            isDeliveryComplete, deliveryFailureMessage, progressPublisher);
    }

    private static ReadOnlyMemory<byte> CompleteOutput(
        CompositionRunRequest request, ref CompositionExecutionResult execution, ref CompositionExecutionStatus runStatus,
        CompositionAdditionalDeliveryPlan? additionalDelivery, DateTimeOffset runDateLocal, CancellationToken cancellationToken)
    {
        CompositionExecutionResult payload = execution;
        if (runStatus == CompositionExecutionStatus.Succeeded)
        {
            execution = CompositionEngine.FinishVendorFooter(payload, request.VendorFooter,
                request.CompiledComposition.Plan.OutputSpaceId, runDateLocal, cancellationToken);
            runStatus = execution.Status;
        }

        ReadOnlyMemory<byte> deliveryBytes = default;
        if (runStatus == CompositionExecutionStatus.Succeeded && additionalDelivery is { } additional)
        {
            CompositionExecutionResult finished = CompositionEngine.FinishVendorFooter(
                CompositionExecutionResult.Succeeded(SliceDeliveryBytes(payload.OutputBytes, additional.SourceRange, additional.DeliveryKind).ToArray(), []),
                request.VendorFooter, request.CompiledComposition.Plan.OutputSpaceId, runDateLocal, cancellationToken);
            if (finished.Status != CompositionExecutionStatus.Succeeded)
            {
                execution = finished;
                runStatus = finished.Status;
            }
            deliveryBytes = finished.OutputBytes;
        }
        return deliveryBytes;
    }

    private async ValueTask<(bool IsComplete, string? FailureMessage)> CommitAdditionalDeliveryAsync(
        CompositionAdditionalDeliveryPlan? bundledDeliveryPlan, CompositionOutputCommitReceipt? commitReceipt,
        CompositionAdditionalDeliveryPlan? deliveryPlan, string? deliveryFileName, string? committedOutputId,
        ReadOnlyMemory<byte> deliveryBytes, List<DeliveryArtifactSummary> deliverySummaries,
        List<CompositionDeliveryArtifact> deliveredArtifacts, List<CompositionIssue> runIssues,
        CancellationToken cancellationToken)
    {
        bool isDeliveryComplete = true;
        string? deliveryFailureMessage = null;
        if (bundledDeliveryPlan is not null &&
            commitReceipt?.Bundle is { } committedBundle)
        {
            CompositionOutputBundleArtifactReceipt artifact = committedBundle.Artifacts[1];
            string deliveryOutputId = Path.Combine(committedBundle.ResolvedDirectory, artifact.DeliveredFileName);
            deliverySummaries.Add(new DeliveryArtifactSummary(
                bundledDeliveryPlan.DeliveryKind, artifact.DeliveredFileName, deliveryBytes.Length,
                artifact.Sha256, committed: true, bundledDeliveryPlan.SourceRange));
            deliveredArtifacts.Add(new CompositionDeliveryArtifact(
                bundledDeliveryPlan.DeliveryKind, deliveryOutputId, artifact.DeliveredFileName,
                deliveryBytes.Length, bundledDeliveryPlan.SourceRange, artifact.Sha256));
        }

        if (committedOutputId is not null &&
            deliveryPlan is not null &&
            deliveryFileName is not null &&
            _deliveryWriter is not null)
        {
            string deliverySha256 = CanonicalSha256.Compute(deliveryBytes.Span);
            try
            {
                string deliveryOutputId = await _deliveryWriter.CommitAsync(deliveryFileName, deliveryBytes, cancellationToken)
                    .ConfigureAwait(false);
                deliverySummaries.Add(new DeliveryArtifactSummary(
                    deliveryPlan.DeliveryKind, deliveryFileName, deliveryBytes.Length,
                    deliverySha256, committed: true, deliveryPlan.SourceRange));
                deliveredArtifacts.Add(new CompositionDeliveryArtifact(
                    deliveryPlan.DeliveryKind, deliveryOutputId, deliveryFileName,
                    deliveryBytes.Length, deliveryPlan.SourceRange, deliverySha256));
            }
            catch (Exception exception) when (exception is
                ArgumentException or IOException or UnauthorizedAccessException or OperationCanceledException)
            {
                deliverySummaries.Add(new DeliveryArtifactSummary(
                    deliveryPlan.DeliveryKind, deliveryFileName, deliveryBytes.Length,
                    deliverySha256, committed: false, deliveryPlan.SourceRange));
                CompositionIssue issue = new(
                    $"delivery.{deliveryPlan.DeliveryKind}.failed",
                    $"The primary output committed, but the requested '{deliveryPlan.DeliveryKind}' delivery failed: {exception.Message}",
                    deliveryPlan.DeliveryKind);
                runIssues.Add(issue);
                isDeliveryComplete = false;
                deliveryFailureMessage = issue.Message;
            }
        }

        return (isDeliveryComplete, deliveryFailureMessage);
    }

    private CompositionRunResult AssembleResult(
        CompositionRunRequest request, CompositionExecutionResult execution, CompositionExecutionResult payload,
        CompositionExecutionStatus runStatus, BoundInputs boundInputs, OutputDifferenceSummary[] outputDifferences,
        List<FinalOutputValidationEvaluation> finalOutputValidations, DateTimeOffset startedAtUtc,
        OutputArtifactSummary output, OutputNameResolution outputName, List<DeliveryArtifactSummary> deliverySummaries,
        List<CompositionDeliveryArtifact> deliveredArtifacts, List<CompositionIssue> runIssues,
        Dictionary<string, IReadOnlyList<ExternalProcessInvocation>> executedCommandsByOperationId,
        CompositionOutputBundleDeliverySummary? bundleDeliverySummary, CompositionUserScriptRunSummary? userScripts,
        CompositionExecutionResult? mappingExecution, string? committedOutputId, string? inspectionOutputSpaceId,
        string? inspectionReferenceSpaceId, byte[]? inspectionReferenceBytes, bool isDeliveryComplete,
        string? deliveryFailureMessage, CompositionRunProgressPublisher progressPublisher)
    {
        DateTimeOffset completedAtUtc = _clock.UtcNow;
        progressPublisher.Report(CompositionRunPhase.PreparingReport, committedOutputId);
        CompositionRunReport report = CompositionRunReport.CreateReport(
            request, execution, boundInputs.InputSummaries, outputDifferences, startedAtUtc, completedAtUtc, output,
            outputNaming: outputName.Summary,
            deliveryArtifacts: deliverySummaries,
            additionalIssues: runIssues,
            validations:
            [
                .. boundInputs.InputLoadValidations.Select(static evaluation => evaluation.Summary),
                .. finalOutputValidations.Select(static evaluation => evaluation.Summary),
            ],
            executedCommandsByOperationId: executedCommandsByOperationId,
            bundleDelivery: bundleDeliverySummary,
            inputDiagnosticIssues: boundInputs.InputDiagnosticIssues,
            userScripts: userScripts,
            mappingExecution: mappingExecution);

        return new CompositionRunResult(
            runStatus, runStatus == CompositionExecutionStatus.Succeeded ? execution.OutputBytes : ReadOnlyMemory<byte>.Empty,
            report, committedOutputId, inspectionOutputSpaceId, inspectionReferenceSpaceId, inspectionReferenceBytes,
            inspectionReferenceBytes is null ? default(ReadOnlyMemory<byte>?) : payload.OutputBytes,
            acceptedGeneralMappingDraft: request.AcceptedGeneralMappingDraft,
            resolvedCapability: request.ResolvedCapability,
            deliveryArtifacts: deliveredArtifacts,
            isDeliveryComplete: isDeliveryComplete,
            deliveryFailureMessage: deliveryFailureMessage,
            issueSnapshotIdentity: request.IssueSnapshotIdentity);
    }

    private static CompositionOutputBundleDeliverySummary? ValidateCommitReceipt(
        CompositionRunRequest request,
        CompositionOutputCommitReceipt receipt,
        OutputArtifactSummary output,
        ReadOnlyMemory<byte> additionalBytes)
    {
        if (!StringComparer.Ordinal.Equals(receipt.OutputFileName, output.FileName) ||
            receipt.OutputSize != output.Size ||
            !StringComparer.Ordinal.Equals(receipt.OutputSha256, output.Sha256))
        {
            throw new InvalidOperationException(
                "Output writer receipt does not match the canonical committed output.");
        }

        if (request.BundleDelivery is null && request.PreparedIntermediate is null)
        {
            return receipt.Bundle is null
                ? null
                : throw new InvalidOperationException(
                    "Loose output writer returned unexpected bundle delivery evidence.");
        }

        CompositionOutputBundleCommitReceipt bundle = receipt.Bundle ??
            throw new InvalidOperationException(
                "Bundle output writer did not return promoted-directory evidence.");
        return ValidateBundleReceipt(
            bundle,
            request.BundleDelivery?.Sources ?? [],
            request.BundleDelivery?.AdditionalDelivery,
            output,
            additionalBytes,
            request.PreparedIntermediate);
    }

    internal static CompositionOutputBundleDeliverySummary ValidateBundleReceipt(
        CompositionOutputBundleCommitReceipt bundle,
        IReadOnlyList<CompositionExecutionBundleSource> sources,
        CompositionAdditionalDeliveryPlan? additionalDelivery,
        OutputArtifactSummary output,
        ReadOnlyMemory<byte> additionalBytes,
        CompositionOutputBundleCommitArtifact? intermediate = null)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(sources);
        IReadOnlyList<CompositionOutputBundleArtifactReceipt> artifacts = bundle.Artifacts;
        int additionalArtifactCount = (additionalDelivery is null ? 0 : 1) + (intermediate is null ? 0 : 1);
        if (artifacts.Count != sources.Count + 1 + additionalArtifactCount)
        {
            throw new InvalidOperationException(
                "Bundle output writer receipt has an unexpected artifact count.");
        }

        ValidateBundleArtifact(
            artifacts[0],
            expectedRole: "output",
            expectedBindingId: null,
            output.FileName,
            output.Size,
            output.Sha256);
        int sourceOffset = 1;
        if (additionalDelivery is not null)
        {
            ValidateBundleArtifact(
                artifacts[1],
                expectedRole: "additional-delivery",
                additionalDelivery.DeliveryKind,
                expectedFileName: null,
                additionalBytes.Length,
                CanonicalSha256.Compute(additionalBytes.Span));
            sourceOffset++;
        }

        if (intermediate is not null)
        {
            ValidateBundleArtifact(artifacts[sourceOffset], intermediate.Role, intermediate.BindingId,
                intermediate.SuggestedFileName, intermediate.Bytes.Length, CanonicalSha256.Compute(intermediate.Bytes.Span));
            sourceOffset++;
        }

        for (int index = 0; index < sources.Count; index++)
        {
            CompositionExecutionBundleSource source = sources[index];
            ValidateBundleArtifact(
                artifacts[index + sourceOffset],
                expectedRole: "source",
                source.Summary.BindingId,
                expectedFileName: null,
                source.Summary.Size,
                source.Summary.Sha256);
        }

        return CompositionOutputBundleDeliverySummary.FromReceipt(bundle);
    }

    private static void ValidateBundleArtifact(
        CompositionOutputBundleArtifactReceipt actual,
        string expectedRole,
        string? expectedBindingId,
        string? expectedFileName,
        long expectedSize,
        string expectedSha256)
    {
        bool fileNameMatches = expectedFileName is null ||
            StringComparer.Ordinal.Equals(actual.DeliveredFileName, expectedFileName);
        if (!StringComparer.Ordinal.Equals(actual.Role, expectedRole) ||
            !StringComparer.Ordinal.Equals(actual.BindingId, expectedBindingId) ||
            !fileNameMatches ||
            actual.Size != expectedSize ||
            !StringComparer.Ordinal.Equals(actual.Sha256, expectedSha256))
        {
            throw new InvalidOperationException(
                "Bundle output writer receipt does not match its prepared artifact plan.");
        }
    }

    private static ReadOnlyMemory<byte> SliceDeliveryBytes(
        ReadOnlyMemory<byte> output,
        ByteRange range,
        string deliveryKind)
    {
        return range.EndExclusive > output.Length || range.Start > int.MaxValue || range.Length > int.MaxValue
            ? throw new InvalidOperationException(
                $"Compiled delivery '{deliveryKind}' is outside the completed primary output.")
            : output.Slice(checked((int)range.Start), checked((int)range.Length));
    }
}
