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
    private readonly Func<CancellationToken, ValueTask<IUserScriptHost>>? _createScriptHost;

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
        Func<CancellationToken, ValueTask<IUserScriptHost>>? createScriptHost = null)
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
    public ValueTask<CompositionRunResult> ExecuteAsync(
        AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(progress);
        ValidateBundleOptionCombination(
            request.OutputBundle is not null, request.Build, request.OutputPath is not null,
            request.PreviewOutputFileName is not null, request.AutomaticOutputDirectory is not null,
            request.OutputPathUsesAutomaticName, request.AdditionalDeliveryOutputPath is not null,
            request.AdditionalDeliveryOutputPathUsesAutomaticName);
        return request.AcceptedSession.WorkflowId switch
        {
            ExperienceIds.StandardMerge => ExecuteStandardMergeAsync(request, progress, cancellationToken),
            ExperienceIds.AbMerge => ExecuteAbMergeAsync(request, progress, cancellationToken),
            ExperienceIds.GeneralMerge => ExecuteGeneralMergeAsync(request, progress, cancellationToken),
            ExperienceIds.CtrlRamReplace => ExecuteCtrlRamReplaceAsync(request, progress, cancellationToken),
            var workflow => throw new InvalidOperationException($"Accepted workflow '{workflow}' has no execution path."),
        };
    }

    private ValueTask<CompositionRunResult> ExecuteStandardMergeAsync(
        AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken)
    {
        ResolvedCapability capability = AcceptedSessionExecutionInputs.RequireCapability(
            request.AcceptedSession, ExperienceIds.StandardMerge, request.IcId, AuthoringDerivedResultKind.Inspection);
        return ExecuteAcceptedCompositionAsync("ui", request, capability, progress, cancellationToken);
    }

    private async ValueTask<CompositionRunResult> ExecuteAbMergeAsync(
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
        var runtimeRequest =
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
            additionalDelivery: additionalDelivery,
            abMergeFormat: format).ConfigureAwait(false);
    }

    private async ValueTask<CompositionRunResult> ExecuteGeneralMergeAsync(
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
        return plan.Admission.Draft.HasSameCompilationInputs(draft.Mappings)
            ? await ExecuteAcceptedCompositionAsync(
                "ui-customized-merge", request, capability, progress, cancellationToken).ConfigureAwait(false)
            : throw new InvalidOperationException(
                "The accepted Customized Merge draft does not match its retained execution plan.");
    }

    private ValueTask<CompositionRunResult> ExecuteCtrlRamReplaceAsync(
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
            CompositionAddressSpaceIds.ReferenceBase, RequireProcessorActionReadiness(request, capability));
    }

    private async ValueTask<CompositionRunResult> ExecuteAcceptedCompositionAsync(
        string runIdPrefix,
        AcceptedCompositionExecutionRequest request,
        ResolvedCapability capability,
        CompositionRunProgressFeed progress,
        CancellationToken cancellationToken,
        string? firstInputAddressSpaceId = null,
        CapabilityActionReadinessSnapshot? processorReadiness = null,
        CompositionExecutionDeliveryTarget? additionalDelivery = null,
        AbMergeFormatSelection? abMergeFormat = null)
    {
        CompiledComposition composition = capability.CompiledComposition;
        TopologySelection? abMergeTopologySelection = request.AcceptedSession.WorkflowId == ExperienceIds.AbMerge
            ? CapabilityPublicationCoherence.GetAcceptedAbMergeTopologySelection(capability)
            : null;
        AcceptedGeneralExecutionPlan? generalPlan = request.AcceptedSession.WorkflowId == ExperienceIds.GeneralMerge
            ? capability.GeneralExecutionPlan
            : null;
        AcceptedCtrlRamExecutionPlan? ctrlRamPlan = request.AcceptedSession.WorkflowId == ExperienceIds.CtrlRamReplace
            ? capability.CtrlRamExecutionPlan
            : null;
        (InputArtifactBinding[] bindings, IReadOnlyDictionary<string, byte[]> artifacts) =
            generalPlan is null
                ? AcceptedSessionExecutionInputs.CreateBindings(composition, request.AcceptedSession)
                : AcceptedSessionExecutionInputs.CreateGeneralBindings(
                    composition, request.AcceptedSession, generalPlan.InputBindings);
        InputArtifactBinding firstInput = firstInputAddressSpaceId is null
            ? bindings[0]
            : bindings.Single(binding => StringComparer.Ordinal.Equals(
                binding.AddressSpaceId,
                firstInputAddressSpaceId));
        AbMergeFormatRunSummary? formatSummary = abMergeFormat is null
            ? null
            : AbMergeFormatRunSummary.Create(abMergeFormat, composition, bindings);
        IReadOnlyList<CompositionIssue>? advisoryIssues = generalPlan is null
            ? ctrlRamPlan?.AdvisoryIssues
            : request.Build
                ? await AcceptedSessionCompositionExecution.CheckSelectedFilesAsync(
                    AcceptedSessionCompositionExecution.CreateGeneralSelectionCheckBindings(bindings, generalPlan.InputBindings),
                    _contentInspector, cancellationToken, warnChanges: true).ConfigureAwait(false)
                : [];
        VendorFooterIntent? footerIntent = request.FooterIntent ?? request.AcceptedSession.InputSlotStatuses
            .SingleOrDefault(static status => status.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase)?.Inspection?.ReferenceFooter;
        VendorFooterDefinition? footer = footerIntent is not { } intent ? null
            : AcceptedSessionCompositionExecution.ResolveVendorFooter(request.AcceptedSession.SelectedRouteId,
                composition, intent, _compiler?.Value);
        CompositionOutputBundleIntent? bundleDelivery = CreateBundleDelivery(request);
        if (footer is not null) { bundleDelivery = bundleDelivery?.WithVendorFooter(footer); }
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
                firstInput.ArtifactId,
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
                FileNameRules.ContainsPathCharacter(request.PreviewOutputFileName))
            {
                throw new ArgumentException(
                    "A preview output name must be one plain filename and is not valid for Build.",
                    nameof(request));
            }

            outputFileName = request.PreviewOutputFileName;
        }

        string executionOutputFileName = bundleDelivery is null
            ? outputFileName
            : composition.V2Details.OutputNamingRequirement.FileNameTemplate;
        if (footer is not null)
        {
            outputFileName = VendorFooterOutputNaming.Apply(outputFileName, footer);
            if (additionalDelivery is { UsesAutomaticFileName: false } additional)
            {
                additionalDelivery = additional with
                {
                    OutputPath = Path.Combine(Path.GetDirectoryName(additional.OutputPath)!,
                        VendorFooterOutputNaming.Apply(Path.GetFileName(additional.OutputPath), footer)),
                };
            }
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
                request.AcceptedSession.WorkflowId == ExperienceIds.AbMerge && !string.IsNullOrWhiteSpace(request.ReportPath)
                    ? [new CompositionExecutionProtectedPath(request.ReportPath, "CLI report")]
                    : [],
                additionalDelivery,
                bundleDelivery,
                intermediate));
        UserScriptRunPreparationRequest? scripts = request.UserScriptSettingsRevision is { } revision &&
            request.Build && request.AcceptedSession.WorkflowId == ExperienceIds.GeneralMerge
            ? new(revision, request.AllowedScriptHashes, request.SkippedScripts) : null;
        IUserScriptHost? scriptHost = scripts is not null && _createScriptHost is not null
            ? await _createScriptHost(cancellationToken).ConfigureAwait(false) : null;
        return await AcceptedSessionCompositionExecution.ExecuteAsync(
                admitted,
                CreateRunId(runIdPrefix, request.Build),
                executionOutputFileName,
                request.Build,
                _clock,
                destination.OutputWriter,
                destination.DeliveryWriter,
                ctrlRamPlan?.IcNumberSelection,
                (request.OutputPath is not null &&
                 !request.OutputPathUsesAutomaticName) ||
                    request.PreviewOutputFileName is not null,
                abMergeTopologySelection,
                advisoryIssues,
                generalPlan?.Admission.ToSummary(),
                generalPlan is null ? null : ((GeneralMergeDraftState)request.AcceptedSession.DraftState!).Mappings,
                bundleDelivery,
                progress,
                cancellationToken,
                formatSummary,
                intermediate,
                namingInstant,
                footer,
                scripts, _scriptPreparation, scriptHost, _scriptLibrary, request.ConfirmScriptOutputLengthAsync)
            .ConfigureAwait(false);
    }

    private static CompositionOutputBundleIntent? CreateBundleDelivery(
        AcceptedCompositionExecutionRequest request)
    {
        if (request.OutputBundle is not { } bundle)
        {
            return null;
        }

        bundle.Admission.ValidateSession(request.AcceptedSession);
        return bundle;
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
        if (readiness.RouteId != capability.Identity.RouteId || !MatchesPublication(readiness, session))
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

    private static bool MatchesPublication(CapabilityActionReadinessSnapshot readiness, ActiveSessionSnapshot session)
    {
        return readiness.ResolutionToken == session.ResolutionToken &&
            readiness.AuthoringRevision == session.AuthoringRevision &&
            readiness.CapabilityFingerprint == session.CapabilityFingerprint &&
            readiness.CompilationFingerprint == session.CompilationFingerprint;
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
