// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compiles IC declarations with the comparison suite's typed host data.</summary>
public sealed partial class IcRuleOutputBytesTests
{
    private static bool RecipeApplies(IcRuleCatalog catalog, IcRuleInventorySelection seed, PreparedProduct product)
    {
        if (product.Composition.V2Details.ExperienceId == ExperienceIds.GeneralMerge)
        {
            return true;
        }
        long capacity = product.Composition.V2Details.Provenance.PhysicalContext.CapacityBytes;
        if (catalog.Ics[seed.File].Layouts[seed.Layout].Size.Length != capacity)
        {
            return false;
        }
        if (catalog.Ics[seed.File].Layouts[seed.Layout].Inputs.Values.Any(input =>
            !input.Required && seed.Facts.ContainsKey(input.Id) && !product.Bytes.ContainsKey(input.Id)))
        {
            return false;
        }
        const string formatFact = "fields.nt51950-partial-family-ab-event-buffer";
        return !seed.Facts.TryGetValue(formatFact, out IcFactValue? format) || format.Text == product.Format;
    }

    private IcCompiledRulePlan CompileCandidate(IcRuleInventoryRoute route, IcRuleInventorySelection seed, PreparedProduct product)
    {
        IcRuleCatalog catalog = products.Catalog;
        ImmutableDictionary<string, IcFactValue>.Builder facts = seed.Facts.ToBuilder();
        foreach ((string space, byte[] bytes) in product.Bytes)
        {
            facts[space] = IcFactValue.String("present");
            facts[space + ".length"] = IcFactValue.Integer(bytes.LongLength);
        }
        if (product.Composition.V2Details.Provenance.Context is IPhysicalCompilationContext physical &&
            physical.TopologySelection is { } topology)
        {
            facts["ic-count"] = IcFactValue.Integer(topology.ChipCount);
        }
        if (product.Composition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: { } bankContext } &&
            bankContext.Banks[0].LocalComposition.V2Details.Provenance.PhysicalContext.TopologySelection is { } localTopology)
        {
            facts["ic-count"] = IcFactValue.Integer(localTopology.ChipCount);
        }
        if (product.Bytes.TryGetValue(CompositionAddressSpaceIds.ReferenceBase, out byte[]? reference) &&
            FirmwareConfigMetadataReader.TryReadBackup(reference, out FirmwareConfigMetadata metadata))
        {
            facts["fields.common-fw-version"] = IcFactValue.String(metadata.CommonFwVersion);
        }
        if (product.Composition.V2Details.Provenance.Context is LogicalOutputV2CompilationContext)
        {
            facts["setting.requested-output-length"] = IcFactValue.String("0x" +
                product.Composition.Plan.OutputInitialization.Capacity.ToString("X", CultureInfo.InvariantCulture));
            facts["setting.requested-fill-byte"] = IcFactValue.Integer(product.Composition.Plan.OutputInitialization.FillByte);
        }
        if (product.Session?.DraftState is AbCtrlRamDraftState draft)
        {
            facts["setting.banks"] = IcFactValue.String(draft.Banks switch
            {
                AbCtrlRamBankSelection.A => "a",
                AbCtrlRamBankSelection.B => "b",
                AbCtrlRamBankSelection.Both => "both",
                _ => throw new InvalidDataException("Unknown admitted bank selection."),
            });
        }
        IcFileResult<IcRuleSelection> selected = IcRuleSelector.Select(catalog, route.IcId, seed.Binding, facts);
        if (selected is IcFileResult<IcRuleSelection>.Failure selectionFailure)
        {
            throw new OutputBytesUnavailableException(NotRunReason.IcSelectionFailed,
                $"{selectionFailure.Error.Code}: {selectionFailure.Error.Subject}");
        }
        IcRuleSelection rule = ((IcFileResult<IcRuleSelection>.Success)selected).Value;
        Assert.Equal(seed.File, rule.Ic.SourcePath);
        IcFileResult<IcCompiledRulePlan> result = product.Composition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: { } bank }
            ? CompileBankCandidate(catalog, rule, product, bank, route.IcId)
            : IcRuleCompiler.Compile(catalog, rule, CompileRequest(catalog, rule, product.Composition, product.Bytes, route.IcId));
        return result is IcFileResult<IcCompiledRulePlan>.Success success ? success.Value
            : throw new OutputBytesUnavailableException(NotRunReason.IcCompileFailed,
                $"{((IcFileResult<IcCompiledRulePlan>.Failure)result).Error.Code}: {((IcFileResult<IcCompiledRulePlan>.Failure)result).Error.Subject}");
    }

    private static IcRuleCompileRequest CompileRequest(IcRuleCatalog catalog, IcRuleSelection rule,
        CompiledComposition existing, Dictionary<string, byte[]> bytes, string icId)
    {
        ImmutableArray<IcResolvedInput> inputs = [.. existing.V2Details.InputContract.SpaceBindings.Select(binding =>
            new IcResolvedInput(binding.AddressSpaceId,
                rule.Contract?.Bindings.FirstOrDefault(declaration => declaration.Definition.SlotId == binding.SlotId)?.SourceInput
                    ?? binding.SlotId, InputLength(existing, binding, bytes)))];
        return new IcRuleCompileRequest(inputs, MappingInputs(existing), ResolveProcessors(catalog, rule, existing, icId));
    }

    // CtrlRAM binds the declared execution prefix even when a recipe supplies a larger file.
    private static long InputLength(CompiledComposition composition, CompiledInputSpaceBinding binding, Dictionary<string, byte[]> bytes)
    {
        return binding.SlotId == "ctrlram-source"
            ? Assert.Single(composition.Plan.AddressSpaces, space => space.AddressSpaceId == binding.AddressSpaceId).Length
            : bytes[binding.AddressSpaceId].LongLength;
    }

    private static ImmutableArray<ExplicitMapping> MappingInputs(CompiledComposition composition)
    {
        HashSet<string> mappingSources = composition.V2Details.InputContract.SpaceBindings
            .Where(static binding => binding.SlotId is "ctrlram-source" or "source")
            .Select(static binding => binding.AddressSpaceId).ToHashSet(StringComparer.Ordinal);
        return [.. composition.Plan.OrderedOperations.Where(operation =>
            (operation.Kind is CompositionOperationKind.CopyRange or CompositionOperationKind.ReplaceRange) &&
            operation.SourceSpaceId is { } source && mappingSources.Contains(source)).Select(static operation =>
                new ExplicitMapping(operation.OperationId, operation.Sequence,
                    operation.Kind == CompositionOperationKind.CopyRange ? ExplicitMappingOperationKind.CopyRange : ExplicitMappingOperationKind.ReplaceRange,
                    operation.SourceSpaceId!, operation.SourceRange!.Value, operation.TargetSpaceId, operation.TargetRange,
                    operation.OverlapPolicy, 1, operation.Reason, provenance: operation.Provenance))];
    }

    private static ImmutableDictionary<string, IcResolvedProcessor> ResolveProcessors(
        IcRuleCatalog catalog, IcRuleSelection rule, CompiledComposition composition, string icId)
    {
        ImmutableDictionary<string, IcResolvedProcessor>.Builder processors =
            ImmutableDictionary.CreateBuilder<string, IcResolvedProcessor>(StringComparer.Ordinal);
        foreach (IcStep step in rule.Plan.Pre.Concat(rule.Plan.Steps).Concat(rule.Plan.Post)
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, rule.Facts, step.Mark)))
        {
            IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[step.Run!]);
            CompositionOperation operation = Assert.Single(composition.Plan.OrderedOperations, operation =>
                operation.Kind == CompositionOperationKind.RunExternalProcessor &&
                operation.ExternalProcessorInvocation!.ProcessorId == declaration.InvocationId);
            ExternalProcessorInvocation invocation = Assert.IsType<ExternalProcessorInvocation>(operation.ExternalProcessorInvocation);
            if (invocation.ProtocolPlan is not { } protocol)
            {
                processors.Add(step.Run!, IcRuleRouteComparisonFixture.ResolveManifestProcessor(declaration, operation.OverlapPolicy));
                continue;
            }
            int count = checked((int)IcRuleSelector.ParseInteger(rule.Facts["ic-count"]));
            LegacyCombinerPostbuildProfile profile = Assert.Single(BuiltInPostbuildProfileCatalog.GetProfiles(icId),
                profile => profile.ProcessorId == invocation.ProcessorId);
            LegacyCombinerPostbuildPlanSelector selector = Assert.Single(profile.PlanSelectors,
                selector => selector.MatchesReportedChipCount(count));
            LegacyCombinerPostbuildCommandPlan command = profile.ResolvePlan(selector, count);
            Assert.Empty(IcRuleRouteComparisonTests.CompareToolCommandFacts(rule.Layout, declaration, command.Commands, profile.ProcessorId));
            V2RuntimeReferenceReplacePostbuildPolicy? placement = IcRuleRouteComparisonFixture.CreatePlacementPolicy(command, count);
            processors.Add(step.Run!, new IcResolvedProcessor(invocation.ProcessorId, invocation.ToolBindingId,
                protocol, operation.OverlapPolicy, placement)
            {
                WriteSections = [.. invocation.AllowedWriteRangeSections],
                Assertions = [.. invocation.OutputAssertions],
            });
        }
        return processors.ToImmutable();
    }

    private static IcFileResult<IcCompiledRulePlan> CompileBankCandidate(IcRuleCatalog catalog, IcRuleSelection rule,
        PreparedProduct product, IReferenceBankCompilationContext bank, string icId)
    {
        int count = bank.Banks[0].LocalComposition.V2Details.Provenance.PhysicalContext.TopologySelection?.ChipCount
            ?? throw new InvalidDataException("Bank-local product has no declared topology.");
        TopologySelection topology = new(count, count == 1 ? "single" : "cascade", TopologySelectionSource.Requested, "baseline-recipe");
        ImmutableArray<IcResolvedInput> inputs = [.. product.Composition.V2Details.InputContract.SpaceBindings
            .Where(binding => !CompositionRunService.IsPrivateBankReference(product.Composition, binding.AddressSpaceId))
            .Select(binding => new IcResolvedInput(binding.AddressSpaceId, binding.SlotId,
                InputLength(product.Composition, binding, product.Bytes)))];
        IcResolvedInput reference = Assert.Single(inputs, static input => input.SlotId == "reference-base");
        ImmutableArray<IcResolvedInput> sources = [.. inputs.Where(static input => input.SlotId == "ctrlram-source")];
        ImmutableDictionary<string, IcResolvedProcessor>.Builder finalizers =
            ImmutableDictionary.CreateBuilder<string, IcResolvedProcessor>(StringComparer.Ordinal);
        foreach (IcBankProcessing processing in rule.Layout.BankProcessing.Where(processing =>
            processing.Finalize is not null && bank.Banks.Any(selected => selected.BankId == processing.Bank)))
        {
            IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[processing.Finalize!]);
            finalizers.Add(declaration.Id, IcRuleRouteComparisonFixture.ResolveManifestProcessor(declaration));
        }
        List<IcBankReplaceRequest> banks = [];
        foreach (CompiledReferenceBank selected in bank.Banks)
        {
            IcRuleSelection local = IcRuleCompiler.SelectBankLocal(catalog, rule, selected.BankId, topology);
            IcResolvedProcessor processor = Assert.Single(ResolveProcessors(catalog, local, selected.LocalComposition, icId)).Value;
            banks.Add(new IcBankReplaceRequest(selected.BankId, MappingInputs(selected.LocalComposition), sources, processor));
        }
        IcBankReplaceCompileRequest request = new(new IcRuleCompileRequest(inputs, [], finalizers.ToImmutable()),
            new FirmwareArtifactPayload(reference.BindingId, product.Bytes[reference.BindingId]), reference, topology, [.. banks]);
        return IcRuleCompiler.Compile(catalog, rule, request);
    }
}
