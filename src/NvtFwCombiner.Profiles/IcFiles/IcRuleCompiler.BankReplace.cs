// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    internal static IcFileResult<IcCompiledRulePlan> Compile(
        IcRuleCatalog catalog, IcRuleSelection selection, IcBankReplaceCompileRequest request)
    {
        return Capture(selection, () =>
        {
            SourceEnvelopeExtent? envelope = IcSourceContracts.ResolveEnvelope(selection, request.BaseRequest);
            AdmitBankReplaceRequest(selection, request);
            IcBankProcessing processing = AdmitBankReplaceSteps(selection);
            Dictionary<string, IcRegion> views = BankReplaceViews(selection, request.Reference);
            AdmitBankViews(selection, views);
            IcExternalInvocation? finalizer = selection.Layout.BankFinalization == BankReferenceFinalizationKind.RunAbHeaderProcessor
                ? AdmitPartialBankFinalizerDeclaration(catalog, selection, processing, views["b-bank"].Range.Start) : null;
            ImmutableArray<(bool Restore, ByteRange LocalRange)> rebases = [];
            ImmutableArray<(BankReferencePlanBinding Binding, IcCompiledBankLocal Local)>.Builder locals =
                ImmutableArray.CreateBuilder<(BankReferencePlanBinding, IcCompiledBankLocal)>(request.Banks.Length);
            ImmutableDictionary<string, ImmutableArray<CompiledValidationRequirement>>.Builder validations =
                ImmutableDictionary.CreateBuilder<string, ImmutableArray<CompiledValidationRequirement>>(StringComparer.Ordinal);
            IcRuleSelection? parent = null;
            foreach (IcBankReplaceRequest bank in request.Banks.OrderBy(static bank => bank.BankInstanceId, StringComparer.Ordinal))
            {
                IcRegion view = views[bank.BankInstanceId];
                IcRuleSelection local = bank.PreparedLocal?.Selection ?? SelectBankLocal(catalog, selection, bank.BankInstanceId, request.Topology);
                long capacity = local.Layout.Size.Length!.Value;
                FirmwareArtifactPayload slice = BankReferenceAdmission.CaptureBankReference(
                    request.Reference, view.Range, capacity, $"ab-replace/{bank.BankInstanceId}/reference");
                if (parent is not null && (parent.Binding.Id != local.Binding.Id || parent.Layout.Id != local.Layout.Id || parent.Plan.Id != local.Plan.Id))
                {
                    throw selection.Error(IcFileErrorCode.InvalidField, "bank-local-parents-differ");
                }

                IcCompiledBankLocal result = bank.PreparedLocal ?? Value(CompileBankLocal(catalog, selection, local, request, bank, capacity));
                IcCompiledRulePlan compiled = result.Compiled;
                if (parent is null)
                {
                    // The outer reference and local layout are shared by both selected banks.
                    parent = local;
                    rebases = ValidateBankReplaceReference(selection, local, processing, request.Reference,
                        request.Topology.ChipCount, views, out _);
                }
                BankReferenceAdmission.ValidateLocalBankPlan(compiled.Plan, capacity);
                validations.Add(bank.BankInstanceId, compiled.Validations);
                BankReferencePlanBinding binding = new(bank.BankInstanceId, $"ab-replace/{bank.BankInstanceId}/work",
                    new ByteRange(view.Range.Start, capacity), slice, compiled.Plan);
                locals.Add((binding, result));
            }

            List<BankReferencePlanBinding> banks = [.. locals.Select(static item => item.Binding)];
            CompositionPlan plan = AssembleRuleBankReplace(selection, request, banks, views["b-bank"].Range.Start, rebases, finalizer);
            return new IcCompiledRulePlan(plan, selection.Naming)
            {
                BankLocals = locals.MoveToImmutable(),
                BankValidations = validations.ToImmutable(),
                CapturedReferences = [request.Reference, .. banks.Select(static bank => bank.Reference)],
                SourceEnvelope = envelope,
            };
        });
    }

    internal static IcFileResult<IcCompiledBankLocal> CompileBankLocal(IcRuleCatalog catalog, IcRuleSelection outer,
        IcRuleSelection local, IcBankReplaceCompileRequest request, IcBankReplaceRequest bank, long capacity)
    {
        IcRuleCompileRequest localRequest = CreateBankLocalRequest(outer, local, request, bank, capacity);
        IcFileResult<IcCompiledRulePlan> result = Compile(catalog, local, localRequest);
        return result is IcFileResult<IcCompiledRulePlan>.Failure failure
            ? new IcFileResult<IcCompiledBankLocal>.Failure(failure.Error)
            : new IcFileResult<IcCompiledBankLocal>.Success(new IcCompiledBankLocal(local, localRequest, Value(result)));
    }

    private static void AdmitBankReplaceRequest(IcRuleSelection selection, IcBankReplaceCompileRequest request)
    {
        if (request.BaseRequest.FirmwareVersionEdit is not null)
        {
            throw selection.Error(IcFileErrorCode.InvalidCompilation, FirmwareVersionLowering.RuntimeReferenceFirmwareVersionEditInvalid);
        }

        if (!selection.Plan.Traits.IsCtrlRam || selection.Plan.Initial.Kind != IcInitialKind.Clone ||
            selection.Plan.Initial.Input != CompositionAddressSpaceIds.ReferenceBase || selection.Layout.BankProcessing.IsEmpty ||
            !selection.Plan.UserMappings.IsEmpty ||
            selection.Plan.Initial.Length != new IcExtent(null, "output", null) ||
            selection.Plan.Initial.Root is not null || selection.Plan.Initial.SizeWithoutSource is not null)
        {
            throw selection.Error(IcFileErrorCode.UnsupportedPlan, "typed AB Replace only");
        }

        IcResolvedInput[] references = [.. request.BaseRequest.Inputs.Where(static input => input.SlotId == CompositionAddressSpaceIds.ReferenceBase)];
        if (references is not [IcResolvedInput binding] || binding != request.ReferenceBinding ||
            binding.BindingId != request.Reference.ArtifactId || binding.Length != request.Reference.LengthBytes ||
            (binding.Length != selection.Layout.Size.Length &&
             (selection.Layout.SourceEnvelope is null || binding.Length < selection.Layout.Size.Length!.Value)))
        {
            throw selection.Error(IcFileErrorCode.InvalidField, "captured reference-base binding/length");
        }

        if (!request.BaseRequest.Mappings.IsEmpty || request.Banks.Length is < 1 or > 2 ||
            request.Topology.Source != TopologySelectionSource.Requested ||
            !selection.Facts.TryGetValue("ic-count", out IcFactValue? count) ||
            IcRuleSelector.ParseInteger(count) != request.Topology.ChipCount)
        {
            throw selection.Error(IcFileErrorCode.InvalidField, "bank requests/topology");
        }

        string? duplicate = request.Banks.GroupBy(static bank => bank.BankInstanceId, StringComparer.Ordinal)
            .FirstOrDefault(static group => group.Count() > 1)?.Key;
        if (duplicate is not null)
        {
            throw selection.Error(IcFileErrorCode.DuplicateId, duplicate);
        }

        IcBankReplaceRequest? unknown = request.Banks.FirstOrDefault(static bank => bank.BankInstanceId is not ("a-bank" or "b-bank"));
        if (unknown is not null)
        {
            throw selection.Error(IcFileErrorCode.DanglingReference, unknown.BankInstanceId);
        }

        AdmitBankReplaceSources(selection, request);

        if (request.BaseRequest.Processors.Keys.Any(key => !selection.Layout.BankProcessing.Any(bank => bank.Finalize == key)))
        {
            throw selection.Error(IcFileErrorCode.DanglingReference, "unreferenced bank processor resolution");
        }

        string[] expected = selection.Facts.TryGetValue("setting.banks", out IcFactValue? selected) ? selected.Text switch
        {
            "a" => ["a-bank"],
            "b" => ["b-bank"],
            "both" => ["a-bank", "b-bank"],
            _ => throw selection.Error(IcFileErrorCode.InvalidField, "setting.banks"),
        } : throw selection.Error(IcFileErrorCode.MissingFact, "setting.banks");
        if (!expected.SequenceEqual(request.Banks.Select(static bank => bank.BankInstanceId).Order(StringComparer.Ordinal)))
        {
            throw selection.Error(IcFileErrorCode.InvalidField, "selected-bank instances");
        }
    }

    private static void AdmitBankReplaceSources(IcRuleSelection selection, IcBankReplaceCompileRequest request)
    {
        // Extend the existing bank request owner; local Compilation retains
        // per-source geometry, envelope and mapping-policy admission.
        IcResolvedInput[]? sharedSources = null;
        foreach (IcBankReplaceRequest bank in request.Banks)
        {
            if (bank.TpSources.IsDefaultOrEmpty)
            {
                throw selection.Error(IcFileErrorCode.InvalidField, "bank-local sources required");
            }

            IcResolvedInput[] sources = [.. bank.TpSources.OrderBy(static source => source.BindingId, StringComparer.Ordinal)];
            if (sources.Any(source => source.SlotId != "ctrlram-source" ||
                    !request.BaseRequest.Inputs.Contains(source)) ||
                bank.Mappings.IsEmpty || bank.Mappings.Any(mapping => !sources.Any(source => source.BindingId == mapping.SourceBindingId)) ||
                sources.Any(source => !bank.Mappings.Any(mapping => mapping.SourceBindingId == source.BindingId)))
            {
                throw selection.Error(IcFileErrorCode.InvalidField, "bank-local source/mapping bindings");
            }

            AdmitBankSourceBindings(selection, request.ReferenceBinding, bank);
            if (sharedSources is not null && !sources.SequenceEqual(sharedSources))
            {
                throw selection.Error(IcFileErrorCode.InvalidField, "selected banks must share source bindings");
            }

            sharedSources = sources;
        }

        IcResolvedInput[] expected = [request.ReferenceBinding, .. request.Banks[0].TpSources];
        if (!request.BaseRequest.Inputs.OrderBy(static input => input.BindingId, StringComparer.Ordinal)
            .SequenceEqual(expected.OrderBy(static input => input.BindingId, StringComparer.Ordinal)))
        {
            throw selection.Error(IcFileErrorCode.InvalidField, "reference plus exact source bindings required");
        }
    }

    private static Dictionary<string, IcRegion> BankReplaceViews(IcRuleSelection selection, FirmwareArtifactPayload reference)
    {
        Dictionary<string, IcRegion> views = new(StringComparer.Ordinal);
        foreach (IcBank bank in selection.Layout.Banks)
        {
            if (!views.TryAdd(bank.Id, selection.Layout.Regions.TryGetValue(bank.Id, out IcRegion? region) ? region
                : throw selection.Error(IcFileErrorCode.DanglingReference, bank.Id)))
            {
                throw selection.Error(IcFileErrorCode.DuplicateId, bank.Id);
            }

            if (region.Origin != "map" || region.Parent is null || region.Range.Start != bank.Start ||
                region.Range.EndExclusive > reference.LengthBytes)
            {
                throw selection.Error(IcFileErrorCode.RegionOutsideLayout, bank.Id);
            }
        }

        return views.Count != 2 || !views.TryGetValue("a-bank", out IcRegion? a) || !views.TryGetValue("b-bank", out IcRegion? b) ||
            a.Range.Start != 0 || b.Range.Start != a.Range.Length || b.Range.Length != a.Range.Length ||
            b.Range.EndExclusive != selection.Layout.Size.Length
            ? throw selection.Error(IcFileErrorCode.InvalidField, "contiguous equal-sized AB bank facets")
            : views;
    }

    internal static IcRuleSelection SelectBankLocal(
        IcRuleCatalog catalog, IcRuleSelection selection, string bankId, TopologySelection topology)
    {
        IcBankProcessing[] links = [.. selection.Layout.BankProcessing.Where(item => item.Bank == bankId)];
        if (links is not [IcBankProcessing link] || !selection.Ic.Bindings.TryGetValue(link.RuleId, out IcRuleBinding? binding))
        {
            throw selection.Error(IcFileErrorCode.MissingFact, "unique bank-local rule: " + bankId);
        }

        if (selection.Binding.IcRefs is not [string member] || !binding.IcRefs.Contains(member, StringComparer.Ordinal))
        {
            throw selection.Error(IcFileErrorCode.InvalidField, "same-IC bank-local parent");
        }

        if (!catalog.Rules.TryGetValue(binding.RuleId, out IcRule? rule) ||
            !rule.IcRefs.Contains(member, StringComparer.Ordinal) || binding.Plans.IsEmpty || binding.Variants.IsEmpty ||
            binding.Plans.Any(link => !selection.Ic.Layouts.ContainsKey(link.LayoutId) ||
                !rule.Plans.ContainsKey(link.PlanId) || !rule.Naming.ContainsKey(link.NamingId)))
        {
            throw selection.Error(IcFileErrorCode.MissingFact, "bank-local rule/plan/layout/naming declaration");
        }

        if (binding.Variants.Length != 1 || binding.Plans.GroupBy(static link => link.LayoutId, StringComparer.Ordinal)
            .Any(static group => group.Count() != 1))
        {
            throw selection.Error(IcFileErrorCode.AmbiguousVariant, "bank-local rule binding");
        }

        // check_banks proves every published local layout has the same prefix capacity.
        long length = selection.Ic.Layouts[binding.Plans[0].LayoutId].Size.Length!.Value;
        IcRuleSelection local = Value(IcRuleSelector.Select(catalog, member, link.RuleId, selection.Facts
            .SetItem("reference-base.length", IcFactValue.Integer(length))
            .SetItem("ic-count", IcFactValue.Integer(topology.ChipCount))));
        return local.Ic != selection.Ic || !local.Plan.Traits.IsCtrlRam ||
            !local.Layout.Banks.IsEmpty || !local.Layout.BankProcessing.IsEmpty ||
            local.Plan.Initial.Kind != IcInitialKind.Clone || local.Plan.Initial.Input != CompositionAddressSpaceIds.ReferenceBase
            ? throw selection.Error(IcFileErrorCode.UnsupportedPlan, "bank-local Replace parent")
            : local;
    }

    internal static IcRuleCompileRequest CreateBankLocalRequest(IcRuleSelection outer,
        IcRuleSelection local, IcBankReplaceCompileRequest request, IcBankReplaceRequest bank, long capacity)
    {
        IcStep[] processors = [.. local.ActiveIntegritySteps];
        return processors is not [IcStep { Run: { } run }] ||
            bank.Mappings.Any(mapping => mapping.TargetSpaceId != CompositionAddressSpaceIds.OutputImage ||
                mapping.TargetRange.EndExclusive > capacity)
            ? throw outer.Error(IcFileErrorCode.InvalidField, "bank-local source/mapping boundary")
            : new IcRuleCompileRequest(
                [request.ReferenceBinding with { Length = capacity }, .. bank.TpSources], bank.Mappings,
                ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(run, bank.Processor))
            {
                PreparedReference = bank.PreparedReference,
                FirmwareVersionEdit = bank.FirmwareVersionEdit,
                FirmwareVersionEditEnabled = bank.FirmwareVersionEditEnabled,
                FirmwareVersionMap = bank.FirmwareVersionMap,
            };
    }

    private static CompositionPlan AssembleRuleBankReplace(IcRuleSelection selection,
        IcBankReplaceCompileRequest request, List<BankReferencePlanBinding> banks, long delta,
        ImmutableArray<(bool Restore, ByteRange LocalRange)> rebases, IcExternalInvocation? declaration)
    {
        long capacity = banks[0].Reference.LengthBytes;
        ScalarTransform transform = BankDeltaTransform(selection, ScalarTransformWidth.FourBytes, ScalarTransformByteOrder.LittleEndian,
            ScalarTransformAddendSource.RegionInstanceDelta(InstanceId("a-bank"), InstanceId("b-bank")), delta);
        CompositionOperation[] relocation = [.. rebases.Select((item, index) => CompositionOperation.TransformScalar(
            $"bank-address-{index}", index, CompositionAddressSpaceIds.TpBWork, item.LocalRange, CompositionAddressSpaceIds.TpBWork, item.LocalRange,
            transform, OverlapPolicy.ReplaceExisting, "Declared IC bank-local address rebase."))];
        if (declaration is null)
        {
            return BankReferenceAdmission.AssembleBankReferencePlan(request.Reference, banks, capacity, delta, relocation);
        }

        if (!banks.Any(static bank => bank.BankInstanceId == "b-bank"))
        {
            // The shared assembly never appends a finalizer for A-only. No command is synthesized.
            return BankReferenceAdmission.AssembleBankReferencePlan(request.Reference, banks, capacity, delta, [], partialSliceTrace: true);
        }

        if (!request.BaseRequest.Processors.TryGetValue(declaration.Id, out IcResolvedProcessor? processor))
        {
            throw selection.Error(IcFileErrorCode.MissingFact, "resolved typed AB finalizer");
        }

        AdmitResolvedProcessor(selection, declaration, processor);
        IcAddressedRange stage = AdmitRuleBankFinalizer(selection, declaration);
        ExternalProcessorInvocation resolved = new(processor.ProcessorId, processor.ToolBindingId,
            declaration.MayRead.Select(endpoint => IcRuleRanges.Resolve(selection.Layout, endpoint).Range),
            declaration.MayWrite.Select(endpoint => IcRuleRanges.Resolve(selection.Layout, endpoint).Range),
            allowedWriteRangeSections: processor.WriteSections,
            stagedArtifactBindings: declaration.Artifacts.Select(artifact => new ExternalProcessorStagedArtifactBinding(
                artifact.Id, artifact.From.Space, IcRuleRanges.Resolve(selection.Layout, artifact.From).Range)),
            outputAssertions: processor.Assertions, protocolPlan: processor.Protocol);
        CompositionOperation finalizer = CompositionOperation.RunExternalProcessor(declaration.Id, 0, stage.Space, stage.Range,
            resolved, OverlapPolicy.ReplaceExisting, "Declared IC AB finalization.");
        BankReferenceAdmission.ValidatePartialBankFinalizer(finalizer, delta, selection.Layout.Size.Length!.Value);
        // Reference admission identified exactly one DIFF address to restore.
        CompositionOperation diff = relocation.Where((_, index) => rebases[index].Restore).First();
        return BankReferenceAdmission.AssemblePartialBankReferencePlan(request.Reference, banks, capacity, delta, diff,
            finalizer, [.. rebases.Where(static item => !item.Restore).Select(static item => item.LocalRange)]);

        string InstanceId(string bankId)
        {
            return selection.Layout.Banks.First(bank => bank.Id == bankId).InstanceId;
        }
    }

    private static IcAddressedRange AdmitRuleBankFinalizer(IcRuleSelection selection, IcExternalInvocation declaration)
    {
        IcAddressedRange stage = IcRuleRanges.Resolve(selection.Layout, declaration.Stage);
        IcAddressedRange[] reads = [.. declaration.MayRead.Select(endpoint => IcRuleRanges.Resolve(selection.Layout, endpoint))];
        IcAddressedRange[] writes = [.. declaration.MayWrite.Select(endpoint => IcRuleRanges.Resolve(selection.Layout, endpoint))];
        if (!declaration.Pre.IsEmpty || declaration.Placement is not null || stage.Space != "ab-combiner-work" ||
            stage.Range != new ByteRange(0, selection.Layout.Size.Length!.Value) || writes.Length != 3 ||
            selection.Plan.Post.Length != writes.Length || reads.Any(read => read.Space != stage.Space || !stage.Range.Contains(read.Range)) ||
            declaration.Artifacts.Length != selection.Layout.Banks.Length)
        {
            throw selection.Error(IcFileErrorCode.UnsupportedPlan, "partial AB finalizer staging/write contract");
        }

        foreach (IcBank bank in selection.Layout.Banks)
        {
            IcToolArtifact[] artifacts = [.. declaration.Artifacts.Where(artifact => artifact.Id == bank.Id)];
            if (artifacts is not [IcToolArtifact artifact] ||
                IcRuleRanges.Resolve(selection.Layout, artifact.From) != new IcAddressedRange(
                    CompositionAddressSpaceIds.OutputImage, selection.Layout.Regions[bank.Id].Range))
            {
                throw selection.Error(IcFileErrorCode.InvalidField, "partial AB finalizer bank artifact: " + bank.Id);
            }
        }

        for (int index = 0; index < writes.Length; index++)
        {
            IcStep step = selection.Plan.Post[index];
            if (step.Kind != IcStepKind.Copy || step.From is null || step.To is null ||
                step.Overlap != OverlapPolicy.ReplaceExisting || !IcRuleSelector.Matches(step.When, selection.Facts, step.Mark))
            {
                throw selection.Error(IcFileErrorCode.UnsupportedPlan, "partial AB finalizer publication");
            }

            IcAddressedRange source = IcRuleRanges.Resolve(selection.Layout, step.From);
            IcAddressedRange target = IcRuleRanges.Resolve(selection.Layout, step.To);
            if (writes[index].Space != stage.Space || source != writes[index] ||
                target.Space != CompositionAddressSpaceIds.OutputImage || target.Range != source.Range)
            {
                throw selection.Error(IcFileErrorCode.InvalidField, "partial AB finalizer write range");
            }
        }
        return stage;
    }

    private static void AdmitBankSourceBindings(IcRuleSelection selection, IcResolvedInput reference, IcBankReplaceRequest bank)
    {
        V2RuntimeReferenceReplaceCompileRequest replace = new(
            [reference.ToMappingBinding(),
             .. bank.TpSources.Select(static source => source.ToMappingBinding())],
            bank.Mappings);
        List<CompositionIssue> issues = [];
        _ = RuntimeReferenceMappingAdmission.ValidateRuntimeReferenceReplaceBindings(
            CompositionAddressSpaceIds.ReferenceBase, "ctrlram-source", CompositionAddressSpaceIds.OutputImage, replace, issues);
        if (issues.Count != 0)
        {
            throw CompilationError(selection, issues);
        }
    }

    private static IcExternalInvocation AdmitPartialBankFinalizerDeclaration(
        IcRuleCatalog catalog, IcRuleSelection selection, IcBankProcessing b, long delta)
    {
        if (b.Finalize is not { } finalize || !catalog.Invocations.TryGetValue(finalize, out IcInvocation? invocation) ||
            invocation is not IcExternalInvocation declaration)
        {
            throw selection.Error(IcFileErrorCode.MissingFact, "declared typed AB finalizer");
        }
        AdmitManifestGeometry(selection, declaration, delta);
        IcAddressedRange stage = IcRuleRanges.Resolve(selection.Layout, declaration.Stage);
        BankReferenceAdmission.ValidatePartialBankFinalizer(declaration.ToolId + "-" + declaration.Tool.Version,
            declaration.InvocationId, stage.Range,
            declaration.MayWrite.Select(endpoint => IcRuleRanges.Resolve(selection.Layout, endpoint).Range),
            declaration.Artifacts.Select(artifact => (artifact.Id, IcRuleRanges.Resolve(selection.Layout, artifact.From).Range)),
            delta, selection.Layout.Size.Length!.Value);

        return declaration;
    }

    private static void AdmitBankLayout(IcRuleSelection selection)
    {
        if (!selection.Plan.Traits.IsMapBound && !selection.Plan.Traits.IsCtrlRam)
        {
            throw selection.Error(IcFileErrorCode.UnsupportedPlan, selection.Plan.Kind);
        }

        if (!selection.Layout.BankProcessing.IsEmpty)
        {
            // The V2 bank owner needs captured reference bytes and exact trusted
            // parent definitions. A lengths-only request cannot discharge that
            // admission, and an empty Replace plan must never imply success.
            throw selection.Error(IcFileErrorCode.MissingFact,
                "bank-processing: verified reference bytes and trusted bank-local compilation are required");
        }

        if (selection.Layout.Banks.IsEmpty)
        {
            RequireRegions(selection, selection.Layout.RegionIssues);
            return;
        }

        if (!selection.Plan.Traits.IsAb || selection.Plan.Initial.Kind != IcInitialKind.Blank)
        {
            throw selection.Error(IcFileErrorCode.UnsupportedPlan, "bank-processing");
        }

        IcLayout layout = selection.Layout;
        Dictionary<string, IcRegion> views = new(StringComparer.Ordinal);
        foreach (IcBank bank in layout.Banks)
        {
            if (!layout.Regions.TryGetValue(bank.Id, out IcRegion? region) || region.Origin != "map" ||
                region.Range.Start != bank.Start || region.Parent is null || !views.TryAdd(bank.Id, region))
            {
                throw selection.Error(IcFileErrorCode.InvalidField, bank.Id);
            }
        }

        AdmitBankViews(selection, views);
    }

    private static void AdmitBankViews(IcRuleSelection selection, Dictionary<string, IcRegion> views)
    {
        IcLayout layout = selection.Layout;
        IcRegion first = views.Values.First();
        if (!layout.Regions.TryGetValue(first.Parent!, out IcRegion? root) ||
            views.Values.Any(view => view.Parent != root.Id || view.Space != root.Space))
        {
            throw selection.Error(IcFileErrorCode.InvalidField, "banks");
        }

        long capacity = layout.Size.Length ?? throw selection.Error(IcFileErrorCode.MissingFact, "bank-layout-size");
        // Facets explain partition diagnostics only. Preserve every original
        // parent, cycle and capacity invariant before lifting their children.
        ImmutableArray<IcFileError> declaredIssues = RegionChecks.Check(layout.Id, capacity,
            [.. layout.Regions.Values.Where(static region => region.Origin == "map")
                .Select(static region => new ResolvedRegion(region.Id, region.Range, region.Parent, region.Mark))]);
        RequireRegions(selection, [.. declaredIssues.Where(static issue => issue.Code is not
            (IcFileErrorCode.RegionPartitionDiscontinuity or IcFileErrorCode.RegionPartitionIncomplete))]);

        // IcLayout retains the named views. Only the physical projection enters
        // FirmwareRegionGraph: remove each facet and lift its children to the
        // facet's declared parent. No source range or Domain rule is changed.
        ResolvedRegion[] physical = [.. layout.Regions.Values
            .Where(region => region.Origin == "map" && !views.ContainsKey(region.Id))
            .Select(region => new ResolvedRegion(region.Id, region.Range,
                region.Parent is { } parent && views.TryGetValue(parent, out IcRegion? view)
                    ? view.Parent : region.Parent, region.Mark))];
        RequireRegions(selection, RegionChecks.Check(layout.Id, capacity, physical));

        ResolvedRegion[] children = [.. physical.Where(region => region.ParentId == root.Id)];
        foreach (IcRegion view in views.Values)
        {
            // Validate each view's physical coverage in bank-local coordinates
            // through the same partition owner, including a one-byte overrun.
            ResolvedRegion[] parts = [.. children.Where(region => region.Range.Overlaps(view.Range))
                .Select(region => new ResolvedRegion(region.Id,
                    new ByteRange(checked(region.Range.Start - view.Range.Start), region.Range.Length), null, region.Mark))];
            RequireRegions(selection, RegionChecks.Check(view.Id, view.Range.Length, parts));
        }

        ResolvedRegion[] bankPartition = [.. views.Values.Select(view => new ResolvedRegion(view.Id,
                new ByteRange(checked(view.Range.Start - root.Range.Start), view.Range.Length), null, view.Mark))];
        RequireRegions(selection, RegionChecks.Check(root.Id, root.Range.Length, bankPartition));
    }

    private static void RequireRegions(IcRuleSelection selection, ImmutableArray<IcFileError> issues)
    {
        if (!issues.IsEmpty)
        {
            throw new IcBindingException(issues[0] with { RelatedSubject = selection.Layout.Id });
        }
    }
}
