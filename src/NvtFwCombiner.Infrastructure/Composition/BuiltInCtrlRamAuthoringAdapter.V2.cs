using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class BuiltInCtrlRamAuthoringAdapter
{
    internal static bool IsAcceptedCtrlRamCapability(
        CtrlRamReplaceRunContext context,
        ResolvedCapability capability)
    {
        if (!capability.ExecutionAdmitted || context.ValidationIssues.Count != 0 || context.BaseBytes is null ||
            context.CommandPlan is null ||
            !CtrlRamV2RouteRegistry.TryResolve(context.CommandPlan, out CtrlRamV2Route? route))
        {
            return false;
        }
        CapabilityRouteIdentity identity = CanonicalDynamicRouteInventory.ResolveCtrlRamIdentity(
            route,
            context.CommandPlan,
            context.BaseBytes.LongLength);
        return Equals(capability.Identity, identity);
    }

    internal static bool TryResolveCtrlRamCapability(
        ICanonicalCapabilityQuery catalog,
        CtrlRamReplaceRunContext context,
        out ResolvedCapability? capability,
        out IReadOnlyList<CompositionIssue> issues,
        CtrlRamCompilationPurpose purpose = CtrlRamCompilationPurpose.Execution)
    {
        capability = null;
        if (context.ValidationIssues.Count != 0 || context.BaseBytes is null ||
            context.PostbuildProfile is null || context.CommandPlan is null)
        {
            issues = context.ValidationIssues;
            return false;
        }

        var reference = new FirmwareArtifactPayload(
            CompositionAddressSpaceIds.ReferenceBase,
            context.BaseBytes);
        if (!CtrlRamV2RouteRegistry.TryResolve(context.CommandPlan, out CtrlRamV2Route? route))
        {
            issues = [new CompositionIssue(
                CompositionPlanningIssueCodes.ReplaceWorkflowNotSupported,
                "The selected CtrlRAM Replace shape has no exact evidence-backed V2 route.",
                "number")];
            return false;
        }

        CapabilityRouteIdentity identity = CanonicalDynamicRouteInventory.ResolveCtrlRamIdentity(
            route, context.CommandPlan, reference.LengthBytes);
        CapabilityRouteResolutionResult resolution = catalog.ResolveDynamicRoute(identity.RouteId);
        if (!resolution.Succeeded)
        {
            issues = [new CompositionIssue(resolution.Issue!.Code, resolution.Issue.Message)];
            return false;
        }

        // The map-input contract uses Requested; its count is projected from the admitted plan.
        V2CompositionPlanCompileResult compile = CompileCtrlRamV2(
            context,
            route,
            new TopologySelection(
                context.CommandPlan.TopologyCount,
                context.CommandPlan.Selector.Token,
                TopologySelectionSource.Requested,
                context.PostbuildProfile.TopologySource == TopologySelectionSource.Derived
                    ? "base-fwconfig.chip-number"
                    : "ic-number"),
            reference);
        if (!compile.IsCompiled)
        {
            issues = compile.Issues;
            return false;
        }

        CompiledComposition composition = purpose == CtrlRamCompilationPurpose.InputInspection
            ? compile.CompiledComposition!.RestrictToInputInspection()
            : compile.CompiledComposition!;
        try
        {
            capability = resolution.Route!.BindCompilation(
                composition,
                CreateCtrlRamReportMetadataPlan(route),
                RuntimeReferenceCompilationProof.CreateLegacyPostbuild(
                    composition,
                    context.CommandPlan))
                .BindCtrlRamExecutionPlan(new AcceptedCtrlRamExecutionPlan(
                    context.Selection,
                    context.FirmwareVersionWritePlan is null
                        ? null
                        : context.FirmwareVersionDraft,
                    context.AdvisoryIssues));
        }
        catch (CompilationContextRefusalException exception)
        {
            issues = [new CompositionIssue(exception.Code, exception.Message, identity.RouteId)];
            return false;
        }
        issues = [];
        return true;
    }

    internal static MetadataPlanDefinition CreateCtrlRamReportMetadataPlan(
        CtrlRamV2Route route)
    {
        ArgumentNullException.ThrowIfNull(route);
        return route.ReportMetadataPlan;
    }

    private static V2CompositionPlanCompileResult CompileCtrlRamV2(
        CtrlRamReplaceRunContext context,
        CtrlRamV2Route route,
        TopologySelection topology,
        FirmwareArtifactPayload referencePayload)
    {
        return BuiltInV2BundleRegistry.All[route.BundleId].CompileRuntimeReferenceReplace(
            route.ProfileId, route.ProfileVersion, route.Key.IcId, ExperienceIds.CtrlRamReplace,
            topology, [referencePayload], CreateCompileRequest(context, topology, referencePayload, route));
    }

    // Only the Standard route passes envelopeRoute; AB bank slices keep exact-length compilation.
    private static V2RuntimeReferenceReplaceCompileRequest CreateCompileRequest(
        CtrlRamReplaceRunContext context, TopologySelection topology, FirmwareArtifactPayload referencePayload,
        CtrlRamV2Route? envelopeRoute = null)
    {
        V2RuntimeReferenceReplaceSourceEnvelope? sourceEnvelope =
            envelopeRoute is not null &&
            CanonicalDynamicRouteInventory.TryResolveCtrlRamEnvelopeTemplate(
                envelopeRoute,
                BuiltInV2BundleRegistry.All[envelopeRoute.BundleId].GetMapVariants(
                    envelopeRoute.ProfileId, envelopeRoute.ProfileVersion, envelopeRoute.Key.IcId,
                    ExperienceIds.CtrlRamReplace, out _),
                referencePayload.LengthBytes,
                out FirmwareImageMap? template,
                out SourceEnvelopeProfileBinding? envelope)
                ? new V2RuntimeReferenceReplaceSourceEnvelope(
                    template.CapacityBytes, envelope.ExpectedOuterLengths, envelope.UnexpectedLengthIssueCode)
                : null;
        // Postbuild write authority stays on the layout template; the envelope tail is never writable.
        long authorityCapacity = sourceEnvelope?.LayoutTemplateCapacity ?? referencePayload.LengthBytes;
        V2ExplicitMappingInputBinding[] bindings =
        [
            new(
                CompositionAddressSpaceIds.ReferenceBase,
                CompositionAddressSpaceIds.ReferenceBase,
                referencePayload.LengthBytes),
            .. context.SelectedSources.Select(source => new V2ExplicitMappingInputBinding(
                DynamicCtrlRamReplacementIds.Create(source.SourceId),
                "ctrlram-source",
                context.SelectedSourceLengths[source.SourceId])),
        ];
        ExplicitMapping[] mappings =
        [
            .. context.SelectedSources
                .SelectMany(source => source.Blocks
                    .OrderBy(static block => block.FirmwareRange.Start)
                    .ThenBy(static block => block.SourceOffset)
                    .Select(block => (Source: source, Block: block)))
                .Select((entry, index) =>
                {
                    long sourceLength = context.SelectedSourceLengths[entry.Source.SourceId];
                    long effectiveLength = Math.Min(
                        entry.Block.FirmwareRange.Length,
                        sourceLength - entry.Block.SourceOffset);
                    return new ExplicitMapping(
                    FormattableString.Invariant($"replace-{entry.Source.SourceId}-{index:D2}"),
                    100 + index,
                    ExplicitMappingOperationKind.ReplaceRange,
                    DynamicCtrlRamReplacementIds.Create(entry.Source.SourceId),
                    new ByteRange(entry.Block.SourceOffset, effectiveLength),
                    CompositionAddressSpaceIds.OutputImage,
                    new ByteRange(entry.Block.FirmwareRange.Start, effectiveLength),
                    OverlapPolicy.Reject,
                    alignment: 1,
                    reason: "Copy the selected CtrlRAM source prefix into the exact physical range selected from the reference firmware.");
                }),
        ];
        V2RuntimeReferenceReplaceFirmwareVersionEdit? firmwareVersionEdit =
            CtrlRamV2FirmwareVersionAdapter.Create(context.FirmwareVersionWritePlan);
        LegacyCombinerDiffDlmPolicy? diffDlmPolicy =
            context.CommandPlan?.Branch == LegacyCombinerPostbuildBranch.Cascade
                ? context.PostbuildProfile?.DiffDlmPolicy
                : null;
        TpCtrlRamPostbuildSource? diffDlmSource = diffDlmPolicy is null
            ? null
            : context.SelectedSources.SingleOrDefault(source =>
                source.ArtifactRole == TpCtrlRamPostbuildArtifactRole.DiffDlm);
        V2RuntimeReferenceReplacePostbuildPolicy? postbuildPolicy =
            diffDlmPolicy is null
                ? null
                : new V2RuntimeReferenceReplacePostbuildPolicy(
                    diffDlmPolicy.PolicyId,
                    diffDlmSource is null ? null : DynamicCtrlRamReplacementIds.Create(diffDlmSource.SourceId),
                    diffDlmSource?.Blocks.Select(block =>
                        new ByteRange(
                            block.SourceOffset,
                            block.FirmwareRange.Length)),
                    diffDlmSource is null
                        ? null
                        : CompositionPlanningIssueCodes.ReplaceCtrlRamDiffDlmPlaceholder,
                    diffDlmPolicy.FirmwareConfigBackupAuthority,
                    diffDlmPolicy.GetResolvedFirmwareConfigBackupAuthority(topology.ChipCount),
                    diffDlmPolicy.GetExpectedFirmwareConfigBackupStart(topology.ChipCount),
                    diffDlmPolicy.FirmwareConfigBackupLength,
                    CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementInvalid,
                    CompositionPlanningIssueCodes.ReplaceCtrlRamDynamicDiffDlmInactiveMutation,
                    CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementUnexpected);
        LegacyCombinerPostbuildCommandPlan commandPlan = context.CommandPlan ??
            throw new InvalidOperationException("CtrlRAM V2 compilation requires one resolved postbuild command plan.");
        ByteRange[] stagedTargetRanges =
        [
            .. LegacyCombinerPostbuildPlanCompiler.GetStagedFileBlocks(commandPlan)
                .Select(static block => block.FirmwareRange),
        ];
        ExternalProcessorWriteRangeSection[] postbuildWriteRangeSections =
        [
            .. LegacyCombinerPostbuildPlanCompiler.GetAllowedWriteRangeSectionsForStagedSources(
                    commandPlan,
                    authorityCapacity,
                    stagedTargetRanges,
                    stagedTargetRanges),
        ];

        return new V2RuntimeReferenceReplaceCompileRequest(bindings, mappings, firmwareVersionEdit,
            postbuildPolicy, postbuildWriteRangeSections, commandPlan.ProtocolPlan, sourceEnvelope);
    }
}
