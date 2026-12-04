// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Infrastructure.RuleRun;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.SavedRules;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

// This new partial reuses the existing inventory, reference-byte fixture and
// neutral comparison helpers without modifying the other lane's test files.
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>Without an accepted host plan, an unknown integrity declaration stops the rule.</summary>
        [Fact]
        public async Task RuleRunStandardMergeRetainsUnknownIntegrityBlocker()
        {
            using TempWorkspace workspace = TempWorkspace.Create();
            (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) = InventorySelection("NT51926", "nt51926-standard-merge-256k");
            IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
            IcRuleSelection selected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(catalog, route.IcId, inventory.Binding, inventory.Facts)).Value;
            selected = selected with
            {
                Layout = selected.Layout with
                {
                    Integrity = [.. selected.Layout.Integrity.Select(static item => item.Kind == "preserve"
                        ? item with { Kind = "unknown" } : item)],
                },
            };
            IcRuleRunAdapter adapter = new(catalog, SavedRuleIdHistory.Create([], [], SavedRuleScope.UserRule).Value!,
                [], new LocalFileStore(), new FileContentSnapshotInspector([workspace.Root]));
            RuleRunContext context = new(new RuleRunRequest(new RuleReference.BuiltIn(inventory.Binding, route.IcId, []),
                [], []), new AuthoringRevision(1), DateTimeOffset.UnixEpoch);
            RuleRunDeclaration declaration = new(selected.Binding.Id, new IcRunHandle(selected, null, null, []), false, null, []);
            RuleRunPreparation preparation = (await adapter.PrepareAsync(context.Request, declaration, [], CancellationToken.None)).Value!;
            AdmittedRunRule admitted = new(new BoundRunRule(new SourceRunRule(declaration), []),
                new RuleRunAdmissionState(preparation, null, null), []);
            RuleRunApplicationStages stages = new(adapter, new FileContentSnapshotInspector([workspace.Root]),
                new ProtectedCompositionDestinationProvider(), new ManualTimeProvider(), new SavedRunCheckPolicy());

            RuleRunStageResult<CompiledRunRule> result = await stages.CompileAsync(context, admitted, CancellationToken.None);

            RuleRunResult.Blocked blocked = Assert.IsType<RuleRunResult.Blocked>(result.Outcome);
            Assert.Equal("rule.integrity.unknown", blocked.Code);
            Assert.Equal("header-crc", blocked.Subject);
            Assert.Null(result.Value);
        }

        /// <summary>Standard operation parity is independent of the unresolved execution-admission contract.</summary>
        [Fact]
        public void RuleRunStandardMergePlanFingerprintMatchesCurrentCompiler()
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) = InventorySelection("NT51926", "nt51926-standard-merge-256k");
            IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
            IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(catalog, route.IcId, inventory.Binding, inventory.Facts)).Value;
            CompiledComposition current = Comparison.CompileSelectedStandard(Comparison.RouteIdentity(route.RouteId), rule);
            IcRuleCompileRequest request = new([.. current.Plan.AddressSpaces.Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
                .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))], [], []);

            IcCompiledRulePlan candidate = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(IcRuleCompiler.Compile(catalog, rule, request)).Value;

            Assert.Empty(NeutralPlanComparison.Compare(current.Plan, candidate.Plan));
            Assert.Equal(CompiledComposition.FingerprintRulePlan(current.Plan), CompiledComposition.FingerprintRulePlan(candidate.Plan));
        }

        /// <summary>CtrlRAM Replace retains plan, host request, output bytes, name and check facts.</summary>
        [Fact]
        public async Task RuleRunCtrlRamReplaceMatchesCurrentService()
        {
            using TempWorkspace workspace = TempWorkspace.Create();
            RunParityFixture fixture = CreateCtrlRamRunFixture(workspace);

            await AssertRunParityAsync(fixture, workspace);
        }

        /// <summary>A selected file changed after binding is refused before byte execution or publication.</summary>
        [Fact]
        public async Task RuleRunRefusesInputChangedBetweenBindAndExecute()
        {
            using TempWorkspace workspace = TempWorkspace.Create();
            RunParityFixture fixture = CreateCtrlRamRunFixture(workspace);
            RuleRunApplicationStages stages = CreateRunStages(fixture, workspace);
            RuleRunContext context = new(fixture.Request, new AuthoringRevision(1), fixture.Clock.GetUtcNow());
            ResolvedRunRule rule = (await stages.ResolveAsync(context, CancellationToken.None)).Value!;
            BoundRunRule bound = (await stages.BindAsync(context, rule, CancellationToken.None)).Value!;
            AdmittedRunRule admitted = (await stages.AdmitAsync(context, bound, CancellationToken.None)).Value!;
            CompiledRunRule compiled = (await stages.CompileAsync(context, admitted, CancellationToken.None)).Value!;
            string path = fixture.Request.Inputs.First().Value;
            using (FileStream stream = File.Open(path, FileMode.Open, FileAccess.ReadWrite))
            {
                int original = stream.ReadByte();
                stream.Position = 0;
                stream.WriteByte((byte)(original ^ 0xFF));
            }

            RuleRunStageResult<ExecutedRunRule> result = await stages.ExecuteAsync(context, compiled, CancellationToken.None);

            RuleRunResult.Blocked blocked = Assert.IsType<RuleRunResult.Blocked>(result.Outcome);
            Assert.Equal(CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch, blocked.Code);
            Assert.Null(result.Value);
            Assert.False(Directory.Exists(workspace.PathFor("output")));
        }

        /// <summary>Accepted admission of one plan cannot authorize a plan that differs by one written byte.</summary>
        [Theory]
        [InlineData(0, 1)]
        [InlineData(1, 2)]
        public async Task RuleRunRejectsAdmissionForDifferentPlan(int targetOffset, int length)
        {
            using TempWorkspace workspace = TempWorkspace.Create();
            RunParityFixture fixture = CreateCtrlRamRunFixture(workspace);
            Assert.Contains(UnknownIntegrity(fixture), static id => id == "header-crc");
            ExplicitMapping original = fixture.Runtime.Compilation.Mappings[0];
            Assert.Equal(2, original.TargetRange.Length);
            ExplicitMapping changed = new(original.MappingId, original.Sequence, original.OperationKind,
                original.SourceBindingId, new ByteRange(original.SourceRange.Start, length), original.TargetSpaceId,
                new ByteRange(original.TargetRange.Start + targetOffset, length), original.OverlapPolicy, original.Alignment, original.Reason);
            fixture = fixture with
            {
                Runtime = fixture.Runtime with { Compilation = fixture.Runtime.Compilation with { Mappings = [changed] } },
            };
            using RuleRunService service = new(CreateRunStages(fixture, workspace), fixture.Clock);

            RuleRunResult.Blocked result = Assert.IsType<RuleRunResult.Blocked>(await service.RunAsync(fixture.Request, CancellationToken.None));

            Assert.Equal("rule.compile.current-plan-mismatch", result.Code);
            Assert.False(Directory.Exists(workspace.PathFor("output")));
        }

        /// <summary>A saved rule stays blocked by unknown integrity even when a host plan is present.</summary>
        [Fact]
        public async Task RuleRunSavedRuleKeepsUnknownIntegrityBlockerWithHostPlan()
        {
            using TempWorkspace workspace = TempWorkspace.Create();
            RunParityFixture fixture = CreateCtrlRamRunFixture(workspace);
            RuleRunApplicationStages stages = CreateRunStages(fixture, workspace);
            RuleRunContext context = new(fixture.Request, new AuthoringRevision(1), fixture.Clock.GetUtcNow());
            ResolvedRunRule rule = (await stages.ResolveAsync(context, CancellationToken.None)).Value!;
            BoundRunRule bound = (await stages.BindAsync(context, rule, CancellationToken.None)).Value!;
            AdmittedRunRule admitted = (await stages.AdmitAsync(context, bound, CancellationToken.None)).Value!;
            Assert.NotNull(admitted.Authority.Preparation.HostAdmission);
            RuleRunDeclaration declaration = ((SourceRunRule)rule).Declaration;
            AdmittedRunRule saved = admitted with
            {
                Bound = bound with { Rule = new SourceRunRule(declaration with { IsSaved = true }) },
                Authority = admitted.Authority with
                {
                    Preparation = admitted.Authority.Preparation with { UnknownIntegrityId = "header-crc" },
                },
            };

            RuleRunStageResult<CompiledRunRule> result = await stages.CompileAsync(context, saved, CancellationToken.None);

            RuleRunResult.Blocked blocked = Assert.IsType<RuleRunResult.Blocked>(result.Outcome);
            Assert.Equal("rule.integrity.unknown", blocked.Code);
            Assert.Equal("header-crc", blocked.Subject);
            Assert.Null(result.Value);
        }
    }

    private static IEnumerable<string> UnknownIntegrity(RunParityFixture fixture)
    {
        return fixture.Catalog.Ics.Values.SelectMany(static ic => ic.Layouts.Values)
            .Where(layout => layout.Id == fixture.Runtime.LayoutId)
            .SelectMany(static layout => layout.Integrity).Where(static item => item.Kind == "unknown")
            .Select(static item => item.Id);
    }

    private static async Task AssertRunParityAsync(RunParityFixture fixture, TempWorkspace workspace)
    {
        CompositionRunService current = new(new FakeArtifactReader(fixture.Artifacts),
            new FakeClock([fixture.Clock.GetUtcNow(), fixture.Clock.GetUtcNow()]), null, fixture.Runtime.Processor);
        CompositionRunResult expected = await current.PreviewAsync(fixture.Runtime.Request, CancellationToken.None);
        Assert.True(expected.Succeeded, string.Join("; ", expected.Report.Issues.Select(static issue => issue.Code)));
        _ = Directory.CreateDirectory(workspace.PathFor("output"));
        using RuleRunService service = new(CreateRunStages(fixture, workspace), fixture.Clock);

        RuleRunResult actual = await service.RunAsync(fixture.Request, CancellationToken.None);

        RuleRunResult.Completed completed = Assert.IsType<RuleRunResult.Completed>(actual);
        Assert.Equal(CompiledComposition.FingerprintRulePlan(fixture.Runtime.Request.CompiledComposition.Plan), completed.Report.PlanFingerprint);
        Assert.Equal(expected.OutputBytes.ToArray(), ReadRunBytes(completed.Receipt.OutputId));
        Assert.Equal(expected.Report.Output.FileName, completed.Report.OutputName);
        Assert.Equal(expected.Report.Issues.Select(static issue => (issue.Code, issue.Severity)),
            completed.Report.Checks.Select(static issue => (issue.Code, issue.Severity)));
    }

    private static RuleRunApplicationStages CreateRunStages(RunParityFixture fixture, TempWorkspace workspace,
        IRuleRunSavedCheckPolicy? savedChecks = null)
    {
        return new RuleRunApplicationStages(CreateRunAdapter(fixture, workspace), new FileContentSnapshotInspector([workspace.Root]),
            new ProtectedCompositionDestinationProvider(), fixture.Clock, savedChecks ?? new SavedRunCheckPolicy());
    }

    private static IcRuleRunAdapter CreateRunAdapter(RunParityFixture fixture, TempWorkspace workspace)
    {
        SavedRuleIdHistory history = SavedRuleIdHistory.Create([], [], SavedRuleScope.UserRule).Value!;
        return new IcRuleRunAdapter(fixture.Catalog, history, [],
            new LocalFileStore(), new FileContentSnapshotInspector([workspace.Root]),
            (_, _, _, _) => ValueTask.FromResult<IcRuleRuntimeContext?>(fixture.Runtime));
    }

    private static RunParityFixture CreateCtrlRamRunFixture(TempWorkspace workspace)
    {
        const string layoutId = "nt51926-ctrlram-fw141-full-flash-256k-ctrlram-replace-ic-count1-nt51926-ctrlram-replace-fw141-runtime-single";
        (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) = InventorySelection("NT51926", layoutId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, route.IcId, inventory.Binding, inventory.Facts)).Value;
        CanonicalCtrlRamDefinition definition = CtrlRamV2RouteRegistry.All.SelectMany(CanonicalDynamicRouteInventory.CreateCtrlRamDefinitions)
            .First(item => item.Identity.RouteId == route.RouteId);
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
        Assert.Empty(NeutralPlanComparison.Compare(current.Plan,
            Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(IcRuleCompiler.Compile(catalog, rule, compilation)).Value.Plan));
        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal) { ["reference-base"] = reference, ["ctrlram-source-1"] = [0x12, 0x34] };
        return FinishRunFixture(workspace, catalog, route, inventory, current, compilation,
            bundle.CreateMetadataPlan(definition.Route.ProfileId, definition.Route.ProfileVersion, current), bytes, new ParityIdentityProcessor());
    }

    private static RunParityFixture FinishRunFixture(TempWorkspace workspace, IcRuleCatalog catalog,
        IcRuleInventoryRoute route, IcRuleInventorySelection inventory, CompiledComposition current,
        IcRuleCompileRequest compilation, MetadataPlanDefinition metadata, Dictionary<string, byte[]> bytes, IExternalProcessor? processor)
    {
        Dictionary<string, string> paths = bytes.ToDictionary(static pair => pair.Key,
            pair => workspace.Write(pair.Key + ".bin", pair.Value), StringComparer.Ordinal);
        Dictionary<string, byte[]> artifacts = paths.ToDictionary(static pair => pair.Value, pair => bytes[pair.Key], StringComparer.Ordinal);
        Dictionary<string, CompiledInputArtifactClass> classes = current.V2Details.InputContract.SpaceBindings.ToDictionary(
            static space => space.AddressSpaceId, space => current.V2Details.InputContract.Slots.Single(slot => slot.SlotId == space.SlotId).ArtifactClass,
            StringComparer.Ordinal);
        InputArtifactBinding[] bindings = [.. compilation.Inputs.Select(input => new InputArtifactBinding(input.BindingId, input.BindingId,
            paths[input.BindingId], Path.GetFileName(paths[input.BindingId]), classes[input.BindingId], acceptedContentStamp: FileStamp.FromBytes(bytes[input.BindingId])))];
        ResolvedMetadataPlan plan = metadata.Resolve(new ResolutionToken("rule-run-parity"));
        MetadataInspectionSnapshot snapshot = FirmwareMetadataInspector.Inspect(new MetadataInspectionRequest(plan, 1,
            bytes.Select(static pair => new FirmwareArtifactPayload(pair.Key, pair.Value))));
        // Only the inspected renderers accept a naming admission; a static name carries none.
        bool inspectedName = current.V2Details.OutputNamingRequirement.RendererKind is
            CompiledOutputNameRendererKind.NormalFlashCodeV1 or CompiledOutputNameRendererKind.TpFirmwareV1;
        AcceptedOutputNamingInspection accepted = new(route.RouteId, current.CompilationFingerprint, plan, snapshot);
        OutputNamingAdmissionIdentity naming = new(route.RouteId, current.CompilationFingerprint, plan.ResolutionToken, 1);
        CompositionRunRequest run = new("rule-run-parity", current, bindings, current.V2Details.OutputNamingRequirement.FileNameTemplate,
            icNumberSelection: current.V2Details.IcNumberInputMode is { } mode ? new IcNumberSelection(mode, ["1"]) : null,
            outputNamingInspection: inspectedName ? accepted : null, outputNamingAdmission: inspectedName ? naming : null);
        RuleRunRequest request = new(new RuleReference.BuiltIn(inventory.Binding, route.IcId,
            inventory.Facts.Where(pair => IcRuleSelector.DeclaredFacts(catalog.Ics[inventory.File].Bindings[inventory.Binding],
                catalog.Rules[catalog.Ics[inventory.File].Bindings[inventory.Binding].RuleId]).Contains(pair.Key))
                .ToImmutableDictionary(static pair => pair.Key, static pair => RunFact(pair.Value), StringComparer.Ordinal)),
            compilation.Inputs.ToImmutableDictionary(static input => input.SlotId, input => paths[input.BindingId], StringComparer.Ordinal),
            [], new RuleOutputTarget.Directory(workspace.PathFor("output")));
        ManualTimeProvider clock = new();
        DateTimeOffset utc = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        utc = utc.AddHours(-clock.LocalTimeZone.GetUtcOffset(utc).TotalHours / 2);
        clock.Advance(utc - DateTimeOffset.UnixEpoch);
        return new RunParityFixture(catalog, request, new IcRuleRuntimeContext(run, compilation, processor, [], inventory.Binding, inventory.Layout), artifacts, clock);
    }

    private static RuleValue RunFact(IcFactValue fact)
    {
        return fact.Kind switch
        {
            YamlScalarKind.Boolean => new RuleValue.Flag(bool.Parse(fact.Text)),
            YamlScalarKind.Integer => new RuleValue.Number(IcRuleSelector.ParseInteger(fact)),
            YamlScalarKind.String => new RuleValue.Text(fact.Text),
            YamlScalarKind.Null => throw new InvalidOperationException("Inventory facts cannot contain null."),
            _ => throw new InvalidOperationException("Undefined inventory scalar kind."),
        };
    }

    private static byte[] ReadRunBytes(string path)
    {
        using FileStream stream = File.OpenRead(path);
        byte[] bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private sealed record RunParityFixture(IcRuleCatalog Catalog, RuleRunRequest Request, IcRuleRuntimeContext Runtime,
        Dictionary<string, byte[]> Artifacts, ManualTimeProvider Clock);

    // This compares orchestration and host protocol facts, not a real Combiner's
    // CRC bytes. Certified external-tool Golden execution remains a switch gate.
    private sealed class ParityIdentityProcessor : IExternalProcessor
    {
        public ValueTask<ExternalProcessorResult> TransformAsync(ExternalProcessorRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(ExternalProcessorResult.Success(request.InputBytes, [], []));
        }
    }
}
