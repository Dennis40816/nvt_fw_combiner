// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compiles each inventory selection with the IC compiler alone and the declared input geometry.</summary>
public sealed partial class SupportMatrixChecksReportTests
{
    private CompositionPlan CompilePlan(CapabilityRouteIdentity identity, IcRuleInventoryRoute route, IcRuleInventorySelection inventory)
    {
        IcRuleCatalog catalog = products.Catalog;
        IcRuleSelection rule = IcDocument.Value(IcRuleSelector.Select(catalog, route.IcId, inventory.Binding, inventory.Facts));
        if (route.Workflow.StartsWith("ctrlram-replace", StringComparison.Ordinal))
        {
            return rule.Layout.Banks.IsEmpty ? CompileCtrlRam(catalog, identity, rule) : CompileBanks(catalog, identity, rule);
        }

        long length = rule.Layout.Size.Length ?? 0;
        IcRuleCompileRequest request = route.Workflow switch
        {
            ExperienceIds.GeneralMerge => new([new IcResolvedInput("source-1", "source", 2)],
                [IcRuleRouteComparisonTests.GeneralMapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2))], []),
            _ when identity.IcId == "NT51951" && identity.WorkflowId == ExperienceIds.StandardMerge && rule.Facts.ContainsKey("ldc-input") =>
                new([new IcResolvedInput("dp-input", "dp-input", length), new IcResolvedInput("tp-input", "tp-input", 0x37000),
                    new IcResolvedInput("ldc-input", "ldc-input", length == 0x40000 ? 0x5D000 : 0x5E000)], [], []),
            _ => DeclaredSizes(rule, IcRuleRouteComparisonTests.AbEnvelopeRequest(catalog, rule, checked((int)length))),
        };
        if (identity.WorkflowId == ExperienceIds.AbMerge && rule.Facts.ContainsKey("ldc-input"))
        {
            request = request with { Inputs = [.. request.Inputs.Select(static input => input.SlotId == "ldc-input" ? input with { Length = 0xE1000 } : input)] };
        }
        return IcDocument.Value(IcRuleCompiler.Compile(catalog, rule, request)).Plan;
    }

    // A declared single size outranks the minimum length, as in the static publication request.
    private static IcRuleCompileRequest DeclaredSizes(IcRuleSelection rule, IcRuleCompileRequest request)
    {
        return request with { Inputs = [.. request.Inputs.Select(input => rule.Layout.Inputs[input.SlotId].Sizes is [long exact] ? input with { Length = exact } : input)] };
    }

    private static CompositionPlan CompileCtrlRam(IcRuleCatalog catalog, CapabilityRouteIdentity identity, IcRuleSelection rule)
    {
        int count = checked((int)IcRuleSelector.ParseInteger(rule.Facts["ic-count"]));
        (IcResolvedProcessor processor, _, IcStep step) = ResolveProcessor(catalog, identity, rule, count);
        ExplicitMapping mapping = new("route-comparison-ctrlram", 1, ExplicitMappingOperationKind.ReplaceRange,
            "ctrlram-source-1", new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage,
            new ByteRange(FirstMappingRegion(rule).Range.Start, 2), OverlapPolicy.Reject, 1, "Synthetic route comparison mapping");
        IcRuleCompileRequest request = new(
            [new IcResolvedInput("reference-base", "reference-base", IcRuleSelector.ParseInteger(rule.Facts["reference-base.length"])),
             new IcResolvedInput("ctrlram-source-1", "ctrlram-source", 2)], [mapping],
            ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(step.Run!, processor));
        return IcDocument.Value(IcRuleCompiler.Compile(catalog, rule, request)).Plan;
    }

    private static CompositionPlan CompileBanks(IcRuleCatalog catalog, CapabilityRouteIdentity identity, IcRuleSelection rule)
    {
        int count = checked((int)IcRuleSelector.ParseInteger(rule.Facts["ic-count"]));
        byte[] bytes = CanonicalFormalRouteRuntimeFixtureCatalog.ReadCtrlRamCanonicalBase(identity, count).Bytes;
        IcBankReplaceCompileRequest request = PrepareBanks(catalog, identity, rule, bytes);
        return IcDocument.Value(IcRuleCompiler.Compile(catalog, rule, request)).Plan;
    }

    private static IcBankReplaceCompileRequest PrepareBanks(
        IcRuleCatalog catalog, CapabilityRouteIdentity identity, IcRuleSelection rule, byte[] bytes)
    {
        int count = checked((int)IcRuleSelector.ParseInteger(rule.Facts["ic-count"]));
        TopologySelection topology = new(count, count == 1 ? "single" : "cascade", TopologySelectionSource.Requested, "ic-count");
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(catalog, rule, "a-bank", topology);
        (IcResolvedProcessor processor, LegacyCombinerPostbuildCommandPlan command, _) = ResolveProcessor(catalog, identity, local, count);
        ByteRange target = new(FirstMappingRegion(local).Range.Start, 2);
        ExplicitMapping mapping = new("bank-compare", 1, ExplicitMappingOperationKind.ReplaceRange, "bank-source",
            new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage, target, OverlapPolicy.Reject, 1, "Synthetic bank comparison.");
        long sourceLength = mapping.SourceRange.Length;
        string? version = local.Facts.GetValueOrDefault("fields.common-fw-version")?.Text;
        if (!BuiltInTpFlashMapCatalog.TrySelect(identity.IcId, version, out TpFlashMapProfile? map, out string? issue))
        {
            throw new InvalidDataException(issue ?? "No exact product TP map for bank mapping.");
        }
        // A physical source feeds the range when the product map declares one; otherwise the synthetic binding stays.
        if (BuiltInTpFlashMapCatalog.GetPostbuildCtrlRamSourcesOf(map, command)
            .FirstOrDefault(source => source.Blocks.Any(block => block.FirmwareRange.Contains(target))) is { } source)
        {
            LegacyCombinerBlockArgument block = source.Blocks.First(block => block.FirmwareRange.Contains(target));
            mapping = new(mapping.MappingId, mapping.Sequence, mapping.OperationKind, DynamicCtrlRamReplacementIds.Create(source.SourceId),
                new ByteRange(checked(block.SourceOffset + target.Start - block.FirmwareRange.Start), mapping.SourceRange.Length),
                mapping.TargetSpaceId, target, mapping.OverlapPolicy, mapping.Alignment, mapping.Reason);
            sourceLength = source.RequiredLength;
        }

        IcResolvedInput reference = new("reference-base", "reference-base", bytes.Length);
        ImmutableArray<IcResolvedInput> sources = [new(mapping.SourceBindingId, "ctrlram-source", sourceLength)];
        string[] banks = rule.Facts["setting.banks"].Text switch
        {
            "a" => ["a-bank"],
            "b" => ["b-bank"],
            "both" => ["a-bank", "b-bank"],
            _ => throw new InvalidDataException("Unknown bank selection."),
        };
        ImmutableDictionary<string, IcResolvedProcessor>.Builder finalizers = ImmutableDictionary.CreateBuilder<string, IcResolvedProcessor>(StringComparer.Ordinal);
        foreach (IcBankProcessing bank in rule.Layout.BankProcessing.Where(bank => banks.Contains(bank.Bank, StringComparer.Ordinal) && bank.Finalize is not null))
        {
            IcExternalInvocation finalizer = (IcExternalInvocation)catalog.Invocations[bank.Finalize!];
            finalizers.Add(finalizer.Id, IcRuleRouteComparisonFixture.ResolveManifestProcessor(finalizer));
        }
        return new IcBankReplaceCompileRequest(new IcRuleCompileRequest([reference, .. sources], [], finalizers.ToImmutable()),
            new FirmwareArtifactPayload(reference.BindingId, bytes), reference, topology,
            [.. banks.Select(bank => new IcBankReplaceRequest(bank, [mapping], sources, processor))]);
    }

    // The host supplies the closed postbuild command, placement and write sections of the one declared processor.
    private static (IcResolvedProcessor Processor, LegacyCombinerPostbuildCommandPlan Command, IcStep Step) ResolveProcessor(
        IcRuleCatalog catalog, CapabilityRouteIdentity identity, IcRuleSelection selection, int count)
    {
        IcStep step = selection.ActiveIntegritySteps.Single();
        IcExternalInvocation declaration = (IcExternalInvocation)catalog.Invocations[step.Run!];
        LegacyCombinerPostbuildProfile profile = BuiltInPostbuildProfileCatalog.GetProfiles(identity.IcId)
            .Single(candidate => candidate.ProcessorId == declaration.InvocationId);
        LegacyCombinerPostbuildCommandPlan command = profile.ResolvePlan(
            profile.PlanSelectors.Single(selector => selector.MatchesReportedChipCount(count)), count);
        ByteRange[] staged = [.. LegacyCombinerPostbuildPlanCompiler.GetStagedFileBlocks(command).Select(static block => block.FirmwareRange)];
        ExternalProcessorWriteRangeSection[] sections = [.. LegacyCombinerPostbuildPlanCompiler.GetAllowedWriteRangeSectionsForStagedSources(
            command, selection.Layout.Size.Length!.Value, staged, staged)];
        return (IcRuleRouteComparisonFixture.ResolveDeclaredProcessor(declaration, step, command.ProtocolPlan,
            IcRuleRouteComparisonFixture.CreatePlacementPolicy(command, count), sections), command, step);
    }

    private static IcRegion FirstMappingRegion(IcRuleSelection selection)
    {
        return selection.Plan.UserMappings.SelectMany(static policy => policy.AllowedRegions).Select(id => selection.Layout.Regions[id])
            .First(static region => region.Kind == "ctrlram" && region.Owner == "tp" && region.Access == "explicit" && region.Range.Length >= 2);
    }
}
