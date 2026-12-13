// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class IcRuleRouteComparisonFixture
{
    // IC identity and explicit overlap remain declaration facts. An omitted
    // runtime overlap uses the host's existing ReplaceExisting policy. The host supplies
    // its resolved protocol, dynamic placement policy and diagnostic sections.
    // Output assertions are not supplied by this authoring request.
    internal static IcResolvedProcessor ResolveDeclaredProcessor(IcExternalInvocation declaration, IcStep integrity,
        ExternalProcessorProtocolPlan protocol, V2RuntimeReferenceReplacePostbuildPolicy? placement = null,
        IReadOnlyList<ExternalProcessorWriteRangeSection>? hostSections = null)
    {
        string version = declaration.Tool.Version ?? throw new InvalidDataException("IC tool version is missing.");
        OverlapPolicy overlap = integrity.Overlap ?? OverlapPolicy.ReplaceExisting;
        return new IcResolvedProcessor(declaration.InvocationId, declaration.ToolId + "-" + version, protocol, overlap, placement)
        {
            WriteSections = hostSections is null ? [] : [.. hostSections],
        };
    }

    internal static ImmutableArray<PlanDifference> CompareProcessorAuthority(
        CompiledComposition product, CompositionProfileDefinition profile, IcRuleSelection rule, IcExternalInvocation declaration,
        LegacyCombinerPostbuildCommandPlan command)
    {
        LegacyCombinerProfileProcessorStage stage = Assert.Single(profile.ProcessorStages.OfType<LegacyCombinerProfileProcessorStage>());
        CompositionOperation productOperation = Assert.Single(product.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        IReadOnlyList<CompiledResolvedPhysicalView> views = product.V2Details.RegionAccessContract.ResolvedViews;
        ExternalProcessorInvocation declared = new(stage.InvocationProfileId, stage.ToolBindingId,
            stage.AllowedReadViewIds.Select(id => Assert.Single(views, view => view.ViewId == id).Range),
            stage.AllowedWriteViewIds.Select(id => Assert.Single(views, view => view.ViewId == id).Range));
        ExternalProcessorInvocation expected = new(declared.ProcessorId, declared.ToolBindingId,
            declared.AllowedReadRanges, ResolveProductWriteAuthority(product, declared, command));
        IcAddressedRange target = IcRuleRanges.Resolve(rule.Layout, declaration.Stage);
        IcEndpoint[] writes = declaration.Placement is { } placement ? [.. declaration.MayWrite, placement.Within] : [.. declaration.MayWrite];
        ExternalProcessorInvocation actual = new(declaration.InvocationId, declaration.ToolId + "-" + declaration.Tool.Version,
            declaration.MayRead.Select(Resolve), writes.Select(Resolve));
        CompositionOperation expectedOperation = CompositionOperation.RunExternalProcessor("product-declared", 0,
            productOperation.TargetSpaceId, productOperation.TargetRange, expected, productOperation.OverlapPolicy, "Product host-resolved authority");
        IcStep integrity = Assert.Single(rule.Plan.Pre.Concat(rule.Plan.Steps).Concat(rule.Plan.Post),
            step => step.Kind == IcStepKind.Integrity && step.Run == declaration.Id && IcRuleSelector.Matches(step.When, rule.Facts, step.Mark));
        CompositionOperation actualOperation = CompositionOperation.RunExternalProcessor("ic-declared", 0,
            target.Space, target.Range, actual, integrity.Overlap ?? OverlapPolicy.ReplaceExisting, "IC declared authority");
        return
        [
            .. NeutralPlanComparison.Compare(NeutralPlanComparison.Project([expectedOperation]), NeutralPlanComparison.Project([actualOperation]))
                .Select(static difference => difference with { Path = "hostAuthority." + difference.Path }),
            .. actual.AllowedWriteRanges.Where(range => range.Subtract(declared.AllowedWriteRanges).Count != 0)
                .Select(range => new PlanDifference("staticDeclaration.writeContainment",
                    string.Join(", ", declared.AllowedWriteRanges), range.ToString())),
        ];

        ByteRange Resolve(IcEndpoint endpoint)
        {
            IcAddressedRange range = IcRuleRanges.Resolve(rule.Layout, endpoint);
            return range.Space == target.Space ? range.Range : throw new InvalidDataException("IC processor authority crosses address spaces.");
        }
    }

    // Reuse both production owners: the catalog-resolved command expands the
    // active DiffDLM records, and the shared compiler narrows static authority.
    // Complete staged sections retain all declared sources, independent of the
    // small mapping selected by an individual comparison case.
    private static ByteRange[] ResolveProductWriteAuthority(CompiledComposition product,
        ExternalProcessorInvocation declared, LegacyCombinerPostbuildCommandPlan command)
    {
        CompositionOperation operation = Assert.Single(product.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        ByteRange[] staged = [.. LegacyCombinerPostbuildPlanCompiler.GetStagedFileBlocks(command)
            .Select(static block => block.FirmwareRange)];
        IReadOnlyList<ExternalProcessorWriteRangeSection> sections =
            LegacyCombinerPostbuildPlanCompiler.GetAllowedWriteRangeSectionsForStagedSources(
                command, product.V2Details.Provenance.ResolvedMap.ImageMap.CapacityBytes, staged, staged);
        ByteRange[] ctrlRam = [.. product.V2Details.Provenance.ResolvedMap.ImageMap.Regions
            .Where(static region => region.Owner == FirmwareRegionOwner.Tp &&
                region.Kind == FirmwareRegionKind.CtrlRam)
            .Select(static region => region.Range).Distinct().OrderBy(static range => range.Start).ThenBy(static range => range.Length)];
        ByteRange[] stagedWrites = [.. sections.Select(static section => section.Range)];
        // Diagnostic sections split NF prefix/body blocks. Authority belongs to
        // canonical regions; the double subtraction keeps exactly the covered bytes.
        ByteRange[] coveredCtrlRam = [.. ctrlRam.SelectMany(range => range.Subtract(range.Subtract(stagedWrites)))];
        CompositionOperation[] writes = [.. coveredCtrlRam.Select((range, index) => CompositionOperation.CopyRange(
            $"authority-{index}", index, "authority-source", range, operation.TargetSpaceId, range,
            OverlapPolicy.Reject, "Product canonical region covered by staged sources"))];
        CompositionOperation staticOperation = CompositionOperation.RunExternalProcessor("static-authority", 0,
            operation.TargetSpaceId, operation.TargetRange, declared, operation.OverlapPolicy, "Product static declaration");
        return [.. PostbuildPlacementRules.NarrowRuleProcessorAuthority(ctrlRam, writes, [],
            CreatePlacementPolicy(command, command.TopologyCount), sections, null, [staticOperation])[0].ExternalProcessorInvocation!.AllowedWriteRanges];
    }
}
