// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Buffers.Binary;
using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares captured synthetic AB references without executing an external tool.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Every Perfect-family bank route reaches the typed reference compiler with synthetic bytes.</summary>
    [Theory]
    [InlineData("NT51919", "1-ic")]
    [InlineData("NT51919", "2-8-ic")]
    [InlineData("NT51929", "1-ic")]
    [InlineData("NT51929", "2-8-ic")]
    [InlineData("NT51932", "1-ic")]
    [InlineData("NT51932", "2-8-ic")]
    public void PerfectBankReplaceReachesBothCompilers(string ic, string variant)
    {
        BankReplaceRouteBinding binding = CanonicalDynamicRouteInventory.FindBankReplaceBinding(ic, variant)
            ?? throw new InvalidDataException("No exact bank route.");
        IcRuleInventoryRoute route = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(),
            route => route.RouteId == binding.Identity.RouteId);
        IcRuleInventorySelection inventory = route.Selections[0];
        IcRuleCatalog catalog = products.Catalog;
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, ic, inventory.Binding, inventory.Facts)).Value;

        IcRuleRouteComparisonResult result = CompareBankReplace(catalog, binding.Identity, rule);

        Assert.True(result.Compared, result.Detail);
        string[] statuses = ["PASS", "DIFF"];
        Assert.Contains(result.Status, statuses);
    }

    /// <summary>Perfect and Partial product AB Replace reject different A/B source bindings in one run.</summary>
    [Theory]
    [InlineData("NT51929")]
    [InlineData("NT51950")]
    public void ProductBankReplaceRefusesDifferentTpSources(string ic)
    {
        IcRuleInventoryRoute route = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(), route =>
            route.IcId == ic && route.Workflow.Contains("AB Replace", StringComparison.Ordinal) &&
            route.Selections.Any(static seed => seed.Facts["ic-count"].Text == "2"));
        IcRuleInventorySelection seed = route.Selections[0];
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            products.Catalog, ic, seed.Binding, seed.Facts.SetItem("setting.banks", IcFactValue.String("both")))).Value;

        ArgumentException error = Assert.Throws<ArgumentException>(() =>
            CompareBankReplace(products.Catalog, RouteIdentity(route.RouteId), rule, differentSources: true));

        Assert.Contains("Selected banks must share the same source bindings.", error.Message, StringComparison.Ordinal);
    }

    private IcRuleRouteComparisonResult CompareBankReplace(
        IcRuleCatalog catalog, CapabilityRouteIdentity identity, IcRuleSelection rule, int extraLength = 0, bool differentSources = false, bool compareComposition = false)
    {
        BankReplaceRouteBinding? route = products.FindBankDefinition(identity.RouteId);
        if (route is null)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "no exact existing bank Replace definition");
        }

        int count = checked((int)IcRuleSelector.ParseInteger(rule.Facts["ic-count"]));
        TopologySelection topology = new(count, count == 1 ? "single" : "cascade", TopologySelectionSource.Requested, "ic-count");
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(catalog, rule, "a-bank", topology);
        FirmwareImageMap map = route.Local.Map;
        BuiltInV2Bundle localBundle = BuiltInV2BundleRegistry.All[route.Local.Route.BundleId];
        FirmwareFamilyResolutionDefinition family = localBundle.GetFirmwareFamily(
            route.Local.Route.ProfileId, route.Local.Route.ProfileVersion);
        if (!TryBuildBankReference(route, family, rule, count, out byte[] bytes, out string blocker))
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, blocker);
        }

        int originalLength = bytes.Length;
        Array.Resize(ref bytes, checked(bytes.Length + extraLength));
        for (int index = originalLength; index < bytes.Length; index++)
        {
            bytes[index] = checked((byte)((index % 251) + 1));
        }

        IcRegion? region = local.Plan.UserMappings.SelectMany(static policy => policy.AllowedRegions)
            .Select(id => local.Layout.Regions[id]).FirstOrDefault(static region =>
                region.Owner == "tp" && region.Kind == "ctrlram" && region.Access == "explicit" && region.Range.Length >= 2);
        if (region is null || !map.Regions.Any(candidate => candidate.Owner == FirmwareRegionOwner.Tp &&
            candidate.Kind == FirmwareRegionKind.CtrlRam && candidate.Range.Contains(new ByteRange(region.Range.Start, 2))))
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "no common explicit bank-local TP CtrlRAM range");
        }

        ExplicitMapping mapping = new("bank-compare", 1, ExplicitMappingOperationKind.ReplaceRange,
            "bank-source", new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage,
            new ByteRange(region.Range.Start, 2), OverlapPolicy.Reject, 1, "Synthetic bank comparison.");
        IcStep[] integrity = [.. local.Plan.Pre.Concat(local.Plan.Steps).Concat(local.Plan.Post)
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, local.Facts, step.Mark))];
        if (integrity is not [IcStep { Run: { } run }] || catalog.Invocations[run] is not IcExternalInvocation declaration)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "no unique bank-local processor declaration");
        }

        (V2RuntimeReferenceBankReplacePlan existing, IcBankReplaceCompileRequest request,
            ImmutableArray<PlanDifference> commandDifferences) =
            PrepareBankComparison(catalog, route, rule, local, topology, bytes, mapping, declaration, differentSources);
        IcFileResult<IcCompiledRulePlan> result = IcRuleCompiler.Compile(catalog, rule, request);
        if (result is IcFileResult<IcCompiledRulePlan>.Failure failure)
        {
            return Block("IC-rule captured AB Replace compile", failure.Error) with { V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(existing.Plan) };
        }

        IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)result).Value;
        AssertEnvelopeMetadata(existing.AbLayout, compiled);
        ImmutableArray<PlanDifference> differences =
        [
            .. commandDifferences,
            .. NeutralPlanComparison.Compare(existing.Plan, compiled.Plan),
            .. CompareBankValidations(existing, compiled),
            .. CompareBankEnvelopeTail(existing, compiled),
            .. NeutralPlanComparison.CompareNaming(existing.Banks[0].LocalComposition.V2Details.OutputNamingRequirement.FileNameTemplate,
                existing.Banks[0].LocalComposition.V2Details.OutputNamingRequirement.AllowOverride,
                compiled.Naming.Template, !compiled.Naming.Locked),
        ];
        IcRuleRouteComparisonResult comparisonResult = new(differences.IsEmpty ? "PASS" : "DIFF", true,
            differences.IsEmpty ? "captured synthetic AB reference; operation/address-space, naming and declared processor commands equal; external processors not executed"
                : string.Join("; ", differences.Select(static difference =>
                    $"{difference.Path}: expected={difference.Expected ?? "<null>"}, actual={difference.Actual ?? "<null>"}")))
        {
            V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(existing.Plan),
            Projection = CompareContractProjection(V2CompositionPlanCompiler.CompileAbRuntimeReferenceReplace(existing), rule, compiled, request.BaseRequest.Inputs),
        };
        return compareComposition
            ? AppendDynamicBankProductComparison(comparisonResult, products.AssembleBankProduct(existing), identity, rule, request)
            : comparisonResult;
    }

    private (V2RuntimeReferenceBankReplacePlan Existing, IcBankReplaceCompileRequest Request,
        ImmutableArray<PlanDifference> CommandDifferences) PrepareBankComparison(
        IcRuleCatalog catalog, BankReplaceRouteBinding route, IcRuleSelection rule, IcRuleSelection local, TopologySelection topology,
        byte[] bytes, ExplicitMapping mapping, IcExternalInvocation declaration, bool differentSources = false)
    {
        LegacyCombinerPostbuildProfile profile = BuiltInPostbuildProfileCatalog.GetProfiles(route.Identity.IcId)
            .First(item => item.ProcessorId == route.Local.Route.Key.PostbuildProcessorId);
        LegacyCombinerPostbuildCommandPlan command = profile.ResolvePlan(route.Local.Selector, topology.ChipCount);
        (mapping, long sourceLength) = ProductBankMapping(route.Identity.IcId,
            local.Facts.GetValueOrDefault("fields.common-fw-version")?.Text, command, mapping);
        V2RuntimeReferenceReplacePostbuildPolicy? placement = IcRuleRouteComparisonFixture.CreatePlacementPolicy(command, topology.ChipCount);
        ByteRange[] staged = [.. LegacyCombinerPostbuildPlanCompiler.GetStagedFileBlocks(command).Select(static block => block.FirmwareRange)];
        ExternalProcessorWriteRangeSection[] sections = [.. LegacyCombinerPostbuildPlanCompiler.GetAllowedWriteRangeSectionsForStagedSources(
            command, route.Local.Map.CapacityBytes, staged, staged)];
        V2RuntimeReferenceReplaceCompileRequest replace = new(
            [new V2ExplicitMappingInputBinding("reference-base", "reference-base", route.Local.Map.CapacityBytes),
             new V2ExplicitMappingInputBinding(mapping.SourceBindingId, "ctrlram-source", sourceLength)],
            [mapping], postbuildPolicy: placement, postbuildWriteRangeSections: sections, processorProtocolPlan: command.ProtocolPlan);
        string[] selectedBanks = rule.Facts["setting.banks"].Text switch
        {
            "a" => ["a-bank"],
            "b" => ["b-bank"],
            "both" => ["a-bank", "b-bank"],
            _ => throw new InvalidDataException("Unknown bank selection."),
        };
        FirmwareArtifactPayload reference = new("reference-base", bytes);
        CompiledComposition layout = CompileBankComparisonLayout(route, bytes);
        TrustedProfileBundleCatalog localCatalog = BuiltInV2BundleRegistry.GetSelectedBundleEvidence(route.Local.Route.BundleId).Catalog;
        V2RuntimeReferenceBankReplacePlan existing = products.GetOrCompile("bank-replace",
            new { route.Identity.RouteId, topology.ChipCount, Reference = IcRuleComparisonProducts.HashBytes(bytes), mapping, selectedBanks, differentSources },
            () => V2CompositionPlanCompiler.PrepareAbRuntimeReferenceReplace(
            layout, reference, route.Definition, topology.ChipCount, localCatalog,
            [.. selectedBanks.Select(bank => new V2RuntimeReferenceBankReplaceRequest(bank,
                differentSources && bank == "b-bank" ? new V2RuntimeReferenceReplaceCompileRequest(
                    [.. replace.Bindings.Select(static binding => binding.SlotId == "ctrlram-source"
                        ? new V2ExplicitMappingInputBinding("different-bank-source", binding.SlotId, binding.ExactLengthBytes) : binding)],
                    [new ExplicitMapping(mapping.MappingId, mapping.Sequence, mapping.OperationKind, "different-bank-source",
                        mapping.SourceRange, mapping.TargetSpaceId, mapping.TargetRange, mapping.OverlapPolicy, mapping.Alignment, mapping.Reason)],
                    postbuildPolicy: placement, postbuildWriteRangeSections: sections, processorProtocolPlan: command.ProtocolPlan) : replace))]));
        IcStep integrity = Assert.Single(local.Plan.Pre.Concat(local.Plan.Steps).Concat(local.Plan.Post),
            step => step.Kind == IcStepKind.Integrity && step.Run == declaration.Id && IcRuleSelector.Matches(step.When, local.Facts, step.Mark));
        IcResolvedProcessor resolution = IcRuleRouteComparisonFixture.ResolveDeclaredProcessor(declaration, integrity,
            command.ProtocolPlan, placement, sections);
        IcResolvedInput referenceBinding = new("reference-base", "reference-base", bytes.Length);
        ImmutableArray<IcResolvedInput> sources = [.. existing.Banks[0].LocalComposition.V2Details.InputContract.SpaceBindings
            .Where(static binding => binding.SlotId == "ctrlram-source").Select(binding =>
                new IcResolvedInput(binding.AddressSpaceId, binding.SlotId,
                    Assert.Single(replace.Bindings, input => input.BindingId == binding.AddressSpaceId).ExactLengthBytes))];
        ImmutableDictionary<string, IcResolvedProcessor>.Builder finalizers =
            ImmutableDictionary.CreateBuilder<string, IcResolvedProcessor>(StringComparer.Ordinal);
        foreach (IcBankProcessing bank in rule.Layout.BankProcessing.Where(bank =>
            selectedBanks.Contains(bank.Bank, StringComparer.Ordinal) && bank.Finalize is not null))
        {
            IcExternalInvocation finalizer = Assert.IsType<IcExternalInvocation>(catalog.Invocations[bank.Finalize!]);
            finalizers.Add(finalizer.Id, IcRuleRouteComparisonFixture.ResolveManifestProcessor(finalizer));
        }
        IcBankReplaceCompileRequest request = new(new IcRuleCompileRequest([referenceBinding, .. sources], [], finalizers.ToImmutable()),
            reference, referenceBinding, topology,
            [.. selectedBanks.Select(bank => new IcBankReplaceRequest(bank, [mapping], sources, resolution))]);
        ImmutableArray<PlanDifference> differences =
        [
            .. CompareToolCommandFacts(local.Layout, declaration, command.Commands, profile.ProcessorId),
            .. existing.Banks.SelectMany(bank => IcRuleRouteComparisonFixture.CompareProcessorAuthority(bank.LocalComposition,
                Assert.Single(localCatalog.Profiles, entry => entry.Profile.ProfileId == route.Local.Route.ProfileId).Profile, local, declaration, command)
                .Select(difference => difference with { Path = bank.BankInstanceId + "." + difference.Path })),
        ];
        return (existing, request, differences);
    }

    private static (ExplicitMapping Mapping, long SourceLength) ProductBankMapping(
        string icId, string? commonFwVersion, LegacyCombinerPostbuildCommandPlan command, ExplicitMapping mapping)
    {
        if (!BuiltInTpFlashMapCatalog.TrySelect(icId, commonFwVersion, out TpFlashMapProfile? profile, out string? issue))
        {
            throw new InvalidDataException(issue ?? "No exact product TP map for bank mapping.");
        }
        TpCtrlRamPostbuildSource? source = BuiltInTpFlashMapCatalog.GetPostbuildCtrlRamSourcesOf(profile, command)
            .FirstOrDefault(source => source.Blocks.Any(block => block.FirmwareRange.Contains(mapping.TargetRange)));
        if (source is null)
        {
            // No physical source feeds this range, so the synthetic binding stays and both owners receive it.
            return (mapping, mapping.SourceRange.Length);
        }
        LegacyCombinerBlockArgument block = source.Blocks.First(block => block.FirmwareRange.Contains(mapping.TargetRange));
        ExplicitMapping resolved = new(mapping.MappingId, mapping.Sequence, mapping.OperationKind,
            DynamicCtrlRamReplacementIds.Create(source.SourceId),
            new ByteRange(checked(block.SourceOffset + mapping.TargetRange.Start - block.FirmwareRange.Start), mapping.SourceRange.Length),
            mapping.TargetSpaceId, mapping.TargetRange, mapping.OverlapPolicy, mapping.Alignment, mapping.Reason);
        return (resolved, source.RequiredLength);
    }

    private CompiledComposition CompileBankComparisonLayout(BankReplaceRouteBinding route, byte[]? reference = null)
    {
        IReadOnlyList<FirmwareImageMap> maps = route.Layout.GetMapVariants(out _, out IReadOnlyList<CompositionIssue> mapIssues);
        FirmwareImageMap[] selected = [.. maps.Where(map => map.MapId == route.Definition.Layout.MapId)];
        if (mapIssues.Count != 0 || selected is not [FirmwareImageMap map])
        {
            throw new InvalidDataException("No exact existing bank-layout map.");
        }

        TopologySelection? topology = HeadlessRouteSelection.CreateTopologySelection(map.Applicability.TopologyRequirement, map.MapId);
        (CompiledComposition? compiled, IReadOnlyList<CompositionIssue> issues) = CompileRegisteredProduct(
            route.Layout, reference?.LongLength ?? map.CapacityBytes, topology, ["dp-ab-input"],
            reference is not null && reference.LongLength != map.CapacityBytes
                ? [new FirmwareArtifactPayload("dp-ab-input", reference)] : [],
            explicitMapId: route.Layout.MapSelectionPrerequisite is null ? null : map.MapId);
        return compiled is not null && issues.Count == 0 ? compiled
            : throw new InvalidDataException("Existing bank layout: " + string.Join("; ", issues.Select(static issue => issue.Code + ": " + issue.Message)));
    }

    private static bool TryBuildBankReference(BankReplaceRouteBinding route, FirmwareFamilyResolutionDefinition family,
        IcRuleSelection rule, int count, out byte[] reference, out string blocker)
    {
        reference = [];
        FirmwareImageMap local = route.Local.Map;
        if (!TryBuildReference(family, local, checked((int)local.CapacityBytes), rule.Facts, out byte[] bytes, out blocker))
        {
            return false;
        }

        long delta = route.Definition.BankCapacityBytes;
        bool partial = route.Definition.FinalizationKind == BankReferenceFinalizationKind.RunAbHeaderProcessor;
        if (partial)
        {
            WriteAddress(bytes, 0xA038, local.Regions.First(static region => region.RegionId == "fw-config-source").Range.Start);
            WriteAddress(bytes, 0xA100, 0xA200);
            WriteAddress(bytes, 0xA110, 0xB000);
            WriteAddress(bytes, 0xA120, 0x30000);
        }
        else
        {
            long source = local.Regions.First(static region => region.RegionId == "fw-config-source").Range.Start;
            long diff = count == 1 ? local.Regions.First(static region => region.RegionId == "fw-config-backup").Range.Start - 0x1000
                : local.Regions.First(static region => region.RegionId == "diff-ctrlram").Range.Start;
            bytes[0x702B] = checked((byte)count);
            WriteAddress(bytes, 0x7038, source);
            WriteAddress(bytes, 0x7164, 0x7200);
            WriteAddress(bytes, 0x7168, 0x8000);
            WriteAddress(bytes, 0x716C, diff);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x7120), count == 1 ? (ushort)0 : (ushort)0x13FF);
        }

        reference = new byte[checked((int)route.Definition.Layout.CapacityBytes)];
        bytes.CopyTo(reference, 0);
        bytes.CopyTo(reference, checked((int)delta));
        int[] addresses = partial ? [0xA100, 0xA110, 0xA120] : [0x7164, 0x7168, 0x716C];
        foreach (int field in addresses)
        {
            uint value = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(field));
            WriteAddress(reference, checked((int)delta + field), checked(value + delta));
        }

        return true;
    }

    private static void WriteAddress(byte[] bytes, int offset, long address)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), checked((uint)address));
    }
}
