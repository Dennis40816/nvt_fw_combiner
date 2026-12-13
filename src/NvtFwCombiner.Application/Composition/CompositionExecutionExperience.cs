using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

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

    internal CompositionExecutionExperience(
        ICanonicalCapabilityQuery capabilities,
        ICompositionExecutionDestinationProvider destinations,
        Func<CompositionExternalProcessorLease> acquireExternalProcessor,
        Func<long, bool> externalProcessorGenerationIsCurrent,
        ISystemClock clock,
        AbMergeAuthoringExperience abMergeAuthoring,
        ISelectedFileContentInspector contentInspector,
        Lazy<ICanonicalDynamicCompilationAdapter>? compiler = null)
    {
        _compiler = compiler;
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
    public ValueTask<CompositionRunResult> ExecuteAsync(
        AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(progress);
        ValidateBundleRequestOptions(request);
        return request.Route(this, request, progress, cancellationToken);
    }

    internal ValueTask<CompositionRunResult> ExecuteStandardMergeAsync(
        AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        return ExecuteAcceptedCompositionAsync(
                "ui",
                request,
                AcceptedSessionExecutionInputs.RequireCapability(request.AcceptedSession, ExperienceIds.StandardMerge, request.IcId, AuthoringDerivedResultKind.Inspection),
                progress,
                firstInputAddressSpaceId: null,
                processorReadiness: null,
                icNumberSelection: null,
                abMergeTopologySelection: null,
                additionalProtectedPaths: [],
                additionalDelivery: null,
                cancellationToken);
    }

    internal async ValueTask<CompositionRunResult> ExecuteAbMergeAsync(
        AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        ResolvedCapability capability = AcceptedSessionExecutionInputs.RequireCapability(request.AcceptedSession, ExperienceIds.AbMerge, request.IcId, AuthoringDerivedResultKind.Inspection);
        (AbMergeFormatSelection? format, IReadOnlyList<CompositionIssue> formatIssues) =
            await _abMergeAuthoring.AssessAcceptedFormatAsync(request.AcceptedSession, capability, cancellationToken).ConfigureAwait(false);
        if (formatIssues.Count != 0)
        {
            throw new CompositionPreRunRefusalException(formatIssues);
        }
        CapabilityActionReadinessSnapshot? processorReadiness = null;
        RuntimeDependencyReadinessRequest runtimeRequest =
            RuntimeDependencyReadinessRequest.FromResolvedCapability(
                capability,
                request.AcceptedSession.AuthoringRevision);
        if (runtimeRequest.Dependencies.Count > 0)
        {
            processorReadiness = RequireProcessorActionReadiness(request, capability);
        }

        CompositionExecutionDeliveryTarget? additionalDelivery = null;
        if (!string.IsNullOrWhiteSpace(request.AdditionalDeliveryOutputPath))
        {
            if (!request.Build || string.IsNullOrWhiteSpace(request.OutputPath))
            {
                throw new ArgumentException(
                    "A FlashCode delivery requires one explicit AB Build output path.",
                    nameof(request));
            }

            additionalDelivery = new CompositionExecutionDeliveryTarget(
                CompiledAdditionalDelivery.AbAFlashCodeKind,
                request.AdditionalDeliveryOutputPath,
                request.AdditionalDeliveryOutputPathUsesAutomaticName,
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
            capability.CompiledComposition.V2Details.InputContract.SpaceBindings.Any(static binding =>
                binding.AddressSpaceId == CompositionAddressSpaceIds.DpAbInput)
                ? CompositionAddressSpaceIds.DpAbInput
                : CompositionAddressSpaceIds.TpAInput,
            processorReadiness,
            icNumberSelection: null,
            abMergeTopologySelection:
                CapabilityPublicationCoherence.GetAcceptedAbMergeTopologySelection(capability),
            additionalProtectedPaths: protectedPaths,
            additionalDelivery,
            cancellationToken,
            format).ConfigureAwait(false);
    }

    internal async ValueTask<CompositionRunResult> ExecuteGeneralMergeAsync(
        AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        ResolvedCapability capability = AcceptedSessionExecutionInputs.RequireCapability(request.AcceptedSession, ExperienceIds.GeneralMerge, request.IcId, AuthoringDerivedResultKind.Validation);
        ActiveSessionSnapshot session = request.AcceptedSession;
        GeneralMergeDraftState draft = session.DraftState as GeneralMergeDraftState ??
            throw new InvalidOperationException(
                "The accepted General Merge session has no exact typed draft.");
        AcceptedGeneralExecutionPlan plan = capability.GeneralExecutionPlan ??
            throw new InvalidOperationException(
                "The accepted General Merge capability has no retained execution plan.");
        if (!plan.Admission.Draft.HasSameCompilationInputs(draft.Mappings))
        {
            throw new InvalidOperationException(
                "The accepted General Merge draft does not match its retained execution plan.");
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
            "ui-merge-general",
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

    internal async ValueTask<CompositionRunResult> ExecuteGeneralReplaceAsync(
        AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        ResolvedCapability capability = AcceptedSessionExecutionInputs.RequireCapability(request.AcceptedSession, ExperienceIds.GeneralReplace, request.IcId, AuthoringDerivedResultKind.Validation);
        ActiveSessionSnapshot session = request.AcceptedSession;
        GeneralMappingDraftState draft = session.DraftState as GeneralMappingDraftState ??
            throw new InvalidOperationException(
                "The accepted General Replace session has no exact typed draft.");
        AcceptedGeneralExecutionPlan plan = capability.GeneralExecutionPlan ??
            throw new InvalidOperationException(
                "The accepted General Replace capability has no retained execution plan.");
        if (!plan.Admission.Draft.HasSameCompilationInputs(draft))
        {
            throw new InvalidOperationException(
                "The accepted General Replace draft does not match its retained execution plan.");
        }

        RequireGeneralReplaceActionReadiness(request, capability);
        CompiledComposition composition = capability.CompiledComposition;
        string referenceAddressSpaceId =
            AcceptedSessionExecutionInputs.ResolveReferenceImageAddressSpaceId(composition);
        (InputArtifactBinding[] bindings, IReadOnlyDictionary<string, byte[]> artifacts) =
            AcceptedSessionExecutionInputs.CreateGeneralReplaceBindings(
                composition,
                session,
                plan.InputBindings,
                plan.VirtualArtifacts,
                referenceAddressSpaceId);
        if (composition.Plan.OrderedOperations.Any(
                static operation =>
                    operation.Kind == CompositionOperationKind.RunExternalProcessor))
        {
            // General Replace compiles DP-only routes; a processor-backed plan is not supported and
            // would first need the processor lease admission that CtrlRAM and AB use.
            throw new InvalidOperationException(
                "General Replace does not admit a processor-backed plan.");
        }

        return await RunCompiledCompositionAsync(
            "ui-replace-general",
                composition,
                bindings,
                bindings[0].ArtifactId,
                request,
                processorReadiness: null,
                plan.IcNumberSelection ?? throw new InvalidOperationException(
                    "The accepted General Replace plan has no IC-number selection."),
                artifacts,
                progress,
                additionalProtectedPaths: [],
                additionalDelivery: null,
                advisoryIssues: null,
                generalExecution: (plan.Admission, draft),
                capability,
                cancellationToken)
            .ConfigureAwait(false);
    }

    internal async ValueTask<CompositionRunResult> ExecuteCtrlRamReplaceAsync(
        AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        ResolvedCapability capability = AcceptedSessionExecutionInputs.RequireCapability(request.AcceptedSession, ExperienceIds.CtrlRamReplace, request.IcId, AuthoringDerivedResultKind.Inspection);
        ActiveSessionSnapshot session = request.AcceptedSession;
        AcceptedCtrlRamExecutionPlan plan = capability.CtrlRamExecutionPlan ??
            throw new InvalidOperationException(
                "The accepted CtrlRAM capability has no retained execution plan.");
        if (!CtrlRamAuthoringExperience.HasSameCtrlRamVersionDraft(
                session.DraftState,
                plan.Draft))
        {
            throw new InvalidOperationException(
                "The accepted CtrlRAM firmware-version draft does not match its retained execution plan.");
        }

        CapabilityActionReadinessSnapshot processorReadiness =
            RequireProcessorActionReadiness(request, capability);
        CompiledComposition composition = capability.CompiledComposition;
        (InputArtifactBinding[] bindings, IReadOnlyDictionary<string, byte[]> artifacts) =
            AcceptedSessionExecutionInputs.CreateBindings(composition, session);
        InputArtifactBinding reference = bindings.Single(static binding =>
            StringComparer.Ordinal.Equals(
                binding.AddressSpaceId,
                CompositionAddressSpaceIds.ReferenceBase));
        return await RunCompiledCompositionAsync(
            "ui-replace-ctrlram",
                composition,
                bindings,
                reference.ArtifactId,
                request,
                processorReadiness,
                plan.IcNumberSelection,
                artifacts,
                progress,
                additionalProtectedPaths: [],
                additionalDelivery: null,
                advisoryIssues: plan.AdvisoryIssues,
                generalExecution: null,
                capability,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private ValueTask<CompositionRunResult> ExecuteAcceptedCompositionAsync(
        string runIdPrefix,
        AcceptedCompositionExecutionRequest request,
        ResolvedCapability capability,
        CompositionRunProgressFeed progress,
        string? firstInputAddressSpaceId,
        CapabilityActionReadinessSnapshot? processorReadiness,
        IcNumberSelection? icNumberSelection,
        TopologySelection? abMergeTopologySelection,
        IReadOnlyList<CompositionExecutionProtectedPath> additionalProtectedPaths,
        CompositionExecutionDeliveryTarget? additionalDelivery,
        CancellationToken cancellationToken,
        AbMergeFormatSelection? abMergeFormat = null)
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
            additionalProtectedPaths,
            additionalDelivery,
            advisoryIssues: null,
            generalExecution: null,
            capability,
            cancellationToken,
            abMergeTopologySelection,
            abMergeFormat is null ? null : AbMergeFormatRunSummary.Create(abMergeFormat, composition, bindings));
    }

    private async ValueTask<CompositionRunResult> RunCompiledCompositionAsync(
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
        CompositionExecutionBundleDelivery? bundleDelivery = CreateBundleDelivery(request);
        if (request.OutputPathUsesAutomaticName &&
            (string.IsNullOrWhiteSpace(request.OutputPath) ||
             request.PreviewOutputFileName is not null))
        {
            throw new ArgumentException(
                "An automatic output directory requires a selected output path and cannot be combined with a Preview output name.",
                nameof(request));
        }

        (string outputDirectory, string outputFileName) = bundleDelivery is null
            ? ResolveOutputTarget(
                firstInputPath,
                request.Build,
                request.OutputPath,
                composition.V2Details.OutputNamingRequirement.FileNameTemplate,
                request.AutomaticOutputDirectory)
            : (
                bundleDelivery.ParentDirectory,
                bundleDelivery.PreparedOutputName.FileName);
        if (request.OutputPathUsesAutomaticName)
        {
            outputFileName =
                composition.V2Details.OutputNamingRequirement.FileNameTemplate;
        }

        if (request.PreviewOutputFileName is not null)
        {
            if (request.Build ||
                string.IsNullOrWhiteSpace(request.PreviewOutputFileName) ||
                Path.GetFileName(request.PreviewOutputFileName) !=
                    request.PreviewOutputFileName ||
                request.PreviewOutputFileName.IndexOfAny(['/', '\\', ':']) >= 0)
            {
                throw new ArgumentException(
                    "A preview output name must be one plain filename and is not valid for Build.",
                    nameof(request));
            }

            outputFileName = request.PreviewOutputFileName;
        }

        if (request.Build && request.AcceptedSession.WorkflowId is
            ExperienceIds.StandardMerge or ExperienceIds.AbMerge or ExperienceIds.CtrlRamReplace)
        {
            await AcceptedSessionCompositionExecution.VerifySelectedFilesAsync(
                    bindings,
                    _contentInspector,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        CompiledOutputNamingRequirement? intermediateNaming = null;
        ResolvedCapability? intermediateCapability = request.Build && request.AcceptedSession.WorkflowId == ExperienceIds.AbMerge
            ? _abMergeAuthoring.CompileIntermediateCapability(request.AcceptedSession, out intermediateNaming)
            : null;
        // The single admission point, before destination preparation: a processor-backed run's lease is
        // acquired here and Create checks it together with the catalog, with no await in between. The
        // admitted run carries the inputs and the processor that execution then uses.
        ProcessorLeaseAdmission? processorLease = processorReadiness is null
            ? null
            : new ProcessorLeaseAdmission(
                processorReadiness.RuntimeDependencyGeneration,
                _acquireExternalProcessor(),
                _externalProcessorGenerationIsCurrent);
        AcceptedSessionExecutionInputs admitted = AcceptedSessionExecutionInputs.Create(
            _capabilities,
            request.AcceptedSession,
            capability,
            bindings,
            artifacts,
            processorLease);
        (CompositionOutputBundleCommitArtifact? intermediate, DateTimeOffset? namingInstant) = intermediateCapability is not null
            ? await AbDummyIntermediatePreparation.PrepareAsync(admitted, intermediateCapability, intermediateNaming!, abMergeTopologySelection,
                bundleDelivery?.PreparedOutputName.Summary?.ResolvedAtUtc, _clock, cancellationToken).ConfigureAwait(false)
            : (null, null);
        CompositionExecutionDestination destination = _destinations.Prepare(
            new CompositionExecutionDestinationRequest(
                request.Build,
                outputDirectory,
                outputFileName,
                request.OutputPathUsesAutomaticName,
                bindings,
                additionalProtectedPaths,
                additionalDelivery,
                bundleDelivery,
                intermediate));
        string executionOutputFileName = bundleDelivery is null || bundleDelivery.OutputFileNameIsOverride
            ? outputFileName
            : composition.V2Details.OutputNamingRequirement.FileNameTemplate;
        return await AcceptedSessionCompositionExecution.ExecuteAsync(
                admitted,
                CreateRunId(runIdPrefix, request.Build),
                executionOutputFileName,
                request.Build,
                _clock,
                destination.OutputWriter,
                destination.DeliveryWriter,
                icNumberSelection,
                (request.OutputPath is not null &&
                 !request.OutputPathUsesAutomaticName) ||
                    request.PreviewOutputFileName is not null ||
                    bundleDelivery?.OutputFileNameIsOverride == true,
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
                request.FooterIntent,
                request.FooterIntent is null ? null : _compiler?.Value)
            .ConfigureAwait(false);
    }

    private static CompositionExecutionBundleDelivery? CreateBundleDelivery(
        AcceptedCompositionExecutionRequest request)
    {
        return request.OutputBundle is null
            ? null
            : request.Build
                ? CreateAdmittedBundleDelivery(request)
                : throw new ArgumentException(
                    "Atomic bundle delivery is available only for Build.",
                    nameof(request));
    }

    private static CompositionExecutionBundleDelivery CreateAdmittedBundleDelivery(
        AcceptedCompositionExecutionRequest request)
    {
        request.OutputBundle!.Admission.ValidateSession(request.AcceptedSession);
        return new CompositionExecutionBundleDelivery(request.OutputBundle);
    }

    private static void ValidateBundleRequestOptions(
        AcceptedCompositionExecutionRequest request)
    {
        ValidateBundleOptionCombination(
            request.OutputBundle is not null,
            request.Build,
            request.OutputPath is not null,
            request.PreviewOutputFileName is not null,
            request.AutomaticOutputDirectory is not null,
            request.OutputPathUsesAutomaticName,
            request.AdditionalDeliveryOutputPath is not null,
            request.AdditionalDeliveryOutputPathUsesAutomaticName);
    }

    internal static void ValidateBundleOptionCombination(
        bool hasBundle,
        bool build,
        bool hasOutputPath,
        bool hasPreviewOutputFileName,
        bool hasAutomaticOutputDirectory,
        bool outputPathUsesAutomaticName,
        bool hasAdditionalDeliveryOutputPath,
        bool additionalDeliveryOutputPathUsesAutomaticName)
    {
        if (!hasBundle)
        {
            return;
        }

        if (!build ||
            hasOutputPath ||
            hasPreviewOutputFileName ||
            hasAutomaticOutputDirectory ||
            outputPathUsesAutomaticName ||
            hasAdditionalDeliveryOutputPath ||
            additionalDeliveryOutputPathUsesAutomaticName)
        {
            throw new ArgumentException(
                "Prepared bundle delivery cannot be combined with Preview, primary-name overrides, automatic output paths, or a separate loose additional-delivery path.");
        }
    }

    /// <summary>
    /// Validates the action readiness a processor-backed run was checked with and returns it. An invalid
    /// or self-contradictory request is an invariant failure. Whether the runtime that readiness
    /// recorded is still current is decided once, by the run's admission, which acquires the lease.
    /// </summary>
    private static CapabilityActionReadinessSnapshot RequireProcessorActionReadiness(
        AcceptedCompositionExecutionRequest request,
        ResolvedCapability capability)
    {
        CapabilityActionReadinessSnapshot readiness = request.ActionReadiness ??
            throw new InvalidOperationException(
                "Processor-backed execution requires its exact typed action readiness.");
        ActiveSessionSnapshot session = request.AcceptedSession;
        if (readiness.ResolutionToken != session.ResolutionToken ||
            readiness.AuthoringRevision != session.AuthoringRevision ||
            !StringComparer.Ordinal.Equals(
                readiness.RouteId,
                capability.Identity.RouteId) ||
            !StringComparer.Ordinal.Equals(
                readiness.CapabilityFingerprint,
                capability.CapabilityFingerprint) ||
            !StringComparer.Ordinal.Equals(
                readiness.CompilationFingerprint,
                capability.CompiledComposition.CompilationFingerprint))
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

    private static void RequireGeneralReplaceActionReadiness(
        AcceptedCompositionExecutionRequest request,
        ResolvedCapability capability)
    {
        CapabilityActionReadinessSnapshot readiness = request.ActionReadiness ??
            throw new InvalidOperationException(
                "General Replace execution requires its exact typed action readiness.");
        ActiveSessionSnapshot session = request.AcceptedSession;
        if (readiness.ResolutionToken != session.ResolutionToken ||
            readiness.AuthoringRevision != session.AuthoringRevision ||
            !StringComparer.Ordinal.Equals(
                readiness.CapabilityFingerprint,
                capability.CapabilityFingerprint) ||
            !StringComparer.Ordinal.Equals(
                readiness.CompilationFingerprint,
                capability.CompiledComposition.CompilationFingerprint))
        {
            throw new InvalidOperationException(
                "General Replace action readiness does not match the accepted publication.");
        }

        RequireAvailableAction(request, readiness);
        if (!request.Build && !readiness.Build.IsAvailable)
        {
            throw new InvalidOperationException(
                "Plan-only General Replace Preview must consume its typed diagnostic outcome without executing bytes.");
        }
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

    internal static (string Directory, string FileName) ResolveOutputTarget(
        string firstInputPath,
        bool build,
        string? outputPath,
        string defaultOutputFileName,
        string? automaticOutputDirectory)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            string automaticDirectory = string.IsNullOrWhiteSpace(automaticOutputDirectory)
                ? Path.GetDirectoryName(firstInputPath)!
                : Path.GetFullPath(automaticOutputDirectory);
            return (automaticDirectory, defaultOutputFileName);
        }

        if (!build)
        {
            throw new ArgumentException(
                "Preview does not accept an output file path.",
                nameof(outputPath));
        }

        string fullPath = Path.GetFullPath(outputPath);
        string? directory = Path.GetDirectoryName(fullPath);
        string fileName = Path.GetFileName(fullPath);
        return string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(fileName)
            ? throw new ArgumentException(
                "Build output path must include a directory and file name.",
                nameof(outputPath))
            : (directory, fileName);
    }
}
