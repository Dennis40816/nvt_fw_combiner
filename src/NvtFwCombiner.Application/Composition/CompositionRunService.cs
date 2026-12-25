using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Runs preview and build through the shared composition engine.</summary>
public sealed partial class CompositionRunService
{
    private readonly IArtifactReader? _artifactReader;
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
        : this(clock, outputWriter, externalProcessor, deliveryWriter, userScriptPreparation, userScripts)
    {
        ArgumentNullException.ThrowIfNull(artifactReader);
        _artifactReader = artifactReader;
    }

    internal CompositionRunService(ISystemClock clock, IExternalProcessor? processor,
        CompositionExecutionDestination? destination = null, IUserScriptRunPreparation? preparation = null,
        IUserScriptHost? host = null, IUserScriptLibrary? library = null)
        : this(clock, destination?.OutputWriter, processor, destination?.DeliveryWriter, preparation,
            host is null ? null : new UserScriptSequence(host, library!))
    {
    }

    private CompositionRunService(ISystemClock clock, ICompositionOutputWriter? outputWriter,
        IExternalProcessor? externalProcessor, ICompositionDeliveryWriter? deliveryWriter,
        IUserScriptRunPreparation? userScriptPreparation, UserScriptSequence? userScripts)
    {
        ArgumentNullException.ThrowIfNull(clock);

        _clock = clock;
        _outputWriter = outputWriter;
        _externalProcessor = externalProcessor;
        _deliveryWriter = deliveryWriter;
        _userScriptPreparation = userScriptPreparation;
        _userScripts = userScripts;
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
            [.. boundInputs.Findings.Select(static finding => finding.Cause)]);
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
    public ValueTask<CompositionRunOutcome> PreviewOrBuildAsync(
        CompositionRunRequest request,
        bool build,
        CancellationToken cancellationToken)
    {
        return RunAsync(request, build, null, cancellationToken);
    }

    /// <summary>Runs the same operation with a bounded lifecycle feed.</summary>
    public ValueTask<CompositionRunOutcome> PreviewOrBuildAsync(
        CompositionRunRequest request,
        bool build,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return RunAsync(request, build, progress, cancellationToken);
    }

    private async ValueTask<CompositionRunOutcome> RunAsync(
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

    private async ValueTask<CompositionRunOutcome> ExecuteAsync(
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
            _outputWriter is ICompositionOutputCommitPreflight outputPreflight &&
            // The renderer has now bound the name to these exact accepted snapshots.  Perform
            // filesystem identity admission before plan execution or any staged processor work.
            outputPreflight.EnsureCanCommit(outputName.FileName, outputName.Summary) is { } preflightRefusal)
        {
            return preflightRefusal;
        }
        CompositionOutputSet outputs = new(new(CompositionOutputBundleCommitArtifact.PrimaryRole, null, outputName.FileName),
            request.RequiredOutputs, []);
        if (commitOutput && CompositionIntermediatePublication.RefuseEqualNames(outputs) is { } nameRefusal)
        {
            return nameRefusal;
        }
        if (commitOutput && preparationIssues.Length == 0 && _deliveryWriter is not null)
        {
            CompositionAdditionalDeliveryPlan deliveryPlan = CompositionAdditionalDeliveryPlanner.TryCreate(
                    request.CompiledComposition,
                    outputName.Summary,
                    _deliveryWriter.DeliveryKind)
                ?? throw new InvalidOperationException(
                    $"The selected profile does not declare additional delivery '{_deliveryWriter.DeliveryKind}'.");
            if (request.VendorFooter is { } footer) { deliveryPlan = deliveryPlan.WithVendorFooter(footer); }
            string deliveryFileName = _deliveryWriter.EnsureCanCommit(
                outputName.FileName,
                deliveryPlan.SuggestedFileName);
            outputs = outputs with { Optional = [CompositionOutputSet.FromDelivery(deliveryPlan, deliveryFileName)] };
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
        outputs = CompleteOutput(request, ref execution, ref runStatus, outputs, runDateLocal, cancellationToken);

        CompositionOutputCommitReceipt? commitReceipt = null;
        if (commitOutput && runStatus == CompositionExecutionStatus.Succeeded)
        {
            progressPublisher.Report(CompositionRunPhase.CommittingOutput);
            if (request.UserScriptRequest is not null)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            (commitReceipt, CompositionRefusal? commitRefusal) = outputs.Required.Count > 0
                ? await CompositionIntermediatePublication.CommitAsync(_outputWriter, outputs, cancellationToken)
                    .ConfigureAwait(false)
                : await _outputWriter!.CommitAsync(outputName.FileName, execution.OutputBytes, cancellationToken)
                    .ConfigureAwait(false);
            if (commitRefusal is not null)
            {
                return commitRefusal;
            }
            ArgumentNullException.ThrowIfNull(commitReceipt);
        }

        OutputArtifactSummary output = new(outputName.FileName, execution.OutputBytes.Length,
            CanonicalSha256.Compute(execution.OutputBytes.Span), commitReceipt is not null);
        CompositionOutputBundleDeliverySummary? bundleDeliverySummary = commitReceipt is null
            ? null
            : ValidateCommitReceipt(request, commitReceipt, output, outputs.Required);
        string? committedOutputId = commitReceipt?.OutputId;
        List<DeliveryArtifactSummary> deliverySummaries = [];
        List<CompositionDeliveryArtifact> deliveredArtifacts = commitReceipt?.Bundle is { } committed
            ? [.. committed.Artifacts.Skip(1).Select(file => new CompositionDeliveryArtifact(
                file.Role, file.BindingId, Path.Combine(committed.ResolvedDirectory, file.DeliveredFileName),
                file.DeliveredFileName, file.Sha256))]
            : [];
        bool isDeliveryComplete = true;
        string? deliveryFailureMessage = null;
        if (commitReceipt?.Bundle is { } bundle)
        {
            foreach (PreparedOutput delivery in outputs.Required.Where(static output => output.SourceRange is not null))
            {
                CompositionOutputBundleArtifactReceipt artifact = bundle.Artifacts.Single(file =>
                    file.Role == delivery.Role && file.BindingId == delivery.BindingId);
                deliverySummaries.Add(SummarizeDelivery(delivery, artifact.DeliveredFileName, artifact.Sha256, committed: true));
            }
        }

        foreach (PreparedOutput delivery in commitReceipt is null ? [] : outputs.Optional)
        {
            string kind = delivery.BindingId!;
            string deliverySha256 = CanonicalSha256.Compute(delivery.RequireBytes().Span);
            try
            {
                string deliveryOutputId = await _deliveryWriter!.CommitAsync(
                        delivery.FileName,
                        delivery.RequireBytes(),
                        cancellationToken)
                    .ConfigureAwait(false);
                deliverySummaries.Add(SummarizeDelivery(delivery, delivery.FileName, deliverySha256, committed: true));
                deliveredArtifacts.Add(new CompositionDeliveryArtifact(
                    delivery.Role, kind, deliveryOutputId, delivery.FileName, deliverySha256));
            }
            catch (Exception exception) when (exception is
                ArgumentException or IOException or UnauthorizedAccessException or OperationCanceledException)
            {
                deliverySummaries.Add(SummarizeDelivery(delivery, delivery.FileName, deliverySha256, committed: false));
                var issue = new CompositionIssue(
                    $"delivery.{kind}.failed",
                    $"The primary output committed, but the requested '{kind}' delivery failed: {exception.Message}",
                    kind);
                runIssues.Add(issue);
                isDeliveryComplete = false;
                deliveryFailureMessage = issue.Message;
            }
        }

        DateTimeOffset completedAtUtc = _clock.UtcNow;
        progressPublisher.Report(CompositionRunPhase.PreparingReport, committedOutputId);
        var report = CompositionRunReport.CreateReport(
            request,
            execution,
            boundInputs.InputSummaries,
            outputDifferences,
            startedAtUtc,
            completedAtUtc,
            output,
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
            inputFindings: boundInputs.Findings,
            userScripts: userScripts,
            mappingExecution: mappingExecution);

        return new CompositionRunResult(
            runStatus,
            runStatus == CompositionExecutionStatus.Succeeded ? execution.OutputBytes : ReadOnlyMemory<byte>.Empty,
            report,
            committedOutputId,
            inspectionOutputSpaceId,
            inspectionReferenceSpaceId,
            inspectionReferenceBytes,
            inspectionReferenceBytes is null ? default(ReadOnlyMemory<byte>?) : payload.OutputBytes,
            acceptedGeneralMappingDraft: request.AcceptedGeneralMappingDraft,
            resolvedCapability: request.ResolvedCapability,
            deliveryArtifacts: deliveredArtifacts,
            isDeliveryComplete: isDeliveryComplete,
            deliveryFailureMessage: deliveryFailureMessage,
            issueSnapshotIdentity: request.IssueSnapshotIdentity);
    }

    /// <summary>
    /// Finishes the primary footer and every file cut from the accepted payload. A cut starts from that payload,
    /// so its footer covers its own bytes and not the primary's footer.
    /// </summary>
    private static CompositionOutputSet CompleteOutput(
        CompositionRunRequest request, ref CompositionExecutionResult execution, ref CompositionExecutionStatus runStatus,
        CompositionOutputSet outputs, DateTimeOffset runDateLocal, CancellationToken cancellationToken)
    {
        CompositionExecutionResult payload = execution;
        if (runStatus == CompositionExecutionStatus.Succeeded)
        {
            execution = CompositionEngine.FinishVendorFooter(payload, request.VendorFooter,
                request.CompiledComposition.Plan.OutputSpaceId, runDateLocal, cancellationToken);
            runStatus = execution.Status;
        }
        if (runStatus != CompositionExecutionStatus.Succeeded)
        {
            return outputs;
        }

        CompositionExecutionResult? refused = null;
        CompositionOutputSet completed = new(outputs.Primary with { Bytes = execution.OutputBytes },
            [.. outputs.Required.Select(FinishDelivery)], [.. outputs.Optional.Select(FinishDelivery)]);
        if (refused is not null)
        {
            execution = refused;
            runStatus = refused.Status;
        }
        return completed;

        PreparedOutput FinishDelivery(PreparedOutput output)
        {
            if (output.SourceRange is not { } range)
            {
                return output;
            }
            CompositionExecutionResult finished = CompositionEngine.FinishVendorFooter(
                CompositionExecutionResult.Succeeded(SliceDeliveryBytes(payload.OutputBytes, output, range,
                    request.CompiledComposition.Plan.OutputInitialization.FillByte), []),
                request.VendorFooter, request.CompiledComposition.Plan.OutputSpaceId, runDateLocal, cancellationToken);
            if (finished.Status != CompositionExecutionStatus.Succeeded)
            {
                refused = finished;
            }
            return output with { Bytes = finished.OutputBytes };
        }
    }

    private static CompositionOutputBundleDeliverySummary? ValidateCommitReceipt(
        CompositionRunRequest request,
        CompositionOutputCommitReceipt receipt,
        OutputArtifactSummary output,
        IReadOnlyList<PreparedOutput> requiredOutputs)
    {
        if (!StringComparer.Ordinal.Equals(receipt.OutputFileName, output.FileName) ||
            receipt.OutputSize != output.Size ||
            !StringComparer.Ordinal.Equals(receipt.OutputSha256, output.Sha256))
        {
            throw new InvalidOperationException(
                "Output writer receipt does not match the canonical committed output.");
        }

        if (request.BundleDelivery is null && requiredOutputs.Count == 0)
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
            requiredOutputs,
            output);
    }

    internal static CompositionOutputBundleDeliverySummary ValidateBundleReceipt(
        CompositionOutputBundleCommitReceipt bundle,
        IReadOnlyList<CompositionExecutionBundleSource> sources,
        IReadOnlyList<PreparedOutput> requiredOutputs,
        OutputArtifactSummary output)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(sources);
        IReadOnlyList<CompositionOutputBundleArtifactReceipt> artifacts = bundle.Artifacts;
        if (artifacts.Count != sources.Count + 1 + requiredOutputs.Count)
        {
            throw new InvalidOperationException(
                "Bundle output writer receipt has an unexpected artifact count.");
        }

        ValidateBundleArtifact(
            artifacts[0],
            expectedRole: CompositionOutputBundleCommitArtifact.PrimaryRole,
            expectedBindingId: null,
            output.FileName,
            output.Size,
            output.Sha256);
        int index = 1;
        foreach (PreparedOutput required in requiredOutputs)
        {
            ReadOnlyMemory<byte> bytes = required.RequireBytes();
            ValidateBundleArtifact(
                artifacts[index++],
                required.Role,
                required.BindingId,
                expectedFileName: required.HasFixedName ? required.FileName : null,
                bytes.Length,
                CanonicalSha256.Compute(bytes.Span));
        }

        foreach (CompositionExecutionBundleSource source in sources)
        {
            ValidateBundleArtifact(
                artifacts[index++],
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

    private static DeliveryArtifactSummary SummarizeDelivery(PreparedOutput delivery, string fileName, string sha256, bool committed)
    {
        return new(delivery.BindingId!, fileName, delivery.RequireBytes().Length, sha256, committed, delivery.SourceRange!.Value);
    }

    private static byte[] SliceDeliveryBytes(
        ReadOnlyMemory<byte> output,
        PreparedOutput delivery,
        ByteRange range,
        byte fillByte)
    {
        if (range.EndExclusive > output.Length || range.Start > int.MaxValue || range.Length > int.MaxValue)
        {
            throw new InvalidOperationException(
                $"Compiled delivery '{delivery.BindingId}' is outside the completed primary output.");
        }

        byte[] bytes = output.Slice(checked((int)range.Start), checked((int)range.Length)).ToArray();
        if (delivery.FillRange is { } fill)
        {
            bytes.AsSpan(checked((int)(fill.Start - range.Start)), checked((int)fill.Length)).Fill(fillByte);
        }

        return bytes;
    }
}
