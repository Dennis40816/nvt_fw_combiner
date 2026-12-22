using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Executes every accepted workflow through one Application-owned operation.</summary>
internal sealed class CompositionExecutionExperience : ICompositionExecution
{
    private readonly Lazy<ICanonicalDynamicCompilationAdapter>? _compiler;
    private readonly ICanonicalCapabilityQuery _capabilities;
    private readonly ICompositionExecutionDestinationProvider _destinations;
    private readonly Func<CompositionExternalProcessorLease> _acquireExternalProcessor;
    private readonly Func<long, bool> _externalProcessorGenerationIsCurrent;
    private readonly ISystemClock _clock;
    private readonly AbMergeAuthoringExperience _abMergeAuthoring;
    private readonly ISelectedFileContentInspector _contentInspector;
    private readonly IUserScriptRunPreparation? _scriptPreparation;
    private readonly IUserScriptLibrary? _scriptLibrary;
    private readonly Func<CancellationToken, ValueTask<(IUserScriptHost? Host, CompositionRefusal? Refusal)>>? _createScriptHost;

    internal CompositionExecutionExperience(
        ICanonicalCapabilityQuery capabilities,
        ICompositionExecutionDestinationProvider destinations,
        Func<CompositionExternalProcessorLease> acquireExternalProcessor,
        Func<long, bool> externalProcessorGenerationIsCurrent,
        ISystemClock clock,
        AbMergeAuthoringExperience abMergeAuthoring,
        ISelectedFileContentInspector contentInspector,
        Lazy<ICanonicalDynamicCompilationAdapter>? compiler = null,
        IUserScriptRunPreparation? scriptPreparation = null,
        IUserScriptLibrary? scriptLibrary = null,
        Func<CancellationToken, ValueTask<(IUserScriptHost? Host, CompositionRefusal? Refusal)>>? createScriptHost = null)
    {
        _compiler = compiler;
        _scriptPreparation = scriptPreparation;
        _scriptLibrary = scriptLibrary;
        _createScriptHost = createScriptHost;
        _capabilities = capabilities ?? throw new ArgumentNullException(nameof(capabilities));
        _destinations = destinations ?? throw new ArgumentNullException(nameof(destinations));
        _acquireExternalProcessor = acquireExternalProcessor ??
            throw new ArgumentNullException(nameof(acquireExternalProcessor));
        _externalProcessorGenerationIsCurrent = externalProcessorGenerationIsCurrent ??
            throw new ArgumentNullException(nameof(externalProcessorGenerationIsCurrent));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _abMergeAuthoring = abMergeAuthoring ?? throw new ArgumentNullException(nameof(abMergeAuthoring));
        _contentInspector = contentInspector ?? throw new ArgumentNullException(nameof(contentInspector));
    }

    /// <inheritdoc />
    public ValueTask<CompositionRunOutcome> ExecuteAsync(
        AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(progress);
        return request.AcceptedSession.WorkflowId switch
        {
            ExperienceIds.StandardMerge => ExecuteStandardMergeAsync(request, progress, cancellationToken),
            ExperienceIds.AbMerge => ExecuteAbMergeAsync(request, progress, cancellationToken),
            ExperienceIds.GeneralMerge => ExecuteGeneralMergeAsync(request, progress, cancellationToken),
            ExperienceIds.CtrlRamReplace => ExecuteCtrlRamReplaceAsync(request, progress, cancellationToken),
            var workflow => throw new InvalidOperationException($"Accepted workflow '{workflow}' has no execution path."),
        };
    }

    private ValueTask<CompositionRunOutcome> ExecuteStandardMergeAsync(
        AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        ResolvedCapability capability = AcceptedSessionExecutionInputs.RequireCapability(
            request.AcceptedSession, ExperienceIds.StandardMerge, request.IcId, AuthoringDerivedResultKind.Inspection);
        return ExecuteAcceptedCompositionAsync("ui", request, capability, progress, cancellationToken);
    }

    private async ValueTask<CompositionRunOutcome> ExecuteAbMergeAsync(
        AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        ResolvedCapability capability = AcceptedSessionExecutionInputs.RequireCapability(request.AcceptedSession, ExperienceIds.AbMerge, request.IcId, AuthoringDerivedResultKind.Inspection);
        (AbMergeFormatSelection? format, IReadOnlyList<CompositionIssue> formatIssues) =
            await _abMergeAuthoring.AssessAcceptedFormatAsync(request.AcceptedSession, capability, cancellationToken).ConfigureAwait(false);
        if (formatIssues.Count != 0)
        {
            return new CompositionRefusal(formatIssues);
        }
        CapabilityActionReadinessSnapshot? processorReadiness = null;
        var runtimeRequest =
            RuntimeDependencyReadinessRequest.FromResolvedCapability(
                capability,
                request.AcceptedSession.AuthoringRevision);
        if (runtimeRequest.Dependencies.Count > 0)
        {
            processorReadiness = RequireProcessorActionReadiness(request);
        }

        CompositionExecutionDeliveryTarget? additionalDelivery = null;
        if (request.Destination is RunDestination.Loose { AdditionalDelivery: { } target })
        {
            additionalDelivery = new CompositionExecutionDeliveryTarget(
                CompiledAdditionalDelivery.AbAFlashCodeKind,
                target,
                [
                    .. request.AcceptedSession.Slots
                        .Where(static slot => slot.SelectedPath is not null)
                        .Select(static slot => new CompositionExecutionProtectedPath(
                            Path.GetFullPath(slot.SelectedPath!),
                            "AB input artifact")),
                ]);
        }

        CompositionExecutionProtectedPath[] protectedPaths =
        [
            .. string.IsNullOrWhiteSpace(request.ReportPath)
                ? Array.Empty<CompositionExecutionProtectedPath>()
                : [new CompositionExecutionProtectedPath(request.ReportPath, "CLI report")],
        ];
        return await ExecuteAcceptedCompositionAsync(
            "ui-merge-ab",
            request,
            capability,
            progress,
            cancellationToken,
            capability.CompiledComposition.V2Details.InputContract.SpaceBindings.Any(static binding =>
                binding.AddressSpaceId == CompositionAddressSpaceIds.DpAbInput)
                ? CompositionAddressSpaceIds.DpAbInput
                : CompositionAddressSpaceIds.TpAInput,
            processorReadiness,
            abMergeTopologySelection: CapabilityPublicationCoherence.GetAcceptedAbMergeTopologySelection(capability),
            additionalProtectedPaths: protectedPaths,
            additionalDelivery: additionalDelivery,
            abMergeFormat: format).ConfigureAwait(false);
    }

    private async ValueTask<CompositionRunOutcome> ExecuteGeneralMergeAsync(
        AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        ResolvedCapability capability = AcceptedSessionExecutionInputs.RequireCapability(request.AcceptedSession, ExperienceIds.GeneralMerge, request.IcId, AuthoringDerivedResultKind.Validation);
        ActiveSessionSnapshot session = request.AcceptedSession;
        GeneralMergeDraftState draft = session.DraftState as GeneralMergeDraftState ??
            throw new InvalidOperationException(
                "The accepted Customized Merge session has no exact typed draft.");
        AcceptedGeneralExecutionPlan plan = capability.GeneralExecutionPlan ??
            throw new InvalidOperationException(
                "The accepted Customized Merge capability has no retained execution plan.");
        if (!plan.Admission.Draft.HasSameCompilationInputs(draft.Mappings))
        {
            throw new InvalidOperationException(
                "The accepted Customized Merge draft does not match its retained execution plan.");
        }

        CompiledComposition composition = capability.CompiledComposition;
        (InputArtifactBinding[] bindings, IReadOnlyDictionary<string, byte[]> artifacts) =
            AcceptedSessionExecutionInputs.CreateGeneralBindings(
                composition,
                session,
                plan.InputBindings);
        IReadOnlyList<CompositionIssue> selectedFileIssues = request.Build
            ? await AcceptedSessionCompositionExecution.CheckSelectedFilesAsync(
                AcceptedSessionCompositionExecution.CreateGeneralSelectionCheckBindings(bindings, plan.InputBindings),
                _contentInspector, cancellationToken, warnChanges: true).ConfigureAwait(false)
            : [];
        return await RunCompiledCompositionAsync(
                "ui-customized-merge",
                composition,
                bindings,
                bindings[0].ArtifactId,
                request,
                processorReadiness: null,
                icNumberSelection: null,
                artifacts,
                progress,
                additionalProtectedPaths: [],
                additionalDelivery: null,
                advisoryIssues: selectedFileIssues,
                generalExecution: (plan.Admission, draft.Mappings),
                capability,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private ValueTask<CompositionRunOutcome> ExecuteCtrlRamReplaceAsync(
        AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        ResolvedCapability capability = AcceptedSessionExecutionInputs.RequireCapability(request.AcceptedSession, ExperienceIds.CtrlRamReplace, request.IcId, AuthoringDerivedResultKind.Inspection);
        ActiveSessionSnapshot session = request.AcceptedSession;
        AcceptedCtrlRamExecutionPlan plan = capability.CtrlRamExecutionPlan ??
            throw new InvalidOperationException(
                "The accepted CtrlRAM capability has no retained execution plan.");
        return !CtrlRamAuthoringExperience.HasSameCtrlRamVersionDraft(
                session.DraftState,
                plan.Draft)
            ? throw new InvalidOperationException(
                "The accepted CtrlRAM firmware-version draft does not match its retained execution plan.")
            : ExecuteAcceptedCompositionAsync(
            "ui-replace-ctrlram", request, capability, progress, cancellationToken,
            CompositionAddressSpaceIds.ReferenceBase, RequireProcessorActionReadiness(request),
            plan.IcNumberSelection, advisoryIssues: plan.AdvisoryIssues);
    }

    private ValueTask<CompositionRunOutcome> ExecuteAcceptedCompositionAsync(
        string runIdPrefix,
        AcceptedCompositionExecutionRequest request,
        ResolvedCapability capability,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken,
        string? firstInputAddressSpaceId = null,
        CapabilityActionReadinessSnapshot? processorReadiness = null,
        IcNumberSelection? icNumberSelection = null,
        TopologySelection? abMergeTopologySelection = null,
        IReadOnlyList<CompositionExecutionProtectedPath>? additionalProtectedPaths = null,
        CompositionExecutionDeliveryTarget? additionalDelivery = null,
        AbMergeFormatSelection? abMergeFormat = null,
        IReadOnlyList<CompositionIssue>? advisoryIssues = null)
    {
        CompiledComposition composition = capability.CompiledComposition;
        (InputArtifactBinding[] bindings, IReadOnlyDictionary<string, byte[]> artifacts) =
            AcceptedSessionExecutionInputs.CreateBindings(
                composition,
                request.AcceptedSession);
        InputArtifactBinding firstInput = firstInputAddressSpaceId is null
            ? bindings[0]
            : bindings.Single(binding => StringComparer.Ordinal.Equals(
                binding.AddressSpaceId,
                firstInputAddressSpaceId));
        return RunCompiledCompositionAsync(
            runIdPrefix,
            composition,
            bindings,
            firstInput.ArtifactId,
            request,
            processorReadiness,
            icNumberSelection,
            artifacts,
            progress,
            additionalProtectedPaths ?? [],
            additionalDelivery,
            advisoryIssues,
            generalExecution: null,
            capability,
            cancellationToken,
            abMergeTopologySelection,
            abMergeFormat is null ? null : AbMergeFormatRunSummary.Create(abMergeFormat, composition, bindings));
    }

    private async ValueTask<CompositionRunOutcome> RunCompiledCompositionAsync(
        string runIdPrefix,
        CompiledComposition composition,
        IReadOnlyList<InputArtifactBinding> bindings,
        string firstInputPath,
        AcceptedCompositionExecutionRequest request,
        CapabilityActionReadinessSnapshot? processorReadiness,
        IcNumberSelection? icNumberSelection,
        IReadOnlyDictionary<string, byte[]> artifacts,
        CompositionRunProgressFeed progress,
        IReadOnlyList<CompositionExecutionProtectedPath> additionalProtectedPaths,
        CompositionExecutionDeliveryTarget? additionalDelivery,
        IReadOnlyList<CompositionIssue>? advisoryIssues,
        (GeneralAuthoringAdmissionResult Admission, GeneralMappingDraftState Draft)? generalExecution,
        ResolvedCapability capability,
        CancellationToken cancellationToken,
        TopologySelection? abMergeTopologySelection = null,
        AbMergeFormatRunSummary? abMergeFormat = null)
    {
        VendorFooterIntent? footerIntent = request.DisableFooter ? null : request.FooterIntent ?? request.AcceptedSession.ReferenceFooter;
        (VendorFooterDefinition? footer, CompositionRefusal? footerRefusal) = footerIntent is not { } intent ? (null, null)
            : AcceptedSessionCompositionExecution.ResolveVendorFooter(request.AcceptedSession.SelectedRouteId,
                composition, intent, _compiler?.Value);
        if (footerRefusal is not null)
        {
            return footerRefusal;
        }

        CompositionOutputBundleIntent? bundleDelivery = (request.Destination as RunDestination.Bundle)?.Intent;
        bundleDelivery?.Admission.ValidateSession(request.AcceptedSession);
        if (footer is not null) { bundleDelivery = bundleDelivery?.WithVendorFooter(footer); }
        string fileNameTemplate = composition.V2Details.OutputNamingRequirement.FileNameTemplate;
        (string outputDirectory, string outputFileName) = request.Destination switch
        {
            RunDestination.Bundle => (bundleDelivery!.ParentDirectory, bundleDelivery.PreparedOutputName.FileName),
            RunDestination.Loose { Primary: OutputTarget.Explicit primary } => (primary.Directory, primary.FileName),
            RunDestination.Loose { Primary: var primary } => (primary.Directory, fileNameTemplate),
            RunDestination.Preview { NameOverride: var name } when name is null ||
                (!string.IsNullOrWhiteSpace(name) && !FileNameRules.ContainsPathCharacter(name)) =>
                (Path.GetDirectoryName(firstInputPath)!, name ?? fileNameTemplate),
            _ => throw new ArgumentException("A preview output name must be one plain filename.", nameof(request)),
        };

        string executionOutputFileName = bundleDelivery is null
            ? outputFileName
            : fileNameTemplate;
        if (footer is not null)
        {
            outputFileName = VendorFooterOutputNaming.Apply(outputFileName, footer);
            if (additionalDelivery is { Target: OutputTarget.Explicit named })
            {
                additionalDelivery = additionalDelivery with
                {
                    Target = named with { FileName = VendorFooterOutputNaming.Apply(named.FileName, footer) },
                };
            }
        }

        if (request.Build && request.AcceptedSession.WorkflowId is
            ExperienceIds.StandardMerge or ExperienceIds.AbMerge or ExperienceIds.CtrlRamReplace)
        {
            ImmutableArray<CompositionIssue> selectedFileIssues = await AcceptedSessionCompositionExecution.CheckSelectedFilesAsync(
                    bindings,
                    _contentInspector,
                    cancellationToken)
                .ConfigureAwait(false);
            if (!selectedFileIssues.IsEmpty)
            {
                return new CompositionRefusal(selectedFileIssues);
            }
        }

        (ResolvedCapability? intermediateCapability, CompiledOutputNamingRequirement? intermediateNaming, CompositionRefusal? compileRefusal) =
            request.Build && request.AcceptedSession.WorkflowId == ExperienceIds.AbMerge
            ? _abMergeAuthoring.CompileIntermediateCapability(request.AcceptedSession)
            : (null, null, null);
        if (compileRefusal is not null)
        {
            return compileRefusal;
        }

        // The single admission point, before destination preparation: a processor-backed run's lease is
        // acquired here and Create checks it together with the catalog, with no await in between. The
        // admitted run carries the inputs and the processor that execution then uses.
        ProcessorLeaseAdmission? processorLease = processorReadiness is null
            ? null
            : new ProcessorLeaseAdmission(
                processorReadiness.RuntimeDependencyGeneration,
                _acquireExternalProcessor(),
                _externalProcessorGenerationIsCurrent);
        (AcceptedSessionExecutionInputs? admitted, CompositionRefusal? admissionRefusal) = AcceptedSessionExecutionInputs.Create(
            _capabilities,
            request.AcceptedSession,
            capability,
            bindings,
            artifacts,
            processorLease);
        if (admitted is null)
        {
            return admissionRefusal!;
        }

        (CompositionOutputBundleCommitArtifact? intermediate, DateTimeOffset? namingInstant, CompositionRefusal? intermediateRefusal) =
            intermediateCapability is not null
            ? await AbDummyIntermediatePreparation.PrepareAsync(admitted, intermediateCapability, intermediateNaming!, abMergeTopologySelection,
                bundleDelivery?.PreparedOutputName.Summary?.ResolvedAtUtc, _clock, cancellationToken).ConfigureAwait(false)
            : (null, null, null);
        if (intermediateRefusal is not null)
        {
            return intermediateRefusal;
        }

        CompositionExecutionDestination destination = _destinations.Prepare(
            new CompositionExecutionDestinationRequest(
                request.Build,
                outputDirectory,
                outputFileName,
                request.Destination is RunDestination.Loose { Primary: OutputTarget.Automatic },
                bindings,
                additionalProtectedPaths,
                additionalDelivery,
                bundleDelivery,
                intermediate));
        if (destination.Refusal is { } destinationRefusal)
        {
            return destinationRefusal;
        }

        UserScriptRunPreparationRequest? scripts = request.UserScriptSettingsRevision is { } revision &&
            request.Build && request.AcceptedSession.WorkflowId == ExperienceIds.GeneralMerge
            ? new(revision, request.AllowedScriptHashes, request.SkippedScripts) : null;
        (IUserScriptHost? scriptHost, CompositionRefusal? scriptRefusal) = scripts is not null && _createScriptHost is not null
            ? await _createScriptHost(cancellationToken).ConfigureAwait(false) : (null, null);
        return scriptRefusal ?? await AcceptedSessionCompositionExecution.ExecuteAsync(
                admitted,
                CreateRunId(runIdPrefix, request.Build),
                executionOutputFileName,
                request.Build,
                _clock,
                destination.OutputWriter,
                destination.DeliveryWriter,
                icNumberSelection,
                request.Destination is RunDestination.Loose { Primary: OutputTarget.Explicit }
                    or RunDestination.Preview { NameOverride: not null },
                abMergeTopologySelection,
                advisoryIssues,
                generalExecution?.Admission.ToSummary(),
                generalExecution?.Draft,
                bundleDelivery,
                progress,
                cancellationToken,
                abMergeFormat,
                intermediate,
                namingInstant,
                footer,
                scripts, _scriptPreparation, scriptHost, _scriptLibrary, request.ConfirmScriptOutputLengthAsync)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Validates the action readiness a processor-backed run was checked with and returns it. An invalid
    /// or self-contradictory request is an invariant failure. Whether the runtime that readiness
    /// recorded is still current is decided once, by the run's admission, which acquires the lease.
    /// </summary>
    private static CapabilityActionReadinessSnapshot RequireProcessorActionReadiness(
        AcceptedCompositionExecutionRequest request)
    {
        CapabilityActionReadinessSnapshot readiness = request.ActionReadiness ??
            throw new InvalidOperationException(
                "Processor-backed execution requires its exact typed action readiness.");
        if (readiness.PublicationIdentity != request.AcceptedSession.PublicationIdentity)
        {
            throw new InvalidOperationException(
                "Processor-backed action readiness does not belong to the accepted publication.");
        }

        RequireAvailableAction(request, readiness);
        return readiness.RuntimeDependencyGeneration >= 1
            ? readiness
            : throw new InvalidOperationException(
                "Processor-backed available action readiness requires a positive runtime generation.");
    }

    private static void RequireAvailableAction(
        AcceptedCompositionExecutionRequest request,
        CapabilityActionReadinessSnapshot readiness)
    {
        CapabilityActionAvailability action = request.Build
            ? readiness.Build
            : readiness.Preview;
        if (!action.IsAvailable)
        {
            throw new InvalidOperationException(
                action.PrimaryBlocker?.Message ??
                "The selected composition action is unavailable.");
        }
    }

    private string CreateRunId(string prefix, bool build)
    {
        return CompositionRunIdentity.Create(prefix, build, _clock.UtcNow, Guid.NewGuid());
    }
}
