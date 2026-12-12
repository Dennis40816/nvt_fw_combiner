// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares compiled IC plans and the outputs published by Composition.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Standard Merge retains its complete operation list and plan fingerprint.</summary>
        [Fact]
        public void StandardMergePlanFingerprintMatchesCurrentCompiler()
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) = InventorySelection("NT51926", "nt51926-standard-merge-256k");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, inventory);
            CompiledComposition current = Comparison.CompileSelectedStandard(Comparison.RouteIdentity(route.RouteId), rule);
            IcRuleCompileRequest request = new([.. current.Plan.AddressSpaces.Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
                .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))], [], []);

            IcCompiledRulePlan candidate = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(IcRuleCompiler.Compile(catalog, rule, request)).Value;

            Assert.Empty(NeutralPlanComparison.Compare(current.Plan, candidate.Plan));
            Assert.Equal(CompiledComposition.FingerprintRulePlan(current.Plan), CompiledComposition.FingerprintRulePlan(candidate.Plan));
        }

        /// <summary>The Standard metadata gate still identifies the unknown header CRC before execution.</summary>
        [Fact]
        public void StandardMergeRetainsUnknownIntegrityBlocker()
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) = InventorySelection("NT51926", "nt51926-standard-merge-256k");
            IcLayout layout = SelectInventoryRule(Comparison.Products.Catalog, route, inventory).Layout;
            IcLayout unknown = layout with
            {
                Integrity = [.. layout.Integrity.Select(static item => item.Kind == "preserve"
                    ? item with { Kind = "unknown" } : item)],
            };

            Assert.Contains(IcMetadataProjector.UnknownIntegrityErrors(unknown), static error => error.Subject == "integrity.header-crc");
        }

        /// <summary>Preview and build agree on the complete CtrlRAM output, automatic name and built-in checks.</summary>
        [Fact]
        public async Task CtrlRamReplaceBuildMatchesPreview()
        {
            using TempWorkspace workspace = TempWorkspace.Create();
            CompositionRunRequest request = Comparison.CtrlRamParityInputs(workspace);
            DateTimeOffset instant = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
            CompositionRunService service = new(new FileArtifactReader([workspace.Root]),
                new FakeClock([instant, instant, instant, instant]), new AtomicFileCompositionOutputWriter(workspace.PathFor("output")),
                new ParityIdentityProcessor());

            CompositionRunResult preview = await service.PreviewOrBuildAsync(request, build: false, TestContext.Current.CancellationToken);
            CompositionRunResult build = await service.BuildAsync(request, TestContext.Current.CancellationToken);

            Assert.True(preview.Succeeded);
            Assert.True(build.Succeeded);
            Assert.Equal(preview.OutputBytes.ToArray(), ReadRunBytes(Assert.IsType<string>(build.CommittedOutputId)));
            Assert.Equal(preview.OutputFileName, build.OutputFileName);
            Assert.Equal(preview.Report.Issues.Select(static issue => (issue.Code, issue.Severity)),
                build.Report.Issues.Select(static issue => (issue.Code, issue.Severity)));
            Assert.Null(build.Report.UserScripts);
        }

        /// <summary>A changed bound file blocks CtrlRAM execution and publication.</summary>
        [Fact]
        public async Task CtrlRamBuildRejectsChangedInput()
        {
            using TempWorkspace workspace = TempWorkspace.Create();
            CompositionRunRequest request = Comparison.CtrlRamParityInputs(workspace);
            _ = workspace.Write("ctrlram-source-1.bin", [0x13, 0x34]);
            CompositionRunService service = new(new FileArtifactReader([workspace.Root]),
                new FakeClock([DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch]),
                new AtomicFileCompositionOutputWriter(workspace.PathFor("output")), new ParityIdentityProcessor());

            CompositionRunResult result = await service.BuildAsync(request, TestContext.Current.CancellationToken);

            Assert.False(result.Succeeded);
            Assert.Contains(result.Report.Issues, static issue => issue.Code == CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch);
            Assert.True(result.OutputBytes.IsEmpty);
            Assert.Null(result.CommittedOutputId);
            Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.PathFor("output")));
        }
    }

    private CompositionRunRequest CtrlRamParityInputs(TempWorkspace workspace)
    {
        const string layoutId = "nt51926-ctrlram-fw141-full-flash-256k-ctrlram-replace-ic-count1-nt51926-ctrlram-replace-fw141-runtime-single";
        (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) = InventorySelection("NT51926", layoutId);
        IcRuleCatalog catalog = products.Catalog;
        IcRuleSelection rule = SelectInventoryRule(catalog, route, inventory);
        CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(products.FindCtrlRamDefinition(RouteIdentity(route.RouteId)));
        BuiltInV2Bundle bundle = BuiltInV2BundleRegistry.All[definition.Route.BundleId];
        FirmwareFamilyResolutionDefinition family = bundle.GetFirmwareFamily(definition.Route.ProfileId, definition.Route.ProfileVersion);
        Assert.True(TryBuildReference(family, definition.Map, 0x40000, rule.Facts, out byte[] reference, out string blocker), blocker);
        IcRegion region = rule.Plan.UserMappings.SelectMany(static policy => policy.AllowedRegions)
            .Select(id => rule.Layout.Regions[id]).First(static item => item.Kind == "ctrlram" && item.Owner == "tp" && item.Access == "explicit");
        ExplicitMapping mapping = new("route-comparison-ctrlram", 1, ExplicitMappingOperationKind.ReplaceRange,
            "ctrlram-source-1", new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage,
            new ByteRange(region.Range.Start, 2), OverlapPolicy.Reject, 1, "Synthetic route parity mapping");
        LegacyCombinerPostbuildProfile postbuild = BuiltInPostbuildProfileCatalog.GetProfiles(route.IcId)
            .First(item => item.ProcessorId == definition.Route.Key.PostbuildProcessorId);
        LegacyCombinerPostbuildCommandPlan command = postbuild.ResolvePlan(definition.Selector, 1);
        IcStep integrity = rule.Plan.Pre.Concat(rule.Plan.Steps).Concat(rule.Plan.Post).First(static step => step.Kind == IcStepKind.Integrity);
        IcExternalInvocation declaration = (IcExternalInvocation)catalog.Invocations[integrity.Run!];
        NvtFwCombiner.Profiles.V2.V2RuntimeReferenceReplacePostbuildPolicy? placement =
            IcRuleRouteComparisonFixture.CreatePlacementPolicy(declaration, postbuild, 1);
        ByteRange[] staged = [.. LegacyCombinerPostbuildPlanCompiler.GetStagedFileBlocks(command).Select(static block => block.FirmwareRange)];
        ExternalProcessorWriteRangeSection[] sections = [.. LegacyCombinerPostbuildPlanCompiler.GetAllowedWriteRangeSectionsForStagedSources(
            command, definition.Map.CapacityBytes, staged, staged)];
        NvtFwCombiner.Profiles.V2.V2RuntimeReferenceReplaceCompileRequest request = new(
            [new("reference-base", "reference-base", reference.Length), new("ctrlram-source-1", "ctrlram-source", 2)], [mapping],
            postbuildPolicy: placement, postbuildWriteRangeSections: sections, processorProtocolPlan: command.ProtocolPlan);
        CompiledComposition current = bundle.CompileRuntimeReferenceReplace(definition.Route.ProfileId, definition.Route.ProfileVersion,
            route.IcId, ExperienceIds.CtrlRamReplace, new TopologySelection(1, "single", TopologySelectionSource.Requested, "ic-number"),
            [new FirmwareArtifactPayload("reference-base", reference)], request).CompiledComposition!;
        CompositionOperation processor = current.Plan.OrderedOperations.First(static operation => operation.ExternalProcessorInvocation is not null);
        ExternalProcessorInvocation invocation = processor.ExternalProcessorInvocation!;
        IcResolvedProcessor resolved = new(invocation.ProcessorId, invocation.ToolBindingId, command.ProtocolPlan, processor.OverlapPolicy, placement)
        {
            WriteSections = [.. invocation.AllowedWriteRangeSections],
            Assertions = [.. invocation.OutputAssertions],
        };
        IcRuleCompileRequest compilation = new([new("reference-base", "reference-base", reference.Length), new("ctrlram-source-1", "ctrlram-source", 2)],
            [mapping], ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(integrity.Run!, resolved));
        IcCompiledRulePlan candidate = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(IcRuleCompiler.Compile(catalog, rule, compilation)).Value;
        Assert.Empty(NeutralPlanComparison.Compare(current.Plan, candidate.Plan));
        Assert.Equal(CompiledComposition.FingerprintRulePlan(current.Plan), CompiledComposition.FingerprintRulePlan(candidate.Plan));
        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal) { ["reference-base"] = reference, ["ctrlram-source-1"] = [0x12, 0x34] };
        MetadataPlanDefinition metadata = bundle.CreateMetadataPlan(definition.Route.ProfileId, definition.Route.ProfileVersion, current);
        Dictionary<string, string> paths = bytes.ToDictionary(static pair => pair.Key,
            pair => workspace.Write(pair.Key + ".bin", pair.Value), StringComparer.Ordinal);
        Dictionary<string, CompiledInputArtifactClass> classes = current.V2Details.InputContract.SpaceBindings.ToDictionary(
            static space => space.AddressSpaceId, space => current.V2Details.InputContract.Slots.Single(slot => slot.SlotId == space.SlotId).ArtifactClass,
            StringComparer.Ordinal);
        InputArtifactBinding[] bindings = [.. compilation.Inputs.Select(input => new InputArtifactBinding(input.BindingId, input.BindingId,
            paths[input.BindingId], Path.GetFileName(paths[input.BindingId]), classes[input.BindingId], acceptedContentStamp: FileStamp.FromBytes(bytes[input.BindingId])))];
        ResolvedMetadataPlan plan = metadata.Resolve(new ResolutionToken("ctrlram-parity"));
        MetadataInspectionSnapshot snapshot = FirmwareMetadataInspector.Inspect(new MetadataInspectionRequest(plan, 1,
            bytes.Select(static pair => new FirmwareArtifactPayload(pair.Key, pair.Value))));
        // Only the inspected renderers accept a naming admission; a static name carries none.
        bool inspectedName = current.V2Details.OutputNamingRequirement.RendererKind is
            CompiledOutputNameRendererKind.NormalFlashCodeV1 or CompiledOutputNameRendererKind.TpFirmwareV1;
        AcceptedOutputNamingInspection accepted = new(route.RouteId, current.CompilationFingerprint, plan, snapshot);
        OutputNamingAdmissionIdentity naming = new(route.RouteId, current.CompilationFingerprint, plan.ResolutionToken, 1);
        return new CompositionRunRequest("ctrlram-parity", current, bindings, current.V2Details.OutputNamingRequirement.FileNameTemplate,
            icNumberSelection: current.V2Details.IcNumberInputMode is { } mode ? new IcNumberSelection(mode, ["1"]) : null,
            outputNamingInspection: inspectedName ? accepted : null, outputNamingAdmission: inspectedName ? naming : null);
    }

    private static byte[] ReadRunBytes(string path)
    {
        using FileStream stream = File.OpenRead(path);
        byte[] bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private sealed class ParityIdentityProcessor : IExternalProcessor
    {
        public ValueTask<ExternalProcessorResult> TransformAsync(ExternalProcessorRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(ExternalProcessorResult.Success(request.InputBytes, [], []));
        }
    }
}
