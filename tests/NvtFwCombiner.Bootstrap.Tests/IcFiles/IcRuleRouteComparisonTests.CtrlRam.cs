// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares runtime mappings with independently declared processor contracts.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private sealed record CtrlRamComparisonCase(IcRuleInventoryRoute Inventory, IcRuleSelection Rule,
        CanonicalCtrlRamDefinition Definition, IcExternalInvocation Declaration, IcStep Integrity,
        LegacyCombinerPostbuildCommandPlan Command, FirmwareArtifactPayload Reference);

    private IcRuleRouteComparisonResult CompareCtrlRam(IcRuleCatalog catalog, CapabilityRouteIdentity identity,
        IcRuleInventoryRoute inventory, IcRuleSelection rule, bool fullSources = false, int extraSourceLength = 0, bool compareComposition = false,
        V2RuntimeReferenceReplaceFirmwareVersionEdit? firmwareVersionEdit = null,
        Action<IcRuleCompileRequest, IcCompiledRulePlan>? assertCompiled = null)
    {
        if (!rule.Layout.Banks.IsEmpty)
        {
            return CompareBankReplace(catalog, identity, rule, compareComposition: compareComposition);
        }
        IcStep[] integrity = [.. rule.Plan.Pre.Concat(rule.Plan.Steps).Concat(rule.Plan.Post)
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, rule.Facts, step.Mark))];
        if (integrity is not [IcStep { Run: { } run }] ||
            !catalog.Invocations.TryGetValue(run, out IcInvocation? invocation) || invocation is not IcExternalInvocation declaration)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "processor step or typed invocation is not unique");
        }
        if (declaration.Commands.Any(static command => !command.Parameters.ArtifactOrder.IsEmpty || command.Parameters.BOffset is not null))
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "explicit artifact-order or b-offset has no equivalent nonbank legacy command field");
        }
        if (rule.Plan.UserMappings.IsEmpty)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "no live nonbank fixed replacement rule");
        }
        CanonicalCtrlRamDefinition? definition = products.FindCtrlRamDefinition(identity);
        if (definition is null)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "no exact existing CtrlRAM route definition");
        }
        if (!rule.Facts.TryGetValue("reference-base.length", out IcFactValue? sourceLength) ||
            !long.TryParse(sourceLength.Text, NumberStyles.None, CultureInfo.InvariantCulture, out long length) || length <= 0 || length > int.MaxValue)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "missing valid reference-base.length owner fact");
        }
        BuiltInV2Bundle bundle = BuiltInV2BundleRegistry.All[definition.Route.BundleId];
        FirmwareFamilyResolutionDefinition family = bundle.GetFirmwareFamily(definition.Route.ProfileId, definition.Route.ProfileVersion);
        if (!TryBuildReference(family, definition.Map, checked((int)length), rule.Facts, out byte[] reference, out string blocker))
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, blocker);
        }
        LegacyCombinerPostbuildProfile profile = BuiltInPostbuildProfileCatalog.GetProfiles(inventory.IcId)
            .First(item => item.ProcessorId == definition.Route.Key.PostbuildProcessorId);
        int count = rule.Facts.TryGetValue("ic-count", out IcFactValue? countFact)
            ? checked((int)IcRuleSelector.ParseInteger(countFact)) : definition.Selector.MinimumCount;
        CtrlRamComparisonCase comparison = new(inventory, rule, definition, declaration, integrity[0],
            profile.ResolvePlan(definition.Selector, count), new FirmwareArtifactPayload("reference-base", reference));
        return CompileAndCompareCtrlRam(catalog, comparison, CreateCtrlRamComparisonRequest(comparison, fullSources, extraSourceLength, firmwareVersionEdit), compareComposition, assertCompiled);
    }

    private static V2RuntimeReferenceReplaceCompileRequest CreateCtrlRamComparisonRequest(CtrlRamComparisonCase comparison,
        bool fullSources, int extraSourceLength, V2RuntimeReferenceReplaceFirmwareVersionEdit? firmwareVersionEdit = null)
    {
        IcRuleSelection rule = comparison.Rule;
        IcRegion? region = rule.Plan.UserMappings.SelectMany(static policy => policy.AllowedRegions).Select(id => rule.Layout.Regions[id])
            .FirstOrDefault(static region => region.Kind == "ctrlram" && region.Owner == "tp" && region.Access == "explicit" && region.Range.Length >= 2);
        if (region is null || !comparison.Definition.Map.Regions.Any(candidate => candidate.Kind == FirmwareRegionKind.CtrlRam &&
            candidate.Owner == FirmwareRegionOwner.Tp && candidate.Range.Contains(new ByteRange(region.Range.Start, 2))))
        {
            throw new InvalidDataException("No common TP-owned explicit CtrlRAM mapping region in both declarations.");
        }
        ExplicitMapping[] mappings = [new ExplicitMapping("route-comparison-ctrlram", 1, ExplicitMappingOperationKind.ReplaceRange,
            "ctrlram-source-1", new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage, new ByteRange(region.Range.Start, 2),
            OverlapPolicy.Reject, 1, "Synthetic route comparison mapping")];
        V2ExplicitMappingInputBinding[] bindings = [new("reference-base", "reference-base", comparison.Reference.LengthBytes),
            new("ctrlram-source-1", "ctrlram-source", 2)];
        LegacyCombinerPostbuildCommandPlan command = comparison.Command;
        V2RuntimeReferenceReplacePostbuildPolicy? placement = IcRuleRouteComparisonFixture.CreatePlacementPolicy(command, command.TopologyCount);
        if (fullSources)
        {
            (bindings, mappings, placement) = IcRuleRouteComparisonFixture.CreateFullSourceInputs(
                comparison.Inventory.IcId, comparison.Reference.Bytes.ToArray(), command, extraSourceLength, comparison.Definition.Selector.Branch);
        }
        if (command.Commands.SelectMany(static item => item.Blocks).Any(static block =>
            block.SourceKind != LegacyCombinerBlockSourceKind.FirmwareImage && block.StagedArtifactId is null))
        {
            throw new InvalidDataException("Legacy nonfirmware block has no declared staged artifact ID.");
        }
        ByteRange[] staged = [.. LegacyCombinerPostbuildPlanCompiler.GetStagedFileBlocks(command).Select(static block => block.FirmwareRange)];
        ExternalProcessorWriteRangeSection[] sections = [.. LegacyCombinerPostbuildPlanCompiler.GetAllowedWriteRangeSectionsForStagedSources(
            command, comparison.Definition.Map.CapacityBytes, staged, staged)];
        return new V2RuntimeReferenceReplaceCompileRequest(bindings, mappings, firmwareVersionEdit, postbuildPolicy: placement,
            postbuildWriteRangeSections: sections, processorProtocolPlan: command.ProtocolPlan,
            sourceEnvelope: ResolveProductReferenceEnvelope(comparison.Definition, comparison.Reference.LengthBytes));
    }

    private IcRuleRouteComparisonResult CompileAndCompareCtrlRam(IcRuleCatalog catalog, CtrlRamComparisonCase comparison,
        V2RuntimeReferenceReplaceCompileRequest request, bool compareComposition,
        Action<IcRuleCompileRequest, IcCompiledRulePlan>? assertCompiled)
    {
        CanonicalCtrlRamDefinition definition = comparison.Definition;
        LegacyCombinerPostbuildCommandPlan command = comparison.Command;
        int count = command.TopologyCount;
        object inputs = new
        {
            definition.Route.BundleId,
            definition.Route.ProfileId,
            definition.Route.ProfileVersion,
            comparison.Inventory.IcId,
            Count = count,
            Reference = IcRuleComparisonProducts.HashBytes(comparison.Reference.Bytes),
            request.Bindings,
            request.Mappings,
            request.FirmwareVersionEdit,
            request.PostbuildWriteRangeSections,
            request.ProcessorProtocolPlan,
            request.SourceEnvelope,
            Placement = request.PostbuildPolicy is { } policy ? new
            {
                policy.PolicyId,
                policy.SourceAddressSpaceId,
                policy.RequiredNonuniformSourceRanges,
                policy.UniformSourceIssueCode,
                policy.DeclaredProcessorAuthority,
                policy.ResolvedProcessorAuthority,
                policy.ExpectedFirmwareConfigBackupStart,
                policy.FirmwareConfigBackupLength,
                policy.InvalidPlacementIssueCode,
                policy.InactiveMutationIssueCode,
                policy.UnexpectedPlacementIssueCode,
            } : null,
        };
        V2CompositionPlanCompileResult product = products.GetOrCompile("ctrlram", inputs,
            () => BuiltInV2BundleRegistry.All[definition.Route.BundleId].CompileRuntimeReferenceReplace(
            definition.Route.ProfileId, definition.Route.ProfileVersion, comparison.Inventory.IcId, ExperienceIds.CtrlRamReplace,
            new TopologySelection(count, count == 1 ? "single" : "cascade", TopologySelectionSource.Requested, "ic-number"),
            [comparison.Reference], request));
        if (product.CompiledComposition is not { } existing)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "existing CtrlRAM compiler: " +
                string.Join("; ", product.Issues.Select(static issue => $"{issue.Code}: {issue.Message}")));
        }
        if (existing.V2Details.Provenance.ResolvedMap.ImageMap.MapId != definition.Map.MapId)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, $"existing compiler selected map {existing.V2Details.Provenance.ResolvedMap.ImageMap.MapId}, expected {definition.Map.MapId}");
        }
        CompositionProfileDefinition profile = Assert.Single(BuiltInV2BundleRegistry.GetSelectedBundleEvidence(definition.Route.BundleId).Catalog.Profiles,
            entry => entry.Profile.ProfileId == definition.Route.ProfileId).Profile;
        ImmutableArray<PlanDifference> authority = IcRuleRouteComparisonFixture.CompareProcessorAuthority(
            existing, profile, comparison.Rule, comparison.Declaration, command);
        IcResolvedProcessor resolution = IcRuleRouteComparisonFixture.ResolveDeclaredProcessor(comparison.Declaration,
            comparison.Integrity, command.ProtocolPlan, request.PostbuildPolicy, request.PostbuildWriteRangeSections);
        IcRuleCompileRequest candidateRequest = new([.. request.Bindings.Select(static binding =>
            new IcResolvedInput(binding.BindingId, binding.SlotId, binding.ExactLengthBytes))], [.. request.Mappings],
            ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(comparison.Declaration.Id, resolution))
        {
            FirmwareVersionEdit = request.FirmwareVersionEdit,
            FirmwareVersionMap = existing.V2Details.Provenance.ResolvedMap,
        };
        IcFileResult<IcCompiledRulePlan> result = IcRuleCompiler.Compile(catalog, comparison.Rule, candidateRequest);
        if (result is IcFileResult<IcCompiledRulePlan>.Failure failure)
        {
            IcRuleRouteComparisonResult refusal = authority.IsEmpty || failure.Error.Code == IcFileErrorCode.UnsupportedPlan
                ? Block("IC-rule compile", failure.Error)
                : new IcRuleRouteComparisonResult("DIFF", true, "IC-rule compile rejected: " + failure.Error.Code + "; " +
                    string.Join("; ", authority.Select(static difference =>
                        $"{difference.Path}: expected={difference.Expected ?? "<null>"}, actual={difference.Actual ?? "<null>"}")));
            return refusal with { V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(existing.Plan) };
        }
        IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)result).Value;
        assertCompiled?.Invoke(candidateRequest, compiled);
        if (request.FirmwareVersionEdit is { } edit)
        {
            AssertFirmwareVersionEditContract(compiled, edit);
        }
        AssertEnvelopeMetadata(existing, compiled);
        ImmutableArray<PlanDifference> differences =
        [
            .. authority,
            .. CompareToolCommandFacts(comparison.Rule.Layout, comparison.Declaration, command.Commands, command.Profile.ProcessorId),
            .. CompareSourceCheckFacts(comparison.Rule.Layout, command.Profile.DiffDlmPolicy is { } diff && diff.AppliesTo(count) ? diff : null, count),
            .. NeutralPlanComparison.Compare(existing.Plan, compiled.Plan),
            .. NeutralPlanComparison.CompareValidations(existing.V2Details.Provenance.ValidationRequirements, compiled.Validations),
            .. NeutralPlanComparison.CompareNaming(existing.V2Details.OutputNamingRequirement.FileNameTemplate,
                existing.V2Details.OutputNamingRequirement.AllowOverride, compiled.Naming.Template, !compiled.Naming.Locked),
        ];
        IcRuleRouteComparisonResult comparisonResult = new(differences.IsEmpty ? "PASS" : "DIFF", true,
            differences.IsEmpty ? "complete plan, validations, naming and independently declared processor facts equal; host supplies protocol, placement and sections" :
                string.Join("; ", differences.Select(static difference => $"{difference.Path}: expected={difference.Expected ?? "<null>"}, actual={difference.Actual ?? "<null>"}")))
        {
            V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(existing.Plan),
            Plan = compiled.Plan,
            Projection = CompareContractProjection(existing, comparison.Rule, compiled, candidateRequest.Inputs),
        };
        return compareComposition
            ? AppendDynamicProductComparison(comparisonResult, existing, definition.Identity, comparison.Rule,
                candidateRequest, [comparison.Reference], comparison.Command)
            : comparisonResult;
    }
}
